> **Status: partly adopted (2026-10-23).** Not binding. The folder move was not adopted; the adopted rules
> are in [doc-conventions.md](../doc-conventions.md). Review and reasons: [proposals/README.md](README.md).

# Đề xuất Tái cấu trúc Toàn diện Hồ sơ Kỹ thuật & Tài liệu Dự án dcad
*(Professional Software Engineering & CAD Documentation Framework)*

> **Mục tiêu tài liệu**: Tài liệu này đóng vai trò là **Đề án Khung (Framework & Blueprint)** để hướng dẫn các Agent / Developer tiến hành tái cấu trúc, dọn dẹp và chuẩn hóa toàn bộ hệ thống tài liệu kỹ thuật trong thư mục `docs/`. Mục tiêu đưa `docs/` trở thành bộ hồ sơ thiết kế chuẩn công nghiệp (theo chuẩn ISO/IEC/IEEE 29148 và kiến trúc arc42), giúp bất kỳ lập trình viên nào cũng có thể độc lập triển khai tính năng mà không bị mơ hồ về nghiệp vụ hay kiến trúc.

---

## 1. Đánh giá Thực trạng Cấu trúc Tài liệu Hiện tại

### 1.1. Những điểm mạnh đã có
- **Định hướng kiến trúc cấp cao (High-Level Architecture) vững chắc:** Hệ thống 15 bản **ADR** (`docs/adr/0001` → `0015`) định hình rõ triết lý cốt lõi: mô hình hướng thiết bị (*Device-centric*), trạng thái bất biến (*Immutable Snapshot*), lệnh điều khiển (*Command Pattern*), và phân tầng độc lập.
- **Kế hoạch giai đoạn (Milestones):** File `10-implementation-plan.md` vạch ra lộ trình từ M1 đến M10 tương đối rõ ràng về mặt đầu mục công việc.
- **Tài liệu nợ kỹ thuật (Debt Management):** Thư mục `docs/need_to_fix/` theo dõi các lỗi biên và cải tiến qua từng đợt review rất chuyên nghiệp.

### 1.2. Những điểm nghẽn & Thiếu sót lớn
1. **Phân mảnh, trùng lặp và tài liệu "rác" (0-byte):**
   - Tài liệu UI bị phân tán ở 4 nơi khác nhau: gốc `07-ui-ux.md`, thư mục `docs/m5b-schematic-ui/`, thư mục `docs/ui/` (chứa nhiều file 0-byte như `acceptance.md`, `PLAN.md`, `representations.md`) và `docs/proposals/ui-workspaces/`.
   - Lập trình viên không biết đâu là tài liệu chính thức đang có hiệu lực (*Single Source of Truth*).
2. **Thiếu "Đặc tả nghiệp vụ điện" (Domain & Engineering Rules):**
   - Hiện tại tài liệu mới dừng ở mức mô tả: "Vẽ dây thì nối từ pin A sang pin B".
   - **Dev không biết xử lý biên:** Nếu dây nối giữa 2 chân pin khác điện áp thì sao? Quy tắc đánh số dây tự động (*Wire Numbering Scheme*) theo chuẩn IEC hay DIN? Thuật toán tính đường kính bó dây khi có lớp băng dính bọc ngoài? Quy tắc đấu 2 dây vào 1 cọc thì thứ tự dây nào trước dây nào sau?... Thiếu các quy tắc này, Dev sẽ phải "tự bịa logic" dẫn đến việc code xong kỹ sư điện dùng không được.
3. **Thiếu Đặc tả Trạng thái Công cụ (Tool State Machine):**
   - Vẽ CAD là lập trình máy trạng thái (*State Machine*): Khi bấm chuột trái $\to$ rê chuột $\to$ bấm Space $\to$ bấm Esc thì đối tượng hiển thị thế nào? Điểm bắt dính (Snap) ưu tiên cái nào trước?
   - Tài liệu hiện tại chỉ viết dạng văn xuôi mô tả hành vi chung chung, không có bảng chuyển đổi trạng thái (*State Transition Table*) khiến Dev rất dễ bỏ sót các phím tắt, thao tác hủy lệnh hoặc lỗi render rác (*ghost items*).
