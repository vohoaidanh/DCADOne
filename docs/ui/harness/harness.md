# Harness workspace

> **Replaced by [docs/harness](../../harness/README.md) and its mockup `docs/harness/ui/studio.html` (2026-12-26, D-H03, D-H48, D-H100).** Kept as a source; nothing here is to be built.

Mockups: [harness.html](harness.html) (workspace) and [formboard.html](formboard.html) (formboard drawing and
connector tables) — canonical for layout. Catalogue data: [harness.data.js](harness.data.js); the tables marked
*generated* are produced by `node docs/ui/tools/gen-md.mjs`. Plan: **U4.1…U4.11** ([PLAN.md](../PLAN.md)),
which is the user interface of milestones M7 / M7b ([12-harness-workflow.md](../../12-harness-workflow.md),
[13-shop-documents.md](../../13-shop-documents.md), [06-harness-engine.md](../../06-harness-engine.md)).

Ideas come from how harness-design tools such as Siemens Capital organise the work (bundle canvas, object
folders, automatic part selection, length and diameter calculation, formboards with connector tables). Only
public UI ideas are used; no code, artwork, symbols or trademarked names (D-04).

**Main difference from tools that keep logic and harness designs apart:** in dcad the schematic and the
harness are one `ProjectDocument`. Lengths, bundle diameters and harness assignment are derived data,
recalculated for every snapshot, so they are always consistent — there is no "synchronise from schematic"
step. Instead the **Changes** tab (HC-NAV-03) lists what changed on the schematic since the last release.

## 1. Documents

<!-- BEGIN GENERATED: docs -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| HC-DOC-01 | Topology | Topology | U4.1 | Canvas: nodes, bundle segments, connectors, splices, fixings, protections; real length per segment independent of the drawing. Kind registered in U4.1, editing from U4.3. |
| HC-DOC-02 | Formboard | Bàn gá | U4.1 | Sheet of kind Formboard (CORE-A3) generated from the topology; content from U4.8 (FB-*). |
| HC-DOC-03 | Connector table | Bảng đầu nối | U4.1 | Grid: one block per connector, one row per cavity, face view on the right; content from U4.5 (HC-TAB-*). |
| HC-DOC-04 | Assignment | Phân bổ | U4.1 | Grid: one row per connector — device, location, harness, source (rule / manual / none); location rules on top. Content from U4.2. |
| HC-DOC-05 | BOM and shop documents | Vật tư và tài liệu xưởng | U4.1 | Previews of harness BOM, cut list, splice sheet, test table, wire markers; content from U4.9. |
<!-- END GENERATED: docs -->

## 2. Left column

<!-- BEGIN GENERATED: nav -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| HC-NAV-01 | Project | Dự án | U4.1 | Harnesses W1, W2 ▸ Topology · Formboard · Connector table · BOM / shop docs; Assignment; schematic pages (read-only; double-click switches workspace). Flags ⚠ DRC, 🔒 released. The title-bar "Active harness" selector follows the active document. |
| HC-NAV-02 | Harness ▸ Objects | Bộ dây ▸ Đối tượng | U4.1 | Folders Unplaced connectors · Unrouted wires (always first) · Connectors (used / total cavities, ✓ / ⚠) · Splices · Nodes · Bundles · Fixings · Protections · Wires · Cables. Drag an unplaced connector onto an end node (U4.3). |
| HC-NAV-03 | Harness ▸ Changes | Bộ dây ▸ Thay đổi | U4.10 | Schematic changes since the last release that affect this harness: new wires not routed, new connectors not placed, CSA changes that grow a bundle. Baseline from .backup / Git (CORE note H5). |
| HC-NAV-04 | Parts | Linh kiện | U4.1 | Housings, terminals, seals, clips, grommets, tapes / conduits; "compatible with selection" filter (U4.5). |
<!-- END GENERATED: nav -->

The title bar shows an **Active harness** selector next to the workspace selector; it follows the active
document and can be changed with Ctrl+Shift+H (U4.1).

## 3. Quick tool strip

<!-- BEGIN GENERATED: toolstrip -->
- **topology**: Select (HR-HOME-04) · Segment (HR-TOPO-01) · Branch (HR-TOPO-02) · Splice node (HR-TOPO-06) · Fixing (HR-TOPO-07) · Connector (HR-TOPO-05) · Add protection (HR-COMP-05) · Route via (HR-WIRES-02) · │ · Set length (HR-TOPO-10) · Scale to length (HR-TOPO-11) · │ · Fit content (HR-VIEW-01)
- **formboard**: Select (HR-HOME-04) · Dimension (HR-FB-09) · Connector tables (HR-FB-03) · Board fixture (HR-FB-10) · BOM balloons (HR-FB-11) · │ · Fit content (HR-VIEW-01)
<!-- END GENERATED: toolstrip -->

The Connector table, Assignment and BOM documents are grids: no tool strip.

## 4. Ribbon

