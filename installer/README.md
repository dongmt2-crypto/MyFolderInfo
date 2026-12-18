# Bộ installer cho My Folder Info

Thư mục này chứa script đóng gói và tạo bộ cài cho **My Folder Info** (Windows x64).

## Thành phần

| Tệp | Vai trò |
| --- | --- |
| `build-installer.ps1` | Publish bản self-contained `win-x64`, chạy self-test, tạo portable ZIP, biên dịch installer và ghi checksum. |
| `MyFolderInfo.iss` | Script Inno Setup (cài đặt, shortcut, gỡ cài đặt, giữ cấu hình khi nâng cấp). |
| `Languages\Vietnamese.isl` | Gói ngôn ngữ tiếng Việt cho trình cài đặt (bản dịch chính thức trong kho Inno Setup, mục `Unofficial`). |

## Yêu cầu

- **.NET SDK 8.0 trở lên** (đã kiểm tra với .NET SDK 10).
- **Inno Setup 6.5+** (khuyến nghị 7.1+). Tải tại <https://jrsoftware.org/isdl.php> hoặc cài bằng:
  ```powershell
  winget install JRSoftware.InnoSetup
  ```
  Nếu chỉ muốn tạo bản portable ZIP thì không cần Inno Setup (dùng `-SkipInstaller`).

## Cách build

Từ thư mục gốc của repo:

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Kết quả nằm trong `artifacts\dist\`:

| Tệp | Mô tả |
| --- | --- |
| `MyFolderInfo-Setup-<version>-x64.exe` | Bộ cài Inno Setup (tiếng Anh / Tiếng Việt), đã gồm .NET 8 runtime nên máy đích không cần cài .NET. |
| `MyFolderInfo-<version>-win-x64-portable.zip` | Bản portable, giải nén và chạy `MyFolderInfo.exe`. |
| `update.json` | Manifest cho chức năng **Hỗ Trợ → Cập nhật** của ứng dụng (version, URL tải setup, SHA-256, notes). Chỉ có khi build installer. |
| `SHA256SUMS.txt` | Mã SHA-256 của các gói trên. |

Bản publish trung gian nằm ở `artifacts\publish\win-x64\`. Thư mục `artifacts\` đã được thêm vào `.gitignore`.

### Tùy chọn

```powershell
# Bỏ qua self-test (mặc định self-test được chạy trên bản publish)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SkipTests

# Chỉ định ISCC.exe nếu Inno Setup không nằm ở đường dẫn mặc định
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -IsccPath "C:\Program Files\Inno Setup 7\ISCC.exe"

# Chỉ tạo portable ZIP, không cần Inno Setup
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SkipInstaller

# Chỉ build installer (bỏ portable ZIP)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SkipPortable

# Đặt version khác với <Version> trong MyFolderInfo.csproj
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Version 2.1.3

# Đặt URL tải installer và ghi chú phát hành trong update.json
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 `
  -UpdateBaseUrl "https://my-server.example.com/MyFolderInfo" `
  -UpdateNotes "Sửa lỗi quét thư mục; thêm menu Hỗ Trợ."
```

## Phát hành bản cập nhật

Ứng dụng kiểm tra file manifest JSON `update.json` trên server. URL mặc định của manifest nằm trong `Options.xml` (khóa `Update_Url`, mặc định là `https://raw.githubusercontent.com/dongmt2-crypto/MyFolderInfo/master/update.json`); có thể đổi bằng cách sửa `Update_Url` trong `Options.xml` cạnh file `.exe` mà không cần build lại.

Quy trình phát hành:

1. Build với `-UpdateBaseUrl` trỏ tới nơi bạn sẽ upload file setup (mặc định là GitHub Releases `https://github.com/dongmt2-crypto/MyFolderInfo/releases/download/v<version>`).
2. Upload `MyFolderInfo-Setup-<version>-x64.exe` và `MyFolderInfo-<version>-win-x64-portable.zip` (cùng `SHA256SUMS.txt` nếu muốn) lên URL đó.
3. Upload `artifacts\dist\update.json` lên URL manifest (mặc định: `update.json` ở nhánh `master` của repo, hoặc URL bạn đặt trong `Update_Url`).
4. Khi người dùng bấm **Hỗ Trợ → Cập nhật**, app tải `update.json`, hỏi người dùng đồng ý, kiểm tra SHA-256 rồi:
   - bản cài: chạy installer im lặng rồi mở bản đã cài;
   - bản portable (không có `unins000.exe` cạnh `.exe`): tải gói portable ZIP, giải nén đè lên thư mục ứng dụng, giữ nguyên `Config.xml`, `Options.xml`, `Events.xml`, rồi mở lại đúng file portable (đã là bản mới);
   - nếu thiếu gói portable hoặc thư mục không ghi được: chạy installer và mở bản đã cài thay vì file portable cũ.

Định dạng `update.json` (script build đã tự sinh các trường portable khi có tạo ZIP):

```json
{
  "version": "2.1.3",
  "url": "https://my-server.example.com/MyFolderInfo/MyFolderInfo-Setup-2.1.3-x64.exe",
  "sha256": "<64 ký tự hex>",
  "size": 51453952,
  "notes": "Ghi chú phát hành (không bắt buộc)",
  "portableUrl": "https://my-server.example.com/MyFolderInfo/MyFolderInfo-2.1.3-win-x64-portable.zip",
  "portableSha256": "<64 ký tự hex>",
  "portableSize": 67000000
}
```

## Installer cài những gì?

- Toàn bộ bản publish self-contained vào `%LOCALAPPDATA%\Programs\My Folder Info` (cài theo người dùng, **không cần quyền admin**).
  Lý do: ứng dụng đọc/ghi `Config.xml`, `Options.xml`, `Events.xml` ngay cạnh file `.exe`, nên thư mục cài phải ghi được bởi người dùng thường.
- Shortcut trong Start Menu và Desktop (Desktop được bật sẵn mặc định; có thể bỏ chọn khi cài).
- Bản portable có thêm **Công cụ → Tạo shortcut Desktop** để tạo shortcut trên Desktop trỏ tới đúng file portable đang chạy.
- Mục **Apps & features** để gỡ cài đặt.
- Khi nâng cấp/ghi đè, `Config.xml`, `Options.xml`, `Events.xml` đang có **không bị ghi đè**; các file chương trình, `Languages`, `Images` được cập nhật.
- Khi gỡ cài đặt, thư mục cài và các file `.bak`/`.tmp` do ứng dụng tạo sẽ được dọn. Log lỗi trong `%LOCALAPPDATA%\MyFolderInfo` được giữ lại.

## Ghi chú

- Version mặc định lấy từ `<Version>` trong `MyFolderInfo.csproj` (hiện tại `2.1.3`).
- Ứng dụng chỉ hỗ trợ Windows 10 1607+ / Windows 11 x64 (do dùng .NET 8 và `win-x64`).
- Nếu muốn ký số (code signing), ký file setup sau khi build bằng `signtool` với chứng chỉ của bạn.
- Có thể mở trực tiếp `MyFolderInfo.iss` bằng Inno Setup IDE sau khi đã publish vào `artifacts\publish\win-x64`; khi đó version mặc định trong script là `2.1.3` (nhớ đồng bộ với csproj).
