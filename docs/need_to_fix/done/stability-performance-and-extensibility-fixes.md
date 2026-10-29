# Danh sách vấn đề cần xử lý: Độ ổn định, Hiệu năng & Kiến trúc mở rộng (Stability, Performance & Extensibility Fixes)

> **Mục tiêu tài liệu**: Ghi nhận toàn bộ các vấn đề kỹ thuật phát hiện qua Code Review đợt 2 (Milestone U2.5 - ADR 0016) về:
> - **Độ ổn định & Luồng bất đồng bộ (P0/P1)**: Chuỗi task Save/Autosave bị nhiễm độc (poisoned task chain) gây tê liệt lưu file, delegate content của dockable bị đánh giá lại gây nhân bản ViewModel.
> - **Hiệu năng & Tối ưu hóa UI (P1)**: Thuật toán đối soát $O(N^2)$ chạy ngầm khi tab ẩn trong `WireListViewModel` và `DeviceGridViewModel`, bộ kiểm định toàn dự án chạy đồng bộ trên mọi command.
> - **Kiến trúc module & Khả năng mở rộng (P1/P2)**: Thiếu máy trạng thái chuyển đổi Workspace (Workspace State Machine theo ADR 0016), `IUiHost.Selection` thiếu khả năng tương tác với Symbol/Sheet cho Plugin.
>
> **Đối tượng sử dụng**: Coding Agent hoặc Developer tiếp nhận tài liệu để tiến hành kiểm tra và thực hiện sửa lỗi (fix) tuần tự, có test case xác minh cho từng mục.

---

## 0. Kết quả xử lý (2026-10-29)

Mọi mục đã kiểm tra trên code thật (STAB-01 có test tái hiện lỗi trước khi sửa, PERF-02 được đo). 999 test xanh, build không cảnh báo.

| ID | Kết luận | Cách xử lý |
|:---|:---|:---|
| STAB-01 | Đúng, nghiêm trọng (test tái hiện: lỗi lọt ra ngoài lệnh Save) | Không chỉ bọc `await previous`: mỗi lần ghi là một rào chắn lỗi (mọi lỗi không chết người → `LastError`, trả `false`), và mọi chỗ chờ hàng đợi - kể cả khi đóng app (`ResolveUnsavedChangesAsync`, `WaitForWritesAsync`) - đi qua `AfterAsync`. Autosave hỏng được thử lại ở lần hẹn giờ sau. |
| STAB-02 | Đúng về hợp đồng; cách memoize trong đề xuất có rủi ro | Trả lại cùng một control khi Dock dựng lại tab có thể gây "control already has a visual parent". Dùng cơ chế chính thức `ControlRecycling` của Dock (giữ control theo dockable, tự tách khỏi cha cũ), cộng memoize trong factory để hợp đồng "một nội dung mỗi tab" đúng cả khi không có cửa sổ; đóng tab xoá luôn mục trong cache recycling (nếu không sẽ thành rò rỉ mới). |
| PERF-01 | Đúng một phần; lọc theo `Wires` như đề xuất là sai | Bảng dây hiện tag thiết bị ở cột Từ/Đến, nên lọc theo `Wires` **và** `Devices`; bảng thiết bị lọc theo `Devices`. Bảng dây ẩn thì hoãn cập nhật. O(N²) chỉ xảy ra khi đổi thứ tự hàng loạt (bản thân `ObservableCollection.Move` đã O(N)), giữ nguyên. Bảng thiết bị hoãn khi ẩn ở U2.5 b2 (cần đi cùng vùng chọn). |
| PERF-02 | Đúng (đo: ~30 ms / lệnh với 3 000 thiết bị, ~11 ms là validator) | Không làm kiểm định vi sai ngay: bất biến đan chéo giữa thực thể, sót một quan hệ là dữ liệu sai lọt qua lưới an toàn trung tâm. Ghi số đo và hai hướng (giảm hằng số trước; vi sai có bản đồ phụ thuộc và test so sánh với kiểm định đầy đủ) vào `open-questions.md` D9; benchmark `ValidatorBenchmarkTests` làm chốt hồi quy. |
| ARCH-01 | Là tính năng chưa tới lượt, không phải lỗi | Mới có một workspace; theo ADR 0016 ("hợp đồng chỉ lớn lên khi có nơi cần") cơ chế chuyển workspace làm cùng U4.1. Ghi trong PLAN. |
| ARCH-02 | Là tính năng chưa tới lượt | Thêm vào U2.5 b3 (trang sơ đồ vào module) theo dạng `EntityRef` của U3.3, tránh đổi API hai lần. Ghi trong PLAN. |

