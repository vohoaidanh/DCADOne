# Danh sách điểm cần tối ưu & cải tiến Task M5-T6: New Device Dialog & Part Picker

> **Mục tiêu tài liệu**: Lưu trữ toàn bộ kết quả Code Review chuyên sâu cho nhiệm vụ **M5-T6** (Commit `234a165`). 
> **Chiến lược xử lý**: Được quy hoạch chuyển sang **Giai đoạn Tối ưu hóa & Hoàn thiện (Optimization / Polish Phase)** sau khi hoàn thành toàn bộ khung tính năng của ứng dụng.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, không sửa mã nguồn trong giai đoạn này).*

---

## 1. Bảng ma trận tổng hợp các điểm cần cải tiến (Checklist M5-T6)

| ID | Mức độ ưu tiên | Thành phần ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **P1-01** | **P1 (Domain Invariant)** | `NewDeviceViewModel.cs`<br>`NewDeviceDialog.axaml` | Cho phép `PinCount = 0` với linh kiện động (Splice, Inline, Generic) $\rightarrow$ Tạo thiết bị rỗng không có chân pin | [ ] Hoãn đến đợt Polish |
| **P1-02** | **P1 (Bug / Localization)** | `NewDeviceViewModel.cs` | Kiểm tra Tag trùng bằng `Ordinal` thay vì `OrdinalIgnoreCase` $\rightarrow$ Lọt lỗi unlocalized tiếng Anh từ Core | [ ] Hoãn đến đợt Polish |
| **P2-01** | **P2 (UX CAD Bàn phím)** | `NewDeviceDialog.axaml.cs`<br>`PartPickerViewModel.cs` | Thiếu điều hướng phím mũi tên Xuống / Enter từ `SearchBox` xuống `DataGrid` kết quả | [ ] Hoãn đến đợt Polish |
| **P2-02** | **P2 (UX Chuột)** | `NewDeviceDialog.axaml` | Thiếu sự kiện nhấp đúp (`DoubleTapped`) trên DataGrid để chọn nhanh linh kiện | [ ] Hoãn đến đợt Polish |
| **P2-03** | **P2 (Logic)** | `DeviceTagSuggester.cs` | So khớp tiền tố Tag bằng `Ordinal` bỏ qua các Tag chữ thường (ví dụ `k1`) | [ ] Hoãn đến đợt Polish |
| **P2-04** | **P2 (Hiệu năng)** | `PartPickerViewModel.cs` | Gọi `Results.Add(choice)` liên tục trên `ObservableCollection` gây bão sự kiện UI khi tìm kiếm | [ ] Hoãn đến đợt Polish |
| **P3-01** | **P3 (Clean Code)** | `PartPickerViewModel.cs` | Gán `SearchText` và `SelectedCategory` kích hoạt hàm lọc `ApplyFilter()` 2 lần liên tiếp | [ ] Hoãn đến đợt Polish |
| **P3-02** | **P3 (Tiện ích Tiếng Việt)** | `PartChoice.cs` | Chưa hỗ trợ tìm kiếm tiếng Việt không dấu (ví dụ: gõ `cau chi` không khớp `Cầu chì`) | [ ] Hoãn đến đợt Polish |
| **P3-03** | **P3 (Nghiệp vụ Ô tô)** | `NewDeviceViewModel.cs`<br>`NewDeviceDialog.axaml` | Thiếu trường chọn thiết bị cha `Parent` (để gán rơ-le / cầu chì vào hộp cầu chì `A1`) | [ ] Hoãn đến đợt Polish |

---

## 2. Chi tiết phân tích kỹ thuật & Hướng dẫn sửa chữa

---

### [P1-01] [P1] Chặn `PinCount = 0` và gán giá trị mặc định hợp lý cho linh kiện động

