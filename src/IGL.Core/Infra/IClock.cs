namespace IGL.Core.Infra;

/// <summary>Logic seconds since the last session reset. Never wall-clock time.</summary>
public interface IClock
{
    double Now { get; }
}