<!-- BEGIN GENERATED: ribbon -->
#### Home · Trang chủ

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-HOME-01 | Clipboard | Paste | Dán | `Ctrl+V` | large | U4.3 | Paste copied nodes, segments and fixings (topology). |  |
| HR-HOME-02 | Clipboard | Copy | Sao chép | `Ctrl+C` | small | U4.3 | Copy nodes, segments, fixings. |  |
| HR-HOME-03 | Clipboard | Delete | Xoá | `Del` | small | U4.3 | Delete a segment; the two neighbours join when the node between them holds nothing else. |  |
| HR-HOME-04 | Select | Select | Chọn | `Esc` | large | U4.1 | Click, window selection, drag nodes (U4.3). |  |
| HR-HOME-05 | Select | Select route | Chọn đường đi |  | small | U4.4 | Select every segment the selected wires / connector run through. |  |
| HR-HOME-12 | Select | Select branch | Chọn nhánh |  | small | U4.3 | Select a whole branch from this node out to its connectors. |  |
| HR-HOME-06 | Harness | New harness | Bộ dây mới | `HN` | large | U4.2 | Tag (suggested W3), name, part number, variant. |  |
| HR-HOME-07 | Harness | Active harness `W1 · Front ▾` | Bộ dây đang làm |  | combo | U4.2 | Same as the title-bar selector (HC-NAV-01); Ctrl+Shift+H. |  |
| HR-HOME-08 | Harness | Harness properties | Thuộc tính bộ dây |  | small | U4.2 | Tag, name, part number, variant, status. |  |
| HR-HOME-09 | Snap | Grid snap | Bắt lưới | `F7` | toggle | U4.3 | Grid snap on topology / formboard. |  |
| HR-HOME-10 | Snap | Object snap | Bắt đối tượng | `F3` | toggle | U4.3 | Snap to nodes, segments, ends. |  |
| HR-HOME-11 | Snap | Grid `10 mm ▾` | Lưới |  | combo | U4.3 | Topology grid 5 / 10 / 20 mm. |  |

#### Workflow · Quy trình

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-WF-01 | Set up | Harness wizard | Trình tạo bộ dây |  | large | U4.2 | Step 1 — propose harnesses from locations, create harnesses + rules in one undo step. | M7-T9 |
| HR-WF-02 | Set up | Assignment | Phân bổ |  | large | U4.2 | Step 2 — open the Assignment grid. | M7-T9 |
| HR-WF-03 | Connect | Fix cross-harness | Xử lý dây hai bộ |  | large | U4.2 | Step 3 — inline-connector wizard for HARN002. | M7-T2 |
| HR-WF-04 | Connect | Auto-fill parts | Tự điền linh kiện |  | large | U4.5 | Step 4 — fill housings / terminals / seals with exactly one valid option. | M7-T14 |
| HR-WF-05 | Topology | Draft topology | Topology nháp |  | large | U4.3 | Step 5 — trunk + one branch per connector. | M7-T11 |
| HR-WF-06 | Topology | Route wires | Đi đường dây |  | large | U4.4 | Step 6 — shortest paths; unrouted wires reported. | M7-T4 |
| HR-WF-07 | Finish | Protections | Bảo vệ |  | large | U4.6 | Step 7 — suggest tape / conduit by bundle Ø. |  |
| HR-WF-08 | Finish | Check | Kiểm tra | `F9` | large | U4.7 | Step 8 — harness DRC. | M7-T6 |
| HR-WF-09 | Finish | Formboard | Bàn gá |  | large | U4.8 | Step 9 — create / update the formboard drawing. | M7-T8 |
| HR-WF-10 | Finish | Outputs | Xuất tài liệu |  | large | U4.9 | Step 10 — export shop documents (release itself is M6-T6). |  |

#### Topology · Topology

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-TOPO-01 | Draw | Segment | Đoạn bó | `SG` | large | U4.3 | Click a node / point, click the next point, type the length (mm). | M7-T3 |
| HR-TOPO-02 | Draw | Branch | Rẽ nhánh | `BR` | small | U4.3 | Click a segment = split it and create a branch node (CMD-SPLITSEG). |  |
| HR-TOPO-03 | Draw | Node | Node | `N` | small | U4.3 | Free node. |  |
| HR-TOPO-04 | Draw | Join nodes | Gộp node | `J` | small | U4.3 | Merge two nodes (CMD-SPLITSEG / JoinNodes). |  |
| HR-TOPO-05 | Place | Connector | Đầu nối | `X` | large | U4.3 | Attach an unplaced connector to an end node (HarnessConnector.NodeId). |  |
| HR-TOPO-06 | Place | Splice node | Node mối nối | `SP` | small | U4.3 | Splice node on a segment at a position in mm. |  |
| HR-TOPO-07 | Place | Fixing | Kẹp | `CL` | small | U4.3 | Clip / grommet node (part chosen in U4.6). |  |
| HR-TOPO-08 | Place | Ground eyelet | Vòng mass |  | small | U4.3 | Ground node. |  |
| HR-TOPO-09 | Place | Label | Nhãn |  | small | U4.3 | Harness label position. |  |
| HR-TOPO-10 | Length | Set length | Đặt chiều dài | `LEN` | large | U4.3 | Real length of the segment, independent of the drawing. |  |
| HR-TOPO-11 | Length | Scale to length | Theo tỉ lệ thật |  | small | U4.3 | Move nodes so drawing = 1:1 (CMD-ROUTEVIA MoveNodes). | M7-T11 |
| HR-TOPO-12 | Length | Tolerance | Dung sai |  | small | U4.3 | ± mm for the selected segments. |  |
| HR-TOPO-16 | Layout | Straighten | Nắn thẳng |  | small | U4.3 | Align the nodes of a branch. |  |
| HR-TOPO-17 | Layout | Rotate branch | Xoay nhánh |  | small | U4.3 | Rotate a branch around its root node. |  |
| HR-TOPO-13 | Edit harness | Split harness | Tách bộ dây |  | small | U4.10 | Region → W1a / W1b with proposed inline connector. | M7-T13 |
| HR-TOPO-14 | Edit harness | Merge harnesses | Gộp bộ dây |  | small | U4.10 | Remove the inline connector, re-join wires. | M7-T13 |
| HR-TOPO-15 | Edit harness | Inline connector | Đầu nối trung gian |  | small | U4.10 | Insert an inline connector into a segment. | M7-T2 |

