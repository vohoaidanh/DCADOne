# Đề xuất Nâng cấp Kiến trúc & Tính năng Chiến lược cho dcad
*(Hướng tới giải pháp CAD Điện Ô tô mã nguồn mở chuẩn công nghiệp, cạnh tranh với Siemens Capital, VeSys, Zuken E3.series và Arcadia)*

> **Mục tiêu tài liệu**: Tài liệu tổng hợp các nghiên cứu chuyên sâu về thị trường phần mềm CAD điện ô tô thương mại, các đề xuất kiến trúc kỹ thuật mới và lộ trình phát triển chức năng (Roadmap v1.5 -> v3.0) nhằm định hướng dcad phát triển lâu dài thành công cụ sản xuất thực chiến cho các xưởng gia công bộ dây (Harness Shops) và các dự án xe điện (EV).

---

## 1. Bối cảnh & Định vị Sản phẩm

Hiện nay, các xưởng sản xuất dây điện vừa và nhỏ, xưởng hoán cải xe điện (EV conversion), đội đua xe sinh viên (Formula Student) và các nhà đóng thùng xe chuyên dụng phần lớn đang dùng **AutoCAD / AutoCAD Electrical + Excel thủ công**:
- **Bất cập lớn**: Bản vẽ AutoCAD chỉ chứa nét vẽ hình học vô hồn, không có dữ liệu kết nối logic. Dữ liệu dây dẫn, chiều dài cắt, danh sách chân cắm, mã vật tư (BOM) phải lập bằng Excel riêng và thường xuyên bị lệch pha khi bản vẽ thay đổi.
- **Rào cản từ phần mềm thương mại**: Các bộ phần mềm chuyên dụng như **Siemens Capital, VeSys, Zuken E3.series** có giá bản quyền cực kỳ đắt đỏ (hàng chục nghìn USD mỗi năm cho một vị trí làm việc), dung lượng cài đặt nặng nề và quy trình triển khai phức tạp.

**dcad** đã xây dựng được nền móng xuất sắc:
- Mô hình dữ liệu hướng thiết bị (**Device-centric - ADR 0001**).
- Quản lý trạng thái bất biến qua Command (**ADR 0005**).
- Tách biệt tương tác và đồ họa (**ADR 0006**).
- Kiến trúc bộ dây dựa trên Topology vật lý (**Harness Topology-First**).

Tài liệu này đề xuất các bước đi tiếp theo để đưa dcad trở thành phần mềm hữu dụng thực tế, thu hẹp khoảng cách với các giải pháp thương mại.

---

## 2. Phân tích So sánh Chuyên sâu với các Phần mềm Thương mại

| Phần mềm thương mại | Phân khúc thị trường | Ưu thế vượt trội đáng học hỏi | Điểm yếu / Khe hở mà dcad có thể khai thác |
|:---|:---|:---|:---|
| **Siemens Capital / VeSys** | Đại gia xe hơi OEM (Tesla, Ford, VinFast) và nhà cung cấp Tier-1 | • Sinh dây tự động theo quy tắc logic (Wire Synthesis)<br>• Quản lý biến thể cấu hình 150% khổng lồ<br>• Xuất dữ liệu thẳng vào máy cắt dây Komax/Schleuniger | Bản quyền cực đắt, phần mềm rất nặng, giao thức nội bộ khép kín, yêu cầu server quản lý license phức tạp. |
| **Zuken E3.series (E3.cable, E3.formboard)** | Xe tải, xe buýt, máy nông nghiệp, tàu hỏa | • Quản lý cáp nhiều lõi (Multi-core) và giáp chống nhiễu (Shielding) cực mạnh<br>• Giắc cắm linh hoạt: hiển thị cả khối hoặc tách lẻ từng chân trên các trang khác nhau<br>• Đồng bộ dữ liệu Live Consistency | Giao diện kiểu cũ (Windows 98/XP style), database nặng, khó phối hợp làm việc qua Git. |
| **Arcadia Harness** | Xưởng gia công bộ dây, xe đua, xe chuyên dụng, EV | • **Mô phỏng điện trực quan thời gian thực (Live Simulation)**: bật công tắc ảo $\to$ rơ-le đóng $\to$ đèn sáng<br>• Tự động tính sụt áp ($\Delta V$) và kiểm tra nổ cầu chì tức thời | Phần mềm Cloud/SaaS tính phí thuê bao theo tháng, phụ thuộc hoàn toàn vào kết nối internet. |
| **EPLAN Harness proD** | Máy công nghiệp, tủ điện & xe chuyên dụng | • Đồng bộ cơ khí 3D và sơ đồ 2D chặt chẽ<br>• Thư viện linh kiện công nghiệp khổng lồ (EPLAN Data Portal) | Trọng tâm nghiêng về điện công nghiệp và tủ điện hơn là dây chuyền sản xuất harness ô tô. |

