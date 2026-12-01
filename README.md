# Kế toán nội bộ

Phần mềm kế toán nội bộ (web + Windows) theo chế độ kế toán Thông tư 99/2025/TT-BTC.

## Chạy nhanh bằng Docker
```bash
cp .env.example .env    # điền POSTGRES_PASSWORD, JWT_KEY, ADMIN_PASSWORD
cd deploy && docker compose --env-file ../.env up -d --build
```
Mở http://localhost:5080 và đăng nhập bằng `ADMIN_USERNAME` / `ADMIN_PASSWORD` (chỉ tạo tự động khi CSDL chưa có người dùng).
Quên mật khẩu hoặc bị khóa: `docker compose --env-file ../.env exec api dotnet KeToan.Api.dll reset-admin`.
Hướng dẫn đầy đủ: [docs/huong-dan/cai-dat-may-chu.md](docs/huong-dan/cai-dat-may-chu.md).

## Phát triển
Xem [CLAUDE.md](CLAUDE.md) để biết cấu trúc, lệnh build/test và quy ước.
