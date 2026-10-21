# Kế hoạch cải tiến và tối ưu hóa Stage M4 — Canvas Core & Rendering Engine (`Dcad.Canvas` & `Dcad.Canvas.Avalonia`)

> **Mục tiêu tài liệu**: Tổng hợp chi tiết các phát hiện và giải pháp tối ưu cho module **`Dcad.Canvas`** và **`Dcad.Canvas.Avalonia`** (Milestone M4). Tập trung vào chặn đứng bão cấp phát 120.000 đối tượng Skia native/giây (Allocation Storm), bổ sung thuật toán nắn góc vuông 90° tự động cho dây (Orthogonal Auto-Route theo chuẩn IEC 60617), gom thao tác vẽ dây vào Transaction 1 bước Undo, và tính bán kính bắt điểm theo pixel màn hình.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M4)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M4-01** | **P0 (Cực kỳ nghiêm trọng / RAM)** | `src/Dcad.Canvas/Rendering/Renderer.cs` (Dòng 200–235, 345–385) | Bão cấp phát Skia Paint/Font/Path mỗi frame vẽ $\rightarrow$ Sinh ra ~120.000 native objects/giây gây tụt khung hình (Frame Drop) | [x] (sửa khác đề xuất: một bộ paint cho mỗi lần gọi vẽ, không cache tĩnh; 17,6 → 13,5 ms/10k phần tử) |
| **M4-02** | **P1 (Chuẩn CAD điện / UX)** | `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 58–70, 119–125) | `WireTool` vẽ dây xiên chéo, vi phạm IEC 60617 $\rightarrow$ Thiếu nắn góc vuông tự động 90° (Orthogonal Auto-Routing) | [ ] (đúng, chuyển sang M5-T7 — đã ghi vào plan) |
| **M4-03** | **P1 (Kiến trúc Undo)** | `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 103–111) | `WireTool.Finish` phát 2 lệnh rời rạc `AddWire` và `AddWireGraphic` $\rightarrow$ Phá vỡ Undo 1 bước (phải ấn `Ctrl+Z` 2 lần) | [x] |
| **M4-04** | **P1 (UX Bắt điểm Snap)** | `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 127–130) | `HitTestPin` dùng bán kính cố định 0.75 mm thế giới $\rightarrow$ Khi zoom xa chỉ tương đương 0.15 screen pixel, không bắt được chân pin | [x] (kèm sửa lỗi chọn pin đầu tiên thay vì pin gần nhất) |
| **M4-05** | **P2 (Tính năng Snap)** | `src/Dcad.Canvas/Interaction/SnapEngine.cs` (Dòng 84–87) | `SnapEngine` luôn ép Snap lưới, thiếu cờ bật/tắt tự do $\rightarrow$ Không thể đặt tự do linh kiện hoặc ghi chú chữ | [ ] (đúng, chuyển sang M5-T7 — đã ghi vào plan) |
| **M4-06** | **P2 (Tối ưu 120 FPS)** | `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs` (Dòng 76–89) | Vẽ lại 100% Base Layer tĩnh trên mỗi sự kiện di chuột rê qua lại $\rightarrow$ Cần Display List / `SKPicture` Cache cho Base Layer | [ ] (không áp dụng bây giờ — chưa có số đo cần thiết) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M4-01] [P0] Bão cấp phát Skia Paint/Font/Path mỗi frame vẽ (Allocation Storm trong Renderer)

- **Tệp tin**: `src/Dcad.Canvas/Rendering/Renderer.cs` (Dòng 200–235, 345–385)
- **Vị trí**: Các hàm `DrawItem`, `DrawPolyline`, `DrawTextIfVisible`, `StrokePaint`

#### 1. Vấn đề & Tác động hiệu năng
```csharp
case LineRenderItem line:
    using var paint = StrokePaint(options.SymbolStrokeWidth); // <-- CẤP PHÁT SKPAINT MỚI
    canvas.DrawLine(...);
case CircleRenderItem circle:
    using var paint = StrokePaint(options.SymbolStrokeWidth); // <-- CẤP PHÁT SKPAINT MỚI
