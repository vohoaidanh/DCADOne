> **Status: draft, not binding** (written 2026-10-20, before the UI redesign in [docs/ui/](../ui/README.md)).
> UI names and screens here may be out of date; the guide is rewritten after U3 is accepted (open question D7).

# Kế hoạch Tổng thể & Khung Giáo trình Đào tạo dcad
*(Tài liệu Hướng dẫn Sử dụng & Giáo trình Huấn luyện Kỹ sư Điện / Người dùng Chuyển đổi từ AutoCAD)*

> **Mục tiêu giáo trình**: Đào tạo người mới bắt đầu, kỹ sư điện ô tô/công nghiệp, kỹ thuật viên xưởng gia công bộ dây từ con số 0 hoặc những người quen sử dụng phần mềm CAD 2D truyền thống (như AutoCAD LT) có thể nắm bắt và làm chủ phần mềm **dcad**, thiết kế hoàn chỉnh từ sơ đồ mạch điện (Schematic) đến bộ dây thực tế (Harness) và hồ sơ xuất xưởng (Shop Floor Documents).

---

## 1. Phương pháp Đào tạo & Dự án Thực hành Xuyên suốt

- **Phương pháp**: **"Learning by Doing" (Học qua dự án thực hành thực tế)**.
- **Dự án mẫu thực hành xuyên suốt**: **Hệ thống Điện Đèn pha & Đèn sương mù xe ô tô (Headlamp & Fog Lamp Wiring System)**.
  - *Khoang động cơ (`engine_bay`)*: Ắc-quy `G1`, Hộp cầu chì khoang máy `A20`, Rơ-le đèn pha `K3`, Rơ-le đèn sương mù `K4`, Cụm đèn pha trái/phải `E1/E2`, Điểm nối mass sườn xe `GP101`.
  - *Khoang cabin (`dash`)*: Cụm công tắc điều khiển đèn `S1`.
  - *Liên kết giữa 2 khoang*: Giắc nối xuyên vách trung gian `X100` (Inline Connector) phân chia giữa **Bộ dây khoang máy (Harness W1)** và **Bộ dây táp-lô (Harness W2)**.

---

## 2. Cấu trúc Khung Giáo trình 8 Chuyên đề (Modules)

```
docs/user_guide/
├── README.md                        # Kế hoạch tổng thể & Khung chương trình đào tạo (File này)
├── 00-from-autocad-to-dcad.md       # Chuyên đề 0: Chuyển đổi tư duy từ AutoCAD LT sang dcad
├── 01-workspace-and-navigation.md  # Chuyên đề 1: Giao diện làm việc, Phím tắt & Điều hướng Canvas
├── 02-device-and-library.md        # Chuyên đề 2: Quản lý Thư viện Linh kiện & Khai báo Thiết bị
├── 03-schematic-tutorial.md        # Chuyên đề 3: Thực hành Vẽ Sơ đồ Nguyên lý Điện từ A-Z
├── 04-drc-verification.md          # Chuyên đề 4: Tự động Kiểm tra & Sửa lỗi Thiết kế (DRC)
├── 05-harness-and-topology.md      # Chuyên đề 5: Thiết kế Bộ dây, Bản đồ Topology & Luồn dây
├── 06-formboard-and-shop-docs.md   # Chuyên đề 6: Xuất Bản vẽ Bàn gá Formboard 1:1, Cut List & BOM
├── 07-revisions-and-eco.md         # Chuyên đề 7: Quản lý Phiên bản (Release) & Thay đổi Kỹ thuật (ECO)
└── cheat-sheet-shortcuts.md        # Phụ lục: Bảng tra cứu Lệnh tắt, Phím tắt & Xử lý sự cố (FAQ)
```

---

## 3. Nội dung Chi tiết Từng Chuyên đề Đào tạo

