# Kế hoạch khắc phục và hoàn thiện Command Registry & Command Line Flow (M5-T4)

> **Mục tiêu tài liệu**: Tài liệu tổng hợp các phát hiện sau khi review mã nguồn task **M5-T4** (commit `5282fad`: Command registry, aliases, command line and prompt flow). Nêu rõ các hạn chế về cơ chế truyền tham số trực tiếp (`ZOOM E`, `W 100,50`), luồng phím Enter rỗng (nhận mặc định/kết thúc lệnh/lặp lại lệnh cũ), cuộn lịch sử tự động, điều hướng lịch sử phím Up/Down và chuẩn hoá phím Space theo quy ước CAD.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật để chuẩn bị bàn giao cho agent, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần sửa (Checklist M5-T4)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M5-T4-01** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/CommandLineViewModel.cs`<br>`src/Dcad.App/Commands/CommandRegistry.cs` | Không hỗ trợ gõ tham số trực tiếp (ví dụ `Z E`, `M 10,20`); `TryResolve` coi cả chuỗi là tên lệnh dẫn đến `Unknown command` | [x] |
| **M5-T4-02** | **P1 (Nghiêm trọng)** | `src/Dcad.App/ViewModels/CommandLineViewModel.cs` | Bỏ qua chuỗi rỗng (`if (text.Length == 0) return`), khiến không thể nhấn Enter để kết thúc lệnh vẽ dây/nhận giá trị mặc định, hoặc lặp lại lệnh trước | [x] |
| **M5-T4-03** | **P1 (Nghiêm trọng)** | `src/Dcad.App/Views/CommandPaneView.axaml`<br>`src/Dcad.App/Views/CommandPaneView.axaml.cs` | `ListBox` hiển thị lịch sử không tự động cuộn xuống dưới cùng (Auto-Scroll to Bottom) khi có prompt hoặc thông báo mới | [x] |
| **M5-T4-04** | **P2 (Vừa)** | `src/Dcad.App/ViewModels/CommandLineViewModel.cs`<br>`src/Dcad.App/Views/CommandPaneView.axaml` | Chưa hỗ trợ duyệt lịch sử các lệnh đã gõ bằng phím Mũi tên Lên/Xuống (Command History Up/Down Arrow) | [x] |
| **M5-T4-05** | **P2 (Vừa)** | `src/Dcad.App/Views/CommandPaneView.axaml` | Chưa hỗ trợ phím Spacebar để thực thi lệnh (chuẩn Space-as-Enter của AutoCAD/CAD) | [ ] (từ chối — xem ghi chú) |
| **M5-T4-06** | **P3 (Thấp)** | `src/Dcad.App/Commands/CommandRegistry.cs` | `Register` ghi đè âm thầm khi trùng Alias/Tên lệnh giữa các module hoặc plugin, thiếu kiểm tra xung đột | [x] |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M5-T4-01] [P1] Không hỗ trợ gõ tham số trực tiếp sau tên lệnh (Ví dụ `Z E`, `M 10,20`)

- **Tệp tin**: 
  - `src/Dcad.App/ViewModels/CommandLineViewModel.cs` (Dòng 50–67, 84–98)
  - `src/Dcad.App/Commands/CommandRegistry.cs` (Dòng 31–33)
- **Vị trí**: Hàm `Submit()` và `Invoke(string nameOrAlias)`

#### 1. Vấn đề & Nguyên nhân
```csharp
// CommandLineViewModel.cs
[RelayCommand]
private void Submit()
{
    var text = InputText.Trim();
    InputText = string.Empty;
    ...
    Invoke(text);
}

public void Invoke(string nameOrAlias)
{
    Echo(nameOrAlias);
    if (!_registry.TryResolve(nameOrAlias, out var descriptor) || descriptor is null)
    {
        Echo($"Unknown command: {nameOrAlias}");
        return;
    }
    ...
}
```
```csharp
// CommandRegistry.cs
public bool TryResolve(string input, out CommandDescriptor? descriptor) =>
    _byKey.TryGetValue(input.Trim(), out descriptor);
