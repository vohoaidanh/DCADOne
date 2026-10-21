# Kế hoạch cải tiến và tối ưu hóa Stage M1 — Core Domain Model & Commands

> **Mục tiêu tài liệu**: Tổng hợp chi tiết các phát hiện và giải pháp tối ưu cho module **`Dcad.Core`** (Milestone M1). Tập trung vào hiệu suất AST biểu thức biến thể, tối ưu vòng đời lệnh `DocumentCommand.Apply`, tra cứu Tag nhanh $O(1)$ và tối ưu cấu trúc dữ liệu bất biến.
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M1)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M1-01** | **P0 (Cực kỳ nghiêm trọng)** | `src/Dcad.Core/Variants/VariantExpression.cs` (Dòng 60–61) | `VariantExpression.IsPresent` phân tích lại cú pháp AST mỗi lần kiểm tra dây/thiết bị $\rightarrow$ Gọi `Parse()` 7.000 lần mỗi lượt NetBuilder/DRC | [x] (sửa khác đề xuất: memo theo từng lần build trong `NetBuilder`, không cache static) |
| **M1-02** | **P1 (Nghiêm trọng)** | `src/Dcad.Core/Commands/DocumentCommand.cs` (Dòng 29–31)<br>`src/Dcad.Core/Model/UsedParts.cs` (Dòng 13–55)<br>`src/Dcad.Core/Validation/DocumentValidator.cs` (Dòng 38–48) | Mọi lệnh đều quét toàn bộ 100% dự án qua `UsedParts.Embed` và `DocumentValidator` (kể cả lệnh thuần hình học như `MoveSymbols`, `AddText`) | [ ] (không áp dụng — đã đo, xem ghi chú) |
| **M1-03** | **P1 (Hiệu năng & UX)** | `src/Dcad.Core/Model/ProjectDocument.cs` (Dòng 26) | Thiếu `DeviceTagIndex` tra cứu nhanh $O(1)$ $\rightarrow$ Mọi màn hình UI, CLI, DRC, quan hệ cha-con đều phải quét $O(N)$ toàn bộ thiết bị | [ ] (không áp dụng — code mẫu phá vỡ equality của record) |
| **M1-04** | **P2 (Tối ưu mã nguồn)** | `src/Dcad.Core/Collections/ValueDictionary.cs` (Dòng 39–46) | Thừa phép kiểm tra `_items.ContainsKey(key)` trong `Add` & `Remove` $\rightarrow$ Tăng gấp đôi số lần duyệt cây Đỏ-Đen $O(\log N)$ | [ ] (không áp dụng — đổi hợp đồng của `Add`) |
| **M1-05** | **P3 (Tiết kiệm RAM)** | `src/Dcad.Core/PinRef.cs`<br>`src/Dcad.Core/LocalPinRef.cs` | Trùng lặp chuỗi trong các điểm kết nối (`"1"`, `"2"`, `"P"`, `"X1"`, `"GND"`) $\rightarrow$ Hàng trăm nghìn string riêng rẽ trên heap | [ ] (không áp dụng — chưa có số đo) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M1-01] [P0] `VariantExpression.IsPresent` phân tích lại cú pháp AST trên mọi truy vấn dây và thiết bị

- **Tệp tin**: `src/Dcad.Core/Variants/VariantExpression.cs` (Dòng 60–61)
- **Vị trí**: Hàm `IsPresent(string? expression, IReadOnlySet<string> enabledOptions)`

#### 1. Vấn đề & Nguyên nhân
```csharp
public static bool IsPresent(string? expression, IReadOnlySet<string> enabledOptions) =>
    string.IsNullOrWhiteSpace(expression) || Parse(expression).Evaluate(enabledOptions);
```
- Trong `NetBuilder.cs`:
  ```csharp
  bool IsPresent(string? variantExpr) => enabledOptions is null || VariantExpression.IsPresent(variantExpr, enabledOptions);
  foreach (var wire in document.Wires.Values) { if (!IsPresent(wire.VariantExpr)) continue; ... }
  foreach (var device in document.Devices.Values) { if (!IsPresent(device.VariantExpr)) continue; ... }
  ```
- Với dự án xe hơi có 5.000 dây và 2.000 thiết bị mang cấu hình biến thể (ví dụ `DIESEL & 4WD`), mỗi khi `NetBuilder.Build()` chạy, hàm `Parse(expression)` được gọi **7.000 lần liên tiếp**!
- Mỗi lần gọi `Parse()` lại khởi tạo `new Parser(text)`, duyệt chuỗi, phân tích token và cấp phát các node AST (`AndNode`, `OrNode`, `NotNode`). Quá trình này lặp lại ở cả bộ lọc DRC và bộ lọc hiển thị đồ họa.

