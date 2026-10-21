# Kế hoạch khắc phục và hoàn thiện Canvas Host Avalonia (M5-T1)

> **Mục tiêu tài liệu**: Phân tích chuyên sâu mã nguồn task **M5-T1** (`Dcad.Canvas.Avalonia.CadCanvasControl`, `CadDrawOperation`, commit `e1e7d53`). Nêu rõ các lỗ hổng kỹ thuật, lỗi xóa đè giao diện Avalonia, thiếu lớp vẽ overlay/khung trang và thiếu thông tin phím/chuột.

---

## Bảng tổng hợp các điểm cần sửa (Checklist M5-T1)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-FIX-01** | **P1 (Nghiêm trọng)** | `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs` | `canvas.Clear(SKColors.White)` xóa sạch toàn bộ framebuffer cửa sổ Avalonia | [x] |
| **M5-FIX-02** | **P1 (Nghiêm trọng)** | `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs` & `CadCanvasControl.cs` | Thiếu hoàn toàn việc vẽ Khung trang (`DrawFrame`), Đối tượng chọn (`DrawOverlay`), Tool Preview và Snap | [x] |
| **M5-FIX-03** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadPointerEventArgs.cs` & `CadCanvasControl.cs` | Thiếu thông tin nút chuột (`MouseButton`), phím bổ trợ (`KeyModifiers`), số lần click (`ClickCount`) | [x] |
| **M5-FIX-04** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Thiếu giới hạn phóng to / thu nhỏ (Min / Max Zoom Clamp) gây tràn số hoặc chia cho 0 | [x] |
| **M5-FIX-05** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Chưa override `OnPointerCaptureLost`, bị kẹt trạng thái panning khi Alt-Tab | [x] |
| **M5-FIX-06** | **P3 (Thấp)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Khởi tạo mới `CadDrawOperation` liên tục mỗi khung hình (Per-frame GC allocation) | [ ] (không áp dụng — xem ghi chú bên dưới) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-FIX-01] [P1] `canvas.Clear(SKColors.White)` xóa đè toàn bộ cửa sổ ứng dụng

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs` (Dòng 49–51)
- **Vị trí**: Hàm `Render(ImmediateDrawingContext context)`

#### 1. Vấn đề & Nguyên nhân
```csharp
using var lease = feature.Lease();
var canvas = lease.SkCanvas;
canvas.Save();
canvas.ClipRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height));
canvas.Clear(SKColors.White); // <-- LỖI LỚN
```
Trong SkiaSharp, lệnh `canvas.Clear(SKColor)` **bỏ qua toàn bộ ClipRect** và xóa toàn bộ bộ đệm đồ họa (Render Target / Framebuffer) của toàn bộ cửa sổ!  
Khi `CadCanvasControl` nằm trong một giao diện phức tạp (có thanh công cụ Ribbon/Toolbar bên trên, cây thư mục Project Tree bên trái, thanh trạng thái Status Bar bên dưới theo thiết kế M5-T2), lệnh `canvas.Clear()` sẽ **quét trắng toàn bộ cửa sổ**, xóa mất các control xung quanh.

#### 2. Ảnh hưởng thực tế
Giao diện xung quanh Canvas sẽ bị nhấp nháy hoặc biến mất thành màu trắng mỗi khi Canvas vẽ lại.

#### 3. Hướng sửa
Thay `canvas.Clear(SKColors.White)` bằng lệnh vẽ hình chữ nhật nền hoặc dùng `canvas.DrawColor` (tôn trọng ClipRect):
```csharp
using var backgroundPaint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
canvas.DrawRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height), backgroundPaint);
```
hoặc:
```csharp
canvas.DrawColor(SKColors.White); // DrawColor tuân thủ clip, Clear thì không
```

---

### [M5-FIX-02] [P1] Thiếu hoàn toàn việc vẽ Khung trang (`DrawFrame`) và Lớp phủ tương tác (`DrawOverlay`)

- **Tệp tin**:
  - `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`
  - `src/Dcad.Canvas.Avalonia/CadDrawOperation.cs`

