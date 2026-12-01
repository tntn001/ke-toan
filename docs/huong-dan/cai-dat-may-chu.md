# Cài đặt máy chủ

Máy chủ gồm hai phần chạy bằng Docker: cơ sở dữ liệu PostgreSQL và ứng dụng (API phục vụ luôn bản web). Bản Windows chỉ là giao diện, kết nối tới máy chủ này.

## Yêu cầu

- Máy chủ Linux (hoặc Windows/macOS) đã cài Docker và Docker Compose v2 (lệnh `docker compose`).
- Mã nguồn phần mềm (nhánh `main`).

## Các bước cài đặt

1. Tạo file cấu hình từ file mẫu, đặt ở thư mục gốc mã nguồn:

   ```bash
   cp .env.example .env
   ```

2. Điền các giá trị trong `.env`:

   | Biến | Ý nghĩa |
   |---|---|
   | `POSTGRES_PASSWORD` | Mật khẩu cơ sở dữ liệu, tự đặt |
   | `JWT_KEY` | Khóa ký phiên đăng nhập, tối thiểu 32 ký tự. Tạo bằng `openssl rand -base64 48` |
   | `ADMIN_USERNAME` | Tên đăng nhập quản trị đầu tiên (mặc định `admin`) |
   | `ADMIN_PASSWORD` | Mật khẩu quản trị đầu tiên: tối thiểu 8 ký tự, có cả chữ và số |

   Không dùng ký tự `$` trong mật khẩu, hoặc đặt cả giá trị trong dấu nháy đơn (`ADMIN_PASSWORD='abc$123xyz'`). Nếu không, Docker Compose hiểu `$...` là tên biến và thay bằng chuỗi rỗng.

3. Khởi động, chạy từ thư mục `deploy/`:

   ```bash
   cd deploy
   docker compose --env-file ../.env up -d --build
   ```

   Nếu file cấu hình có tên khác (ví dụ `ketoan.env`), phải chỉ đúng tên đó sau `--env-file`. Thiếu `--env-file`, Docker Compose chỉ tự đọc file tên `.env` nằm trong `deploy/`.

4. Mở `http://<địa chỉ máy chủ>:5080` và đăng nhập bằng `ADMIN_USERNAME` / `ADMIN_PASSWORD`.

5. Sau khi đăng nhập: vào **Người dùng** tạo tài khoản cho từng người, vào **Thông tin đơn vị** nhập thông tin công ty và ngày bắt đầu sử dụng.

## Tài khoản quản trị đầu tiên được tạo khi nào

Tài khoản quản trị chỉ được tạo tự động **một lần**, lúc ứng dụng khởi động mà cơ sở dữ liệu chưa có người dùng nào. Vì vậy:

- Sửa `ADMIN_PASSWORD` sau khi đã có người dùng **không** đổi được mật khẩu. Dùng lệnh `reset-admin` bên dưới.
- Sau khi sửa file cấu hình, phải chạy lại `docker compose --env-file ../.env up -d` để container nhận giá trị mới. Lệnh `docker compose restart` không nạp lại file cấu hình.

## Không đăng nhập được tài khoản quản trị

1. Xem nhật ký khởi động:

   ```bash
   docker compose logs api | grep -iE "quản trị|người dùng|ADMIN"
   ```

   - "Đã tạo tài khoản quản trị đầu tiên: ..." nghĩa là tài khoản đã tạo. Kiểm tra lại tên đăng nhập (không phân biệt hoa thường) và mật khẩu.
   - "Chưa có tài khoản người dùng nào..." nghĩa là container không nhận được `ADMIN_USERNAME` / `ADMIN_PASSWORD`. Kiểm tra `--env-file` và tên file.
   - "Đã có người dùng nên bỏ qua ADMIN_USERNAME/ADMIN_PASSWORD..." nghĩa là cơ sở dữ liệu đã có người dùng từ lần chạy trước.

2. Kiểm tra container có nhận biến hay không (lệnh này chỉ in tên đăng nhập, không in mật khẩu):

   ```bash
   docker compose exec api printenv ADMIN_USERNAME
   ```

3. Tạo mới hoặc đặt lại tài khoản quản trị bằng lệnh `reset-admin`. Lệnh này đặt mật khẩu mới, cấp quyền Quản trị, kích hoạt và mở khóa nếu bị khóa do nhập sai nhiều lần:

   ```bash
   docker compose --env-file ../.env exec api dotnet KeToan.Api.dll reset-admin
   ```

   Lệnh dùng `ADMIN_USERNAME` / `ADMIN_PASSWORD` mà container đang có. Muốn đặt giá trị khác ngay trong lệnh:

   ```bash
   docker compose exec -e ADMIN_USERNAME=admin -e ADMIN_PASSWORD='MatKhauMoi123' api dotnet KeToan.Api.dll reset-admin
   ```

   Cách này lưu mật khẩu trong lịch sử lệnh của shell. Hãy đổi lại mật khẩu trong phần mềm sau khi đăng nhập.

4. Đăng nhập sai 5 lần liên tiếp thì tài khoản bị khóa 15 phút. Chờ hết thời gian khóa hoặc chạy `reset-admin`.

## Sao lưu

Dữ liệu nằm trong volume Docker `pgdata` (cơ sở dữ liệu) và `appdata` (file lưu trữ của ứng dụng). **Không** chạy `docker compose down -v`, vì lệnh này xóa cả hai volume và toàn bộ dữ liệu kế toán.

## Truy cập từ xa

Khi mở máy chủ ra ngoài mạng nội bộ, đặt phía trước một reverse proxy có HTTPS (ví dụ Caddy hoặc Nginx). Không mở thẳng cổng 5080 ra Internet. Bản Windows nhập địa chỉ máy chủ (ví dụ `https://ketoan.congty.vn`) ở màn hình đăng nhập.
