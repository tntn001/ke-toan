# Hóa đơn đầu vào

Nhập hóa đơn điện tử của nhà cung cấp từ **file XML** và lập chứng từ mua hàng tự động.

## Lấy file XML

- Từ email nhà cung cấp gửi (file `.xml` đính kèm, không dùng file PDF).
- Hoặc tải từ cổng hoadondientu.gdt.gov.vn: Tra cứu → Tra cứu hóa đơn → Hóa đơn điện tử mua vào → tải XML.

## Nhập và hạch toán

1. Bấm **Nhập file XML**, chọn một hoặc nhiều file.
2. Phần mềm báo kết quả từng file:
   - hóa đơn trùng (cùng MST người bán, ký hiệu, số) bị từ chối;
   - cảnh báo nếu MST người mua khác MST công ty, hoặc thiếu mã của cơ quan thuế.
3. Bấm **Hạch toán** trên dòng hóa đơn, chọn TK Nợ (ví dụ `6427` dịch vụ mua ngoài, `242` chi phí chờ phân bổ, `211` tài sản cố định hữu hình) và dự án nếu có.
4. Phần mềm lập chứng từ mua hàng: Nợ TK đã chọn, Nợ `1331` thuế GTGT / Có `331` theo nhà cung cấp; tách theo từng thuế suất. Nhà cung cấp chưa có trong danh mục được tạo tự động với mã `NCC-<MST>`.

Hóa đơn không dùng để hạch toán (trùng, không thuộc công ty) thì mở chi tiết và bấm **Không hạch toán**. Xóa chứng từ đã lập thì hóa đơn trở lại trạng thái chưa hạch toán.

## Giới hạn hiện tại

- Đọc theo định dạng XML chuẩn của Tổng cục Thuế (thẻ `HDon`, `TTChung`, `NDHDon`). Chưa thử với file thực tế của từng nhà cung cấp hóa đơn; nếu một file báo lỗi, gửi file đó để bổ sung.
- Hóa đơn điều chỉnh giảm (số tiền âm) cần hạch toán thủ công.
- Không kiểm tra chữ ký số và trạng thái hóa đơn trên cổng thuế.
