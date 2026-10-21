# Kế hoạch cải tiến và tối ưu hóa Stage M5 — App Shell, Workspaces & Tools (`Dcad.App`)

> **Mục tiêu tài liệu**: Tổng hợp chi tiết các phát hiện và giải pháp tối ưu cho module **`Dcad.App`** (Milestone M5). Tập trung vào hoàn thiện trải nghiệm DataGrid (giữ Focus khi sửa ô, gom Paste vào 1 Transaction), thiết kế vòng đời Tab bản vẽ động trong Docking, dịch vụ đồng bộ vùng chọn toàn cục (`ISelectionService`), máy trạng thái vẽ dây xuyên trang và liên kết phím tắt Status Bar.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M5)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-01** | **P1 (Trải nghiệm DataGrid)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 217–235) | `Refresh()` gọi `Rows.Clear()` và tạo mới 100% ViewModel $\rightarrow$ Làm mất Focus, mất ô chọn (Selection) sau mỗi lần sửa | [x] (đã sửa trước đó: commit `9f348a2`) |
| **M5-02** | **P1 (Kiến trúc Undo)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 45–96) | `PasteRows` phát từng lệnh riêng lẻ $\rightarrow$ Dán 20 dòng từ Excel phải bấm `Ctrl+Z` 100 lần mới hoàn tác hết | [x] (đã sửa trước đó: commit `9f348a2`) |
| **M5-03** | **P1 (Hạ tầng M5-T7)** | `src/Dcad.App/Docking/DcadDockFactory.cs` (Dòng 32–56) | Thiếu cơ chế mở/đóng Tab tài liệu động cho `CadCanvasControl` $\rightarrow$ Chưa hỗ trợ mở nhiều bản vẽ Schematic đồng thời | [ ] (không phải lỗi — phạm vi của M5-T7) |
| **M5-04** | **P1 (Hạ tầng M5-T9)** | `src/Dcad.App/ViewModels/MainWindowViewModel.cs` | Thiếu kiến trúc đồng bộ vùng chọn 2 chiều (`ISelectionService`) giữa DataGrid, Project Tree và Canvas | [ ] (không phải lỗi — chính là task M5-T9) |
| **M5-05** | **P1 (Hạ tầng M5-T11)** | `src/Dcad.Canvas/Tools/WireTool.cs`<br>`src/Dcad.App/ViewModels/` | Thiếu máy trạng thái luồng dây xuyên trang (Cross-Sheet Pending Wire Flow) khi bấm phím `O` (Off-sheet) | [ ] (không phải lỗi — chính là task M5-T11) |
| **M5-06** | **P2 (Trải nghiệm phím tắt)** | `src/Dcad.App/Views/MainWindow.axaml`<br>`CadCanvasControl.cs` | Các nút Toggle F7, F3, F8 trên thanh trạng thái chưa được nối thuộc tính xuống Canvas Viewport và SnapEngine | [ ] (đã đưa vào M5-T7; ánh xạ phím trong đề xuất sai so với spec) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-01] [P1] `DeviceGridViewModel.Refresh()` hủy và tạo mới toàn bộ ViewModel làm mất Focus

- **Tệp tin**: `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 217–235)
- **Vị trí**: Hàm `Refresh()`

#### 1. Vấn đề
```csharp
public void Refresh()
{
    ...
    Rows.Clear();
    foreach (var device in doc.Devices.Values)
    {
        Rows.Add(CreateRow(device));
    }
}
```
- Mỗi khi người dùng sửa xong 1 ô (hoặc có lệnh từ bên ngoài), hàm `Refresh()` xóa sạch toàn bộ danh sách `Rows` và khởi tạo lại hàng loạt `DeviceRowViewModel` mới.
- Việc này làm DataGrid mất hoàn toàn con trỏ nhập liệu (`CurrentCell`), đặt `SelectedIndex` về -1 và văng focus ra khỏi lưới. Người dùng không thể ấn phím Tab hoặc mũi tên để nhập tiếp các ô khác.

#### 2. Hướng dẫn sửa
- Áp dụng cơ chế điều hòa tại chỗ (In-place Reconciliation / `LoadFrom`):
  - Tìm kiếm hàng theo `DeviceId`: nếu đã có thì gọi `row.LoadFrom(updatedDevice)` để cập nhật giá trị thuộc tính.
  - Chỉ thêm mới nếu thiết bị chưa tồn tại trong danh sách.
  - Xóa bỏ nếu thiết bị không còn trong tài liệu.
  - Giữ nguyên instance ViewModel cũ giúp DataGrid không bao giờ mất focus hoặc mất ô đang chọn.

---

### [M5-02] [P1] `PasteRows` không gom nhóm giao dịch (Spam 100 lần Undo)

- **Tệp tin**: `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 45–96)
- **Vị trí**: Hàm `PasteRows`

