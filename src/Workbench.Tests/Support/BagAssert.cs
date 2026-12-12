using System.Globalization;
using Workbench.Data;
using Workbench.Domain;
using Xunit;

namespace Workbench.Tests.Support;

public static class BagAssert
{
    public static void AssertGeometryCopy(
        IReadOnlyList<PropertyRecord> source,
        IReadOnlyList<PropertyRecord> bag,
        string name,
        string color,
        IReadOnlyList<string> primitives)
    {
        var expected = Index(source, skipPrimitives: true);
        var actual = Index(bag, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == AppCatalog.ScaffoldName ? name
                : pair.Key == AppCatalog.ScaffoldColor ? color
                : pair.Value.Formula;
            AssertCopiedColumns(pair.Value, actual[pair.Key], formula);
            Assert.Equal(pair.Value.Type, actual[pair.Key].Type);
            Assert.Equal(pair.Value.DecimalPlaces, actual[pair.Key].DecimalPlaces);
        }

        foreach (var primitive in primitives)
            Assert.False(actual.ContainsKey(primitive), primitive);
    }

    public static void AssertToolBagMatchesType(
        IReadOnlyList<PropertyRecord> typeRows,
        IReadOnlyList<PropertyRecord> toolRows,
        string nameFormula)
    {
        var expected = Index(typeRows, skipPrimitives: false);
        var actual = Index(toolRows, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == AppCatalog.ScaffoldName ? nameFormula : pair.Value.Formula;
            var row = actual[pair.Key];
            AssertCopiedColumns(pair.Value, row, formula);
            Assert.Equal(pair.Value.ValueType, row.ValueType);
            Assert.Equal(pair.Value.Type, row.Type);
            Assert.Equal(pair.Value.DecimalPlaces, row.DecimalPlaces);
            Assert.Equal(pair.Value.Hidden, row.Hidden);
            Assert.Equal(pair.Value.InputCondition, row.InputCondition);
            Assert.Equal(pair.Value.FormPlacement, row.FormPlacement);
            AssertFormColumns(pair.Value, row);
        }
    }

    public static void AssertFinalGeometry(
        IReadOnlyList<PropertyRecord> typeRows,
        IReadOnlyList<PropertyRecord> bag,
        string name,
        string color,
        string description,
        string itemLabel,
        string descriptionLabel,
        IReadOnlyList<string> primitives)
    {
        var expected = Index(typeRows, skipPrimitives: true);
        var actual = Index(bag, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = FormulaForBag(pair.Key, pair.Value.Formula, name, color, description, itemLabel, descriptionLabel);
            AssertCopiedColumns(pair.Value, actual[pair.Key], formula);
            Assert.Equal(pair.Value.Type, actual[pair.Key].Type);
            Assert.Equal(pair.Value.DecimalPlaces, actual[pair.Key].DecimalPlaces);
        }

        foreach (var primitive in primitives)
            Assert.False(actual.ContainsKey(primitive), primitive);
    }

    public static void AssertFinalToolBag(
        IReadOnlyList<PropertyRecord> typeRows,
        IReadOnlyList<PropertyRecord> toolRows,
        string itemLabel,
        string itemFormula,
        string toolLabel,
        string toolFormula,
        string nameFormula)
    {
        var expected = Index(typeRows, skipPrimitives: false);
        var actual = Index(toolRows, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == itemLabel ? itemFormula
                : pair.Key == toolLabel ? toolFormula
                : pair.Key == AppCatalog.ScaffoldName ? nameFormula
                : pair.Value.Formula;
            var row = actual[pair.Key];
            AssertCopiedColumns(pair.Value, row, formula);
            Assert.Equal(pair.Value.ValueType, row.ValueType);
            Assert.Equal(pair.Value.Type, row.Type);
            Assert.Equal(pair.Value.DecimalPlaces, row.DecimalPlaces);
            Assert.Equal(pair.Value.Hidden, row.Hidden);
            Assert.Equal(pair.Value.InputCondition, row.InputCondition);
            Assert.Equal(pair.Value.FormPlacement, row.FormPlacement);
            AssertFormColumns(pair.Value, row);
        }
    }

    public static void AssertIdentity(GeometryInstance instance, string id, string toolId, string type, int sections)
    {
        Assert.Equal(id, instance.Id);
        Assert.Equal(toolId, instance.ToolId);
        Assert.Equal(type, instance.Type);
        Assert.Equal(sections, instance.Sections.Count);
    }

    public static GeometryInstance RequireInstance(IReadOnlyList<GeometryInstance> instances, string id)
    {
        GeometryInstance? found = null;
        foreach (var instance in instances)
        {
            if (!string.Equals(instance.Id, id, StringComparison.Ordinal))
                continue;

            Assert.True(found is null, id);
            found = instance;
        }

        Assert.True(found is not null, id);
        return found!;
    }

    public static PropertyRecord RequireLabel(IReadOnlyList<PropertyRecord> rows, string group, string label)
    {
        PropertyRecord? found = null;
        foreach (var row in rows)
        {
            if (!string.Equals(row.Group, group, StringComparison.Ordinal) || !string.Equals(row.Name, label, StringComparison.Ordinal))
                continue;

            Assert.True(found is null, label);
            found = row;
        }

        Assert.True(found is not null, label);
        return found!;
    }

