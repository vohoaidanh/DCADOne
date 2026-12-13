# Glossary (English ↔ Tiếng Việt)

| English | Tiếng Việt | Meaning in dcad |
|---|---|---|
| Part | Linh kiện (loại) | Library product identified by manufacturer + MPN: pins and the function blocks it is made of, with values; no drawing (ADR 0023) |
| Device | Thiết bị | A thing in a project with a tag (K3, A10); stores its functions and may have no part (a splice, a ground point, a device not chosen yet) |
| Function | Chức năng | One piece of a device (a coil, a contact, an ECU channel), drawn by its block's symbol |
| Function type (function block) | Loại chức năng | Library definition of a function: named points, links, technical-data fields, I/O kind |
| Product group | Nhóm sản phẩm | Library classification of parts: kind, tag prefix, fields, the functions a new part starts with |
| Symbol | Ký hiệu | Library drawing of one function type; shared by every part, edited in the symbol editor |
| Tag | Ký hiệu thiết bị | Human identifier of a device/harness |
| Port | Cổng / connector của thiết bị | Physical interface of a device (X1) |
| Pin | Chân | Connection point on a port |
| Harness connector / plug | Giắc phía harness | Mating housing on the harness side |
| Housing | Vỏ giắc | Connector body with cavities |
| Cavity | Lỗ (hốc) giắc | Position in a housing for one terminal |
| Terminal | Đầu cos / pin cắm | Crimped contact on a wire end |
| Seal | Gioăng / nút cao su chống nước | Single-wire seal |
| Wire | Dây | Physical conductor between two pins |
| CSA (cross-sectional area) | Tiết diện | mm² |
| Net | Mạng điện / net | Set of electrically connected pins (derived) |
| Signal | Tín hiệu | Name of a net (KL30, CAN_H) |
| Splice | Mối nối (hàn/bấm) | Joint of several wires |
| Ground point | Điểm mass | Body ground (eyelet/stud) |
| Inline connector | Giắc nối giữa 2 harness | Connector pair joining harnesses |
| Harness | Bó dây / harness | Manufactured assembly of wires |
| Topology | Cấu trúc nhánh | Graph of nodes and segments of a harness |
| Node | Nút / điểm rẽ nhánh | Branch point, connector position, fixing |
| Segment | Đoạn bó dây | Bundle section between two nodes, with length |
| Bundle | Bó | Wires running through a segment |
| Protection | Vật liệu bảo vệ | Tape, conduit, sleeve |
| Formboard / nailboard | Bàn dưỡng | 1:1 (or dimensioned) harness manufacturing drawing |
| Wire list / from-to list | Bảng dây (từ – đến) | Report of all wires with ends |
| Cut list | Danh sách cắt dây | Lengths for cutting machines |
| BOM | Danh mục vật tư | Bill of materials |
| Cross-reference | Tham chiếu chéo | Location of related symbols on other sheets |
| Sheet | Trang bản vẽ | Schematic page |
| Zone | Ô lưới trang | Column/row grid used for references |
| Variant / option | Biến thể / tùy chọn | Configuration-dependent presence |
| DRC | Kiểm tra quy tắc thiết kế | Design rule check |
| KBL / VEC | — | VDA 4964 / VDA 4968 harness data exchange formats |
| Underlay | Bản vẽ nền | Imported DWG/DXF shown read-only |
| Face view | Hình mặt giắc | Drawing of a housing face with cavity numbers |
| Wire side / mating side | Phía dây / phía cắm | View direction of a face view |
| Strip length | Chiều dài tuốt vỏ | Insulation removed before crimping |
| Cavity plug | Nút bịt lỗ | Plug for unused cavities in sealed housings |
| Tiling | In ghép tờ | Splitting a 1:1 drawing over several small sheets |
| Release / revision | Phát hành / phiên bản | Frozen state of a design; wire numbers locked |
| Location | Vị trí lắp | Area of the vehicle (engine bay, dash…) |
| Library package (`.dcadlib`) | Gói thư viện | Zipped library folder for sharing |
| ECU | Hộp điều khiển điện tử | Electronic control unit |
| Vehicle controller | Bộ điều khiển xe (kiểu PLC) | Programmable controller for vehicles/mobile machines |
| I/O channel | Kênh vào/ra | Typed ECU pin function (input, output, supply, bus) |
| High-side / low-side output | Ngõ ra cấp dương / ngõ ra kéo mass | Output switching the + side / the ground side of a load |
| I/O list | Bảng I/O | Assignment of signals and loads to controller channels |
| Pinout | Bảng chân ECU | Pin-by-pin description of an ECU connector |
| CAN / LIN | Mạng CAN / LIN | Vehicle communication buses |
| Termination | Điện trở đầu cuối | 120 Ω resistors at both ends of a CAN bus |
| Cable / core | Cáp / lõi cáp | Multi-core cable and its conductors |
| Extension data | Dữ liệu mở rộng | Plugin data attached to core entities |
| Domain pack | Gói chuyên ngành | Plugin set for one field (automation, panel layout) |
