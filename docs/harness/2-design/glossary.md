# Harness glossary

The words of the harness design and of dcad's screens, in English and Vietnamese. English terms are those a harness
engineer reads in Capital, EPLAN, maker catalogues and shop documents; where the trade uses two words, both are given and
the first is dcad's. Status: started 2026-12-23 in the discussion of layer 1; completed with layer 2 the same day.

## The harness and its layout

| English | Vietnamese | Meaning in dcad |
|---|---|---|
| **harness** (wire harness, wiring harness) | bó dây | Wires and cables the shop makes and delivers as one item: part number, revision, cut list, labels (D-H25) |
| **topology** (harness layout) | sơ đồ nhánh | The branches of a harness: nodes and segments with lengths. A harness may have none |
| **segment** | đoạn | A piece of a branch between two nodes; has a length (a number, D-H05) |
| **node** | nút | An end or a joint of segments: a connector end, a breakout, a splice, a clip, a grommet |
| **breakout** (branch point) | điểm rẽ nhánh | A node where a branch leaves the main bundle |
| **bundle** | bó (phần dây trên một đoạn) | The wires running along a segment; **bundle diameter** = đường kính bó |
| **formboard** (nailboard, harness board) | bàn gá | The board the harness is laid out on; the full-size drawing of it is an add-on (D-H06) |
| **harness drawing** | bản vẽ bó dây | The dimensioned, not-to-scale drawing printed on A3 (D-H05) |
| **cabinet wiring** (panel wiring, internal wiring) | dây trong tủ | A harness with no topology that belongs to a cabinet (D-H11) |
| **unassigned wire** | dây chưa gán | A wire in no harness |
| **wire between harnesses** (cross-harness wire) | dây qua hai bó | A wire whose ends are in housings of two harnesses; fixed by an inline connector |
| **entry node** | nút vào tủ | A node where wires enter a cabinet (gland, grommet); each wire has a length inside (D-H33) |
| **path** (route) | đường đi của dây | The segments a wire runs along, found by dcad |

## Wires and cables

| English | Vietnamese | Meaning in dcad |
|---|---|---|
| **wire** | dây | A conductor between two ends; has number, colour, size (CSA), type |
| **cross-section** (CSA, wire size) | tiết diện | mm² or AWG |
| **wire type** | loại dây | e.g. FLRY-A, FLRY-B, TXL |
| **cable** (multi-core cable) | cáp (nhiều lõi) | Several cores in one sheath, with its own part and outer diameter (D-H24) |
| **core** | lõi | A wire inside a cable |
| **shield** (screen), **drain wire** | lưới chống nhiễu, dây thoát nhiễu | The cable's core `SH`: a wire with its own end, grounded or free (D-H44) |
| **twisted pair** | dây xoắn đôi | Bought: a cable of two cores (D-H24). Twisted by the shop: a **twist group** of ordinary wires, a note only (D-H36) |
| **twist group** | nhóm xoắn | Wires the shop twists together; marked on the wires (`T1`) |
| **run** | tuyến dây | The wire pieces joined through inline or bulkhead connectors; they share one number (D-H37) |
| **wire piece** | đoạn dây (theo bó) | One wire of a run, in one harness; shown `W1-1023` |
| **cut length** | chiều dài cắt | The length the wire is cut to |
| **strip length** | chiều dài tuốt vỏ | The insulation stripped at an end |
| **end allowance** | phần chừa thêm ở đầu dây | Added at each end beyond the topology |
| **service loop** | đoạn võng dự phòng | Extra length left for service |
| **spare wire** (dead-end wire) | dây dự phòng, dây cụt | A wire whose far end is folded back and taped (D-H17) |
| **wire end** (dead end) | đầu cụt | Where a spare wire's free end lands: a connection device with one point, tagged by dcad (D-H38) |
| **flying leads** (pigtail) | dây liền thiết bị | Wires that come attached to a device |

## Connectors and ends

