using System;
using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Player-facing text by ID. Code refers to the constants, never to literal text.</summary>
public static partial class Strings
{
    private static readonly Dictionary<string, string> Table = Build();

    public static IReadOnlyCollection<string> Ids => Table.Keys;

    /// <summary>Text for an ID, including voice-line captions. Placeholders like {score} are left in.</summary>
    public static string Get(string id) => Table[id];

    public static string Format(string id, params (string Name, string Value)[] values)
    {
        string text = Get(id);
        foreach (var (name, value) in values)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    private static Dictionary<string, string> Build()
    {
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        AddScreen(table);
        AddNames(table);
        AddUi(table);
        AddSpeech(table);
        foreach (var line in VoiceLines.All)
        {
            table.Add(line.Id, line.Text);
        }

        return table;
    }
}
