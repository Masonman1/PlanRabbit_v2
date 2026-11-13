using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public sealed class TemplateTabsState
{
    public bool ShowDefaults { get; set; }

    public List<TemplateTabRecord> Tabs { get; set; } = new();
}

public sealed class TemplateTabRecord
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public bool IsDefaults { get; set; }

    public int SortOrder { get; set; }

    public bool Exclude { get; set; }

    public List<TemplateTabItemRecord> Items { get; set; } = new();
}

public sealed class TemplateTabItemRecord
{
    public string ToolId { get; set; } = "";

    public string FolderId { get; set; } = "";

    public string Name { get; set; } = "";

    public string ParentId { get; set; } = "";

    public int SortOrder { get; set; }

    public ToolTemplate? Tool { get; set; }
}

public partial class AppCatalog
{
    public const string ShowDefaultsTabKey = "show-defaults-tab";

    public const string DefaultsTabId = "defaults";

    public const string DefaultsTabName = "Defaults";

    public TemplateTabsState ReadTemplateTabs()
    {
        using var connection = Open();
        EnsureTemplateTabs(connection);
        using var transaction = connection.BeginTransaction();
        SeedTemplateTabs(connection, transaction);
        var state = LoadTemplateTabs(connection, transaction);
        transaction.Commit();
        return state;
    }

    public void SaveCustomTemplateTabs(IReadOnlyList<TemplateTabRecord> tabs)
    {
        if (tabs is null)
            throw new ArgumentNullException(nameof(tabs));

        using var connection = Open();
        EnsureTemplateTabs(connection);
        using var transaction = connection.BeginTransaction();
        SeedTemplateTabs(connection, transaction);
        connection.Execute(
            """
            DELETE FROM TemplateTabItem
            WHERE TabId IN (SELECT Id FROM TemplateTab WHERE IsDefaults = 0)
            """,
            transaction: transaction);
        connection.Execute(
            "DELETE FROM TemplateTab WHERE IsDefaults = 0",
            transaction: transaction);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tab in tabs)
        {
            if (tab is null || tab.IsDefaults)
                continue;

            var id = tab.Id ?? "";
            var name = (tab.Name ?? "").Trim();
            if (id.Length == 0 || name.Length == 0 || !seen.Add(id))
                continue;

            connection.Execute(
                """
                INSERT INTO TemplateTab (Id, Name, IsDefaults, SortOrder, Exclude)
                VALUES (@Id, @Name, 0, @SortOrder, @Exclude)
                """,
                new
                {
                    Id = id,
                    Name = name,
                    SortOrder = tab.SortOrder,
                    Exclude = tab.Exclude ? 1 : 0
                },
                transaction);
            WriteTemplateItems(connection, transaction, id, tab.Items);
        }

