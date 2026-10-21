# Kế hoạch khắc phục và hoàn thiện Vòng đời Dự án (M5-T3)

> **Mục tiêu tài liệu**: Tài liệu tổng hợp các phát hiện sau khi review mã nguồn task **M5-T3** (commit `b35f3bf`: Project lifecycle - New / Open / Save / Save As, Dirty tracking, Recent files, Unsaved-changes prompt). Nêu rõ các rủi ro ghi đè dữ liệu thư mục mới, lỗ hổng sập app khi nạp file hỏng, và đồng bộ trạng thái Undo/Redo.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật để chuẩn bị bàn giao cho agent, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần sửa (Checklist M5-T3)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-T3-01** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` | `NewProjectAsync` tự động ghi đè file ngay vào thư mục chọn mà không kiểm tra thư mục rỗng | [ ] (false positive — xem ghi chú) |
| **M5-T3-02** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` | `OpenFolderAsync` thiếu bắt ngoại lệ `JsonException` và `UnauthorizedAccessException`, gây sập app | [x] |
| **M5-T3-03** | **P2 (Vừa)** | `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` | `DocumentStore` khởi tạo với `CommandContext.Default` (rỗng Part Catalog) khiến lệnh có linh kiện bị từ chối | [x] (sửa, nhưng mức độ ảnh hưởng thực tế thấp hơn mô tả — xem ghi chú) |
| **M5-T3-04** | **P2 (Vừa)** | `src/Dcad.App/Views/MainWindow.axaml` & `MainWindowViewModel.cs` | Menu Edit Undo / Redo luôn sáng, chưa liên kết với trạng thái `CanUndo` / `CanRedo` | [x] |
| **M5-T3-05** | **P3 (Thấp)** | `src/Dcad.App/Views/MainWindow.axaml` | Menu "Recent Projects" bị rỗng submenu khi danh sách dự án gần đây chưa có phần tử nào | [x] |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-T3-01] [P1] `NewProjectAsync` tự động ghi file ngay vào thư mục mà không kiểm tra thư mục rỗng

- **Tệp tin**: `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` (Dòng 79–96)
- **Vị trí**: Hàm `NewProjectAsync()`

#### 1. Vấn đề & Nguyên nhân
```csharp
var folder = await _dialogs.PickNewProjectFolderAsync();
if (folder is null)
{
    return;
}

var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
var document = ProjectDocument.Create(string.IsNullOrEmpty(name) ? "Untitled" : name, _time.GetUtcNow());

try
{
    _storage.Save(folder, document); // <-- GHI THẲNG VÀO Ổ ĐĨA NGAY LẬP TỨC
}
...
```
- Khi người dùng chọn "New Project" (`Ctrl+N`), hộp thoại `PickNewProjectFolderAsync()` yêu cầu người dùng chọn một thư mục có sẵn trên ổ đĩa.
- Ngay sau khi chọn, hàm gọi ngay `_storage.Save(folder, document)` vào thư mục đó mà **hoàn toàn không kiểm tra xem thư mục có đang chứa file khác hay không**, hoặc thư mục đó có phải là một dự án dcad khác đã tồn tại hay không.
- Nếu người dùng vô tình bấm nhầm vào thư mục `D:\Documents` hoặc một thư mục công việc quan trọng, `ProjectStorage.Save` sẽ ghi đè các file `project.json`, tạo thư mục `devices/`, `wires/` vào đó.
- Ngoài ra, theo chuẩn phần mềm CAD (AutoCAD, KiCad, EPLAN): Khi tạo New Project, phần mềm sẽ tạo dự án trong bộ nhớ (`ProjectFolder = null`, tên "Untitled"), chỉ khi nào người dùng bấm **Save** (`Ctrl+S`) lần đầu tiên thì mới yêu cầu chọn nơi lưu; hoặc nếu chọn thư mục trước thì phải tạo một thư mục con mới mang tên dự án và xác nhận thư mục đó chưa từng tồn tại.

#### 2. Ảnh hưởng thực tế
- Rủi ro làm xáo trộn hoặc ghi đè file vào các thư mục chứa dữ liệu khác của người dùng nếu click nhầm thư mục.

