# Ngoại tệ, doanh thu store

Màn hình **Ngoại tệ, doanh thu store** dùng cho các nghiệp vụ có gốc USD: doanh thu Google Play, App Store, mạng quảng cáo; nhận tiền về tài khoản ngoại tệ; bán USD lấy VND; chi phí và trả nhà cung cấp nước ngoài bằng USD. Phần mềm tự tính tỷ giá ghi sổ và chênh lệch tỷ giá.

## Chuẩn bị

1. **Tài khoản ngoại tệ:** trong Hệ thống tài khoản, TK 1122 (và 1112 nếu có tiền mặt USD) phải bật **Gốc ngoại tệ**. TK công nợ (131, 331) theo dõi nguyên tệ theo từng đối tượng.
2. **Đối tượng:** tạo khách hàng cho Google, Apple và từng mạng quảng cáo (ví dụ mã `GOOGLE`, `APPLE`, `ADMOB`), nhà cung cấp nước ngoài nếu có.
3. **Số dư đầu kỳ:** ở màn hình Số dư đầu kỳ, với TK gốc ngoại tệ và TK công nợ, nhập thêm cột **Nguyên tệ (USD)** bên cạnh số dư VND.
4. **Tỷ giá:** tab **Tỷ giá**, nhập tỷ giá mua chuyển khoản và tỷ giá bán của MBBank tại ngày phát sinh nghiệp vụ. Phần mềm lấy tỷ giá gần nhất không sau ngày hạch toán để điền sẵn; luôn sửa được bằng tay.

## Nghiệp vụ ngoại tệ

Chọn mẫu nghiệp vụ, nhập ngày, số USD, tỷ giá, đối tượng. Khung **Định khoản dự kiến** cho xem bút toán trước khi lập chứng từ.

| Nghiệp vụ | Định khoản | Tỷ giá |
|---|---|---|
| Ghi nhận doanh thu store / quảng cáo | Nợ 131 (đối tượng Google, Apple...) / Có 5112 (bán ứng dụng, vật phẩm) hoặc 5113 (quảng cáo) | Tỷ giá giao dịch tại ngày ghi nhận |
| Nhận tiền ngoại tệ về tài khoản | Nợ 1122 / Có 131 | Nợ theo tỷ giá giao dịch; Có theo tỷ giá ghi sổ của khoản phải thu |
| Nhận tiền ngoại tệ, ngân hàng quy đổi thẳng vào TK VND | Nợ 1121 / Có 131 | Nợ theo số VND thực nhận (nhập tỷ giá ngân hàng áp dụng); Có theo tỷ giá ghi sổ của khoản phải thu |
| Bán ngoại tệ lấy VND | Nợ 1121 / Có 1122 | Nợ theo tỷ giá ngân hàng mua thực tế; Có theo tỷ giá ghi sổ |
| Chi phí trả bằng ngoại tệ | Nợ 6427 (hoặc TK chi phí khác) / Có 1122 | Theo tỷ giá ghi sổ của 1122 |
| Trả nhà cung cấp nước ngoài | Nợ 331 / Có 1122 | Cả hai theo tỷ giá ghi sổ |

Phần chênh lệch giữa tỷ giá giao dịch và tỷ giá ghi sổ tự ghi vào **515** (lãi) hoặc **635** (lỗ) trên cùng chứng từ.

**Tỷ giá ghi sổ** là bình quân gia quyền: số dư VND chia số dư nguyên tệ của tài khoản (theo từng đối tượng với công nợ) tại ngày hạch toán.

Ví dụ: tháng 10 ghi nhận doanh thu Google 1.000 USD, tỷ giá 25.000 (Nợ 131 / Có 5112: 25.000.000). Tháng 11 Google chuyển 1.000 USD, tỷ giá ngày nhận 25.300. Chứng từ thu: Nợ 1122 25.300.000 / Có 131 25.000.000 / Có 515 300.000.

## Số dư ngoại tệ

Tab **Số dư ngoại tệ** liệt kê số dư nguyên tệ, số dư VND và tỷ giá ghi sổ của từng tài khoản, từng đối tượng tại một ngày. Dùng để đối chiếu với sao kê tài khoản USD và báo cáo thanh toán của store.

## Đánh giá lại cuối kỳ

Khi lập báo cáo tài chính (ít nhất cuối năm), vào tab **Đánh giá lại cuối kỳ**:

1. Nhập tỷ giá MBBank đúng ngày đánh giá ở tab Tỷ giá (bắt buộc có tỷ giá đúng ngày).
2. Chọn ngày, xem bảng chênh lệch: khoản mục tài sản (tiền, phải thu) đánh giá theo tỷ giá mua; nợ phải trả theo tỷ giá bán.
3. Bấm **Lập chứng từ đánh giá lại**. Chênh lệch ghi qua TK 413, rồi kết chuyển số thuần sang 515 hoặc 635 trong cùng chứng từ. Mỗi ngày, mỗi loại tiền chỉ đánh giá một lần; muốn làm lại thì xóa chứng từ cũ.

Sau đánh giá lại, tỷ giá ghi sổ của các khoản mục bằng tỷ giá đánh giá lại.

## Lưu ý chưa kiểm chứng

- Nguyên tắc tỷ giá (giao dịch, ghi sổ, đánh giá lại theo tỷ giá mua/bán) được xây dựng theo cách làm phổ biến từ Thông tư 200 và hướng dẫn về TK 413, 515, 635 trong Thông tư 99/2025/TT-BTC. Kế toán trưởng nên đối chiếu lại điều khoản cụ thể của Thông tư 99 trước khi chốt báo cáo năm.
- **Thuế GTGT của doanh thu store và quảng cáo nước ngoài** (thuộc diện xuất khẩu dịch vụ 0%, không chịu thuế, hay phải xuất hóa đơn) phần mềm không tự xác định. Cần hỏi ý kiến tư vấn thuế; sau đó lập hóa đơn bán ra (nếu có) ở màn hình Hóa đơn bán ra.
- Nhập thẳng file báo cáo Google Play, App Store, mạng quảng cáo chưa có; hiện nhập tay số USD theo tháng.
