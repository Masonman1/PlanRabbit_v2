namespace Workbench.Domain;

public enum GeometryPhase
{
    Idle,
    Armed,
    Recording
}

public static class GeometryPhaseRead
{
    public static GeometryPhase Read(GeometryFacts facts)
    {
        if (facts.Draft.Open && facts.Draft.Points.Count >= 2)
            return GeometryPhase.Recording;

        if (facts.Tool.Armed)
            return GeometryPhase.Armed;

        return GeometryPhase.Idle;
    }
}