#### 2. Hướng dẫn sửa
Bổ sung bộ nhớ đệm phân tích cú pháp biểu thức biến thể (Expression Cache) trong `VariantExpression`:
```csharp
private static readonly ConcurrentDictionary<string, VariantExpression> Cache = new(StringComparer.Ordinal);

public static VariantExpression GetOrParse(string text)
{
    ArgumentNullException.ThrowIfNull(text);
    var trimmed = text.Trim();
    return Cache.GetOrAdd(trimmed, static t => Parse(t));
}

public static bool IsPresent(string? expression, IReadOnlySet<string> enabledOptions) =>
    string.IsNullOrWhiteSpace(expression) || GetOrParse(expression).Evaluate(enabledOptions);
```

---

### [M1-02] [P1] `DocumentCommand.Apply` ép quét toàn bộ dự án qua `UsedParts.Embed` và `DocumentValidator` trên MỌI lệnh

- **Tệp tin**: 
  - `src/Dcad.Core/Commands/DocumentCommand.cs` (Dòng 29–31)
  - `src/Dcad.Core/Model/UsedParts.cs` (Dòng 13–55)
  - `src/Dcad.Core/Validation/DocumentValidator.cs` (Dòng 38–48)
- **Vị trí**: Vòng đời thực thi lệnh `DocumentCommand.Apply`

#### 1. Vấn đề & Nguyên nhân
```csharp
var after = UsedParts.Embed(result.Document, context.Parts);
var introduced = DocumentValidator.IntroducedErrors(document, after, context.Parts);
```
- Khi người dùng thực hiện một thao tác thuần hình học hoặc cục bộ (ví dụ: kéo di chuyển một symbol bằng `MoveSymbols`, đổi góc xoay `RotateSymbols`, hay sửa một ghi chú `AddText`):
  1. `UsedParts.Referenced(document)` duyệt qua **toàn bộ 100% linh kiện, vỏ giắc, chân cavity, dây điện, cáp và topology** của toàn bộ dự án trong `SortedSet<PartId>` chỉ để kiểm tra xem có part nào mới cần nhúng hay không!
  2. `DocumentValidator.IntroducedErrors` chạy kiểm tra toàn bộ invariants trên toàn dự án (`CheckProject`, `CheckDevices`, `CheckWires`, `CheckSheets`, `CheckHarnesses`).
- Trong dự án lớn, việc kéo chuột di chuyển linh kiện hoặc gõ text sẽ bị giật khựng vì mỗi lệnh phát sinh đều kích hoạt quét toàn bộ dự án từ đầu đến cuối.

#### 2. Hướng dẫn sửa
1. Bổ sung cờ trên lệnh để bỏ qua nhúng part:
   ```csharp
   public abstract record DocumentCommand : IDocumentCommand
   {
       public virtual bool CanModifyParts => true;
       // Trong Apply:
       var after = CanModifyParts ? UsedParts.Embed(result.Document, context.Parts) : result.Document;
   }
   ```
   Các lệnh như `MoveSymbols`, `RotateSymbols`, `AddText`, `AddLabel`, `RenameSheet` đánh dấu `CanModifyParts => false`.
2. Áp dụng validation vi sai: Sử dụng `ChangeSet` để chỉ validate lại các phần tử thuộc danh mục bị thay đổi.

---

### [M1-03] [P1] Thiếu `DeviceTagIndex` tra cứu $O(1)$ trên `ProjectDocument`

- **Tệp tin**: `src/Dcad.Core/Model/ProjectDocument.cs` (Dòng 26)
- **Vị trí**: Quản lý tập hợp `Devices`

#### 1. Vấn đề & Nguyên nhân
- `ProjectDocument.Devices` là `ValueDictionary<DeviceId, Device>` được index theo `DeviceId (Guid)`.
- Trong kỹ thuật điện ô tô, hầu hết các thao tác người dùng, thanh tìm kiếm, dòng lệnh CLI (`W`, `PD`), lưới quản lý thiết bị (M5-T5), và quan hệ cha-con (`ParentId`) đều truy vấn theo **Tag** (như `"K3"`, `"A10"`, `"GP101"`).
- Do thiếu index theo Tag, mọi nơi trong codebase hiện tại đều phải dùng vòng lặp tuyến tính $O(N)$ để tìm linh kiện:
  ```csharp
  foreach (var candidate in store.Current.Devices.Values)
  {
      if (string.Equals(candidate.Tag, trimmed, StringComparison.Ordinal)) ...
  }
  ```