...
private static void DrawTextIfVisible(...)
{
    using var font = new SKFont { Size = screenHeight }; // <-- CẤP PHÁT SKFONT MỚI
    using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true }; // <-- CẤP PHÁT SKPAINT MỚI
    canvas.DrawText(...);
}
```
- `SKPaint`, `SKFont`, `SKPath` là các đối tượng bọc ngoài handle C++ native của thư viện SkiaSharp (yêu cầu cấp phát và giải phóng vùng nhớ unmanaged).
- Trong `Renderer.DrawItem`, mỗi phần tử hiển thị (đoạn thẳng, đường tròn, cung tròn, chân pin, nét dây, chữ text) đều gọi `using var paint = StrokePaint(...)` hoặc `using var font = ...`.
- Một trang bản vẽ Schematic trung bình có khoảng 1.500 đến 3.000 phần tử hình học.
- Ở tốc độ 60 khung hình/giây (FPS) khi người dùng di chuột, Pan hoặc Zoom:
  $$\text{Số đối tượng cấp phát} \approx 2.000 \times 60 = \mathbf{120.000 \text{ native objects / giây!}}$$
- Dù có `using`, việc gọi liên tục vào native memory và GC handle gây áp lực nghẽn băng thông RAM, gây hiện tượng tụt khung hình (Frame drop) và giật lag khi thao tác trên bản vẽ lớn.

#### 2. Hướng dẫn sửa
- Xây dựng một bộ nhớ đệm tài nguyên vẽ `RenderResourceCache`:
  - Khởi tạo sẵn một số đối tượng `SKPaint` dùng chung cho các độ dày nét chuẩn (`SymbolStrokeWidth`, `WireStrokeWidth`, `FrameStrokeWidth`).
  - Cache các `SKFont` theo kích thước pixel hoặc tái sử dụng một instance duy nhất bằng cách đổi `font.Size`.
  - Tái sử dụng một đối tượng `SKPath` có sẵn (gọi `path.Reset()` thay vì `new SKPath()`).
```csharp
public sealed class RenderResourceCache : IDisposable
{
    public SKPaint DefaultStrokePaint { get; } = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };
    public SKPaint DefaultFillPaint { get; } = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    public SKFont TextFont { get; } = new() { Subpixel = true };
    public SKPath ScratchPath { get; } = new();
    
    public void Dispose()
    {
        DefaultStrokePaint.Dispose();
        DefaultFillPaint.Dispose();
        TextFont.Dispose();
        ScratchPath.Dispose();
    }
}
```

---

### [M4-02] [P1] `WireTool` vẽ dây chéo (Diagonal), thiếu cơ chế nắn góc vuông tự động (Orthogonal Auto-Route)

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 58–70, 119–125)
- **Vị trí**: Hàm `PointerMove` và `BuildPreview`

#### 1. Vấn đề & Tiêu chuẩn ngành
- Trong bản vẽ kỹ thuật điện công nghiệp và ô tô (tiêu chuẩn IEC 60617 / IEEE 315), **tuyệt đối không đi dây chéo** (trừ trường hợp đặc biệt). Mọi đường dây nối giữa 2 chân pin đều phải bẻ góc vuông 90° (ngang rồi dọc, hoặc dọc rồi ngang).
- Hiện tại, khi di chuột từ Pin A đến Pin B, `WireTool` chỉ vẽ một đường thẳng xiên chéo (rubber-band) nối trực tiếp đến con trỏ.
- Người dùng buộc phải click chuột nhiều lần để tự bẻ góc thủ công từng đoạn, làm tăng gấp 3 lần số thao tác khi vẽ mạch.

#### 2. Hướng dẫn sửa
- Tích hợp thuật toán Orthogonal Auto-Routing 2 điểm đơn giản vào `BuildPreview`:
```csharp
private static IReadOnlyList<Point2> ComputeOrthogonalRoute(Point2 start, Point2 end, bool horizontalFirst)
{
    if (Math.Abs(start.X - end.X) < 1e-4 || Math.Abs(start.Y - end.Y) < 1e-4)
        return [start, end];

    var corner = horizontalFirst 
        ? new Point2(end.X, start.Y) 
        : new Point2(start.X, end.Y);

    return [start, corner, end];
}
```
- Cho phép người dùng bấm phím cách (Space) hoặc phím `F` để đảo chiều bẻ góc vuông (Ngang-Dọc $\leftrightarrow$ Dọc-Ngang).

---

### [M4-03] [P1] `WireTool.Finish` phát 2 lệnh rời rạc, phá vỡ Undo 1 bước

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 103–111)
- **Vị trí**: Hàm `Finish`

#### 1. Vấn đề
```csharp
context.Commands.Add(new AddWire(wire));
context.Commands.Add(new AddWireGraphic(context.SheetId, new WireGraphic { ... }));
```
- Khi hoàn thành việc vẽ một sợi dây, công cụ đẩy **2 lệnh độc lập** vào `context.Commands`.
- Khi người dùng ấn `Ctrl+Z` để hủy thao tác vẽ nhầm: Lệnh `AddWireGraphic` bị hủy (mất hình vẽ trên sheet), nhưng sợi dây `Wire` logic vẫn tồn tại âm thầm trong `wires.json`!
- Người dùng phải ấn `Ctrl+Z` lần thứ 2 thì sợi dây mới thực sự biến mất.

#### 2. Hướng dẫn sửa
- Đóng gói 2 lệnh vào một `Transaction` của M1:
```csharp
context.Commands.Add(new Transaction("Add wire", [
    new AddWire(wire),
    new AddWireGraphic(context.SheetId, new WireGraphic { ... })
]));
```

---

### [M4-04] [P1] `HitTestPin` dùng bán kính cố định 0.75 mm thế giới thay vì tính theo pixel màn hình

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 127–130)
- **Vị trí**: Hàm `HitTestPin`

#### 1. Vấn đề
```csharp
const double radiusMm = 0.75;
var probe = new Rect2(point.X - radiusMm, point.Y - radiusMm, point.X + radiusMm, point.Y + radiusMm);
```
- Khi kỹ sư Zoom xa để bao quát bản vẽ A3 (ví dụ `Zoom = 0.2`):
  - Kích thước 0.75 mm quy đổi ra màn hình chỉ tương đương $0.75 \times 0.2 = \mathbf{0.15 \text{ pixel}}$!
  - Người dùng hoàn toàn không thể rê chuột bắt trúng chân linh kiện (Pin) trừ khi phải phóng to tối đa màn hình.

#### 2. Hướng dẫn sửa
- Tính toán bán kính bắt điểm theo **Pixel màn hình** (chuẩn 8px màn hình):
```csharp
var radiusMm = 8.0 / context.State.Viewport.Zoom;
var probe = new Rect2(point.X - radiusMm, point.Y - radiusMm, point.X + radiusMm, point.Y + radiusMm);
```

---

### [M4-05] [P2] `SnapEngine` luôn ép Snap lưới (Grid Snap), không có cờ bật/tắt

- **Tệp tin**: `src/Dcad.Canvas/Interaction/SnapEngine.cs` (Dòng 84–87)
- **Vị trí**: Hàm `Snap`

#### 1. Vấn đề
- `SnapEngine` không có thuộc tính `IsGridSnapEnabled` hay `IsSnapEnabled`.
- Khi người dùng muốn tắt bắt lưới để căn chỉnh nhãn chữ hoặc dịch tự do, hàm `Snap()` vẫn luôn tự động làm tròn tọa độ về điểm lưới gần nhất.

#### 2. Hướng dẫn sửa
- Bổ sung cấu hình cờ Snap:
```csharp
public bool SnapToGrid { get; set; } = true;
public bool SnapToObjects { get; set; } = true;
```
- Nếu `SnapToGrid == false`, bỏ qua làm tròn tọa độ theo `GridSpacingMm` và trả về `SnapKind.None`.

---

### [M4-06] [P2] Vẽ lại 100% Base Layer tĩnh trên mỗi sự kiện di chuột

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs` (Dòng 76–89)

