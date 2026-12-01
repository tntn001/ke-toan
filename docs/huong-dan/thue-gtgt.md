# Thuế GTGT theo quý

Công ty kê khai thuế GTGT theo **quý**, phương pháp **khấu trừ**. Màn hình **Thuế GTGT theo quý** tổng hợp số liệu từ sổ để bạn lập tờ khai 01/GTGT trên eTax hoặc HTKK. Phần mềm không nộp tờ khai thay bạn.

## Số liệu lấy từ đâu

- **Đầu vào**: hóa đơn đầu vào đã hạch toán và đã ghi sổ trong quý, cộng các khoản ghi Nợ 133 bằng chứng từ tay (ghi riêng ở dòng "ngoài hóa đơn đã nhập").
- **Đầu ra**: hóa đơn bán ra đã hạch toán và đã ghi sổ trong quý, cộng các khoản ghi Có 33311 bằng chứng từ tay.
- **[22] Kỳ trước chuyển sang**: số dư Nợ TK 133 đầu quý.
- **[40a] Phải nộp** và **[43] Chuyển kỳ sau**: tính từ [22] + [25] so với [35].

Khoản thuế nhập tay không có hóa đơn tương ứng sẽ không khớp với dữ liệu hóa đơn điện tử của cơ quan thuế. Nên nhập hóa đơn XML để có bảng kê đầy đủ.

## Cuối quý

1. Kiểm tra tất cả hóa đơn của quý đã được hạch toán và ghi sổ (Tổng quan báo số chứng từ nháp, hóa đơn chưa hạch toán).
2. Xuất **Bảng kê mua vào**, **Bảng kê bán ra** để đối chiếu với danh sách hóa đơn trên hoadondientu.gdt.gov.vn.
3. Bấm **Lập bút toán khấu trừ**: phần mềm ghi Nợ 33311 / Có 1331 (rồi 1332) bằng số nhỏ hơn giữa thuế đầu ra và thuế được khấu trừ, ngày hạch toán là ngày cuối quý.
4. Lập tờ khai trên eTax theo các chỉ tiêu trên màn hình. Khi nộp tiền: Nợ 33311 / Có 1121.

Hạn nộp tờ khai quý theo Luật Quản lý thuế 38/2019/QH14 là ngày cuối cùng của tháng đầu quý sau. Từ 01/7/2026 Luật Quản lý thuế 108/2025/QH15 thay thế luật này; hạn nộp theo luật mới chưa được kiểm chứng trong phần mềm, cần đối chiếu (xem màn hình **Văn bản pháp luật**). Mã chỉ tiêu trên màn hình theo mẫu 01/GTGT ban hành kèm TT 80/2021/TT-BTC; kiểm tra lại với mẫu hiện hành trước khi nộp.