#### Components · Linh kiện

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-COMP-01 | Connector | Housing | Vỏ giắc |  | large | U4.5 | Housing for the connector; suggested from the port mating parts (CMD-CAVITY SetHousing). |  |
| HR-COMP-02 | Connector | Terminals | Đầu cos |  | small | U4.5 | Terminal by CSA and compatibility. |  |
| HR-COMP-03 | Connector | Seals | Gioăng |  | small | U4.5 | Seal by wire outer diameter; plugs for empty cavities (CORE-C5). |  |
| HR-COMP-04 | Connector | Auto-fill | Tự điền |  | large | U4.5 | Fill every cavity with exactly one valid option; others listed. | M7-T14 |
| HR-COMP-05 | Protection | Add protection | Thêm lớp bảo vệ | `PR` | large | U4.6 | Tape / conduit / sleeve on the selected segments; size from bundle Ø (CMD-PROT). |  |
| HR-COMP-06 | Protection | Offsets | Khoảng lùi |  | small | U4.6 | Start / end offsets from the nodes. |  |
| HR-COMP-07 | Protection | Coverage `50 % ▾` | Độ phủ |  | combo | U4.6 | Tape overlap. |  |
| HR-COMP-08 | Fixings | Clip part | Mã kẹp |  | small | U4.6 | Part of the clip node. |  |
| HR-COMP-09 | Fixings | Grommet part | Mã grommet |  | small | U4.6 | Part of the grommet node. |  |

#### Wires · Dây

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-WIRES-01 | Routing | Route all | Đi đường tất cả |  | large | U4.4 | Shortest path for every wire without a forced route. |  |
| HR-WIRES-02 | Routing | Route via | Ép đường qua | `RV` | large | U4.4 | Select a wire, click the segments it must pass (CMD-ROUTEVIA). |  |
| HR-WIRES-03 | Routing | Clear forced route | Bỏ ép đường |  | small | U4.4 | Clear RouteViaSegments. |  |
| HR-WIRES-04 | Routing | Show route | Xem đường đi |  | small | U4.4 | Highlight the segments of the selected wire. |  |
| HR-WIRES-05 | Lengths | End allowance `+30 mm ▾` | Phần chừa đầu |  | combo | U4.4 | Project default (ProjectSettings.DefaultWireEndAllowanceMm). |  |
| HR-WIRES-06 | Lengths | Rounding `5 mm ▾` | Làm tròn |  | combo | U4.4 | Round cut lengths up. |  |
| HR-WIRES-07 | Lengths | Length override | Chiều dài cố định |  | small | U4.4 | Fixed length for the selected wire. |  |
| HR-WIRES-08 | Wire | Marker text | Chữ nhãn dây |  | small | U4.4 | Text printed on the wire marker. |  |
| HR-WIRES-09 | Wire | Wire list | Danh sách dây |  | small | U4.4 | Open the Wires table filtered to the active harness. |  |

#### Formboard · Bàn gá

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-FB-01 | Create | Create formboard | Tạo bàn gá |  | large | U4.8 | New formboard sheet of the harness: style, paper, tables. | FB-01 |
| HR-FB-02 | Create | Update | Cập nhật |  | small | U4.8 | Re-place new connectors / tables; user positions kept. |  |
| HR-FB-03 | Tables | Connector tables | Bảng đầu nối |  | toggle | U4.8 | Show / hide the wiring table of every connector. | FB-02 |
| HR-FB-04 | Tables | Table template `Standard ▾` | Mẫu bảng |  | combo | U4.8 | Compact / Standard / Full / project templates. | FB-02 |
| HR-FB-05 | Tables | Reset table positions | Đặt lại vị trí bảng |  | small | U4.8 | Automatic placement again. | FB-03 |
| HR-FB-06 | Annotate | Segment labels `Length + Ø ▾` | Nhãn đoạn |  | combo | U4.8 | Main and secondary segment labels. | FB-06 |
| HR-FB-07 | Annotate | Splice markers `× + tag ▾` | Dấu mối nối |  | combo | U4.8 | × or dot, with tag and distance. | FB-06 |
| HR-FB-08 | Annotate | Bend radius `8 mm ▾` | Bán kính gập |  | combo | U4.8 | Rounded bends of bundles. | FB-06 |
| HR-FB-09 | Annotate | Dimension | Kích thước | `DIM` | small | U4.8 | Dimension between two nodes with tolerance. | FB-07 |
| HR-FB-10 | Annotate | Board fixture | Cọc bàn gá |  | small | U4.8 | Nail / fork node (NodeKind.Fixture). | FB-09 |
| HR-FB-11 | Annotate | BOM balloons | Số BOM |  | toggle | U4.8 | Item numbers on the drawing. | FB-10 |
| HR-FB-12 | Style | Formboard style `Annotated ▾` | Kiểu bàn gá |  | combo | U4.8 | Annotated (not to scale) / Dimensioned 1:1. | FB-07 |
| HR-FB-13 | Style | Display profile `Screen ▾` | Hồ sơ hiển thị |  | combo | U4.8 | Screen / Print colour / Print B&W / Formboard 1:1. | FB-08 |
| HR-FB-14 | Print | Paper `A0 ▾` | Khổ giấy |  | combo | U4.8 | Paper of the formboard sheet. |  |
| HR-FB-15 | Print | Tiled 1:1 | Chia tờ 1:1 |  | small | U4.8 | A3 / A4 tiles with overlap and registration marks. | FB-12 |
| HR-FB-16 | Print | Export SVG | Xuất SVG |  | small | U4.8 | Vector export of the drawing. | FB-11 |
| HR-FB-17 | Print | Export PDF | Xuất PDF |  | small | U4.8 | Through the PDF plugin (M6). | FB-11 |

