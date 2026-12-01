using KeToan.Domain.Assets;

namespace KeToan.Tests;

public class DepreciationTests
{
    private static Asset A(decimal cost, int months, int y = 2026, int m = 1, decimal opening = 0, int used = 0) =>
        new() { Code = "A", Name = "A", Cost = cost, Months = months, StartDate = new(y, m, 15), OpeningAccumulated = opening, OpeningMonthsUsed = used };

    [Fact]
    public void Straight_line_sums_exactly_to_cost()
    {
        var a = A(100_000_000, 36);
        decimal acc = 0;
        var list = new List<decimal>();
        for (var i = 0; i < 40; i++)
        {
            var d = new DateOnly(2026, 1, 1).AddMonths(i);
            var v = Depreciation.ForMonth(a, d.Year, d.Month, acc);
            list.Add(v); acc += v;
        }
        Assert.Equal(100_000_000, acc);
        Assert.Equal(2_777_778, list[0]);
        Assert.Equal(0, list[36]);
        Assert.Equal(36, list.Count(x => x > 0));
    }

    [Fact]
    public void Nothing_before_start_month()
    {
        Assert.Equal(0, Depreciation.ForMonth(A(12_000_000, 12, 2026, 3), 2026, 2, 0));
        Assert.Equal(1_000_000, Depreciation.ForMonth(A(12_000_000, 12, 2026, 3), 2026, 3, 0));
    }

    [Fact]
    public void Continues_from_opening_accumulated()
    {
        // Đã khấu hao 6/12 tháng (6 triệu) trước khi dùng phần mềm → còn 6 triệu / 6 tháng.
        var a = A(12_000_000, 12, opening: 6_000_000, used: 6);
        Assert.Equal(1_000_000, Depreciation.ForMonth(a, 2026, 1, 6_000_000));
        Assert.Equal(1_000_000, Depreciation.ForMonth(a, 2026, 6, 11_000_000));
        Assert.Equal(0, Depreciation.ForMonth(a, 2026, 7, 12_000_000));
    }

    [Fact]
    public void Stops_after_disposal()
    {
        var a = A(12_000_000, 12);
        a.Status = AssetStatus.Disposed; a.DisposedDate = new(2026, 4, 10);
        Assert.Equal(1_000_000, Depreciation.ForMonth(a, 2026, 4, 3_000_000));
        Assert.Equal(0, Depreciation.ForMonth(a, 2026, 5, 4_000_000));
    }
}