        transaction.Commit();
    }

    public ToolTemplate CopyLinear(IReadOnlyDictionary<string, string> values)
    {
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        values.TryGetValue(ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var name = typed.Length == 0 ? ToolTemplate.LinearName : typed;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = ReadScaffoldBag(connection, transaction);
        var copy = new ToolTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = ToolTemplate.LinearKind,
            Name = name,
            SourceId = ToolTemplate.LinearDefaultId,
            IsDefault = 0
        };
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault)
            """,
            copy,
            transaction);
        foreach (var seed in Seeds())
        {
            ScaffoldBag row;
            if (stored.TryGetValue(seed.Key, out var text) && TryUnpack(text, out var unpacked))
                row = unpacked;
            else
                row = new ScaffoldBag();

            if (values.TryGetValue(seed.Key, out var edited))
                row.Value = edited ?? "";

            connection.Execute(
                """
                INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                VALUES (@ToolId, @PropertyKey, @Value)
                """,
                new
                {
                    ToolId = copy.Id,
                    PropertyKey = seed.Key,
                    Value = Pack(row)
                },
                transaction);
        }

        transaction.Commit();
        return copy;
    }

    private static void EnsureTemplateTabs(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS TemplateTab (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL,
                IsDefaults INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL,
                Exclude INTEGER NOT NULL DEFAULT 0
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS TemplateTabItem (
                TabId TEXT NOT NULL,
                ToolId TEXT NOT NULL,
                FolderId TEXT NOT NULL,
                Name TEXT NOT NULL,
                ParentId TEXT NOT NULL,
                SortOrder INTEGER NOT NULL,
                PRIMARY KEY (TabId, ToolId, FolderId)
            )
            """);
        var exclude = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('TemplateTab') WHERE name = 'Exclude'");
        if (exclude == 0)
        {
            connection.Execute(
                "ALTER TABLE TemplateTab ADD COLUMN Exclude INTEGER NOT NULL DEFAULT 0");
        }

        RequireColumns(connection, null, "TemplateTab", "Id", "Name", "IsDefaults", "SortOrder", "Exclude");
        RequireColumns(
            connection,
            null,
            "TemplateTabItem",
            "TabId",
            "ToolId",
            "FolderId",
            "Name",
            "ParentId",
            "SortOrder");
    }

    private static void SeedTemplateTabs(SqliteConnection connection, SqliteTransaction transaction)
    {
        var defaultsId = connection.QuerySingleOrDefault<string>(
            """
            SELECT Id
            FROM TemplateTab
            WHERE IsDefaults <> 0
            ORDER BY SortOrder, Id
            LIMIT 1
            """,
            transaction: transaction);
        if (string.IsNullOrEmpty(defaultsId))
        {
            defaultsId = DefaultsTabId;
            connection.Execute(
                """
                INSERT INTO TemplateTab (Id, Name, IsDefaults, SortOrder, Exclude)
                VALUES (@Id, @Name, 1, 0, 0)
                """,
                new { Id = DefaultsTabId, Name = DefaultsTabName },
                transaction);
        }
        else
        {
            connection.Execute(
                """
                UPDATE TemplateTab
                SET Name = @Name
                WHERE Id = @Id
                """,
                new { Id = defaultsId, Name = DefaultsTabName },
                transaction);
        }

        var placed = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM TemplateTabItem
            WHERE TabId = @TabId AND ToolId = @ToolId
            """,
            new { TabId = defaultsId, ToolId = ToolTemplate.LinearDefaultId },
            transaction);
        if (placed != 0)
            return;

        var sort = connection.ExecuteScalar<long>(
            """
            SELECT COALESCE(MAX(SortOrder), -1)
            FROM TemplateTabItem
            WHERE TabId = @TabId AND ParentId = ''
            """,
            new { TabId = defaultsId },
            transaction);
        connection.Execute(
            """
            INSERT INTO TemplateTabItem (TabId, ToolId, FolderId, Name, ParentId, SortOrder)
            VALUES (@TabId, @ToolId, '', '', '', @SortOrder)
            """,
            new
            {
                TabId = defaultsId,
                ToolId = ToolTemplate.LinearDefaultId,
                SortOrder = sort + 1
            },
            transaction);
    }

    private static TemplateTabsState LoadTemplateTabs(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        var show = connection.QuerySingleOrDefault<string>(
            "SELECT Value FROM Preference WHERE Key = @Key",
            new { Key = ShowDefaultsTabKey },
            transaction);
        var tabs = connection.Query<TabRow>(
            """
            SELECT Id, Name, IsDefaults, SortOrder, Exclude
            FROM TemplateTab
            ORDER BY SortOrder, Id
            """,
            transaction: transaction).ToList();
        var items = connection.Query<ItemRow>(
            """
            SELECT
                i.TabId,
                i.ToolId,
                i.FolderId,
                i.Name,
                i.ParentId,
                i.SortOrder,
                IFNULL(t.Kind, '') AS Kind,
                IFNULL(t.Name, '') AS ToolName,
                IFNULL(t.SourceId, '') AS SourceId,
                IFNULL(t.IsDefault, 0) AS ToolIsDefault
            FROM TemplateTabItem AS i
            LEFT JOIN ToolTemplate AS t ON t.Id = i.ToolId AND i.ToolId <> ''
            """,
            transaction: transaction).ToList();
        var byTab = new Dictionary<string, List<TemplateTabItemRecord>>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var toolId = item.ToolId ?? "";
            var folderId = item.FolderId ?? "";
            if (toolId.Length == 0 && folderId.Length == 0)
                continue;

            if (toolId.Length > 0 && string.IsNullOrEmpty(item.Kind))
                continue;

            if (!byTab.TryGetValue(item.TabId ?? "", out var list))
            {
                list = new List<TemplateTabItemRecord>();
                byTab[item.TabId ?? ""] = list;
            }

            var record = new TemplateTabItemRecord
            {
                ToolId = toolId,
                FolderId = toolId.Length > 0 ? "" : folderId,
                Name = toolId.Length > 0 ? "" : (item.Name ?? ""),
                ParentId = item.ParentId ?? "",
                SortOrder = (int)item.SortOrder
            };
            if (toolId.Length > 0)
            {
                record.Tool = new ToolTemplate
                {
                    Id = toolId,
                    Kind = item.Kind ?? "",
                    Name = item.ToolName ?? "",
                    SourceId = item.SourceId ?? "",
                    IsDefault = item.ToolIsDefault
                };
            }

            list.Add(record);
        }

        var state = new TemplateTabsState
        {
            ShowDefaults = string.Equals(show, "1", StringComparison.Ordinal)
        };
        foreach (var tab in tabs)
        {
            var id = tab.Id ?? "";
            var record = new TemplateTabRecord
            {
                Id = id,
                Name = tab.IsDefaults != 0 ? DefaultsTabName : (tab.Name ?? ""),
                IsDefaults = tab.IsDefaults != 0,
                SortOrder = (int)tab.SortOrder,
                Exclude = tab.Exclude == 1
            };
            if (byTab.TryGetValue(id, out var tabItems))
                record.Items = tabItems;

            state.Tabs.Add(record);
        }

        return state;
    }

    private static void WriteTemplateItems(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tabId,
        IReadOnlyList<TemplateTabItemRecord>? items)
    {
        if (items is null)
            return;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is null)
                continue;

            var toolId = item.ToolId ?? "";
            var folderId = item.FolderId ?? "";
            var tool = toolId.Length > 0;
            var folder = folderId.Length > 0;
            if (tool == folder)
                continue;

            var key = toolId.Length > 0 ? "t:" + toolId : "f:" + folderId;
            if (!seen.Add(key))
                continue;

            connection.Execute(
                """
                INSERT INTO TemplateTabItem (TabId, ToolId, FolderId, Name, ParentId, SortOrder)
                VALUES (@TabId, @ToolId, @FolderId, @Name, @ParentId, @SortOrder)
                """,
                new
                {
                    TabId = tabId,
                    ToolId = toolId,
                    FolderId = folderId,
                    Name = toolId.Length > 0 ? "" : (item.Name ?? ""),
                    ParentId = item.ParentId ?? "",
                    SortOrder = item.SortOrder
                },
                transaction);
        }
    }

    private sealed class TabRow
    {
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";

        public long IsDefaults { get; set; }

        public long SortOrder { get; set; }

        public long Exclude { get; set; }
    }

    private sealed class ItemRow
    {
        public string TabId { get; set; } = "";

        public string ToolId { get; set; } = "";

        public string FolderId { get; set; } = "";

        public string Name { get; set; } = "";

        public string ParentId { get; set; } = "";

        public long SortOrder { get; set; }

        public string Kind { get; set; } = "";

        public string ToolName { get; set; } = "";

        public string SourceId { get; set; } = "";

        public long ToolIsDefault { get; set; }
    }
}
