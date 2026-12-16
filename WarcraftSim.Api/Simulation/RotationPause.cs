namespace WarcraftSim.Api.Simulation;

public sealed record RotationPause(decimal Start, decimal End)
{
    internal static void Validate(List<RotationPause> pauses, decimal duration)
    {
        if (pauses is null || pauses.Count > 100)
            throw new ArgumentException("Specify up to 100 rotation pauses.");
        decimal previousEnd = 0;
        foreach (var pause in pauses)
        {
            if (pause is null || pause.Start < previousEnd || pause.End <= pause.Start || pause.End > duration)
                throw new ArgumentException("Rotation pauses must be ordered, non-overlapping and within the fight.");
            previousEnd = pause.End;
        }
    }
}
