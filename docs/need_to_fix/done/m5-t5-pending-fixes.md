# Kế hoạch khắc phục và tối ưu hóa Device Manager Grid (M5-T5)

> **Mục tiêu tài liệu**: Tài liệu tổng hợp các phát hiện sau khi review mã nguồn task **M5-T5** (commit `922506f`: Add the device manager grid, inline edit, Excel/TSV paste, ProDataGrid adapter, undo/redo). Phân tích chuyên sâu về hiệu suất (`Refresh()` O(N) gây mất focus/selection), kiến trúc giao dịch khi Paste từ Excel (tránh spam 100 lần Undo), khả năng bắt lỗi an toàn clipboard, và chuẩn hóa mã nguồn sạch, dễ mở rộng.
>
> *(Lưu ý: Tuân thủ quy tắc làm việc, **không sửa code trực tiếp** trong phiên review này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M5-T5)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-T5-01** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 217–235) | `Refresh()` gọi `Rows.Clear()` và tái tạo lại toàn bộ ViewModel mỗi khi sửa 1 ô $\rightarrow$ Mất ô đang chọn (Selection/Focus), giật màn hình và gây áp lực rác bộ nhớ (GC) cực lớn | [x] |
| **M5-T5-02** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 45–96) | `PasteRows` chạy từng lệnh `UpdateDevice` riêng lẻ cho từng ô $\rightarrow$ Ô nhiễm Undo stack (phải ấn Ctrl+Z hàng chục/hàng trăm lần) và nguy cơ dữ liệu dở dang | [x] (dùng `Transaction` có sẵn trong Core) |
| **M5-T5-03** | **P2 (Vừa)** | `src/Dcad.App/Views/DeviceGridView.axaml.cs` (Dòng 26–48)<br>`src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 36–38) | `OnKeyDown` dùng `async void` thiếu `try-catch` khi đọc clipboard (nguy cơ crash app nếu clipboard bị khóa); `LastError` không bao giờ hiển thị lỗi khi Paste | [x] |
| **M5-T5-04** | **P2 (Vừa)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 129–139) | `TryResolveParentTag` duyệt tuyến tính $O(N)$ toàn bộ danh sách thiết bị khi phân giải Tag $\rightarrow$ Chậm khi bảng có hàng ngàn linh kiện | [x] (làm kèm M5-T5-01) |
| **M5-T5-05** | **P2 (Vừa)** | `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 100)<br>`src/Dcad.App/ViewModels/DeviceRowViewModel.cs` (Dòng 72–75) | Xử lý ô paste chỉ chứa khoảng trắng `"   "` chưa chuẩn (dùng `Length == 0` thay vì `IsNullOrWhiteSpace`), dẫn đến lỗi xác thực không đáng có | [x] |
| **M5-T5-06** | **P3 (Thấp)** | `src/Dcad.App/Views/DeviceGridView.axaml`<br>`src/Dcad.App/ViewModels/DeviceGridViewModel.cs` | Thiếu thanh tìm kiếm/lọc nhanh (Filter box) và tính năng xuất dữ liệu danh sách thiết bị ra Excel/CSV | [ ] (không áp dụng — ngoài phạm vi M5-T5) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-T5-01] [P1] `Refresh()` xóa sạch và tạo lại toàn bộ ViewModels (`Rows.Clear()`) mỗi khi sửa một ô

- **Tệp tin**: `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 215–235)
- **Vị trí**: Hàm `OnDocumentChanged` và `Refresh()`

#### 1. Vấn đề & Nguyên nhân
```csharp
private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