---

## 3. Top 5 Đề xuất Kiến trúc & Công nghệ Đột phá

```mermaid
flowchart TD
    subgraph Engine["Dcad.Engine (Lõi tính toán)"]
        DCSolver["1. Live DC Solver\n(Tính sụt áp ΔV, định cỡ dây)"]
        CableModel["2. Advanced Cable Model\n(Cáp cao áp EV, cáp xoắn, giáp)"]
        UnrollHelper["5. Formboard Auto-Unroll\n(Tự động trải phẳng bàn gá)"]
    end

    subgraph Integration["Tích hợp Sản xuất & Chuỗi cung ứng"]
        MachineExport["3. Machine Cut List\n(Xuất file Komax / Schleuniger)"]
        KBLVEC["4. KBL / VEC Exchange\n(Chuẩn trao đổi dữ liệu OEM)"]
    end

    Engine --> Integration
```

---

### [PROP-01] Bộ giải Mô phỏng Điện & Tính toán Sụt áp Tức thời (Live DC Solver & Voltage Drop Engine)

- **Động lực kỹ thuật**:
  Hiện tại dcad mới kiểm tra DRC tĩnh (tiết diện dây nhỏ hơn pin, cầu chì nhỏ hơn dây). Trong thiết kế ô tô thực tế, chiều dài dây trên thân xe có thể lên tới 5–8 mét. Nếu dây dài mà tiết diện quá nhỏ, sụt áp sẽ làm đèn bị tối hoặc thiết bị điện tử bị sập nguồn khi khởi động.
- **Đề xuất giải pháp**:
  - Tích hợp một bộ giải mạch DC cơ bản (Linear DC Circuit Solver) vào `Dcad.Engine` dựa trên đồ thị nối mạch `NetBuilder`.
  - Khi thiết bị được khai báo dòng điện tiêu thụ (ví dụ: Đèn pha ăn dòng $I = 4.5A$, Quạt làm mát $I = 15A$):
    - Đọc chiều dài dây vật lý thực tế $L$ từ Topology.
    - Áp dụng định luật Ohm tính toán độ sụt điện áp trên đường dây:
      $$\Delta V = I \times \left(2 \times L \times \frac{\rho}{S}\right)$$
      *(với $\rho = 0.0175\,\Omega\cdot\text{mm}^2/\text{m}$ cho đồng, $S$ là tiết diện dây $mm^2$, nhân 2 cho đường dây lửa + mass).*
  - **Tự động định cỡ dây (Auto Wire Sizing)**: Nếu $\Delta V > 3\%$ (vượt ngưỡng tiêu chuẩn SAE/ISO), dcad tự động hiển thị gợi ý 1-click: *"Nâng tiết diện dây từ $0.5 mm^2$ lên $0.75 mm^2$"*.
  - Kiểm tra dòng phát nhiệt liên tục của bó dây theo tiêu chuẩn **SAE J1128** và **ISO 6722**.

---

### [PROP-02] Mô hình Cáp Ô tô Nâng cao & Giáp Chống Nhiễu (Advanced Cable & Shielding Model)

- **Động lực kỹ thuật**:
  Các dòng xe hiện đại và đặc biệt là Xe điện (EV) có hệ thống dây điện vô cùng phức tạp với nhiều loại cáp tín hiệu và truyền lực đặc thù mà dây đơn thông thường không mô tả được.