```mermaid
flowchart TD
    M0["Chuyên đề 0: Tư duy CAD Điện\n(Phá bỏ thói quen AutoCAD LT)"] --> M1["Chuyên đề 1: Giao diện & Thao tác\n(Dock, Pan, Zoom, Phím điều hướng)"]
    M1 --> M2["Chuyên đề 2: Khai báo Thiết bị\n(Khai báo Device, Port, Pin, Part)"]
    M2 --> M3["Chuyên đề 3: Vẽ Mạch Nguyên lý\n(Đặt Symbol, Kéo Wire, Nối Net)"]
    M3 --> M4["Chuyên đề 4: Kiểm tra Lỗi DRC\n(Điện, Chập mạch, Tiết diện dây)"]
    M4 --> M5["Chuyên đề 5: Thiết kế Bộ dây\n(Topology, Định tuyến, Tính đường kính)"]
    M5 --> M6["Chuyên đề 6: Xuất Hồ sơ Xưởng\n(Formboard 1:1, Cut List, BOM)"]
    M6 --> M7["Chuyên đề 7: Quản lý Phiên bản\n(Khóa số dây Rev A, Nâng cấp Rev B)"]
    M7 --> M8["Phụ lục: Tra cứu nhanh\n(Cheat Sheet phím tắt & FAQ)"]
```

---

### [Chuyên đề 0] Chuyển đổi Tư duy: Từ AutoCAD LT sang dcad
* **Đối tượng**: Kỹ sư đã quen dùng AutoCAD 2D chỉ vẽ các đường thẳng (`Line`) và khối thuộc tính (`Block`).
* **Nội dung bài học**:
  1. *Vấn nạn của AutoCAD 2D trong vẽ điện*: Bản vẽ chỉ là nét vẽ hình học vô tri; khi dời linh kiện thì dây bị đứt; phải đếm chân cắm và gõ danh sách cắt dây vào Excel bằng tay $\to$ rất dễ sai sót khi thi công.
  2. *Triết lý của dcad*: Dữ liệu là duy nhất (**Single Source of Truth**). Khai báo thiết bị trước, vẽ sơ đồ sau.
  3. *Tính liên kết tự động*: Kéo linh kiện thì dây tự co giãn theo; đổi vị trí thiết bị thì BOM tự động cập nhật; không bao giờ phải gõ lại số mét dây thủ công.
  4. *Bảng đối chiếu thuật ngữ*: So sánh các khái niệm tương đương giữa AutoCAD và dcad.

---

### [Chuyên đề 1] Không gian Làm việc & Điều hướng Giao diện
* **Mục tiêu**: Nắm vững bố cục màn hình và các thao tác chuột/bàn phím tương tự AutoCAD.
* **Nội dung bài học**:
  1. *Bố cục Dock Layout 4 vùng*:
     - Cây dự án (Project Explorer - Bên trái).
     - Khung vẽ chính (Canvas - Ở giữa).
     - Bảng thông số thuộc tính (Properties Grid - Bên phải).
     - Cửa sổ dòng lệnh & Báo cáo lỗi (Command Line & Messages - Phía dưới).
  2. *Thao tác chuột mượt mà*:
     - Lăn chuột giữa: Phóng to / Thu nhỏ tại tâm con trỏ (Zoom at cursor).
     - Nhấn giữ chuột giữa: Rê trượt bản vẽ (Pan).
     - Bấm đúp chuột giữa: Zoom toàn bộ bản vẽ (Zoom Extents / Fit to Sheet).
  3. *Thanh trạng thái & Phím chức năng chuẩn CAD*:
     - `F7`: Bật / tắt Lưới tọa độ (GRID).
     - `F9`: Bật / tắt Chế độ bắt điểm (SNAP).
     - `F8`: Khóa phương ngang/dọc (ORTHO).
     - `Esc`: Hủy bỏ lệnh đang thực hiện (Cancel tool).
  4. *Tùy biến môi trường*: Đổi giao diện Sáng / Tối (Light / Dark Theme) và đổi ngôn ngữ (Tiếng Anh / Tiếng Việt).

---