private void Refresh()
{
    Rows.Clear(); // <-- HỦY TOÀN BỘ VIEWMODEL
    LastError = null;
    if (_attachedStore is not { } store)
    {
        return;
    }

    foreach (var device in store.Current.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
    {
        var parentTag = ...;
        var row = new DeviceRowViewModel(this, device.Id);
        row.LoadFrom(device.Tag, device.Description, device.PartId.Value, device.Location ?? string.Empty, parentTag);
        Rows.Add(row); // <-- TẠO LẠI TOÀN BỘ TỪ ĐẦU
    }
}
```
Luồng thực thi hiện tại:
1. Khi người dùng sửa một ô (ví dụ: sửa Description của linh kiện ở dòng số 15 trong bảng gồm 500 linh kiện).
2. Sự kiện thay đổi gọi lệnh `UpdateDevice` vào `DocumentStore`.
3. `DocumentStore` phát sự kiện `DocumentChanged` $\rightarrow$ Kích hoạt `Refresh()`.
4. `Refresh()` gọi `Rows.Clear()` và khởi tạo lại 500 đối tượng `DeviceRowViewModel` mới.

**Hậu quả nghiêm trọng:**
- **Mất Focus & Selection trong DataGrid (Trải nghiệm tệ)**: Khi `Rows.Clear()` được gọi, `DataGrid` mất ngay dòng đang chọn (`SelectedIndex` reset về -1). Người dùng vừa gõ xong phím Enter hoặc Tab để chuyển sang ô kế tiếp thì con trỏ bị nhảy ra ngoài hoặc cuộn giật về đầu bảng.
- **Áp lực bộ nhớ (GC Heap)**: Với một dự án điện ô tô có 1.000 linh kiện, mỗi lần sửa 1 ô sinh ra 1.000 đối tượng rác (Garbage Collection Gen-0).
- Khi Paste 50 dòng từ Excel: 50 dòng $\times$ 5 cột = 250 lệnh `UpdateDevice` $\rightarrow$ `Refresh()` chạy 250 lần $\rightarrow$ Cấp phát tới $250 \times 1.000 = 250.000$ đối tượng ViewModel!

#### 2. Hướng dẫn sửa (Reconciliation / In-Place Update)
1. Sử dụng kỹ thuật điều hòa danh sách (Reconciliation) dựa trên `DeviceId`:
   - Nếu `DeviceId` đã tồn tại trong danh sách: Gọi `existingRow.LoadFrom(...)` để cập nhật dữ liệu tại chỗ mà **không tạo mới ViewModel**.
   - Nếu có linh kiện mới thêm vào: Tạo mới và chèn vào đúng vị trí.
   - Nếu có linh kiện bị xóa: Xóa khỏi `Rows`.
2. Bổ sung cờ cục bộ `_isApplyingEdit`: Khi chính Grid đang thực thi lệnh chỉnh sửa ô, chỉ cần cập nhật dữ liệu của dòng đó mà không cần quét duyệt lại toàn bộ bảng:

```csharp
private void Refresh()
{
    if (_attachedStore is not { } store)
    {
        Rows.Clear();
        return;
    }

    var currentDevices = store.Current.Devices;
    var rowMap = Rows.ToDictionary(r => r.Id);

    // 1. Cập nhật hoặc thêm mới
    var newRows = new List<DeviceRowViewModel>();
    foreach (var device in currentDevices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
    {
        var parentTag = device.ParentId is { } parentId && currentDevices.TryGetValue(parentId, out var parent)
            ? parent.Tag
            : string.Empty;

        if (rowMap.TryGetValue(device.Id, out var existingRow))
        {
            existingRow.LoadFrom(device.Tag, device.Description, device.PartId.Value, device.Location ?? string.Empty, parentTag);
            rowMap.Remove(device.Id);
        }
        else
        {
            var newRow = new DeviceRowViewModel(this, device.Id);
            newRow.LoadFrom(device.Tag, device.Description, device.PartId.Value, device.Location ?? string.Empty, parentTag);
            Rows.Add(newRow);
        }
    }

    // 2. Xóa các hàng đã bị xóa khỏi Document
    foreach (var removedRow in rowMap.Values)
    {
        Rows.Remove(removedRow);
    }
}
```

---

### [M5-T5-02] [P1] `PasteRows` không gom nhóm giao dịch (Transaction/Batching)

- **Tệp tin**: `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 45–96)
- **Vị trí**: Hàm `PasteRows(int startRowIndex, string clipboardText)`

#### 1. Vấn đề & Nguyên nhân
```csharp
SetCell(row, cells, 0, "Tag", (r, v) => r.Tag = v, cellErrors, skipIfEmpty: true);
SetCell(row, cells, 1, "Description", (r, v) => r.Description = v, cellErrors, skipIfEmpty: false);
SetCell(row, cells, 2, "Part", (r, v) => r.Part = v, cellErrors, skipIfEmpty: true);
SetCell(row, cells, 3, "Location", (r, v) => r.Location = v, cellErrors, skipIfEmpty: false);
SetCell(row, cells, 4, "Parent", (r, v) => r.Parent = v, cellErrors, skipIfEmpty: false);
```
- Khi người dùng copy 20 dòng từ bảng tính Excel và dán vào:
  - Hàm gọi hàm gán từng ô. Mỗi ô kích hoạt 1 lệnh `UpdateDevice` riêng lẻ vào `DocumentStore`.
  - Kết quả: **100 lệnh riêng biệt được đẩy vào Undo Stack!**
  - Khi người dùng nhận ra mình vừa dán nhầm cột và bấm `Ctrl+Z`, họ phải ấn `Ctrl+Z` **100 lần liên tiếp** mới khôi phục lại trạng thái cũ!
- Ngoài ra, nếu việc dán bị lỗi ở dòng số 10 (ví dụ trùng Tag), 9 dòng trước đó đã bị commit một phần vào cơ sở dữ liệu, phá vỡ tính toàn vẹn giao dịch (Atomicity).

#### 2. Hướng dẫn sửa
1. Tạo một lệnh tổng hợp hoặc batch command ở tầng Core: `UpdateDevicesBatch(IReadOnlyList<Device> updatedDevices)` hoặc chạy trong một `TransactionScope` của `DocumentStore`.
2. Trước khi paste:
   - Thu thập toàn bộ các thay đổi vào bộ nhớ đệm (In-memory draft).
   - Kiểm tra tính hợp lệ của toàn bộ khối dữ liệu paste.
   - Thực thi cập nhật 1 lần duy nhất $\rightarrow$ Đưa đúng **1 mục duy nhất** vào Undo Stack. Một lần `Ctrl+Z` sẽ hoàn tác toàn bộ thao tác dán.

---

### [M5-T5-03] [P2] `OnKeyDown` dùng `async void` thiếu bắt ngoại lệ và `LastError` không hiển thị

- **Tệp tin**: 
  - `src/Dcad.App/Views/DeviceGridView.axaml.cs` (Dòng 26–48)
  - `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 36–38)
- **Vị trí**: Sự kiện `OnKeyDown` khi ấn `Ctrl+V`

#### 1. Vấn đề & Nguyên nhân
```csharp
// DeviceGridView.axaml.cs
private async void OnKeyDown(object? sender, KeyEventArgs e)
{
    ...
    var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
    var text = clipboard is null ? null : await clipboard.TryGetTextAsync();
    ...
    viewModel.PasteRows(startRow, text);
    e.Handled = true;
}
```
- `async void` không có `try-catch`: Trên Windows, nếu một ứng dụng khác (phần mềm diệt virus, Office, Clipboard Manager) đang chiếm quyền khóa Clipboard, hàm `TryGetTextAsync()` có thể ném ngoại lệ `COMException` hoặc `ExternalException`. Ngoại lệ này trong `async void` sẽ làm **sập ứng dụng ngay lập tức (Crash to desktop)**.
- Mặt khác, trong `DeviceGridView.axaml`:
  ```xml
  <TextBlock DockPanel.Dock="Top" Text="{Binding LastError}" IsVisible="{Binding LastError, Converter={x:Static StringConverters.IsNotNullOrEmpty}}" Foreground="Red" />
  ```
  Nhưng `viewModel.PasteRows(startRow, text)` trả về `IReadOnlyList<string> errors` mà view hoàn toàn bỏ qua. Trong `DeviceGridViewModel.cs`, `LastError` cũng không bao giờ được gán giá trị của `errors`.
  Kết quả: Khi người dùng paste bị lỗi, dòng chữ báo lỗi màu đỏ ở đầu bảng **vĩnh viễn không bao giờ hiển thị**!

#### 2. Hướng dẫn sửa
1. Bọc `clipboard.TryGetTextAsync()` trong khối `try-catch`:
   ```csharp
   try
   {
       var text = clipboard is null ? null : await clipboard.TryGetTextAsync();
       if (!string.IsNullOrEmpty(text))
       {
           viewModel.PasteRows(startRow, text);
       }
   }
   catch (Exception ex)
   {
       viewModel.LastError = $"Cannot access clipboard: {ex.Message}";
   }
   ```
2. Trong `PasteRows`: Nếu có lỗi, gán tổng hợp vào `LastError`:
   ```csharp
   if (errors.Count > 0)
   {
       LastError = $"{errors.Count} paste error(s): {errors[0]}" + (errors.Count > 1 ? $" (+{errors.Count - 1} more)" : "");
   }
   else
   {
       LastError = null;
   }
   ```

---

### [M5-T5-04] [P2] Tra cứu Parent Tag bằng vòng lặp tuyến tính $O(N)$

- **Tệp tin**: `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 129–139)
- **Vị trí**: Hàm `TryResolveParentTag`

