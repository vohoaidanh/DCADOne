# Kế hoạch cải tiến và tối ưu hóa Stage M3 — Connectivity, Numbering & DRC (`Dcad.Engine` & `Dcad.Sdk`)

> **Mục tiêu tài liệu**: Tổng hợp chi tiết các phát hiện và giải pháp tối ưu cho module **`Dcad.Engine`** và **`Dcad.Sdk`** (Milestone M3). Tập trung vào việc khắc phục thuật toán đánh số dây $O(W \times G)$, chuyển đổi hệ thống kiểm tra DRC sang bất đồng bộ (`RunAsync`) có hỗ trợ Cancel/Progress, tạo cache Part Resolver cho luật DRC và hỗ trợ dây rẽ nhiều nhánh xuyên trang (Multi-branch Off-sheet Cross Reference).
>
> *(Lưu ý: Tài liệu đặc tả kỹ thuật, **không sửa code trực tiếp** trong phiên làm việc này).*

---

## Bảng tổng hợp các điểm cần cải tiến (Checklist M3)

| ID | Mức độ | Tệp tin ảnh hưởng | Tóm tắt vấn đề | Trạng thái |
|:---|:---:|:---|:---|:---:|
| **M3-01** | **P0 (Cực kỳ nghiêm trọng / Thuật toán)** | `src/Dcad.Engine/Numbering/WireNumberer.cs` (Dòng 31–37, 120–137) | `WireNumberer.OrderKeyOf` có độ phức tạp bậc hai $O(W \times G)$ $\rightarrow$ 25.000.000 phép so sánh lặp khi bấm `RENUMBER` | [x] (571 ms → 32 ms với 5.000 dây) |
| **M3-02** | **P1 (UX & Chặn luồng)** | `src/Dcad.Sdk/Drc/DrcRunner.cs` (Dòng 8–21) | `DrcRunner.Run` hoàn toàn đồng bộ, thiếu Cancellation Token và Progress Reporter $\rightarrow$ Khóa giao diện khi chạy nhiều luật | [ ] (không áp dụng — đo được 102 ms; quyết định ở M5-T10) |
| **M3-03** | **P1 (Hiệu năng DRC)** | `plugins/Dcad.Plugins.DrcBasic/` (Các rule `Conn001`, `Conn002`, `Elec001`, `Elec003`...) | Lặp lại hàm `PartResolver.TryResolve` độc lập ở mọi rule $\rightarrow$ Gọi tới 40.000 lần phân giải Part thừa | [ ] (không áp dụng — không phải nút thắt, đổi API Sdk) |
| **M3-04** | **P2 (Nghiệp vụ CAD)** | `src/Dcad.Engine/CrossReferences/CrossReferenceBuilder.cs` (Dòng 193) | `OffSheetCrossReference` bị mất đích đến nếu dây rẽ sang nhiều hơn 1 trang (`others.Count > 1`) $\rightarrow$ Mất nhãn tọa độ trên bản vẽ | [ ] (không áp dụng — tiền đề sai với mô hình device-centric) |
| **M3-05** | **P2 (Hiệu năng)** | `src/Dcad.Engine/CrossReferences/CrossReferenceBuilder.cs` (Dòng 20–35) | Tính toán tham chiếu chéo toàn bộ 50 trang mỗi khi sửa 1 symbol $\rightarrow$ Cần tính toán vi sai (Incremental CrossRef) | [ ] (không áp dụng — ~30 ms, đã cache theo snapshot) |

---

## Chi tiết các vấn đề & Hướng dẫn kỹ thuật khắc phục

---

### [M3-01] [P0] `WireNumberer.OrderKeyOf` có độ phức tạp bậc hai $O(W \times G)$ làm đơ ứng dụng khi đánh lại số dây

- **Tệp tin**: `src/Dcad.Engine/Numbering/WireNumberer.cs` (Dòng 31–37, 120–137)
- **Vị trí**: Hàm `Propose` và `OrderKeyOf(ProjectDocument document, Wire wire)`