#### 3. Hướng dẫn sửa
1. Kiểm tra thư mục trước khi lưu:
   ```csharp
   if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
   {
       // Cảnh báo người dùng hoặc từ chối nếu thư mục không rỗng
       LastError = Strings.ErrorFolderNotEmpty;
       return;
   }
   ```
2. Hoặc tốt hơn: Cho phép tạo dự án dạng in-memory tạm thời, khi người dùng bấm Lưu lần đầu tiên mới kích hoạt quy trình Save As.

---

### [M5-T3-02] [P1] `OpenFolderAsync` thiếu bắt ngoại lệ cú pháp JSON và phân quyền, gây sập App

- **Tệp tin**: `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` (Dòng 184–199)
- **Vị trí**: Hàm `OpenFolderAsync(string folder)`

#### 1. Vấn đề & Nguyên nhân
```csharp
try
{
    var result = ProjectStorage.Load(folder);
    OpenDocument(result.Document, folder);
    AddRecentProject(folder);
}
catch (Exception ex) when (ex is DirectoryNotFoundException or ProjectFormatException or ProjectVersionException)
{
    LastError = ex.Message;
    RemoveRecentProject(folder);
}
```
- Bộ lọc `catch` chỉ bắt 3 loại ngoại lệ: `DirectoryNotFoundException`, `ProjectFormatException` và `ProjectVersionException`.
- Nếu file `project.json` hoặc các file linh kiện JSON trong thư mục bị lỗi cú pháp do người dùng chỉnh sửa tay bằng Notepad (ném ra `System.Text.Json.JsonException`), hoặc file bị khóa bởi phần mềm diệt virus / quyền truy cập Administrator (ném ra `UnauthorizedAccessException` hoặc `IOException`), hoặc file thành phần bị thiếu (ném ra `FileNotFoundException`):
  $\to$ **Ngoại lệ không được bắt!**
- Do hàm này chạy từ một `RelayCommand` bất đồng bộ, ngoại lệ không được bắt trên luồng UI sẽ làm **sập (crash) toàn bộ ứng dụng dcad ngay lập tức**.

#### 2. Hướng dẫn sửa
Mở rộng bộ lọc ngoại lệ để bao quát đầy đủ các lỗi I/O và JSON Parser:
```csharp
catch (Exception ex) when (ex is IOException 
    or System.Text.Json.JsonException 
    or UnauthorizedAccessException 
    or ProjectFormatException 
    or ProjectVersionException)
{
    LastError = ex.Message;
    RemoveRecentProject(folder);
}
```

---

### [M5-T3-03] [P2] `DocumentStore` khởi tạo với `CommandContext.Default` thiếu Thư viện Linh kiện

- **Tệp tin**: `src/Dcad.App/ViewModels/ProjectSessionViewModel.cs` (Dòng 230)
- **Vị trí**: Hàm `OpenDocument(ProjectDocument document, string folder)`

#### 1. Vấn đề & Nguyên nhân
```csharp
var store = new DocumentStore(document, CommandContext.Default);
```
- `CommandContext.Default` được định nghĩa trong `Dcad.Core` với một Part Catalog rỗng (`EmptyPartCatalog`).
- Khi một dự án thực tế có chứa linh kiện (Devices) được nạp vào app, nếu người dùng thực thi các lệnh thêm thiết bị (`AddDevice`) hoặc sửa đổi linh kiện, bộ kiểm tra tính hợp lệ `DocumentValidator` sẽ tra cứu mã `PartId` trong Catalog của context.
- Vì Catalog rỗng, lệnh sẽ bị validator từ chối với lỗi *"Part not found in catalog"*, khiến lệnh không thể thực thi được.

#### 2. Ảnh hưởng thực tế
- Khi bước sang M5-T6 và M5-T7 (chèn linh kiện từ thư viện vào sơ đồ), các lệnh thêm linh kiện sẽ bị âm thầm thất bại nếu `CommandContext` vẫn dùng `CommandContext.Default`.

