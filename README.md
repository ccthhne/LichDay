# Lịch dạy 1.2.1 Portable — Windows x64

Giải nén vào thư mục riêng có quyền ghi, rồi chạy LichDay.exe. Khi mở lần đầu, nếu tìm thấy lịch cũ có buổi dạy, ứng dụng hỏi trước khi sao chép. Nếu từ chối, dùng Cài đặt → Khôi phục từ bản sao lưu để nhập JSON sau này. Không có đồng bộ giữa hai bản.

Trước khi di chuyển, tắt các lối tắt trong Cài đặt và đóng ứng dụng. Mang theo cả Data. Khi chia sẻ chỉ gửi ZIP phát hành sạch. Không gửi Data hoặc bản sao lưu cá nhân.

## Phát hành

Dùng PowerShell 7 và .NET 11 SDK trên Windows. Chạy `dotnet run --project tests` rồi `pwsh -File build.ps1 -SignRelease`. Bản dựng dùng giải nén toàn bộ runtime để WPF nạp DirectWriteForwarder (cảnh báo NETSDK1244). Đầu ra nằm trong `dist/1.2.1`.

Kho riêng tư `ccthhne/LichDay` lưu mã nguồn trên nhánh `main`. Đăng ZIP portable, `LichDay.exe` và `release.json` trên cùng bản phát hành Latest có tag vX.Y.Z. Người có quyền đọc kho cũng đọc được mã nguồn. Không tải khóa riêng, token hoặc dữ liệu cá nhân lên kho này.

Bản 1.2 cũ cần thay EXE một lần để dùng kho riêng tư. Chọn Cài đặt → Kiểm tra cập nhật. Ứng dụng ưu tiên token đã lưu, sau đó GitHub CLI ở Program Files (đăng nhập trước bằng `gh auth login` vào github.com), nếu chưa có sẽ hỏi token fine-grained giới hạn kho LichDay, Contents: Read-only. Chỉ chủ kho cá nhân nên dùng cách token. Người được mời dùng CLI bằng tài khoản riêng. Không gửi token cho người khác. Quên token trong ứng dụng chỉ xóa bản lưu Windows, không thu hồi token ở GitHub hay đăng xuất CLI.

Các bản tiếp theo tăng Version dạng x.y.z trong app/LichDay.csproj, cập nhật kiểm thử phiên bản và lặp lại quy trình. Giữ giao thức --ready và khả năng đọc dữ liệu cũ. Chữ ký ECDSA bao gồm phiên bản và SHA-256 của EXE. Khóa ký riêng nằm trong Windows CNG của tài khoản phát hành, tên LichDay.Release.2026, không có trong mã nguồn. Mất khóa sẽ cần phân phối thủ công bản mới chứa khóa công khai khác. Đây không phải chữ ký Authenticode của Windows.

Sau khi bấm kiểm tra, ứng dụng tải bản mới có chữ ký hợp lệ, tự thoát, thay EXE và mở lại. Nếu không nhận được tín hiệu sẵn sàng trong 60 giây, trình cập nhật thử khôi phục EXE cũ. Tránh tắt máy khi cập nhật. Nếu mất điện, giữ nguyên Data và giải nén lại EXE từ ZIP tin cậy.
