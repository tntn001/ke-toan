#!/usr/bin/env bash
# Chạy môi trường phát triển: API (http://localhost:5080) + web client (http://localhost:5173).
# Yêu cầu: .NET 10 SDK, Node 22, PostgreSQL chạy ở localhost. Đọc biến từ .env ở thư mục gốc.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
[ -f "$ROOT/.env" ] && set -a && . "$ROOT/.env" && set +a
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://localhost:5080
export ConnectionStrings__Default="${CONNECTION_STRING:-Host=localhost;Database=ketoan;Username=ketoan;Password=${POSTGRES_PASSWORD:-ketoan_dev}}"
export Jwt__Key="${JWT_KEY:?Đặt JWT_KEY trong .env}"
export SEED_DEV_PASSWORD ADMIN_USERNAME ADMIN_PASSWORD
export Google__ServiceAccountKeyFile="${GOOGLE_SA_KEY_FILE:-}"
(cd "$ROOT/server" && dotnet run --project src/KeToan.Api --no-launch-profile) &
API_PID=$!
trap 'kill $API_PID 2>/dev/null' EXIT
cd "$ROOT/client" && npm run dev
