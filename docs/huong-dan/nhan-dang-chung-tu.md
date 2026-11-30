# Nhận dạng chứng từ (OCR)

Dùng cho hóa đơn giấy, bản scan hoặc ảnh chụp **không có file XML**. Hóa đơn điện tử có file XML thì nhập ở **Hóa đơn đầu vào** để chính xác tuyệt đối.

## Cách dùng

1. Vào **Nhận dạng chứng từ (OCR)**, bấm **Chọn ảnh / PDF** (PNG, JPG, TIFF, BMP, WEBP hoặc PDF tối đa 5 trang, 20 MB).
2. Phần mềm đọc chữ và điền sẵn: mẫu số, ký hiệu, số, ngày, MST người bán, MST người mua, tiền hàng, thuế suất, tiền thuế. Dòng cảnh báo màu vàng cho biết trường không đọc được hoặc số tiền không khớp nhau.
3. Đối chiếu với chứng từ gốc và sửa. Nếu văn bản nhận dạng sai một vài chữ, sửa trong ô văn bản rồi bấm **Phân tích lại văn bản**.
4. Hóa đơn có nhiều thuế suất: bấm **Thêm dòng thuế suất khác**.
5. Bấm **Lưu thành hóa đơn đầu vào**. Hóa đơn xuất hiện ở màn hình Hóa đơn đầu vào với ghi chú "Nhập tay", hạch toán như hóa đơn XML.

Mẹo: ảnh chụp thẳng, đủ sáng, độ phân giải từ 300 dpi khi scan cho kết quả tốt nhất. Dấu mộc đè lên chữ số thường làm đọc sai.

## Bảo mật

Nhận dạng chạy bằng **Tesseract OCR** ngay trên máy chủ của công ty. Ảnh không gửi ra Internet và bị xóa khỏi thư mục tạm sau khi đọc xong; phần mềm chỉ lưu các trường bạn bấm Lưu.

## Cài đặt trên máy chủ

- **Docker** (bản cài đặt chuẩn): image đã có sẵn Tesseract tiếng Việt và Poppler, không cần làm gì thêm.
- **Linux**: `sudo apt install tesseract-ocr tesseract-ocr-vie poppler-utils`.
- **Windows**: cài Tesseract (bản dựng cho Windows của UB Mannheim, chọn thêm ngôn ngữ Vietnamese khi cài) và Poppler cho Windows. Nếu không thêm vào PATH, khai báo đường dẫn trong biến môi trường của server:
  - `Ocr__TesseractPath=C:\Program Files\Tesseract-OCR\tesseract.exe`
  - `Ocr__PdftoppmPath=C:\poppler\Library\bin\pdftoppm.exe`

Màn hình OCR báo đỏ nếu máy chủ chưa có Tesseract hoặc thiếu dữ liệu tiếng Việt.
