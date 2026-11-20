using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView : UserControl
{
    public DeveloperView()
    {
        InitializeComponent();
        AttachLayerGrid();
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadLayers();
    }

    private void LoadLayers()
    {
        LayerList.ItemsSource = ReadLayers();
    }

    private static IReadOnlyList<string> ReadLayers()
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = AppCatalog.DefaultPath(),
                Mode = SqliteOpenMode.ReadOnly
            };
            using var connection = new SqliteConnection(builder.ConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Name
                FROM PropertyLayer
                ORDER BY SortOrder
                """;
            using var reader = command.ExecuteReader();
            var names = new List<string>();
            while (reader.Read())
                names.Add(reader.GetString(0));

            return names;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return Array.Empty<string>();
        }
    }
}