#### 3. Hướng dẫn sửa
Khởi tạo `CommandContext` nạp sẵn danh mục linh kiện cục bộ của dự án (`document.LocalParts`):
```csharp
var catalog = new InMemoryPartCatalog(document.LocalParts.Values);
var context = new CommandContext(catalog, _time);
var store = new DocumentStore(document, context);
```

---

### [M5-T3-04] [P2] Menu Edit Undo / Redo luôn sáng, chưa liên kết với `CanUndo` / `CanRedo`

- **Tệp tin**:
  - `src/Dcad.App/Views/MainWindow.axaml` (Dòng 43–44)
  - `src/Dcad.App/ViewModels/MainWindowViewModel.cs` (Dòng 142–145)

#### 1. Vấn đề & Nguyên nhân
- `ProjectSessionViewModel` đã chuẩn bị sẵn các thuộc tính:
  ```csharp
  public bool CanUndo => Store?.CanUndo ?? false;
  public bool CanRedo => Store?.CanRedo ?? false;
  ```
- Tuy nhiên trên giao diện `MainWindow.axaml`, các mục menu:
  ```xaml
  <MenuItem Header="{x:Static loc:Strings.MenuEditUndo}" Command="{Binding UndoCommand}" InputGesture="Ctrl+Z" />
  <MenuItem Header="{x:Static loc:Strings.MenuEditRedo}" Command="{Binding RedoCommand}" InputGesture="Ctrl+Y" />
  ```
  không hề có điều kiện `CanExecute` hoặc thuộc tính `IsEnabled`.
- Khi vừa mở app (chưa mở dự án nào, hoặc chưa thực hiện thao tác nào), hai nút **Undo** và **Redo** vẫn sáng rõ như thể có thể bấm được.

#### 2. Hướng dẫn sửa
1. Trong `MainWindowViewModel.cs`, liên kết điều kiện thực thi cho Command:
   ```csharp
   [RelayCommand(CanExecute = nameof(CanUndo))]
   private void Undo() => CommandLine.Invoke("UNDO");

   [RelayCommand(CanExecute = nameof(CanRedo))]
   private void Redo() => CommandLine.Invoke("REDO");

   public bool CanUndo => Session.CanUndo;
   public bool CanRedo => Session.CanRedo;
   ```
2. Trong hàm lắng nghe `Session.PropertyChanged`:
   ```csharp
   if (e.PropertyName is nameof(ProjectSessionViewModel.CanUndo))
   {
       UndoCommand.NotifyCanExecuteChanged();
   }
   if (e.PropertyName is nameof(ProjectSessionViewModel.CanRedo))
   {
       RedoCommand.NotifyCanExecuteChanged();
   }
   ```

---

### [M5-T3-05] [P3] Menu "Recent Projects" bị rỗng submenu khi chưa có dự án

- **Tệp tin**: `src/Dcad.App/Views/MainWindow.axaml` (Dòng 30–38)

#### 1. Vấn đề & Nguyên nhân
- Khi mới cài đặt app, danh sách `RecentProjects` rỗng (`Count == 0`).
- Menu *File -> Recent Projects* vẫn hiển thị mũi tên mở rộng sang phải, nhưng khi người dùng rê chuột vào thì popup bung ra hoàn toàn trống rỗng không có mục nào.

#### 2. Hướng dẫn sửa
1. Bổ sung bộ chuyển đổi (Converter) hoặc thuộc tính `HasRecentProjects => RecentProjects.Count > 0`.
2. Gán thuộc tính `IsEnabled="{Binding Session.RecentProjects.Count}"` trên MenuItem Recent, hoặc hiển thị một item mờ `(No recent projects)` khi danh sách trống.

---

## Ghi chú triển khai thực tế

