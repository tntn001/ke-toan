# Nhân viên, lương, bảo hiểm, thuế TNCN

## 1. Khai báo nhân viên, cộng tác viên

Menu **Lương → Nhân viên, CTV → Thêm người**. Mỗi người tự có một đối tượng công nợ cùng mã để theo dõi lương phải trả.

| Loại hợp đồng | Mặc định thuế TNCN | Mặc định TK phải trả | BHTN |
|---|---|---|---|
| HĐLĐ không xác định thời hạn | Lũy tiến, có giảm trừ gia cảnh | 334 | Có |
| HĐLĐ xác định thời hạn | Lũy tiến | 334 | Có nếu từ đủ 3 tháng |
| Thử việc | Khấu trừ 10% | 334 | Không |
| Cộng tác viên / dịch vụ | Khấu trừ 10% | 3388 | Có nếu từ đủ 3 tháng và tham gia BHXH |

- **Đóng BHXH, BHYT bắt buộc** bật sẵn cho mọi người, kể cả CTV, theo chính sách công ty. Luật BHXH 2024 (Điều 2) yêu cầu đóng với hợp đồng từ đủ 1 tháng có trả lương và có quản lý, điều hành. CTV không thuộc diện này thì tắt cho từng người.
- **Lương đóng BHXH**: để trống thì bằng lương thỏa thuận.
- **Không khấu trừ (có cam kết)**: cá nhân chỉ có một nơi trả thu nhập, tổng thu nhập năm dưới mức phải nộp, và đã nộp cam kết 08/CK-TNCN.

## 2. Lập bảng lương tháng

1. **Bảng lương → Lập bảng lương**, chọn tháng và ngày công chuẩn.
2. Sửa ngày công, phụ cấp, thưởng, khấu trừ khác của từng người, bấm **Lưu và tính lại**.
3. Biểu tượng cảnh báo cạnh tên cho biết các trường hợp cần chú ý, ví dụ lương đóng BH thấp hơn lương tối thiểu vùng, hoặc nghỉ không lương từ 14 ngày nên không đóng BH tháng đó.
4. Sửa hồ sơ nhân viên sau khi đã lập bảng lương thì bấm **Cập nhật theo hồ sơ**.
5. Bấm **Hạch toán** để lập chứng từ lương. Bảng lương đã hạch toán không sửa được; muốn sửa thì bỏ ghi sổ và xóa chứng từ lương.

Bút toán sinh ra:

| Nội dung | Nợ | Có |
|---|---|---|
| Lương, phụ cấp, thưởng | TK chi phí (6421, 622...) | 334 / 3388 |
| BHXH, BHYT, BHTN, KPCĐ công ty đóng | TK chi phí | 3383, 3384, 3386, 3382 |
| BH người lao động đóng | 334 / 3388 | 3383, 3384, 3386 |
| Thuế TNCN khấu trừ | 334 / 3388 | 3335 |

Trả lương: lập **Báo Nợ** Nợ 334 / Có 1121 theo từng người. Nộp bảo hiểm: Nợ 3383, 3384, 3386 / Có 1121. Nộp thuế: Nợ 3335 / Có 1121.

## 3. Tham số pháp lý

Màn hình **Tham số pháp lý** liệt kê lương cơ sở, lương tối thiểu vùng, tỷ lệ bảo hiểm, giảm trừ gia cảnh, biểu thuế; mỗi dòng có ngày hiệu lực và văn bản căn cứ. Bảng lương dùng giá trị hiệu lực tại **ngày cuối tháng**.

Khi có văn bản mới, **thêm giá trị mới** với ngày hiệu lực, không sửa dòng cũ. Các dòng gắn nhãn **Chưa kiểm chứng** lấy từ bài tổng hợp, cần đối chiếu văn bản gốc. Hiện gồm:

- giảm trừ gia cảnh 15,5/6,2 triệu và ngày áp dụng;
- biểu thuế 5 bậc;
- khấu trừ 10% từ 2 triệu đồng;
- kinh phí công đoàn;
- quy định 14 ngày nghỉ không lương.
