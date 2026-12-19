# Schematic workspace

Mockup: [schematic.html](schematic.html) (canonical for layout). Catalogue data:
[schematic.data.js](schematic.data.js) — the tables marked *generated* below are produced from it by
`node docs/ui/tools/gen-md.mjs`; edit the data file, never the generated tables. Behaviour details live in
the item files of [items/](items/). Plan: **U2.5** (M5 parity in the new shell) and **U3.1…U3.11**
([PLAN.md](../PLAN.md)).

The workspace fills the shell ([shell.md](../shell/shell.md)): ribbon tabs Home · Insert · Wiring · Page ·
Devices · Check · View (+ the shared View groups and Help), contextual tabs Wire Tools · Symbol Tools ·
Text Tools, left-column tabs Project · Design · Parts, a quick tool strip, Properties and tool options, and
status-bar fields.

## 1. Documents

<!-- BEGIN GENERATED: docs -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| SC-DOC-01 | Schematic page | Trang sơ đồ | U2.5 | Canvas document (sheet view). Tab title "2 · Lights". |
| SC-DOC-02 | Devices table | Bảng thiết bị | U2.5 | Grid (M5-T5); no tool strip. |
| SC-DOC-03 | Wires table | Bảng dây | U2.5 | Grid; editable with fill and paste from S8 (RP-06). |
| SC-DOC-04 | BOM table | Bảng vật tư | S8 | Read-only grid of the bill of materials (RP-04). |
| SC-DOC-05 | Library Manager | Quản lý thư viện | S3 | Library module document, every workspace (LB-04). |
| SC-DOC-06 | Part editor | Trình sửa linh kiện | S4 | Library module document, one tab per part (PE-01). |
| SC-DOC-07 | Symbol editor | Trình sửa ký hiệu | S5 | Library module document, one tab per symbol (SD-01). |
<!-- END GENERATED: docs -->

## 2. Left column

<!-- BEGIN GENERATED: nav -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| SC-NAV-01 | Project | Dự án | U3.7 | Pages grouped by kind (Cover, Contents, Schematic, Overview, Graphic) with number, description, ● DRC flag; Tables (Devices, Wires; M6 tables greyed); Reports (M6). No devices (CR-10: they are in Devices). Double-click opens; drag reorders pages (one command); F2 edits the description; tree / list switch; filter. U2.5 keeps the M5 page list (parity) until U3.7. [PG-05] |
| SC-NAV-02 | Devices | Thiết bị | U3.9 | The device tree (renamed from Design by CR-10): device ▸ pieces (coil, contacts, poles, I/O channels, pins); a dot per device (every piece drawn / some / none); a free piece is italic, dragged onto a page or clicked into hand; filter chips All · Not fully placed · Open pins · This page · No real part, and Signals (the derived nets) instead of a sub-tab. Devices grouped by category or location ▸ parent; status ✓ placed and connected · ⚠ open pins · ○ not placed (status icons come with SY-21 in U3.2); expand = symbols (page · zone) and pins; drag a device onto a page to place it (SY-18, U3.2). Signals = derived nets with names; click highlights the net. [PN-02, PN-03, PN-05, MD-02] |
| SC-NAV-03 | Parts (withdrawn, CR-10) | Linh kiện | — | Withdrawn: the Part selection dialog DL-10 replaces it. Was: Library by category, search (id, MPN, maker, description), "compatible only" filter; hover shows a large symbol preview; drag onto a page = new device + placement (one undo step); double-click = New device with this part. [DL-10] |
| SC-NAV-04 | Filters and grouping | Bộ lọc và nhóm | U3.9 | Filters: not placed, open pins, this page; grouping: category / location / none; remembered per project. [PN-06] |
| SC-NAV-05 | Symbols (withdrawn, CR-10) | Ký hiệu | — | Withdrawn: the Symbol selection dialog DL-09 replaces it. Was: Every library symbol with thumbnail, localized name, search, category, favourites and recent; a click takes it in hand as a new device of its template part (value in the Tool tab); drag onto a page places it. Reworked in S2b. [DL-09] |
<!-- END GENERATED: nav -->

## 3. Quick tool strip (schematic page)

<!-- BEGIN GENERATED: toolstrip -->
- **default**: 
<!-- END GENERATED: toolstrip -->

## 4. Ribbon

Columns: *Step* = the plan step that delivers the button **and** its behaviour (a button never exists
before its step; items for later milestones are shown disabled with a tooltip naming the milestone).
*Spec* = the item that describes the behaviour in detail.

