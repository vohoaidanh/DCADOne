# Kế hoạch khắc phục và hoàn thiện Canvas Core (M4-T6 -> M4-T9)

> **Mục tiêu tài liệu**: Tài liệu tổng hợp toàn bộ các phát hiện sau khi review mã nguồn các task M4-T6, M4-T7, M4-T8, M4-T9 (Commits `4c9cc65` và `23e818d`). Dùng làm bản đặc tả kỹ thuật chi tiết để bàn giao cho agent/lập trình viên thực hiện sửa lỗi.

---

## Bảng tổng hợp mức độ ưu tiên (Checklist)

| ID | Ưu tiên | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **FIX-01** | **P1 (Cao)** | `src/Dcad.Canvas/Tools/WireTool.cs` | Bán kính hit-test chân pin bị triệt tiêu do so khớp tọa độ điểm tuyệt đối | [x] |
| **FIX-02** | **P1 (Cao)** | `src/Dcad.Canvas/Tools/SelectTool.cs` | Hit-test click chuột vào dây nối hoặc điểm bị trượt | [x] |
| **FIX-03** | **P2 (Vừa)** | `src/Dcad.Canvas/Interaction/InteractionState.cs` | `Changed` event không bắn khi cập nhật `ToolPreview`, `Snap`, `Hover` | [x] |
| **FIX-04** | **P2 (Vừa)** | `src/Dcad.Canvas/Tools/MoveTool.cs` | Di chuyển linh kiện không ăn theo lưới bắt điểm (SnapEngine) | [x] |
| **FIX-05** | **P2 (Vừa)** | `src/Dcad.Canvas/Rendering/SceneBuilder.cs` | `IRenderItemProvider` bị mồ côi, chưa có điểm cắm vào `SceneBuilder` | [x] |
| **FIX-06** | **P2 (Vừa)** | `src/Dcad.Canvas/Rendering/Renderer.cs` | Lớp vẽ phủ `DrawOverlay` thiếu hiển thị `ToolPreview` và chỉ báo `Snap` | [x] |
| **FIX-07** | **P3 (Thấp)** | `src/Dcad.Canvas/Tools/WireTool.cs` | Trùng lặp điểm đỉnh ở đuôi polyline preview trong `PointerDown` | [x] |
| **FIX-08** | **P3 (Thấp)** | `src/Dcad.Canvas/Tools/WireTool.cs` | Cho phép tự nối dây vào chính chân bắt đầu (Self-loop) | [x] |
| **FIX-09** | **P3 (Thấp)** | `src/Dcad.Canvas/Tools/SelectTool.cs` | Quét toàn bộ Scene khi thực hiện Window Selection | [x] |
| **FIX-10** | **P3 (Thấp)** | `tests/Dcad.Canvas.Tests/RendererBenchmarkTests.cs` | Dữ liệu benchmark chưa đa dạng loại RenderItem (thiếu symbol, text) | [ ] (chưa làm — cải tiến benchmark, không phải lỗi; để lại nếu cần sau) |

---

## Chi tiết các vấn đề và Hướng dẫn khắc phục

---

### [FIX-01] [P1] Bán kính hit-test chân pin bị triệt tiêu trong `WireTool.cs`

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 122–148)
- **Vị trí**: Hàm `HitTestPin(ToolContext context, Point2 point)`

#### 1. Vấn đề & Nguyên nhân
```csharp
const double radiusMm = 0.75;
var probe = new Rect2(point.X - radiusMm, point.Y - radiusMm, point.X + radiusMm, point.Y + radiusMm);
// ...
foreach (var item in context.Scene.Index.Query(probe))
{
    if (item is not PinMarkerRenderItem pin || !item.Bounds.Contains(point)) // <-- LỖI Ở ĐÂY
    {
        continue;
    }
```
`PinMarkerRenderItem.Bounds` được tạo bằng `PointBounds(world) = Rect2(world.X, world.Y, world.X, world.Y)` (diện tích = 0).
Điều kiện `item.Bounds.Contains(point)` trở thành:
$$point.X \ge world.X \land point.X \le world.X \land point.Y \ge world.Y \land point.Y \le world.Y \iff point == world$$
Toàn bộ dung sai `radiusMm = 0.75` đã bị vô hiệu hóa hoàn toàn.