#### 1. Vấn đề & Tác động hiệu năng
```csharp
// Trong Propose:
var ordered = document.Wires.Values
    .Where(w => !w.NumberLocked)
    .Select(w => (Wire: w, Key: OrderKeyOf(document, w))) // <-- GỌI CHO MỌI WIRE

// Trong OrderKeyOf:
private static OrderKey OrderKeyOf(ProjectDocument document, Wire wire)
{
    foreach (var sheet in document.Sheets.Values) // <-- DUYỆT MỌI SHEET
    {
        foreach (var graphic in sheet.WireGraphics.Values.Where(g => g.WireId == wire.Id)) // <-- DUYỆT MỌI GRAPHIC
        {
            var point = AnchorPoint(sheet, graphic);
            ...
        }
    }
}
```
- Khi kỹ sư gọi lệnh đánh lại số dây `RENUMBER` (`RN`):
  - Với mỗi sợi dây trong 5.000 dây của xe (`W = 5.000`): hàm `OrderKeyOf` lại duyệt qua toàn bộ 50 sheets và toàn bộ wire graphics của cả dự án (`G = 5.000`).
  - Tổng số phép so sánh và vòng lặp là:
    $$5.000 \times 5.000 = 25.000.000 \text{ lần duyệt (25 triệu phép tính!)}$$
  - Thao tác đánh số dây bị khựng lại vài giây trên các dự án lớn.

#### 2. Hướng dẫn sửa
- Tạo bảng tra cứu ngược `Dictionary<WireId, (int Sheet, Point2 Pos)>` trong **một lượt duyệt duy nhất $O(G)$** trên toàn bộ sheet trước khi sắp xếp:
```csharp
var wireLocations = new Dictionary<WireId, (int SheetIndex, Point2 Anchor)>();
foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Index))
{
    foreach (var graphic in sheet.WireGraphics.Values)
    {
        if (!wireLocations.ContainsKey(graphic.WireId))
        {
            wireLocations[graphic.WireId] = (sheet.Index, AnchorPoint(sheet, graphic));
        }
    }
}
```
- Sau đó việc tính `OrderKeyOf` chỉ mất $O(1)$ cho mỗi wire. Số phép tính giảm từ 25.000.000 xuống còn 5.000 (nhanh hơn gấp **5.000 lần**).

---

### [M3-02] [P1] `DrcRunner.Run` hoàn toàn đồng bộ, thiếu Cancellation và Progress Reporter

- **Tệp tin**: `src/Dcad.Sdk/Drc/DrcRunner.cs` (Dòng 8–21)
- **Vị trí**: Hàm `Run(DrcContext context, IEnumerable<IDrcRule> rules)`

#### 1. Vấn đề & Trải nghiệm người dùng
```csharp
public static IReadOnlyList<DrcIssue> Run(DrcContext context, IEnumerable<IDrcRule> rules)
{
    return rules
        .SelectMany(rule => Checked(rule, context))
        .OrderBy(i => i.RuleId, StringComparer.Ordinal)
        ...
```
- Toàn bộ 16 rules hiện tại (và hàng chục rule hình học/vật lý sắp tới ở M7) đều chạy tuần tự trên luồng gọi nó.
- Khi người dùng bấm chạy DRC hoặc bật chế độ kiểm tra nền, giao diện bị khóa cứng (freeze) trong 1–3 giây.
- Người dùng không thể hủy (`Cancel`) và giao diện không thể hiển thị thanh tiến độ phần trăm (`Đang kiểm tra rule 12/35...`).

#### 2. Hướng dẫn sửa
- Bổ sung `DrcRunner.RunAsync`:
```csharp
public static async Task<IReadOnlyList<DrcIssue>> RunAsync(
    DrcContext context, 
    IReadOnlyList<IDrcRule> rules, 
    IProgress<DrcProgress>? progress = null, 
    CancellationToken ct = default)
{
    var issues = new ConcurrentBag<DrcIssue>();
    int completed = 0;
    
    await Parallel.ForEachAsync(rules, new ParallelOptions { CancellationToken = ct }, async (rule, token) =>
    {
        var result = rule.Check(context);
        foreach (var item in result) issues.Add(item);
        
        var count = Interlocked.Increment(ref completed);
        progress?.Report(new DrcProgress(count, rules.Count, rule.Id));
    });
    
    return issues.OrderBy(i => i.RuleId, StringComparer.Ordinal).ToList();
}
```

---

### [M3-03] [P1] Trùng lặp phân giải Part trên từng Rule (`PartResolver.TryResolve`)

