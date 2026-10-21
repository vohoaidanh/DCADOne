# Kế hoạch khắc phục và hoàn thiện Shell & Dock Layout (M5-T2)

> **Mục tiêu tài liệu**: Tài liệu tổng hợp các phát hiện sau khi review mã nguồn task **M5-T2** (commit `0ca6e27`: Shell, Dock layout, trạng thái status bar, cài đặt giao diện và đa ngôn ngữ). Nêu rõ các vấn đề về đồng bộ trạng thái đóng panel, lưu trữ bố cục dock, an toàn ghi tệp I/O và văn hóa số học CAD.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật để chuẩn bị bàn giao cho agent, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần sửa (Checklist M5-T2)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-T2-01** | **P1 (Nghiêm trọng)** | `src/Dcad.App/Docking/DcadDockFactory.cs` & `MainWindowViewModel.cs` | Mất đồng bộ trạng thái khi người dùng đóng Panel bằng nút 'X' trên thanh tiêu đề | [x] |
| **M5-T2-02** | **P2 (Vừa)** | `src/Dcad.App/Settings/AppSettings.cs` & `DcadDockFactory.cs` | Chưa lưu trữ cấu hình bố cục Dock thực tế (vị trí, tỷ lệ kéo dãn của panel) | [ ] (từ chối — xem ghi chú) |
| **M5-T2-03** | **P2 (Vừa)** | `src/Dcad.App/Settings/AppSettingsStore.cs` | Ghi tệp cài đặt đồng bộ trên UI Thread và thiếu cơ chế ghi an toàn (Atomic Write) | [x] (chỉ phần Atomic Write — xem ghi chú) |
| **M5-T2-04** | **P2 (Vừa)** | `src/Dcad.App/App.axaml.cs` | Chưa cố định văn hóa số học kỹ thuật (`CultureInfo.InvariantCulture`) | [x] |
| **M5-T2-05** | **P3 (Thấp)** | `src/Dcad.App/Views/MainWindow.axaml` | Thiếu phím tắt tiêu chuẩn CAD cho các nút Status Bar (F7, F8, F9) | [x] (dùng F7/F8/**F3**, không dùng F9 — xem ghi chú) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-T2-01] [P1] Mất đồng bộ trạng thái khi người dùng đóng Panel bằng nút 'X'

- **Tệp tin**:
  - `src/Dcad.App/Docking/DcadDockFactory.cs`
  - `src/Dcad.App/ViewModels/MainWindowViewModel.cs` (Dòng 144–159)

#### 1. Vấn đề & Nguyên nhân
- Trên giao diện `MainWindow`, người dùng có thể ẩn/hiện panel qua Menu: *View -> Panels -> [Project / Properties / Messages / Command]*. Menu này liên kết hai chiều với các thuộc tính `IsProjectPaneVisible`, `IsPropertiesPaneVisible`, v.v.
- Tuy nhiên, khi người dùng bấm vào **nút 'X' (Close/Hide)** trực tiếp trên thanh tiêu đề của Dockable trong giao diện Dock.Avalonia:
  - Khung dock sẽ tự động ẩn panel đó đi.
  - Nhưng `MainWindowViewModel` **hoàn toàn không nhận được thông báo nào**.
  - Các thuộc tính `IsProjectPaneVisible` vẫn giữ nguyên giá trị `true`. Menu View vẫn hiển thị dấu tích checked.
  - Khi người dùng thay đổi một cài đặt khác (ví dụ bật Grid/Snap), hàm `SaveSettings()` sẽ ghi đè giá trị `ShowProjectPane = true` vào file settings dù panel đã bị người dùng đóng.

#### 2. Ảnh hưởng thực tế
- Giao diện bị lệch pha trạng thái (out-of-sync): panel đã tắt nhưng menu vẫn báo đang mở, và lần khởi động sau panel vẫn hiện lại như cũ.

#### 3. Hướng dẫn sửa
Đăng ký lắng nghe sự kiện từ `Dock.Model`:
1. Trong `DcadDockFactory`, ghi đè các callback vòng đời của dockable hoặc cung cấp sự kiện `DockableClosed`:
   ```csharp
   public event Action<string, bool>? PaneVisibilityChanged;
   ```
2. Khi Dock.Avalonia ẩn hoặc hiện một dockable (ví dụ trong `CloseDockable` hoặc lắng nghe sự kiện trên layout), gọi `PaneVisibilityChanged?.Invoke(paneId, false)`.
3. Trong `MainWindowViewModel`, đăng ký lắng nghe sự kiện này từ `_factory` để cập nhật lại các cờ `Is...PaneVisible` mà không kích hoạt lặp vòng lặp `SetPaneVisible`:
   ```csharp
   _factory.PaneVisibilityChanged += (id, visible) =>
   {
       switch (id)
       {
           case "ProjectPane": SetProperty(ref _isProjectPaneVisible, visible, nameof(IsProjectPaneVisible)); break;
           case "PropertiesPane": SetProperty(ref _isPropertiesPaneVisible, visible, nameof(IsPropertiesPaneVisible)); break;
           case "MessagesPane": SetProperty(ref _isMessagesPaneVisible, visible, nameof(IsMessagesPaneVisible)); break;
           case "CommandPane": SetProperty(ref _isCommandPaneVisible, visible, nameof(IsCommandPaneVisible)); break;
       }
       SaveSettings();
   };
   ```

---

### [M5-T2-02] [P2] Chưa lưu trữ cấu hình bố cục Dock thực tế (Full Layout Persistence)

- **Tệp tin**:
  - `src/Dcad.App/Settings/AppSettings.cs`
  - `src/Dcad.App/Docking/DcadDockFactory.cs`
  - `src/Dcad.App/Settings/AppSettingsStore.cs`

#### 1. Vấn đề & Nguyên nhân
- Kế hoạch triển khai [docs/10-implementation-plan.md](file:///d:/PROJECT/dcad/docs/10-implementation-plan.md#L114) ghi rõ:
  > *"Dock layout: project tree, document tabs, properties, command line, messages; status bar toggles; light/dark; en/vi resources; **layout persistence**"*
- Hiện tại, app chỉ lưu 4 cờ boolean bật/tắt hiển thị của 4 panel.
- Nếu người dùng kéo splitter thay đổi độ rộng panel Project từ 20% thành 35%, hoặc kéo panel Messages sang góc phải, hoặc tách một tài liệu thành cửa sổ nổi (floating window): khi tắt app và mở lại, hàm `CreateLayout()` luôn tái tạo bố cục cứng với tỷ lệ ban đầu:
  ```csharp
  // Luôn luôn hardcoded tỷ lệ 0.2 và 0.5
  ToolPane("ProjectPane", ..., 0.2)
  ToolPane("PropertiesPane", ..., 0.2)
  ToolPane("CommandPane", ..., 0.5)
  ```

#### 2. Ảnh hưởng thực tế
- Người dùng mất công tùy biến không gian làm việc (workspace layout) nhưng mỗi lần mở app lại bị reset về mặc định.

#### 3. Hướng dẫn sửa
- Sử dụng bộ tuần tự hóa bố cục có sẵn của thư viện Dock.Avalonia (`DockSerializer`):
  1. Khi tắt app (hoặc lưu settings): gọi serializer xuất `Layout` ra chuỗi JSON hoặc file `layout.json` trong thư mục `%APPDATA%/dcad/`.
  2. Khi khởi động app: kiểm tra nếu tồn tại file `layout.json`, nạp layout từ file thay vì gọi `CreateLayout()`. Nếu file lỗi hoặc không tồn tại thì mới fallback về `CreateLayout()` mặc định.

---

### [M5-T2-03] [P2] Ghi tệp cài đặt đồng bộ trên UI Thread & Thiếu Atomic Write

- **Tệp tin**: `src/Dcad.App/Settings/AppSettingsStore.cs` (Dòng 45–55)

#### 1. Vấn đề & Nguyên nhân
```csharp
public void Save(AppSettings settings)
{
    ArgumentNullException.ThrowIfNull(settings);
    var directory = Path.GetDirectoryName(FilePath);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }

    File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
}
```
- Lệnh `File.WriteAllText(FilePath, ...)` được gọi đồng bộ trên UI Thread mỗi khi người dùng click vào bất kỳ nút nào trên status bar hoặc menu view (`OnIsGridEnabledChanged`, `OnIsSnapEnabledChanged`, `OnThemeChanged`, v.v.).
- Lệnh này sẽ làm rỗng file trước khi ghi nội dung mới. Nếu xảy ra sự cố đột ngột (mất nguồn, crash app giữa chừng), file `settings.json` sẽ bị trống rỗng hoặc lỗi cú pháp JSON.

#### 2. Hướng dẫn sửa
1. Áp dụng cơ chế ghi an toàn (Safe Atomic Write) tương tự như chuẩn `ProjectStorage` (ADR 0004):
   - Ghi ra tệp tạm thời `FilePath + ".tmp"`.
   - Dùng `File.Move(tempFile, FilePath, overwrite: true)` để hoán đổi tệp nguyên tử trong một lệnh của hệ điều hành.
2. Thêm cơ chế ghi nền hoặc debounce nhẹ (tránh gọi I/O ổ đĩa 3 lần liên tiếp nếu người dùng click liên tục các nút Grid, Snap, Ortho).

---

### [M5-T2-04] [P2] Chưa cố định văn hóa số học kỹ thuật (`CultureInfo.InvariantCulture`)

- **Tệp tin**: `src/Dcad.App/App.axaml.cs` (Dòng 33–45)

#### 1. Vấn đề & Nguyên nhân
Trong `ApplyStartupCulture()`:
```csharp
var culture = CultureInfo.GetCultureInfo(settings.Language);
CultureInfo.CurrentUICulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;
```
- Code chỉ mới gán `CurrentUICulture` (phục vụ lấy chuỗi dịch từ `Strings.resx`).
- Thuộc tính `CultureInfo.CurrentCulture` (quy định định dạng số, ngày tháng, dấu phân cách thập phân) vẫn phụ thuộc hoàn toàn vào vùng miền (Region) của hệ điều hành máy người dùng.
- Nếu người dùng chạy máy tính cài đặt vùng Việt Nam hoặc châu Âu (Đức, Pháp), dấu phân cách thập phân của hệ điều hành là dấu phẩy `,` thay vì dấu chấm `.`.

#### 2. Ảnh hưởng thực tế
- Khi người dùng nhập lệnh trên dòng lệnh CAD (ví dụ: `SG 10.5` hoặc nhập tọa độ `50.2, 30.1`), việc phân tích chuỗi số sang `double` có thể bị lỗi cú pháp hoặc hiểu sai giá trị nếu dùng `CurrentCulture` theo hệ điều hành.

#### 3. Hướng dẫn sửa
Cố định văn hóa định dạng số học của toàn bộ luồng ứng dụng về `InvariantCulture`:
```csharp
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
```

---

### [M5-T2-05] [P3] Thiếu phím tắt tiêu chuẩn CAD cho Status Bar Toggles

- **Tệp tin**: `src/Dcad.App/Views/MainWindow.axaml` (Dòng 41–43)

#### 1. Vấn đề & Nguyên nhân
Các nút `GRID`, `SNAP`, `ORTHO` là các công cụ bật/tắt cốt lõi của kỹ sư khi vẽ CAD. Theo tiêu chuẩn công nghiệp (AutoCAD, DraftSight, v.v.):
- `F7`: Bật / tắt Lưới tọa độ (Grid)
- `F9`: Bật / tắt Bắt điểm (Snap)
- `F8`: Bật / tắt Khóa phương vuông góc (Ortho)
Hiện tại trên giao diện mới chỉ có ToggleButton trên thanh Status Bar, chưa có phím tắt điều khiển.

#### 2. Hướng dẫn sửa
Khai báo KeyBindings trong `MainWindow.axaml`:
```xaml
<Window.KeyBindings>
  <KeyBinding Gesture="F7" Command="{Binding ToggleGridCommand}" />
  <KeyBinding Gesture="F9" Command="{Binding ToggleSnapCommand}" />
  <KeyBinding Gesture="F8" Command="{Binding ToggleOrthoCommand}" />
</Window.KeyBindings>
```
Đồng thời hiển thị gợi ý phím tắt trên nút: `GRID (F7)`, `SNAP (F9)`, `ORTHO (F8)`.

---

## Ghi chú triển khai thực tế

- **M5-T2-01**: áp dụng, nhưng **không** theo đúng cách đề xuất (tự thêm `event Action<string,bool>?
  PaneVisibilityChanged` trên `DcadDockFactory`). Dock.Model đã có sẵn 3 event chính thức trên
  `IFactory`/`FactoryBase`: `DockableHidden`, `DockableClosed`, `DockableRestored` (xác minh qua
  reflection trên `Dock.Model.dll`). `MainWindowViewModel` đăng ký cả ba, cập nhật lại
  `Is...PaneVisible` tương ứng, có cờ `_syncingFromDock` để tránh gọi lại `Hide/RestoreDockable` một
  cách thừa khi đang đồng bộ ngược từ Dock. Không chắc 100% nút 'X' trên tab của `Tool` gọi
  `HideDockable` hay `CloseDockable` trong bản UI thực tế của Dock.Avalonia.Themes.Fluent — nên lắng
  nghe cả hai để an toàn hơn.
- **M5-T2-02**: **từ chối**. Yêu cầu đúng (plan có ghi "layout persistence"), nhưng để làm đầy đủ cần
  thêm package `Dock.Serializer.*` (chưa có trong nuget cache offline hiện tại, cần mạng để restore)
  và phải thiết kế lại cách phục hồi `Content` của từng `Tool`/`Document` sau khi deserialize (hiện
  `Content` là `Func<IServiceProvider, object>` tạo trực tiếp trong `DcadDockFactory`, không serialize
  được qua JSON). Đây là một hạng mục kỹ thuật độc lập, không phù hợp làm "sửa nhanh" trong lượt review
  này — để lại cho một task riêng khi cần.
- **M5-T2-03**: chỉ áp dụng phần ghi tệp tạm + `File.Move(overwrite:true)` (cùng mẫu với
  `Dcad.IO.Project.ProjectStorage`, ADR 0004). **Không** áp dụng phần "ghi nền/debounce" — `settings.json`
  rất nhỏ, ghi không thường xuyên (chỉ khi người dùng bấm nút), ghi đồng bộ trên UI thread không gây
  cảm giác giật hình; thêm cơ chế async/debounce ở đây là over-engineering so với lợi ích thực tế.
- **M5-T2-04**: áp dụng đúng như đề xuất, đặt `CultureInfo.DefaultThreadCurrentCulture`/`CurrentCulture`
  = `InvariantCulture` trong `App.axaml.cs`, tách biệt với `CurrentUICulture` (vẫn theo ngôn ngữ người
  dùng chọn) — không ảnh hưởng tới việc tra chuỗi dịch trong `Strings.resx`.
- **M5-T2-05**: áp dụng nhưng **sửa lại phím tắt** theo đúng tài liệu UI/UX hiện có của dự án
  (`docs/07-ui-ux.md` mục 5: *"F3 object snap, F8 ortho, F7 grid"*) thay vì theo đề xuất (F7/F8/F9 theo
  chuẩn AutoCAD). Dùng **F7 = Grid, F8 = Ortho, F3 = Snap**; thêm `ToolTip` hiển thị phím tắt trên mỗi
  nút Status Bar thay vì nhúng vào chuỗi `.resx` (tên phím không cần dịch).

Đã thêm 4 test hồi quy (`MainWindowViewModelTests`: mô phỏng đóng/mở panel qua `pane.Factory!.HideDockable(pane)`
trực tiếp — đúng cách dock UI sẽ gọi — và các lệnh Toggle Grid/Snap/Ortho; `AppSettingsStoreTests`: xác nhận
không còn file `.tmp` sót lại sau khi ghi). Build 0 warning, `dotnet format` sạch, 676/676 test pass.

## Kế hoạch hành động khuyến nghị cho Agent kế tiếp

1. **Bước 1**: Khắc phục lỗi đồng bộ **M5-T2-01** để đảm bảo menu và giao diện Dock không bị lệch pha khi người dùng đóng pane.
2. **Bước 2**: Bổ sung `CultureInfo.InvariantCulture` (**M5-T2-04**) trong `App.axaml.cs` để bảo vệ các phép toán số học.
3. **Bước 3**: Cải thiện độ an toàn lưu trữ (**M5-T2-03**) trong `AppSettingsStore.cs` với cơ chế Atomic Write.
4. **Bước 4**: Bổ sung phím tắt tiêu chuẩn **M5-T2-05** trong `MainWindow.axaml`.
5. **Bước 5**: Nghiên cứu tích hợp lưu trữ vị trí layout của Dock.Avalonia (**M5-T2-02**).
6. **Bước 6**: Chạy lại bộ test suite: `.dotnet/dotnet test tests/Dcad.App.Tests`.

