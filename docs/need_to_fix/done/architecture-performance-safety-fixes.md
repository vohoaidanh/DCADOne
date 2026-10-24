# Danh sách vấn đề cần xử lý: An toàn dữ liệu, Hiệu năng & Khả năng mở rộng (Architecture, Performance & Safety Fixes)

> **Mục tiêu tài liệu**: Ghi nhận toàn bộ các vấn đề kỹ thuật phát hiện qua Code Review chuyên sâu về:
> - **An toàn dữ liệu & Kiểm thử (P0)**: Lỗi xóa trắng project khi tạo mới, lỗi kiểm thử schema với `.gitignore`, nguy cơ chặn Save khi có phần tử mồ côi.
> - **Hiệu năng Hot Paths & Áp lực Bộ nhớ GC (P1/P2)**: Redraw canvas khi di chuột, bão cấp phát mảng LINQ trong render loop, rebuild hàng loạt sheet mở, thoái hóa R-Tree khi chia trục X.
> - **Khả năng mở rộng & Vòng đời Plugin (P1/P2)**: Rò rỉ bộ nhớ khi đóng tab plugin, cache thrashing với nhiều cấu hình xe, thiếu ranh giới cô lập lỗi (fault barrier), eager loading panel lúc startup.
>
> **Đối tượng sử dụng**: Các Coding Agent hoặc Developer tiếp nhận tài liệu để tiến hành triển khai sửa lỗi theo từng bước có thể xác minh độc lập.

---

## 0. Kết quả xử lý (2026-10-24)

Mọi mục đã được kiểm tra trên code thật trước khi sửa. Cách sửa không nhất thiết theo hướng dẫn ở §2: chỗ nào hướng dẫn
không phải phương án tốt nhất thì lý do được ghi trong cột "Cách xử lý". Toàn bộ 994 test xanh, build không cảnh báo.