4. **Thiếu Từ điển dữ liệu chi tiết (Data Dictionary & Constraints):**
   - File `04-domain-model.md` liệt kê các trường, nhưng thiếu: Kiểu dữ liệu tương thích JSON, giá trị mặc định, các điều kiện ràng buộc (*Validation Rules*), tiền điều kiện (*Pre-conditions*) và hậu điều kiện (*Post-conditions*) của từng `IDocumentCommand`.

---

## 2. Khung Cấu trúc Hồ sơ Thiết kế Chuẩn Công nghiệp (Đề xuất)

Hệ thống tài liệu `docs/` sẽ được quy hoạch thành **6 Tập tài liệu (Volumes)** chuyên biệt, logic và không chồng chéo:

```text
docs/
├── 01-product-definition/         # TẬP 1: ĐỊNH HƯỚNG SẢN PHẨM & PHẠM VI (PRD)
├── 02-domain-engineering/         # TẬP 2: ĐẶC TẢ NGHIỆP VỤ & QUY TẮC KỸ THUẬT ĐIỆN
├── 03-architecture-specs/         # TẬP 3: KIẾN TRÚC HỆ THỐNG & MÔ HÌNH DỮ LIỆU (SAD)
├── 04-functional-specs/           # TẬP 4: ĐẶC TẢ TÍNH NĂNG CHI TIẾT & STATE MACHINE (SRS)
├── 05-ui-ux-design-system/        # TẬP 5: THIẾT KẾ GIAO DIỆN & QUY TẮC TƯƠNG TÁC
├── 06-verification-acceptance/    # TẬP 6: KIỂM THỬ, DỮ LIỆU MẪU & NGHIỆM THU
├── adr/                           # ARCHITECTURAL DECISION RECORDS (Lịch sử quyết định)
├── need_to_fix/                   # QUẢN LÝ NỢ KỸ THUẬT & REVIEW (Pending fixes)
└── proposals/                     # ĐỀ XUẤT NGHIÊN CỨU & NÂNG CẤP (Future extensions)
```

---

## 3. Chi tiết Nội dung Từng Tập Tài liệu

### 📂 TẬP 1: ĐỊNH HƯỚNG SẢN PHẨM & PHẠM VI (`01-product-definition/`)
*Mục đích: Cho Dev hiểu "Làm cái gì, cho ai dùng, và giới hạn ở đâu".*

- **`01-vision-scope.md`**: 
  - Tầm nhìn sản phẩm, định vị cạnh tranh (so với Siemens Capital, VeSys, Zuken E3, EPLAN, Arcadia).
  - Ranh giới phiên bản: Phạm vi v1 (Điện ô tô, ECU, Wire Harness); Phạm vi v2+ (Tủ điện công nghiệp, Bố trí layout 3D, KBL/VEC import/export).
  - Danh mục các tính năng dứt khoát không làm (*Non-goals*).
- **`02-user-personas-workflows.md`**: 
  - Chân dung người dùng (Kỹ sư thiết kế hệ thống, Thợ gia công bộ dây, Thợ lắp tủ điện).
  - Luồng nghiệp vụ xuyên suốt (*End-to-End Workflows*): Từ vẽ Schematic $\to$ Xây dựng Topology $\to$ Định tuyến dây tự động $\to$ Kiểm tra DRC $\to$ Xuất tài liệu xưởng sản xuất (BOM, Cut list).
- **`03-glossary-standards.md`**: 
  - Từ điển thuật ngữ chuẩn (Net, Wire, Core, Cable, Splice, Cavity, Terminal, Formboard, Nailboard...).
  - Danh mục các tiêu chuẩn công nghiệp áp dụng (IEC 60617, IEC 81346, SAE J1128, ISO 6722).

---