#### Outputs · Tài liệu

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-OUT-01 | Shop documents | Cut list | Bảng cắt dây |  | large | U4.9 | Sorted by wire type → CSA → colour; strip lengths; CSV for machines. | M7b-T5 |
| HR-OUT-02 | Shop documents | Splice sheet | Bảng mối nối |  | small | U4.9 | Splices, wires, distance to nearest connector. | M7b-T5 |
| HR-OUT-03 | Shop documents | Test table | Bảng thông mạch |  | small | U4.9 | Continuity per net. | M7b-T5 |
| HR-OUT-04 | Shop documents | Wire markers | Nhãn dây |  | small | U4.9 | CSV / PDF for label printers. | M7b-T5 |
| HR-OUT-05 | Reports | Connector charts | Bảng đầu nối |  | small | U4.9 | One chart page per connector (Full template, face view). | M7b-T2 |
| HR-OUT-06 | Reports | Harness BOM | Vật tư bộ dây |  | small | U4.9 | Housings, terminals, seals, wire metres, protections. | M7-T7 |
| HR-OUT-07 | Export | Export all | Xuất tất cả |  | large | U4.9 | Every shop document of the harness into one folder. |  |
| HR-OUT-08 | Export | Print language `Tiếng Việt ▾` | Ngôn ngữ in |  | combo | U4.9 | Independent of the UI language (PrintSettings.Language). |  |
| HR-OUT-09 | Export | KBL | KBL |  | small | M11 | KBL 2.4 export. |  |

#### Check · Kiểm tra

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-CHECK-01 | DRC | Run DRC | Chạy DRC | `F9` | large | U4.7 | All rules incl. HARN001–004, PHYS001–002. |  |
| HR-CHECK-02 | DRC | Harness rules only | Chỉ luật bộ dây |  | small | U4.7 | HARN* and PHYS* only. |  |
| HR-CHECK-03 | Find problems | Unplaced connectors | Đầu nối chưa đặt |  | small | U4.7 | HARN004. |  |
| HR-CHECK-04 | Find problems | Unrouted wires | Dây chưa đi đường |  | small | U4.7 | Wires without a path. |  |
| HR-CHECK-05 | Find problems | Missing terminals | Thiếu đầu cos |  | small | U4.7 | PHYS001. |  |
| HR-CHECK-06 | Find problems | Cross-harness wires | Dây hai bộ |  | small | U4.7 | HARN002. |  |

#### View · Xem

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-VIEW-01 | Zoom | Fit content | Vừa nội dung | `Ctrl+8` | large | U4.1 | All content in view. |  |
| HR-VIEW-02 | Zoom | Zoom selection | Vừa vùng chọn | `Ctrl+7` | small | U4.1 | Selection in view. |  |
| HR-VIEW-03 | Zoom | 100 % | 100 % | `Ctrl+0` | small | U4.1 | Real size. |  |
| HR-VIEW-04 | Show | Lengths | Chiều dài |  | toggle | U4.3 | Segment lengths. |  |
| HR-VIEW-05 | Show | Bundle Ø | Ø bó |  | toggle | U4.4 | Ø and wire count per segment. |  |
| HR-VIEW-06 | Show | Protections | Lớp bảo vệ |  | toggle | U4.6 | Draw protections. |  |
| HR-VIEW-07 | Show | Node names | Tên node |  | toggle | U4.3 | Node names. |  |
| HR-VIEW-08 | Colour by | Harness | Bộ dây |  | toggle | U4.10 | One colour per harness; also on schematic pages. | HC-VIEW-01 |
| HR-VIEW-09 | Colour by | Bundle Ø | Ø bó |  | toggle | U4.4 | Line weight by real Ø. |  |
| HR-VIEW-10 | Colour by | Wire count | Số dây |  | toggle | U4.4 | Colour scale by wire count. |  |
| HR-VIEW-11 | Compare | Split with schematic | Chia với sơ đồ |  | small | U4.10 | Topology and the schematic page of the selection side by side. | HC-VIEW-02 |

<!-- END GENERATED: ribbon -->