    public static List<PropertyRecord> Snapshot(IReadOnlyList<PropertyRecord> rows)
    {
        var copy = new List<PropertyRecord>(rows.Count);
        foreach (var row in rows)
            copy.Add(Copy(row));

        return copy;
    }

    public static List<PropertyRecord> WithFormula(IReadOnlyList<PropertyRecord> rows, string group, string label, string formula)
    {
        var copy = new List<PropertyRecord>(rows.Count);
        var found = false;
        foreach (var row in rows)
        {
            var next = Copy(row);
            if (string.Equals(next.Group, group, StringComparison.Ordinal) && string.Equals(next.Name, label, StringComparison.Ordinal))
            {
                next.Formula = formula;
                found = true;
            }

            copy.Add(next);
        }

        Assert.True(found, label);
        return copy;
    }

    public static PropertyRecord Copy(PropertyRecord row)
    {
        return new PropertyRecord
        {
            Group = row.Group,
            AdvancedGroup = row.AdvancedGroup,
            InputUnits = row.InputUnits,
            Name = row.Name,
            ValueType = row.ValueType,
            Formula = row.Formula,
            Input = row.Input,
            InputCondition = row.InputCondition,
            Units = row.Units,
            OrderIndex = row.OrderIndex,
            FormPlacement = row.FormPlacement,
            OnForm = row.OnForm,
            FormOrder = row.FormOrder,
            FormWidth = row.FormWidth,
            FormHeight = row.FormHeight,
            FormX = row.FormX,
            FormY = row.FormY,
            FormLabelGap = row.FormLabelGap,
            FormLeadingGap = row.FormLeadingGap,
            Type = row.Type,
            DecimalPlaces = row.DecimalPlaces,
            Hidden = row.Hidden,
            Locked = row.Locked
        };
    }

    public static string Describe(IReadOnlyList<PropertyRecord> rows)
    {
        var lines = new List<string>(rows.Count);
        foreach (var row in rows)
        {
            lines.Add(string.Join(
                "|",
                row.Group,
                row.Name,
                row.Formula,
                row.ValueType,
                row.InputUnits,
                row.Units,
                row.InputCondition,
                row.FormPlacement,
                row.OnForm.ToString(CultureInfo.InvariantCulture),
                row.FormOrder.ToString(CultureInfo.InvariantCulture),
                row.FormWidth,
                row.FormHeight,
                row.FormX,
                row.FormY,
                row.FormLabelGap,
                row.FormLeadingGap,
                row.Type,
                row.DecimalPlaces.ToString(CultureInfo.InvariantCulture),
                row.Hidden.ToString(CultureInfo.InvariantCulture),
                row.AdvancedGroup,
                row.Input.ToString(CultureInfo.InvariantCulture),
                row.OrderIndex.ToString(CultureInfo.InvariantCulture),
                row.Locked ? "1" : "0"));
        }

        lines.Sort(StringComparer.Ordinal);
        return string.Join("\n", lines);
    }

    private static string FormulaForBag(
        string label,
        string sourceFormula,
        string name,
        string color,
        string description,
        string itemLabel,
        string descriptionLabel)
    {
        if (label == AppCatalog.ScaffoldName)
            return name;

        if (label == AppCatalog.ScaffoldColor)
            return color;

        if (label == itemLabel)
            return "";

        if (label == descriptionLabel)
            return description;

        return sourceFormula;
    }

    private static void AssertFormColumns(PropertyRecord source, PropertyRecord row)
    {
        Assert.Equal(source.OnForm, row.OnForm);
        Assert.Equal(source.FormOrder, row.FormOrder);
        Assert.Equal(source.FormWidth, row.FormWidth);
        Assert.Equal(source.FormHeight, row.FormHeight);
        Assert.Equal(source.FormX, row.FormX);
        Assert.Equal(source.FormY, row.FormY);
        Assert.Equal(source.FormLabelGap, row.FormLabelGap);
        Assert.Equal(source.FormLeadingGap, row.FormLeadingGap);
    }

    private static void AssertCopiedColumns(PropertyRecord source, PropertyRecord bag, string formula)
    {
        Assert.True(string.Equals(formula, bag.Formula, StringComparison.Ordinal), bag.Name + " formula");
        Assert.True(string.Equals(source.InputUnits, bag.InputUnits, StringComparison.Ordinal), bag.Name + " input units");
        Assert.True(string.Equals(source.Units, bag.Units, StringComparison.Ordinal), bag.Name + " units");
        Assert.True(source.Locked == bag.Locked, bag.Name + " locked");
        Assert.True(source.Input == bag.Input, bag.Name + " input");
        Assert.True(string.Equals(source.AdvancedGroup, bag.AdvancedGroup, StringComparison.Ordinal), bag.Name + " group");
        Assert.True(source.OrderIndex == bag.OrderIndex, bag.Name + " order " + source.OrderIndex + " " + bag.OrderIndex);
    }

    private static Dictionary<string, PropertyRecord> Index(IReadOnlyList<PropertyRecord> rows, bool skipPrimitives)
    {
        var index = new Dictionary<string, PropertyRecord>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (skipPrimitives && GeometryPrimitive.Is(row.Name))
                continue;

            Assert.False(index.ContainsKey(row.Name), row.Name);
            index[row.Name] = row;
        }

        return index;
    }
}