### 📂 TẬP 2: ĐẶC TẢ NGHIỆP VỤ & QUY TẮC KỸ THUẬT ĐIỆN (`02-domain-engineering/`)
*Mục đích: Bản đặc tả logic nghiệp vụ điện thuần túy. Lập trình viên không cần có bằng kỹ sư điện đọc vào vẫn hiểu và cài đặt đúng thuật toán.*

- **`01-connectivity-and-nets.md`**: 
  - Thuật toán thông mạch: Khi nào 2 dây tạo thành 1 Net? 
  - Cơ chế bắc cầu xuyên qua `InlineConnector`, qua `Splice`, qua cọc nối đất `GroundPoint`.
  - Quy tắc phân giải tên tín hiệu (Signal Name Resolution).
- **`02-wire-numbering-schemes.md`**: 
  - Các chế độ đánh số dây: Tuần tự toàn cục (`W001`, `W002`), theo tọa độ bản vẽ (`Sheet.Zone`), theo tên tín hiệu (`Net-derived`).
  - Quy tắc khóa số dây (`NumberLocked`) khi phát hành phiên bản.
- **`03-harness-engineering-rules.md`**: 
  - Công thức tính đường kính bó dây: $D = \text{Factor} \times \sqrt{\sum d_i^2}$.
  - Công thức tính chiều dài cắt dây thực tế: Tổng chiều dài segment + độ bù đầu cos/giắc cắm (`WireEndAllowance`).
  - Hệ số uốn cong dây dẫn tối thiểu và quy tắc đi dây qua máng cáp (`Duct Fill Ratio`).
- **`04-drc-rules-catalog.md`**: 
  - Từ điển toàn bộ mã kiểm tra quy tắc thiết kế (DRC): `DATA001` → `DATA015`, `ELEC001` → `ELEC020`, `HARN001` → `HARN015`.
  - Chi tiết từng quy tắc: Tên rule, mức độ (Warning/Error), điều kiện kiểm tra, công thức toán học, thông điệp song ngữ (EN/VI) và hành động click-to-zoom sửa lỗi.

---

### 📂 TẬP 3: KIẾN TRÚC HỆ THỐNG & MÔ HÌNH DỮ LIỆU (`03-architecture-specs/`)
*Mục đích: Bản vẽ kỹ thuật cho Senior Dev / Tech Lead nắm vững cấu trúc hệ thống.*

- **`01-layered-architecture.md`**: 
  - Quy tắc phân tầng nghiêm ngặt: `Core` $\leftarrow$ `Engine` $\leftarrow$ `Canvas` $\leftarrow$ `Canvas.Avalonia` $\leftarrow$ `App`.
  - Bảng ma trận phụ thuộc giữa các project con.
- **`02-domain-model-schema.md`**: 
  - Lược đồ dữ liệu chi tiết của `ProjectDocument` và toàn bộ các thực thể (Records).
  - Chi tiết từng trường dữ liệu, kiểu dữ liệu, quan hệ khóa, giá trị mặc định và ràng buộc toàn vẹn (*Invariants*).
- **`03-command-pipeline-undo-redo.md`**: 
  - Hệ thống `IDocumentCommand` và `DocumentStore`.
  - Danh mục toàn bộ các Command: Input parameters, Pre-conditions (điều kiện hợp lệ để chạy), Action trên snapshot, Undo rollback logic.
- **`04-storage-and-file-format.md`**: 
  - Định dạng thư mục dự án `.dcadproj` và file JSON.
  - Cơ chế chống xung đột khi nhóm kỹ sư làm việc đồng thời qua Git.
  - Cơ chế tự động lưu (Autosave), file tạm, và phục hồi sự cố (Crash Recovery).
- **`05-extensibility-and-plugins.md`**: 
  - Hệ thống mở rộng thông qua thuộc tính `Ext` (JSON).
  - Hướng dẫn xây dựng Plugin bên ngoài thông qua `Dcad.Sdk`.

---