<!-- BEGIN GENERATED: ribbon -->
#### Home · Trang chủ

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-HOME-01 | Clipboard | Paste | Dán | `Ctrl+V` | large | U3.5 | Paste preview follows the cursor; click places. Pasted devices get new tags, pasted wires new numbers. | SE-10 |
| SR-HOME-02 | Clipboard | Cut | Cắt | `Ctrl+X` | small | U3.5 | Copy, then delete the selection (one undo step). | SE-10 |
| SR-HOME-03 | Clipboard | Copy | Sao chép | `Ctrl+C` | small | U3.5 | Copy symbols, wires between them, texts, labels, graphics; also as TSV text. | SE-10 |
| SR-HOME-04 | Clipboard | Duplicate | Nhân bản | `Ctrl+D` | small | U3.5 | Copy + paste at +10 / +10 mm at once, selecting the copy. | SE-12 |
| SR-HOME-05 | Select | Select | Chọn | `Esc` | large | U2.5 | Default tool: click, window / crossing selection, drag to move (U3.3). | SE-01 |
| SR-HOME-06 | Select | Select all | Chọn tất cả | `Ctrl+A` | small | U3.3 | Every item of the page. |  |
| SR-HOME-07 | Select | Select same | Chọn cùng loại |  | small | U3.5 | Menu: all symbols of this device · wires of this net · all of this part · same CSA / colour. | SE-14 |
| SR-HOME-08 | Select | Selection filter | Bộ lọc chọn |  | small | U3.3 | Toggles which kinds can be selected: symbols, wires, labels, texts, graphics. |  |
| SR-HOME-09 | Modify | Move | Di chuyển |  | large | U2.5 | Base point → destination; accepts typed coordinates (@20,0). | SE-03 |
| SR-HOME-10 | Modify | Rotate | Xoay | `R / Space` | small | U2.5 | 90° counter-clockwise around the selection centre; Shift = clockwise. | SE-07 |
| SR-HOME-11 | Modify | Mirror | Lật | `M` | small | U2.5 | Mirror horizontally around the selection centre. | SE-08 |
| SR-HOME-12 | Modify | Align | Căn chỉnh | `AL` | small | U3.5 | Left / centre / right / top / middle / bottom; distribute; one undo step. | SE-13 |
| SR-HOME-13 | Modify | Delete | Xoá | `Del` | small | U2.5 | Delete symbols (device stays); Shift+Del also deletes the devices. | SE-09 |
| SR-HOME-14 | Properties | Properties | Thuộc tính | `Ctrl+E` | large | U2.5 | Focus the Properties panel; with one item, Ctrl+E twice opens its dialog (U3.10). | SH-09 |
| SR-HOME-15 | Properties | Match properties | Chép thuộc tính |  | small | U3.5 | Copy CSA / colour / text style from this item to the next items clicked. |  |
| SR-HOME-16 | Properties | Find / Replace | Tìm / Thay | `Ctrl+F` | small | U3.5 | Search tags, wire numbers, signals, texts in the page or project; results in Output ▸ Find results. | SE-18 |
| SR-HOME-17 | Snap | Grid snap | Bắt lưới | `F7` | toggle | U2.5 | Toggle grid snap. | CV-05 |
| SR-HOME-18 | Snap | Object snap | Bắt đối tượng | `F3` | toggle | U2.5 | Toggle pin / endpoint / segment snap. | CV-05 |
| SR-HOME-19 | Snap | Ortho | Vuông góc | `F8` | toggle | U2.5 | Constrain moves to horizontal / vertical. | SE-05 |
| SR-HOME-20 | Snap | Grid `2.5 mm ▾` | Lưới |  | combo | U3.1 | Grid step of the page: 1 / 2.5 / 5 / 10 mm. | CV-04 |

#### Insert · Chèn

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-INS-03 | Devices | Place again | Đặt lại |  | small | U3.2 | Place another symbol of the last placed device / the next device of the same part. | SY-20 |
| SR-INS-04 | Devices | Insert | Chèn | `P` | large | S3 | CR-37: one selection dialog with a Part tab (P: each click a new device of the part) and a Symbol tab (Y: draw the function first, assign the part later), switched inside; the ribbon item opens it on the Part tab, as P does (Quick insert removed, owner 2026-12-05). | DL-10 |
| SR-INS-05 | Connectivity | Wire | Dây | `W` | large | U2.5 | Pin → pin; automatic orthogonal routing from U3.4. | WR-06 |
| SR-INS-06 | Connectivity | Splice | Mối nối | `S` | small | U2.5 | Insert a splice into an existing wire. | WR-14 |
| SR-INS-07 | Connectivity | Ground point | Điểm mass | `GND` | small | U2.5 | CR-29/30: a ground symbol in hand at once; after the first click, which ground point it is on (listed, or a new one); GROUND <tag> picks one with no question. |  |
| SR-INS-08 | Connectivity | Off-sheet end | Đầu sang trang | `O` | small | U2.5 | End the wire being drawn at the page edge; continue on another page. | XR-02 |
| SR-INS-09 | Connectivity | Signal name | Tên tín hiệu | `L` | small | U2.5 | CR-32: name the signal of the selected wires, or of the wire clicked next; the name is drawn as labels on the wire (no connection). | TX-04 |
| SR-INS-10 | Annotation | Text | Chữ | `T` | large | U2.5 | Free text note. | TX-01 |
| SR-INS-11 | Annotation | Line | Đường thẳng | `LI` | small | U3.6 | Line with snapping, width and dash style. | TX-05 |
| SR-INS-12 | Annotation | Rectangle | Hình chữ nhật | `REC` | small | U3.6 | Click-drag; fill none / solid / hatched. | TX-06 |
| SR-INS-13 | Annotation | Ellipse | Hình elip | `EL` | small | U3.6 | Click-drag ellipse. | TX-06 |
| SR-INS-14 | Annotation | Polyline | Đường gấp khúc | `PL` | small | U3.6 | Click points, Enter / double-click ends. | TX-05 |
| SR-INS-15 | Annotation | Image | Hình ảnh |  | small | U3.6 | Insert PNG / JPG / SVG as a project asset; resize with handles. | TX-07 |
| SR-INS-16 | Page | New page | Trang mới | `Ctrl+T` | large | U2.5 | New page (dialog from U3.7). | PG-01 |

#### Wiring · Đi dây

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-WIRE-01 | Draw | Wire | Dây | `W` | large | U2.5 | Same command as Insert ▸ Wire. | WR-06 |
| SR-WIRE-02 | Draw | Off-sheet end | Đầu sang trang | `O` | small | U2.5 | CR-32: the same item as Insert ▸ Off-sheet end (OFFSHEET). | WR-23 |
| SR-WIRE-03 | Draw | Pick target pin | Chọn chân đích | `L (in WIRE)` | small | U2.5 | Searchable pin list (M5-T11). |  |
| SR-WIRE-04 | Wire defaults | CSA `1.5 mm² ▾` | Tiết diện |  | combo | U2.5 | CSA for new wires; with wires selected, also applied to them. |  |
| SR-WIRE-05 | Wire defaults | Colour `RD ▾` | Màu |  | combo | U2.5 | Colour code from the project colour table (two colours BASE/STRIPE). |  |
| SR-WIRE-06 | Wire defaults | Number `auto ▾` | Số dây |  | combo | U2.5 | Next free number or typed. |  |
| SR-WIRE-07 | Routing | Reset routing | Đặt lại đường dây | `Ctrl+K / RR` | large | U3.4 | Selected wires (or all on the page, after asking) back to Auto. | WR-12 |
| SR-WIRE-08 | Routing | Edit segment | Sửa đoạn |  | small | U3.4 | Show segment handles; drag moves a segment parallel to itself (wire becomes Manual). | WR-10 |
| SR-WIRE-09 | Routing | Add bend | Thêm điểm gấp |  | small | U3.4 | Split a segment into a step at the clicked point. | WR-13 |
| SR-WIRE-10 | Net | Highlight net | Tô sáng mạng |  | large | U3.4 | Highlight every wire and pin of the net on all pages. |  |
| SR-WIRE-11 | Net | Signal name | Tên tín hiệu | `L` | small | U3.4 | CR-32: the same item as Insert ▸ Signal name (LABEL). |  |
| SR-WIRE-12 | Net | Show connections | Xem kết nối |  | small | U3.4 | List the pins of the net in Output. |  |
| SR-WIRE-13 | Net | Apply to net | Áp cho cả mạng |  | small | U3.4 | Apply CSA / colour of this wire to all wires of the net. | WR-20 |
| SR-WIRE-14 | Cable | Twisted pair | Xoắn đôi |  | small | U3.4 | Set the same TwistGroup on the selected wires. |  |
| SR-WIRE-17 | Numbering | Renumber | Đánh lại số | `RN` | large | S8 | Renumber dialog: scope, start, step, order; locked numbers are kept. | RP-07 |
| SR-WIRE-18 | Numbering | Lock numbers | Khoá số |  | small | S8 | Lock / unlock numbers of the selected wires. | RP-07 |