## 1. Bảng tổng hợp danh sách vấn đề

| ID | Mức độ | Thành phần ảnh hưởng | Tóm tắt vấn đề |
|:---|:---:|:---|:---|
| **STAB-01** | **P0** | `ProjectSessionViewModel.cs` | Chuỗi Task Save/Autosave bị nhiễm độc (`await previous;` nằm ngoài `try/catch`), khi một tác vụ gặp lỗi ngoại lệ sẽ làm tê liệt vĩnh viễn tính năng Save và có thể crash app |
| **STAB-02** | **P1** | `DcadDockFactory.cs`<br>`WiresDocumentKind.cs` | Delegate `document.Content` bị Dock.Avalonia đánh giá lại khi kéo thả tab, gây nhân bản ViewModel và tạo nhiều instance chạy ngầm nhận event trùng lặp |
| **PERF-01** | **P1** | `WireListViewModel.cs`<br>`DeviceGridViewModel.cs` | Thuật toán đối soát $O(N^2)$ chạy liên tục trên UI thread ngay cả khi Tab đang ẩn, bỏ qua vi sai `e.Changes` |
| **PERF-02** | **P1** | `DocumentCommand.cs`<br>`DocumentValidator.cs` | Toàn bộ bộ kiểm định dự án (`Checker.Run`) duyệt qua 100% entity đồng bộ trên UI thread ở MỌI command đơn lẻ |
| **ARCH-01** | **P1** | `MainWindowViewModel.cs`<br>`MainWindow.axaml` | Chưa có máy trạng thái chuyển đổi Workspace (Workspace State Machine), thanh selector chỉ là UI tĩnh, Ribbon và NavTabs bị gán cứng |
| **ARCH-02** | **P2** | `UiHost.cs` | `IUiHost.Selection` thiếu API chọn Symbol trên Sheet, cản trở tính năng Cross-probing giữa Plugin và Canvas |

---

## 2. Chi tiết các vấn đề & Hướng dẫn xử lý cho Agent

---