#### 1. Vấn đề
- Lớp nền `BaseLayer` (toàn bộ linh kiện, dây, khung tên) là nội dung tĩnh. Khi người dùng chỉ rê chuột qua lại để ngắm nghía hoặc chọn điểm bắt snap, chỉ có lớp `InteractionLayer` (con trỏ, snap marker) thay đổi.
- Hiện tại, mỗi sự kiện di chuột `OnPointerMoved` đều kích hoạt vẽ lại 100% từ đầu toàn bộ các nét vẽ của `BaseLayer`.

#### 2. Hướng dẫn sửa
- Sử dụng `SKPictureRecorder` để ghi lại `BaseLayer` thành một bản ghi đồ họa tĩnh (Display List).
- Khi chỉ có tương tác chuột (con trỏ, snap marker), chỉ cần replay lại `SKPicture` của Base Layer và vẽ đè Interaction Layer lên trên, đạt tốc độ 120 FPS mượt mà.

---

## Ghi chú triển khai thực tế (2026-10-21)

Đã đo thật bằng một chương trình nháp (ngoài repo), build Release, raster CPU 1000×1000, 10.000 phần tử dây (giống benchmark M4-T8):

| Phép đo | Kết quả |
|---|---|
| `Renderer.DrawBase` trước khi sửa | **~17,6 ms/khung hình** |
| ↳ trong đó tạo/giải phóng 10k `SKPaint` | ~2 ms (~11%) |
| `Renderer.DrawBase` sau khi sửa | **~13,5 ms/khung hình** |

