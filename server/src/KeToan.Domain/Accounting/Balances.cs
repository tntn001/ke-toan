namespace KeToan.Domain.Accounting;

/// <summary>Số dư trình bày hai bên Nợ/Có theo tính chất tài khoản.</summary>
public readonly record struct Side(decimal Debit, decimal Credit)
{
    public static Side FromNet(decimal net) => net >= 0 ? new(net, 0) : new(0, -net);
    public decimal Net => Debit - Credit;
    public static Side operator +(Side a, Side b) => new(a.Debit + b.Debit, a.Credit + b.Credit);
}

public static class Balances
{
    /// <summary>
    /// Số dư cuối của một tài khoản. Tài khoản lưỡng tính theo dõi đối tượng được cộng số dư
    /// từng đối tượng riêng hai bên (không bù trừ giữa các đối tượng), đúng cách trình bày bảng cân đối tài khoản.
    /// </summary>
    public static Side Present(IEnumerable<decimal> netByPartner, bool trackPartner)
    {
        if (trackPartner)
            return netByPartner.Select(Side.FromNet).Aggregate(new Side(0, 0), (a, b) => a + b);
        return Side.FromNet(netByPartner.Sum());
    }
}