#### Page · Trang

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-PAGE-01 | Pages | New page | Trang mới | `Ctrl+T` | large | U2.5 | Same command as Insert ▸ New page. | PG-01 |
| SR-PAGE-02 | Pages | Duplicate | Nhân bản |  | small | U3.7 | Copy the page; new devices or same devices. | PG-07 |
| SR-PAGE-03 | Pages | Delete | Xoá |  | small | U3.7 | Delete drawings only, or drawings + devices shown only here. | PG-08 |
| SR-PAGE-04 | Pages | Renumber pages | Đánh lại số trang |  | small | U3.7 | Start, step, preview old → new. | PG-09 |
| SR-PAGE-05 | Navigate | Previous | Trang trước | `Ctrl+PgUp` | small | U2.5 | Previous page by number. |  |
| SR-PAGE-06 | Navigate | Next | Trang sau | `Ctrl+PgDn` | small | U2.5 | Next page by number. |  |
| SR-PAGE-07 | Navigate | Go to page | Tới trang | `Ctrl+G` | small | U3.7 | Type a number, part of a description, or page.zone (2.3B). | PG-10 |
| SR-PAGE-08 | Setup | Page properties | Thuộc tính trang | `Ctrl+L` | large | U3.7 | Dialog: general, title block, defaults, info. | PG-04 |
| SR-PAGE-09 | Setup | Plot frame `A3 landscape ▾` | Khung bản vẽ |  | combo | U3.7 | Change the plot frame (warns about content outside). | TB-12 |
| SR-PAGE-10 | Setup | Title block | Khung tên |  | small | U3.7 | Edit page title-block values. | TB-07 |
| SR-PAGE-11 | Generate | Cover page | Trang bìa |  | small | U3.7 | Insert a Cover page (derived content). | PG-14 |
| SR-PAGE-12 | Generate | Contents page | Trang mục lục |  | small | U3.7 | Insert a Contents page (derived). | PG-15 |
| SR-PAGE-13 | Generate | Device list page | Trang danh sách thiết bị |  | small | S9 | Insert a Device list page (derived). | PG-15 |

#### Devices · Thiết bị

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-DEV-01 | Device | Device properties | Thuộc tính thiết bị |  | large | U2.5 | Properties of the device; full dialog DL-01 from U3.10. | DL-01 |
| SR-INS-01 | Device | Place device | Đặt thiết bị | `PD` | small | U2.5 | Place a symbol of an existing device (PD K1 coil); Tab cycles variants (U3.2). | SY-17 |
| SR-INS-02 | Device | New device | Thiết bị mới | `ND` | small | U2.5 | New device dialog: tag, part, location (exists since M5-T6). | DL-02 |
| SR-DEV-02 | Device | Rename tag | Đổi tag |  | small | U2.5 | RenameDeviceTag; connector tags follow. |  |
| SR-DEV-03 | Device | Change part | Đổi linh kiện |  | small | U3.2 | Pick a part, map old pins to new pins; wires on dropped pins are listed. | CMD-CHGPART |
| SR-DEV-04 | Device | Duplicate device | Nhân bản thiết bị |  | small | U3.10 | New device with the same part, not placed. |  |
| SR-DEV-05 | Navigate | Show all locations | Mọi vị trí |  | large | U3.8 | List every symbol of the device (page · zone); click jumps. | XR-07 |
| SR-DEV-06 | Navigate | Show in Design tab | Hiện ở tab Thiết kế |  | small | U3.9 | Reveal the device in the Design tab. |  |
| SR-DEV-07 | Navigate | Go to related | Tới phần liên quan |  | small | U3.8 | From a coil to its contacts and back. | XR-05 |
| SR-DEV-08 | Tables | Devices | Thiết bị |  | large | U2.5 | Open the Devices table (M5-T5). |  |
| SR-DEV-09 | Tables | Wires | Dây |  | small | U2.5 | Open the Wires table (bulk edit in M6-T1). |  |
| SR-DEV-10 | Tables | ECU pinout | Sơ đồ chân ECU |  | small | S9 | CR-31: ECU pinout - controllers on the left, the pins of one by connector (channel, signal, wire, CSA, colour, goes to, pages). |  |
| SR-DEV-11 | Tables | I/O list | Danh sách I/O |  | small | S9 | CR-31: I/O list - every channel of every controller; kind, signal, load, current edited in cells; status OK / over rating / kind not supported / free. |  |
| SR-DEV-12 | Tables | Networks | Mạng CAN/LIN |  | small | S9 | CR-31: Networks - CAN / LIN networks, members with their bus pins, terminations, a drawn bus and its checks. |  |
| SR-DEV-13 | Project data | Locations | Vị trí lắp |  | small | U3.7 | Location manager. | PR-04 |
| SR-DEV-14 | Project data | Colour table | Bảng màu dây |  | small | U3.7 | Wire colour codes. | PR-05 |
| SR-DEV-15 | Project data | Project properties | Thuộc tính dự án |  | small | U3.7 | Company, customer, number, vehicle, revisions. | PR-02 |
| SR-DEV-16 | Library | Update from library | Cập nhật từ thư viện |  | small | S6 | Same command as Library ▸ Update from library. | LB-30 |
| SR-DEV-17 | Library | Promote to library | Đưa lên thư viện |  | small | S6 | Same command as Library ▸ Promote to library. | LB-31 |
| SR-DEV-18 | Library | Renumber tags | Đánh lại mã hiệu | `RETAG` | small | S7 | Renumber device tags by position: selected, page or project; one undo step. | DP-08 |

