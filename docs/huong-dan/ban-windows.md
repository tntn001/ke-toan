# Bản Windows

Bản Windows là ứng dụng cài trên máy tính, dùng chung máy chủ và dữ liệu với bản web. Không có dữ liệu nào lưu riêng trên máy cài ứng dụng.

## Cài đặt

1. Tải bộ cài `Ke Toan Noi Bo_<phiên bản>_x64-setup.exe` (bản dựng tự động trên GitHub Actions, mục *Artifacts* của lần chạy CI, gói `ketoan-windows-installer`).
2. Chạy bộ cài. Ứng dụng cài cho người dùng hiện tại, không cần quyền quản trị. Windows 10/11 đã có sẵn WebView2; nếu thiếu, bộ cài tự tải về.
3. Bộ cài chưa được ký số nên Windows SmartScreen có thể cảnh báo: bấm *More info → Run anyway*.

## Kết nối máy chủ

Ở màn hình đăng nhập, ô **Địa chỉ máy chủ**:

- Máy chủ chạy trên chính máy này: `http://localhost:5080` (mặc định).
- Máy chủ đặt ở máy khác trong văn phòng: `http://<IP máy chủ>:5080`, ví dụ `http://192.168.1.10:5080`. Máy chủ cần mở cổng 5080 trên tường lửa.

Địa chỉ được nhớ cho lần sau. Liên kết ngoài (văn bản pháp luật, Google Sheets) mở bằng trình duyệt mặc định. File Excel tải về lưu theo thiết lập tải xuống của Windows (thường là thư mục Downloads).

## Bản web hay bản Windows?

Hai bản giống nhau về chức năng. Bản web mở tại địa chỉ máy chủ bằng trình duyệt, không cần cài. Bản Windows tiện cho máy kế toán dùng hằng ngày (cửa sổ riêng, biểu tượng trên màn hình).
