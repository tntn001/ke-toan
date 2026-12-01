# Google Sheets

Phần mềm đọc và ghi Google Sheets bằng một **service account** (tài khoản dịch vụ) của Google Cloud. Không cần đăng nhập Google trong phần mềm: bạn chia sẻ từng sheet cho email của service account như chia sẻ cho một người.

## Cài đặt một lần (quản trị)

1. Vào https://console.cloud.google.com, tạo project (ví dụ `ke-toan`).
2. *APIs & Services → Library*: bật **Google Sheets API**.
3. *IAM & Admin → Service Accounts → Create service account*, đặt tên (ví dụ `ke-toan-sheets`). Không cần gán vai trò.
4. Mở service account vừa tạo, tab *Keys → Add key → Create new key → JSON*, tải file về.
5. Đặt file lên máy chủ:
   - Docker: chép thành `deploy/secrets/google-sa.json` rồi khởi động lại (`docker compose up -d`).
   - Chạy trực tiếp: khai báo `GOOGLE_SA_KEY_FILE=<đường dẫn file>` trong `.env` (hoặc biến môi trường `Google__ServiceAccountKeyFile`).
6. Mở phần mềm, bấm nút **Google Sheets** ở một báo cáo bất kỳ: hộp thoại hiện email service account dạng `ke-toan-sheets@<project>.iam.gserviceaccount.com`.

File JSON là khóa bí mật: không gửi qua chat, email, không đưa vào Git. Nếu lộ, vào tab *Keys* xóa khóa cũ và tạo khóa mới.

## Chia sẻ sheet

Trong Google Sheets, bấm **Chia sẻ**, thêm email service account với quyền **Người chỉnh sửa**. Chỉ sheet được chia sẻ mới đọc, ghi được.

## Xuất báo cáo ra sheet

Các màn hình có nút **Xuất Excel** đều có thêm nút **Google Sheets**: bảng cân đối tài khoản, sổ chi tiết, nhật ký chung, tổng hợp công nợ, bảng lương, bảng kê hóa đơn, báo cáo tài chính.

- Dán đường dẫn sheet (phần mềm nhớ đường dẫn lần trước) và đặt tên tab.
- Tab cùng tên sẽ bị **xóa nội dung và ghi đè**; chưa có thì tạo mới. Số tiền ghi dạng số để tính toán tiếp được.

## Nhập từ sheet

- **Số dư đầu kỳ**: nút **Nhập từ Google Sheets**, cột giống file mẫu Excel (Số hiệu TK, Mã đối tượng, Mã dự án, Dư Nợ, Dư Có). Dữ liệu được đưa vào bảng để xem lại, bấm **Lưu** mới ghi.
- **Chứng từ hàng loạt**: màn hình **Chứng từ kế toán → Nhập hàng loạt → Google Sheets** (xem hướng dẫn Chứng từ).

Vùng ô để trống thì đọc tab đầu tiên; muốn đọc tab khác ghi `TenTab!A1:J2000`.