### [Chuyên đề 2] Quản lý Thư viện Linh kiện & Khai báo Thiết bị
* **Mục tiêu**: Hiểu cấu trúc linh kiện ô tô trong dcad và cách đưa thiết bị vào dự án.
* **Nội dung bài học**:
  1. *Cấu trúc một linh kiện hoàn chỉnh trong dcad*:
     - Thiết bị (`Device`): Vị trí lắp đặt (`Location`), mã phụ tùng (`Part`).
     - Cổng cắm (`Port`) & Chân cắm (`Pin`).
     - Vỏ giắc cắm (`Connector Housing`), Chân kim/cosse (`Terminal`), Chụp cao su chống nước (`Seal`).
  2. *Khai báo thiết bị cho mạch thực hành mẫu*:
     - Tạo Ắc-quy `G1` (Vị trí: `engine_bay`).
     - Tạo Hộp cầu chì `A20` và 2 Rơ-le 5 chân `K3, K4`.
     - Tạo Cụm đèn pha trái `E1`, phải `E2` và Đèn sương mù.
     - Tạo Công tắc điều khiển `S1` (Vị trí: `dash`).
  3. *Quy tắc nhúng linh kiện an toàn (Embedded Parts)*: Hiểu vì sao gửi file dự án dcad sang máy tính khác không bao giờ bị mất thư viện.

---

### [Chuyên đề 3] Thực hành Vẽ Sơ đồ Nguyên lý Điện (Schematic Editing)
* **Mục tiêu**: Trực tiếp vẽ hoàn chỉnh mạch điện đèn pha theo từng bước trực quan.
* **Nội dung bài học**:
  1. *Đặt ký hiệu linh kiện (Place Symbol)*:
     - Dùng lệnh `PD` hoặc kéo thả từ Project Tree vào bản vẽ.
     - Xoay ký hiệu (Phím `Space` hoặc `R`), lật gương ký hiệu (Phím `M`).
  2. *Thao tác nối dây điện thông minh (Wire Tool)*:
     - Gõ lệnh `W` hoặc click công cụ Nối dây.
     - Cơ chế tự động bắt dính chân pin (Pin Snap).
     - Thêm các điểm uốn góc dây vuông vắn.
  3. *Quy định thuộc tính dây dẫn điện*:
     - Đặt tên tín hiệu (Signal Name): `BATT+`, `IGN`, `LOW_BEAM`, `HIGH_BEAM`, `GND`.
     - Chọn màu dây tiêu chuẩn: Dây đỏ `RD`, dây đen mass `BK`, dây sọc `RD/BK`.
     - Chọn tiết diện dây: $0.5\,mm^2$, $1.25\,mm^2$, $3.0\,mm^2$.
  4. *Mối nối rẽ nhánh (Splice) & Cọc mass (Ground)*:
     - Chèn mối nối ép nhiệt/hàn siêu âm bằng lệnh `SP`.
     - Nối mass về cọc sườn xe `GP101`.
  5. *Đánh số dây tự động (Auto Wire Numbering)*:
     - Chạy lệnh đánh số tự động: Đánh số tuần tự `101, 102, 103...` hoặc theo trang vẽ.
  6. *Liên kết dây xuyên trang (Off-Sheet References)*:
     - Tạo mũi tên dẫn dây từ Trang 1 (Khoang máy) sang Trang 2 (Cabin).
     - Xem hệ thống tự động điền tọa độ ô lưới liên kết (Ví dụ: `To Sheet 2, Zone B3`).

---

### [Chuyên đề 4] Tự động Kiểm tra & Sửa lỗi Thiết kế (DRC - Design Rule Check)
* **Mục tiêu**: Phát hiện và khắc phục 100% lỗi trước khi ban hành bản vẽ xuống xưởng.
* **Nội dung bài học**:
  1. *Chạy trình kiểm tra quy tắc thiết kế (Phím tắt `F5` hoặc gõ `DRC`)*:
     - Phân loại mức độ: Lỗi đỏ (Error - Không thể sản xuất), Cảnh báo vàng (Warning - Rủi ro kỹ thuật), Thông tin xanh (Info).
     - Tính năng Bấm đúp để bay tới lỗi (Double-click to Zoom to Issue).
  2. *Thực hành xử lý các lỗi thường gặp trong dự án*:
     - Lỗi `ELEC005`: Dây quá nhỏ so với cầu chì bảo vệ (nguy cơ cháy bó dây) $\to$ Cách chọn lại tiết diện dây an toàn.
     - Lỗi `CONN001`: Chân pin rơ-le bị bỏ trống chưa đấu dây.
     - Lỗi `DATA001`: Trùng tên thiết bị hoặc trùng số dây.
     - Lỗi `HARN002`: Dây nối giữa khoang máy và cabin chưa có giắc trung gian.