- **Đề xuất giải pháp**:
  1. **Cáp xoắn đôi (Twisted Pair)**: Cặp dây CAN_H / CAN_L hoặc FlexRay, khai báo bước xoắn (Twist pitch tính bằng mm).
  2. **Cáp mạng ô tô (Automotive Ethernet 100BASE-T1 / 1000BASE-T1)**: Cáp xoắn đôi bọc giáp hoặc không bọc giáp (UTP / STP).
  3. **Cáp đồng trục Video (Coaxial Cable)**: Cho camera 360 và màn hình thông tin giải trí (FPD-Link, GMSL).
  4. **Cáp cao áp xe điện (EV High Voltage Shielded Cable 400V / 800V - Màu cam)**:
     - Khai báo lớp giáp kim loại bện chống nhiễu EMF (Braided Shield).
     - Hỗ trợ mô hình **Điểm thoát mass giáp (Shield Termination / Pigtail / 360° Backshell)** tại đầu cắm giắc sạc hoặc biến tần inverter.
  5. **Quy tắc kiểm tra DRC cho EV**:
     - Cấm đi chung cáp cao áp (400V/800V) cùng một đoạn ống gen với dây tín hiệu cảm biến 12V/5V để chống nhiễu và bảo đảm an toàn cháy nổ.

---

### [PROP-03] Tích hợp Máy Gia công Cắt & Bấm Cosse Tự động (Automotive Wire Processing Machines)

- **Động lực kỹ thuật**:
  Tại các xưởng sản xuất bộ dây, công nhân không cắt dây thủ công bằng kìm mà dùng các dòng máy tự động tốc độ cao của **Komax** (Thụy Sĩ), **Schleuniger** (Thụy Sĩ) hoặc **Kodera** (Nhật Bản). File Excel/CSV thông thường phải nhập lại bằng tay rất mất thời gian.
- **Đề xuất giải pháp**:
  Xây dựng module xuất định dạng chuyên dụng trong `Dcad.Sdk.Export`:
  1. **Komax TopWin / WPCS Format (.ksw / .csv)**:
     - Định dạng chuẩn cho dòng máy Komax Alpha / Gamma.
     - Dữ liệu bao gồm: Chiều dài cắt dây, Chiều dài tuốt vỏ đầu A / đầu B, Mã linh kiện cosse đầu A / B, Mã nút cao su chống nước (Seal), Lực ép dập cosse (Crimp height/force).
  2. **Schleuniger Cayman Format (.csv)**:
     - Định dạng máy cắt tuốt đa năng Schleuniger UniStrip / MultiStrip.
  3. Tích hợp này giúp dcad có thể đưa ngay vào dây chuyền sản xuất thực tế tại các xưởng gia công mà không cần thêm phần mềm trung gian.

---

### [PROP-04] Hỗ trợ Chuẩn Trao đổi Dữ liệu Mở KBL / VEC (VDA 4964 / VDA 4968)

- **Động lực kỹ thuật**:
  KBL (Kabelbaumliste) và VEC (Vehicle Electric Container) là các chuẩn XML quốc tế được hiệp hội công nghiệp ô tô Đức (VDA) phát triển, được sử dụng bắt buộc bởi các tập đoàn lớn (Volkswagen Group, BMW, Daimler, Stellantis, VinFast) để giao tiếp giữa phòng thiết kế xe và nhà cung cấp bộ dây Tier-1.
- **Đề xuất giải pháp**:
  - Xây dựng thư viện mã nguồn mở `Dcad.Plugins.Vec` hỗ trợ đọc và xuất file `.kbl` (KBL 2.4) và `.vec`.
  - **Lợi ích**:
    - Nhập Topology và chiều dài dây 3D từ các phần mềm CAD cơ khí (CATIA V5/3DExperience, Siemens NX, Creo, SolidWorks).
    - Xuất dữ liệu bộ dây từ dcad cho các nhà máy gia công harness mà không bị bó buộc vào phần mềm thương mại đắt tiền.

---

### [PROP-05] Thuật toán Trải phẳng Bàn gá Formboard Tự động (Formboard Auto-Unroll Layout Helper)

- **Động lực kỹ thuật**:
  Khi chuyển từ mô hình Topology (hình học không gian xe) sang bản vẽ Bàn gá Formboard (tỷ lệ 1:1 để công nhân đóng đinh và cố định dây), các nhánh dây thường bị rối hoặc xếp đè lên nhau. Kỹ sư phải dùng tay kéo và xoay từng nhánh rất mất thời gian.