| ID | Kết luận | Cách xử lý |
|:---|:---|:---|
| P0-01 | Đúng | Sửa ở tầng IO (commit `c572ed4`): `ProjectStorage.Create` không bao giờ ghi đè dự án khác (`ProjectExistsException`); New / Save As hỏi Thay thế / Huỷ, mặc định Huỷ. |
| P0-02 | Đúng (chỉ ảnh hưởng test) | Không bỏ qua mọi file `Classify = None` như đề xuất: như vậy một file `.json` đặt sai chỗ trong mẫu sẽ bị bỏ qua lặng lẽ. `Repo.ReadCommittedTree` chỉ bỏ dữ liệu khôi phục (đoạn đường dẫn bắt đầu bằng `.`), đúng quy tắc của `ProjectLayout`. |
| P1-01 | Sai như mô tả, nhưng có lỗ hổng thật ở tầng sâu hơn | Lệnh có sẵn không thể tạo topology mồ côi (`DeleteHarness` xoá theo, validator báo `TOPOLOGY_ORPHAN`). Lỗ hổng thật: `DocumentStore` tin mọi `IDocumentCommand`, nên lệnh plugin không kế thừa `DocumentCommand` đi vòng qua validator. Nay `DocumentStore` bọc lệnh đó trong `ValidatedCommand`. Không "dọn mồ côi khi lưu" (sẽ xoá dữ liệu lặng lẽ); kiểm tra trong `Serialize` giữ làm chốt cuối. |
| P1-02 | Đúng | `BaseLayerCache` (Dcad.Canvas): khung, scene và vùng chọn được ghi thành `SKPicture`, chỉ ghi khi cùng một khoá lặp lại ở hai frame liên tiếp (pan/zoom vẽ trực tiếp, không tốn thêm). Đo 10k đối tượng, raster CPU: frame chỉ do chuột 12,5 ms → 4,7 ms. `Renderer` vẫn stateless. |
| P1-02 (thêm) | Lỗi race không nêu trong đề xuất | `CadDrawOperation` giữ `InteractionState` đang bị UI thread sửa (HashSet `Selected`) trong khi render thread đọc. Nay control chụp `InteractionFrame` bất biến cho mỗi frame. |
| P1-03 | Đúng (phần SKPaint dùng chung đã có sẵn) | Polyline / cung tròn vẽ thẳng vào `SKPath` dùng chung (không LINQ, không mảng); struct `Placement` thay closure. Ảnh snapshot của renderer không đổi. |
| P1-04 | Đúng, nhưng lọc theo `ChangeSet` là sai | Tham chiếu chéo làm mọi thay đổi có thể ảnh hưởng mọi trang, nên lọc sẽ để lại bản vẽ cũ. Thay bằng rebuild trễ: tab ẩn chỉ đánh dấu cũ, dựng lại khi hiện ra hoặc khi `Scene` được đọc. Đã xác nhận Dock tách view khỏi cây khi đổi tab. |
| P1-05 | Đúng (đã thử nghiệm: Dock tạo nội dung một lần, nhưng không Dispose khi đóng) | `DcadDockFactory.ReleaseContent` Dispose nội dung `IDisposable` khi tab đóng (không đụng DataContext dùng chung). Hợp đồng Sdk ghi rõ. |
| P2-01 | Đúng | Chia nút theo trục mà tâm phần tử trải rộng hơn (thay vì luôn theo X). |
| P2-02 | Đúng | `ValueDictionary.SetItems` dùng builder; `RenumberWires` dùng nó, `WireNumberer` dùng `ValueDictionary.Create` (báo lỗi nếu một dây được đánh số hai lần). |
| P2-03 | Đúng | Rào chắn lỗi trong `DrcRunner`: rule lỗi → một issue Error `drc.ruleFailed`, bỏ kết quả dở dang, các rule khác vẫn chạy. |
| P2-04 | Chưa xảy ra (mới một nơi gọi), nhưng có lỗi tiềm ẩn thật | Cache tối đa 4 cấu hình / snapshot, tham chiếu chéo dùng chung. Thêm: cache cũ giữ nguyên set option của người gọi; nay chép thành `FrozenSet`. |
| P3-01 | Đúng | Nội dung panel plugin tạo khi tab hiện lần đầu; panel lỗi hiện thông báo trong tab và Output thay vì làm hỏng app. |

## 1. Bảng tổng hợp danh sách vấn đề

| ID | Mức độ | Thành phần ảnh hưởng | Tóm tắt vấn đề |
|:---|:---:|:---|:---|
| **P0-01** | **P0** | `ProjectStorage.cs`<br>`ProjectSessionViewModel.cs` | "New Project" / "Save As" âm thầm xóa sạch toàn bộ files `sheets/`, `harnesses/`, `parts/` nếu chọn trúng thư mục dcad project đã tồn tại |
| **P0-02** | **P0** | `SchemaTests.cs`<br>`ProjectLayout.cs` | `SchemaTests` ném `ArgumentOutOfRangeException` khi gặp file `.gitignore` do `ProjectStorage.EnsureGitIgnore` tự động sinh ra |
| **P1-01** | **P1** | `ProjectFormat.cs` | `ProjectFormat.Serialize` ném `InvalidOperationException` chặn người dùng Save dự án khi có `Topology` mồ côi |
| **P1-02** | **P1** | `CadCanvasControl.cs`<br>`CadDrawOperation.cs` | Canvas redraw toàn bộ khung bản vẽ và toàn bộ đối tượng vector trong Scene trên mỗi pixel di chuột / thay đổi Snap marker |
| **P1-03** | **P1** | `Renderer.cs` | Render loop cấp phát bão mảng ngắn hạn (`.Select().ToArray()`, `new SKPoint[33]`, closure `toWorld`), gây áp lực GC Gen-0 và micro-stuttering |
| **P1-04** | **P1** | `SheetEditorViewModel.cs` | `OnDocumentChanged` bỏ qua `e.Changes`, ép tất cả các tab Sheet đang mở đồng loạt xóa Scene và rebuild R-Tree |
| **P1-05** | **P1** | `MainWindowViewModel.cs`<br>`ModuleContributions.cs` | Rò rỉ bộ nhớ khi đóng tab tài liệu của Plugin do `OnSheetDocumentClosed` không hỗ trợ `IDisposable` hay lifecycle cleanup |
| **P2-01** | **P2** | `SpatialIndex.cs` | Thuật toán `Split` của R-Tree chỉ sắp xếp theo trục X (`MinX`), làm suy thoái hiệu năng truy vấn thành $O(N)$ đối với linh kiện/chân xếp dọc |
| **P2-02** | **P2** | `WireNumberer.cs`<br>`RenumberWires.cs` | Gán số dây hàng loạt gọi `result.SetItem(...)` trong vòng lặp, clone và rebalance cây đỏ đen $O(N \log N)$ thay vì dùng Builder |
| **P2-03** | **P2** | `DrcRunner.cs` | `DrcRunner.Run` thiếu `try-catch` bọc các quy tắc DRC của bên thứ 3, khiến exception của plugin làm crash ứng dụng |
| **P2-04** | **P2** | `DerivedModel.cs` | Cache đơn điểm `CacheEntry` bị ghi đè liên tục (Cache Thrashing) khi người dùng luân phiên chuyển đổi hoặc so sánh các cấu hình xe (Options/Variants) |
| **P3-01** | **P3** | `MainWindowViewModel.cs` | Khởi tạo nóng (Eager Loading) toàn bộ UI của tất cả Plugin Panel ngay lúc khởi động app thay vì trì hoãn (`Lazy`) |

