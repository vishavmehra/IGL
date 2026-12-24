using System.Collections.Generic;

namespace IGL.Core.Session;

/// <summary>
/// One tick's output. Speech results are bucketed because several utterances can land in one tick and
/// views rely on the order utterances, scoring, orders, squad.
/// </summary>
internal sealed class TickEvents
{
    public List<GameEvent> All { get; } = new();
    public List<GameEvent> Heard { get; } = new();
    public List<GameEvent> Scored { get; } = new();
    public List<GameEvent> Orders { get; } = new();
    public List<GameEvent> Plans { get; } = new();
    public List<GameEvent> Lines { get; } = new();

    public void FlushSpeech()
    {
        foreach (List<GameEvent> bucket in new[] { Heard, Scored, Orders, Plans, Lines })
        {
            All.AddRange(bucket);
            bucket.Clear();
        }
    }
}