#### 1. Vấn đề & Nguyên nhân
Nhìn vào `CadDrawOperation.Render`:
```csharp
if (_scene is not null)
{
    Renderer.DrawBase(canvas, _viewport, _scene);
}
```
Nó **chỉ gọi duy nhất** `Renderer.DrawBase`.
- Không gọi `Renderer.DrawFrame` -> Bản vẽ không có viền trang, lưới tọa độ vùng (Zone Grid A, B, C / 1, 2, 3), và khung tên (Title Block).
- Không gọi `Renderer.DrawOverlay` -> Linh kiện khi được chọn không hề có khung viền xanh (`DodgerBlue`).
- Không có liên kết tới `InteractionState` -> Khung cao su chọn (rubber-band), nét vẽ dây đang kéo, và điểm bắt dính (snap) hoàn toàn vô hình trên Canvas!

#### 2. Ảnh hưởng thực tế
Người dùng không thấy khung trang vẽ, không thấy mình đang chọn linh kiện nào, và không thấy phản hồi trực quan khi dùng các công cụ (Tool).

#### 3. Hướng sửa
1. Bổ sung các `StyledProperty` trên `CadCanvasControl`:
   - `InteractionStateProperty`: để liên kết với trạng thái tương tác của ViewModel / Sheet.
   - `TemplateProperty` & `SheetProperty`: để vẽ khung trang tiêu chuẩn.
2. Đăng ký theo dõi sự kiện `InteractionState.Changed` trong `CadCanvasControl` để tự động gọi `InvalidateVisual()`.
3. Truyền các thông tin này vào `CadDrawOperation`:
```csharp
if (_template is not null && _sheet is not null)
{
    Renderer.DrawFrame(canvas, _viewport, _template, _sheet);
}

if (_scene is not null)
{
    Renderer.DrawBase(canvas, _viewport, _scene);

    if (_interactionState?.Selected is { Count: > 0 } selected)
    {
        Renderer.DrawOverlay(canvas, _viewport, _scene, selected);
    }
}

if (_interactionState is not null)
{
    Renderer.DrawInteraction(canvas, _viewport, _interactionState);
}
```

---

### [M5-FIX-03] [P2] Bổ sung thông tin Nút chuột và Phím bổ trợ trong `CadPointerEventArgs`

- **Tệp tin**:
  - `src/Dcad.Canvas.Avalonia/CadPointerEventArgs.cs`
  - `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` (Dòng 81, 94, 109)

#### 1. Vấn đề & Nguyên nhân
Hiện tại:
```csharp
public sealed class CadPointerEventArgs(Point2 worldPoint) : EventArgs
{
    public Point2 WorldPoint { get; } = worldPoint;
}
```
Class này chỉ chứa mỗi `WorldPoint`. Khi sự kiện `CadPointerPressed` bắn lên ViewModel:
- ViewModel **không thể biết** người dùng click chuột Trái (Left) hay chuột Phải (Right).
- ViewModel **không thể biết** người dùng có giữ phím `Shift` (để chọn thêm linh kiện) hay `Ctrl` (để toggle chọn) hay không.
- ViewModel **không thể biết** số lần click (ClickCount = 2 để mở hộp thoại thuộc tính linh kiện).

#### 2. Ảnh hưởng thực tế
M5-T4 và M5-T7 (bắt đầu ghép nối Tool và ViewModel) sẽ bị tắc nghẽn vì không đủ thông tin để định tuyến hành vi chuột (ví dụ chuột phải để hủy thao tác nối dây, Shift+click để multi-select).

#### 3. Hướng sửa
Mở rộng `CadPointerEventArgs`:
```csharp
public sealed class CadPointerEventArgs : EventArgs
{
    public Point2 WorldPoint { get; }
    public MouseButton ChangedButton { get; }
    public KeyModifiers KeyModifiers { get; }
    public int ClickCount { get; }

    public CadPointerEventArgs(
        Point2 worldPoint,
        MouseButton changedButton = MouseButton.None,
        KeyModifiers keyModifiers = KeyModifiers.None,
        int clickCount = 1)
    {
        WorldPoint = worldPoint;
        ChangedButton = changedButton;
        KeyModifiers = keyModifiers;
        ClickCount = clickCount;
    }
}
```
Trong `CadCanvasControl.cs`:
```csharp
protected override void OnPointerPressed(PointerPressedEventArgs e)
{
    base.OnPointerPressed(e);
    var point = e.GetCurrentPoint(this);
    if (point.Properties.IsMiddleButtonPressed)
    {
        // ... panning logic ...
        return;
    }

    CadPointerPressed?.Invoke(this, new CadPointerEventArgs(
        ToWorld(point.Position),
        point.Properties.PointerUpdateKind.GetMouseButton(),
        e.KeyModifiers,
        e.ClickCount));
}
```