### 📂 TẬP 4: ĐẶC TẢ TÍNH NĂNG CHI TIẾT & STATE MACHINE (`04-functional-specs/`)
*Mục đích: Hướng dẫn chi tiết từng công cụ vẽ để Dev viết Unit Tests và code tính năng.*

- **`01-schematic-wire-tool.md`**: 
  - Bảng máy trạng thái (*State Transition Table*) của `WireTool`:
    - `Idle` $\to$ `HoverPin` $\to$ `StartClick` $\to$ `RubberBanding` $\to$ `EndClick` $\to$ `Committed`.
  - Thuật toán tự bẻ góc vuông Orthogonal (L-shape, Z-shape), độ dài đoạn rẽ tối thiểu (`Stub length`).
  - Xử lý tình huống đặc biệt: Click vào thân dây để chèn mối nối `Splice`; cắm dây thứ 2 vào 1 pin (hộp thoại nhắc 2-wire prompt).
- **`02-schematic-symbols-devices.md`**: 
  - Kéo thả linh kiện từ thư viện, xoay (`Space`), lật (`M`), phím tắt đặt nhanh `PD`.
  - Cơ chế tự động gán Tag thiết bị (`DeviceTagSuggester`).
- **`03-selection-transform-mechanics.md`**: 
  - Chọn đơn, chọn quét vùng (Window selection vs Crossing selection).
  - Kéo di chuyển linh kiện: Cơ chế dây co giãn và tự động định tuyến lại theo góc vuông.
- **`04-cross-references-engine.md`**: 
  - Cơ chế tham chiếu chéo giữa các trang bản vẽ (Off-sheet connectors, Relay coil $\leftrightarrow$ Contacts).
  - Định dạng chuỗi tham chiếu `/Trang.TọaĐộ` (ví dụ: `/2.B4`).
- **`05-harness-topology-tools.md`**: 
  - Công cụ vẽ phân đoạn bó dây (`SegmentTool`), điểm nối nhánh (`NodeTool`), vòng đai cố định (`FixingTool`).
- **`06-reports-and-exports.md`**: 
  - Trích xuất danh sách dây cắt (Cut list), bảng đấu nối (From-To list), danh mục vật tư (BOM), danh sách đầu nối giắc cắm (Connector Pinout table).

---

### 📂 TẬP 5: THIẾT KẾ GIAO DIỆN & TƯƠNG TÁC (`05-ui-ux-design-system/`)
*Mục đích: Bản vẽ thiết kế UI/UX cho Frontend / Avalonia Developer.*

- **`01-shell-layout-and-docking.md`**: 
  - Bố cục màn hình chuẩn: Menu bar 1 dòng, Command bar 36px, Left Navigator (Pages/Devices/Parts), Right Vertical Toolstrip 40px, Properties sidebar, Bottom Drawer (DRC/Log), Status bar 24px.
- **`02-design-tokens-and-styles.md`**: 
  - Bảng mã màu chuẩn kỹ thuật (Theme Sáng / Tối).
  - Bảng quy chuẩn độ dày nét vẽ (mm trên giấy vs pixel trên màn hình): Đường bao khung tên, đường dây điện, thân linh kiện, điểm nối.
  - Phông chữ kỹ thuật (Inter / Noto Sans / JetBrains Mono) hỗ trợ trọn vẹn tiếng Việt.
- **`03-canvas-interaction-guidelines.md`**: 
  - Quy chuẩn thao tác chuột: Lăn chuột zoom, giữ chuột giữa pan màn hình, nhấp đúp xem thuộc tính.
  - Hệ thống hiển thị lưới điểm (Dot Grid) và ưu tiên bắt dính (Snap Priority: Pin > Vertex > Grid).
- **`04-keyboard-shortcuts-matrix.md`**: 
  - Ma trận phím tắt toàn hệ thống, đối chiếu với thói quen người dùng CAD và IDE để tránh xung đột.
