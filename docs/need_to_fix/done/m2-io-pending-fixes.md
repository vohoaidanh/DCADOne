# Kế hoạch cải tiến và tối ưu hóa Stage M2 — Project File I/O (`Dcad.IO.Project`)

> **Mục tiêu tài liệu**: Tổng hợp chi tiết các phát hiện và giải pháp tối ưu cho module **`Dcad.IO.Project`** (Milestone M2). Tập trung vào loại bỏ I/O thừa khi lưu đĩa, chuyển sang lưu bất đồng bộ (`SaveAsync`) không chặn UI Thread, tránh phân mảnh bộ nhớ Large Object Heap (LOH) khi tuần tự hóa JSON, áp dụng Lazy Loading cho thư viện linh kiện và sao lưu vi sai.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M2)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M2-01** | **P0 (Cực kỳ nghiêm trọng)** | `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 149–153) | `WriteFiles` đọc lại TOÀN BỘ file dự án từ ổ đĩa trước mỗi lần lưu (Read-All Before Write) $\rightarrow$ Tốn 60–80 MB I/O mỗi lần ấn `Ctrl+S` | [ ] (không áp dụng — đã đo, phần đọc không phải nút thắt) |
| **M2-02** | **P1 (Khựng giao diện)** | `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 54–67)<br>`src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` | `ProjectStorage.Save` hoàn toàn đồng bộ trên UI Thread $\rightarrow$ Micro-freeze 200–800ms mỗi khi Save hoặc Auto-save | [x] (lưu nền ở tầng App, có xếp hàng và chờ khi đóng) |
| **M2-03** | **P1 (Quá tải RAM / GC)** | `src/Dcad.IO.Project/ProjectFormat.cs` (Dòng 30–77) | `Serialize` gom toàn bộ file dự án vào RAM cùng một lúc (`SortedDictionary<string, byte[]>`) $\rightarrow$ Đẩy mảng lớn vào LOH, kích hoạt GC Gen-2 | [ ] (không áp dụng) |
| **M2-04** | **P2 (Khởi động chậm)** | `src/Dcad.IO.Project/Library/LibraryStore.cs` (Dòng 49–65, 101–134) | `LibraryStore.Load` đọc và xác thực toàn bộ Part JSON ngay khi mở App $\rightarrow$ Mất 5–15 giây khởi động khi thư viện có hàng nghìn part | [ ] (không áp dụng — đã có kế hoạch: ADR 0011 / M9-T5) |
| **M2-05** | **P2 (Dung lượng ổ đĩa)** | `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 204–225) | Sao chép toàn bộ dự án (Full Backup) mỗi lần lưu $\rightarrow$ Gây phình to thư mục `.backup/` hàng trăm MB | [ ] (không áp dụng — sẽ phá ngữ nghĩa `RestoreBackup`) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M2-01] [P0] `ProjectStorage.WriteFiles` đọc lại TOÀN BỘ file của dự án từ ổ đĩa trước mỗi lần lưu

- **Tệp tin**: `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 149–153)
- **Vị trí**: Hàm `WriteFiles(string folder, IReadOnlyDictionary<string, byte[]> files)`

#### 1. Vấn đề & Nguyên nhân
```csharp
var (existing, _) = ReadProjectFiles(folder);
var changed = files.Where(f => !existing.TryGetValue(f.Key, out var old) || !old.AsSpan().SequenceEqual(f.Value))
    .Select(f => f.Key)
    .ToList();
```
- Để xác định file nào bị thay đổi (`changed`), `WriteFiles` gọi `ReadProjectFiles(folder)`: hàm này quét toàn bộ cây thư mục `sheets/`, `harnesses/`, `parts/`, `ext/` và đọc nhị phân từng file bằng `File.ReadAllBytes(path)` lên bộ nhớ.
- Trong dự án ô tô lớn (50 sheets, 200 parts, dung lượng 25–30 MB JSON):
  1. Ứng dụng đọc toàn bộ 25–30 MB dữ liệu cũ từ SSD/HDD lên RAM.
  2. So sánh từng byte (`SequenceEqual`).
  3. Ghi toàn bộ 25–30 MB bản sao vào thư mục `.backup/<timestamp>/`.
  4. Ghi các file thay đổi vào file tạm `.tmp`.
  5. Đổi tên đè vào file chính thức.