```
- Khi kỹ sư CAD gõ nhanh lệnh kèm tham số như `Z E` (Zoom Extents), `ZOOM A` (Zoom All), hoặc `L 100,50` (Label tại toạ độ):
  - Chuỗi `"Z E"` được chuyển nguyên vẹn vào `_registry.TryResolve("Z E", out ...)`.
  - Hàm `TryResolve` tìm khóa `"Z E"` trong bảng từ điển `_byKey`. Kết quả: không tìm thấy và in ra lỗi: `Unknown command: Z E`.
- Trong mọi phần mềm CAD tiêu chuẩn (AutoCAD, MicroStation, KiCad CLI), dòng lệnh luôn tách token đầu tiên làm tên lệnh/alias, và các token còn lại phía sau làm tham số khởi đầu (`initial arguments`).

#### 2. Ảnh hưởng thực tế
- Người dùng không thể thực hiện các thao tác gõ tắt phổ biến nhất của CAD như `Z E` hoặc gõ nhanh toạ độ ngay khi kích hoạt lệnh. Người dùng buộc phải gõ `Z` -> Enter -> chờ prompt -> gõ `E` -> Enter, làm tăng gấp đôi số thao tác.

#### 3. Hướng dẫn sửa
1. Trong `CommandLineViewModel.Submit()` hoặc `Invoke()`:
   - Tách chuỗi nhập thành `commandToken` (phần trước khoảng trắng đầu tiên) và `args` (phần sau khoảng trắng đầu tiên).
   - Resolve `commandToken` trong `CommandRegistry`.
   - Khởi tạo session: `var prompt = session.Start();`.
   - Nếu `prompt != null` (session đang chờ input) và có `args` không rỗng: lập tức chuyển `args` vào `session.HandleInput(args)`.
2. Bổ sung Unit Test xác thực:
   - Gõ `"TW 0,0"` vào CommandLineViewModel sẽ kích hoạt lệnh `TW` và tự động nạp `"0,0"` vào bước đầu tiên.

---

### [M5-T4-02] [P1] Bỏ qua chuỗi rỗng (`Enter`), chặn kết thúc lệnh và lặp lại lệnh trước

- **Tệp tin**: `src/Dcad.App/ViewModels/CommandLineViewModel.cs` (Dòng 50–67)
- **Vị trí**: Hàm `Submit()`

#### 1. Vấn đề & Nguyên nhân
```csharp
[RelayCommand]
private void Submit()
{
    var text = InputText.Trim();
    InputText = string.Empty;
    if (text.Length == 0)
    {
        return; // <-- BỊ RETURN SỚM NGAY LẬP TỨC
    }

    if (_activeSession is { } session)
    {
        Echo(text);
        Continue(session, text);
        return;
    }

    Invoke(text);
}
```
Đoạn code trên gây ra **hai lỗi nghiêm trọng** trái ngược với nguyên lý hoạt động của CAD:

1. **Lỗi A - Không thể kết thúc lệnh nhiều bước hoặc nhận giá trị mặc định**:
   - Khi một lệnh vẽ tương tác đang chạy (ví dụ lệnh `WIRE`: "Pick next point or [Enter to finish]"), người dùng gõ Enter (chuỗi rỗng) để hoàn thành đoạn dây.
   - Nhưng vì `if (text.Length == 0) return;` nằm ở đầu hàm, khi `InputText` rỗng, hàm thoát ngay mà không gửi `""` vào `session.HandleInput("")`. Người dùng hoàn toàn bị kẹt, không thể nhấn Enter để kết thúc lệnh vẽ!
2. **Lỗi B - Mất tính năng lặp lại lệnh trước (AutoCAD Repeat Last Command)**:
   - Khi không có session nào đang chạy (`_activeSession == null`), chuẩn hành vi CAD quy định khi bấm Enter trên dòng lệnh trống, hệ thống sẽ tự động gọi lại lệnh vừa thực hiện gần nhất (`_lastExecutedCommand`).
   - Hiện tại, bấm Enter khi ô lệnh trống không có phản hồi nào.

#### 2. Ảnh hưởng thực tế
- Khi sang Milestone M5-T6/T7 (vẽ Schematic, Wire, Route), các session lệnh không thể dùng phím Enter để xác nhận giá trị mặc định hoặc kết thúc chuỗi điểm.
- Giảm tốc độ thao tác của kỹ sư khi phải gõ lại tên lệnh nhiều lần thay vì chỉ cần ấn phím cách hoặc Enter.

#### 3. Hướng dẫn sửa
```csharp
[RelayCommand]
private void Submit()
{
    var text = InputText.Trim();
    InputText = string.Empty;

    // Nếu đang trong session tương tác: chuỗi rỗng vẫn là một input hợp lệ (Enter để chốt mặc định / kết thúc)
    if (_activeSession is { } session)
    {
        Echo(text);
        Continue(session, text);
        return;
    }

    // Nếu không có session và chuỗi rỗng: lặp lại lệnh trước đó nếu có
    if (text.Length == 0)
    {
        if (_lastExecutedCommand is not null)
        {
            Invoke(_lastExecutedCommand);
        }
        return;
    }

    _lastExecutedCommand = text;
    Invoke(text);
}
```

---

### [M5-T4-03] [P1] `ListBox` không tự động cuộn xuống dưới cùng (Auto-Scroll to Bottom)

- **Tệp tin**: 
  - `src/Dcad.App/Views/CommandPaneView.axaml` (Dòng 16)
  - `src/Dcad.App/Views/CommandPaneView.axaml.cs`
- **Vị trí**: Giao diện `CommandPaneView`

#### 1. Vấn đề & Nguyên nhân
```xml
<ListBox ItemsSource="{Binding History}" />
```
- Trong Avalonia, khi `History` (kiểu `ObservableCollection<string>`) thêm các phần tử mới bằng `History.Add(text)`, `ListBox` không tự động cuộn xuống mục mới nhất.
- Khi người dùng gõ nhiều lệnh hoặc khi lệnh xuất hiện nhiều thông báo, các dòng mới được thêm vào cuối danh sách nhưng bị khuất ở phía dưới đáy.

#### 2. Ảnh hưởng thực tế
- Người dùng chỉ nhìn thấy vài dòng đầu tiên. Các phản hồi quan trọng như prompt `"Pick start pin:"`, `"Cancelled."`, `"Unknown command"` bị ẩn khỏi tầm nhìn trừ khi người dùng dùng chuột cuộn thủ công xuống dưới.

#### 3. Hướng dẫn sửa
- Đặt tên cho `ListBox` trong `CommandPaneView.axaml`: `<ListBox x:Name="HistoryList" ItemsSource="{Binding History}" />`.
- Trong `CommandPaneView.axaml.cs`: Lắng nghe sự kiện thay đổi dữ liệu của `History` hoặc lắng nghe khi `DataContext` được gán:
```csharp
protected override void OnDataContextChanged(EventArgs e)
{
    base.OnDataContextChanged(e);
    if (DataContext is CommandLineViewModel vm)
    {
        vm.History.CollectionChanged += (s, args) =>
        {
            if (vm.History.Count > 0)
            {
                HistoryList.ScrollIntoView(vm.History[^1]);
            }
        };
    }
}
```

---

### [M5-T4-04] [P2] Chưa hỗ trợ duyệt lịch sử lệnh bằng phím Mũi tên Lên/Xuống

- **Tệp tin**: 
  - `src/Dcad.App/ViewModels/CommandLineViewModel.cs`
  - `src/Dcad.App/Views/CommandPaneView.axaml`
- **Vị trí**: Quản lý lịch sử nhập lệnh

#### 1. Vấn đề & Nguyên nhân
- Kỹ sư CAD thường xuyên sử dụng phím **Up Arrow** và **Down Arrow** tại ô gõ lệnh để gọi lại các câu lệnh trước đó đã nhập (tương tự như Terminal / PowerShell / AutoCAD Command Window).
- Hiện tại, `CommandLineViewModel` chỉ có `History: ObservableCollection<string>` dùng để hiển thị text log hỗn hợp (vừa log output vừa echo), không có bộ đệm lưu riêng danh sách các chuỗi lệnh người dùng đã nhập (`_commandHistory: List<string>`) và biến chỉ mục (`_historyIndex`).

#### 2. Hướng dẫn sửa
1. Bổ sung danh sách `List<string> _submittedHistory` trong `CommandLineViewModel`.
2. Tạo hai phương thức/lệnh:
   - `NavigateHistoryPrevious()` (Up Arrow): Lùi chỉ mục và gán `InputText` bằng câu lệnh trước đó.
   - `NavigateHistoryNext()` (Down Arrow): Tiến chỉ mục hoặc xóa trống nếu ở lệnh mới nhất.
3. Gắn `KeyBinding` trong `CommandPaneView.axaml` hoặc bắt sự kiện `KeyDown` của `TextBox`.

---

### [M5-T4-05] [P2] Phím Spacebar chưa hỗ trợ thực thi lệnh (Chuẩn Space-as-Enter)

- **Tệp tin**: `src/Dcad.App/Views/CommandPaneView.axaml` (Dòng 6–9)
- **Vị trí**: `UserControl.KeyBindings`

#### 1. Vấn đề & Nguyên nhân
```xml
<UserControl.KeyBindings>
  <KeyBinding Gesture="Enter" Command="{Binding SubmitCommand}" />
  <KeyBinding Gesture="Escape" Command="{Binding CancelCommand}" />
