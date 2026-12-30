namespace POS.Client.Helpers;

/// <summary>The widths one column can be drawn at, widest first.</summary>
/// <param name="Preferred">Everything on one line.</param>
/// <param name="Comfort">Cells on one line; only the header may wrap.</param>
/// <param name="Word">Text wrapped at words only.</param>
/// <param name="Floor">Long words broken too; amounts and buttons still whole.</param>
/// <param name="Weight">Share of spare space; 0 keeps the preferred width.</param>
public readonly record struct ColumnRoom(double Preferred, double Comfort, double Word, double Floor, double Weight);

/// <summary>Pure arithmetic of the data grid column fit.</summary>
public static class ColumnFitMath
{
    private const int LevelSteps = 40;

    /// <summary>
    /// Whole-pixel widths for <paramref name="columns"/> in <paramref name="available"/> pixels. Spare space is shared
    /// by weight. When short, headers wrap first, then the widest wrapping columns are levelled down, so no column
    /// wraps while a wider one has room; words are only broken when wrapping between them is not enough. If even the
    /// floors do not fit they are returned (the grid then scrolls).
    /// </summary>
    public static double[] Fit(IReadOnlyList<ColumnRoom> columns, double available)
    {
        var rooms = columns.Select(Round).ToArray();
        var space = Math.Floor(Math.Max(0, available));
        var preferred = rooms.Sum(r => r.Preferred);
        var comfort = rooms.Sum(r => r.Comfort);
        var words = rooms.Sum(r => r.Word);

        double[] widths;
        if (preferred <= space)
        {
            var weight = rooms.Sum(r => r.Weight);
            var spare = space - preferred;
            widths = rooms.Select(r => r.Preferred + (weight > 0 ? spare * r.Weight / weight : 0)).ToArray();
        }
        else if (comfort <= space)
        {
            var share = (preferred - space) / (preferred - comfort);
            widths = rooms.Select(r => r.Preferred - (r.Preferred - r.Comfort) * share).ToArray();
        }
        else
        {
            Func<ColumnRoom, double> limit = words <= space ? r => r.Word : r => r.Floor;
            var level = Level(rooms, space, limit);
            widths = rooms.Select(r => AtLevel(r, level, limit)).ToArray();
        }
        return WholePixels(rooms, widths, space);
    }

    // Inputs are rounded up, so rounding the results down never goes below what a cell needs.
    private static ColumnRoom Round(ColumnRoom room)
    {
        var floor = Math.Ceiling(room.Floor);
        var word = Math.Max(floor, Math.Ceiling(room.Word));
        var comfort = Math.Max(word, Math.Ceiling(room.Comfort));
        return new ColumnRoom(Math.Max(comfort, Math.Ceiling(room.Preferred)), comfort, word, floor,
            Math.Max(0, room.Weight));
    }

    private static double AtLevel(ColumnRoom room, double level, Func<ColumnRoom, double> limit) =>
        Math.Min(room.Comfort, Math.Max(limit(room), level));

    // The widest common width cap at which the columns still fit; 0 (all at their limit) when they never do.
    private static double Level(ColumnRoom[] rooms, double space, Func<ColumnRoom, double> limit)
    {
        double low = 0, high = rooms.Length == 0 ? 0 : rooms.Max(r => r.Comfort);
        for (var step = 0; step < LevelSteps; step++)
        {
            var middle = (low + high) / 2;
            if (rooms.Sum(r => AtLevel(r, middle, limit)) <= space) low = middle;
            else high = middle;
        }
        return low;
    }

    // The pixels lost to rounding go to the widest sharing column, so no empty strip is left at the right.
    private static double[] WholePixels(ColumnRoom[] rooms, double[] widths, double space)
    {
        for (var i = 0; i < widths.Length; i++) widths[i] = Math.Floor(widths[i] + 1e-6);
        var left = space - widths.Sum();
        if (left <= 0 || left > widths.Length) return widths;

        var widest = -1;
        for (var i = 0; i < widths.Length; i++)
            if (rooms[i].Weight > 0 && (widest < 0 || rooms[i].Weight > rooms[widest].Weight)) widest = i;
        if (widest >= 0) widths[widest] += left;
        return widths;
    }
}
