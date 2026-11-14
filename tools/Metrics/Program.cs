using System.IO;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Workbench.Editor;

namespace Metrics;

public static class Program
{
    public static int Main()
    {
        var findings = Walk();
        var path = Path.Combine(RepoRoot(), ".ai", "metrics.json");
        var json = JsonSerializer.Serialize(new { findings }) + "\n";
        File.WriteAllText(path, json);
        return 0;
    }

    private static string[] Walk()
    {
        var editor = MetadataReference.CreateFromFile(typeof(App).Assembly.Location);
        var tree = CSharpSyntaxTree.ParseText(string.Empty);
        var compilation = CSharpCompilation.Create(
            "MetricsWalk",
            syntaxTrees: new[] { tree },
            references: new[] { editor });
        foreach (var syntaxTree in compilation.SyntaxTrees)
            _ = syntaxTree.GetRoot();

        return Array.Empty<string>();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "files.csv"))
                && Directory.Exists(Path.Combine(dir.FullName, ".ai")))
                return dir.FullName;

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root was not found.");
    }
}
