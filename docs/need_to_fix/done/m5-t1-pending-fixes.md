# Danh sách các điểm cần hoàn thiện cho M5-T1 (Canvas Host)

> **Mục tiêu tài liệu**: Tài liệu độc lập tổng hợp các hạng mục kỹ thuật còn tồn đọng cần tiếp tục xử lý cho khối Canvas Host Avalonia (`CadCanvasControl`, `CadPointerEventArgs`) sau khi các lỗi P1 ban đầu đã được khắc phục hoàn tất trong commit `2f690ba`.

---

## Bảng theo dõi công việc (Checklist)

| ID | Ưu tiên | Tệp tin ảnh hưởng | Tóm tắt yêu cầu | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-OPEN-01** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Đồng bộ Viewport hai chiều giữa `CadCanvasControl.Viewport` và `InteractionState.Viewport` | [x] |
| **M5-OPEN-02** | **P2 (Vừa)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Bổ sung `Focusable = true` và bắt phím `Escape` để hủy thao tác công cụ (`ITool.Cancel`) | [x] |
| **M5-OPEN-03** | **P3 (Thấp)** | `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs` | Xóa trạng thái Snap và Hover khi con trỏ chuột rời khỏi Canvas (`OnPointerExited`) | [x] |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-OPEN-01] [P2] Đồng bộ Viewport hai chiều giữa `CadCanvasControl` và `InteractionState`

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`
- **Vị trí**: Sự kiện thay đổi `ViewportProperty` và `OnInteractionStateChanged`

#### 1. Vấn đề & Nguyên nhân
- Khi người dùng Pan hoặc Zoom trên màn hình, `CadCanvasControl` tính toán và cập nhật giá trị vào `ViewportProperty`. Tuy nhiên, thuộc tính `InteractionState.Viewport` (nơi các công cụ `ITool` và `SnapEngine` trong `ToolContext` đọc dữ liệu) **không được tự động cập nhật**.
- Ngược lại, khi ViewModel phía trên thực thi lệnh *"Zoom toàn trang (Zoom Extents / Fit to Sheet)"* bằng cách gán `InteractionState.Viewport = newViewport`, `CadCanvasControl` chỉ nhận được sự kiện `InteractionState.Changed` để gọi `InvalidateVisual()`, nhưng `ViewportProperty` của Canvas lại **không được cập nhật theo**, khiến góc nhìn không thay đổi.

#### 2. Ảnh hưởng thực tế
- `SnapEngine` có thể dùng sai tỷ lệ Zoom cũ từ `InteractionState` để tính toán dung sai bắt điểm màn hình (`ToleranceScreenPx / viewport.Zoom`), gây bắt điểm quá nhạy hoặc quá lì sau khi zoom.
- Các lệnh điều hướng khung nhìn từ ViewModel/Menu không điều khiển được Canvas.

#### 3. Hướng dẫn sửa
Bổ sung cơ chế đồng bộ hai chiều trong `CadCanvasControl.cs`:

1. **Chiều từ Canvas -> InteractionState**: Trong `CadCanvasControl()`, đăng ký handler lắng nghe `ViewportProperty.Changed`:
   ```csharp
   ViewportProperty.Changed.AddClassHandler<CadCanvasControl>((control, e) =>
   {
       if (control.InteractionState is { } state && e.NewValue is Viewport newVp && !state.Viewport.Equals(newVp))
       {
           state.Viewport = newVp;
       }
   });
   ```

2. **Chiều từ InteractionState -> Canvas**: Trong `OnInteractionStateChanged`:
   ```csharp
   private void OnInteractionStateChanged(AvaloniaPropertyChangedEventArgs e)
   {
       if (e.OldValue is InteractionState oldState)
       {
           oldState.Changed -= OnStateChanged;
       }

       if (e.NewValue is InteractionState newState)
       {
           newState.Changed += OnStateChanged;
           if (!Viewport.Equals(newState.Viewport))
           {
               SetCurrentValue(ViewportProperty, newState.Viewport);
           }
       }

       InvalidateVisual();
   }

   private void OnStateChanged()
   {
       if (InteractionState is { } state && !Viewport.Equals(state.Viewport))
       {
           SetCurrentValue(ViewportProperty, state.Viewport);
       }
       InvalidateVisual();
   }
   ```

---

### [M5-OPEN-02] [P2] Bổ sung `Focusable = true` và bắt phím `Escape` để hủy công cụ

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`

#### 1. Vấn đề & Nguyên nhân
- Trong thiết kế CAD, tất cả các công cụ vẽ (`SelectTool`, `WireTool`, `MoveTool`, `PlaceSymbolTool`) đều hỗ trợ phương thức `Cancel(ToolContext context)` để hủy bỏ thao tác đang thực hiện dở dang khi người dùng bấm phím `Escape`.
- Hiện tại `CadCanvasControl` chưa đặt `Focusable = true` trong constructor và chưa override `OnKeyDown`, khiến control không thể nhận sự kiện bàn phím từ người dùng khi đang thao tác chuột trên canvas.

