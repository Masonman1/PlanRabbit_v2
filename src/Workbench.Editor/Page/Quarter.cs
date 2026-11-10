namespace Workbench.Editor;

public static class Quarter
{
    public static int Snap(int degrees)
    {
        var rotation = degrees % 360;
        if (rotation < 0)
            rotation += 360;

        if (rotation == 90 || rotation == 180 || rotation == 270)
            return rotation;

        return 0;
    }
}