- **`05-inspectors-and-dialogs.md`**: 
  - Thiết kế chi tiết cho từng bảng điều khiển: Properties Panel (hỗ trợ nhập số theo Locale `,` và `.`), New Device Dialog, Part Picker, Page Properties.

---

### 📂 TẬP 6: KIỂM THỬ, DỮ LIỆU MẪU & NGHIỆM THU (`06-verification-acceptance/`)
*Mục đích: Để QA kiểm thử, viết kịch bản tự động hóa và đối soát nghiệm thu.*

- **`01-acceptance-criteria.md`**: 
  - Tiêu chuẩn nghiệm thu từng tính năng theo mẫu chuẩn: `Given - When - Then`.
- **`02-golden-sample-projects.md`**: 
  - Đặc tả 2 dự án mẫu chuẩn dùng làm đối chuẩn:
    1. Dự án Ô tô: Bộ dây đèn pha và điều khiển còi xe (`Headlamp Sample`).
    2. Dự án Công nghiệp: Tủ điện điều khiển bơm nước (`Cabinet & Pump Sample`).
- **`03-performance-budgets.md`**: 
  - Bộ chỉ số hiệu năng bắt buộc:
    - Thời gian mở dự án 50 trang < 1.5 giây.
    - Tốc độ phản hồi zoom/pan luôn đạt 60 FPS với 5.000 đối tượng đồ họa.
    - Không cấp phát bộ nhớ rác (Gen-0 GC) trên đường dẫn render liên tục.

---

## 4. Kế hoạch Hành động để Agent Triển khai (Migration & Action Plan)

Agent khi nhận nhiệm vụ tổ chức lại tài liệu sẽ thực hiện tuần tự 4 bước sau:

### Bước 1: Khởi tạo Cây thư mục Mới
Tạo 6 thư mục từ `01-product-definition/` đến `06-verification-acceptance/`.

### Bước 2: Di chuyển & Phân loại Tài liệu Hiện có
| Tài liệu hiện tại | Đích đến mới | Hành động |
|:---|:---|:---|
| `01-product-vision.md`, `02-market-analysis.md` | `01-product-definition/` | Biên tập lại thành PRD |
| `03-architecture.md`, `05-file-format.md`, `15-extensibility.md` | `03-architecture-specs/` | Tách nhỏ và chuẩn hóa |
| `04-domain-model.md`, `06-harness-engine.md`, `12-harness-workflow.md` | `02-domain-engineering/` & `03-architecture-specs/` | Tách logic nghiệp vụ điện khỏi cấu trúc kỹ thuật |
| `docs/m5b-schematic-ui/*.md` | `04-functional-specs/` & `05-ui-ux-design-system/` | Chuyển thành đặc tả chi tiết |
| `13-shop-documents.md` | `04-functional-specs/06-reports-and-exports.md` | Chuẩn hóa tài liệu báo cáo |
| `07-ui-ux.md` | `05-ui-ux-design-system/` | Cập nhật theo thiết kế M5b mới |
| `docs/ui/` (các file 0-byte) | **Xóa bỏ** | Dọn rác tránh gây hiểu nhầm |

### Bước 3: Điền khuyết các nội dung cốt lõi
1. Bổ sung các bảng **State Machine** cho từng Tool vẽ.
2. Bổ sung chi tiết catalog mã lỗi DRC (`02-domain-engineering/04-drc-rules-catalog.md`).
3. Chuẩn hóa quy tắc xử lý số thực đa ngôn ngữ (Localization) và phân quyền Command.

### Bước 4: Thiết lập Quy tắc "Nguồn Chân lý Duy nhất" (Single Source of Truth)
- Mỗi quy định hoặc tính năng chỉ nằm tại một file tài liệu duy nhất.
- Tất cả các tài liệu khác muốn nhắc đến chỉ được dùng liên kết tham chiếu (link markdown), tuyệt đối không copy paste lặp lại nội dung.

---
*Tài liệu được khởi tạo tại: `docs/proposals/documentation-framework-proposal.md`*

