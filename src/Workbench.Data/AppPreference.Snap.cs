using Workbench.Domain;

namespace Workbench.Data;

public partial class AppPreference
{
    public const string SnapPointsKey = "snap-points";

    public bool ReadSnap()
    {
        var value = Read(SnapPointsKey)?.Value;
        if (value is null)
            return false;

        return value != "0";
    }

    public void WriteSnap(bool on)
    {
        Write(new Preference
        {
            Key = SnapPointsKey,
            Value = on ? "1" : "0"
        });
    }
}