#### 2. Ảnh hưởng thực tế
- Người dùng đang kéo dây nối hoặc kéo di chuyển linh kiện mà muốn hủy bằng phím `Esc` thì thao tác không bị hủy bỏ như kỳ vọng của phần mềm CAD chuẩn.

#### 3. Hướng dẫn sửa
1. Bổ sung sự kiện `CadCancelRequested` trên `CadCanvasControl` để ViewModel hoặc Tool Controller bắt và gọi `tool.Cancel(context)`:
   ```csharp
   public event EventHandler? CadCancelRequested;
   ```
2. Trong Constructor của `CadCanvasControl`:
   ```csharp
   public CadCanvasControl()
   {
       Focusable = true;
   }
   ```
3. Override `OnKeyDown`:
   ```csharp
   protected override void OnKeyDown(KeyEventArgs e)
   {
       base.OnKeyDown(e);
       if (e.Key == Key.Escape)
       {
           CadCancelRequested?.Invoke(this, EventArgs.Empty);
           e.Handled = true;
       }
   }
   ```
4. Khi người dùng click chuột vào Canvas (`OnPointerPressed`), tự động chiếm focus bàn phím:
   ```csharp
   Focus();
   ```

---

### [M5-OPEN-03] [P3] Xóa trạng thái Snap và Hover khi con trỏ chuột rời khỏi Canvas

- **Tệp tin**: `src/Dcad.Canvas.Avalonia/CadCanvasControl.cs`

#### 1. Vấn đề & Nguyên nhân
- Khi người dùng rê chuột ra khỏi ranh giới của Canvas (ví dụ di chuột sang thanh công cụ Ribbon, cây thư mục Project Tree, hoặc chuyển sang cửa sổ khác), sự kiện `OnPointerMoved` ngừng phát tín hiệu.
- Điểm bắt dính cuối cùng (`InteractionState.Snap`) hoặc đối tượng đang rê chuột qua (`InteractionState.Hover`) vẫn được lưu lại trong `InteractionState`.

#### 2. Ảnh hưởng thực tế
- Dấu chỉ báo bắt dính (chấm đỏ, hình vuông) hoặc viền sáng hover bị "đóng băng" trên bản vẽ ngay cả khi người dùng không còn rê chuột trong bản vẽ.

#### 3. Hướng dẫn sửa
Override phương thức `OnPointerExited` trong `CadCanvasControl.cs`:
```csharp
protected override void OnPointerExited(PointerEventArgs e)
{
    base.OnPointerExited(e);
    if (InteractionState is { } state)
    {
        var changed = state.Hover is not null || state.Snap is not null;
        state.Hover = null;
        state.Snap = null;
        if (changed)
        {
            InvalidateVisual();
        }
    }
}
```

---

## Ghi chú triển khai thực tế

Cả 3 đề xuất đều hợp lý và đã được áp dụng, với vài điều chỉnh nhỏ so với mã mẫu trong tài liệu:

- **M5-OPEN-01**: dùng tên `OnViewportChanged`/`OnInteractionStateUpdated` (thay vì `OnStateChanged` như đề
  xuất) để tránh trùng với handler `InvalidateVisual` đã đăng ký sẵn trước đó; chiều `ViewportProperty ->
  InteractionState` đăng ký qua `ViewportProperty.Changed.AddClassHandler` trong static constructor (nhất
  quán với cách `BoundsProperty`/`InteractionStateProperty` đã làm), không phải trong instance constructor
  như văn bản gốc ghi (control chưa có instance constructor nào trước đó).
- **M5-OPEN-02**: giữ đúng thiết kế — control tự `Focus()` khi `OnPointerPressed`, bắt `Key.Escape` trong
  `OnKeyDown` và bắn `CadCancelRequested` (control không giữ tham chiếu `ITool` nên không gọi `Cancel` trực
  tiếp được, đúng như đề xuất).
- **M5-OPEN-03**: áp dụng đúng như đề xuất.

Đã thêm 4 test hồi quy trong `CadCanvasControlTests.cs` (đồng bộ Viewport hai chiều cả hai hướng, phím Esc,
xóa Hover/Snap khi rời Canvas). Build 0 warning, `dotnet format` sạch, 672/672 test pass.

## Kế hoạch thực hiện khuyến nghị

1. **Bước 1**: Áp dụng **M5-OPEN-01** để đảm bảo tính toàn vẹn của Viewport và tỷ lệ Zoom giữa Canvas UI và tầng Logic (`InteractionState`, `SnapEngine`).
2. **Bước 2**: Áp dụng **M5-OPEN-02** để hoàn thiện trải nghiệm phím `Escape` cho người dùng.
3. **Bước 3**: Áp dụng **M5-OPEN-03** để làm sạch giao diện khi rời chuột.
4. **Bước 4**: Bổ sung unit test trong `CadCanvasControlTests.cs` kiểm tra việc đồng bộ Viewport và sự kiện hủy phím Escape.
5. **Bước 5**: Chạy toàn bộ test suite (`.dotnet/dotnet test --solution dcad.slnx`).