---

## 2. Chi tiết các vấn đề & Hướng dẫn xử lý

---

### [P0-01] Nguy cơ mất dữ liệu: "New Project" / "Save As" xóa sạch bản vẽ khi chọn thư mục project có sẵn

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.IO.Project/ProjectStorage.cs#L58-L67`](file:///d:/PROJECT/dcad/src/Dcad.IO.Project/ProjectStorage.cs#L58-L67)
  - [`src/Dcad.IO.Project/ProjectStorage.cs#L153-L197`](file:///d:/PROJECT/dcad/src/Dcad.IO.Project/ProjectStorage.cs#L153-L197)
  - [`src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L208-L222`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L208-L222)
- **Đoạn mã hiện tại**:
  ```csharp
  // ProjectStorage.cs:
  if (Directory.Exists(folder)
      && !File.Exists(Full(folder, ProjectLayout.ProjectFile))
      && Directory.EnumerateFileSystemEntries(folder).Any())
  {
      throw new IOException($"'{folder}' is not empty and is not a dcad project; choose an empty folder.");
  }
  // WriteFiles:
  var stale = existing.Keys.Where(p => !files.ContainsKey(p)).Order(StringComparer.Ordinal).ToList();
  foreach (var path in stale)
  {
      BeforeReplace?.Invoke(path);
      File.Delete(Full(folder, path)); // Xóa toàn bộ file không có trong document mới!
      RemoveEmptyParents(folder, path);
  }
  ```
- **Hiện tượng & Hậu quả**:
  - `ProjectStorage.Save` chỉ ném lỗi nếu thư mục không rỗng **và không phải dcad project**. Nếu thư mục **đã là dcad project**, nó cho phép ghi đè.
  - Khi người dùng tạo **New Project** (`NewProjectAsync`) nhưng chọn nhầm vào thư mục project cũ, document mới là một tài liệu rỗng (`ProjectDocument.Create`).
  - Toàn bộ các file `sheets/*.json`, `harnesses/*.json`, `parts/**/*.json` của project cũ bị coi là `stale` và bị gọi `File.Delete` xóa sạch khỏi ổ cứng mà không có bất kỳ hộp thoại cảnh báo nào.
- **Yêu cầu xử lý cho Agent**:
  1. Trong `ProjectSessionViewModel.NewProjectAsync`: Kiểm tra nếu `folder` đã chứa `project.json`, bắt buộc phải từ chối hoặc hiển thị hộp thoại xác nhận ghi đè có cảnh báo rõ ràng nguy cơ mất dữ liệu.
  2. Bổ sung test case kiểm tra việc ngăn chặn vô tình xóa đè dữ liệu của project có sẵn.

---

### [P0-02] Test & Validate crash do file `.gitignore` không khớp Schema

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.IO.Project/ProjectStorage.cs#L199`](file:///d:/PROJECT/dcad/src/Dcad.IO.Project/ProjectStorage.cs#L199)
  - [`src/Dcad.IO.Project/ProjectLayout.cs#L63-L76`](file:///d:/PROJECT/dcad/src/Dcad.IO.Project/ProjectLayout.cs#L63-L76)
  - [`tests/Dcad.IO.Project.Tests/SchemaTests.cs#L73-L98`](file:///d:/PROJECT/dcad/tests/Dcad.IO.Project.Tests/SchemaTests.cs#L73-L98)
- **Đoạn mã hiện tại**:
  ```csharp
  // SchemaTests.cs:
  private static Task<JsonSchema> SchemaFor(string path)
  {
      var name = ProjectLayout.Classify(path) switch
      {
          ProjectFileKind.Project => "project",
          ...
          var kind => throw new ArgumentOutOfRangeException(nameof(path), kind, path),
      };
      ...
  }
  ```
- **Hiện tượng & Hậu quả**:
  - `ProjectStorage.EnsureGitIgnore` luôn tạo `.gitignore` trong thư mục `.dcad` khi lưu.
  - `ProjectLayout.Classify(".gitignore")` trả về `ProjectFileKind.None` (vì không có đuôi `.json`).
  - `SchemaTests.AssertValid` chỉ bỏ qua `ProjectFileKind.Extension`. Khi gặp `.gitignore` (hoặc các file hệ thống như `.DS_Store`, `desktop.ini`), nó ném `ArgumentOutOfRangeException`, làm vỡ toàn bộ bộ kiểm thử schema và các công cụ validate folder.
- **Yêu cầu xử lý cho Agent**:
  1. Trong `SchemaTests.cs`: Bỏ qua các file có `ProjectLayout.Classify(path) == ProjectFileKind.None` (hoặc các file không kết thúc bằng `.json`).
  2. Đảm bảo chạy `dotnet test --project tests/Dcad.IO.Project.Tests` xanh hoàn toàn.

---

### [P1-01] Nguy cơ không thể Save dự án khi có Topology mồ côi

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.IO.Project/ProjectFormat.cs#L55-L60`](file:///d:/PROJECT/dcad/src/Dcad.IO.Project/ProjectFormat.cs#L55-L60)
- **Đoạn mã hiện tại**:
  ```csharp
  var owned = document.Harnesses.Values.Select(h => h.TopologyId).ToHashSet();
  foreach (var orphan in document.Topologies.Keys.Where(id => !owned.Contains(id)))
  {
      throw new InvalidOperationException($"Topology '{orphan}' does not belong to a harness and cannot be saved.");
  }
  ```
- **Hiện tượng & Hậu quả**:
  - Nếu một command hoặc plugin xóa `Harness` nhưng để sót `TopologyId`, `ProjectFormat.Serialize` sẽ ném ngoại lệ `InvalidOperationException`.
  - Khi ngoại lệ này ném ra trong quá trình `SaveProject`, người dùng **bị chặn đứng hoàn toàn việc lưu file**, dẫn tới mất toàn bộ phiên làm việc.
- **Yêu cầu xử lý cho Agent**:
  - Đảm bảo trong Core, lệnh `DeleteHarness` luôn cascade xóa sạch `Topology` đi kèm.
  - Trong `ProjectFormat.Serialize`, thay vì ném ngoại lệ làm hỏng phiên làm việc của người dùng, hãy ghi nhận `ProjectIssue` cảnh báo hoặc dọn dẹp các topology mồ côi một cách an toàn.

---

### [P1-02] Canvas redraw toàn bộ Scene & Khung bản vẽ khi con trỏ chuột di chuyển

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Canvas.Avalonia/CadCanvasControl.cs#L231-L239`](file:///d:/PROJECT/dcad/src/Dcad.Canvas.Avalonia/CadCanvasControl.cs#L231-L239)
  - [`src/Dcad.Canvas.Avalonia/CadDrawOperation.cs#L71-L89`](file:///d:/PROJECT/dcad/src/Dcad.Canvas.Avalonia/CadDrawOperation.cs#L71-L89)
- **Hiện tượng & Hậu quả**:
  - Khi di chuột trên canvas, `InteractionState.Snap` hoặc `Hover` thay đổi sẽ phát sự kiện `Changed`, gọi `InvalidateVisual()`.
  - `CadDrawOperation.Render` không có layer đệm, buộc SkiaSharp phải vẽ lại toàn bộ:
    1. Khung tên, lưới trang (`DrawFrame`).
    2. Toàn bộ hình học vector của Sheet (`DrawBase`).
    3. Hình học tương tác (`DrawInteraction`).
  - Gây giật lag con trỏ chuột và tốn pin/CPU không cần thiết trên các bản vẽ mạch lớn.
- **Yêu cầu xử lý cho Agent**:
  - Nghiên cứu cơ chế render nhiều layer hoặc lưu bộ đệm tĩnh cho `DrawFrame` và `DrawBase` (dùng `SKPicture` hoặc tách control/visual layer giữa Scene và Interaction).

---

### [P1-03] Bão cấp phát bộ nhớ (GC Gen-0 Churn) ngay trên Hot Path Render

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Canvas/Rendering/Renderer.cs#L320-L325`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Rendering/Renderer.cs#L320-L325)
  - [`src/Dcad.Canvas/Rendering/Renderer.cs#L303-L318`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Rendering/Renderer.cs#L303-L318)
  - [`src/Dcad.Canvas/Rendering/Renderer.cs#L261-L272`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Rendering/Renderer.cs#L261-L272)
  - [`src/Dcad.Canvas/Rendering/Renderer.cs#L29-L33`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Rendering/Renderer.cs#L29-L33)
- **Đoạn mã hiện tại**:
  ```csharp
  // DrawPolyline:
  path.AddPoly(points.Select(ToSk).ToArray(), close: closed);

  // DrawArc:
  var points = new SKPoint[segments + 1];

  // DrawSymbol:
  Point2 ToWorld(Point2 local) { ... }
  ```
- **Hiện tượng & Hậu quả**:
  - `points.Select(ToSk).ToArray()` cấp phát một mảng `SKPoint[]` và LINQ iterator cho **từng đoạn dây điện và từng nét polyline của symbol**.
  - Mỗi cung tròn cấp phát mảng 33 phần tử.
  - Mỗi symbol cấp phát một closure delegate `ToWorld`.
  - Ở 60 FPS hoặc khi pan/zoom, hàng chục ngàn object sinh ra mỗi giây trên Gen-0 Heap, gây khựng hình định kỳ do GC thu gom rác.
- **Yêu cầu xử lý cho Agent**:
  - Viết lại `DrawPolyline`: Không dùng `Select().ToArray()`. Duyệt trực tiếp danh sách điểm, gọi `path.MoveTo` cho điểm đầu và `path.LineTo` cho các điểm tiếp theo.
  - Thay thế mảng cấp phát động trong `DrawArc` bằng buffer cố định hoặc dùng trực tiếp cung conic/arc của Skia.
  - Tái sử dụng đối tượng `SKPaint` và `SKFont` dùng chung.

---

### [P1-04] Rebuild toàn bộ Scene trên TẤT CẢ các Sheet đang mở khi có bất kỳ thay đổi nào

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/SheetEditorViewModel.cs#L608-L627`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/SheetEditorViewModel.cs#L608-L627)
- **Đoạn mã hiện tại**:
  ```csharp
  private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Rebuild();
  ```
- **Hiện tượng & Hậu quả**:
  - `e.Changes` (kiểu `ChangeSet`) chứa danh sách vi sai các Sheet/Wire/Device bị sửa đổi, nhưng `SheetEditorViewModel` không kiểm tra `e.Changes`.
  - Khi người dùng mở 10 tab bản vẽ, bất kỳ thao tác sửa đổi nào ở Sheet 1 cũng ép cả 10 SheetEditorViewModel gọi `Rebuild()`: xóa Scene, nạp lại cross-references toàn cục và dựng lại toàn bộ cây R-Tree.
- **Yêu cầu xử lý cho Agent**:
  - Kiểm tra `e.Changes`: Nếu `SheetId` của tab hiện tại không nằm trong `e.Changes.Sheets.Modified` và không có thiết bị/dây nào liên quan đến sheet này thay đổi, bỏ qua việc gọi `Rebuild()`.

---

### [P1-05] Rò rỉ bộ nhớ (Memory Leak) khi đóng tab tài liệu của Plugin

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/MainWindowViewModel.cs#L805-L811`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/MainWindowViewModel.cs#L805-L811)
  - [`src/Dcad.Sdk/Ui/ModuleContributions.cs#L72`](file:///d:/PROJECT/dcad/src/Dcad.Sdk/Ui/ModuleContributions.cs#L72)
- **Hiện tượng & Hậu quả**:
  - `OnSheetDocumentClosed(dockable)` chỉ tìm sheet ID để gọi `open.Editor.Dispose()`.
  - Khi một Plugin đóng góp một `IDocumentKind` (ví dụ: view bàn đinh dây, view tủ điện), người dùng mở tab rồi đóng tab, dockable bị đóng nhưng ViewModel/Control của Plugin **không hề được gọi `Dispose()`** hay thông báo hủy.
  - Các event subscription vào `DocumentStore` hay `IUiHost` của plugin sẽ giữ toàn bộ cây giao diện đó trong bộ nhớ vĩnh viễn.
- **Yêu cầu xử lý cho Agent**:
  - Trong `OnSheetDocumentClosed` (hoặc một handler chung cho dockable): Kiểm tra nếu DataContext hoặc Content của Dockable thực thi `IDisposable`, hãy gọi `Dispose()`.
  - Xem xét bổ sung phương thức `DestroyContent(object content)` hoặc tương đương vào `IDocumentKind` nếu cần.

---

### [P2-01] R-Tree `SpatialIndex` thoái hóa $O(N)$ do chỉ phân chia nhánh trên trục X

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Canvas/SpatialIndex.cs#L138-L148`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/SpatialIndex.cs#L138-L148)
- **Hiện tượng & Hậu quả**:
  - Trong hàm `Split(path)`, các node lá và node con luôn được sort và cắt đôi theo `MinX`.
  - Với các linh kiện có pin xếp dọc (như ECU 48-pin, hàng cọc đấu dây), bounding box của node trái và node phải sẽ chồng lấn nhau gần như hoàn toàn.
  - Cây R-Tree mất tính cân bằng không gian, biến các truy vấn `Query` và `Nearest` từ $O(\log N)$ thành $O(N)$.
- **Yêu cầu xử lý cho Agent**:
  - Cải tiến thuật toán `Split` của `SpatialIndex`: Tính độ biến thiên (hoặc độ dài bounding box) trên cả trục X và trục Y; chọn trục có khoảng biến thiên lớn hơn để thực hiện sort và phân chia nhánh.

---

### [P2-02] Gán số dây hàng loạt clone cây đỏ đen $O(N \log N)$

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Engine/Numbering/WireNumberer.cs#L46-L51`](file:///d:/PROJECT/dcad/src/Dcad.Engine/Numbering/WireNumberer.cs#L46-L51)
  - [`src/Dcad.Core/Commands/Wires/RenumberWires.cs#L22-L35`](file:///d:/PROJECT/dcad/src/Dcad.Core/Commands/Wires/RenumberWires.cs#L22-L35)
- **Hiện tượng & Hậu quả**:
  - Trong `WireNumberer.Propose` và `RenumberWires.Execute`, code lặp qua danh sách dây và gọi `wires.SetItem(id, wire)` cho từng phần tử.
  - Với một bó dây gồm 2.000 sợi, việc này tạo ra 2.000 lần clone và cân bằng lại cây `ImmutableSortedDictionary`.
- **Yêu cầu xử lý cho Agent**:
  - Mở rộng `ValueDictionary<TKey, TValue>` hỗ trợ phương thức nhận nhiều phần tử (như `SetItems(IEnumerable<KeyValuePair<TKey, TValue>>)` hoặc `CreateRange`) sử dụng `ToBuilder()` của `ImmutableSortedDictionary`.

---

### [P2-03] Thiếu Fault Barrier bảo vệ ứng dụng trước ngoại lệ của Plugin DRC

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Sdk/Drc/DrcRunner.cs#L23-L34`](file:///d:/PROJECT/dcad/src/Dcad.Sdk/Drc/DrcRunner.cs#L23-L34)
- **Hiện tượng & Hậu quả**:
  - `DrcRunner.Checked` gọi trực tiếp `rule.Check(context)` mà không có khối `try-catch`.
  - Nếu một plugin bên thứ 3 gặp lỗi (như `NullReferenceException`), toàn bộ tiến trình kiểm tra DRC bị đứt đoạn và exception có thể văng ra UI làm crash ứng dụng.
- **Yêu cầu xử lý cho Agent**:
  - Bọc lời gọi `rule.Check(context)` trong khối `try-catch`.
  - Khi bắt được ngoại lệ, ghi nhận một `DrcIssue` mức độ `DrcSeverity.Error` với thông tin quy tắc bị lỗi để người dùng biết, đồng thời cho phép các quy tắc DRC khác tiếp tục chạy.

---

### [P2-04] Cache Thrashing trong DerivedModel khi làm việc với nhiều Variant

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Engine/DerivedModel.cs#L20-L51`](file:///d:/PROJECT/dcad/src/Dcad.Engine/DerivedModel.cs#L20-L51)
- **Hiện tượng & Hậu quả**:
  - `DerivedModel` lưu cache bằng `ConditionalWeakTable<ProjectDocument, CacheEntry>`, nhưng mỗi Document chỉ giữ đúng 1 `CacheEntry`.
  - Khi người dùng so sánh hoặc luân phiên chuyển đổi giữa cấu hình xe "Base" và "Premium", việc gọi `DerivedModel.For(...)` với `EnabledOptions` khác nhau sẽ liên tục ghi đè cache, ép thuật toán Union-Find tính toán lại từ đầu toàn bộ dự án.
- **Yêu cầu xử lý cho Agent**:
  - Chuyển `CacheEntry` thành một cấu trúc hỗ trợ lưu trữ nhiều cấu hình options cho cùng một `ProjectDocument`.

---

### [P3-01] Khởi tạo nóng (Eager Loading) tất cả Plugin Panel lúc khởi động app

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/MainWindowViewModel.cs#L162-L172`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/MainWindowViewModel.cs#L162-L172)
- **Hiện tượng & Hậu quả**:
  - `PanelTabViewModel PluginTab(p) => new(..., p.CreateContent(_host))` gọi `CreateContent` cho mọi panel ngay trong constructor của `MainWindowViewModel`.
  - Làm chậm thời gian khởi động (Startup Latency) nếu cài đặt nhiều plugin có giao diện nặng.
- **Yêu cầu xử lý cho Agent**:
  - Chuyển việc tạo nội dung panel sang cơ chế `Lazy<object>` hoặc chỉ gọi `p.CreateContent` khi người dùng kích hoạt tab panel lần đầu tiên.