#### 2. Hướng dẫn sửa
Bổ sung một thuộc tính index tra cứu nhanh vào `ProjectDocument`:
```csharp
private readonly Lazy<Dictionary<string, DeviceId>> _tagIndex;

public ProjectDocument()
{
    _tagIndex = new Lazy<Dictionary<string, DeviceId>>(() =>
        Devices.Values.ToDictionary(d => d.Tag, d => d.Id, StringComparer.OrdinalIgnoreCase));
}

public bool TryFindDeviceIdByTag(string tag, out DeviceId deviceId) =>
    _tagIndex.Value.TryGetValue(tag.Trim(), out deviceId);
```

---

### [M1-04] [P2] Thừa phép kiểm tra cây đỏ-đen trong `ValueDictionary.Add` và `Remove`

- **Tệp tin**: `src/Dcad.Core/Collections/ValueDictionary.cs` (Dòng 39–46)
- **Vị trí**: Các hàm `Add` và `Remove`

#### 1. Vấn đề & Nguyên nhân
```csharp
public ValueDictionary<TKey, TValue> Add(TKey key, TValue value) =>
    _items.ContainsKey(key)
        ? throw new ArgumentException($"An item with the key '{key}' already exists.", nameof(key))
        : new(_items.Add(key, value));

public ValueDictionary<TKey, TValue> Remove(TKey key) => _items.ContainsKey(key) ? new(_items.Remove(key)) : this;
```
- Bản thân `_items.Add(key, value)` của .NET Runtime đã tự kiểm tra trùng key và ném `ArgumentException`.
- `_items.Remove(key)` tự động trả về chính instance cũ nếu không tìm thấy key.
- Gọi thêm `ContainsKey(key)` làm tăng gấp đôi số lần duyệt cây Đỏ-Đen $O(\log N)$ trên mọi phép sửa đổi collection.

#### 2. Hướng dẫn sửa
```csharp
public ValueDictionary<TKey, TValue> Add(TKey key, TValue value) => new(_items.Add(key, value));

public ValueDictionary<TKey, TValue> Remove(TKey key)
{
    var next = _items.Remove(key);
    return ReferenceEquals(next, _items) ? this : new(next);
}
```

---

### [M1-05] [P3] Tối ưu hóa chuỗi trùng lặp cho `PinRef` và `LocalPinRef`

- **Tệp tin**: `src/Dcad.Core/PinRef.cs` và `LocalPinRef.cs`

#### 1. Vấn đề & Nguyên nhân
- Hàng chục nghìn điểm nối trong xe hơi dùng chung các chuỗi lặp đi lặp lại như `"1"`, `"2"`, `"P"`, `"X1"`, `"GND"`, `"VCC"`.
- Việc lưu dưới dạng chuỗi heap riêng rẽ làm tốn kém hàng chục MB RAM và gây áp lực dọn rác GC Gen-0.

#### 2. Hướng dẫn sửa
Áp dụng string interning hoặc một bảng `StringPool` nhỏ trong quá trình mapping/khởi tạo chân pin.

---

## Ghi chú triển khai thực tế (2026-10-21)

Mọi đề xuất đã được đối chiếu với mã nguồn hiện tại. Các đề xuất về hiệu năng được **đo thật** bằng một chương trình nháp (ngoài repo), build Release, trên project tổng hợp cỡ lớn: 2.000 device, 5.000 dây, 2.000 symbol.

| Phép đo | Thời gian |
|---|---|
| Một lệnh `MoveSymbols` trọn vẹn qua `DocumentStore.Execute` | ~23 ms |
| ↳ `DocumentCommand.Apply` (Execute + Embed + IntroducedErrors) | ~13,7 ms |
| ↳ `DocumentValidator.Validate` toàn bộ trên snapshot mới | ~10 ms |
| ↳ `UsedParts.Embed` | ~0,6 ms |
| ↳ `ChangeSet.Compute` | ~0,2 ms |
| 7.000 lần `VariantExpression.IsPresent("DIESEL & 4WD \| !BASE")` | ~8,7 ms |

