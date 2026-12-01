using KeToan.Domain.Common;
using KeToan.Domain.Fx;

namespace KeToan.Tests;

public class FxRulesTests
{
    private static readonly Guid Google = Guid.NewGuid();

    [Fact]
    public void Revenue_uses_transaction_rate_both_sides()
    {
        var l = FxRules.Settle(1000m, 25_000m, ("131", Google, FxSide.FcMonetary, null), ("5112", null, FxSide.Other, null), "Doanh thu Google Play");
        var x = Assert.Single(l);
        Assert.Equal(25_000_000m, x.Amount);
        Assert.Equal(1000m, x.AmountFc);
    }

    [Fact]
    public void Collecting_receivable_books_gain_or_loss()
    {
        // Phải thu ghi sổ 25.000; nhận tiền tỷ giá 25.300 → lãi 300.000.
        var gain = FxRules.Settle(1000m, 25_300m, ("1122", null, FxSide.FcMonetary, null), ("131", Google, FxSide.FcMonetary, 25_000m), "Thu tiền");
        Assert.Equal(2, gain.Count);
        Assert.Equal(("1122", "131", 25_000_000m, 1000m), (gain[0].Debit, gain[0].Credit, gain[0].Amount, gain[0].AmountFc));
        Assert.Equal(("1122", "515", 300_000m, 0m), (gain[1].Debit, gain[1].Credit, gain[1].Amount, gain[1].AmountFc));

        var loss = FxRules.Settle(1000m, 24_800m, ("1122", null, FxSide.FcMonetary, null), ("131", Google, FxSide.FcMonetary, 25_000m), "Thu tiền");
        Assert.Equal(("1122", "131", 24_800_000m), (loss[0].Debit, loss[0].Credit, loss[0].Amount));
        Assert.Equal(("635", "131", 200_000m, 0m), (loss[1].Debit, loss[1].Credit, loss[1].Amount, loss[1].AmountFc));
    }

    [Fact]
    public void Expense_paid_in_fc_uses_cash_book_rate_without_difference()
    {
        var l = FxRules.Settle(50m, 25_500m, ("6427", null, FxSide.Other, null), ("1122", null, FxSide.FcMonetary, 25_100m), "Phí dịch vụ");
        Assert.Equal(1_255_000m, Assert.Single(l).Amount);
    }

    [Fact]
    public void Selling_fc_and_paying_payable_compare_book_rates()
    {
        // Bán 1.000 USD lấy VND: Nợ 1121 theo tỷ giá thực tế 25.200, Có 1122 theo tỷ giá ghi sổ 25.000 → lãi 200.000.
        Assert.Throws<DomainException>(() => FxRules.Settle(1000m, 25_200m, ("1121", null, FxSide.VndCash, null), ("1122", null, FxSide.FcMonetary, null), "x"));
        var sell = FxRules.Settle(1000m, 25_200m, ("1121", null, FxSide.VndCash, null), ("1122", null, FxSide.FcMonetary, 25_000m), "Bán USD");
        Assert.Equal(("1121", "1122", 25_000_000m, 1000m), (sell[0].Debit, sell[0].Credit, sell[0].Amount, sell[0].AmountFc));
        Assert.Equal(("1121", "515", 200_000m), (sell[1].Debit, sell[1].Credit, sell[1].Amount));

        // Trả nợ NCC nước ngoài: Nợ 331 ghi sổ 24.900, Có 1122 ghi sổ 25.000 → lỗ 100.000.
        var pay = FxRules.Settle(1000m, 25_300m, ("331", Google, FxSide.FcMonetary, 24_900m), ("1122", null, FxSide.FcMonetary, 25_000m), "Trả NCC");
        Assert.Equal(("331", "1122", 24_900_000m), (pay[0].Debit, pay[0].Credit, pay[0].Amount));
        Assert.Equal(("635", "1122", 100_000m), (pay[1].Debit, pay[1].Credit, pay[1].Amount));
    }

    [Fact]
    public void Revaluation_uses_buy_rate_for_assets_and_sell_rate_for_liabilities()
    {
        var asset = FxRules.Revalue(new FxPosition("1122", null, "USD", 2000m, 50_000_000m), 25_400m, 25_700m);
        Assert.Equal((25_400m, 50_800_000m, 800_000m), asset);
        var liability = FxRules.Revalue(new FxPosition("331", Google, "USD", -1000m, -25_000_000m), 25_400m, 25_700m);
        Assert.Equal((25_700m, -25_700_000m, -700_000m), liability);
        Assert.Equal(25_000m, new FxPosition("1122", null, "USD", 2000m, 50_000_000m).BookRate);
    }
}