- **Tệp tin**: `plugins/Dcad.Plugins.DrcBasic/` (Mọi rule như `Conn001`, `Conn002`, `Elec001`, `Elec003`...)

#### 1. Vấn đề
- Hầu hết các rule đều bắt đầu bằng việc duyệt danh sách linh kiện:
```csharp
foreach (var device in doc.Devices.Values)
{
    if (!PartResolver.TryResolve(doc, context.Catalog, device.PartId, out var part)) continue;
    ...
}
```
- Nếu có 20 rules và dự án có 2.000 linh kiện, hàm `PartResolver.TryResolve` bị gọi lặp đi lặp lại tới **40.000 lần** qua từng rule.

#### 2. Hướng dẫn sửa
- Khởi tạo sẵn một bảng tra cứu Part đã resolve trong `DrcContext`:
```csharp
public sealed record DrcContext(
    ProjectDocument Document,
    IPartCatalog Catalog,
    IReadOnlyDictionary<DeviceId, Part?> ResolvedParts, // <-- CACHE SẴN O(1)
    ...);
```
- Tất cả các rule chỉ cần truy cập `context.ResolvedParts[device.Id]` với độ phức tạp $O(1)$.

---

### [M3-04] [P2] `OffSheetCrossReference` bị mất đích đến nếu dây có nhiều hơn 1 nhánh (`others.Count > 1`)

- **Tệp tin**: `src/Dcad.Engine/CrossReferences/CrossReferenceBuilder.cs` (Dòng 193)
- **Vị trí**: Hàm `BuildOffSheetReferences`

#### 1. Vấn đề & Nghiệp vụ CAD
```csharp
Target = others.Count == 1 ? others[0].Zone : null,
```
- Nếu một sợi dây hoặc net tín hiệu rẽ nhánh sang nhiều hơn 1 trang khác (ví dụ: dây nguồn hoặc dây CAN bus đi sang Sheet 03 và Sheet 05):
  - Biểu thức `others.Count == 1` trả về `false`, dẫn đến `Target` bị gán bằng `null`!
  - Kết quả: Mũi tên xuất tuyến Off-sheet trên bản vẽ hoàn toàn không hiển thị tọa độ trang đích nào dù thực tế nó nối sang 2 trang khác.

#### 2. Hướng dẫn sửa
- Mở rộng model `OffSheetCrossReference` hỗ trợ `IReadOnlyList<SheetZone> Targets`:
```csharp
public sealed record OffSheetCrossReference(
    WireId WireId,
    SheetId SourceSheetId,
    Point2 SourcePoint,
    IReadOnlyList<SheetZone> TargetZones); // Thay vì SheetZone? Target
```
- Hiển thị chuỗi nối các tọa độ trang đích trên bản vẽ: `/03.B2, /05.D4`.

---

### [M3-05] [P2] Tính toán tham chiếu chéo cục bộ (Incremental CrossReferences)

- **Tệp tin**: `src/Dcad.Engine/CrossReferences/CrossReferenceBuilder.cs` (Dòng 20–35)

#### 1. Vấn đề
- Khi người dùng chỉ sửa 1 symbol hoặc 1 dây trên Sheet 02, `CrossReferenceBuilder.Build` quét lại toàn bộ 50 Sheet và tính lại tọa độ Zone của tất cả symbol trong toàn bộ dự án.

#### 2. Hướng dẫn sửa
- Tận dụng `ChangeSet`:
  - Nếu chỉ có `SheetId X` thay đổi vị trí đồ họa, chỉ tính lại Zone của `SheetId X`.
  - Cập nhật lại các mũi tên Off-sheet chỉ cho các Net có liên quan đến các dây trên `SheetId X`.

---

## Ghi chú triển khai thực tế (2026-10-21)

Đã đo thật bằng một chương trình nháp (ngoài repo), build Release. Project tổng hợp gồm 2.000 device, 5.000 dây, mỗi dây có một hình vẽ, rải trên 50 sheet.

| Phép đo | Kết quả |
|---|---|
| `WireNumberer.Propose` trước khi sửa | **~571 ms** |
| `WireNumberer.Propose` sau khi sửa | **~32 ms** |
| `DrcRunner.Run` toàn bộ 16 rule | **~102 ms** (rule chậm nhất CONN002 ~17 ms; các rule có resolve part ~6–8 ms mỗi rule) |
| `CrossReferenceBuilder.Build` | **~28–34 ms** |