| English | Vietnamese | Meaning in dcad |
|---|---|---|
| **connector** | giắc | A set of pins a harness mates with |
| **mating connector** (harness-side connector) | giắc phía bó, giắc đối diện | The one on the harness that plugs into the device's |
| **harness end** | đầu phía bó | The harness side of one port of a device: a housing, a splice, the rings on a stud (code: `HarnessConnector`) |
| **real end** | điểm đấu thật | Where a wire really ends on the harness when its device is plugged into a slot (HADR-0004) |
| **inline mark** | dấu giắc nối giữa | The small symbol that stands for an inline connector on the schematic until a full symbol is drawn (HADR-0001) |
| **header** (device-side connector) | giắc phía thiết bị | The connector on the device (X1, X2 of an ECU) |
| **housing** (connector housing) | vỏ giắc | The plastic body with cavities; a part |
| **cavity** | lỗ giắc | One place in a housing for a terminal; numbered like the pin by default (D-H15) |
| **terminal** (crimp terminal, contact) | đầu cos, chân bấm | Crimped on the wire end and pushed into a cavity |
| **terminal without a housing** (direct terminal) | cos đấu trực tiếp | Lands on the device itself: ring, push-on, fork, one-way connector, ferrule, bare end (HADR-0009) |
| **ring terminal** (eyelet) | cos vòng | A terminal for a stud |
| **push-on** (receptacle, faston) | cos ghim | A terminal for a tab |
| **fork terminal** (spade) | cos chỉa | A terminal for a screw |
| **one-way connector** | giắc một chân | One wire, one contact: the lead of a lamp |
| **tail** | đuôi dây | A wire of an end without a housing as the drawing shows it, with its terminal, pin and number |
| **component built into the harness** | linh kiện lắp trong bó | A diode, a resistor, an inline fuse holder the shop crimps into the wires (D-H92) |
| **ferrule** (wire-end ferrule) | cos pin (đầu cos ống) | A terminal for a screw terminal block |
| **wire seal** | gioăng dây | Seals a wire in a sealed housing |
| **cavity plug** (blind plug) | nút bịt lỗ | Closes an empty cavity |
| **double crimp** | bấm đôi | Two wires in one terminal / cavity (a bridge, D-H13) |
| **inline connector** | giắc nối giữa (hai bó) | A connector between two harnesses (D-H09) |
| **bulkhead connector** (feed-through connector) | giắc vách | A connector through a cabinet wall, a housing on each side (D-H19) |
| **stud** (ground stud), **ground point** | cọc, điểm mát | Takes ring terminals, a limited number (D-H16) |
| **terminal block** | cầu đấu | Screw or spring terminals inside a box |
| **splice** (ultrasonic splice, butt splice) | mối nối (hàn siêu âm, ống nối) | Several wires joined on the harness |
| **bridge** (jumper) | cầu nối | Pins joined: built into the part, or a wire the shop makes (D-H13) |
| **view side** ("viewed from wire side / mating side") | hướng nhìn mặt giắc | Printed on every connector chart |

## Boxes and fixings

| English | Vietnamese | Meaning in dcad |
|---|---|---|
| **cabinet** (enclosure, control box) | tủ (tủ điện, mainbox) | A device that other devices belong to |
| **fuse box** / **relay box** (power distribution box) | hộp cầu chì / hộp rơ-le | Bought ready, with slots and connectors |
| **slot** (fuse slot, relay socket) | khe cắm, đế | A place in a holder a device plugs into (D-H23) |
| **plugged into** | cắm vào | A device in a slot: its pins meet the slot's without a wire |
| **cable gland** (PG gland, M gland) | ốc siết cáp | Where a cable or wires go through a wall |
| **grommet** | nút cao su xuyên vách | A rubber passage through a panel |
| **clip** (fixing, P-clip, cable tie) | kẹp, dây rút | Holds the harness to the vehicle |
| **protection**: tape, conduit (corrugated tube), sleeve (braided sleeve), heat-shrink | băng quấn, ống ruột gà, ống lưới, ống co nhiệt | Covers a segment |

## Shop documents

| English | Vietnamese |
|---|---|
| **connector chart** (pin-out table) | bảng giắc |
| **cut list** (wire list for cutting) | bảng cắt dây |
| **splice list** | bảng mối nối |
| **continuity test table** (electrical test table) | bảng thử thông mạch (của một bó) |
| **system test table** | bảng thử thông mạch xuyên bó |
| **option expression** (variant code) | biểu thức tuỳ chọn |
| **bill of materials** (BOM) | bảng vật tư |
| **wire marker**, **harness label** | nhãn dây, nhãn bó |
| **release** (revision) | phát hành (phiên bản) |