- Tổng lưu lượng đọc/ghi đĩa lên tới **60–80 MB cho MỖI LẦN BẤM Ctrl+S**, gây lãng phí băng thông I/O và tăng hao mòn ổ cứng SSD không cần thiết.

#### 2. Hướng dẫn sửa
- Không đọc lại toàn bộ file từ đĩa. Tận dụng `ChangeSet` từ `DocumentStore` (đã biết chính xác Sheet nào, Part nào bị sửa đổi trong phiên làm việc) hoặc lưu trữ bảng băm mã SHA256 / Timestamp của các file trong phiên làm việc để phát hiện thay đổi nhanh $O(1)$.
- Chỉ đọc hoặc ghi trực tiếp những file có trong danh sách thay đổi.

---

### [M2-02] [P1] `ProjectStorage.Save` hoàn toàn đồng bộ, chặn luồng UI (Synchronous File I/O on UI Thread)

- **Tệp tin**: `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 54–67)
- **Vị trí**: Hàm `Save(string folder, ProjectDocument document)`

#### 1. Vấn đề & Trải nghiệm người dùng (UX)
```csharp
public ProjectSaveResult Save(string folder, ProjectDocument document)
```
- Trong `ProjectSessionViewModel.cs` (tầng App):
```csharp
private async Task<bool> SaveAsync()
{
    ...
    _storage.Save(ProjectFolder, Store.Current); // <-- LỆNH ĐỒNG BỘ CHẶN UI THREAD
}
```
- Quá trình tuần tự hóa JSON và toàn bộ chuỗi đọc/ghi I/O nặng nề được thực thi đồng bộ ngay trên luồng UI.
- Khi dự án lớn dần, mỗi lần kỹ sư ấn `Ctrl+S` hoặc khi tính năng Auto-save kích hoạt ngầm, con trỏ chuột sẽ bị đứng hình xoay tròn từ 200ms đến 800ms.

#### 2. Hướng dẫn sửa
- Xây dựng phương thức `SaveAsync(string folder, ProjectDocument document, CancellationToken ct = default)`:
```csharp
public async Task<ProjectSaveResult> SaveAsync(string folder, ProjectDocument document, CancellationToken ct = default)
{
    return await Task.Run(() => Save(folder, document), ct);
}
```
- Đưa toàn bộ quá trình tuần tự hóa và ghi đĩa ra luồng nền, đảm bảo luồng UI luôn duy trì 60 FPS mượt mà.

---

### [M2-03] [P1] Tuần tự hóa JSON toàn bộ dự án vào RAM cùng một lúc (`SortedDictionary<string, byte[]>`)

- **Tệp tin**: `src/Dcad.IO.Project/ProjectFormat.cs` (Dòng 30–77)
- **Vị trí**: Hàm `Serialize(ProjectDocument document)`

#### 1. Vấn đề & Áp lực bộ nhớ
```csharp
public static IReadOnlyDictionary<string, byte[]> Serialize(ProjectDocument document)
{
    var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
    {
        [ProjectLayout.ProjectFile] = DcadJson.Serialize(...),
        [ProjectLayout.DevicesFile] = DcadJson.Serialize(...),
        ...
    };
    foreach (var sheet in document.Sheets.Values) ...
    foreach (var harness in document.Harnesses.Values) ...
    foreach (var part in document.LocalParts.Values) ...
```
- Hàm `Serialize` tuần tự hóa đồng loạt tất cả các file trong dự án thành mảng byte `byte[]` và lưu trong một từ điển lớn trên RAM trước khi ghi xuống đĩa.
- Các mảng `byte[]` có kích thước lớn (> 85.000 bytes) sẽ rơi thẳng vào Large Object Heap (LOH) của .NET, gây phân mảnh bộ nhớ và kích hoạt GC Gen-2 nặng nề.

#### 2. Hướng dẫn sửa
- Áp dụng cơ chế Stream trực tiếp: Ghi thẳng DTO ra `FileStream` thông qua `JsonSerializer.SerializeAsync(stream, dto, DcadJson.Options)` thay vì lưu toàn bộ mảng byte trung gian trong bộ nhớ.
- Khi ghi file tạm `.tmp`, mở `FileStream` và stream dữ liệu JSON trực tiếp xuống đĩa.

---

### [M2-04] [P2] `LibraryStore.Load` đọc và xác thực toàn bộ Part JSON ngay khi mở App

- **Tệp tin**: `src/Dcad.IO.Project/Library/LibraryStore.cs` (Dòng 49–65, 101–134)
- **Vị trí**: Hàm `Load` và `LoadParts`

#### 1. Vấn đề & Khởi động chậm
```csharp
foreach (var file in Directory.EnumerateFiles(partsRoot, "*", options)...)
{
    var part = ReadPart(library, file, relative, issues, migrations);
    ...
    var report = PartValidator.Validate(part);
}
```
- Khi thư viện linh kiện ô tô mở rộng lên hàng nghìn part (vỏ giắc, đầu cosse, rơ-le, cầu chì của TE, Deutsch, Yazaki):
  - Hàm `LibraryStore.Load` quét mọi file JSON, đọc toàn bộ byte, deserialize và chạy `PartValidator.Validate` cho **tất cả part trong thư viện ngay khi khởi động ứng dụng**.
  - Ứng dụng mất từ 5 đến 15 giây chỉ để mở màn hình chính dù người dùng có thể chỉ mở app để xem nhanh một trang bản vẽ.

#### 2. Hướng dẫn sửa
- Áp dụng cơ chế **Lazy Loading** hoặc sử dụng cơ sở dữ liệu chỉ mục SQLite nhẹ:
  - Khi khởi động chỉ nạp metadata tóm tắt (`PartId`, `Category`, `Description`, `Manufacturer`) để phục vụ tìm kiếm trong Catalog Pane.
  - Chỉ đọc đầy đủ thông số hình học, chân pin, cavity khi linh kiện thực sự được chọn hoặc kéo vào bản vẽ.

---

### [M2-05] [P2] Backup đầy đủ (Full Backup) mỗi lần lưu gây phình to thư mục dự án

- **Tệp tin**: `src/Dcad.IO.Project/ProjectStorage.cs` (Dòng 204–225)
- **Vị trí**: Hàm `CreateBackup`

#### 1. Vấn đề
- Mỗi lần lưu, hệ thống sao chép toàn bộ dự án vào thư mục `.backup/<timestamp>/`.
- Dù có hàm `PruneBackups` giữ lại 5 bản gần nhất, việc nhân bản 5 lần toàn bộ file JSON của dự án lớn có thể chiếm hàng trăm MB trên ổ cứng người dùng.

#### 2. Hướng dẫn sửa
- Áp dụng cơ chế sao lưu vi sai (Differential Backup):
  - Chỉ copy những file sắp bị ghi đè hoặc thay đổi vào thư mục backup của phiên đó thay vì copy toàn bộ thư mục dự án.
  - Các file không thay đổi có thể trỏ symlink hoặc bỏ qua sao lưu lặp lại.

---

## Ghi chú triển khai thực tế (2026-10-21)

Đã đo thật bằng một chương trình nháp (ngoài repo), build Release, trên project tổng hợp cỡ lớn: 2.000 device, 5.000 dây, 50 sheet.

| Phép đo | Kết quả |
|---|---|
| `ProjectFormat.Serialize` | 55 file, **2,43 MiB** tổng; file lớn nhất `wires.json` 1,8 MiB |
| Lưu lần đầu (thư mục mới) | ~724 ms |
| Lưu khi **không** thay đổi (gồm đọc lại toàn bộ + so sánh + serialize) | **~89 ms** |
| Lưu khi đổi một chi tiết nhỏ (đọc lại + backup đầy đủ + ghi) | **~590–680 ms** |
| Thư mục project kèm 5 bản backup | ~9,7 MiB |
| Load | ~404 ms |

- **M2-01 — không áp dụng; tiền đề sai.**
  - Dung lượng thực tế ~2,4 MiB, không phải 25–30 MB. Toàn bộ bước đọc lại + so sánh + serialize chỉ ~89 ms (đo khi lưu không thay đổi).
  - ~600 ms của một lần lưu có thay đổi nằm ở chỗ khác: **ghi bền vững** (`FileOptions.WriteThrough` + `Flush(true)`, tức fsync) từng file của bản backup đầy đủ, cỡ ~10 ms/file × 55 file.
  - Việc đọc lại cũng là cần thiết: nó vừa là nguồn dữ liệu cho bản backup của phiên bản bị thay thế, vừa đảm bảo sau khi lưu thì thư mục đúng bằng tài liệu ngay cả khi file bị sửa từ bên ngoài (git checkout, công cụ khác). Dùng `ChangeSet` hoặc bảng băm trong phiên sẽ bỏ sót các thay đổi bên ngoài đó.
- **M2-02 — đúng, đã sửa ở tầng App** (không thêm `SaveAsync` vào `Dcad.IO.Project`; `Task.Run` quanh hàm đồng bộ là việc của tầng gọi).
  - `ProjectSessionViewModel` ghi file trên luồng nền. Tài liệu là snapshot bất biến, nên người dùng vẫn sửa tiếp được trong lúc lưu.
  - Các lần ghi được xếp hàng tuần tự, không bao giờ chạy song song.
  - Snapshot vừa lưu trở thành baseline. Nếu người dùng sửa trong lúc đang lưu thì project vẫn bị đánh dấu dirty, và phần sửa đó không bị ghi lẫn vào.
  - `ResolveUnsavedChangesAsync` (đóng app / New / Open) **chờ lần lưu đang chạy xong** trước, nên app không thoát hay đổi project khi đang ghi dở. Trạng thái "đã lưu" được cập nhật bên trong chính task ghi, trước khi task hoàn tất, để tránh race "hỏi lưu lại dù vừa lưu xong".
  - Bắt thêm `UnauthorizedAccessException` (thư mục chỉ đọc / không có quyền), trước đây có thể làm sập lệnh async.
  - Thanh trạng thái hiện "Đang lưu..." (`IsSaving`).
  - Có test: trạng thái `IsSaving`, sửa trong lúc lưu, chờ lưu khi đóng; chạy lặp 5 lần không chập chờn.
- **M2-03 — không áp dụng.**
  - Mỗi lần lưu chỉ cấp phát ~2,4 MiB (một vài mảng > 85 KB vào LOH), và việc lưu là thao tác thưa, do người dùng kích hoạt. Áp lực GC không đáng kể.
  - Mảng byte trong bộ nhớ là **bắt buộc** cho hai tính chất có chủ đích của M2-T8: so sánh với nội dung cũ để "lưu tài liệu không đổi thì không ghi gì", và ghi file tạm rồi mới thay thế. Stream thẳng xuống đĩa sẽ mất cả hai.
- **M2-04 — không áp dụng ở đây.**
  - Thư viện bundle hiện có ~23 part, nạp tức thì.
  - Thư viện lớn của người dùng/công ty đã có thiết kế riêng: chỉ mục SQLite (ADR 0011), làm ở M9-T5 Library Manager. Đề xuất này trùng với việc đã lên kế hoạch.
- **M2-05 — không áp dụng.**
  - `RestoreBackup` có ngữ nghĩa "làm thư mục project **bằng đúng** bản backup". Backup vi sai (chỉ file thay đổi) sẽ phá ngữ nghĩa này: khôi phục sẽ xóa mọi file không có trong backup.
  - Symlink thì mâu thuẫn với quy tắc an toàn hiện có (dcad từ chối link trong thư mục project).
  - Dung lượng bị chặn ở 5 × kích thước project (~10 MiB ở quy mô trên).
  - Vì lưu đã chạy nền (M2-02), chi phí fsync của backup không còn chặn giao diện. Nếu sau này project thật lớn hơn nhiều, nên đề xuất ADR để thay đổi định dạng backup (ví dụ backup kèm manifest băm), thay vì vá trong `ProjectStorage`.
- **Kiểm thử:** build 0 warning, `dotnet format` sạch, 791/791 test pass.