- **M4-01 — vấn đề có thật nhưng bị phóng đại; đã sửa theo cách khác.**
  - Một sheet điển hình có 2–3k phần tử, nên phần tạo paint chỉ cỡ 0,5 ms/khung hình, không phải nguyên nhân "tụt khung hình".
  - **Không** dùng `RenderResourceCache` tĩnh/dùng chung như đề xuất. Lý do:
    - Kiến trúc yêu cầu renderer không có trạng thái (docs/03-architecture.md §4, ADR 0006).
    - Cùng một `Renderer` vẽ trên render thread của Avalonia và trong `PdfExporter`.
    - `SKPaint`/`SKPath` dùng chung giữa các lần gọi đồng thời không an toàn.
  - Thay vào đó, `DrawBase` tạo **một** bộ `BasePaints` (stroke symbol/dây, fill, text paint, font, scratch path) cho mỗi lần gọi và truyền xuống mọi phần tử. Font đổi `Size` tại chỗ; path dùng `Reset()`.
  - Snapshot PNG/PDF hiện có vẫn khớp (đầu ra không đổi).
  - Kết quả nhanh hơn ~23%, gồm cả phần dùng lại `SKPath`.
- **M4-02 — đúng (07-ui-ux §5 yêu cầu "orthogonal auto-route between clicks"), nhưng chuyển sang M5-T7.**
  - Phím đảo chiều góc, quan hệ với nút ORTHO/F8, và cách lưu các đỉnh góc vào `WireGraphic.Vertices` đều được quyết định khi nối tool vào host (M5-T7 Schematic editing).
  - Cách "Space để đảo chiều" trong đề xuất xung đột với quyết định ở M5-T4: không dùng Space làm phím chức năng toàn cục.
  - Đã thêm yêu cầu này vào dòng M5-T7 của `docs/10-implementation-plan.md` để không bị bỏ sót.
- **M4-03 — đúng, đã sửa.**
  - `WireTool` giờ phát **một** `Transaction` (đã có sẵn trong Core) gồm `AddWire` + `AddWireGraphic`. Vẽ một dây là một bước undo, và cặp lệnh được validate cùng nhau (không thể còn dây mà mất hình vẽ).
  - Chú thích của `ToolContext.Commands` nay ghi rõ hợp đồng: mỗi entry là một bước undo; thao tác cần nhiều lệnh thì tool tự gói vào `Transaction`.
  - Có test áp dụng qua `DocumentStore` rồi undo một lần.
- **M4-04 — đúng, đã sửa, và tìm thêm một lỗi.**
  - Bán kính bắt pin giờ là `pinToleranceScreenPx / Viewport.Zoom` (mặc định 8 px), **đúng bằng** dung sai pin của `SnapEngine`. Trước đây con trỏ có thể hiện dấu snap trên một pin, nhưng click lại nằm ngoài 0,75 mm, nên tool thêm một đỉnh ngay tại pin thay vì kết thúc dây.
  - Lỗi thêm: `HitTestPin` cũ trả về **pin đầu tiên** trong bán kính chứ không phải pin gần nhất. Lỗi này sẽ lộ ra ngay khi bán kính lớn hơn nửa khoảng cách giữa hai pin. Nay đã chọn pin gần nhất.
  - Có test ở zoom thấp, zoom cao và trường hợp hai pin cùng trong tầm.
- **M4-05 — đúng, nhưng chuyển sang M5-T7.**
  - Các tool đã xử lý `State.Snap == null` (dùng điểm gốc), nên "tắt snap" ở mức host chỉ là không gọi `SnapEngine`.
  - Còn tách riêng grid snap / object snap (F7/F3 theo 07-ui-ux §5) thì cần cờ trong `SnapEngine`. Cách ánh xạ phím và nút trạng thái được quyết định khi nối vào canvas ở M5-T7. Đã ghi vào plan.
- **M4-06 — không áp dụng bây giờ.**
  - 10k phần tử vẽ trong ~13,5 ms, vẫn dưới 16,7 ms (60 FPS); một sheet thực tế nhỏ hơn nhiều.
  - `Renderer` đã ghi rõ là picture-caching "deferred until measured" (docs/03-architecture.md §3: đúng trước, tối ưu sau khi có số đo).
  - Cache `SKPicture` cho base layer cần cơ chế làm mất hiệu lực theo scene, viewport và DPI. Nên làm khi có số đo trên sheet thật cho thấy cần.
- **Kiểm thử:** build 0 warning, `dotnet format` sạch, toàn bộ test pass (gồm snapshot render).