#### 1. Vấn đề & Nguyên nhân
```csharp
var trimmed = tagText.Trim();
Device? match = null;
foreach (var candidate in store.Current.Devices.Values)
{
    if (string.Equals(candidate.Tag, trimmed, StringComparison.Ordinal))
    {
        match = candidate;
        break;
    }
}
```
- Mỗi lần người dùng nhập hoặc paste cột `Parent` (thiết bị cha), hàm phải duyệt qua toàn bộ từ điển `store.Current.Devices.Values` theo thứ tự tuyến tính $O(N)$.
- Khi thao tác với dự án ô tô có nhiều thiết bị lồng nhau (hộp cầu chì chứa relay, relay chứa chân con), việc phân giải liên tục sẽ làm chậm giao diện.

#### 2. Hướng dẫn sửa
- Sử dụng lookup nhanh `Dictionary<string, DeviceId>(StringComparer.Ordinal)` để tra cứu tức thì $O(1)$ thay vì duyệt vòng lặp.

---

### [M5-T5-05] [P2] Xử lý ô chỉ chứa khoảng trắng `"   "` khi Paste

- **Tệp tin**: 
  - `src/Dcad.App/ViewModels/DeviceGridViewModel.cs` (Dòng 100)
  - `src/Dcad.App/ViewModels/DeviceRowViewModel.cs` (Dòng 72–75)
