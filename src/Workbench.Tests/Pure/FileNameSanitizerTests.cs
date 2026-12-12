using Workbench.Data;
using Xunit;

namespace Workbench.Tests.Pure;

public static class FileNameSanitizerTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\r\n")]
    [InlineData(" \t \r\n ")]
    public static void EmptyOrWhitespaceBecomesPage(string name)
    {
        Assert.Equal("page", FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData('<')]
    [InlineData('>')]
    [InlineData(':')]
    [InlineData('"')]
    [InlineData('/')]
    [InlineData('\\')]
    [InlineData('|')]
    [InlineData('?')]
    [InlineData('*')]
    [InlineData('\t')]
    [InlineData('\n')]
    [InlineData('\r')]
    [InlineData('\u0000')]
    [InlineData('\u0001')]
    [InlineData('\u001F')]
    public static void DroppedAndControlCharactersCollapseToASingleSpace(char dropped)
    {
        Assert.Equal("a b", FileNameSanitizer.Sanitize("a" + dropped + "b"));
    }

    [Theory]
    [InlineData("file.", "file")]
    [InlineData("file...", "file")]
    [InlineData("file. ", "file")]
    [InlineData("file .", "file")]
    [InlineData("file. .", "file")]
    [InlineData("a.b.", "a.b")]
    [InlineData("a.b...", "a.b")]
    [InlineData(" file.", "file")]
    [InlineData(".", "page")]
    [InlineData("...", "page")]
    [InlineData(" . ", "page")]
    public static void TrailingSpacesAndPeriodsAreStripped(string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("con")]
    [InlineData("Con")]
    [InlineData("PRN")]
    [InlineData("prn")]
    [InlineData("AUX")]
    [InlineData("aux")]
    [InlineData("NUL")]
    [InlineData("nul")]
    [InlineData("COM1")]
    [InlineData("COM2")]
    [InlineData("COM3")]
    [InlineData("COM4")]
    [InlineData("COM5")]
    [InlineData("COM6")]
    [InlineData("COM7")]
    [InlineData("COM8")]
    [InlineData("COM9")]
    [InlineData("com1")]
    [InlineData("com9")]
    [InlineData("LPT1")]
    [InlineData("LPT2")]
    [InlineData("LPT3")]
    [InlineData("LPT4")]
    [InlineData("LPT5")]
    [InlineData("LPT6")]
    [InlineData("LPT7")]
    [InlineData("LPT8")]
    [InlineData("LPT9")]
    [InlineData("lpt1")]
    [InlineData("lpt9")]
    public static void ReservedNamesGainATrailingUnderscore(string name)
    {
        Assert.Equal(name + "_", FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData("CON.", "CON_")]
    [InlineData("con.", "con_")]
    [InlineData("PRN...", "PRN_")]
    [InlineData("AUX ", "AUX_")]
    [InlineData(" NUL", "NUL_")]
    [InlineData("COM1.", "COM1_")]
    [InlineData("LPT9...", "LPT9_")]
    public static void ReservedNamesAfterStrippingGainATrailingUnderscore(string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData("COM0", "COM0")]
    [InlineData("COM10", "COM10")]
    [InlineData("COM", "COM")]
    [InlineData("LPT0", "LPT0")]
    [InlineData("LPT10", "LPT10")]
    [InlineData("LPT", "LPT")]
    [InlineData("CON.txt", "CON.txt")]
    [InlineData("CON_", "CON_")]
    [InlineData("page", "page")]
    public static void NamesOutsideTheReservedSetStayBare(string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData("a<<b", "a b")]
    [InlineData("a<>b", "a b")]
    [InlineData("a<><>b", "a b")]
    [InlineData("a  b", "a b")]
    [InlineData("a \t\n\r b", "a b")]
    [InlineData("a<> :\"/\\|?*b", "a b")]
    [InlineData("a<b>c:d\"e/f\\g|h?i*j", "a b c d e f g h i j")]
    [InlineData("<>a<>", "a")]
    [InlineData("<>:\"/\\|?*", "page")]
    public static void MultipleDroppedRunsBecomeOneSpace(string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name));
    }

    [Theory]
    [InlineData(1, "Cover", "1 Cover")]
    [InlineData(12, "North/South", "12 North South")]
    [InlineData(0, "", "0 page")]
    [InlineData(0, "   ", "0 page")]
    [InlineData(7, "CON", "7 CON_")]
    [InlineData(9, "plan.", "9 plan")]
    [InlineData(1000, "Sheet", "1000 Sheet")]
    [InlineData(3, "a<<b>>c", "3 a b c")]
    [InlineData(-1, "A", "-1 A")]
    public static void FolderLeafPrefixesTheNumberAndASpace(int number, string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.FolderLeaf(number, name));
    }
}