---

### [Chuyên đề 5] Thiết kế Bộ dây & Định tuyến Bản đồ Vật lý (Harness & Topology)
* **Mục tiêu**: Chuyển đổi mạch nguyên lý trừu tượng thành kích thước vật lý thực tế trên xe.
* **Nội dung bài học**:
  1. *Phân chia bộ dây bằng Harness Wizard*:
     - Tạo Bộ dây khoang máy **`W1`** và Bộ dây táp-lô **`W2`**.
     - Tự động gán giắc cắm theo khu vực `Location`.
  2. *Giải quyết dây xuyên khoang (Cross-Harness Resolution)*:
     - Dùng nút bấm **Fix... (1-click)** để chèn giắc nối trung gian xuyên vách `X100` (Inline Connector), tự động tách dây thành 2 đoạn độc lập.
  3. *Vẽ bản đồ phân bố bộ dây (Topology Canvas)*:
     - Gõ lệnh `SG` (Segment) vẽ thân bó dây chính và các nhánh rẽ.
     - Nhập chiều dài cơ khí thực tế (mm) cho từng đoạn nhánh (Ví dụ: Nhánh tới đèn trái dài `650 mm`, nhánh tới hộp cầu chì dài `400 mm`).
  4. *Bố trí giắc cắm (Placing Connectors)*:
     - Kéo giắc cắm từ danh sách giắc chưa đặt thả vào các đầu nhánh cây Topology.
  5. *Định tuyến tự động & Tính toán độ to bó dây*:
     - Quan sát thuật toán Dijkstra tự động luồn các sợi dây qua các nhánh ngắn nhất.
     - Kiểm tra đường kính bó dây hiển thị theo thời gian thực (`Ø 11.8 mm · 16 wires`).
     - Chọn phụ kiện bọc bảo vệ: Ống ruột gà (Conduit), Băng keo quấn nỉ (Tape), Ống co nhiệt (Heat shrink).

---

### [Chuyên đề 6] Xuất Bản vẽ Bàn gá Formboard 1:1 & Hồ sơ Xưởng Sản xuất
* **Mục tiêu**: Tạo trọn bộ tài liệu sản xuất bàn giao cho công nhân gia công tại xưởng.
* **Nội dung bài học**:
  1. *Tạo bản vẽ Bàn gá đóng đinh tỷ lệ 1:1 (Formboard Drawing)*:
     - Tự động duỗi thẳng và trải phẳng các nhánh dây lên khổ giấy in thực tế (A0 / A1).
     - Hiển thị kích thước nhánh, dung sai cho phép ($\pm 5\,mm$).
  2. *Bảng đầu nối giắc cắm (Connector Pinout Tables)*:
     - Hiển thị bảng đấu nối từng chân: Số chân, Mã số dây, Màu dây, Tiết diện, Mã cosse dập, Mã nút cao su chống nước.
  3. *Xuất bảng tính cắt dây tự động (Cut List CSV)*:
     - Xuất bảng cắt dây cho máy cắt tuốt tự động: Chiều dài cắt từng sợi đã tính bù trừ đoạn tuốt vỏ và uốn lượn.
  4. *Xuất bảng kê vật tư tổng hợp (BOM)*:
     - Thống kê tổng số lượng vỏ giắc, số lượng chân cosse, số lượng seal chống nước và tổng số mét dây theo từng loại màu.
  5. *Xuất bản vẽ in ấn định dạng PDF chất lượng cao*.

---