---

### [M5-FIX-04] [P2] Giới hạn tỷ lệ phóng to / thu nhỏ (Min / Max Zoom Clamp)

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` (Dòng 112–118)

#### 1. Vấn đề & Nguyên nhân
```csharp
protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
{
    base.OnPointerWheelChanged(e);
    var factor = Math.Pow(1.1, e.Delta.Y);
    SetCurrentValue(ViewportProperty, Viewport.ZoomAt(ToPoint2(e.GetPosition(this)), factor));
    e.Handled = true;
}
```
Lăn chuột liên tục (hoặc vuốt trackpad nhanh) có thể khiến `Zoom` trở nên cực nhỏ ($\approx 10^{-12}$) hoặc cực lớn ($\approx 10^{12}$).  
Khi Zoom quá nhỏ, phép chia `ToleranceScreenPx / viewport.Zoom` trong `SnapEngine` sẽ tiến tới vô cùng lớn ($\infty$), phá vỡ toàn bộ cấu trúc spatial query.

#### 2. Hướng sửa
Đặt ngưỡng giới hạn an toàn cho bản vẽ kỹ thuật CAD (ví dụ từ $0.02\times$ đến $100.0\times$):
```csharp
private const double MinZoom = 0.02;
private const double MaxZoom = 100.0;

protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
{
    base.OnPointerWheelChanged(e);
    var factor = Math.Pow(1.1, e.Delta.Y);
    var targetZoom = Math.Clamp(Viewport.Zoom * factor, MinZoom, MaxZoom);
    var actualFactor = targetZoom / Viewport.Zoom;

    if (Math.Abs(actualFactor - 1.0) > 1e-6)
    {
        SetCurrentValue(ViewportProperty, Viewport.ZoomAt(ToPoint2(e.GetPosition(this)), actualFactor));
    }
    e.Handled = true;
}
```

---

### [M5-FIX-05] [P2] Xử lý khi mất quyền bắt chuột (`OnPointerCaptureLost`)

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`

#### 1. Vấn đề & Nguyên nhân
Khi người dùng đang nhấn giữ nút giữa chuột để Pan màn hình (`_panning = true`), nếu xảy ra sự kiện chuyển cửa sổ (Alt-Tab), mở Start Menu, hoặc hệ điều hành thu hồi chuột, Avalonia sẽ gọi `OnPointerCaptureLost`.  
Hiện tại `CadCanvasControl` không override phương thức này, khiến biến `_panning` vẫn giữ giá trị `true` và con trỏ chuột bị kẹt vĩnh viễn ở dạng `SizeAll`.

#### 2. Hướng sửa
```csharp
protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
{
    base.OnPointerCaptureLost(e);
    if (_panning)
    {
        _panning = false;
        Cursor = Cursor.Default;
    }
}
```

---