### [STAB-01] Chuỗi Task nối tiếp bị "nhiễm độc" (Poisoned Task Chain) làm tê liệt cơ chế Lưu dự án

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L117-L130`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L117-L130)
  - [`src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L405-L444`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/ProjectSessionViewModel.cs#L405-L444)
- **Đoạn mã hiện tại**:
  ```csharp
  // WriteAfterAsync:
  private async Task<bool> WriteAfterAsync(Task previous, string folder, ProjectDocument document, bool replace, Action onSaved)
  {
      await previous; // <-- NẰM NGOÀI KHỐI TRY-CATCH!
      IsSaving = true;
      try
      {
          await Task.Run(() => ...);
          ...
          return true;
      }
      catch (ProjectExistsException) { ... }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ... }
      finally { IsSaving = false; }
  }

  // AutosaveAfterAsync:
  private async Task<bool> AutosaveAfterAsync(Task previous, string folder, ProjectDocument document)
  {
      await previous; // <-- NẰM NGOÀI KHỐI TRY-CATCH!
      try
      {
          await Task.Run(() => _autosave.Write(folder, document));
          return true;
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ... }
  }
  ```
- **Hiện tượng & Hậu quả kỹ thuật**:
  1. Các tác vụ ghi file được nối đuôi tuần tự thông qua biến `_lastWrite`:
     `_lastWrite = WriteAfterAsync(_lastWrite, ...);`
  2. Khối `try-catch` trong `WriteAfterAsync` chỉ bắt `IOException`, `UnauthorizedAccessException` và `ProjectExistsException`. Nếu `_storage.Save` hoặc `ProjectFormat.Serialize` ném bất kỳ ngoại lệ nào khác (ví dụ: `InvalidOperationException`, `ProjectFormatException`):
     - Task `_lastWrite` sẽ rơi vào trạng thái lỗi (`Faulted`).
  3. Ở lần Save hoặc Autosave tiếp theo:
     - Lệnh `await previous;` nằm ngoài `try` sẽ **ném lại chính ngoại lệ của task bị lỗi trước đó**.
  4. **Hậu quả 1:** Trong timer autosave (`OnAutosaveTimer` gọi `_ = AutosaveAsync()`), ngoại lệ này không được ai `await` hay bắt lại, có thể dẫn đến **Crash ứng dụng** qua `TaskScheduler.UnobservedTaskException` hoặc unhandled async exception trên Dispatcher.
  5. **Hậu quả 2:** Toàn bộ các lần Save tiếp theo của người dùng (kể cả bấm Ctrl+S) đều lập tức throw do `await previous` bị lỗi, khiến **người dùng vĩnh viễn không thể Save lại dự án** trong phiên làm việc đó.
- **Yêu cầu xử lý cho Agent**:
  1. Bọc việc chờ task trước đó an toàn bên trong hàm `WriteAfterAsync` và `AutosaveAfterAsync`:
     ```csharp
     try
     {
         await previous;
     }
     catch
     {
         // Bỏ qua lỗi của tác vụ trước đó để cho phép tác vụ hiện tại tiếp tục thử ghi file
     }
     ```
  2. Bổ sung unit test kiểm tra kịch bản: Khi một tác vụ Save trước bị lỗi ném ngoại lệ, lần gọi Save tiếp theo vẫn có thể thực thi bình thường mà không bị crash.

---

### [STAB-02] Nhân bản View & ViewModel (Instance Duplication) khi Docking Avalonia đánh giá lại Content

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/Docking/DcadDockFactory.cs#L39-L49`](file:///d:/PROJECT/dcad/src/Dcad.App/Docking/DcadDockFactory.cs#L39-L49)
  - [`src/Dcad.Modules.Schematic/Wires/WiresDocumentKind.cs#L31`](file:///d:/PROJECT/dcad/src/Dcad.Modules.Schematic/Wires/WiresDocumentKind.cs#L31)
- **Đoạn mã hiện tại**:
  ```csharp
  // DcadDockFactory.cs:
  document.Content = (Func<IServiceProvider, object>)(_ =>
  {
      var created = content(); // content() là factory () => new WireListView { DataContext = new WireListViewModel(host) }
      if (!_createdContent.TryGetValue(document, out var list))
      {
          _createdContent[document] = list = [];
      }

      list.Add(created);
      return created;
  });
  ```
- **Hiện tượng & Hậu quả kỹ thuật**:
  1. Trong thư viện Dock.Avalonia, delegate `document.Content` có thể được gọi lại nhiều lần trong vòng đời của một tab (khi người dùng kéo tách tab thành cửa sổ nổi, re-dock sang panel khác, hoặc khi đổi theme giao diện).
  2. Mỗi lần delegate này chạy, nó lại thực thi `created = content()`, tạo ra **một cặp `WireListView` và `WireListViewModel` hoàn toàn mới**.
  3. Cặp View/ViewModel cũ **không hề được Dispose**, vẫn đang lắng nghe sự kiện `_host.StoreChanged` và `DocumentStore.DocumentChanged`.
  4. Dẫn đến tình trạng có nhiều ViewModel ma cùng chạy ngầm, nhận sự kiện và xử lý trùng lặp, gây lãng phí bộ nhớ và CPU.
- **Yêu cầu xử lý cho Agent**:
  1. Trong `AddViewDocument`, memoize (cache) kết quả của `content()` trên `document` để đảm bảo mỗi tab dockable chỉ tạo control một lần duy nhất:
     ```csharp
     object? cached = null;
     document.Content = (Func<IServiceProvider, object>)(_ =>
     {
         if (cached is not null)
         {
             return cached;
         }

         cached = content();
         if (!_createdContent.TryGetValue(document, out var list))
         {
             _createdContent[document] = list = [];
         }
         list.Add(cached);
         return cached;
     });
     ```
  2. Kiểm tra test case đóng tab đảm bảo `ReleaseContent` vẫn dispose đúng instance duy nhất này.

---

### [PERF-01] Thuật toán đối soát $O(N^2)$ chạy ngầm trên UI Thread ngay cả khi Tab đang ẩn

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Modules.Schematic/Wires/WireListViewModel.cs#L60-L106`](file:///d:/PROJECT/dcad/src/Dcad.Modules.Schematic/Wires/WireListViewModel.cs#L60-L106)
  - [`src/Dcad.App/ViewModels/DeviceGridViewModel.cs#L312-L369`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/DeviceGridViewModel.cs#L312-L369)
- **Đoạn mã hiện tại**:
  ```csharp
  // WireListViewModel.cs:
  private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

  private void Refresh()
  {
      ...
      for (var i = 0; i < desired.Count; i++)
      {
          var row = desired[i];
          if (i >= Rows.Count || Rows[i].Id != row.Id)
          {
              var existing = IndexOf(row.Id, from: i + 1); // Quét tuyến tính O(N) bên trong vòng lặp!
              if (existing < 0)
              {
                  Rows.Insert(i, row);
                  continue;
              }
              Rows.Move(existing, i);
          }
          ...
      }
  }
  ```
- **Hiện tượng & Hậu quả kỹ thuật**:
  1. `WireListViewModel` và `DeviceGridViewModel` đều subscribe sự kiện `DocumentStore.DocumentChanged`.
  2. Bất kỳ thao tác chỉnh sửa nào trong app (kể cả di chuyển linh kiện ở Sheet 1) cũng kích hoạt `Refresh()`.
  3. `IndexOf` là hàm quét $O(N)$ đặt bên trong vòng lặp duyệt $N$ phần tử $\rightarrow$ Độ phức tạp tổng thể là **$O(N^2)$**. Với 2.000 dây điện trên xe, thuật toán sẽ thực hiện tới $\approx 2.000.000$ phép so sánh trên UI thread.
  4. Đáng chú ý: **Cả 2 ViewModel này vẫn tính toán ngay cả khi tab của chúng đang bị che khuất (ẩn phía sau tab khác)**. Trong khi `SheetEditorViewModel` đã có cờ hoãn dựng hình (`_needsRebuild`), thì bảng Wires và Devices lại chưa có cơ chế này.
- **Yêu cầu xử lý cho Agent**:
  1. Trong `OnDocumentChanged`: Kiểm tra `e.Changes`. Nếu `e.Changes.Wires.IsEmpty`, bỏ qua việc gọi `Refresh()`.
  2. Tối ưu hóa việc tìm kiếm vị trí dòng: Sử dụng `Dictionary<WireId, int>` để tra cứu trong $O(1)$ thay vì quét `IndexOf` $O(N)$.
  3. Bổ sung cơ chế trì hoãn cập nhật (deferred refresh): Nếu tab bảng dây đang không được hiển thị (Active), chỉ đánh dấu cờ `_needsRefresh = true` và chỉ tính toán khi tab được người dùng chọn xem.

---

### [PERF-02] Kiểm định toàn dự án (`Checker.Run`) đồng bộ trên UI Thread ở MỌI Command

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Core/Commands/DocumentCommand.cs#L29-L32`](file:///d:/PROJECT/dcad/src/Dcad.Core/Commands/DocumentCommand.cs#L29-L32)
  - [`src/Dcad.Core/Validation/DocumentValidator.cs#L38-L48`](file:///d:/PROJECT/dcad/src/Dcad.Core/Validation/DocumentValidator.cs#L38-L48)
- **Đoạn mã hiện tại**:
  ```csharp
  // DocumentCommand.cs:
  var after = UsedParts.Embed(result.Document, context.Parts);
  var introduced = DocumentValidator.IntroducedErrors(document, after, context.Parts);
  return introduced.Count == 0 ? CommandResult.Success(after) : CommandResult.Failure(introduced);
  ```
- **Hiện tượng & Hậu quả kỹ thuật**:
  1. Mỗi khi một lệnh chạy (kể cả lệnh di chuyển 1 symbol hay đổi text note), `DocumentCommand.Apply` sẽ gọi `DocumentValidator.IntroducedErrors`.
  2. Vì `after` là một snapshot mới hoàn toàn, cache không có tác dụng và `Checker.Run()` sẽ quét qua:
     - 100% linh kiện (`CheckDevices`)
     - 100% dây điện (`CheckWires`)
     - 100% bản vẽ, symbol (`CheckSheets`)
     - 100% giắc nối, cáp, mạng bus, topology bó dây...
  3. Với dự án mẫu nhỏ (vài chục dây), việc này mất dưới 1 ms. Nhưng khi dự án mở rộng lên quy mô xe hơi thực tế (3.000 - 5.000 dây, 50 sheets), việc duyệt toàn bộ dự án trên UI thread ở mỗi cú click chuột sẽ gây độ trễ (input latency) 20-50 ms, khiến thao tác vẽ bị khựng rõ rệt.
- **Yêu cầu xử lý cho Agent**:
  - Thiết kế cơ chế **Kiểm định vi sai (Incremental / Delta Validation)**: Chỉ chạy kiểm tra đối với các loại thực thể bị thay đổi được ghi nhận trong `ChangeSet` (ví dụ: chỉ sửa Sheet thì không cần quét lại toàn bộ Cáp, Mạng CAN và Topology bó dây).

---

### [ARCH-01] Thiếu máy trạng thái chuyển đổi Workspace (Workspace State Machine - ADR 0016)

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/MainWindowViewModel.cs#L240-L255`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/MainWindowViewModel.cs#L240-L255)
  - [`src/Dcad.App/Views/MainWindow.axaml#L116-L122`](file:///d:/PROJECT/dcad/src/Dcad.App/Views/MainWindow.axaml#L116-L122)
- **Vấn đề kiến trúc**:
  1. Theo thiết kế ADR 0016, ứng dụng sẽ có 3 workspace: `Schematic`, `Harness` (U4) và `Layout`.
  2. Hiện tại trên thanh tiêu đề `MainWindow.axaml`, các mục `WorkspaceItem` chỉ được hiển thị bằng `Border` và `TextBlock` tĩnh (không có Command hay Button để click chọn).
  3. Trong `MainWindowViewModel`:
     - Thuộc tính `ActiveWorkspace` chỉ là getter đọc từ `CommandLine.Registry.ActiveScope`. Không có phương thức `SwitchWorkspace(string id)` hay setter phát sinh `PropertyChanged`.
     - Thanh công cụ `Ribbon` bị gán cứng vào `RibbonCatalog.Schematic`.
     - Cột điều hướng bên trái `NavTabs` bị gán cứng vào `"project"`, `"design"`, `"parts"`, hoàn toàn chưa đọc cấu hình `IWorkspaceContribution.NavigationTabs`.
- **Yêu cầu xử lý cho Agent**:
  1. Bổ sung `SwitchWorkspaceCommand(string workspaceId)` vào `MainWindowViewModel`.
  2. Khi chuyển workspace:
     - Cập nhật `CommandLine.Registry.ActiveScope = workspaceId`.
     - Hoán đổi danh sách `NavTabs` theo `IWorkspaceContribution.NavigationTabs`.
     - Cập nhật trạng thái `IsActive` trên danh sách `Workspaces`.
  3. Trong `MainWindow.axaml`: Gắn lệnh chuyển đổi workspace vào thao tác click của người dùng.

---

### [ARCH-02] `IUiHost.Selection` thiếu khả năng tương tác với Symbol và Sheet cho Plugin

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/Plugins/UiHost.cs#L56-L61`](file:///d:/PROJECT/dcad/src/Dcad.App/Plugins/UiHost.cs#L56-L61)
  - [`src/Dcad.Sdk/Ui/IUiHost.cs`](file:///d:/PROJECT/dcad/src/Dcad.Sdk/Ui/IUiHost.cs)
- **Vấn đề kiến trúc**:
  1. Giao diện `IUiSelection` hiện chỉ hỗ trợ:
     ```csharp
     void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires);
     ```
  2. Khi thực hiện lệnh trên, code luôn gán `Symbols` thành rỗng và `Sheet` thành `null`.
  3. Nếu một module mở rộng (như kiểm tra DRC hoặc bảng thống kê chân giắc) muốn ra lệnh cho Canvas: *"Hãy chọn và zoom tới Symbol X trên Sheet Y"*, API của `IUiHost` hiện tại hoàn toàn không có khả năng đáp ứng.
- **Yêu cầu xử lý cho Agent**:
  1. Bổ sung phương thức `SelectSymbols(SheetId sheet, IEnumerable<SymbolInstanceId> symbols)` vào `IUiSelection` và `UiHost`.
  2. Đảm bảo selection set được cập nhật đầy đủ cả `SheetId` và danh sách `SymbolInstanceId` để phục vụ tính năng điều hướng chéo (Cross-probing).