#### 2. Ảnh hưởng thực tế
Khi người dùng dùng chuột bấm vào chân linh kiện trên giao diện vẽ, tọa độ con trỏ (floating-point) hầu như không bao giờ trùng 100% tọa độ chân pin nếu không có snap hỗ trợ. Thao tác bắt đầu hoặc kết thúc nối dây sẽ bị trượt. Unit test trước đó pass vì test truyền thẳng tọa độ tuyệt đối `(0, 5)` và `(100, 5)`.

#### 3. Hướng sửa
Kiểm tra xem vị trí của pin có nằm trong vùng thăm dò `probe` hoặc khoảng cách từ con trỏ tới pin $\le radiusMm$:
```csharp
foreach (var item in context.Scene.Index.Query(probe))
{
    if (item is not PinMarkerRenderItem pin)
    {
        continue;
    }

    var dx = pin.Position.X - point.X;
    var dy = pin.Position.Y - point.Y;
    if (dx * dx + dy * dy > radiusMm * radiusMm)
    {
        continue;
    }

    var symbolId = new SymbolInstanceId(pin.Owner.Id);
    if (!sheet.Symbols.TryGetValue(symbolId, out var symbol))
    {
        continue;
    }

    return new PinHit(symbolId, pin.Pin, pin.Position, new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin));
}
```

---

### [FIX-02] [P1] Hit-test click chuột vào dây nối hoặc điểm bị trượt trong `SelectTool.cs`

- **Tệp tin**: `src/Dcad.Canvas/Tools/SelectTool.cs` (Dòng 95–116)
- **Vị trí**: Hàm `HitTest(Scene scene, Point2 point)`

#### 1. Vấn đề & Nguyên nhân
```csharp
var probe = new Rect2(point.X - HitTestRadiusMm, point.Y - HitTestRadiusMm, point.X + HitTestRadiusMm, point.Y + HitTestRadiusMm);
RenderItem? best = null;
var bestArea = double.PositiveInfinity;
foreach (var item in scene.Index.Query(probe))
{
    if (!item.Bounds.Contains(point)) // <-- LỖI Ở ĐÂY
    {
        continue;
    }
```
Một dây nối ngang từ $X = 0 \to 50$ tại $Y = 10$ có `Bounds.Height = 0`. Nếu người dùng click vào $Y = 10.05$ (cách dây 50 micron, nằm sâu trong `HitTestRadiusMm = 0.5`), hàm `item.Bounds.Contains(point)` trả về `false`. Do đó không thể click chọn các dây nối thẳng hoặc điểm pin.

#### 2. Ảnh hưởng thực tế
Click chuột để chọn dây nối trong bản vẽ bị trượt liên tục; bắt buộc người dùng phải kéo khung quét crossing mới chọn được dây.

#### 3. Hướng sửa
Kiểm tra xem `item.Bounds` có giao với `probe` không, hoặc tính khoảng cách tới `item.Bounds`:
```csharp
foreach (var item in scene.Index.Query(probe))
{
    if (!item.Bounds.Intersects(probe))
    {
        continue;
    }

    var area = item.Bounds.Width * item.Bounds.Height;
    if (area < bestArea)
    {
        bestArea = area;
        best = item;
    }
}
```

---

### [FIX-03] [P2] Bắn sự kiện `InteractionState.Changed` khi cập nhật `ToolPreview`, `Snap`, `Hover`

- **Tệp tin**: `src/Dcad.Canvas/Interaction/InteractionState.cs` (Dòng 34–40)

#### 1. Vấn đề & Nguyên nhân
`Hover`, `Snap`, và `ToolPreview` đang là các auto-properties `{ get; set; }`. Khi người dùng rê chuột di chuyển linh kiện hoặc định tuyến dây nối, các Tool cập nhật `ToolPreview` liên tục nhưng không kích hoạt `Changed?.Invoke()`.

#### 2. Ảnh hưởng thực tế
Các thành phần UI tầng trên (như Avalonia Canvas Control) lắng nghe sự kiện `InteractionState.Changed` để gọi `InvalidateVisual()`. Do không nhận được thông báo thay đổi, các hình vẽ preview (khung cao su, đường dây đang kéo) sẽ không được vẽ lại theo thời gian thực khi di chuột.

