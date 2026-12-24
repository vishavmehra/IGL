using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Config;

namespace IGL.Core.Leaderboard;

public static class InitialsFilter
{
    // Initials are shown on a public screen, so this errs towards blocking; common names (ANU, BOB, DAS) stay.
    private static readonly HashSet<string> Blocked = new(StringComparer.Ordinal)
    {
        // profanity and sexual terms
        "ASS", "AZZ", "ARS", "CUM", "KUM", "CNT", "COK", "COC", "KOK", "CUK", "DIK", "DIC", "DCK",
        "FUC", "FUK", "FCK", "FUQ", "FUX", "FKU", "FKN", "PHK", "GFY", "WTF", "SHT", "SHI", "PIS", "PSS",
        "JIZ", "JZZ", "SEX", "XXX", "TIT", "VAG", "VAJ", "PUS", "FAP", "SLT", "TWT", "HOE", "HOR", "WHR",
        // slurs and hate
        "FAG", "FGT", "GAY", "DYK", "NIG", "NGR", "NGA", "NGG", "KKK", "KYS", "NAZ", "JEW", "JAP",
        "NIP", "KIK", "KYK", "WOG", "WOP", "PKI",
    };

    public static string Normalise(string raw, Balance cfg) =>
        new((raw ?? "").Select(char.ToUpperInvariant).Where(IsInitialChar).Take(cfg.InitialsLength).ToArray());

    public static bool IsAllowed(string initials, Balance cfg)
    {
        if (string.IsNullOrEmpty(initials) || initials.Length > cfg.InitialsLength) return false;
        if (!initials.All(IsInitialChar)) return false;
        return !Blocked.Contains(new string(initials.Select(Unleet).ToArray()));
    }

    internal static bool IsInitialChar(char c) => c is >= 'A' and <= 'Z' or >= '0' and <= '9';

    private static char Unleet(char c) => c switch
    {
        '0' => 'O',
        '1' => 'I',
        '3' => 'E',
        '4' => 'A',
        '5' => 'S',
        _ => c,
    };
}
