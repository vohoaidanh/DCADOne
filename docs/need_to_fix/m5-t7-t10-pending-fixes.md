# Danh sách vấn đề cần xử lý Task M5-T7 → M5-T10

> **Mục tiêu tài liệu**: Ghi nhận lại các vấn đề phát hiện qua Code Review cho các nhiệm vụ:
> - **M5-T7**: Bộ công cụ biên tập Schematic (WireTool, Move/Rotate/Mirror, Splice, Two-wire prompt, Ortho routing).
> - **M5-T8**: Properties Panel & Property Editors.
> - **M5-T9**: Đồng bộ Selection giữa Canvas, Tree view và Properties Panel (`SelectionModel`).
> - **M5-T10**: DRC Panel và cơ chế Click-to-Zoom / Reveal lỗi schematic.
>
> **Lưu ý**: Tài liệu chỉ ghi nhận vấn đề kỹ thuật để xử lý trong giai đoạn tối ưu hóa (không kèm hướng đề xuất giải pháp).

---

## 1. Bảng tổng hợp danh sách vấn đề

| ID | Mức độ | Thành phần ảnh hưởng | Tóm tắt vấn đề |
|:---|:---:|:---|:---|
| **P1-01** | P1 | `PropertiesViewModel.cs` | Ép kiểu `CultureInfo.InvariantCulture` làm lỗi nhập số thực dùng dấu phẩy `,` (chuẩn Tiếng Việt / Châu Âu) |
| **P1-02** | P1 | `DrcPanelViewModel.cs` | Cache tĩnh `CompositeFormat` làm đóng băng ngôn ngữ chuỗi tóm tắt DRC khi chuyển đổi ngôn ngữ ứng dụng |
| **P2-01** | P2 | `SelectionModel.cs` | Cấp phát bộ nhớ `HashSet<SymbolInstanceId>` không điều kiện trong `Prune` trên mỗi thay đổi tài liệu |
| **P2-02** | P2 | `InsertSpliceTool.cs` | Tọa độ đặt Splice symbol lấy trực tiếp từ vị trí click chuột, không snap vào tim đoạn dây |
| **P2-03** | P2 | `SheetEditorViewModel.cs` | Quét tuyến tính `Scene.Items.OfType<PinMarkerRenderItem>()` trên toàn bộ scene khi kiểm tra vị trí pin |
| **P3-01** | P3 | `PlaceTextTool.cs` | Chưa hỗ trợ ngắt dòng / ký tự xuống dòng (`\n`) khi nhập văn bản |

---

## 2. Chi tiết các vấn đề

---

### [P1-01] Lỗi nhập số thực có dấu phẩy thập phân `,` trong Properties Panel

