# B1n Everyday (PWA)

> **Mở app ngay:** **[https://b1ntran.github.io/Everyday/](https://b1ntran.github.io/Everyday/)**

Ứng dụng PWA tối giản đen/trắng với giao diện & animation mượt kiểu iOS, chạy **100% offline trên trình duyệt / iPhone**, gồm 4 công cụ hằng ngày:

1. **🔒 Mật khẩu & 2FA (B1n Password PWA):**
   - Tương thích **100% định dạng file `vault.dat` (`PVLT`)** của bản Windows `B1n Password.exe` (`AES-256-CBC` + `HMAC-SHA256` + `PBKDF2 200,000 vòng`).
   - Hỗ trợ mở khóa nhanh bằng **Face ID / Touch ID** (WebAuthn + khóa `AES-GCM` không thể xuất lưu cục bộ trong `IndexedDB`).
   - **Đồng bộ PC ↔ Điện thoại (Zero-Knowledge)** qua **GitHub Private Gist** (`☁ Sync`) — dữ liệu được mã hóa `PVLT` trước khi đẩy lên cloud, tự động đồng bộ cả Mật khẩu, 2FA, Streak và Ghi chú.
   - **Nhập / Xuất `vault.dat`**, tạo mật khẩu mạnh, ẩn/hiện tài khoản, tự khóa sau 5 phút, tự xóa clipboard sau 20s.
   - Tích hợp **TOTP 2FA** (RFC 6238) và giải mã trực tiếp link **Google Authenticator Export (`otpauth-migration://`)**, `otpauth://` hoặc Base32.
2. **🔥 Streak:** Theo dõi thói quen hằng ngày, tính chuỗi hiện tại, kỷ lục và lịch 7 ngày gần nhất.
3. **⏱ Đồng hồ:** Đồng hồ thời gian thực, Bấm giờ có lưu vòng (lap) và Đếm ngược / Pomodoro có chuông báo.
4. **📝 Ghi chú:** Ghi chú nhanh offline, tìm kiếm và ghim ghi chú quan trọng.

> **Bảo mật:** Repo này chỉ chứa mã nguồn giao diện tĩnh. File dữ liệu `vault.dat` được chặn trong `.gitignore` và tuyệt đối **không** đưa lên GitHub. Mọi dữ liệu cá nhân đều mã hóa & lưu cục bộ ngay trên thiết bị của bạn.

---

## 📱 Cài lên iPhone (chạy như app thật, offline 100%)
1. Mở link **[https://b1ntran.github.io/Everyday/](https://b1ntran.github.io/Everyday/)** bằng **Safari** trên iPhone.
2. Bấm nút **Chia sẻ** (giữa dưới) → **Thêm vào Màn hình chính** *(Add to Home Screen)* → **Thêm**.
3. Mở app từ màn hình chính:
   - Nếu đã có file `vault.dat` từ `B1n Password` trên PC → bấm **⤓ Nhập vault.dat** ngay ở màn hình khóa.
   - Sau khi mở khóa lần đầu → bấm **`Face ID: Tắt`** trên thanh công cụ để bật mở khóa nhanh bằng **Face ID / Touch ID**.