#### 1. Vấn đề
- Khi người dùng copy một bảng từ Excel (ví dụ 20 dòng $\times$ 5 cột) và bấm `Ctrl+V` vào lưới:
  - Vòng lặp duyệt từng ô và gọi trực tiếp `_store.Execute(new UpdateDevice(...))` cho từng ô một.
  - Phát sinh 100 lệnh độc lập vào lịch sử Undo của `DocumentStore`.
  - Muốn hoàn tác việc paste nhầm, người dùng phải ấn `Ctrl+Z` 100 lần liên tiếp!

#### 2. Hướng dẫn sửa
- Gom toàn bộ các lệnh phát sinh từ đợt Paste vào một danh sách và thực thi thông qua `Transaction` duy nhất:
```csharp
var commands = new List<DocumentCommand>();
// Thu thập tất cả UpdateDevice vào commands...

if (commands.Count > 0)
{
    _store.Execute(new Transaction($"Paste {commands.Count} cells", commands));
}
```
- Người dùng chỉ cần đúng 1 lần `Ctrl+Z` là hoàn tác toàn bộ dữ liệu vừa dán.

---

### [M5-03] [P1] Quản lý vòng đời Tab tài liệu động (Dynamic Document Tab Lifecycle)

- **Tệp tin**: `src/Dcad.App/Docking/DcadDockFactory.cs` (Dòng 32–56)

#### 1. Vấn đề
- `DcadDockFactory` hiện tại khởi tạo tĩnh 2 tab `Welcome` và `Devices`.
- Khi người dùng click đúp vào một Sheet trên Project Tree hoặc thực thi lệnh tạo Sheet mới (`AddSheet`), hệ thống chưa có cơ chế mở một Tab `CadCanvasControl` tương ứng trong vùng `DocumentDock`.
- Khi đóng tab, chưa có cơ chế dọn dẹp bộ nhớ và hủy đăng ký sự kiện.

#### 2. Hướng dẫn sửa
- Mở rộng `DcadDockFactory` và `MainWindowViewModel`:
  - Thêm phương thức `OpenSheetDocument(SheetId sheetId)`.
  - Kiểm tra nếu Tab của Sheet đó đã mở thì kích hoạt chuyển sang tab đó (`ActiveDocument = doc`).
  - Nếu chưa mở, tạo mới một `SheetDocumentViewModel` chứa `CadCanvasControl`, scene đồ họa và đăng ký lắng nghe thay đổi tài liệu.
  - Khi đóng tab (`CloseCommand`), giải phóng `Scene`, hủy sự kiện `DocumentStore.Changed` để tránh rò rỉ RAM.

---

### [M5-04] [P1] Kiến trúc đồng bộ vùng chọn toàn cục (Cross-Selection Synchronization)

- **Tệp tin**: `src/Dcad.App/ViewModels/MainWindowViewModel.cs`

#### 1. Vấn đề
- Khi người dùng chọn linh kiện `K3` trong bảng `DeviceGridView` hoặc trên Project Tree:
  - Linh kiện `K3` trên tất cả các Sheet Canvas đang mở không được highlight viền xanh (`Selected`).
  - Ngược lại, khi click vào một symbol trên canvas, DataGrid chưa tự động cuộn đến dòng tương ứng và Project Tree chưa tự động highlight node đó.

#### 2. Hướng dẫn sửa
- Xây dựng dịch vụ vùng chọn trung tâm `ISelectionService`:
```csharp
public interface ISelectionService
{
    IReadOnlySet<DeviceId> SelectedDevices { get; }
    IReadOnlySet<WireId> SelectedWires { get; }
    void SelectDevice(DeviceId id, SelectionSource source);
    void ClearSelection(SelectionSource source);
    event EventHandler<SelectionChangedEventArgs>? SelectionChanged;
}
```
- Đăng ký lắng nghe `SelectionChanged` ở `DeviceGridViewModel`, `ProjectTreeViewModel` và `CadCanvasControl` để cập nhật hiển thị đồng bộ 2 chiều tức thì.

---