#### Check · Kiểm tra

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-CHECK-01 | DRC | Run DRC | Chạy DRC | `F9` | large | U2.5 | Run all rules; Output opens on the DRC tab. |  |
| SR-CHECK-02 | DRC | Rules | Luật |  | small | U3.10 | Enable / disable rules and change their severity (project). |  |
| SR-CHECK-03 | DRC | Show markers | Hiện dấu lỗi |  | toggle | U3.10 | Red / orange markers on items with issues; tooltip = message. |  |
| SR-CHECK-04 | Find problems | Open pins | Chân hở |  | small | U3.10 | Filter the Design tab to devices with open pins. |  |
| SR-CHECK-05 | Find problems | Unplaced devices | Thiết bị chưa đặt |  | small | U3.10 | Filter to devices with no symbol. |  |
| SR-CHECK-06 | Find problems | Dangling off-sheet | Đầu sang trang thiếu |  | small | U3.10 | Off-sheet ends whose other end is not drawn. |  |
| SR-CHECK-07 | Reports | Device list | Danh sách thiết bị |  | small | S8 | Opens the Devices table. | RP-04 |
| SR-CHECK-08 | Reports | Wire list | Danh sách dây |  | small | S8 | Opens the Wires table. | RP-04 |
| SR-CHECK-09 | Reports | BOM | Bảng vật tư |  | small | S8 | Opens the bill of materials table. | RP-04 |
| SR-CHECK-10 | Reports | Export Excel | Xuất Excel |  | small | S8 | Same command as Output ▸ Export tables. | RP-05 |
| SR-CHECK-11 | Reports | Generic parts | Chưa gán linh kiện |  | small | S2b | Select every device that has no real part assigned yet. | SF-07 |

#### Library · Thư viện

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-LIB-01 | Library | Library Manager | Quản lý thư viện | `Ctrl+Shift+L` | large | S3 | Open the Library Manager: every part and symbol of the project and of all sources, with search, filters and details. | LB-04 |
| SR-LIB-14 | Library | Parts | Linh kiện |  | small | P9 | Open the Parts page: product groups, the group's parts as a table edited in place, each part's tabs, New part, Copy from, Import and Export. | ADR 0023 |
| SR-LIB-15 | Library | Product groups | Nhóm sản phẩm |  | small | P9 | Open the product groups of a library of your own as a table: id, names, kind, tag prefix, the fields and functions the group's parts start with. | ADR 0023 |
| SR-LIB-16 | Library | Function types | Loại chức năng |  | small | P9 | Open the function types of a library of your own as a table: id, names, points, links, fields, main or not, I/O. | ADR 0023 |
| SR-LIB-13 | Library | Plot frames | Khung bản vẽ (Plot frame) |  | small | S9 | Open the page of plot frames: every plot frame of the project, the libraries and dcad, with New, Edit, Duplicate, Delete, Set as default, Import and Export. | TB-11 |
| SR-LIB-05 | Library | Sources | Nguồn thư viện |  | small | S3 | Settings ▸ Libraries: add a folder, create a library, order, enable, lock. | LB-03 |
| SR-LIB-06 | Library | Reload | Nạp lại |  | small | S3 | Read all library sources again. | LB-02 |
| SR-LIB-02 | Create | New part | Linh kiện mới | `NEWPART` | large | S4 | New part from blank, a symbol or a copy; opens the part editor. | PE-01 |
| SR-LIB-03 | Create | New symbol | Ký hiệu mới | `NEWSYMBOL` | large | S5 | New symbol; opens the symbol editor. | SD-01 |
| SR-LIB-04 | Create | Connector wizard | Tạo giắc nhanh |  | small | S4 | Rows × columns, numbering order and pattern make an n-way connector part. | PE-10 |
| SR-LIB-07 | Create | Edit part | Sửa linh kiện |  | small | S4 | Open the part of the selected device in the part editor. | PE-01 |
| SR-LIB-09 | Project library | Update from library | Cập nhật từ thư viện |  | large | S6 | List the project parts and symbols whose library has a newer revision; show the differences; update the chosen ones in one step. | LB-30 |
| SR-LIB-10 | Project library | Promote to library | Đưa lên thư viện |  | small | S6 | Copy parts and symbols made in the project to a library. | LB-31 |
| SR-LIB-08 | Project library | Purge unused | Dọn mục không dùng |  | small | S6 | Remove project parts and symbols nothing uses. | LB-35 |
| SR-LIB-11 | Exchange | Export package | Xuất gói |  | small | S6 | Write a library or the project library as a .dcadlib file. | LB-32 |
| SR-LIB-12 | Exchange | Import package | Nhập gói |  | small | S6 | Check and install a .dcadlib file as a library source. | LB-33 |

#### Output · Xuất bản

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-OUT-01 | Document | Export PDF | Xuất PDF |  | large | S8 | Multi-page vector PDF: all pages, the current page or a range; colour or black and white. | RP-01 |
| SR-OUT-02 | Document | Print | In | `Ctrl+P` | large | S8 | Make a PDF and open it in the system viewer for printing. | RP-02 |
| SR-OUT-03 | Tables | Export tables | Xuất bảng |  | large | S8 | Device list, wire list and BOM to an Excel workbook or CSV files. | RP-05 |
| SR-OUT-04 | Tables | BOM | Bảng vật tư |  | small | S8 | Open the bill of materials table. | RP-04 |
| SR-OUT-05 | Tables | Renumber wires | Đánh lại số dây | `RN` | small | S8 | Same command as Wiring ▸ Renumber. | RP-07 |
| SR-OUT-06 | Revisions | Release revision | Phát hành phiên bản |  | large | S9 | Give the project its next revision (A, B, C…), check it first and lock the wire numbers. | CR-48 |

