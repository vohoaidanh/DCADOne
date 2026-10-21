# Bảng điều phối đánh giá kiến trúc & Kế hoạch tối ưu hóa M1 – M5 (Master Index)

> **Mục tiêu**: Bảng điều phối trung tâm tổng hợp tình trạng kỹ thuật toàn dự án DCAD từ **M1 đến M5**. Để tránh quá tải tài liệu và tối ưu hóa context làm việc, toàn bộ nội dung phân tích chi tiết, mã nguồn ảnh hưởng và hướng dẫn kỹ thuật đã được chia thành **5 tệp tin độc lập tương ứng với từng Stage** bên dưới.
>
> *(Lưu ý: Không sửa đổi mã nguồn trong phiên rà soát này).*

---

## 1. Danh mục 5 tệp tin tài liệu chi tiết (M1 – M5)

| Stage | Module chính | Tệp tin chi tiết | Số điểm cần xử lý | Mức độ ưu tiên cao nhất |
|:---:|:---|:---|:---:|:---:|
| **M1** | `Dcad.Core` | [**`m1-core-pending-fixes.md`**](file:///d:/PROJECT/dcad/docs/need_to_fix/m1-core-pending-fixes.md) | 5 điểm | **P0**: Cache AST `VariantExpression.IsPresent` |
| **M2** | `Dcad.IO.Project` | [**`m2-io-pending-fixes.md`**](file:///d:/PROJECT/dcad/docs/need_to_fix/m2-io-pending-fixes.md) | 5 điểm | **P0**: Bỏ Read-All toàn bộ dự án khi `Save` |
| **M3** | `Dcad.Engine` & `Dcad.Sdk` | [**`m3-engine-drc-pending-fixes.md`**](file:///d:/PROJECT/dcad/docs/need_to_fix/m3-engine-drc-pending-fixes.md) | 5 điểm | **P0**: Đổi độ phức tạp $O(W \times G)$ của `WireNumberer` sang $O(G)$ |
| **M4** | `Dcad.Canvas` & `Dcad.Canvas.Avalonia` | [**`m4-canvas-engine-pending-fixes.md`**](file:///d:/PROJECT/dcad/docs/need_to_fix/m4-canvas-engine-pending-fixes.md) | 6 điểm | **P0**: Chặn bão cấp phát 120.000 Skia objects/giây |
| **M5** | `Dcad.App` | [**`m5-app-shell-pending-fixes.md`**](file:///d:/PROJECT/dcad/docs/need_to_fix/m5-app-shell-pending-fixes.md) | 6 điểm | **P1**: In-place reconciliation giữ Focus DataGrid, gom Paste vào Transaction |

---

## 2. Ma trận tổng quan sức khỏe kỹ thuật

```mermaid
flowchart LR
    M1["M1: Core Domain<br/>(Cache Variant AST)"] --> M2["M2: File IO<br/>(SaveAsync vi sai)"]
    M2 --> M3["M3: Engine & DRC<br/>(Renumber O(G), Async DRC)"]
    M3 --> M4["M4: Canvas<br/>(Cache Paint/Font, Ortho Wire)"]
    M4 --> M5["M5: App Shell<br/>(Grid Focus, 1-Step Paste)"]
```

- **M1 (`Dcad.Core`)**: Rất tốt (98% test coverage). Cần bổ sung cache AST biểu thức biến thể và bỏ qua embed part với lệnh thuần hình học.
- **M2 (`Dcad.IO.Project`)**: Cần khắc phục đọc lặp toàn bộ đĩa khi ghi file và chuyển sang `SaveAsync` để giải phóng UI thread.
- **M3 (`Dcad.Engine` & `Dcad.Sdk`)**: NetBuilder cực nhanh (<20ms). Cần tối ưu thuật toán sắp xếp số dây từ $O(W \times G)$ về $O(G)$ và hỗ trợ DRC Async.
- **M4 (`Dcad.Canvas`)**: Kiến trúc tách rời Skia tốt. Cần bổ sung `RenderResourceCache` để chặn 120.000 cấp phát Skia native/giây và nắn góc vuông 90° tự động cho dây.
- **M5 (`Dcad.App`)**: Khung Docking hoàn chỉnh. Cần giải quyết mất focus khi sửa ô DataGrid, gom paste vào Transaction và đồng bộ vùng chọn toàn cục.

---

## 3. Lộ trình thực hiện khuyến nghị

1. **Đợt 1 (Ngay lập tức)**: Vá các lỗi UX của DataGrid M5 ([`m5-app-shell-pending-fixes.md`](file:///d:/PROJECT/dcad/docs/need_to_fix/m5-app-shell-pending-fixes.md)).
2. **Đợt 2 (Hiệu năng đồ họa)**: Xây dựng `RenderResourceCache` và Orthogonal Wire Router cho Canvas ([`m4-canvas-engine-pending-fixes.md`](file:///d:/PROJECT/dcad/docs/need_to_fix/m4-canvas-engine-pending-fixes.md)).
3. **Đợt 3 (Tối ưu dữ liệu lõi)**: Bổ sung cache AST biến thể M1, lưu vi sai bất đồng bộ M2, và index WireNumberer M3 ([`m1-core-pending-fixes.md`](file:///d:/PROJECT/dcad/docs/need_to_fix/m1-core-pending-fixes.md), [`m2-io-pending-fixes.md`](file:///d:/PROJECT/dcad/docs/need_to_fix/m2-io-pending-fixes.md), [`m3-engine-drc-pending-fixes.md`](file:///d:/PROJECT/dcad/docs/need_to_fix/m3-engine-drc-pending-fixes.md)).

---

## 4. Kết quả thực hiện (2026-10-21)

Mọi đề xuất đã được đối chiếu với mã nguồn. Các đề xuất về hiệu năng được **đo thật** (Release, project tổng hợp cỡ lớn: 2.000 device, 5.000 dây, 50 sheet), thay vì dựa vào ước lượng trong tài liệu. Chi tiết và lý do từng mục nằm ở mục "Ghi chú triển khai thực tế" cuối mỗi file.

| Milestone | Áp dụng | Không áp dụng / chuyển task | Commit |
|---|---|---|---|
| **M1** | M1-01 (sửa khác: memo theo từng lần build trong `NetBuilder`, không cache static) | M1-02 (đã đo: `Embed` chỉ ~0,6 ms), M1-03 (code mẫu phá equality của record), M1-04 (đổi hợp đồng `Add`), M1-05 (không có số đo). Tìm thêm và đã sửa: so sánh tag phân biệt hoa thường, không khớp validator. | `a2c304e` |
| **M2** | M2-02 (lưu nền ở tầng App, xếp hàng, chờ khi đóng) | M2-01 (phần đọc chỉ ~90 ms; nút thắt thật là fsync của backup), M2-03, M2-04 (đã có ADR 0011 / M9-T5), M2-05 (phá ngữ nghĩa `RestoreBackup`) | `933bce6` |
| **M3** | M3-01 (`WireNumberer` 571 → 32 ms) | M3-02 (DRC chỉ ~102 ms; quyết định ở M5-T10), M3-03, M3-04 (tiền đề sai với mô hình device-centric), M3-05 | `1532ee5` |
| **M4** | M4-01 (sửa khác: paint theo từng lần gọi; 17,6 → 13,5 ms), M4-03 (một bước undo), M4-04 (bắt pin theo pixel + chọn pin gần nhất) | M4-02, M4-05 (đúng, chuyển M5-T7 — đã ghi vào plan), M4-06 (chưa có số đo cần thiết) | `f18bb3b` |
| **M5** | M5-01, M5-02 (đã sửa trước đó trong `9f348a2`) | M5-03 (M5-T7), M5-04 (M5-T9), M5-05 (M5-T11), M5-06 (M5-T7; ánh xạ phím trong đề xuất sai so với spec) | — |

**Lưu ý chung về độ tin cậy của các đề xuất:** nhiều mức "P0" và con số trong tài liệu không khớp với thực đo, ví dụ:

- "60–80 MB I/O mỗi lần lưu": thực tế project chỉ 2,4 MiB.
- "120.000 cấp phát/giây gây tụt khung hình": thực tế ~11% thời gian khung hình ở 10k phần tử.
- "DRC đứng 1–3 giây": thực tế ~0,1 s.

Ngoài ra có hai đề xuất dựa trên giả định sai về hành vi của .NET hoặc của mô hình dữ liệu (M1-04, M3-04). Vì vậy mọi đề xuất tương lai nên kèm số đo trước khi được ưu tiên.