### [Chuyên đề 7] Quản lý Phiên bản (Release) & Thay đổi Thiết kế (ECO)
* **Mục tiêu**: Quản lý lịch sử sửa đổi chuyên nghiệp, không làm xáo trộn dây chuyền đang sản xuất.
* **Nội dung bài học**:
  1. *Lệnh Phát hành chính thức (Release Command)*:
     - Đóng băng thiết kế phiên bản **Rev A**.
     - Hệ thống **tự động khóa cứng toàn bộ số dây cũ** (`Wire.NumberLocked = true`).
  2. *Thực hiện yêu cầu thay đổi kỹ thuật (ECO - Nâng lên Rev B)*:
     - Tình huống: Khách hàng yêu cầu lắp thêm 2 đèn sương mù mới vào bộ dây `W1`.
     - Vẽ thêm đèn trên sơ đồ nguyên lý $\to$ Chạy lệnh đánh số dây.
     - **Cam kết an toàn tuyệt đối**: Phần mềm giữ nguyên 100% số dây cũ của Rev A, chỉ cấp số mới cho dây đèn sương mù phát sinh.
  3. *Bảng lịch sử phiên bản (Revision Table)*:
     - Tự động điền dòng mới vào khung tên bản vẽ: `Rev B - Thêm cụm đèn sương mù - Ngày - Kỹ sư thực hiện`.

---

### [Phụ lục] Bảng Tra cứu Nhanh Lệnh tắt & Phím tắt (Cheat Sheet)
* Bảng tra cứu đối chiếu nhanh dành cho người dùng chuyển từ AutoCAD sang:

| Thao tác | Phím tắt / Lệnh trong AutoCAD | Phím tắt / Lệnh trong **dcad** | Ý nghĩa trong dcad |
|:---|:---:|:---:|:---|
| Nối dây điện | `L` (Line) | **`W` (Wire)** | Nối dây điện thông minh có kết nối logic |
| Đặt linh kiện | `I` (Insert Block) | **`PD` (Place Device)** | Đặt thiết bị từ kho vào sơ đồ |
| Vẽ đoạn thân bó dây | `PL` (Polyline) | **`SG` (Segment)** | Vẽ đoạn thân/nhánh của bộ dây vật lý |
| Chèn mối nối dây | — | **`SP` (Splice)** | Chèn điểm ép cosse nối chung dây |
| Bắt mass thân xe | — | **`GP` (Ground Point)** | Đặt điểm tiếp địa sườn xe |
| Bật / tắt Lưới | `F7` | **`F7` (GRID)** | Bật lưới bắt điểm tọa độ |
| Khóa vuông góc | `F8` | **`F8` (ORTHO)** | Khóa phương di chuyển ngang / dọc |
| Chế độ bắt điểm | `F9` / `F3` | **`F9` (SNAP)** | Bắt điểm tự động (Pin, Đầu dây, Lưới) |
| Kiểm tra lỗi thiết kế | — | **`DRC` / `F5`** | Quét toàn bộ lỗi điện và lỗi bộ dây |
| Hủy bỏ lệnh | `Esc` | **`Esc` (Cancel)** | Hủy bỏ thao tác vẽ đang làm dở |

---

## 4. Kế hoạch Lộ trình Triển khai Viết Tài liệu

| Giai đoạn | Nội dung công việc | Đầu ra nghiệm thu |
|:---|:---|:---|
| **Giai đoạn 1** | Viết Chuyên đề 0 (`00-from-autocad-to-dcad.md`) & Chuyên đề 1 (`01-workspace-and-navigation.md`) | Kỹ sư cài đặt app, làm quen giao diện và thao tác thành thạo như AutoCAD |
| **Giai đoạn 2** | Viết Chuyên đề 2 (`02-device-and-library.md`) & Chuyên đề 3 (`03-schematic-tutorial.md`) | Hướng dẫn cầm tay chỉ việc vẽ xong mạch đèn pha mẫu |
| **Giai đoạn 3** | Viết Chuyên đề 4 (`04-drc-verification.md`) & Chuyên đề 5 (`05-harness-and-topology.md`) | Chạy kiểm tra lỗi DRC và dựng bản đồ phân bố bộ dây Topology |
| **Giai đoạn 4** | Viết Chuyên đề 6 (`06-formboard-and-shop-docs.md`) & Chuyên đề 7 (`07-revisions-and-eco.md`) | Xuất bản vẽ bàn gá 1:1, Cut List, BOM và quản lý Revision |
| **Giai đoạn 5** | Tổng hợp Phụ lục Cheat Sheet & Đóng gói dự án mẫu thực hành | Trọn bộ cẩm nang hoàn chỉnh hỗ trợ mở offline ngay trong phần mềm |

