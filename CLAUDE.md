# CLAUDE.md

Phần mềm kế toán nội bộ cho một công ty TNHH nhỏ (sản xuất hình ảnh, lập trình game) tại Việt Nam.
Kế hoạch tổng thể: tài liệu "Kế hoạch phần mềm kế toán SME" (Claude Docs) — các quyết định đã chốt nằm ở mục 10.

## Kiến trúc
- `server/` — ASP.NET Core (.NET 10), EF Core + PostgreSQL 16. Solution `KeToan.slnx`.
  - `src/KeToan.Domain` — entity và quy tắc nghiệp vụ thuần C# (không phụ thuộc EF/HTTP). Mọi công thức thuế, bảo hiểm, tỷ giá, khấu hao đặt ở đây và có unit test.
  - `src/KeToan.Api` — controller, `Data/AppDbContext` (partial, mỗi module thêm cấu hình trong file riêng), migration ở `Data/Migrations`.
  - `tests/KeToan.Tests` — xUnit; test tích hợp dùng `TestApp` (WebApplicationFactory + DB PostgreSQL tạm, tự xóa).
- `client/` — React + TypeScript + Vite + Mantine 9 + TanStack Query. Bản web và bản Windows (Tauri, `desktop/`) dùng chung.
- `desktop/` — vỏ Tauri 2 nạp `client/dist`; địa chỉ máy chủ nhập ở màn hình đăng nhập (mặc định http://localhost:5080). Liên kết ngoài mở bằng plugin opener.
- `docs/huong-dan/*.md` — hướng dẫn sử dụng, client nhúng lúc build và hiển thị ở `/huong-dan/<slug>`.
- `deploy/` — Dockerfile (API phục vụ luôn web client từ wwwroot) và docker-compose.

## Lệnh
```bash
# Server
cd server && dotnet build && dotnet test           # test cần PostgreSQL (KETOAN_TEST_PG) và tesseract-ocr-vie + poppler (KETOAN_SKIP_OCR=1 để bỏ qua)
dotnet ef migrations add <Ten> -p src/KeToan.Api -o Data/Migrations   # cần ConnectionStrings__Default, Jwt__Key
# Client
cd client && npm run build && npm test
# Bản Windows (Tauri 2; cần Rust; Linux cần libwebkit2gtk-4.1-dev)
cd desktop && npm ci && npx tauri dev      # bộ cài NSIS: npx tauri build (CI job windows)
# Chạy dev cả hai
cp .env.example .env  # điền JWT_KEY, SEED_DEV_PASSWORD
./scripts/dev.sh
```

## Quy ước bắt buộc
- Tiền và tỷ giá: `decimal` / `numeric(19,4)`, không dùng float/double. VND làm tròn 0 chữ số khi ghi sổ.
- Tham số pháp lý (thuế suất, tỷ lệ bảo hiểm, giảm trừ, lương tối thiểu vùng...) lưu trong bảng tham số có ngày hiệu lực, không hard-code trong logic. Seed kèm `Source` (văn bản căn cứ) và đánh dấu nếu chưa kiểm chứng.
- Chứng từ đã ghi sổ ở kỳ đã khóa không được sửa/xóa; sửa bằng chứng từ điều chỉnh. Bút toán luôn cân Nợ = Có.
- Entity cần audit: implement `IAudited`; interceptor tự ghi `audit_logs`.
- Lỗi nghiệp vụ: ném `DomainException` với thông điệp tiếng Việt.
- Giao diện tiếng Việt. Mỗi màn hình dùng `ScreenHeader` với `screenId` riêng; thuật ngữ thêm vào `client/src/data/glossary.ts` gắn đúng `screens`.
- Không commit bí mật: mật khẩu, JWT key, khóa service account Google (`deploy/secrets/`, `GOOGLE_SA_KEY_FILE`) chỉ qua biến môi trường/.env. Tài khoản `dev_ketoan` chỉ seed ở Development từ `SEED_DEV_PASSWORD`.
- Chế độ kế toán: Thông tư 99/2025/TT-BTC. Thuế GTGT: phương pháp khấu trừ, kê khai theo quý.