#### 3. Hướng sửa
Chuyển thành các property có backing field và kích hoạt sự kiện khi giá trị thay đổi:
```csharp
private RenderOwner? _hover;
public RenderOwner? Hover
{
    get => _hover;
    set
    {
        if (_hover != value)
        {
            _hover = value;
            Changed?.Invoke();
        }
    }
}

private SnapResult? _snap;
public SnapResult? Snap
{
    get => _snap;
    set
    {
        if (_snap != value)
        {
            _snap = value;
            Changed?.Invoke();
        }
    }
}

private IReadOnlyList<Point2>? _toolPreview;
public IReadOnlyList<Point2>? ToolPreview
{
    get => _toolPreview;
    set
    {
        _toolPreview = value;
        Changed?.Invoke();
    }
}
```

---

### [FIX-04] [P2] Tích hợp bắt điểm (Snap) vào `MoveTool.cs`

- **Tệp tin**: `src/Dcad.Canvas/Tools/MoveTool.cs` (Dòng 54)

#### 1. Vấn đề & Nguyên nhân
`MoveTool.PointerUp` đang tính toán độ dịch chuyển `delta` trực tiếp từ tọa độ chuột thực tế:
```csharp
var delta = new Point2(worldPoint.X - start.X, worldPoint.Y - start.Y);
```
Trong khi `PlaceSymbolTool` và `WireTool` đều ưu tiên lấy tọa độ đã snap: `context.State.Snap?.WorldPoint ?? worldPoint`.

#### 2. Ảnh hưởng thực tế
Linh kiện khi bị kéo thả sẽ dừng ở tọa độ chuột tùy ý thay vì bắt dính chuẩn xác vào lưới 2.5 mm của bản vẽ điện.

#### 3. Hướng sửa
```csharp
var current = context.State.Snap?.WorldPoint ?? worldPoint;
var delta = new Point2(current.X - start.X, current.Y - start.Y);
```
*(Tương tự, có thể áp dụng snap cho `_start` trong `PointerDown` nếu muốn tính bước nhảy theo lưới hoàn chỉnh).*

---

### [FIX-05] [P2] Kết nối `IRenderItemProvider` vào quá trình xây dựng `SceneBuilder`

- **Tệp tin**:
  - `src/Dcad.Canvas/Rendering/SceneBuilder.cs`
  - `src/Dcad.Sdk/Canvas/IRenderItemProvider.cs`

