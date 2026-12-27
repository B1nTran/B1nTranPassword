# B1n Everyday (PWA)

Ứng dụng PWA tối giản đen/trắng, chạy **100% offline trên trình duyệt / iPhone**, gồm:

1. **🔒 Mật khẩu & 2FA (B1n Password PWA):**
   - Tương thích **100% định dạng file `vault.dat` (`PVLT`)** của bản Windows `B1n Password.exe` (`AES-256-CBC` + `HMAC-SHA256` + `PBKDF2 200,000 vòng`).
   - Hỗ trợ **Nhập / Xuất `vault.dat`**, tạo mật khẩu mạnh, ẩn/hiện tài khoản, tự khóa sau 5 phút, tự xóa clipboard sau 20s.
   - Tích hợp **TOTP 2FA** (RFC 6238) và giải mã trực tiếp link **Google Authenticator Export (`otpauth-migration://`)**, `otpauth://` hoặc Base32.
2. **🔥 Streak:** Theo dõi thói quen hằng ngày, tính chuỗi hiện tại, kỷ lục và lịch 7 ngày gần nhất.
3. **⏱ Đồng hồ:** Đồng hồ thời gian thực, Bấm giờ có lưu vòng (lap) và Đếm ngược / Pomodoro có chuông báo.
4. **📝 Ghi chú:** Ghi chú nhanh offline, tìm kiếm và ghim ghi chú quan trọng.

> **Bảo mật:** Repo này chỉ chứa mã nguồn giao diện tĩnh. File dữ liệu `vault.dat` được chặn trong `.gitignore` và tuyệt đối **không** đưa lên GitHub. Mọi dữ liệu cá nhân đều mã hóa & lưu cục bộ ngay trên thiết bị của bạn.

## Cách bật GitHub Pages & cài lên iPhone
1. Vào repo trên GitHub → **Settings** → **Pages** → chọn nhánh `main`, thư mục `/ (root)` → **Save**.
2. Mở link `https://b1ntran.github.io/<ten-repo>/` bằng **Safari** trên iPhone.
3. Bấm **Chia sẻ** → **Thêm vào Màn hình chính** → **Thêm**.
