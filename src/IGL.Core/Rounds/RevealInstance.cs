namespace IGL.Core.Rounds;

/// <summary>A reveal that has been shown. ShownAt is session logic time, the same base as input timestamps.</summary>
public sealed record RevealInstance(RevealEvent Source, int Id, double ShownAt, bool Called)
{
    public double HiddenAt => ShownAt + Source.Window;
}
