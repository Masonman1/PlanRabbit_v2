using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Job;

public static class PageDeleteCascadeTests
{
    [Fact]
    public static void DeleteForRemovesThePageCascadeAndLeavesOtherPages()
    {
        using var workspace = new TempWorkspace("planrabbit-page-delete-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var folder = JobFolder.Create(workspace.Root, 1000, "Cascade");
        var databasePath = TempJob.DatabasePath(folder);
        Ingest.BlankPage(folder, "Gone", 1, 1, new Ingest.BlankScale(10, "gone-scale"));
        Ingest.BlankPage(folder, "Kept", 1, 1, new Ingest.BlankScale(20, "kept-scale"));
        Ingest.BlankPage(folder, "Anchor", 1, 1, new Ingest.BlankScale(30, "anchor-scale"));
        var gone = RequirePage(folder, "Gone");
        var kept = RequirePage(folder, "Kept");
        var anchor = RequirePage(folder, "Anchor");
        var goneTiff = FullTiff(folder, gone.FilePath);
        var keptTiff = FullTiff(folder, kept.FilePath);
        var anchorTiff = FullTiff(folder, anchor.FilePath);
        Assert.True(File.Exists(goneTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(goneTiff)));
        Assert.True(File.Exists(keptTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(keptTiff)));
        Assert.True(File.Exists(anchorTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(anchorTiff)));

        var onlyGone = WriteTakeoff(databasePath, catalogPath, "only-gone", "Only Gone");
        var shared = WriteTakeoff(databasePath, catalogPath, "shared", "Shared");
        var onlyKept = WriteTakeoff(databasePath, catalogPath, "only-kept", "Only Kept");
        WriteSection(databasePath, onlyGone, gone.Id);
        WriteSection(databasePath, shared, gone.Id);
        WriteSection(databasePath, shared, kept.Id);
        WriteSection(databasePath, onlyKept, kept.Id);
        var geometry = new GeometryStore(databasePath);
        Assert.Null(geometry.WritePageVisible(onlyGone.Id, gone.Id, true));
        Assert.Null(geometry.WritePageVisible(shared.Id, gone.Id, true));
        Assert.Null(geometry.WritePageVisible(shared.Id, kept.Id, true));
        Assert.Null(geometry.WritePageVisible(onlyKept.Id, kept.Id, true));
        Assert.Null(new PageOverlay().PlaceFor(folder, gone.Id, kept.Id, "#112233"));
        Assert.Null(new PageOverlay().PlaceFor(folder, kept.Id, anchor.Id, "#112233"));
        Assert.Null(new PageGroup().AddFor(folder, "Sheets", null, out var groupId));
        Assert.Null(new PageGroup().MovePageFor(folder, gone.Id, groupId));
        Assert.Null(new PageGroup().MovePageFor(folder, kept.Id, groupId));
        Assert.Null(new PageGroup().MovePageFor(folder, anchor.Id, groupId));
        new OpenTab().ReplaceFor(folder, new[]
        {
            new OpenTabRow { PageId = gone.Id, Active = true, Folders = new[] { "folder-gone" } },
            new OpenTabRow { PageId = kept.Id, Active = false, Folders = new[] { "folder-kept" } },
            new OpenTabRow { PageId = anchor.Id, Active = false, Folders = Array.Empty<string>() }
        });

        SqliteConnection.ClearAllPools();
        Assert.Null(new PageStore().DeleteFor(folder, gone.Id, false));
        SqliteConnection.ClearAllPools();

        Assert.DoesNotContain(new PageStore().ListFor(folder), page => page.Id == gone.Id);
        Assert.Null(new GeometryStore(databasePath).LoadInstance(onlyGone.Id));
        Assert.Empty(new GeometryStore(databasePath).ReadInstanceProperties(onlyGone.Id));
        Assert.DoesNotContain(new GeometryStore(databasePath).ReadPageVisible(), row => row.PageId == gone.Id);
        var sharedStored = new GeometryStore(databasePath).LoadInstance(shared.Id);
        Assert.NotNull(sharedStored);
        var sharedSection = Assert.Single(sharedStored.Sections);
        Assert.Equal(kept.Id, sharedSection.PageId);
        Assert.Equal(2, sharedSection.Points.Count);
        var sharedFlag = Assert.Single(sharedSection.EdgeFlags);
        Assert.True(sharedFlag.Flag);
        Assert.Equal("Shared", new GeometryStore(databasePath).ReadBagValue(shared.Id, AppCatalog.ScaffoldName));
        Assert.Contains(
            new GeometryStore(databasePath).ReadPageVisible(),
            row => row.InstanceId == shared.Id && row.PageId == kept.Id);
        var keptStored = new GeometryStore(databasePath).LoadInstance(onlyKept.Id);
        Assert.NotNull(keptStored);
        Assert.Equal(kept.Id, Assert.Single(keptStored.Sections).PageId);
        Assert.False(new PageStore().TryScaleFor(folder, gone.Id, out _, out _));
        Assert.True(new PageStore().TryScaleFor(folder, kept.Id, out var keptRate, out var keptCaption));
        Assert.Equal(20, keptRate);
        Assert.Equal("kept-scale", keptCaption);
        Assert.True(new PageStore().TryScaleFor(folder, anchor.Id, out var anchorRate, out var anchorCaption));
        Assert.Equal(30, anchorRate);
        Assert.Equal("anchor-scale", anchorCaption);
        var overlays = new PageOverlay().ListedFor(folder);
        Assert.DoesNotContain(overlays, row => row.HostPageId == gone.Id || row.SourcePageId == gone.Id);
        Assert.Contains(overlays, row => row.HostPageId == kept.Id && row.SourcePageId == anchor.Id);
        Assert.Contains(new PageGroup().ListFor(folder), row => row.Id == groupId && row.Name == "Sheets");
        var membership = new PageGroup().PagesFor(folder);
        Assert.DoesNotContain(membership, row => row.PageId == gone.Id);
        Assert.Contains(membership, row => row.PageId == kept.Id && row.GroupId == groupId);
        Assert.Contains(membership, row => row.PageId == anchor.Id && row.GroupId == groupId);
        var tabs = new OpenTab().ReadFor(folder);
        Assert.DoesNotContain(tabs, row => row.PageId == gone.Id);
        var keptTab = Assert.Single(tabs, row => row.PageId == kept.Id);
        Assert.Contains("folder-kept", keptTab.Folders);
        Assert.Contains(tabs, row => row.PageId == anchor.Id);
        Assert.True(File.Exists(goneTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(goneTiff)));
        Assert.True(File.Exists(keptTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(keptTiff)));
        Assert.True(File.Exists(anchorTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(anchorTiff)));
    }

    [Fact]
    public static void DeleteForDeletesTiffAndRawOnlyWhenTheFlagIsTrue()
    {
        using var workspace = new TempWorkspace("planrabbit-page-delete-tiff-");
        var folder = JobFolder.Create(workspace.Root, 1001, "Files");
        Ingest.BlankPage(folder, "Stay", 1, 1, null);
        Ingest.BlankPage(folder, "Remove", 1, 1, null);
        var stay = RequirePage(folder, "Stay");
        var remove = RequirePage(folder, "Remove");
        var stayTiff = FullTiff(folder, stay.FilePath);
        var removeTiff = FullTiff(folder, remove.FilePath);
        Assert.True(File.Exists(stayTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(stayTiff)));
        Assert.True(File.Exists(removeTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(removeTiff)));

        SqliteConnection.ClearAllPools();
        Assert.Null(new PageStore().DeleteFor(folder, stay.Id, false));
        SqliteConnection.ClearAllPools();
        Assert.DoesNotContain(new PageStore().ListFor(folder), page => page.Id == stay.Id);
        Assert.True(File.Exists(stayTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(stayTiff)));
        Assert.True(File.Exists(removeTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(removeTiff)));

        Assert.Null(new PageStore().DeleteFor(folder, remove.Id, true));
        SqliteConnection.ClearAllPools();
        Assert.False(File.Exists(removeTiff));
        Assert.False(File.Exists(Ingest.RawPalettePath(removeTiff)));
        Assert.True(File.Exists(stayTiff));
        Assert.True(File.Exists(Ingest.RawPalettePath(stayTiff)));
    }

    private static GeometryInstance WriteTakeoff(string databasePath, string catalogPath, string id, string name)
    {
        var instance = new GeometryInstance
        {
            Id = id,
            ToolId = ToolTemplate.LinearDefaultId,
            Type = ToolTemplate.LinearKind
        };
        var store = new GeometryStore(databasePath);
        store.WriteInstance(
            instance,
            name,
            "#112233",
            store.ReadInstanceSeed(instance, new AppCatalog(catalogPath)));
        return instance;
    }

    private static void WriteSection(string databasePath, GeometryInstance instance, string pageId)
    {
        var section = new GeometrySection { PageId = pageId };
        section.Points.Add(new GeometryPoint(0, 0, 0, 0));
        section.Points.Add(new GeometryPoint(0, 1, 10, 0));
        section.EdgeFlags.Add(new GeometryEdgeFlag(0, 0, true));
        new GeometryStore(databasePath).WriteSection(instance, section, null);
    }

    private static PageRenameRow RequirePage(string folder, string title)
    {
        PageRenameRow? found = null;
        foreach (var page in new PageStore().ListFor(folder))
        {
            if (!string.Equals(page.Title, title, StringComparison.Ordinal))
                continue;

            Assert.True(found is null, title);
            found = page;
        }

        Assert.True(found is not null, title);
        return found!;
    }

    private static string FullTiff(string folder, string filePath)
    {
        return Path.GetFullPath(Path.Combine(folder, filePath));
    }
}