- **M1-01 — vấn đề có thật nhưng phạm vi bị phóng đại; đã sửa theo cách khác.**
  - `IsPresent` chỉ được gọi từ `NetBuilder.Build`, chỉ khi có cấu hình variant (`enabledOptions != null`), và chỉ với biểu thức khác rỗng (biểu thức rỗng trả về ngay, không parse). DRC và lớp hiển thị **không** gọi nó như tài liệu mô tả, nên không phải P0.
  - Dù vậy, 8,7 ms cho 7.000 thực thể có điều kiện là đáng kể so với ngân sách 20 ms của NetBuilder.
  - Không dùng `ConcurrentDictionary` static toàn cục như đề xuất: đó là trạng thái tĩnh tăng mãi trong Core suốt phiên làm việc. Thay bằng `Dictionary<string, bool>` cục bộ trong mỗi lần `Build` (cấu hình cố định trong một lần build), nên mỗi biểu thức khác nhau chỉ parse và evaluate một lần.
  - `NetBuilder` trước đây **không có test nào** cho lọc theo variant. Đã thêm 3 test trước khi sửa: dây vắng mặt bị loại, nhiều dây chung một biểu thức được lọc giống nhau, liên kết nội bộ của device vắng mặt bị bỏ qua.
- **M1-02 — không áp dụng.**
  - `UsedParts.Embed` chỉ chiếm ~0,6 ms (~4%) chi phí một lệnh, nên cờ `CanModifyParts` gần như không lợi gì. Ngược lại, nó tạo rủi ro: một lệnh mới quên đặt cờ đúng sẽ lặng lẽ không nhúng part, vi phạm ADR 0012.
  - Chi phí thật nằm ở `Validate` (~10 ms). Nhưng kết quả đã được cache theo snapshot (`ConditionalWeakTable`), nên mỗi lệnh chỉ validate đúng một snapshot mới.
  - `MoveTool` chỉ preview khi kéo và phát **một** `MoveSymbols` lúc thả chuột, không phát mỗi lần di chuột. Vì vậy ~23 ms ở quy mô rất lớn là một lần cho mỗi thao tác, không gây giật khi kéo.
  - "Validation vi sai" theo `ChangeSet` là thay đổi kiến trúc lớn: các invariant tham chiếu chéo nhau (xóa device ảnh hưởng dây, symbol, network...). Nó cần ADR riêng và chỉ nên làm khi có số đo vượt ngưỡng (ví dụ lệnh > 50 ms trên project thật). Có thể xem xét lại ở M6-T9 (tối ưu engine).
- **M1-03 — không áp dụng; code mẫu có lỗi nghiêm trọng.**
  - `ProjectDocument` là `record`. Một trường `Lazy<...>` private sẽ (a) được biểu thức `with` sao chép nguyên, nên mọi snapshot mới mang index **cũ, sai**; và (b) tham gia vào `Equals` do compiler sinh ra. Khi đó hai tài liệu giống hệt nhau sẽ không bằng nhau, làm hỏng dirty tracking (`IsDirty`) và `ChangeSet`.
  - `ToDictionary` còn ném lỗi nếu file nạp vào có tag trùng.
  - Quét tuyến tính 2.000 device chỉ mất cỡ micro giây. Những nơi cần tra nhiều lần đã tự giữ index (`DeviceGridViewModel._idByTag`).
  - Khi kiểm tra đề xuất này, tôi phát hiện một lỗi **khác** có thật: `DocumentValidator` coi tag trùng **không phân biệt hoa thường** (sau `Trim`), nhưng code M5 so sánh phân biệt hoa thường. Đó là `DeviceTagSuggester`, kiểm tra trùng trong `NewDeviceViewModel`, và tra Parent trong `DeviceGridViewModel`. Ví dụ: project có `k1` thì dialog vẫn gợi ý `K1`, rồi lệnh bị từ chối với thông báo invariant chung chung. Đã sửa cả ba cho khớp validator, có test.
- **M1-04 — không áp dụng; đề xuất dựa trên một giả định sai.** Đã kiểm chứng bằng chương trình: `ImmutableSortedDictionary.Add` **không** ném lỗi khi key đã tồn tại với value **bằng nhau**, mà trả lại chính instance cũ (chỉ ném khi value khác). Bỏ `ContainsKey` sẽ lặng lẽ phá hợp đồng "throws if the key already exists" của `ValueDictionary.Add`. Phần `Remove` tương đương về ngữ nghĩa, nhưng chỉ tiết kiệm một lần tra O(log N) (cỡ nano giây, không đo được so với ~10 ms validate), nên không cần sửa.
- **M1-05 — không áp dụng.** Không có số đo bộ nhớ nào chứng minh "hàng chục MB". Các chuỗi pin đến từ deserialize JSON và từ part. Nếu sau này profiling bộ nhớ cho thấy vấn đề, chỗ hợp lý để intern là lớp mapping trong `Dcad.IO.Project`, không phải bản thân `PinRef`.
- **Kiểm thử:** build 0 warning, `dotnet format` sạch, 788/788 test pass.

