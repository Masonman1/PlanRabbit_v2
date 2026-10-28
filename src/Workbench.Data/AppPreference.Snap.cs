namespace Workbench.Data;

public partial class AppPreference
{
    public const string SnapPointsKey = "snap-points";

    public bool ReadSnap()
    {
        return Read(SnapPointsKey).Value != "0";
    }
}