- **Vị trí**: Hàm `SetCell`

#### 1. Vấn đề & Nguyên nhân
```csharp
if (cells.Length <= columnIndex || (skipIfEmpty && cells[columnIndex].Length == 0))
{
    return;
}
```
- Khi copy dữ liệu từ Excel, nhiều ô trống thực chất lại chứa ký tự dấu cách `"   "`.
- Do `cells[columnIndex].Length == 3 > 0`, điều kiện `skipIfEmpty` bị bỏ qua.
- Giá trị `"   "` được gán vào `Tag` $\rightarrow$ bị `Trim()` thành `""` $\rightarrow$ báo lỗi `TAG_EMPTY`.
- Giá trị `"   "` được gán vào `Part` $\rightarrow$ báo lỗi `not a valid part id`.

#### 2. Hướng dẫn sửa
- Đổi điều kiện kiểm tra ô trống thành `string.IsNullOrWhiteSpace(cells[columnIndex])` và tự động `.Trim()` trước khi kiểm tra hoặc gán.

---

### [M5-T5-06] [P3] Bổ sung thanh tìm kiếm/lọc và xuất dữ liệu (Search/Filter & Export)

- **Tệp tin**: `src/Dcad.App/Views/DeviceGridView.axaml`
- **Vấn đề**:
  - Bản vẽ nguyên lý thực tế có thể lên đến hàng trăm linh kiện. Hiện tại màn hình `DeviceGridView` chưa có ô tìm kiếm nhanh (Filter theo Tag như `K*`, `F*`, hoặc theo Location như `engine*`).
  - Chưa hỗ trợ phím Delete để xóa linh kiện không dùng khỏi danh sách.
  - Chưa có nút xuất danh sách thiết bị ra file CSV/TSV để gửi cho phòng mua hàng (BOM procurement).