- **Đề xuất giải pháp**:
  - Xây dựng thuật toán tối ưu hóa hình học 2D:
    - Tự động duỗi thẳng đoạn thân cáp chính (Main trunk) theo phương ngang hoặc chữ L / chữ U phù hợp với kích thước bàn gá tiêu chuẩn (ví dụ bàn 4m x 1m hoặc 6m x 1.2m).
    - Tự động bẻ góc các nhánh rẽ về các góc tiêu chuẩn gia công: $0^\circ, 30^\circ, 45^\circ, 60^\circ, 90^\circ$ mà vẫn bảo toàn tuyệt đối chiều dài thực của từng đoạn nhánh.
    - Phát hiện và tự động giãn cách các đầu giắc cắm (Connectors) để không bị đè lên bảng danh sách chân cắm (Connector Pinout Charts).

---

## 4. Lộ trình Phát triển Tính năng Đề xuất (Roadmap v1.5 -> v3.0)

```
        v1.0 (Hiện tại)                v1.5 (Xưởng sản xuất)             v2.0 (EV & Mô phỏng)            v2.5+ (Cơ khí & Tủ điện)
 ┌───────────────────────────┐     ┌───────────────────────────┐     ┌───────────────────────────┐     ┌───────────────────────────┐
 │ • Schematic & Wire Tools  │     │ • Komax/Schleuniger Export│     │ • Live DC Solver (Sụt áp) │     │ • M13 Panel Layout        │
 │ • NetBuilder & Basic DRC  │ ──► │ • Bàn test điện Cirris/CSV│ ──► │ • High-Voltage EV Pack    │ ──► │ • DIN Rail & Máng cáp     │
 │ • Harness Topology & Wire │     │ • Connector Face View     │     │ • Chuẩn mở KBL / VEC      │     │ • Cầu nối 3D SolidWorks/NX│
 │ • Báo cáo BOM & Formboard │     │ • Thư viện Connector ô tô │     │ • Quản lý biến thể Matrix │     │ • Xuất DXF cắt CNC mặt tủ │
 └───────────────────────────┘     └───────────────────────────┘     └───────────────────────────┘     └───────────────────────────┘
```

### Giai đoạn 1 (v1.5) — Gói Tối ưu hóa Xưởng Sản xuất (Harness Shop Pro Pack)
1. **Machine Cut List**: Xuất file Komax TopWin (.ksw) và Schleuniger Cayman CSV.
2. **Electrical Continuity Test Table**: Xuất kịch bản test thông mạch/chập mạch cho máy test bàn điện (Cirris Tester, CableEye, Cami Research).
3. **Connector Cavity Face View**: Thư viện hiển thị trực quan mặt giắc cắm (vị trí lỗ cắm 1, 2, 3...) ngay trên bản vẽ Formboard giúp công nhân xỏ dây không bị nhầm chân.
4. **Bộ nhập nhanh dữ liệu linh kiện**: Trợ lý trích xuất nhanh thông số giắc cắm từ bản vẽ PDF/DXF của các hãng lớn: TE Connectivity (Ampseal, Deutsch DT), Aptiv (Metri-Pack), Yazaki, Sumitomo.

### Giai đoạn 2 (v2.0) — Gói Xe điện & Mô phỏng Thời gian thực (EV & Simulation Pack)
1. **Live DC Solver**: Mô phỏng sụt áp động trên dây, tự động tính tiết diện tối ưu theo tiêu chuẩn SAE J1128 / ISO 6722.
2. **High-Voltage EV Powertrain Pack**:
   - Dây cao áp màu cam, giáp chống nhiễu 360°, vòng lặp an toàn cao áp **HVIL (High Voltage Interlock Loop)**.
   - DRC chuyên dụng xe điện: Ngăn chặn bố trí dây cao áp đi chung bó với dây tín hiệu nhạy cảm.
3. **KBL / VEC Exporter/Importer**: Đọc và ghi chuẩn KBL 2.4 để trao đổi dữ liệu với các hãng xe lớn.
4. **Bảng ma trận biến thể xe (150% Variant Matrix)**: Quản lý biến thể linh hoạt (ví dụ: xe bản Xăng vs xe Điện, bản Standard vs bản Luxury) trên cùng một bộ dây tổng.