The View tab continues with the shared groups of [shell.md](../shell/shell.md#shared-ribbon-tabs-and-groups-all-workspaces); Help is last.

## 5. Contextual tabs

<!-- BEGIN GENERATED: ctxtabs -->
#### Segment Tools · Công cụ đoạn — contextual, shown for: segment

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-SEG-01 | Segment | Length `420 mm` | Chiều dài |  | combo | U4.3 | Real length. |  |
| HR-SEG-02 | Segment | Tolerance `±10 mm` | Dung sai |  | combo | U4.3 | Segment tolerance. |  |
| HR-SEG-03 | Segment | Split here | Chia tại đây |  | small | U4.3 | Split at the clicked point. |  |
| HR-SEG-04 | Protection | Add protection | Thêm lớp bảo vệ | `PR` | large | U4.6 | As Components ▸ Add protection. |  |
| HR-SEG-05 | Wires | Wires in segment | Dây trong đoạn |  | small | U4.4 | List with CSA / colour in Output. |  |
| HR-SEG-06 | Wires | Select wires | Chọn dây |  | small | U4.4 | Select every wire through the segment. |  |

#### Node Tools · Công cụ node — contextual, shown for: node

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-NODE-01 | Node | Kind `Branch ▾` | Loại |  | combo | U4.3 | Branch / Splice / Fixing / Grommet / Ground / Label / Fixture (CMD-NODE). |  |
| HR-NODE-02 | Node | Part | Mã linh kiện |  | small | U4.6 | Clip / grommet part. |  |
| HR-NODE-03 | Node | Rename | Đổi tên | `F2` | small | U4.3 | Node name. |  |
| HR-NODE-04 | Node | Join | Gộp | `J` | small | U4.3 | Join with another node. |  |
| HR-NODE-05 | Node | Detach | Tách |  | small | U4.3 | Detach the node from its segments. |  |

#### Connector Tools · Công cụ đầu nối — contextual, shown for: harness-connector

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-CONN-01 | Connector | Auto-fill | Tự điền |  | large | U4.5 | Terminals / seals of this connector. |  |
| HR-CONN-02 | Connector | Housing `housing 3-pos ▾` | Vỏ giắc |  | combo | U4.5 | Housing of this connector. |  |
| HR-CONN-03 | Connector | Open table | Mở bảng |  | small | U4.5 | Jump to its block in the Connector table. |  |
| HR-CONN-04 | Connector | Plug empty cavities | Bịt cavity trống |  | small | U4.5 | Assign plugs to empty cavities (CORE-C5). |  |
| HR-CONN-05 | Navigate | Show on schematic | Xem trên sơ đồ |  | small | U4.5 | Open the schematic page of the device. |  |
| HR-CONN-06 | Navigate | Detach from node | Tách khỏi node |  | small | U4.3 | Back to Unplaced. |  |

#### Table Tools · Công cụ bảng — contextual, shown for: ext:dcad.harness/fb-table

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| HR-TABLE-01 | Table | Template `Standard ▾` | Mẫu |  | combo | U4.8 | Template of this table (overrides the default). |  |
| HR-TABLE-02 | Table | Columns | Cột |  | small | U4.8 | Choose columns for this table. |  |
| HR-TABLE-03 | Table | Header | Tiêu đề |  | toggle | U4.8 | Tag, housing, cavities, view direction. |  |
| HR-TABLE-04 | Table | Face view | Mặt cavity |  | toggle | U4.8 | Small face view next to the table. |  |
| HR-TABLE-05 | Table | Hide empty cavities | Ẩn cavity trống |  | toggle | U4.8 | Hide or show plug rows. |  |
| HR-TABLE-06 | Table | Leader line | Đường dẫn |  | toggle | U4.8 | Leader to the connector when far. |  |
| HR-TABLE-07 | Table | Reset position | Đặt lại vị trí |  | small | U4.8 | Back to automatic placement. |  |

<!-- END GENERATED: ctxtabs -->

## 6. Properties by object

<!-- BEGIN GENERATED: props -->
**HC-PROP-01 — Harness (nothing selected) · Bộ dây (không chọn gì)** (step U4.1; header `Harness W1` / `Front harness · rev B`)

| Section | Field | Example value |
|---|---|---|
| Harness | Tag | W1 |
| Harness | Name | Front harness |
| Harness | Part number | (customer P/N) |
| Harness | Variant | — |
| Harness | Status | in work · rev B |
| Totals | Wire length | 14.6 m |
| Totals | Segments | 8 · 2 220 mm |
| Totals | Unrouted | 1 |

**HC-PROP-02 — Segment · Đoạn bó** (step U4.3; header `Segment S3` / `SP1 → N2 · 9 wires`)

| Section | Field | Example value |
|---|---|---|
| Bundle | Wires | 9 |
| Bundle | Bundle Ø | 7.8 mm |
| Bundle | Largest wire | 1.5 mm² |
| Bundle | Harnesses | W1 |
| Length | Length | 420 mm |
| Length | Tolerance | ±10 mm |
| Length | Drawn length | 150 mm (1:2.8) |
| Ends | Node A | SP1 · splice |
| Ends | Node B | N2 · branch |

**HC-PROP-03 — Node · Node** (step U4.3; header `Node N2` / `Branch · 3 segments`)

| Section | Field | Example value |
|---|---|---|
| Node | Name | N2 |
| Node | Kind | Branch ▾ |
| Node | Part | — |
| Position | X, Y | 370, 290 |
| Segments | S3 | 420 mm |
| Segments | S4 | 180 mm |
| Segments | S5 | 220 mm |

**HC-PROP-04 — Connector · Đầu nối** (step U4.5; header `E1.X1` / `E1 Headlamp LH · port X1`)

| Section | Field | Example value |
|---|---|---|
| Connector | Tag | E1.X1 |
| Connector | Device | E1 · Headlamp LH ↗ |
| Connector | Harness | W1 (rule +front_left) |
| Connector | Node | X2 |
| Parts | Housing | housing 3-pos ▾ |
| Parts | Cavities | 2 / 3 used |
| Parts | Missing | cav 2: terminal, seal |
| Lengths | End allowance | +30 mm |
| Lengths | Longest wire | 1 030 mm |

**HC-PROP-05 — Wire (harness view) · Dây (góc nhìn bộ dây)** (step U4.4; header `Wire 14` / `K1.X1.87 → E1.X1.1`)

| Section | Field | Example value |
|---|---|---|
| Route | Segments | S2 · S3 · S6 |
| Route | Forced route | no |
| Route | Length | Σ 990 + 30 + 30 → 1 050 mm |
| Ends | A | K1.X1 cav 87 · term-C 6.3 |
| Ends | B | E1.X1 cav 1 · term-B · seal-B |

**HC-PROP-06 — Protection · Lớp bảo vệ** (step U4.6; header `Protection P2` / `Conduit on S3`)

| Section | Field | Example value |
|---|---|---|
| Protection | Kind | Conduit ▾ |
| Protection | Part | NW10 ▾ (fits Ø 7.8) |
| Protection | Coverage | — |
| Protection | Start offset | 20 mm |
| Protection | End offset | 30 mm |
| Protection | Length | 370 mm |

**HC-PROP-07 — Splice node · Node mối nối** (step U4.3; header `SP1` / `Splice · on S2 / S3`)

| Section | Field | Example value |
|---|---|---|
| Splice | Device | SP1 ↗ |
| Splice | Position | 260 mm from N1 |
| Splice | Wires | 5 in · 2 out |

<!-- END GENERATED: props -->

## 7. Tool options

<!-- BEGIN GENERATED: tools -->
**HC-TOOL-01 — Segment tool · Công cụ đoạn** (step U4.3; header `Segment tool` / `Pick next point`)

| Section | Field | Example value |
|---|---|---|
| Tool options | Ask length after each click | on |
| Tool options | Default length | 100 mm |
| Tool options | Snap to nodes | on |
| Keys | Enter | accept drawn length |
| Keys | Backspace | undo last point |
| Keys | Esc | finish |

**HC-TOOL-02 — Route via tool · Công cụ ép đường** (step U4.4; header `Route via` / `Wire 14 · click segments`)

| Section | Field | Example value |
|---|---|---|
| Tool options | Wire | 14 |
| Tool options | Segments | S2, S3 |
| Tool options | Mode | add ▾ |

<!-- END GENERATED: tools -->

## 8. Context menus

<!-- BEGIN GENERATED: ctx -->
| ID | Target (en · vi) | Step | Entries in order |
|---|---|---|---|
| HC-CTX-01 | Empty topology · Vùng trống topology | U4.3 | Repeat <last command> · Draft topology (HR-WF-05) · Paste (HR-HOME-01) · Fit content (HR-VIEW-01) · Harness properties (HR-HOME-08) |
| HC-CTX-02 | Segment · Đoạn | U4.3 | Set length (HR-TOPO-10) · Split here (HR-SEG-03) · Add protection (HR-SEG-04) · Fixing (HR-TOPO-07) · Splice node (HR-TOPO-06) · Wires in segment (HR-SEG-05) · Select wires (HR-SEG-06) · Delete |
| HC-CTX-03 | Node · Node | U4.3 | Rename (HR-NODE-03) · Kind (HR-NODE-01) · Part (HR-NODE-02) · Join (HR-NODE-04) · Detach (HR-NODE-05) · Delete |
| HC-CTX-04 | Connector · Đầu nối | U4.5 | Open table (HR-CONN-03) · Auto-fill (HR-CONN-01) · Housing (HR-CONN-02) · Show on schematic (HR-CONN-05) · Detach from node (HR-CONN-06) · Properties… |
| HC-CTX-05 | Wire (Harness tab) · Dây (tab Bộ dây) | U4.4 | Show route (HR-WIRES-04) · Route via (HR-WIRES-02) · Clear forced route (HR-WIRES-03) · Length override (HR-WIRES-07) · Show on schematic |
| HC-CTX-06 | Protection · Lớp bảo vệ | U4.6 | Edit… · Offsets (HR-COMP-06) · Delete |
| HC-CTX-07 | Connector table row · Dòng bảng đầu nối | U4.5 | Auto-fill cavity · Pick terminal… · Pick seal… · Plug cavity · Show on schematic |
| HC-CTX-08 | Assignment row · Dòng phân bổ | U4.2 | Assign to ▸ · Add rule from this location · Show on schematic |
| HC-CTX-09 | Formboard table · Bảng trên bàn gá | U4.8 | Columns (HR-TABLE-02) · Reset position (HR-TABLE-07) · Hide from drawing |
<!-- END GENERATED: ctx -->

## 9. Status-bar fields

<!-- BEGIN GENERATED: status -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| HC-STAT-01 | Harness and revision | Bộ dây và phiên bản | U4.1 | `W1 · rev B` — Click = Harness properties. |
| HC-STAT-02 | Topology counts | Số đoạn / node | U4.3 | `8 seg · 9 nodes` — Of the active topology. |
| HC-STAT-03 | Unrouted wires | Dây chưa đi đường | U4.4 | `Unrouted 1` — Orange when > 0; click = Calculation tab. |
| HC-STAT-04 | Total wire length | Tổng chiều dài dây | U4.4 | `Σ 14.6 m` — Sum of cut lengths. |
| HC-STAT-05 | Calculating | Đang tính | U4.4 | `Calculating…` — Shown when recalculation runs in the background (D-16). |
<!-- END GENERATED: status -->

## 10. Behaviour items

### HC-CALC-01 Automatic recalculation and the Calculation tab — U4.4
Lengths (Σ segments + end allowances, rounded up), routes and bundle diameters are derived from the snapshot
(06 §5–6) and recomputed after every change; no Calculate button (D-16). If one recalculation takes more
than 50 ms it runs in the background; the status bar shows `Calculating…` and the previous values stay
visible. Output gets a **Calculation** tab (vi: *Tính toán*) listing the last run: wires without a path, wire
ends whose connector is not on a node, time taken (`Lengths: 16 wires · 11 ms`). Lines link to the objects.
**Tests** engine golden tests (06), background threshold, Output lines. **Check** change a segment length: wire
lengths and the BOM update at once.

### HC-VIEW-01 Colour by harness — U4.10 (M7-T10)
On topology and on schematic pages: each harness has a colour; unassigned wires red; wires of two harnesses
dashed. Toggle HR-VIEW-08 (and Schematic View ▸ Show, same setting).

### HC-VIEW-02 Split with schematic — U4.10 (M7-T12)
View ▸ Split with schematic divides the document area: topology left, the schematic page of the selection
right. The ribbon follows the pane with focus. Selecting wire 14 on the topology highlights its segments
and jumps the schematic pane to wire 14, and the other way round (cross-probing through `EntityRef`).

### HC-TAB-01 Connector table document — U4.5
One block per connector (header: tag, device, housing, cavities used / total, view direction), one row per
cavity: Cav · Wire · CSA · Colour (+ swatch) · Terminal · Seal · Plug · Far end · Signal. Missing parts red,
auto-filled values green; a face view of the selected connector on the right (`connector.face`).
Filters: missing parts only, this harness. vi: *Bảng đầu nối*.

### HC-TAB-02 Empty cavities and plugs — U4.5
Empty cavities show `plug ▾` (default `Housing.CavityPlugPartId`, overridable per cavity, CORE-C5) or are hidden
by a filter. Sealed housings warn when an empty cavity has no plug.

### HC-TAB-03 Auto-fill feedback — U4.5
After Auto-fill, each filled cell is green for the session; cavities with 0 or several valid options are listed
in Output with their reason ("2 terminals fit 1.5 mm²").

### HC-TAB-04 Editing cells — U4.5
Double-click a Terminal / Seal / Plug cell = part picker filtered by compatibility (CSA, wire outer Ø, mating);
incompatible parts are shown greyed with the reason. One command per change (CMD-CAVITY).

### Harness workflow (the Workflow tab, D-15)
| # | Step | Button | Where | Plan |
|---|---|---|---|---|
| 1 | Create harnesses from locations | HR-WF-01 | wizard | U4.2 |
| 2 | Assign connectors | HR-WF-02 | Assignment grid / schematic context menu | U4.2 |
| 3 | Fix cross-harness wires | HR-WF-03 | inline connector wizard | U4.2 |
| 4 | Housings, terminals, seals | HR-WF-04 | Connector table, Auto-fill | U4.5 |
| 5 | Topology | HR-WF-05 | draft + SG / BR / X tools | U4.3 |
| 6 | Route wires | HR-WF-06 | Route all / Route via | U4.4 |
| 7 | Protections and fixings | HR-WF-07 | Add protection, clip parts | U4.6 |
| 8 | Check | HR-WF-08 | DRC (HARN*, PHYS*) | U4.7 |
| 9 | Formboard | HR-WF-09 | formboard drawing | U4.8 |
| 10 | Outputs | HR-WF-10 | shop documents | U4.9 |

Each button shows ✓ when its step has no open warning (derived from DRC and the calculation), so a new user
sees what to do next.

## 11. Formboard drawing (FB) — U4.8

Mockup: [formboard.html](formboard.html). Storage: a `Sheet` of kind Formboard with `HarnessId` (CORE-A3);
all layout data in `Sheet.Ext["dcad.harness.formboard"]` (CORE-C4). Table contents are derived, never stored.

### FB-01 Formboard sheet
Formboard ▸ Create formboard opens a dialog: style (annotated / dimensioned 1:1, D-12), paper (A0…A3), which
tables, print language; creates the sheet and places everything automatically. Several formboards per harness
are allowed (e.g. 1:1 for the board and annotated for documentation). Update re-places new items and keeps
every position the user moved.

### FB-02 Connector wiring table
A table attached to each connector, generated from the model; template = columns, order, localized headers
(CORE-C3). Built-in templates:

| Column (en / vi) | Content | Source | Compact | Standard | Full |
|---|---|---|---|---|---|
| Cav / Hốc | cavity id | `CavityDef.Id` | ✓ | ✓ | ✓ |
| No. / Số | wire number | `Wire.Number` | ✓ | ✓ | ✓ |
| Part Number / Mã dây | wire type part number | `Wire.WireTypePartId` → MPN | | ✓ | ✓ |
| CSA / Tiết diện | mm² (or AWG) | `Wire.CsaMm2` | ✓ | ✓ | ✓ |
| Color / Màu | colour code | `Wire.Color` | ✓ | ✓ | ✓ |
| COL / Ô màu | colour swatch; two colours split diagonally | `ColorTable` RGB | ✓ | ✓ | ✓ |
| Type / Loại | terminal kind | terminal part | | ✓ | |
| Terminal / Đầu cos | terminal part number | `CavityAssignment.TerminalPartId` | | ✓ | ✓ |
| Seal / Gioăng | seal part number | `CavityAssignment.SealPartId` | | | ✓ |
| Signal / Tín hiệu | signal name | net / `Wire.SignalName` | | | ✓ |
| To / Đầu kia | far end tag.cavity | wire + far connector | | | ✓ |
| Cut mm / Dài cắt | cut length | engine (HC-CALC-01) | | | ✓ |

Optional columns: strip A/B, twist group, variant, marker text. Rows sorted by cavity; empty cavities show the
plug or are hidden; tables longer than N rows (default 16) split into two columns; optional header (tag,
housing, cavity count, view direction) and face view. In black-and-white print the colour code is always next
to the swatch. Cells with a DRC issue are red with the message as tooltip; clicking a row highlights the wire's
route and far end; double-clicking a Terminal / Seal cell opens the part picker (one command).

### FB-03 Table placement
First placement on the outside of the connector (away from the bundle), aligned to the artwork's `table`
anchor; collision avoidance tries 8 positions around the connector and takes the first free one; a dragged
table keeps its offset to the connector and follows it; a leader line appears when the table is far; Reset
table positions restores the automatic layout.

### FB-04 Connector pictorial artwork
Representation `harness.pictorial` of the housing part (`Part.Artwork`, CORE-B2): graphics imported from an
SVG drawn by the project (D-11) into dcad primitives (`PathPrimitive` + style, CORE-B4) with named anchors:
`wireExit` (+ direction), `label.name`, `label.part`, `table`, rotation origin. The connector rotates so the
wire exit faces its bundle. Without artwork: a generated rounded outline with cavity squares (REP-05).
SVG import supports a subset only (path, rect, circle, ellipse, line, polyline, polygon, g + transform, fill,
stroke, opacity); text is ignored; written in `Dcad.IO`, no third-party SVG library.

### FB-05 Generic artwork set
dcad ships its own connector drawings for 2, 3, 4, 6, 8 and 12 cavities, round and rectangular (D-14), so
formboards look finished before manufacturer artwork exists.

### FB-06 Segment labels, splice markers, bends
Main label = real length (option ± tolerance); secondary label = none · wire count · bundle Ø · cumulative
distance from a chosen connector · protection; labels avoid connectors, tables and splices and can be dragged.
Splices drawn as × (or dot) + tag on the segment, optional distance to the nearest node. Bends are rounded
with the bend radius (default 8 mm); bend points live in the formboard Ext.

### FB-07 Styles and dimensions
*Annotated*: not to scale, numbers only (default). *Dimensioned 1:1*: true-scale node positions (Scale to
length), dimension lines with tolerance between nodes, bundle width proportional to Ø, tiling (FB-12).

### FB-08 Display profiles
Per-field style (colour, height, weight, visibility) per profile: Screen, Print colour, Print black & white,
Formboard 1:1 (REP-07, CORE-D2). Defaults:

| Field | Screen | Print B&W |
|---|---|---|
| Connector name | orange, 3.5 mm, bold | black, 3.5 mm, bold |
| Housing part number | green, 2.5 mm, bold | black, 2.5 mm |
| Segment length | dark red, 3.5 mm, bold | black, 3.5 mm, bold |
| Secondary label | blue, 2.5 mm | black, 2.5 mm |
| Splice tag | blue, 2.5 mm, bold | black, 2.5 mm |
| Bundle | purple, 0.7 mm | black, 0.7 mm |
| Connector artwork | brown-red, 0.5 mm | black, 0.5 mm |
| Table header / text | blue / black, 2 mm | black, 2 mm |
| Colour swatch | real colour | real colour + code |

### FB-09 Board fixtures
Nails and forks of the board are nodes of kind `Fixture` (CORE-C2), placed with HR-FB-10, printed on 1:1
formboards.

### FB-10 BOM, notes, revision tables, balloons
Tables placed on the formboard: harness BOM, notes, revision table, title block (template). Optional BOM item
balloons on connectors, clips and protections, numbered consistently with the BOM.

### FB-11 Export
SVG (own writer from the scene, vector text), PDF (M6 plugin), DXF (M8) — same content and display profile.

### FB-12 Tiled 1:1 printing
A 1:1 board split over A3 / A4 sheets with overlap (`PrintSettings.TileOverlapMm`) and registration marks;
preview of the tile count (M7b-T4).

### What dcad adds beyond a typical formboard
Seal, signal, far end, cut length and strip columns; face view with view direction; plugs for empty cavities;
protections with offsets; clip and grommet part numbers; BOM balloons; harness label positions; changes since
the previous revision marked; print language independent of the UI; interactive tables (click a row to see the
wire, edit terminals in place, red cells for problems).

## 12. Harness keys

| Keys | Action |
|---|---|
| `SG` · `BR` · `N` · `J` · `SP` · `CL` · `X` · `PR` · `LEN` · `RV` · `DIM` · `HN` | segment · branch · node · join · splice node · clip · place connector · protection · set length · route via · dimension · new harness |
| Ctrl+Shift+H | change active harness |
| shared | Ctrl+Z / Y, Ctrl+C / V, Del, F3 / F7, F9 DRC, Ctrl+F1, Ctrl+J, Ctrl+Shift+1/2/3 |

`SP` means *splice node* here and *splice on a wire* in Schematic (command scopes, SH-25).
