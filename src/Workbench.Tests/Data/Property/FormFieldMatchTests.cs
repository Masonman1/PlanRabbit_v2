using Workbench.Data;
using Workbench.Editor;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class FormFieldMatchTests
{
    [Fact]
    public static void CatalogTypesMatchAndShortNamesDoNot()
    {
        Assert.True(ColorField.Matches(AppCatalog.TypeColor));
        Assert.True(BoolField.Matches(AppCatalog.TypeCheckBox));
        Assert.True(LineField.Matches(AppCatalog.TypeText));
        Assert.True(NumberField.Matches(AppCatalog.TypeNumber));
        Assert.True(MemoField.Matches(AppCatalog.TypeMemo));
        Assert.False(BoolField.Matches("bool"));
        Assert.False(ColorField.Matches("color"));
        Assert.False(MemoField.Matches("memo"));
    }
}
