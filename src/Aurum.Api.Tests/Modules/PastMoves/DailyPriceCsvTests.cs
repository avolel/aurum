using Aurum.App.Application.PastMoves;

namespace Aurum.Api.Tests.Modules.PastMoves;

public sealed class DailyPriceCsvTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Reads_the_date_and_close_oldest_first()
    {
        File.WriteAllText(_path, """
            Date,Open,High,Low,Close,Volume
            2013-04-15,1480.1,1485.2,1321.5,1348.6,0
            2013-04-12,1560.2,1565.0,1475.3,1476.1,0

            """);

        var rows = DailyPriceCsv.Read(_path);

        Assert.Equal(
            [new DailyClose(new(2013, 4, 12), 1476.1m), new DailyClose(new(2013, 4, 15), 1348.6m)],
            rows);
    }

    [Fact]
    public void A_bad_row_names_its_line_number()
    {
        File.WriteAllText(_path, """
            Date,Open,High,Low,Close
            2013-04-12,1560.2,1565.0,1475.3,1476.1
            2013-04-15,1480.1,1485.2,1321.5,n/a
            """);

        var ex = Assert.Throws<FormatException>(() => DailyPriceCsv.Read(_path));

        Assert.Contains("line 3", ex.Message);
    }

    [Fact]
    public void A_file_without_the_header_is_refused()
    {
        // What Stooq sends instead of a CSV when the key is missing.
        File.WriteAllText(_path, "No data");

        var ex = Assert.Throws<FormatException>(() => DailyPriceCsv.Read(_path));

        Assert.Contains("line 1", ex.Message);
    }
}
