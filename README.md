# B1nTranPassword

> **Bản Web / iPhone PWA:** **[https://b1ntran.github.io/B1nTranPassword/](https://b1ntran.github.io/B1nTranPassword/)**
> **Tải bản Windows (`.exe`):** **[Releases mới nhất (v1.1.0)](https://github.com/B1nTran/B1nTranPassword/releases/latest)**

Kho quản lý mật khẩu & 2FA tối giản đen/trắng, mã hóa **AES-256 cục bộ (chuẩn `PVLT`)**, dùng chung 1 project cho cả **iPhone / Web (PWA)** và **Windows (`desktop/`)**.

---

### ✨ Tính năng chính
* **Mã hóa Zero-Knowledge chuẩn `PVLT v2`:** `AES-256-CBC` + `HMAC-SHA256` + `PBKDF2-HMAC-SHA256 (600,000 vòng chuẩn OWASP)` + **Random Padding** (ẩn kích thước kho & số lượng tài khoản), tương thích ngược với `PVLT v1`, đồng nhất 100% giữa Web/iPhone và `B1n Password.exe` trên Windows.
* **Mở khóa Face ID / Touch ID (iPhone PWA):** Xác thực sinh trắc học thật qua WebAuthn kết hợp khóa `AES-GCM` không thể xuất lưu cục bộ trong `IndexedDB`.
* **Đồng bộ 2 chiều PC ↔ iPhone (`☁ Sync`):** Đồng bộ qua **GitHub Private Gist** (dữ liệu đã được mã hóa `PVLT` trước khi gửi lên cloud; hỗ trợ mã nối nhanh `b1n-sync://GIST_ID|TOKEN` và tự động đẩy khi chỉnh sửa).
* **TOTP 2FA tích hợp:** Tự sinh mã 6 số mỗi 30 giây kèm thanh đếm ngược trực quan, hỗ trợ nhập **Google Authenticator Export (`otpauth-migration://`)**, `otpauth://` và Base32.
* **Công cụ mật khẩu nâng cao:** Thanh đo độ mạnh mật khẩu theo thời gian thực, trình tạo mật khẩu mạnh tùy chỉnh độ dài (12–32 ký tự), lọc nhanh (*Tất cả / Có 2FA / Có mật khẩu*), ẩn/hiện tài khoản, tự khóa sau 5 phút và tự xóa clipboard sau 20 giây.

---

### 📁 Cấu trúc project
* **Thư mục gốc (`index.html`, `style.css`, `app.js`, `crypto.js`, `totp.js`, `sync.js`, `manifest.json`, `sw.js`, `icons/`):** Bản Web / iPhone PWA chạy offline 100%.
* **`desktop/`:** Mã nguồn C# WPF cho Windows (`B1n Password.exe` + `B1n Password Setup.exe`), build bằng `desktop/build.ps1` (không cần Visual Studio, chỉ cần .NET Framework có sẵn trên Windows).

> **Bảo mật:** Các file dữ liệu cá nhân (`vault.dat`, `b1n_vault.dat`, `sync.cfg`, `*.exe`) đã bị chặn trong `.gitignore` và tuyệt đối không được đưa lên GitHub.

---

### 📱 Cài lên iPhone
1. Mở **[https://b1ntran.github.io/B1nTranPassword/](https://b1ntran.github.io/B1nTranPassword/)** bằng **Safari**.
2. Bấm **Chia sẻ** → **Thêm vào Màn hình chính** → **Thêm**.
3. Bấm **`☁ Sync`** để nối chung Secret Gist với máy tính, hoặc nhập trực tiếp `vault.dat`, sau đó bật **`Face ID: BẬT`**.
