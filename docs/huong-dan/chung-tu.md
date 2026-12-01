# Chứng từ kế toán

## Thêm chứng từ

1. Vào **Chứng từ kế toán**, bấm **Thêm chứng từ** và chọn loại: phiếu thu, phiếu chi, báo Có, báo Nợ, bán hàng, mua hàng, hoặc nghiệp vụ khác.
2. Nhập ngày hạch toán, diễn giải, chọn đối tượng (nếu có).
3. Nhập từng dòng định khoản: **TK Nợ**, **TK Có**, **Số tiền**. Phần mềm gợi ý sẵn tài khoản theo loại chứng từ (ví dụ phiếu chi có sẵn Có 1111).
4. Nếu tài khoản cần chi tiết theo đối tượng (131, 331, 334...), cột đối tượng hiện ra; đối tượng chọn ở phần đầu được điền tự động.
5. Bấm **Lưu nháp** (chưa lên sổ) hoặc **Lưu và ghi sổ**.

Số chứng từ tự cấp theo loại và năm, ví dụ `PC2026-00001`.

## Ví dụ định khoản thường gặp

| Nghiệp vụ | Nợ | Có |
|---|---|---|
| Rút tiền gửi về quỹ | 1111 | 1121 |
| Thu tiền khách hàng chuyển khoản | 1121 | 131 |
| Xuất hóa đơn dịch vụ (chưa thuế) | 131 | 5111 |
| Thuế GTGT đầu ra | 131 | 33311 |
| Mua dịch vụ phần mềm, server | 6427 | 331 |
| Thuế GTGT đầu vào | 1331 | 331 |
| Trả tiền nhà cung cấp | 331 | 1121 |

## Sửa, xóa

- Chứng từ **chưa ghi sổ**: sửa, xóa tự do.
- Chứng từ **đã ghi sổ**: bấm **Bỏ ghi sổ** để sửa (chỉ khi kỳ chưa khóa).
- Kỳ **đã khóa**: không sửa được; lập chứng từ điều chỉnh ở kỳ hiện tại.

Mọi thao tác đều được ghi vào **Nhật ký thao tác**.

## Nhập chứng từ hàng loạt

Dùng khi chuyển dữ liệu từ bảng tính sang, hoặc có nhiều nghiệp vụ lặp lại. Bấm **Nhập hàng loạt**, tải **File mẫu**, điền rồi chọn file Excel hoặc dán đường dẫn Google Sheets.

| Cột | Bắt buộc | Ghi chú |
|---|---|---|
| Ngày | Có | dd/mm/yyyy |
| Loại | | NVK (mặc định), PT, PC, BC, BN, BH, MH |
| Số CT gốc | | Các dòng liên tiếp cùng số gộp thành một chứng từ |
| Diễn giải | Có | |
| TK Nợ, TK Có | Có | Tài khoản chi tiết |
| Số tiền | Có | VND |
| Mã đối tượng Nợ / Có | | Bắt buộc với TK theo dõi đối tượng (131, 331, 334...) |
| Mã dự án | | |

Bấm **Kiểm tra** để xem lỗi theo dòng. Chỉ khi không còn lỗi mới bấm được **Tạo chứng từ nháp**; tất cả chứng từ được tạo cùng lúc ở trạng thái nháp, kiểm tra rồi ghi sổ.
