namespace IGL.Core.Infra;

public sealed class SeededRngFactory : IRngFactory
{
    public IRng Create(ulong seed) => new SeededRng(seed);
}