#### View · Xem

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-VIEW-01 | Zoom | Fit page | Vừa trang | `Ctrl+9` | large | U3.1 | Whole page in view. | CV-02 |
| SR-VIEW-02 | Zoom | Fit content | Vừa nội dung | `Ctrl+8` | small | U2.5 | All content in view (ZOOM E). | CV-02 |
| SR-VIEW-03 | Zoom | Zoom selection | Vừa vùng chọn | `Ctrl+7` | small | U3.1 | Selection in view. | CV-02 |
| SR-VIEW-04 | Zoom | Zoom window | Phóng khung | `Z W` | small | U3.1 | Drag a rectangle to zoom into. | CV-02 |
| SR-VIEW-05 | Zoom | 100 % | 100 % | `Ctrl+0` | small | U3.1 | Real size on screen. | CV-02 |
| SR-VIEW-06 | Show | Pin numbers | Số chân |  | toggle | U3.2 | Show / hide pin numbers (project setting). | SY-13 |
| SR-VIEW-07 | Show | Wire numbers | Số dây |  | toggle | U3.4 | Show / hide wire numbers. | WR-16 |
| SR-VIEW-08 | Show | Wire colours | Màu dây |  | toggle | U3.4 | Draw wires in their colour (0.5 mm). | WR-17 |
| SR-VIEW-09 | Show | Cross-references | Tham chiếu chéo |  | toggle | U3.8 | Show / hide cross-reference texts. | XR-03 |
| SR-VIEW-12 | Show | Signal names | Tên tín hiệu |  | toggle | S9 | CR-32: show / hide the signal names (project setting, print too). |  |
| SR-VIEW-10 | Show | Grid | Lưới |  | toggle | U3.1 | Show / hide the grid (snap independent). | CV-04 |
| SR-VIEW-11 | Show | DRC markers | Dấu lỗi DRC |  | toggle | U3.10 | Same setting as Check ▸ Show markers. |  |

<!-- END GENERATED: ribbon -->