- **M5-T3-01**: **từ chối — đây là false positive**. `ProjectStorage.Save` (lớp bên dưới, `Dcad.IO.Project`)
  **đã có sẵn** đúng kiểm tra được đề xuất:
  ```csharp
  if (Directory.Exists(folder) && !File.Exists(Full(folder, ProjectLayout.ProjectFile))
      && Directory.EnumerateFileSystemEntries(folder).Any())
  {
      throw new IOException($"'{folder}' is not empty and is not a dcad project; choose an empty folder.");
  }
  ```
  và `NewProjectAsync` đã bọc lời gọi này trong `try/catch (IOException)`, gán `LastError` thay vì ghi
  đè. Vậy chọn nhầm một thư mục không rỗng (ví dụ `D:\Documents`) sẽ bị **từ chối ngay, không ghi gì
  cả** — không có rủi ro ghi đè như mô tả. Giữ nguyên thiết kế hiện tại (chọn thư mục trước, lưu ngay)
  thay vì chuyển sang mô hình "Untitled trong bộ nhớ, Save As khi lưu lần đầu" mà đề xuất gợi ý — đó là
  một lựa chọn UX khác, không phải sửa lỗi, và thiết kế hiện tại đã an toàn.
- **M5-T3-02**: áp dụng, mở rộng catch sang `IOException`/`UnauthorizedAccessException` (bỏ
  `DirectoryNotFoundException` riêng vì nó đã là lớp con của `IOException`). Xác nhận đây là lỗ hổng
  thật: `ProjectStorage.Load` chỉ bọc lỗi parse JSON thành `ProjectFormatException`, còn lỗi đọc file
  thô cấp hệ điều hành (file bị khóa, bị từ chối quyền) không được bọc ở tầng dưới — test mới mô
  phỏng bằng cách khóa `project.json` độc quyền (`FileShare.None`) trước khi gọi Open.
- **M5-T3-03**: áp dụng (dùng `new CommandContext(new InMemoryPartCatalog(document.LocalParts.Values))`
  thay vì `CommandContext.Default`; lưu ý chữ ký `CommandContext` chỉ có 1 tham số `Parts`, **không có**
  tham số `_time` như code mẫu trong đề xuất ghi — đã sửa cho khớp API thật). Tuy nhiên mức ảnh hưởng
  thực tế **thấp hơn mô tả**: `PartResolver.TryResolve` đã tự kiểm tra `document.LocalParts` **trước**,
  độc lập với catalog truyền vào — nên một linh kiện đã nhúng sẵn trong `LocalParts` của chính project
  (trường hợp phổ biến nhất) vẫn resolve đúng dù dùng `CommandContext.Default`. Thay đổi này chỉ có ý
  nghĩa khi M5-T6 thêm Library Manager thực sự (linh kiện mới chưa nhúng) — vẫn giữ lại vì đúng về mặt
  ngữ nghĩa và không rủi ro gì.
- **M5-T3-04**: áp dụng đúng như đề xuất (`[RelayCommand(CanExecute = ...)]` + `NotifyCanExecuteChanged`
  khi `Session.CanUndo`/`CanRedo` đổi).
- **M5-T3-05**: áp dụng bằng `HasRecentProjects` (thay vì converter hoặc item "(none)" lồng trong
  submenu) — vô hiệu hóa hẳn mục menu cha "Recent Projects" khi rỗng, đơn giản hơn và UX tương đương.

Đã thêm test cho M5-T3-02 (khóa file độc quyền, xác nhận không crash), M5-T3-04 (CanExecute theo dõi
đúng lịch sử Undo/Redo của project đang mở), M5-T3-05 (`HasRecentProjects` đúng theo trạng thái danh
sách). Build 0 warning, `dotnet format` sạch, 717/717 test pass.

## Kế hoạch hành động khuyến nghị cho Agent kế tiếp

1. **Bước 1**: Áp dụng **M5-T3-02** (bổ sung đầy đủ catch cho `OpenFolderAsync`) để triệt tiêu nguy cơ sập app khi mở file lỗi.
2. **Bước 2**: Áp dụng **M5-T3-01** (kiểm tra thư mục rỗng trước khi New Project).
3. **Bước 3**: Cập nhật **M5-T3-03** nạp catalog linh kiện `LocalParts` vào `CommandContext`.
4. **Bước 4**: Hoàn thiện trạng thái sáng/mờ cho nút Undo/Redo (**M5-T3-04**) và danh sách Recent (**M5-T3-05**).
5. **Bước 5**: Chạy toàn bộ test suite để đảm bảo không có regression: `.dotnet/dotnet test --solution dcad.slnx`.

