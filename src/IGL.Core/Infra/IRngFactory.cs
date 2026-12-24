namespace IGL.Core.Infra;

public interface IRngFactory
{
    IRng Create(ulong seed);
}
