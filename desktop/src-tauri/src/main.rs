// Ứng dụng Windows: vỏ Tauri chạy giao diện web (client/) và kết nối tới máy chủ API cấu hình ở màn hình đăng nhập.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    tauri::Builder::default()
        .plugin(tauri_plugin_opener::init())
        .run(tauri::generate_context!())
        .expect("không khởi động được ứng dụng");
}