### [M5-FIX-06] [P3] Tối ưu khởi tạo `CadDrawOperation` mỗi khung hình

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` (Dòng 63)

#### 1. Vấn đề & Nguyên nhân
```csharp
context.Custom(new CadDrawOperation(new Rect(Bounds.Size), Scene, Viewport));
```
Mỗi khi di chuyển chuột hoặc panning (60 - 144 FPS), hàm `Render` tạo mới một đối tượng `CadDrawOperation`. Dù đối tượng này nhỏ, việc tạo liên tục trong hot path rendering sinh rác bộ nhớ Gen-0 không cần thiết.

#### 2. Hướng sửa
Có thể tái sử dụng một instance `CadDrawOperation` nội bộ hoặc cập nhật trường dữ liệu nếu kích thước/viewport/scene không đổi giữa các render pass.

#### 3. Quyết định: không áp dụng
`ICustomDrawOperation.Render` có thể được phát lại trên render thread sau khi UI thread đã thay đổi `Scene`/`Viewport`/`Template`/`Sheet`/`InteractionState`. Mỗi `Render()` call tạo một `CadDrawOperation` mới chính là để chụp một ảnh chụp bất biến (immutable snapshot) của trạng thái tại thời điểm đó — tái sử dụng và mutate một instance dùng chung sẽ gây race condition giữa UI thread và render thread (đọc dữ liệu đã đổi giữa chừng). Đây là allocation nhỏ, ngắn hạn (Gen-0), đúng theo khuyến nghị/pattern chuẩn của Avalonia cho `ICustomDrawOperation`; không sửa.

---

## Kế hoạch hành động khuyến nghị cho Agent

1. **Bước 1**: Áp dụng ngay **M5-FIX-01** (đổi `canvas.Clear` thành `canvas.DrawRect` hoặc `DrawColor`) để tránh hỏng giao diện tổng thể. *(Đã hoàn thành trong commit `2f690ba`)*
2. **Bước 2**: Mở rộng `CadPointerEventArgs` (**M5-FIX-03**) để sẵn sàng cho M5-T4 (Command Router) và M5-T7 (Schematic Editing). *(Đã hoàn thành trong commit `2f690ba`)*
3. **Bước 3**: Thêm logic Clamp Zoom (**M5-FIX-04**) và xử lý `OnPointerCaptureLost` (**M5-FIX-05**). *(Đã hoàn thành trong commit `2f690ba`)*
4. **Bước 4**: Tích hợp `InteractionState` và lớp vẽ Overlay (**M5-FIX-02**). *(Đã hoàn thành trong commit `2f690ba`)*
5. **Bước 5**: Chạy lại bộ test headless Avalonia (`.dotnet/dotnet test tests/Dcad.Canvas.Avalonia.Tests`). *(Tất cả 658 tests đã pass)*

---

## Các điểm hoàn thiện mở rộng cho M5-T1 khi tích hợp Shell & ViewModel (M5-T2 -> M5-T7)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-INTEG-01** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Đồng bộ Viewport hai chiều giữa `CadCanvasControl.Viewport` và `InteractionState.Viewport` | [x] |
| **M5-INTEG-02** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Khả năng nhận Focus và bắt phím Escape (`Focusable = true`, hủy thao tác Tool) | [x] |
| **M5-INTEG-03** | **P3 (Thấp)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Xóa trạng thái Snap và Hover khi con trỏ chuột rời khỏi Canvas (`OnPointerExited`) | [x] |

> **Ghi chú triển khai thực tế (2026-10-21):** cả ba mục này **đã được triển khai từ trước** trong commit `544f105` ("fix(canvas-avalonia): viewport sync, Escape-to-cancel, hover/snap cleanup [M5-T1]", cùng đợt với `m5-t1-pending-fixes.md`); chỉ có bảng trạng thái ở đây chưa được cập nhật. Đã đối chiếu lại `CadCanvasControl.cs` hiện tại:
> - **INTEG-01:** `OnViewportChanged` ghi Viewport của canvas sang `InteractionState.Viewport`; `OnInteractionStateUpdated` (đăng ký vào `InteractionState.Changed`) gọi `SetCurrentValue(ViewportProperty, ...)` khi hai giá trị khác nhau. Cả hai chiều đều so sánh trước khi ghi nên không bị lặp vô hạn.
> - **INTEG-02:** constructor đặt `Focusable = true`; `OnKeyDown` bắn sự kiện `CadCancelRequested` khi nhấn Escape. Canvas không tự gọi `ITool.Cancel` vì nó không sở hữu tool đang chạy — lớp chứa tool sẽ nghe sự kiện này ở M5-T7.
> - **INTEG-03:** `OnPointerExited` xóa `Hover`/`Snap` (chỉ khi chúng đang có giá trị, tránh phát `Changed` thừa).
>
> Đã có test headless tương ứng trong `tests/Dcad.Canvas.Avalonia.Tests/CadCanvasControlTests.cs` (`PanningTheCanvas_UpdatesInteractionStateViewport`, `SettingInteractionStateViewport_MovesTheCanvas`, `EscapeKey_RaisesCadCancelRequested`, `PointerExitingTheControl_ClearsHoverAndSnap`). Không cần sửa thêm code.

---

### [M5-INTEG-01] [P2] Đồng bộ Viewport hai chiều giữa `CadCanvasControl.Viewport` và `InteractionState.Viewport`

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`
- **Vấn đề & Nguyên nhân**:
  - Khi người dùng Pan hoặc Zoom trên Canvas, `CadCanvasControl` cập nhật `ViewportProperty` thông qua `SetCurrentValue(ViewportProperty, ...)`. Tuy nhiên, thuộc tính `InteractionState.Viewport` (được các Tool và `SnapEngine` trong `ToolContext` đọc) **không được tự động cập nhật**.
  - Ngược lại, khi ViewModel thực hiện lệnh *"Zoom toàn trang (Zoom Extents / Fit to Sheet)"* bằng cách gán `InteractionState.Viewport = newViewport`, Canvas chỉ gọi `InvalidateVisual()` mà không cập nhật lại `CadCanvasControl.ViewportProperty`.