- **Tệp tin ảnh hưởng**:
  - Tiết diện dây (CSA): [`src/Dcad.App/ViewModels/PropertiesViewModel.cs#L248-L251`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/PropertiesViewModel.cs#L248-L251)
  - Tọa độ Symbol (X / Y): [`src/Dcad.App/ViewModels/PropertiesViewModel.cs#L275-L280`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/PropertiesViewModel.cs#L275-L280)
- **Đoạn mã hiện tại**:
  ```csharp
  // CSA:
  (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var csa) && csa > 0
      ? Update(d, w => w with { CsaMm2 = csa }) with { Applied = () => SetLastCsa(csa) }
      : PropertyEdit.Invalid($"'{v}' is not a cross-section in mm² (e.g. 0.5).")

  // Tọa độ X/Y:
  if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
  {
      return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
  }
  ```
- **Hiện tượng & Hậu quả**:
  - `double.TryParse` chỉ chấp nhận dấu chấm `.` làm dấu ngăn cách phần thập phân do chỉ định cứng `CultureInfo.InvariantCulture`.
  - Khi người dùng nhập số theo thói quen gõ tiếng Việt hoặc chuẩn quốc tế dùng dấu phẩy `,` (ví dụ `0,5` hoặc `120,5`), phương thức parse thất bại.
  - Người dùng nhận thông báo lỗi chuỗi không hợp lệ dù giá trị số nhập vào hoàn toàn đúng về mặt ngữ nghĩa.

---

### [P1-02] Đóng băng ngôn ngữ chuỗi tóm tắt DRC do cache tĩnh `CompositeFormat`

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/DrcPanelViewModel.cs#L47`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/DrcPanelViewModel.cs#L47)
- **Đoạn mã hiện tại**:
  ```csharp
  private static readonly CompositeFormat SummaryFormat = CompositeFormat.Parse(Strings.DrcSummary);
  ```
- **Hiện tượng & Hậu quả**:
  - `SummaryFormat` được gán giá trị tại thời điểm nạp kiểu (class loading) từ tài nguyên chuỗi `Strings.DrcSummary`.
  - Giá trị này được giữ cố định trong toàn bộ vòng đời ứng dụng.
  - Khi người dùng thay đổi ngôn ngữ giao diện (ví dụ chuyển từ Tiếng Anh sang Tiếng Việt hoặc ngược lại trong runtime), nội dung chuỗi tóm tắt trên thanh trạng thái DRC panel vẫn giữ nguyên ngôn ngữ ban đầu lúc khởi động mà không cập nhật theo ngôn ngữ mới.

---

### [P2-01] Phân bổ bộ nhớ `HashSet` không cần thiết trên đường dẫn nóng tại `SelectionSet.Prune`

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/Selection/SelectionModel.cs#L35`](file:///d:/PROJECT/dcad/src/Dcad.App/Selection/SelectionModel.cs#L35)
- **Đoạn mã hiện tại**:
  ```csharp
  public SelectionSet Prune(ProjectDocument document)
  {
      ArgumentNullException.ThrowIfNull(document);
      var symbols = document.Sheets.Values.SelectMany(s => s.Symbols.Keys).ToHashSet();
      return this with
      {
          Devices = Devices.Where(document.Devices.ContainsKey).ToImmutableHashSet(),
          Wires = Wires.Where(document.Wires.ContainsKey).ToImmutableHashSet(),
          Symbols = Symbols.Where(symbols.Contains).ToImmutableHashSet(),
          Sheet = Sheet is { } sheet && document.Sheets.ContainsKey(sheet) ? sheet : null,
      };
  }
  ```
- **Hiện tượng & Hậu quả**:
  - Hàm `Prune` được gọi liên tục mỗi khi tài liệu có sự thay đổi (`DocumentChanged`), bao gồm các thao tác lặp lại với tần suất cao như kéo dây, di chuyển phần tử, Undo/Redo.
  - Dòng lệnh `document.Sheets.Values.SelectMany(s => s.Symbols.Keys).ToHashSet()` luôn luôn thực thi và cấp phát mới một `HashSet<SymbolInstanceId>` trên heap, kể cả khi tập hợp `Symbols` đang rỗng (`Symbols.IsEmpty`) hoặc toàn bộ lựa chọn đang rỗng (`IsEmpty`).

---

### [P2-02] Tọa độ đặt Splice symbol không snap vào tim đoạn dây

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/Schematic/InsertSpliceTool.cs#L91-L124`](file:///d:/PROJECT/dcad/src/Dcad.App/Schematic/InsertSpliceTool.cs#L91-L124)
- **Đoạn mã hiện tại**:
  ```csharp
  var segment = NearestSegment(drawn, at);
  ...
  new PlaceSymbol(sheetId, new SymbolInstance { Id = symbolId, DeviceId = spliceId, Position = at }),
  ```
- **Hiện tượng & Hậu quả**:
  - Hàm `NearestSegment` xác định chỉ số đoạn dây gần vị trí chuột `at` nhất.
  - Tuy nhiên, lệnh `PlaceSymbol` lại sử dụng trực tiếp tọa độ con trỏ chuột `at`.
  - Nếu người dùng click lệch khỏi tim dây một khoảng nhỏ trong ngưỡng bắt dính, điểm chèn Splice symbol sẽ bị đặt lệch ra ngoài đường thẳng của dây. Hai đoạn dây mới sau khi chia cắt (Start $\rightarrow$ Splice và Splice $\rightarrow$ End) sẽ bị gãy góc thay vì tạo thành đường thẳng liên tục.

---

### [P2-03] Quét tuyến tính danh sách render items trong `PinPositionOnThisSheet`

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.App/ViewModels/SheetEditorViewModel.cs#L512-L514`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/SheetEditorViewModel.cs#L512-L514)
- **Đoạn mã hiện tại**:
  ```csharp
  var symbols = sheet.Symbols.Values.Where(s => s.DeviceId == pin.Device).Select(s => RenderOwner.Of(s.Id)).ToHashSet();
  return Scene.Items.OfType<PinMarkerRenderItem>().FirstOrDefault(m => symbols.Contains(m.Owner) && m.Pin == pin.Local)?.Position;
  ```
- **Hiện tượng & Hậu quả**:
  - Mỗi khi kiểm tra kết nối cho dây thứ hai (second-wire check), hàm duyệt tuyến tính qua danh sách `Scene.Items`.
  - Trên các bản vẽ lớn với hàng nghìn đối tượng đồ họa (dây dẫn, nhãn, chân pin, ký hiệu), thao tác quét tuần tự này lặp đi lặp lại làm giảm tốc độ phản hồi thao tác chuột.

---

### [P3-01] Chưa hỗ trợ ngắt dòng khi nhập văn bản trong `PlaceTextTool`

- **Tệp tin ảnh hưởng**:
  - [`src/Dcad.Canvas/Tools/PlaceTextTool.cs`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Tools/PlaceTextTool.cs)
- **Hiện tượng & Hậu quả**:
  - Công cụ xử lý văn bản đang nhận chuỗi đầu vào theo dạng dòng đơn.
  - Khi người dùng dán hoặc nhập chuỗi chứa ký tự ngắt dòng (`\r\n` hoặc `\n`), phần văn bản bị ngắt quãng hoặc không thể hiện đúng cấu trúc nhiều dòng trên bản vẽ.

