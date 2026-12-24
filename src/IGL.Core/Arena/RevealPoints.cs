using System;
using System.Collections.Generic;

namespace IGL.Core.Arena;

/// <summary>Authored silhouette positions, never random, so a reveal cannot sit on a zone boundary.</summary>
public static class RevealPoints
{
    // Indexed by ZoneId. The first point is the one a single silhouette uses. Corridors stack along
    // their long axis and stay clear of the label at the top.
    private static readonly IReadOnlyList<ArenaPoint>[] Points =
    {
        Zone(new(330, 270), new(330, 330), new(330, 210), new(330, 390)),     // A_LONG
        Zone(new(560, 470), new(600, 425), new(520, 515), new(640, 385)),     // A_SHORT
        Zone(new(380, 740), new(310, 740), new(450, 740), new(380, 800)),     // A_SITE
        Zone(new(960, 600), new(890, 600), new(1030, 600), new(960, 515)),    // MID
        Zone(new(960, 275), new(915, 275), new(1005, 275), new(960, 320)),    // TOWER
        Zone(new(1290, 595), new(1235, 595), new(1345, 595), new(1290, 645)), // GARDEN
        Zone(new(1590, 270), new(1590, 330), new(1590, 210), new(1590, 390)), // B_MAIN
        Zone(new(1540, 740), new(1470, 740), new(1610, 740), new(1540, 800)), // B_SITE
        Zone(new(1760, 500), new(1760, 550), new(1760, 450), new(1760, 600)), // VENT
    };

    public static IReadOnlyList<ArenaPoint> For(ZoneId zone) => Points[(int)zone];

    private static IReadOnlyList<ArenaPoint> Zone(params ArenaPoint[] points) => Array.AsReadOnly(points);
}
