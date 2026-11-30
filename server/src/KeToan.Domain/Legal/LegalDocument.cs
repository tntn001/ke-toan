using KeToan.Domain.Common;

namespace KeToan.Domain.Legal;

/// <summary>Văn bản pháp luật dùng tra cứu (trang "Văn bản pháp luật"). Không ảnh hưởng tính toán.</summary>
public class LegalDocument : Entity, IAudited, IHasTimestamps
{
    public required string Number { get; set; }          // "48/2024/QH15"
    public required string Title { get; set; }
    public required string Field { get; set; }           // Kế toán, Thuế GTGT, Hóa đơn, Thuế TNDN, Thuế TNCN, Quản lý thuế, Lao động - BHXH
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }           // ngày hết hiệu lực (nếu đã biết)
    public string? Url { get; set; }
    public string? Note { get; set; }
    public bool Verified { get; set; }                   // số hiệu, ngày hiệu lực đã đối chiếu nguồn
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public string StatusAt(DateOnly d) =>
        EffectiveTo is { } to && to <= d ? "Expired" : EffectiveFrom is { } from && from > d ? "Upcoming" : "InForce";
}