- **Tệp tin**: 
  - [`src/Dcad.App/ViewModels/NewDeviceViewModel.cs`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/NewDeviceViewModel.cs#L100-L109) (Dòng 102 & 151)
  - [`src/Dcad.App/Views/NewDeviceDialog.axaml`](file:///d:/PROJECT/dcad/src/Dcad.App/Views/NewDeviceDialog.axaml#L24-L25) (Dòng 24)
- **Mã hiện tại**:
  ```csharp
  // NewDeviceViewModel.cs:
  if (PinCount is not { } count || count < 0 || count > MaxPinCount || count != decimal.Truncate(count))
  ...
  PinCount = choice?.Part.Category == PartCategory.Generic ? 2 : 0;
  ```
  ```xml
  <!-- NewDeviceDialog.axaml: -->
  <NumericUpDown Grid.Row="1" Grid.Column="3" Value="{Binding PinCount}" Minimum="0" Maximum="999" ... />
  ```
- **Nguyên nhân & Hậu quả**:
  - `count < 0` cho phép `count == 0`.
  - Nếu linh kiện là `Splice`, `InlineConnector` hoặc `GroundPoint` (không phải `Generic`), `PinCount` mặc định bằng `0`.
  - Tạo thiết bị với `DynamicPinCount = 0` sẽ sinh ra một `Device` không có bất kỳ chân pin nào (`PartPins.Enumerate` trả về rỗng). Symbol trên bản vẽ sẽ là một hình hộp chữ nhật rỗng không thể kết nối bất kỳ sợi dây điện nào.
- **Giải pháp kỹ thuật khi sửa**:
  1. Trong `NewDeviceViewModel.cs`: Đổi điều kiện kiểm tra thành `count < 1`.
  2. Gán giá trị mặc định theo danh mục:
     ```csharp
     PinCount = choice?.Part.Category switch
     {
         PartCategory.Splice or PartCategory.InlineConnector or PartCategory.Generic => 2,
         PartCategory.GroundPoint => 1,
         _ => 2
     };
     ```
  3. Trong `NewDeviceDialog.axaml`: Đổi `Minimum="1"`.
  4. Cập nhật chuỗi thông báo lỗi `NewDevicePinCountInvalid` trong `Strings.resx` thành `"từ 1 đến {0}"`.

---

### [P1-02] [P1] Đồng bộ `OrdinalIgnoreCase` tránh rò rỉ lỗi unlocalized khi trùng Tag

- **Tệp tin**: [`src/Dcad.App/ViewModels/NewDeviceViewModel.cs`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/NewDeviceViewModel.cs#L93-L97) (Dòng 93)
- **Mã hiện tại**:
  ```csharp
  var tag = Tag.Trim();
  if (_store.Current.Devices.Values.Any(d => string.Equals(d.Tag, tag, StringComparison.Ordinal)))
  {
      Error = string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.NewDeviceTagTaken), tag);
      return;
  }
  ```
- **Nguyên nhân & Hậu quả**:
  - `NewDeviceViewModel` dùng `StringComparison.Ordinal` (phân biệt chữ hoa/thường).
  - Tuy nhiên, Core [`DocumentValidator.cs#L98`](file:///d:/PROJECT/dcad/src/Dcad.Core/Validation/DocumentValidator.cs#L98) lại kiểm tra trùng lặp Tag bằng `StringComparer.OrdinalIgnoreCase`.
  - Nếu dự án đã có thiết bị `E1`, người dùng nhập `e1`: hàm so khớp ở dòng 93 trả về `false`, lệnh `AddDevice` được thực thi và bị Core Validator chặn lại.
  - Kết quả: Dòng 124 hiển thị thông báo lỗi nội bộ tiếng Anh không được dịch (`"Device tag 'e1' is a duplicate of device:..."`) thay vì câu thông báo bản địa hóa thân thiện `Strings.NewDeviceTagTaken` (`"Mã thiết bị 'e1' đã được sử dụng"`).
- **Giải pháp kỹ thuật khi sửa**:
  ```csharp
  if (_store.Current.Devices.Values.Any(d => string.Equals(d.Tag, tag, StringComparison.OrdinalIgnoreCase)))
  ```

---

### [P2-01] [P2] Bắt phím điều hướng Down Arrow / Enter chuyển từ `SearchBox` xuống `DataGrid`

- **Tệp tin**: 
  - [`src/Dcad.App/Views/NewDeviceDialog.axaml`](file:///d:/PROJECT/dcad/src/Dcad.App/Views/NewDeviceDialog.axaml#L37-L41)
  - [`src/Dcad.App/Views/NewDeviceDialog.axaml.cs`](file:///d:/PROJECT/dcad/src/Dcad.App/Views/NewDeviceDialog.axaml.cs)
- **Vấn đề**:
  - Khi mở hộp thoại, con trỏ tự động nằm ở `SearchBox`.
  - Gõ từ khóa tìm kiếm (ví dụ `"relay"`): bảng `DataGrid` hiển thị 1 kết quả duy nhất.
  - Ấn `Down Arrow` không thể chuyển focus xuống lưới; ấn `Enter` không thể tạo thiết bị vì `SelectedPart` vẫn bằng `null`. Người dùng bắt buộc phải cầm chuột click vào bảng.
- **Giải pháp kỹ thuật khi sửa**:
  - Bắt sự kiện `KeyDown` trên `SearchBox`:
    ```csharp
    if (e.Key == Key.Down)
    {
        PartsGrid.Focus();
        if (PartsGrid.SelectedIndex < 0 && _viewModel?.Picker.Results.Count > 0)
        {
            PartsGrid.SelectedIndex = 0;
        }
        e.Handled = true;
    }
    ```
  - Trong `PartPickerViewModel.ApplyFilter()`: Nếu `selected == null` và danh sách sau lọc có kết quả, tự động chọn phần tử đầu tiên (`SelectedPart = Results.FirstOrDefault()`).

---

### [P2-02] [P2] Bổ sung sự kiện nhấp đúp (`DoubleTapped`) chọn nhanh trên DataGrid

- **Tệp tin**: [`src/Dcad.App/Views/NewDeviceDialog.axaml`](file:///d:/PROJECT/dcad/src/Dcad.App/Views/NewDeviceDialog.axaml#L46-L60)
- **Vấn đề**:
  - Nhấp đúp chuột vào một dòng trong DataGrid không có phản ứng gì, người dùng phải rê chuột xuống góc dưới để ấn `Create`.
- **Giải pháp kỹ thuật khi sửa**:
  - Gắn `DoubleTapped="OnPartsGridDoubleTapped"` trên `DataGrid`:
    ```csharp
    private void OnPartsGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel is { NeedsPinCount: false } && _viewModel.CreateCommand.CanExecute(null))
        {
            _viewModel.CreateCommand.Execute(null);
        }
        else
        {
            TagBox.Focus();
        }
    }
    ```

---

### [P2-03] [P2] `DeviceTagSuggester` so khớp tiền tố không phân biệt chữ hoa/thường

- **Tệp tin**: [`src/Dcad.App/Devices/DeviceTagSuggester.cs#L41-L42`](file:///d:/PROJECT/dcad/src/Dcad.App/Devices/DeviceTagSuggester.cs#L41-L42)
- **Vấn đề**:
  - `tag.StartsWith(prefix, StringComparison.Ordinal)` bỏ qua các Tag chữ thường (như `k1`, `k2`) và vẫn gợi ý `K1`.
- **Giải pháp kỹ thuật khi sửa**:
  - Đổi sang `tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)`.

---

### [P2-04] [P2] Giảm tải sự kiện `CollectionChanged` trong `PartPickerViewModel.ApplyFilter`

- **Tệp tin**: [`src/Dcad.App/ViewModels/PartPickerViewModel.cs#L99-L105`](file:///d:/PROJECT/dcad/src/Dcad.App/ViewModels/PartPickerViewModel.cs#L99-L105)
- **Vấn đề**:
  - Vòng lặp `foreach` gọi `Results.Add(choice)` liên tục trên `ObservableCollection` kích hoạt hàng loạt sự kiện layout lại DataGrid trên luồng UI khi gõ từng ký tự.
- **Giải pháp kỹ thuật khi sửa**:
  - Lọc ra danh sách tạm `var matches = _all.Where(...).ToList();`
  - Nếu số lượng thay đổi, cập nhật theo cơ chế nạp nguyên danh sách hoặc dùng `AvaloniaList<T>.AddRange()` chỉ phát đúng 1 thông báo `Reset`.

---

### [P3-01 đến P3-03] [P3] Các cải tiến nhỏ về độ mượt, tìm kiếm tiếng Việt và cấu trúc xe

1. **`PartPickerViewModel.Select` kích hoạt lọc 2 lần**:
   - Gán `_searchText = string.Empty;` và `_selectedCategory = Categories[0];` trực tiếp vào backing field trước khi gọi `ApplyFilter()` 1 lần duy nhất.
2. **Tìm kiếm tiếng Việt không dấu**:
   - Thêm phương thức tiện ích `RemoveDiacritics()` vào `PartChoice.Matches` để người dùng gõ `cau chi` vẫn tìm được `Cầu chì`.
3. **Bổ sung ComboBox Parent**:
   - Bổ sung trường chọn thiết bị cha `Parent` (liệt kê các hộp điều khiển, hộp cầu chì hiện có như `A1`, `JB1`) ngay trong hộp thoại `NewDevice`.

