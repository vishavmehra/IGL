namespace IGL.Game.Speech.Engine;

/// <summary>What the pipeline reports. Times are the wall-clock seconds passed in as "now".</summary>
public abstract record PipelineEvent;

/// <summary>Speech started, with the button up or down.</summary>
public sealed record OnsetHeard(double At) : PipelineEvent;

public sealed record PhraseHeard(int Utterance, double OnsetAt, string Text, float Confidence) : PipelineEvent;

public sealed record Calibrated(double FloorDb) : PipelineEvent;