- **Ảnh hưởng thực tế**:
  - `SnapEngine` có thể dùng sai tỷ lệ Zoom cũ của `InteractionState` để tính toán dung sai bắt điểm màn hình (`ToleranceScreenPx / viewport.Zoom`).
  - Lệnh Zoom Extents từ thanh công cụ hoặc menu không thay đổi được khung nhìn thực tế của Canvas.
- **Hướng sửa**:
  Thực hiện đồng bộ 2 chiều trong `CadCanvasControl.cs`:
  1. Khi `ViewportProperty` thay đổi trên Canvas: nếu `InteractionState is { } state && !state.Viewport.Equals(newViewport)`, gán `state.Viewport = newViewport;`.
  2. Trong hàm `OnInteractionStateChanged`: lắng nghe sự kiện `InteractionState.Changed`, nếu `InteractionState.Viewport` khác với `ViewportProperty`, gọi `SetCurrentValue(ViewportProperty, InteractionState.Viewport);`.

---

### [M5-INTEG-02] [P2] Khả năng nhận Focus và bắt phím Escape (`Focusable = true`)

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`
- **Vấn đề & Nguyên nhân**:
  - Các công cụ CAD (`ITool`) đều có phương thức `Cancel(ToolContext context)` để hủy thao tác đang thực hiện dở (ví dụ hủy kéo dây, hủy di chuyển linh kiện) khi người dùng nhấn phím `Escape`.
  - Hiện tại `CadCanvasControl` chưa thiết lập `Focusable = true` trong constructor và chưa override `OnKeyDown`, khiến Canvas không nhận được sự kiện bàn phím trực tiếp từ người dùng.
- **Ảnh hưởng thực tế**:
  - Người dùng đang kéo dây dở mà nhấn `Esc` thì thao tác không bị hủy bỏ như mong đợi của chuẩn CAD thông thường.
- **Hướng sửa**:
  ```csharp
  public CadCanvasControl()
  {
      Focusable = true;
  }

  protected override void OnKeyDown(KeyEventArgs e)
  {
      base.OnKeyDown(e);
      if (e.Key == Key.Escape)
      {
          // Bắn sự kiện CadCancelRequested hoặc xử lý hủy thao tác
          e.Handled = true;
      }
  }
  ```

---

### [M5-INTEG-03] [P3] Xóa trạng thái Snap và Hover khi chuột rời Canvas (`OnPointerExited`)

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`
- **Vấn đề & Nguyên nhân**:
  - Khi người dùng di chuột ra khỏi vùng Canvas (ví dụ di chuyển sang thanh công cụ hoặc cửa sổ khác), sự kiện `OnPointerMoved` ngừng bắn. Điểm snap cuối cùng (`InteractionState.Snap`) hoặc đối tượng đang hover (`InteractionState.Hover`) vẫn được lưu lại.
- **Ảnh hưởng thực tế**:
  - Biểu tượng bắt điểm (Snap indicator) hoặc viền hover có thể bị "kẹt" lại trên màn hình khi chuột đã rời đi.
- **Hướng sửa**:
  Override `OnPointerExited`:
  ```csharp
  protected override void OnPointerExited(PointerEventArgs e)
  {
      base.OnPointerExited(e);
      if (InteractionState is { } state)
      {
          state.Hover = null;
          state.Snap = null;
      }
  }
  ```