The View tab continues with the shared groups Panels · Window · Appearance, and Help is the last tab; both
are defined in [shell.md](../shell/shell.md#shared-ribbon-tabs-and-groups-all-workspaces).

## 5. Contextual tabs

<!-- BEGIN GENERATED: ctxtabs -->
#### Wire Tools · Công cụ dây — contextual, shown for: wire, wire-graphic

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-WT-01 | Wire | CSA `1.5 mm² ▾` | Tiết diện |  | combo | U3.4 | CSA of the selected wires. |  |
| SR-WT-02 | Wire | Colour `RD/YE ▾` | Màu |  | combo | U3.4 | Colour of the selected wires. |  |
| SR-WT-03 | Wire | Number `14` | Số dây |  | combo | U3.4 | Number of a single selected wire. |  |
| SR-WT-04 | Routing | Reset routing | Đặt lại đường dây | `Ctrl+K` | large | U3.4 | Back to Auto. | WR-12 |
| SR-WT-05 | Routing | Add bend | Thêm điểm gấp |  | small | U3.4 | Split a segment. | WR-13 |
| SR-WT-06 | Routing | Edit segment | Sửa đoạn |  | small | U3.4 | Segment handles. | WR-10 |
| SR-WT-07 | Connect | Insert splice | Chèn mối nối | `SP` | small | U3.4 | Splice at the clicked point. | WR-14 |
| SR-WT-08 | Connect | Highlight net | Tô sáng mạng |  | small | U3.4 | As Wiring ▸ Highlight net. |  |
| SR-WT-09 | Connect | Go to other end | Tới đầu kia |  | small | U3.8 | Off-sheet wire → page of the other end. | XR-05 |
| SR-WT-10 | Harness | Assign to harness | Gán vào bộ dây |  | small | U4.2 | Assign the selected wires to a harness. |  |

#### Symbol Tools · Công cụ ký hiệu — contextual, shown for: symbol

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-SYM-01 | Arrange | Rotate | Xoay | `Space` | large | U2.5 | As Home ▸ Rotate. | SE-07 |
| SR-SYM-02 | Arrange | Mirror | Lật | `MI` | small | U2.5 | As Home ▸ Mirror. | SE-08 |
| SR-SYM-03 | Arrange | Align | Căn chỉnh | `AL` | small | U3.5 | As Home ▸ Align. | SE-13 |
| SR-SYM-04 | Arrange | Lock position | Khoá vị trí |  | toggle | U3.5 | Locked items move only when unlocked. | SE-16 |
| SR-SYM-05 | Symbol | Variant `coil ▾` | Biến thể |  | combo | U3.2 | SetSymbolVariant: coil / contact NO / NC / changeover. | SY-22 |
| SR-SYM-07 | Symbol | Reset texts | Đặt lại chữ |  | small | U3.2 | Tag / description back to their default anchors. | SY-12 |
| SR-SYM-08 | Device | Device properties | Thuộc tính thiết bị |  | large | U2.5 | As Devices ▸ Device properties. |  |
| SR-SYM-09 | Device | Show all locations | Mọi vị trí |  | small | U3.8 | As Devices ▸ Show all locations. | XR-07 |
| SR-SYM-10 | Device | Go to related | Tới phần liên quan |  | small | U3.8 | Coil ↔ contacts. |  |

#### Text Tools · Công cụ chữ — contextual, shown for: text, label

| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |
|---|---|---|---|---|---|---|---|---|
| SR-TXT-01 | Text | Edit text | Sửa chữ | `F2` | large | U3.6 | Edit in place. | TX-01 |
| SR-TXT-02 | Text | Height `2.5 mm ▾` | Cỡ chữ |  | combo | U3.6 | 1.8 / 2.5 / 3.5 / 5 / 7 mm or custom. | TX-02 |
| SR-TXT-03 | Text | Align `Left ▾` | Căn lề |  | combo | U3.6 | Left / centre / right. | TX-02 |
| SR-TXT-04 | Text | Rotate | Xoay | `Space` | small | U3.6 | 0 / 90 / 180 / 270°. | TX-03 |
| SR-TXT-05 | Text | Bold | Đậm |  | toggle | U3.6 | Bold text. | TX-02 |
| SR-TXT-06 | Text | Frame | Khung |  | toggle | U3.6 | Frame around the text. | TX-02 |

<!-- END GENERATED: ctxtabs -->

## 6. Properties by object

Rules for every section: [SH-09](../shell/shell.md#sh-09-properties-panel). Each field edit is one command;
editing several items is one transaction. The step column says when the section (and every field in it)
is delivered; fields that depend on a later milestone are shown read-only with that milestone.

<!-- BEGIN GENERATED: props -->
**SC-PROP-01 — Page (nothing selected) · Trang (không chọn gì)** (step U3.7; header `Page 2 · Lights` / `Schematic page · A3 landscape`)

| Section | Field | Example value |
|---|---|---|
| Page | Number | 2 |
| Page | Description | Lights |
| Page | Kind | Schematic ▾ |
| Page | Plot frame | A3 landscape ▾ |
| Page | Grid | 2.5 mm ▾ |
| Title block | Drawn by | (designer) |
| Title block | Checked by |  |
| Title block | Revision | B |
| Title block | Date | 2026-10-23 |

**SC-PROP-02 — Symbol / device · Ký hiệu / thiết bị** (step U3.2; header `K1 · coil` / `Device K1 · relay-5p-iso280`)

| Section | Field | Example value |
|---|---|---|
| Device | Tag | K1 |
| Device | Description | Headlamp relay |
| Device | Part | relay-5p-iso280 … |
| Device | Value | — |
| Device | Location | +engine_bay ▾ |
| Device | Parent | A1 |
| Symbol | Variant | coil ▾ |
| Symbol | Rotation | 0° ▾ |
| Symbol | Mirrored | no |
| Symbol | Pins shown | 85, 86 |
| Symbol | Second text | none ▾ |
| Placement | Page · zone | 2 · 3C |
| Placement | Position | 220.0, 140.0 mm |

**SC-PROP-03 — Wire · Dây** (step U3.4; header `Wire 14` / `K1.X1.87 → E1.X1.1 · 1.5 RD/YE`)

| Section | Field | Example value |
|---|---|---|
| Identity | Number | 14 |
| Identity | Signal name | HEADLAMP_LH |
| Identity | Number lock | off |
| Physical | CSA | 1.5 mm² ▾ |
| Physical | Colour | RD/YE ▾ |
| Physical | Wire type | FLRY-B 1.5 ▾ |
| Physical | Twist group | — |
| Physical | Shield group | — |
| Ends | From | K1.X1.87 ↗ |
| Ends | To | E1.X1.1 ↗ |
| Drawing | Routing | Auto ▾ |
| Drawing | Segments | 2 |
| Harness | Harness | W1 (M7) |
| Harness | Length | — (M7) |

**SC-PROP-04 — Splice · Mối nối** (step U3.4; header `SP1` / `Splice · 3 wires`)

| Section | Field | Example value |
|---|---|---|
| Device | Tag | SP1 |
| Device | Location | +engine_bay ▾ |
| Wires | In | 5 · 1.5 RD |
| Wires | Out | 14 · 1.5 RD/YE |
| Wires | Out | 15 · 1.5 RD |

**SC-PROP-05 — Off-sheet end · Đầu sang trang** (step U3.4; header `Off-sheet · wire 9` / `→ page 3 · 2B`)

| Section | Field | Example value |
|---|---|---|
| Off-sheet | Wire | 9 |
| Off-sheet | Other end | page 3 · 2B · S1.X1.2 ↗ |
| Off-sheet | Direction | Right ▾ |

**SC-PROP-06 — Signal label · Nhãn tín hiệu** (step U3.6; header `Label HEADLAMP_LH` / `on wire 14`)

| Section | Field | Example value |
|---|---|---|
| Label | Signal | HEADLAMP_LH |
| Label | Height | 2.5 mm |
| Label | Rotation | 0° |
| Label | Net | N12 (read-only) |

**SC-PROP-07 — Text · Chữ** (step U3.6; header `Text` / `Note`)

| Section | Field | Example value |
|---|---|---|
| Text | Text | Headlamp circuit |
| Text | Height | 3.5 mm ▾ |
| Text | Align | Left ▾ |
| Text | Rotation | 0° ▾ |
| Text | Bold | off |
| Text | Frame | off |

**SC-PROP-08 — Graphic · Hình vẽ** (step U3.6; header `Rectangle` / `Sheet graphic`)

| Section | Field | Example value |
|---|---|---|
| Shape | Kind | Rectangle |
| Shape | Line width | 0.25 mm ▾ |
| Shape | Dash | Dash-dot ▾ |
| Shape | Fill | None ▾ |
| Shape | Locked | no |

**SC-PROP-09 — Several items · Nhiều đối tượng** (step U3.3; header `3 symbols, 2 wires` / `Mixed selection`)

| Section | Field | Example value |
|---|---|---|
| Symbols (3) | Rotation | (varies) |
| Symbols (3) | Location | +engine_bay ▾ |
| Wires (2) | CSA | 1.5 mm² ▾ |
| Wires (2) | Colour | (varies) |

<!-- END GENERATED: props -->

## 7. Tool options

Shown in the Properties panel (`Tool` tab) while a tool runs; the two most important options are also shown
in the on-canvas command input (SH-14).

<!-- BEGIN GENERATED: tools -->
**SC-TOOL-01 — Wire tool · Công cụ dây** (step U3.4; header `Wire tool` / `Pick end pin`)

| Section | Field | Example value |
|---|---|---|
| Tool options | CSA | 1.5 mm² ▾ |
| Tool options | Colour | RD ▾ |
| Tool options | Number | auto (15) |
| Tool options | Wire type | FLRY-B ▾ |
| Tool options | First bend | horizontal ▾ |
| Tool options | Second wire on a pin | ask ▾ |
| Tool options | Continuous | on |
| Keys | Space | flip first bend |
| Keys | Backspace | remove via point |
| Keys | O | off-sheet end |
| Keys | L | pick pin from list |
| Keys | Esc | cancel wire, then leave tool |

**SC-TOOL-02 — Place device · Đặt thiết bị** (step U3.2; header `Place device` / `K2 · relay-5p-iso280`)

| Section | Field | Example value |
|---|---|---|
| Tool options | Device | K2 (new) ▾ |
| Tool options | Variant | coil ▾ |
| Tool options | Rotation | 0° ▾ |
| Tool options | Repeat placement | on |
| Tool options | Then place | remaining symbols |
| Keys | Space / R | rotate |
| Keys | M | mirror |
| Keys | Tab | next variant |
| Keys | Esc | cancel |

**SC-TOOL-03 — Text and graphic tools · Công cụ chữ và hình** (step U3.6; header `Text tool` / `Click to place`)

| Section | Field | Example value |
|---|---|---|
| Tool options | Height | 2.5 mm ▾ |
| Tool options | Align | Left ▾ |
| Tool options | Line width | 0.25 mm ▾ |
| Tool options | Dash | Solid ▾ |
| Tool options | Fill | None ▾ |

**SC-TOOL-04 — Place symbol · Đặt ký hiệu** (step S2b; header `Place symbol` / `F3 · Fuse`)

| Section | Field | Example value |
|---|---|---|
| Tool options | Device | (new) F3 ▾ |
| Tool options | Part | (generic) Fuse ▾ |
| Tool options | Value | 20 ▾ A |
| Tool options | Rotation | 0° ▾ |
| Tool options | Then place remaining symbols | on |
| Keys | V | edit the value |
| Keys | Space / R | rotate |
| Keys | M | mirror |
| Keys | Tab | next role |
| Keys | Esc | back, then leave |

<!-- END GENERATED: tools -->

## 8. Context menus

Conventions: [SH-28](../shell/shell.md#sh-28-context-menu-conventions). Entries that reference a ribbon
item are the same command; an entry appears in the step of its command.

<!-- BEGIN GENERATED: ctx -->
| ID | Target (en · vi) | Step | Entries in order |
|---|---|---|---|
| SC-CTX-01 | Empty canvas · Vùng trống | U2.5 | Repeat <last command> · Paste (SR-HOME-01) · Place device (SR-INS-01) · New device (SR-INS-02) · Text (SR-INS-10) · Fit page (SR-VIEW-01) · Page properties (SR-PAGE-08) |
| SC-CTX-02 | Symbol · Ký hiệu | U2.5 | Move (SR-HOME-09) · Rotate (SR-HOME-10) · Mirror (SR-HOME-11) · Variant (SR-SYM-05) · Reset texts (SR-SYM-07) · Lock position (SR-SYM-04) · Show all locations (SR-DEV-05) · Go to related (SR-DEV-07) · Show in Design tab (SR-DEV-06) · Copy (SR-HOME-03) · Device properties (SR-DEV-01) · Delete symbol (Del) · Delete device (Shift+Del) |
| SC-CTX-03 | Wire · Dây | U2.5 | Highlight net (SR-WIRE-10) · Insert splice (SR-WT-07) · Reset routing (SR-WIRE-07) · Signal name (SR-WIRE-11) · Twisted pair (SR-WIRE-14) · Go to other end (SR-WT-09) · Apply to net (SR-WIRE-13) · Match properties (SR-HOME-15) · Wire properties… (DL-03) · Delete wire (Del) |
| SC-CTX-04 | Wire segment · Đoạn dây | U3.4 | Edit segment (SR-WIRE-08) · Add bend (SR-WIRE-09) · Remove bend · Reset routing (SR-WIRE-07) |
| SC-CTX-05 | Off-sheet end · Đầu sang trang | U3.8 | Go to other end (SR-WT-09) · Change target pin… · Delete |
| SC-CTX-06 | Label / text · Nhãn / chữ | U3.6 | Edit text (SR-TXT-01) · Height (SR-TXT-02) · Rotate (SR-TXT-04) · Properties… · Delete |
| SC-CTX-07 | Several items · Nhiều đối tượng | U3.5 | Move (SR-HOME-09) · Rotate (SR-HOME-10) · Mirror (SR-HOME-11) · Align (SR-HOME-12) · Copy (SR-HOME-03) · Select same (SR-HOME-07) · Properties… · Delete |
| SC-CTX-08 | Page (Project tab) · Trang (tab Dự án) | U3.7 | Open · New page after… · Duplicate (SR-PAGE-02) · Renumber pages (SR-PAGE-04) · Page properties (SR-PAGE-08) · Delete (SR-PAGE-03) |
| SC-CTX-09 | Device (Design tab) · Thiết bị (tab Thiết kế) | U3.9 | Place · Show all locations (SR-DEV-05) · Select on page · Duplicate device (SR-DEV-04) · Device properties (SR-DEV-01) · Delete device |
| SC-CTX-10 | Part (Parts tab) · Linh kiện (tab Linh kiện) | U3.2 | Place as new device · New device with this part… · Add to favourites · Edit part (S4) · Show in Library Manager (S3) |
| SC-CTX-11 | Symbol (Symbols tab) · Ký hiệu (tab Ký hiệu) | S2b | Place · Add to favourites · Parts using this symbol… (S3) · Edit symbol (S5) · Duplicate to My library (S5) |
| SC-CTX-12 | Row (Library Manager) · Dòng (Quản lý thư viện) | S3 | Place · New device with this part… · Edit / View · Duplicate… · Copy to library… · Add to favourites · Show file · Delete |
<!-- END GENERATED: ctx -->

## 9. Status-bar fields (in addition to the shell fields)

<!-- BEGIN GENERATED: status -->
| ID | en | vi | Step | Description |
|---|---|---|---|---|
| SC-STAT-01 | Page and paper | Trang và khổ giấy | U2.5 | `Page 2/5 · A3` — Click = Go to page (U3.7). |
| SC-STAT-02 | Snap target | Điểm bắt | U3.1 | `⌖ pin K1.X1.30` — Kind and name of the snap under the cursor (CV-05). |
| SC-STAT-03 | Drag delta | Độ dời | U3.3 | `ΔX 20.0 ΔY 0.0` — During a drag (CV-07). |
| SC-STAT-04 | Segment length | Chiều dài đoạn | U3.4 | `L 35.0 mm` — While drawing a wire. |
<!-- END GENERATED: status -->

## 10. Main flows

### 10.1 Draw a wire (U3.4 · WR-06)
1. `W`, Insert ▸ Wire or the tool strip. Properties shows the Wire tool options (SC-TOOL-01); free pins show
   their open-circle marker (SY-03).
2. Hover: the nearest pin within 8 px gets a ring; the command input shows `K1.X1.87 · NO`.
3. Click pin A. A live Auto path follows the cursor (router WR-02).
4. Click empty paper = via point (wire becomes Manual); Backspace removes it; Space flips the first bend.
5. Click pin B: one transaction creates the wire with the tool options. A pin that already has a wire asks
   `[S]plice / [A]llow / [C]ancel` (existing). `O` ends off-sheet; `L` picks the target from a list; typing
   `A10.X12.23` picks it by name.
6. The tool stays active (continuous); Esc cancels the current wire, a second Esc returns to Select.

### 10.2 Place a device (U3.2 · SY-17…SY-20)
1. Pick from the Parts tab (single click, double-click, Enter, or Place button), select an unplaced device (○)
   from the Project/Design tab, or type `PD K1 coil`. Alternatively, drag from the navigator onto the page.
2. The symbol is picked into hand (`PlaceSymbolTool`) immediately without requiring an OS drag loop.
   A ghost follows the cursor; Space / R rotates, M mirrors, Tab cycles the symbol variants (coil / contact)
   BEFORE placing the first symbol.
3. Click places. For a part: automatically provisions the new device with the next suggested tag (`K1`, `K2`...)
   + symbol in one undo step. Continuous placement continues for repeated placements (SY-20) until Esc.
4. Ground points (`GROUND` / `GND`): Auto-provisions a default ground point device (`BuiltInParts.GroundPoint`,
   tag `GP1`/`G1`, 1 dynamic pin) if the project has none. When ground points exist, offers the first tag or
   accepts a typed tag (`GND G2`), auto-creating new ground devices on demand without requiring manual `NEWDEVICE`.
5. Placing over an existing wire never connects anything (ADR 0001); pins lying on a wire are only
   highlighted as a warning.

### 10.3 Drag a part (U3.3 · SE-03, U3.4 · WR-08)
1. Press on a symbol and drag: it snaps to the grid (Alt = free).
2. Auto wires attached to it are re-routed every frame (dashed preview); Manual wires keep their inner
   segments and stretch the first / last one (WR-04).
3. Release = one `MoveSheetItems` command (+ manual wire updates) = one undo step. Nothing is written while
   dragging; Esc cancels and restores.

### 10.4 Change a part (U3.2 · CMD-CHGPART)
Devices ▸ Change part → part picker → a two-column pin map (old → new, auto-matched by id, then by name);
wires on pins that disappear are listed and must be confirmed; never deleted silently.

## 11. Interaction summary

| Action | Behaviour | Item | Step |
|---|---|---|---|
| Click / Shift+click / Ctrl+click | select / add / toggle | SE-01 | U3.3 |
| Drag left → right on paper | window selection (blue, solid) | SE-02 | U3.3 |
| Drag right → left on paper | crossing selection (green, dashed) | SE-02 | U3.3 |
| Tab while hovering | cycle overlapping items | SE-01 | U3.3 |
| Double-click symbol / wire / text | device properties / wire properties / edit in place | SE-01, DL-01, DL-03, TX-01 | U3.10 / U3.6 |
| Drag symbol | move, wires follow | SE-03, WR-08 | U3.3 / U3.4 |
| Drag wire segment handle | reshape (Manual) | WR-10 | U3.4 |
| Drag wire end handle | reconnect to another pin | WR-11 | U3.4 |
| Drag from a free pin | start a wire without pressing W | WR-07 | U3.4 |
| Drag symbol tag | move the tag (Ext) | SY-12 | U3.2 |
| Arrows / Shift / Alt | nudge 1 grid / 10 grid / 0.5 mm, merged into one undo step | SE-06 | U3.3 |
| Wheel / middle drag / Space+drag | zoom at cursor / pan / pan | CV-01, CV-03 | U3.1 |
| Hover (500 ms) | tooltip: symbol, pin, wire, off-sheet target | CV-11 | U3.1 |
| Right-click | context menu | SC-CTX-* | per entry |

## 12. Schematic keys (in addition to SH-17)

| Keys | Action |
|---|---|
| `W` · `PD` · `ND` · `SP` · `O` · `GND` · `L` · `T` · `LI` · `REC` · `EL` · `PL` | wire · place device · new device · splice · off-sheet · ground · label · text · line · rectangle · ellipse · polyline |
| `M` · `RO` / Space / R · `MI` · `AL` · Del / Shift+Del | move · rotate · mirror · align · delete symbol / with device |
| Ctrl+K · `RR` | reset routing |
| Ctrl+T · Ctrl+L · Ctrl+G · Ctrl+PgUp / PgDn | new page · page properties · go to page · previous / next page |
| Tab (placing) · M (placing) · Backspace (wire) | next symbol variant · mirror · remove via point |
| F2 | edit text in place |

## 13. Behaviour items by area

| File | IDs | Step |
|---|---|---|
| [visual-style.md](items/visual-style.md) | VS-01…VS-10 | U3.1 |
| [canvas-view.md](items/canvas-view.md) | CV-01…CV-14 (CV-12 Deferred) | U3.1 |
| [symbols-devices.md](items/symbols-devices.md) | SY-01…SY-22 | U3.2 |
| [selection-editing.md](items/selection-editing.md) | SE-01…SE-06 · SE-07…SE-20 (SE-15 dropped) | U3.3 · U3.5 |
| [wires.md](items/wires.md) | WR-01…WR-24 (WR-05, 21, 22 Deferred; WR-24 not supported) | U3.4 |
| [texts-graphics.md](items/texts-graphics.md) | TX-01…TX-10 (TX-08 Deferred) | U3.6 |
| [pages.md](items/pages.md) | PG-01…PG-18 (PG-11, PG-12 Deferred) | U3.7 |
| [templates-title-block.md](items/templates-title-block.md) | TB-01…TB-14 (TB-11 Deferred) | U3.7 (TB-14 in U3.1) |
| [project.md](items/project.md) | PR-01…PR-08 | U3.7 |
| [cross-references.md](items/cross-references.md) | XR-01…XR-08 | U3.8 |
| [dialogs.md](items/dialogs.md) | DL-01…DL-08 (DL-07 → SH-20) | U3.10 |
| [settings.md](items/settings.md) | ST-01…ST-09 (ST-09 → SH-21); the pages are built in S7 (DP-G2) | U3.10 · S7 |
| [symbol-first.md](items/symbol-first.md) | SF-01…SF-10 | S2b |
| [library.md](items/library.md) | LB-01…LB-12 · LB-30…LB-36 | S3 · S6 |
| [part-editor.md](items/part-editor.md) | PE-01…PE-10 | S4 |
| [symbol-editor.md](items/symbol-editor.md) | SD-01…SD-11 | S5 |
| [productivity.md](items/productivity.md) | DP-G1…DP-G4 · DP-01…DP-08, DP-12 | S7 |
| [outputs.md](items/outputs.md) | RP-01…RP-09 | S8 |

Where an item file disagrees with [decisions.md §3](../decisions.md#3-resolved-conflicts-between-documents) or
[core-changes.md](../core-changes.md), those win.
