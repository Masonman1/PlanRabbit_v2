using Workbench.Data;
using Workbench.Domain;
using Workbench.Editor;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class FormulaDisplayTests
{
    [Fact]
    public static void DisplayedNumberUsesRoundPlacesAndUnknownFunctionsStayBlank()
    {
        Assert.Equal("#112233", ShowKind("Color", "#112233", 2, AppCatalog.TypeColor));
        Assert.Equal("hello", ShowKind("Note", "hello", 2, AppCatalog.TypeMemo));
        Assert.Equal("1", ShowKind("Flag", "1", 2, AppCatalog.TypeCheckBox));
        Assert.Equal("1.235", Show("Qty", "1.23456", 3));
        Assert.Equal("1.235", NumberField.Present("1.23456", "1.23456", 3));
        Assert.Equal("1.23", Show("Qty", "Round(1.23456, 2)", 3));
        Assert.Equal("2", Show("Qty", "Round(1.5)", 3));
        Assert.Equal("1", Show("Qty", "Round(Round(1.239, 2))", 4));
        Assert.Equal("2.24", Show("Qty", "1+Round(1.239, 2)", 0));
        Assert.Equal("", Show("Qty", "RoundUp(1.2)", 3));
        Assert.Equal("3", Show("Qty", "1+2", 0));
        Assert.Equal("11", Show("Qty", "10.5", 0));
        Assert.Equal("Linear", ShowText("Name", "Linear", 3));
        var pair = FormulaMath.Results(
            new (string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)[]
            {
                ("A", "Round(1.239, 1)", "", "", AppCatalog.TypeNumber, 4),
                ("B", "[A]+0.111", "", "", AppCatalog.TypeNumber, 3)
            },
            GeometryPrimitive.Target.Empty,
            "");
        Assert.Equal("1.2", pair["A"]);
        Assert.Equal("1.311", pair["B"]);
        Assert.Equal("12.3 FT", NumberField.Present("12.3 FT", "1.23456", 3));
    }

    private static string Show(string name, string? formula, int places)
    {
        return ShowKind(name, formula, places, AppCatalog.TypeNumber);
    }

    private static string ShowText(string name, string? formula, int places)
    {
        return ShowKind(name, formula, places, AppCatalog.TypeText);
    }

    private static string ShowKind(string name, string? formula, int places, string type)
    {
        IReadOnlyList<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> rows =
            new (string?, string?, string?, string?, string?, int)[]
            {
                (name, formula, "", "", type, places)
            };
        var results = FormulaMath.Results(rows, GeometryPrimitive.Target.Empty, "");
        return results[name];
    }
}
