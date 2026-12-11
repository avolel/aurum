using System.Globalization;

namespace Aurum.App.Application.PastMoves;

public sealed record DailyClose(DateOnly Day, decimal Close);

/// <summary>Reads Stooq's daily CSV: <c>Date,Open,High,Low,Close[,Volume]</c>. Only the date and close are used.</summary>
public static class DailyPriceCsv
{
    /// <summary>Every row, oldest first. A row it can't read throws, naming the line.</summary>
    public static IReadOnlyList<DailyClose> Read(string path)
    {
        var lines = File.ReadAllLines(path);

        // Stooq answers with a line of text instead of a CSV when something is wrong with the request.
        if (lines.Length == 0 || !lines[0].StartsWith("Date,Open,High,Low,Close", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException($"{path} line 1: expected the header Date,Open,High,Low,Close.");
        }

        var rows = new List<DailyClose>();
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var fields = lines[i].Split(',');
            if (fields.Length < 5
                || !DateOnly.TryParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                || !decimal.TryParse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var close)
                || close <= 0)
            {
                throw new FormatException($"{path} line {i + 1}: can't read a date and a positive close from \"{lines[i]}\".");
            }

            rows.Add(new(day, close));
        }

        return rows.OrderBy(r => r.Day).ToList();
    }
}