- **M3-01 — đúng, đã sửa.**
  - `OrderKeyOf` duyệt mọi graphic của mọi sheet cho từng dây, tức O(W × G). Thay bằng `EarliestGraphicPositions`: một lượt O(G) duy nhất, giữ đúng thứ tự duyệt và quy tắc hòa `IsEarlier` như cũ, nên kết quả đánh số không đổi.
  - Thêm test hành vi trước khi sửa (dây vẽ trên nhiều sheet lấy hình vẽ sớm nhất) và test hiệu năng 5.000 dây / 50 sheet. Test hiệu năng fail trên code cũ (~970 ms trong Debug) và pass sau khi sửa. Các test golden trên sample project vẫn pass.
  - Đây chính là mục (1) của M6-T9 trong `docs/10-implementation-plan.md`, nay đã làm sớm về độ phức tạp. Ngân sách tuyệt đối "3k dây < 5 ms" của M6-T9 **chưa** đạt: phần còn lại nằm ở việc dựng `ValueDictionary` bất biến từng phần tử và ở sắp xếp. Phần đó để M6-T9 xử lý.
- **M3-02 — không áp dụng bây giờ.**
  - Toàn bộ DRC trên project cỡ lớn mất ~102 ms, không phải "đứng 1–3 giây".
  - Thêm `CancellationToken`/`IProgress` vào `IDrcRule` là thay đổi **hợp đồng plugin** của `Dcad.Sdk` (ADR 0007, plugin bên thứ ba sẽ phụ thuộc vào nó). Việc này nên quyết định khi làm DRC panel (M5-T10), dựa trên số đo thật lúc đó.
  - Nếu cần chạy nền, tầng App có thể bọc `DrcRunner.Run` trong `Task.Run` như đã làm với việc lưu (snapshot bất biến).
  - `Parallel.ForEachAsync` trong code mẫu không cần thiết ở mức 100 ms. Nó còn đòi mọi rule (kể cả plugin bên ngoài) phải thread-safe. Nó cũng có lỗi nhỏ: lambda `async` không có `await`, và sắp xếp kết quả chỉ theo `RuleId` nên làm mất tính xác định so với `DrcRunner.Run` hiện tại.
- **M3-03 — không áp dụng.**
  - Mỗi rule có resolve part chỉ ~6–8 ms; `PartResolver.TryResolve` là vài phép tra dictionary. Đây không phải nút thắt.
  - Thêm `ResolvedParts` vào `DrcContext` là đổi API công khai của Sdk cho plugin, không tương xứng với lợi ích.
- **M3-04 — không áp dụng; tiền đề sai với mô hình dữ liệu.**
  - Trong dcad (ADR 0001, device-centric), một `Wire` là **một** sợi dây vật lý giữa đúng hai chân. "Dây nguồn/CAN bus rẽ sang trang 3 và trang 5" thực chất là **nhiều dây** nối qua một splice, mỗi dây có cặp điểm off-sheet riêng, nên mỗi điểm vẫn có đúng một đích.
  - Invariant `GRAPHIC_BOTH_OFF_SHEET` cấm hình vẽ dây có cả hai đầu off-sheet. Luồng vẽ dây xuyên trang (07-ui-ux §6) tạo đúng hai điểm off-sheet cho mỗi dây.
  - `Target = null` khi có nhiều hơn một ứng viên là hành vi thận trọng có chủ đích: đã ghi trong tài liệu của model ("null when no single matching off-sheet break was found") và có test. Nếu M5-T11 (Cross-sheet wiring) cho phép vẽ nhiều điểm off-sheet trên cùng một dây, sẽ quyết định cách hiển thị lúc đó.
- **M3-05 — không áp dụng.** Mất ~30 ms cho 50 sheet, và `DerivedModel` đã cache theo snapshot. Tính vi sai theo `ChangeSet` thêm nhiều phức tạp và rủi ro sai lệch, mà lợi ích chưa được chứng minh. Xem xét lại ở M6-T9 nếu profiling thực tế cho thấy cần.
- **Kiểm thử:** build 0 warning, `dotnet format` sạch, toàn bộ test pass.