#### 2. Hướng dẫn cải tiến
- Thêm một thanh công cụ nhỏ (Toolbar) phía trên DataGrid:
  - Một `TextBox` tìm kiếm nhanh với bộ lọc real-time trên `Rows`.
  - Nút **Export CSV** để xuất nhanh bảng thiết bị.
  - Phím tắt `Del` (kèm xác nhận) để xóa thiết bị đã chọn.

---

## Ghi chú triển khai thực tế

Đã đối chiếu từng đề xuất với mã nguồn hiện tại (commit `922506f`) trước khi sửa.

- **M5-T5-01 — đúng, đã sửa.** `Refresh()` giờ đối chiếu (reconcile) theo `DeviceId`: dòng đã có được cập nhật tại chỗ bằng `LoadFrom` (giữ nguyên object), chỉ `Move` khi vị trí sắp xếp theo Tag thay đổi, chỉ `Insert`/`Remove` khi thiết bị được thêm/xóa. Vì `DataGrid` giữ `SelectedItem` theo tham chiếu object, sửa một ô không còn làm mất dòng đang chọn. Khác với code mẫu trong đề xuất: code mẫu chỉ `Rows.Add` dòng mới vào cuối và không xử lý thứ tự, nên đổi Tag sẽ làm danh sách lệch thứ tự sắp xếp — bản triển khai thực tế dùng `Move`/`Insert` theo đúng vị trí. Cờ `_isApplyingEdit` đề xuất ở bước 2 không cần: reconcile đã rẻ (không cấp phát lại dòng) nên không cần đường tắt riêng.
- **M5-T5-02 — đúng, đã sửa, nhưng không cần thêm command mới vào Core.** `Dcad.Core.Commands.Transaction` đã có sẵn đúng mục đích này ("chạy nhiều command thành một bước undo, validate một lần ở cuối, all or nothing") — lẽ ra phải dùng ngay từ đầu. `PasteRows` giờ: (1) dựng bản nháp `Device` cho từng dòng và validate toàn bộ ô (part id, parent tag...) mà chưa commit gì; (2) nếu có bất kỳ lỗi nào thì **không áp dụng gì cả** và trả lỗi; (3) nếu sạch thì chạy đúng một `Transaction` gồm các `UpdateDevice` của những dòng thực sự thay đổi → một lần Ctrl+Z hoàn tác toàn bộ lần dán. Lỗi bất biến (vòng lặp cha/con, ...) do `DocumentValidator` phát hiện khi chạy `Transaction` cũng làm hỏng cả lô, không còn trạng thái dở dang. Lưu ý thay đổi hành vi so với `922506f`: trước đây dòng hợp lệ vẫn được dán dù dòng khác lỗi; nay là all-or-nothing, đúng với yêu cầu toàn vẹn giao dịch của đề xuất. Việc tách snapshot dòng mục tiêu trước khi sửa (thêm ở `922506f`) cũng không còn cần, vì không còn commit nào chạy giữa vòng lặp.
- **M5-T5-03 — đúng, đã sửa, và tìm thêm một lỗi thật.** Bọc `TryGetTextAsync` trong `try/catch` (chỉ bắt `ExternalException`/`InvalidOperationException`/`TimeoutException` — những lỗi clipboard của OS thực sự ném ra, không nuốt mọi exception), báo vào `LastError`. `PasteRows` tự gán `LastError` (tóm tắt lỗi đầu + số lỗi còn lại, hoặc `null` khi thành công), nên view không phải tự xử lý danh sách lỗi. Lỗi thêm: `e.Handled = true` trước đây được gán **sau** `await`, lúc routed event đã kết thúc nên không có tác dụng — nay gán trước `await`.
- **M5-T5-04 — đúng về mặt kỹ thuật, đã sửa vì gần như miễn phí.** Mức độ được mô tả hơi phóng đại (quét tuyến tính vài nghìn chuỗi chỉ mất cỡ micro giây, dự án ô tô thực tế có vài trăm thiết bị), nên nếu đứng riêng thì không đáng sửa. Nhưng vì `Refresh()` mới đã duyệt toàn bộ thiết bị một lần, việc dựng thêm `Dictionary<string, DeviceId>` (Ordinal) trong cùng vòng lặp là không tốn thêm gì, và `ApplyParent` tra cứu O(1) từ đó.
- **M5-T5-05 — đúng, đã sửa.** Kiểm tra ô trống của Tag/Part dùng `string.IsNullOrWhiteSpace`; Location cũng được `Trim()`.
- **Gom logic chung:** Logic từng cột (`ApplyTag`/`ApplyDescription`/`ApplyPart`/`ApplyLocation`/`ApplyParent`) được dùng chung cho sửa ô trực tiếp (`DeviceRowViewModel`) và cho paste, thay vì viết hai lần.
- **M5-T5-06 — không áp dụng.** Ô lọc, xuất CSV và phím Delete xóa thiết bị là tính năng mới, không nằm trong mô tả M5-T5 ("edit tag/description/part/location/parent; paste rows from clipboard (TSV)"); CLAUDE.md yêu cầu không thêm tính năng ngoài kế hoạch. Phần lọc trùng với mục V4 còn mở trong `docs/open-questions.md`; xóa thiết bị cần hộp xác nhận/cascade (`DeleteDevice`) và nên đi cùng M5-T8/M5-T9; xuất danh sách thuộc phần báo cáo/xuất bảng của M6. Nên đưa vào backlog thay vì gắn thêm ở đây.
- **Kiểm thử:** thêm test cho paste một bước undo, paste lỗi không áp dụng gì và hiện `LastError`, ô chỉ có khoảng trắng, cột Parent khi paste, giữ nguyên object dòng khi sửa ô, di chuyển đúng object khi đổi Tag, xóa thiết bị chỉ xóa đúng dòng. Build 0 warning, `dotnet format` sạch, 737/737 test pass. Mục 4 của test plan (giả lập khóa clipboard) không có test tự động vì cần clipboard thật của OS; đã xử lý bằng code.

---

## Kế hoạch kiểm thử (Test Plan) sau khi hoàn thiện

1. **Test Giữ nguyên Focus & Selection khi Edit**:
   - Chọn dòng thứ 5 trong DataGrid, gõ sửa Description và ấn Enter.
   - Xác nhận con trỏ và vùng chọn vẫn nằm tại dòng thứ 5 (hoặc chuyển sang dòng 6), không bị giật về đầu bảng.
2. **Test Undo sau khi Paste 20 dòng**:
   - Copy 20 dòng từ Excel và ấn `Ctrl+V`.
   - Ấn `Ctrl+Z` đúng 1 lần.
   - Xác nhận toàn bộ 20 dòng được phục hồi về trạng thái trước khi Paste.
3. **Test Hiển thị lỗi Paste trên TextBlock**:
   - Paste dữ liệu có 1 ô PartId sai định dạng.
   - Xác nhận `TextBlock LastError` ở đầu bảng lập tức hiện thông báo lỗi màu đỏ rõ ràng.
4. **Test An toàn Clipboard**:
   - Mô phỏng ngoại lệ khóa clipboard khi ấn `Ctrl+V`. Xác nhận ứng dụng không bị crash.

