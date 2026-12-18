# My Folder Info

**My Folder Info** là ứng dụng Windows viết bằng C# / WinForms (.NET 8) để quét thư mục, lưu cây thư mục dưới dạng XML, so sánh hai cây thư mục, tìm kiếm và quản lý thông tin thư mục/tập tin.

- **Phiên bản hiện tại:** 2.1.2
- **Nền tảng:** Windows 10 (1607 trở lên) / Windows 11, x64
- **Giao diện:** Tiếng Việt, English
- **Tác giả:** DongMT Nguyen — sản phẩm từ năm 2009
- **Repository:** <https://github.com/dongmt2-crypto/MyFolderInfo>
- **Bản phát hành:** <https://github.com/dongmt2-crypto/MyFolderInfo/releases>

## Mục lục

- [Tính năng chính](#tính-năng-chính)
- [Cài đặt](#cài-đặt)
- [Hướng dẫn sử dụng nhanh](#hướng-dẫn-sử-dụng-nhanh)
- [Cập nhật ứng dụng](#cập-nhật-ứng-dụng)
- [Tệp dữ liệu và cấu hình](#tệp-dữ-liệu-và-cấu-hình)
- [Build từ mã nguồn](#build-từ-mã-nguồn)
- [Cấu trúc dự án](#cấu-trúc-dự-án)
- [Kiểm thử](#kiểm-thử)

## Tính năng chính

### Quét và lưu cây thư mục

- Quét thư mục theo độ sâu tùy chọn:
  - Giới hạn số cấp (mặc định là 3 cấp, tính cả thư mục được chọn là cấp 1).
  - Quét tất cả các cấp.
  - Chỉ giữ thư mục được chọn và các mục ở cấp được chọn.
- Tùy chọn **Include Files** để quét cả tập tin; nếu bỏ chọn sẽ chỉ quét thư mục.
- Hiển thị tiến trình quét và có thể hủy giữa chừng.
- Hỗ trợ đường dẫn dài (long path), ổ đĩa mạng/SharePoint; bỏ qua các mục không đọc được thay vì dừng toàn bộ quá trình quét.
- Lưu cây thư mục thành tệp XML và mở lại sau.
- Xuất cây thư mục ra tệp văn bản, có thể giữ hoặc bỏ số thứ tự.

### Hai cây thư mục và so sánh

- **Cây bên trái:** kết quả quét thư mục hoặc tệp XML đã lưu.
- **Cây bên phải:** cây dùng để so sánh; có thể mở tệp XML, thêm cây con từ cây trái bằng menu **Thêm**, xóa node, lưu XML và xuất văn bản.
- **So sánh (Compare):** so sánh hai cây theo `CompareUrl`, đánh dấu các mục mới hơn, cũ hơn hoặc chỉ có ở một bên.
- **Địa chỉ gốc so sánh:** đổi `CompareUrl` cho một node và toàn bộ cây con của nó.
- **Thông tin node (Node Info):** xem và sửa thông tin của một node trong cây.
- **Thực thi (Execution):** mở thư mục/tập tin tương ứng bằng chương trình mặc định của Windows.
- Nút **Go to Menu** trong cửa sổ so sánh có thể kết nối SQL Server để tra cứu menu của các tệp `.exe` có trong kết quả.

### Tìm kiếm

- **Tìm trong cây:** tìm theo tên trong cây đang chọn (Search Tree 1 hoặc cây phải). Từ khóa cần ít nhất 3 ký tự; nhấn **Enter** để chuyển qua kết quả tiếp theo. Đặt từ khóa trong dấu ngoặc kép để tìm chính xác theo từ.
- **Tìm chi tiết (Search Detail):** tìm trong cây đã nạp theo tên và/hoặc khoảng kích thước (KB); có thể mở kết quả hoặc hiển thị lại trong cây.
- **Tìm trực tiếp (DirectSearch):** quét trực tiếp một thư mục/ổ đĩa mà không cần nạp cây trước; có thể bao gồm tập tin và mở kết quả ngay.

### Tiện ích

- **Hình ảnh (Gallery):** duyệt ảnh trong thư mục ảnh đã cấu hình, xoay ảnh và đặt làm hình nền desktop.
- **Sự kiện (Events):** quản lý các sự kiện hiển thị trên banner ở cây bên phải (ngày bắt đầu/kết thúc, thông điệp, ảnh).
- **Tùy chọn (Options):** đổi ngôn ngữ, kiểu sắp xếp, độ sâu mặc định và thư mục ảnh.
- **Màu sắc (Color):** tùy chỉnh màu giao diện và lưu vào `Config.xml`.
- **Hỗ trợ → Giới thiệu:** hiển thị thông tin sản phẩm.
- **Hỗ trợ → Cập nhật:** kiểm tra bản mới, hỏi xác nhận, tải và cài đặt bản cập nhật.

## Cài đặt

### 1. Bộ cài đặt (khuyến nghị)

1. Mở trang [Releases](https://github.com/dongmt2-crypto/MyFolderInfo/releases/latest).
2. Tải tệp `MyFolderInfo-Setup-<version>-x64.exe`.
3. Chạy bộ cài và làm theo hướng dẫn (có thể chọn tiếng Việt hoặc tiếng Anh).

Bộ cài:

- Cài theo người dùng vào `%LOCALAPPDATA%\Programs\My Folder Info`, **không cần quyền quản trị**.
- Đã gồm .NET 8 runtime nên máy đích không cần cài .NET.
- Tạo shortcut trong Start Menu và Desktop (bật sẵn trong trình cài đặt; có thể bỏ chọn hoặc dùng `/NOICONS`) cùng mục gỡ cài đặt trong **Apps & features**.
- Khi nâng cấp, giữ nguyên `Config.xml`, `Options.xml`, `Events.xml` hiện có.

### 2. Bản portable

1. Tải `MyFolderInfo-<version>-win-x64-portable.zip` từ trang Releases.
2. Giải nén vào một thư mục mà tài khoản của bạn có quyền ghi.
3. Chạy `MyFolderInfo.exe`.

> Ứng dụng đọc/ghi các tệp cấu hình ngay cạnh file `.exe`, vì vậy không nên đặt bản portable trong thư mục chỉ đọc (ví dụ `Program Files`).
>
> Bản portable không có shortcut sẵn. Mở ứng dụng rồi chọn **Công cụ → Tạo shortcut Desktop** để tạo shortcut `My Folder Info.lnk` trên Desktop trỏ tới đúng file portable đang chạy.

### 3. Yêu cầu hệ thống

- Windows 10 phiên bản 1607 trở lên hoặc Windows 11, kiến trúc x64.
- Bản cài đặt và bản portable không yêu cầu cài .NET riêng.
- Nếu tự build từ mã nguồn: cần **.NET SDK 8.0 trở lên**.

## Hướng dẫn sử dụng nhanh

1. Chạy **My Folder Info**.
2. Chọn **Load**, chọn thư mục cần quét và chọn phạm vi quét (số cấp, tất cả các cấp hoặc chỉ cấp được chọn).
3. Đánh dấu **Include Files** trước khi quét nếu muốn cây gồm cả tập tin.
4. Sau khi quét:
   - Chọn **Save** để lưu cây XML, hoặc **Write text** để xuất ra văn bản.
   - Dùng ô tìm kiếm bên phải để tìm node trong cây.
   - Nháy chuột phải vào node để mở **Thực thi**, **Node Info**, **Search Detail** hoặc **Địa chỉ gốc so sánh**.
5. Để so sánh hai cây:
   - Mở cây thứ hai ở khung bên phải bằng **Open** (hoặc dùng **Thêm** để sao chép cây con từ trái sang phải).
   - Chọn **Công cụ → So sánh tập tin** để xem kết quả so sánh.
   - Có thể chỉnh `CompareUrl` cho từng nhánh trước khi so sánh.
6. Các menu chính:
   - **Tùy chọn:** Options, Color.
   - **Công cụ:** So sánh tập tin, Tìm trực tiếp, Hình ảnh, Sự kiện, Tạo shortcut Desktop.
   - **Hỗ Trợ:** Giới thiệu, Cập nhật.

## Cập nhật ứng dụng

Ứng dụng kiểm tra một tệp manifest JSON `update.json` trên máy chủ. Địa chỉ manifest được lấy theo thứ tự ưu tiên:

1. Biến môi trường `MYFOLDERINFO_UPDATE_URL`.
2. Khóa `Update_Url` trong `Options.xml` cạnh file `.exe`.
3. URL mặc định trong `Model/UpdateService.cs`:
   `https://raw.githubusercontent.com/dongmt2-crypto/MyFolderInfo/master/update.json`

Khi chọn **Hỗ Trợ → Cập nhật**, ứng dụng sẽ:

1. Tải `update.json` và so sánh phiên bản với phiên bản đang chạy.
2. Thông báo nếu đã là phiên bản mới nhất.
3. Nếu có phiên bản mới, hỏi người dùng có muốn tải và cập nhật hay không.
4. Tải gói phù hợp (bộ cài, hoặc gói portable ZIP nếu đang chạy bản portable), hiển thị tiến trình và cho phép hủy.
5. Kiểm tra SHA-256 của file tải về.
6. Cập nhật và khởi động lại:
   - **Bản cài:** chạy bộ cài ở chế độ im lặng, gỡ file tạm và mở bản vừa cài.
   - **Bản portable** (không có `unins000.exe` cạnh file `.exe`): dùng gói portable ZIP, giải nén đè lên thư mục ứng dụng, giữ nguyên `Config.xml`, `Options.xml`, `Events.xml`, rồi mở lại đúng file portable đó (đã là bản mới).
   - Nếu manifest không có gói portable hoặc thư mục portable không ghi được, ứng dụng chuyển sang chạy bộ cài và mở bản đã cài (không mở lại file portable cũ).

Định dạng `update.json`:

```json
{
  "version": "2.1.2",
  "url": "https://github.com/dongmt2-crypto/MyFolderInfo/releases/download/v2.1.2/MyFolderInfo-Setup-2.1.2-x64.exe",
  "sha256": "<64 ký tự hex>",
  "size": 51448999,
  "notes": "Ghi chú phát hành",
  "portableUrl": "https://github.com/dongmt2-crypto/MyFolderInfo/releases/download/v2.1.2/MyFolderInfo-2.1.2-win-x64-portable.zip",
  "portableSha256": "<64 ký tự hex>",
  "portableSize": 67011631
}
```

`portableUrl` và `portableSha256` là tùy chọn nhưng cần có để cập nhật trực tiếp bản portable. Có thể dùng URL tương đối so với URL của manifest.

Chi tiết cách tạo bản phát hành và bộ cài xem tại [`installer/README.md`](installer/README.md).

## Tệp dữ liệu và cấu hình

Các tệp sau nằm **cạnh file `MyFolderInfo.exe`** (với bản cài: `%LOCALAPPDATA%\Programs\My Folder Info`):

| Tệp / thư mục | Vai trò |
| --- | --- |
| `Config.xml` | Màu sắc giao diện (theme). |
| `Options.xml` | Tùy chọn: ngôn ngữ (`Language`), sắp xếp (`Sort_No`), độ sâu (`Load2level`), thư mục ảnh (`Image_Dir`), URL cập nhật (`Update_Url`). |
| `Events.xml` | Danh sách sự kiện hiển thị trên banner. |
| `Languages\*.xml` | Tệp ngôn ngữ (`Vietnamese.xml`, `English.xml`); có thể thêm ngôn ngữ mới. |
| `Images\` | Ảnh dùng cho Gallery và sự kiện. |

- Các tệp XML được ghi theo kiểu atomic (qua file tạm rồi thay thế), nên có thể xuất hiện file `.tmp` / `.bak` tạm thời.
- Khi nâng cấp bằng bộ cài, `Config.xml`, `Options.xml`, `Events.xml` **không bị ghi đè**.
- Log lỗi được ghi tại `%LOCALAPPDATA%\MyFolderInfo\error.log`.
- Nếu helper cập nhật portable không ghi đè được tệp nào, chi tiết được ghi tại `update-error.log` cạnh file `.exe`.
- Báo cáo self-test được ghi tại `%LOCALAPPDATA%\MyFolderInfo\selftest.txt`.

### Ghi đè URL cập nhật

Có thể đổi URL kiểm tra cập nhật mà không cần build lại bằng cách sửa `Options.xml`:

```xml
<dsname>
  <thuoc_tinh>Update_Url</thuoc_tinh>
  <ten_tt>aa</ten_tt>
  <gia_tri>https://server-cua-ban.com/MyFolderInfo/update.json</gia_tri>
</dsname>
```

Manifest và bộ cài nên được phục vụ qua HTTPS.

## Build từ mã nguồn

### Yêu cầu

- Windows 10/11 x64.
- [.NET SDK 8.0](https://dotnet.microsoft.com/download) trở lên.
- [Inno Setup 6.5+](https://jrsoftware.org/isdl.php) (khuyến nghị 7.x) nếu muốn tạo bộ cài `.exe`.

### Build và chạy

```powershell
git clone https://github.com/dongmt2-crypto/MyFolderInfo.git
cd MyFolderInfo

dotnet restore MyFolderInfo.csproj
dotnet build MyFolderInfo.csproj -c Release
dotnet run --project MyFolderInfo.csproj -c Release
```

Hoặc chạy trực tiếp file đã build trong `bin\Release\net8.0-windows\`.

### Tạo bộ cài và bản portable

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Kết quả nằm trong `artifacts\dist\`:

- `MyFolderInfo-Setup-<version>-x64.exe` — bộ cài Inno Setup.
- `MyFolderInfo-<version>-win-x64-portable.zip` — bản portable.
- `update.json` — manifest cập nhật.
- `SHA256SUMS.txt` — mã SHA-256 của các gói.

Xem thêm các tùy chọn build (`-SkipTests`, `-SkipInstaller`, `-SkipPortable`, `-Version`, `-UpdateBaseUrl`, `-UpdateNotes`, `-IsccPath`) trong [`installer/README.md`](installer/README.md).

## Cấu trúc dự án

```text
.
├─ Program.cs                  # Điểm khởi chạy, single-instance, xử lý lỗi toàn cục, --selftest
├─ FolderInfo.cs               # Form chính: quét, hai cây, tìm kiếm, menu, cập nhật
├─ FolderInfo.Designer.cs      # Giao diện form chính
├─ SelfTest.cs                 # Bộ kiểm thử tự động chạy không cần giao diện
├─ Model/
│  ├─ ClassData.cs             # Trạng thái và tùy chọn runtime
│  ├─ ClassLanguage.cs         # Nạp chuỗi giao diện từ Languages\*.xml
│  ├─ ClassOptions.cs          # Đọc/ghi Options.xml
│  ├─ ClassTree.cs             # Mô hình một node trong cây thư mục
│  ├─ GetMyFiles.cs            # Truy cập hệ thống tệp an toàn
│  ├─ Infrastructure.cs        # AppPaths, ErrorLog, XmlStore, ...
│  ├─ PathProbe.cs             # Kiểm tra đường dẫn, ổ đĩa mạng
│  ├─ ThemeStore.cs            # Đọc/ghi theme trong Config.xml
│  ├─ TreeLib.cs               # Dựng cây, tìm kiếm, sao chép/xóa node
│  └─ UpdateService.cs         # Kiểm tra manifest, tải và xác minh bản cập nhật
├─ UI/                         # Các cửa sổ và điều khiển phụ (Options, Color, Compare, ...)
├─ Languages/                  # Tệp ngôn ngữ Tiếng Việt / English
├─ Images/                     # Ảnh mặc định cho Gallery / sự kiện
├─ Config.xml                  # Theme mặc định
├─ Options.xml                 # Tùy chọn mặc định
├─ Events.xml                  # Sự kiện mặc định
├─ installer/                  # Script build installer, Inno Setup, tài liệu phát hành
├─ update.json                 # Manifest cập nhật đang phát hành
└─ artifacts/                  # Kết quả build (không commit, nằm trong .gitignore)
```

## Kiểm thử

Ứng dụng có sẵn bộ self-test chạy ở chế độ headless:

```powershell
MyFolderInfo.exe --selftest
```

Hoặc với bản build từ mã nguồn:

```powershell
dotnet run --project MyFolderInfo.csproj -c Release -- --selftest
```

- Mã thoát `0` nếu tất cả kiểm tra đều đạt.
- Kết quả được ghi tại `%LOCALAPPDATA%\MyFolderInfo\selftest.txt`.
- Script `installer\build-installer.ps1` tự động chạy self-test trên bản publish trước khi đóng gói (trừ khi truyền `-SkipTests`).

## Liên hệ và báo lỗi

- GitHub Issues: <https://github.com/dongmt2-crypto/MyFolderInfo/issues>
- GitHub Releases: <https://github.com/dongmt2-crypto/MyFolderInfo/releases>

---

**My Folder Info** — Sản phẩm của DongMT Nguyen từ năm 2009.