</UserControl.KeyBindings>
```
- Khi vẽ bản vẽ CAD, kỹ sư thường đặt tay phải lên chuột và tay trái trên bàn phím, ngón tay cái đặt tại phím Space (Phím cách).
- Khi gõ `W` và ấn `Space`, lệnh `WIRE` cần được kích hoạt ngay lập tức mà không cần phải vươn tay bấm phím `Enter`.
- Hiện tại chỉ có `Enter` được bind vào `SubmitCommand`. Khi gõ `Space`, ký tự khoảng trắng được chèn vào `TextBox`.

#### 2. Hướng dẫn sửa
- Trong `CommandPaneView.axaml.cs` hoặc thông qua behavior của `TextBox`:
  - Khi ô nhập lệnh đang ở trạng thái nhận lệnh (không phải đang nhập chuỗi text tự do của lệnh TEXT/LABEL): nếu người dùng nhấn phím `Space`, chuyển tiếp thao tác thành `SubmitCommand.Execute(null)`.

---

### [M5-T4-06] [P3] `CommandRegistry.Register` ghi đè âm thầm khi trùng Alias/Tên lệnh

- **Tệp tin**: `src/Dcad.App/Commands/CommandRegistry.cs` (Dòng 20–29)
- **Vị trí**: Hàm `Register(CommandDescriptor descriptor)`

#### 1. Vấn đề & Nguyên nhân
```csharp
public void Register(CommandDescriptor descriptor)
{
    ArgumentNullException.ThrowIfNull(descriptor);
    _commands.Add(descriptor);
    _byKey[descriptor.Name] = descriptor;
    foreach (var alias in descriptor.Aliases)
    {
        _byKey[alias] = descriptor;
    }
}
```
- Nếu hai module khác nhau hoặc một plugin ngoài vô tình đăng ký trùng alias (ví dụ cả hai cùng đăng ký alias `"L"` hoặc `"M"`):
  - Phép gán `_byKey[alias] = descriptor;` sẽ âm thầm đè lên descriptor cũ mà không phát sinh bất kỳ cảnh báo, exception hay log thông báo nào.
  - Tuy nhiên danh sách `_commands` vẫn chứa cả hai descriptor, dẫn đến sự không nhất quán giữa `Commands` và `TryResolve`.

#### 2. Hướng dẫn sửa
- Kiểm tra xem tên hoặc alias đã tồn tại trong `_byKey` hay chưa.
- Nếu bị trùng, có thể đưa ra cảnh báo (log warning) hoặc ném `InvalidOperationException($"Alias or command '{alias}' is already registered by '{existing.Name}'.")` tùy theo chế độ nghiêm ngặt trong môi trường phát triển/kiểm thử.

---

## Ghi chú triển khai thực tế

- **M5-T4-01**: áp dụng — tách token đầu tiên làm tên/alias lệnh, phần còn lại forward thẳng vào
  `session.HandleInput(...)` ngay khi `Start()` trả về prompt (không cần vòng lặp thứ hai qua command
  line). Chưa có lệnh thật nào (WIRE/MOVE/ZOOM hiện là "Pending" stub) dùng cơ chế này, nên test dùng
  một `ICommandSession` dựng riêng để xác thực state machine, độc lập với việc lệnh thật đã triển khai
  hay chưa.
- **M5-T4-02**: áp dụng đúng như đề xuất — kiểm tra `_activeSession` **trước** nhánh chuỗi rỗng, để
  Enter rỗng trong lúc có prompt vẫn được forward làm input hợp lệ; thêm `_lastSubmittedCommand` để
  Enter rỗng khi không có session nào sẽ lặp lại lệnh gõ gần nhất.
- **M5-T4-03**: áp dụng bằng `OnDataContextChanged` + lắng nghe `History.CollectionChanged`, gọi
  `ListBox.ScrollIntoView` trên dòng mới nhất — như đề xuất, đặt ở code-behind (View) để
  `CommandLineViewModel` không phải biết gì về `ListBox`/UI framework.
- **M5-T4-04**: áp dụng — thêm `_submittedHistory`/`_historyIndex` và hai lệnh
  `HistoryPreviousCommand`/`HistoryNextCommand`, gắn phím Up/Down trong `CommandPaneView.axaml`.
- **M5-T4-05**: **từ chối**. Đề xuất tự nhận là chỉ nên áp dụng "khi ô nhập lệnh không ở trạng thái
  nhận chuỗi tự do của lệnh TEXT/LABEL" — nhưng `ICommandSession` hiện tại không có cách nào để một
  session khai báo "tôi đang nhận text tự do, đừng submit khi gặp Space". Nếu bind Space → Submit toàn
  cục ngay bây giờ, sau này khi TEXT/LABEL được triển khai thật (không còn là stub), người dùng sẽ
  không thể gõ được một cụm từ có khoảng trắng — một lỗi hồi quy do chính thay đổi này gây ra, mà
  không có cách tắt. `docs/07-ui-ux.md` cũng không đề cập Space thay Enter ở đâu cả. Khi nào
  `ICommandSession` có thêm cờ kiểu `AcceptsFreeText` thì có thể làm lại việc này an toàn hơn.
- **M5-T4-06**: áp dụng — `Register` kiểm tra toàn bộ tên/alias trước khi ghi bất kỳ gì vào
  `_byKey`/`_commands` (atomic, không có trạng thái nửa vời nếu bị từ chối), ném
  `InvalidOperationException` nêu rõ lệnh nào đã chiếm alias đó.

Đã thêm test cho cả 5 mục được áp dụng (gõ tham số trực tiếp, Enter rỗng cả hai trường hợp, Up/Down
duyệt lịch sử, phát hiện xung đột alias — kể cả trường hợp đăng ký bị từ chối không để lại trạng thái
nửa vời). Build 0 warning, `dotnet format` sạch, 717/717 test pass.

## Kế hoạch kiểm thử (Test Plan) sau khi chỉnh sửa

1. **Test Direct Arguments**:
   - Nhập `"TW 0,0"` -> Kiểm tra prompt chuyển ngay sang bước 2 (`"Pick end pin:"`).
2. **Test Empty Enter**:
   - Khi không có session: gõ `"TW"`, sau đó gõ Enter rỗng -> Kiểm tra lệnh `TW` được lặp lại.
   - Khi đang trong session: gõ Enter rỗng -> Xác nhận `session.HandleInput("")` được gọi với chuỗi rỗng để chốt giá trị mặc định / kết thúc.
3. **Test History Auto-scroll**:
   - Thêm 20 dòng log liên tục -> Xác nhận item hiển thị tại đáy `ListBox` luôn là dòng thứ 20.
4. **Test Up/Down History**:
   - Gõ lần lượt `"WIRE"`, `"ZOOM"`, `"MOVE"`. Nhấn Up Arrow lần 1 -> hiện `"MOVE"`, lần 2 -> hiện `"ZOOM"`.
5. **Test Alias Collision**:
   - Đăng ký 2 descriptor có chung alias `"W"` -> Kiểm tra hệ thống phát hiện và báo lỗi xung đột rõ ràng.

