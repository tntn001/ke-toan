using System.Text.RegularExpressions;

namespace KeToan.Domain.Accounting;

public static partial class TaxCodes
{
    // 10 chữ số (DN), 10 số + "-" + 3 số (chi nhánh), hoặc 12 số (MST cá nhân = số CCCD).
    [GeneratedRegex(@"^(\d{10}(-\d{3})?|\d{12})$")]
    private static partial Regex Format();

    public static bool IsValidFormat(string taxCode) => Format().IsMatch(taxCode);
}
