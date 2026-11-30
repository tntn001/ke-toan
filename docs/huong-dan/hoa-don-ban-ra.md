# Hóa đơn bán ra

Công ty lập, ký số và phát hành hóa đơn trên **BKAV eHoadon** như hiện nay. Phần mềm không kết nối trực tiếp với BKAV; bạn tải file XML về rồi nhập vào đây.

## Nhập hóa đơn

1. Trên BKAV eHoadon, tải file XML của hóa đơn đã phát hành (có chữ ký số và mã của cơ quan thuế).
2. Vào **Hóa đơn bán ra**, bấm **Nhập file XML**, chọn một hoặc nhiều file.
3. Phần mềm từ chối hóa đơn đã nhập trước đó, cảnh báo khi MST người bán trên hóa đơn khác MST công ty (xem **Thông tin đơn vị**) hoặc thiếu mã cơ quan thuế.

## Hạch toán

Bấm **Hạch toán** ở hóa đơn chưa hạch toán, chọn TK doanh thu:

- 5111: dịch vụ (sản xuất hình ảnh, gia công phần mềm, game theo hợp đồng).
- 5113: quảng cáo. 5112: bán hàng trong ứng dụng, thường không có hóa đơn từng giao dịch (xem phần doanh thu từ cửa hàng ứng dụng khi có).

Phần mềm lập chứng từ bán hàng: Nợ 131 (khách hàng, tự tạo theo MST nếu chưa có) / Có TK doanh thu, Có 33311 theo từng thuế suất. Khách hàng là cá nhân không có MST: chọn đối tượng ở ô **Khách hàng** khi hạch toán (tạo trước ở **Đối tượng**).

Hóa đơn bán ra đã hạch toán và ghi sổ sẽ lên **bảng kê bán ra** và chỉ tiêu [34], [35] trong màn hình **Thuế GTGT theo quý**.

## Hóa đơn điều chỉnh, thay thế

Nhập file XML của hóa đơn điều chỉnh, thay thế như hóa đơn thường. Với hóa đơn thay thế, chọn **Không hạch toán** cho hóa đơn bị thay thế (nếu chưa hạch toán), hoặc bỏ ghi sổ và xóa chứng từ của hóa đơn cũ.