### Giai đoạn 3 (v2.5+) — Gói Bố trí Tủ điện & Cầu nối 3D (Panel Layout & 3D Bridge)
1. **M13 Panel Layout**: Bố trí tủ điện điều khiển và hộp cầu chì/PDU ô tô (thanh ray DIN35, máng cáp xẻ rãnh, tính tỷ lệ đầy máng cáp, xuất bản vẽ đục lỗ CNC).
2. **3D CAD Integration**: Plugin cầu nối trao đổi dữ liệu chiều dài dây thực tế với SolidWorks, Autodesk Inventor, Siemens NX hoặc FreeCAD.

---

## 5. Bảng Đánh giá Mức độ Khả thi & Tác động (Feasibility & ROI Matrix)

| Đề xuất tính năng | Tác động tới người dùng (Value) | Độ phức tạp kỹ thuật (Effort) | Công nghệ / Nền tảng cần dùng |
|:---|:---:|:---:|:---|
| **Komax / Schleuniger Cut List** | ⭐⭐⭐⭐⭐ (Rất cao cho xưởng) | 🟢 Thấp (1–2 tuần) | C# Text/CSV Exporter trong `Dcad.Sdk` |
| **Bàn test điện (Cirris/CableEye)** | ⭐⭐⭐⭐⭐ (Rất cao cho xưởng) | 🟢 Thấp (1–2 tuần) | Thuật toán xuất danh sách điểm nối từ `Net` |
| **Connector Face View (Mặt giắc)** | ⭐⭐⭐⭐ (Cao) | 🟡 Vừa (3–4 tuần) | Mở rộng `Part.Ports` và renderer 2D |
| **Live DC Solver & Tính sụt áp** | ⭐⭐⭐⭐⭐ (Đột phá cạnh tranh) | 🟡 Vừa (3–4 tuần) | Thuật toán giải mạch Ohm/Kirchhoff trên `NetBuilder` |
| **Cáp cao áp EV & Giáp chống nhiễu** | ⭐⭐⭐⭐ (Rất cần cho xe điện) | 🟡 Vừa (3–4 tuần) | Mở rộng thực thể `Cable` và renderer |
| **Formboard Auto-Unroll Layout** | ⭐⭐⭐⭐ (Tiết kiệm thời gian vẽ) | 🔴 Khá cao (4–6 tuần) | Thuật toán tối ưu hình học đồ thị 2D |
| **Chuẩn trao đổi OEM KBL / VEC** | ⭐⭐⭐⭐⭐ (Mở rộng quy mô công nghiệp) | 🔴 Khá cao (6–8 tuần) | Thư viện XML Schema parser cho KBL 2.4/VEC |
| **M13 Panel Layout (Vẽ tủ điện)** | ⭐⭐⭐⭐ (Mở rộng sang công nghiệp) | 🔴 Cao (Đã quy hoạch M13) | Tái sử dụng Topology Engine trên `CadCanvasControl` |

---

## 6. Kết luận & Khuyến nghị

Kiến trúc hiện tại của **dcad** đã đi đúng hướng và có chiều sâu kỹ thuật vượt trội so với các dự án mã nguồn mở khác. Để biến dcad thành công cụ mạnh mẽ và thực chiến:

1. **Khuyến nghị ưu tiên ngắn hạn (Quick Wins)**: Triển khai tính năng xuất file cho **máy cắt dây Komax/Schleuniger** và **máy test điện Cirris/CableEye**. Đây là những tính năng có chi phí phát triển thấp nhưng mang lại giá trị thực tế ngay lập tức cho các xưởng làm dây.
2. **Khuyến nghị vũ khí cạnh tranh (Game Changer)**: Phát triển bộ tính toán **Live DC Solver (Sụt áp)** và **Gói cáp cao áp Xe điện (EV High Voltage)**. Hai tính năng này sẽ đưa dcad trở thành lựa chọn hàng đầu cho các kỹ sư xe điện và xe chuyên dụng, trực tiếp cạnh tranh với các giải pháp đắt đỏ như Arcadia hay VeSys.

