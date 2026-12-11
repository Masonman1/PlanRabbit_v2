using Workbench.Domain;

namespace Workbench.Data;

public partial class AppPreference
{
    public const string InvertKey = "invert";

    public bool ReadInvert()
    {
        return Read(InvertKey)?.Value == "1";
    }

    public void WriteInvert(bool on)
    {
        Write(new Preference
        {
            Key = InvertKey,
            Value = on ? "1" : "0"
        });
    }
}