### [M5-05] [P1] Máy trạng thái vẽ dây xuyên trang (Cross-Sheet Pending Wire Flow)

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` & `src/Dcad.App/ViewModels/`

#### 1. Vấn đề
- Khi đang vẽ một sợi dây ở Sheet 01 và ấn phím `O` (Off-sheet):
  - Dây phải kết thúc bằng mũi tên xuất tuyến ở lề trang của Sheet 01.
  - Lệnh vẽ dây phải chuyển sang trạng thái "chờ xuyên trang" (`CrossSheetPendingState`).
  - Khi kỹ sư chuyển sang Tab Sheet 02, Canvas của Sheet 02 phải tự động tiếp quản luồng vẽ, hiển thị sợi dây kéo dài từ lề trang đến con trỏ chuột của Sheet 02.

#### 2. Hướng dẫn sửa
- Đưa trạng thái dây chờ (`PendingCrossSheetWire`) lên cấp quản lý phiên dự án `ProjectSessionViewModel`.
- Khi một Canvas Sheet mới được kích hoạt, kiểm tra nếu có dây đang chờ thì tự động kích hoạt `WireTool` ở chế độ nối tiếp từ lề trang.

---

### [M5-06] [P2] Liên kết phím tắt Status Bar (F7, F3, F8) xuống Canvas Control

- **Tệp tin**: `src/Dcad.App/Views/MainWindow.axaml` & `CadCanvasControl.cs`

#### 1. Vấn đề
- Các nút toggle trên thanh trạng thái (Status Bar) đã có phím tắt F7 (Lưới), F3 (Bắt điểm), F8 (Góc vuông Ortho) nhưng mới chỉ đổi trạng thái visual của nút bấm mà chưa tác động trực tiếp vào `CadCanvasControl.Viewport` và `SnapEngine`.

#### 2. Hướng dẫn sửa
- Ràng buộc thuộc tính (Two-way Binding hoặc thông qua Command):
  - F7 $\rightarrow$ `CadCanvasControl.ShowGrid = !ShowGrid`
  - F3 $\rightarrow$ `SnapEngine.SnapToGrid = !SnapToGrid`
  - F8 $\rightarrow$ `WireTool.OrthoMode = !OrthoMode`

---

## Ghi chú triển khai thực tế (2026-10-21)

Đã đối chiếu từng mục với mã nguồn hiện tại và `docs/10-implementation-plan.md`. **Không cần sửa code trong đợt này.** Hai mục đã được sửa trước đó; bốn mục còn lại là phạm vi của các task M5 kế tiếp, không phải lỗi trong code hiện có.

- **M5-01 / M5-02 — đã sửa từ trước.** Trùng với M5-T5-01 và M5-T5-02 (`docs/need_to_fix/m5-t5-pending-fixes.md`), đã làm trong commit `9f348a2`:
  - `Refresh()` cập nhật dòng tại chỗ theo `DeviceId` (update/move/insert/remove), giữ nguyên object dòng nên `DataGrid` không mất dòng đang chọn.
  - `PasteRows` validate toàn bộ trước, rồi chạy **một** `Transaction`: một lần Ctrl+Z hoàn tác cả lần dán; có lỗi thì không áp dụng gì.
  - Code mẫu trong tài liệu này còn mô tả phiên bản cũ (`Rows.Clear()`, `CreateRow`), không còn đúng với code hiện tại.
- **M5-03 — không phải lỗi; thuộc M5-T7.** Mở/đóng tab sheet động là một phần của "multi-sheet" trong M5-T7 Schematic editing; hiện chưa có canvas sheet nào được gắn vào shell. Gợi ý trong tài liệu (mỗi tab giữ scene riêng, hủy đăng ký `DocumentChanged` khi đóng tab) hợp lý và nên áp dụng khi làm M5-T7.
- **M5-04 — không phải lỗi; chính là task M5-T9 Selection sync** ("Selection by entity id across tree, grids, all sheet canvases"). Thiết kế `ISelectionService` sẽ được quyết định ở task đó.
- **M5-05 — không phải lỗi; chính là task M5-T11 Cross-sheet wiring** (luồng dây chờ xuyên trang theo 07-ui-ux §6). `WireTool.FinishOffSheet` đã có sẵn phía canvas; phần trạng thái chờ ở cấp phiên làm việc thuộc M5-T11.
- **M5-06 — đúng là chưa nối, đã đưa vào dòng M5-T7 của plan (ở đợt review M4).**
  - Ánh xạ phím trong đề xuất **sai** so với spec: 07-ui-ux §5 quy định **F3 = object snap** (pin/endpoint/midpoint), **F7 = grid**, **F8 = ortho**, chứ không phải "F3 → SnapToGrid".
  - Thanh trạng thái hiện chỉ lưu trạng thái các nút vào settings (đã ghi trong CLAUDE.md là "placeholders, not yet wired to the canvas").