#### 1. Vấn đề & Nguyên nhân
Interface [`IRenderItemProvider`](file:///d:/PROJECT/dcad/src/Dcad.Sdk/Canvas/IRenderItemProvider.cs) được tạo trong `Dcad.Sdk` cho phép plugin cung cấp các `RenderItem` mở rộng (như cảnh báo DRC, lớp overlay DXF). Tuy nhiên, `SceneBuilder` trong `Dcad.Canvas` không hề có tham số nào để nhận các item này.

#### 2. Ảnh hưởng thực tế
Các plugin thực thi `IRenderItemProvider` không thể hiển thị bất kỳ đối tượng đồ họa nào lên Canvas vì không thể đưa chúng vào `Scene`.

#### 3. Hướng sửa
Cập nhật `SceneBuilder.Build` và `SceneBuilder.BuildIncremental` nhận thêm danh sách hoặc delegate cung cấp các item ngoại vi:
```csharp
public static Scene Build(
    Sheet sheet,
    ProjectDocument document,
    IPartCatalog catalog,
    ISymbolGenerator? symbolGenerator = null,
    IEnumerable<RenderItem>? extraItems = null)
{
    // ... logic sinh items mặc định từ sheet ...
    if (extraItems is not null)
    {
        items.AddRange(extraItems);
    }
    return new Scene(items);
}
```
Ở tầng ứng dụng (`Dcad.App`), khi gọi `SceneBuilder.Build`, tập hợp kết quả từ tất cả các `IRenderItemProvider` đăng ký trong SDK và truyền vào `extraItems`.

---

### [FIX-06] [P2] Bổ sung hàm vẽ `ToolPreview` và chỉ báo `Snap` trong `Renderer.cs`

- **Tệp tin**: `src/Dcad.Canvas/Rendering/Renderer.cs` (Dòng 105–128)

#### 1. Vấn đề & Nguyên nhân
Tài liệu kiến trúc `docs/03-architecture.md` mục 4 quy định tầng `overlay` chịu trách nhiệm vẽ:
> *2. overlay (selection, grips, snap marks, previews)*

Hiện tại hàm [`Renderer.DrawOverlay`](file:///d:/PROJECT/dcad/src/Dcad.Canvas/Rendering/Renderer.cs#L106) chỉ nhận `IReadOnlySet<RenderOwner> selected` và chỉ vẽ hình chữ nhật bao quanh đối tượng đang chọn. Hoàn toàn chưa có hàm nào vẽ `ToolPreview` và biểu tượng `SnapResult`.

#### 2. Ảnh hưởng thực tế
Các Tool đã sinh tọa độ preview vào `InteractionState.ToolPreview`, nhưng Canvas không có hàm nào để render các tọa độ đó thành đường nét trên màn hình.

#### 3. Hướng sửa
Mở rộng hoặc tạo thêm hàm vẽ tương tác trong `Renderer.cs`:
```csharp
public static void DrawInteraction(SKCanvas canvas, Viewport viewport, InteractionState state)
{
    ArgumentNullException.ThrowIfNull(canvas);
    ArgumentNullException.ThrowIfNull(viewport);
    ArgumentNullException.ThrowIfNull(state);

    // 1. Vẽ Tool Preview (nếu có)
    if (state.ToolPreview is { Count: > 0 } preview)
    {
        using var previewPaint = new SKPaint
        {
            Color = SKColors.DarkGreen,
            StrokeWidth = 1.5f,
            IsStroke = true,
            PathEffect = SKPathEffect.CreateDash([4f, 4f], 0)
        };

        if (preview.Count == 2) // Hình chữ nhật kéo chọn hoặc đoạn thẳng
        {
            var p1 = viewport.WorldToScreen(preview[0]);
            var p2 = viewport.WorldToScreen(preview[1]);
            canvas.DrawRect(SkRectFromCorners(p1, p2), previewPaint);
        }
        else // Chuỗi đỉnh polyline nối dây
        {
            using var path = new SKPath();
            var start = viewport.WorldToScreen(preview[0]);
            path.MoveTo((float)start.X, (float)start.Y);
            for (var i = 1; i < preview.Count; i++)
            {
                var pt = viewport.WorldToScreen(preview[i]);
                path.LineTo((float)pt.X, (float)pt.Y);
            }
            canvas.DrawPath(path, previewPaint);
        }
    }

    // 2. Vẽ Snap Marker (nếu có điểm bắt dính)
    if (state.Snap is { } snap)
    {
        using var snapPaint = new SKPaint { Color = SKColors.OrangeRed, StrokeWidth = 2f, IsStroke = true };
        var screen = viewport.WorldToScreen(snap.WorldPoint);
        const float size = 5f;
        switch (snap.Kind)
        {
            case SnapKind.Pin:
                canvas.DrawCircle((float)screen.X, (float)screen.Y, size, snapPaint);
                break;
            case SnapKind.Endpoint:
                canvas.DrawRect((float)screen.X - size, (float)screen.Y - size, size * 2, size * 2, snapPaint);
                break;
            case SnapKind.Midpoint:
                // Vẽ hình tam giác
                break;
            case SnapKind.Grid:
                // Vẽ dấu cộng nhỏ (+)
                break;
        }
    }
}
```

---

### [FIX-07] [P3] Trùng lặp điểm đỉnh preview trong `WireTool.PointerDown`

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 53–56)

#### 1. Vấn đề & Nguyên nhân
```csharp
var vertex = context.State.Snap?.WorldPoint ?? worldPoint;
_vertices.Add(vertex);
context.State.ToolPreview = BuildPreview(vertex);
```
Trong hàm `BuildPreview(cursor)`, code thêm toàn bộ `_vertices` rồi thêm tiếp `cursor`. Vì `vertex` vừa mới được nạp vào `_vertices`, kết quả là preview chứa `[..., vertex, vertex]`.

#### 2. Hướng sửa
Chỉ gán danh sách đỉnh hiện tại hoặc truyền đúng con trỏ:
```csharp
var vertex = context.State.Snap?.WorldPoint ?? worldPoint;
_vertices.Add(vertex);
context.State.ToolPreview = _vertices.ToList();
```

---

### [FIX-08] [P3] Chặn tự nối dây vào chính chân xuất phát (Self-loop)

- **Tệp tin**: `src/Dcad.Canvas/Tools/WireTool.cs` (Dòng 47–51)

#### 1. Vấn đề & Nguyên nhân
Khi người dùng vô tình bấm đúp vào chân bắt đầu, `hit` trúng chân xuất phát và gọi `Finish(...)`, tạo ra một lệnh `AddWire` nối từ chân A tới chính chân A không có ý nghĩa kỹ thuật.

#### 2. Hướng sửa
```csharp
if (hit is { } end)
{
    if (end.Symbol == _startAnchor!.Value.Symbol && end.Pin == _startAnchor!.Value.Pin)
    {
        return; // Bỏ qua nếu click lại đúng chân bắt đầu
    }

    Finish(context, new PinGraphicAnchor(end.Symbol, end.Pin), end.DevicePin);
    return;
}
```

---

### [FIX-09] [P3] Tối ưu vòng lặp trong Window Selection của `SelectTool.cs`

- **Tệp tin**: `src/Dcad.Canvas/Tools/SelectTool.cs` (Dòng 68–73)

#### 1. Vấn đề & Nguyên nhân
Code hiện tại duyệt toàn bộ `context.Scene.Items` trên sheet để gộp bounding box theo owner:
```csharp
var boundsByOwner = new Dictionary<RenderOwner, Rect2>();
foreach (var item in context.Scene.Items) // Quét toàn bộ mọi item
{
    boundsByOwner[item.Owner] = boundsByOwner.TryGetValue(item.Owner, out var existing) ? existing.Union(item.Bounds) : item.Bounds;
}
```

#### 2. Hướng sửa
Chỉ gom nhóm bounds đối với các owner đã bị chạm vào bởi hộp chọn (`touchedOwners`):
```csharp
var touchedSet = touchedOwners.ToHashSet();
var boundsByOwner = new Dictionary<RenderOwner, Rect2>();
foreach (var item in context.Scene.Items)
{
    if (touchedSet.Contains(item.Owner))
    {
        boundsByOwner[item.Owner] = boundsByOwner.TryGetValue(item.Owner, out var existing) ? existing.Union(item.Bounds) : item.Bounds;
    }
}
```

---

### [FIX-10] [P3] Làm phong phú dữ liệu trong `RendererBenchmarkTests.cs`

- **Tệp tin**: `tests/Dcad.Canvas.Tests/RendererBenchmarkTests.cs` (Dòng 53–68)

#### 1. Vấn đề & Nguyên nhân
Hàm `BuildItems(10_000)` chỉ tạo 10.000 `WireRenderItem`. Không có `SymbolRefRenderItem` hay `TextRenderItem`, do đó chưa đo đạc được hiệu năng của bộ sinh symbol và cơ chế ẩn/hiện văn bản theo tỷ lệ phóng to thu nhỏ (LOD).

#### 2. Hướng sửa
Điều chỉnh tỷ lệ tạo item: ~60% Wire, ~25% Symbol, ~15% Text để phản ánh đúng cấu trúc của một bản vẽ CAD thực tế.

---

## Kế hoạch hành động khuyến nghị cho Agent kế tiếp

1. **Bước 1**: Áp dụng các sửa đổi **P1** (`FIX-01`, `FIX-02`) và chạy bộ unit test hiện tại (`.dotnet/dotnet test --solution dcad.slnx`) để đảm bảo không bị regression. Bổ sung thêm test trường hợp click trượt số lẻ cho chân pin và dây nối.
2. **Bước 2**: Áp dụng các sửa đổi **P2** (`FIX-03`, `FIX-04`, `FIX-05`, `FIX-06`). Viết thêm unit test xác thực sự kiện `Changed` bắn ra khi cập nhật `ToolPreview`/`Snap`.
3. **Bước 3**: Xử lý các cải tiến **P3** (`FIX-07`, `FIX-08`, `FIX-09`, `FIX-10`).
4. **Bước 4**: Chạy toàn bộ test suite và commit với message chuẩn Conventional Commits (ví dụ: `fix(canvas): hit-test tolerance, snap integration and tool preview rendering`).

