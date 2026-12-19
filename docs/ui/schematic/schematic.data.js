/* dcad UI specification — Schematic workspace catalogue (single source for schematic.html and the
   generated tables of schematic.md; run `node docs/ui/tools/gen-md.mjs` after editing).
   item: { id, en, vi, icon, size L|S|C|T, key?, value?, step, does, spec? } — see assets/spec.js. */
window.SCHEMATIC = {
ribbon: [
 { id:'home', en:'Home', vi:'Trang chủ', groups:[
  { id:'clip', en:'Clipboard', vi:'Bộ nhớ tạm', items:[
   { id:'SR-HOME-01', en:'Paste', vi:'Dán', icon:'paste', size:'L', key:'Ctrl+V', step:'U3.5', spec:'SE-10', does:'Paste preview follows the cursor; click places. Pasted devices get new tags, pasted wires new numbers.' },
   { id:'SR-HOME-02', en:'Cut', vi:'Cắt', icon:'cut', size:'S', key:'Ctrl+X', step:'U3.5', spec:'SE-10', does:'Copy, then delete the selection (one undo step).' },
   { id:'SR-HOME-03', en:'Copy', vi:'Sao chép', icon:'copy', size:'S', key:'Ctrl+C', step:'U3.5', spec:'SE-10', does:'Copy symbols, wires between them, texts, labels, graphics; also as TSV text.' },
   { id:'SR-HOME-04', en:'Duplicate', vi:'Nhân bản', icon:'duplicate', size:'S', key:'Ctrl+D', step:'U3.5', spec:'SE-12', does:'Copy + paste at +10 / +10 mm at once, selecting the copy.' } ]},
  { id:'select', en:'Select', vi:'Chọn', items:[
   { id:'SR-HOME-05', en:'Select', vi:'Chọn', icon:'select', size:'L', key:'Esc', step:'U2.5', spec:'SE-01', does:'Default tool: click, window / crossing selection, drag to move (U3.3).' },
   { id:'SR-HOME-06', en:'Select all', vi:'Chọn tất cả', icon:'select-all', size:'S', key:'Ctrl+A', step:'U3.3', does:'Every item of the page.' },
   { id:'SR-HOME-07', en:'Select same', vi:'Chọn cùng loại', icon:'select-same', size:'S', step:'U3.5', spec:'SE-14', does:'Menu: all symbols of this device · wires of this net · all of this part · same CSA / colour.' },
   { id:'SR-HOME-08', en:'Selection filter', vi:'Bộ lọc chọn', icon:'filter', size:'S', step:'U3.3', does:'Toggles which kinds can be selected: symbols, wires, labels, texts, graphics.' } ]},
  { id:'modify', en:'Modify', vi:'Sửa', items:[
   { id:'SR-HOME-09', en:'Move', vi:'Di chuyển', icon:'move', size:'L', step:'U2.5', spec:'SE-03', does:'Base point → destination; accepts typed coordinates (@20,0).' },
   { id:'SR-HOME-10', en:'Rotate', vi:'Xoay', icon:'rotate', size:'S', key:'R / Space', step:'U2.5', spec:'SE-07', does:'90° counter-clockwise around the selection centre; Shift = clockwise.' },
   { id:'SR-HOME-11', en:'Mirror', vi:'Lật', icon:'mirror', size:'S', key:'M', step:'U2.5', spec:'SE-08', does:'Mirror horizontally around the selection centre.' },
   { id:'SR-HOME-12', en:'Align', vi:'Căn chỉnh', icon:'align', size:'S', key:'AL', step:'U3.5', spec:'SE-13', does:'Left / centre / right / top / middle / bottom; distribute; one undo step.' },
   { id:'SR-HOME-13', en:'Delete', vi:'Xoá', icon:'delete', size:'S', key:'Del', step:'U2.5', spec:'SE-09', does:'Delete symbols (device stays); Shift+Del also deletes the devices.' } ]},
  { id:'props', en:'Properties', vi:'Thuộc tính', items:[
   { id:'SR-HOME-14', en:'Properties', vi:'Thuộc tính', icon:'properties', size:'L', key:'Ctrl+E', step:'U2.5', spec:'SH-09', does:'Focus the Properties panel; with one item, Ctrl+E twice opens its dialog (U3.10).' },
   { id:'SR-HOME-15', en:'Match properties', vi:'Chép thuộc tính', icon:'match-properties', size:'S', step:'U3.5', does:'Copy CSA / colour / text style from this item to the next items clicked.' },
   { id:'SR-HOME-16', en:'Find / Replace', vi:'Tìm / Thay', icon:'find', size:'S', key:'Ctrl+F', step:'U3.5', spec:'SE-18', does:'Search tags, wire numbers, signals, texts in the page or project; results in Output ▸ Find results.' } ]},
  { id:'snap', en:'Snap', vi:'Bắt điểm', items:[
   { id:'SR-HOME-17', en:'Grid snap', vi:'Bắt lưới', icon:'grid-snap', size:'T', key:'F7', step:'U2.5', spec:'CV-05', does:'Toggle grid snap.' },
   { id:'SR-HOME-18', en:'Object snap', vi:'Bắt đối tượng', icon:'object-snap', size:'T', key:'F3', step:'U2.5', spec:'CV-05', does:'Toggle pin / endpoint / segment snap.' },
   { id:'SR-HOME-19', en:'Ortho', vi:'Vuông góc', icon:'ortho', size:'T', key:'F8', step:'U2.5', spec:'SE-05', does:'Constrain moves to horizontal / vertical.' },
   { id:'SR-HOME-20', en:'Grid', vi:'Lưới', icon:'grid', size:'C', value:'2.5 mm ▾', step:'U3.1', spec:'CV-04', does:'Grid step of the page: 1 / 2.5 / 5 / 10 mm.' } ]} ]},
 { id:'insert', en:'Insert', vi:'Chèn', groups:[
  { id:'dev', en:'Devices', vi:'Thiết bị', items:[
   { id:'SR-INS-03', en:'Place again', vi:'Đặt lại', icon:'place-again', size:'S', step:'U3.2', spec:'SY-20', does:'Place another symbol of the last placed device / the next device of the same part.' },
   { id:'SR-INS-04', en:'Insert', vi:'Chèn', icon:'part', size:'L', key:'P', step:'S3', spec:'DL-10', does:'CR-37: one selection dialog with a Part tab (P: each click a new device of the part) and a Symbol tab (Y: draw the function first, assign the part later), switched inside; the ribbon item opens it on the Part tab, as P does (Quick insert removed, owner 2026-12-05).' } ]},
  { id:'conn', en:'Connectivity', vi:'Kết nối', items:[
   { id:'SR-INS-05', en:'Wire', vi:'Dây', icon:'wire', size:'L', key:'W', step:'U2.5', spec:'WR-06', does:'Pin → pin; automatic orthogonal routing from U3.4.' },
   { id:'SR-INS-06', en:'Splice', vi:'Mối nối', icon:'splice', size:'S', key:'S', step:'U2.5', spec:'WR-14', does:'Insert a splice into an existing wire.' },
   { id:'SR-INS-07', en:'Ground point', vi:'Điểm mass', icon:'ground', size:'S', key:'GND', step:'U2.5', does:'CR-29/30: a ground symbol in hand at once; after the first click, which ground point it is on (listed, or a new one); GROUND <tag> picks one with no question.' },
   { id:'SR-INS-08', en:'Off-sheet end', vi:'Đầu sang trang', icon:'off-sheet', size:'S', key:'O', step:'U2.5', spec:'XR-02', does:'End the wire being drawn at the page edge; continue on another page.' },
   { id:'SR-INS-09', en:'Signal name', vi:'Tên tín hiệu', icon:'signal-label', size:'S', key:'L', step:'U2.5', spec:'TX-04', does:'CR-32: name the signal of the selected wires, or of the wire clicked next; the name is drawn as labels on the wire (no connection).' } ]},
  { id:'annot', en:'Annotation', vi:'Ghi chú', items:[
   { id:'SR-INS-10', en:'Text', vi:'Chữ', icon:'text', size:'L', key:'T', step:'U2.5', spec:'TX-01', does:'Free text note.' },
   { id:'SR-INS-11', en:'Line', vi:'Đường thẳng', icon:'line', size:'S', key:'LI', step:'U3.6', spec:'TX-05', does:'Line with snapping, width and dash style.' },
   { id:'SR-INS-12', en:'Rectangle', vi:'Hình chữ nhật', icon:'rectangle', size:'S', key:'REC', step:'U3.6', spec:'TX-06', does:'Click-drag; fill none / solid / hatched.' },
   { id:'SR-INS-13', en:'Ellipse', vi:'Hình elip', icon:'ellipse', size:'S', key:'EL', step:'U3.6', spec:'TX-06', does:'Click-drag ellipse.' },
   { id:'SR-INS-14', en:'Polyline', vi:'Đường gấp khúc', icon:'polyline', size:'S', key:'PL', step:'U3.6', spec:'TX-05', does:'Click points, Enter / double-click ends.' },
   { id:'SR-INS-15', en:'Image', vi:'Hình ảnh', icon:'image', size:'S', step:'U3.6', spec:'TX-07', does:'Insert PNG / JPG / SVG as a project asset; resize with handles.' } ]},
  { id:'page', en:'Page', vi:'Trang', items:[
   { id:'SR-INS-16', en:'New page', vi:'Trang mới', icon:'new-page', size:'L', key:'Ctrl+T', step:'U2.5', spec:'PG-01', does:'New page (dialog from U3.7).' } ]} ]},
 { id:'wiring', en:'Wiring', vi:'Đi dây', groups:[
  { id:'draw', en:'Draw', vi:'Vẽ', items:[
   { id:'SR-WIRE-01', en:'Wire', vi:'Dây', icon:'wire', size:'L', key:'W', step:'U2.5', spec:'WR-06', does:'Same command as Insert ▸ Wire.' },
   { id:'SR-WIRE-02', en:'Off-sheet end', vi:'Đầu sang trang', icon:'off-sheet', size:'S', key:'O', step:'U2.5', spec:'WR-23', does:'CR-32: the same item as Insert ▸ Off-sheet end (OFFSHEET).' },
   { id:'SR-WIRE-03', en:'Pick target pin', vi:'Chọn chân đích', icon:'pick-pin', size:'S', key:'L (in WIRE)', step:'U2.5', does:'Searchable pin list (M5-T11).' } ]},
  { id:'defaults', en:'Wire defaults', vi:'Mặc định dây', items:[
   { id:'SR-WIRE-04', en:'CSA', vi:'Tiết diện', icon:'csa', size:'C', value:'1.5 mm² ▾', step:'U2.5', does:'CSA for new wires; with wires selected, also applied to them.' },
   { id:'SR-WIRE-05', en:'Colour', vi:'Màu', icon:'wire-colour', size:'C', value:'RD ▾', step:'U2.5', does:'Colour code from the project colour table (two colours BASE/STRIPE).' },
   { id:'SR-WIRE-06', en:'Number', vi:'Số dây', icon:'wire-number', size:'C', value:'auto ▾', step:'U2.5', does:'Next free number or typed.' } ]},
  { id:'routing', en:'Routing', vi:'Định tuyến', items:[
   { id:'SR-WIRE-07', en:'Reset routing', vi:'Đặt lại đường dây', icon:'reset-routing', size:'L', key:'Ctrl+K / RR', step:'U3.4', spec:'WR-12', does:'Selected wires (or all on the page, after asking) back to Auto.' },
   { id:'SR-WIRE-08', en:'Edit segment', vi:'Sửa đoạn', icon:'edit-segment', size:'S', step:'U3.4', spec:'WR-10', does:'Show segment handles; drag moves a segment parallel to itself (wire becomes Manual).' },
   { id:'SR-WIRE-09', en:'Add bend', vi:'Thêm điểm gấp', icon:'add-bend', size:'S', step:'U3.4', spec:'WR-13', does:'Split a segment into a step at the clicked point.' } ]},
  { id:'net', en:'Net', vi:'Mạng', items:[
   { id:'SR-WIRE-10', en:'Highlight net', vi:'Tô sáng mạng', icon:'highlight-net', size:'L', step:'U3.4', does:'Highlight every wire and pin of the net on all pages.' },
   { id:'SR-WIRE-11', en:'Signal name', vi:'Tên tín hiệu', icon:'signal-label', size:'S', key:'L', step:'U3.4', does:'CR-32: the same item as Insert ▸ Signal name (LABEL).' },
   { id:'SR-WIRE-12', en:'Show connections', vi:'Xem kết nối', icon:'show-connections', size:'S', step:'U3.4', does:'List the pins of the net in Output.' },
   { id:'SR-WIRE-13', en:'Apply to net', vi:'Áp cho cả mạng', icon:'apply-to-net', size:'S', step:'U3.4', spec:'WR-20', does:'Apply CSA / colour of this wire to all wires of the net.' } ]},
  { id:'cable', en:'Cable', vi:'Cáp', items:[
   { id:'SR-WIRE-14', en:'Twisted pair', vi:'Xoắn đôi', icon:'twisted-pair', size:'S', step:'U3.4', does:'Set the same TwistGroup on the selected wires.' } ]},
  // CR-32: SR-WIRE-15 (Shield group) and SR-WIRE-16 (Cable marker) come back with the cable work (multi-core, shielded cables).
  { id:'numbering', en:'Numbering', vi:'Đánh số', items:[
   { id:'SR-WIRE-17', en:'Renumber', vi:'Đánh lại số', icon:'renumber-wires', size:'L', key:'RN', step:'S8', spec:'RP-07', does:'Renumber dialog: scope, start, step, order; locked numbers are kept.' },
   { id:'SR-WIRE-18', en:'Lock numbers', vi:'Khoá số', icon:'lock-numbers', size:'S', step:'S8', spec:'RP-07', does:'Lock / unlock numbers of the selected wires.' } ]} ]},
 { id:'page', en:'Page', vi:'Trang', groups:[
  { id:'pages', en:'Pages', vi:'Trang', items:[
   { id:'SR-PAGE-01', en:'New page', vi:'Trang mới', icon:'new-page', size:'L', key:'Ctrl+T', step:'U2.5', spec:'PG-01', does:'Same command as Insert ▸ New page.' },
   { id:'SR-PAGE-02', en:'Duplicate', vi:'Nhân bản', icon:'duplicate-page', size:'S', step:'U3.7', spec:'PG-07', does:'Copy the page; new devices or same devices.' },
   { id:'SR-PAGE-03', en:'Delete', vi:'Xoá', icon:'delete-page', size:'S', step:'U3.7', spec:'PG-08', does:'Delete drawings only, or drawings + devices shown only here.' },
   { id:'SR-PAGE-04', en:'Renumber pages', vi:'Đánh lại số trang', icon:'renumber-pages', size:'S', step:'U3.7', spec:'PG-09', does:'Start, step, preview old → new.' } ]},
  { id:'nav', en:'Navigate', vi:'Điều hướng', items:[
   { id:'SR-PAGE-05', en:'Previous', vi:'Trang trước', icon:'previous', size:'S', key:'Ctrl+PgUp', step:'U2.5', does:'Previous page by number.' },
   { id:'SR-PAGE-06', en:'Next', vi:'Trang sau', icon:'next', size:'S', key:'Ctrl+PgDn', step:'U2.5', does:'Next page by number.' },
   { id:'SR-PAGE-07', en:'Go to page', vi:'Tới trang', icon:'go-to-page', size:'S', key:'Ctrl+G', step:'U3.7', spec:'PG-10', does:'Type a number, part of a description, or page.zone (2.3B).' } ]},
  { id:'setup', en:'Setup', vi:'Thiết lập', items:[
   { id:'SR-PAGE-08', en:'Page properties', vi:'Thuộc tính trang', icon:'page-properties', size:'L', key:'Ctrl+L', step:'U3.7', spec:'PG-04', does:'Dialog: general, title block, defaults, info.' },
   { id:'SR-PAGE-09', en:'Plot frame', vi:'Khung bản vẽ', icon:'template', size:'C', value:'A3 landscape ▾', step:'U3.7', spec:'TB-12', does:'Change the plot frame (warns about content outside).' },
   { id:'SR-PAGE-10', en:'Title block', vi:'Khung tên', icon:'title-block', size:'S', step:'U3.7', spec:'TB-07', does:'Edit page title-block values.' } ]},
  { id:'gen', en:'Generate', vi:'Tạo trang', items:[
   { id:'SR-PAGE-11', en:'Cover page', vi:'Trang bìa', icon:'cover-page', size:'S', step:'U3.7', spec:'PG-14', does:'Insert a Cover page (derived content).' },
   { id:'SR-PAGE-12', en:'Contents page', vi:'Trang mục lục', icon:'contents-page', size:'S', step:'U3.7', spec:'PG-15', does:'Insert a Contents page (derived).' },
   { id:'SR-PAGE-13', en:'Device list page', vi:'Trang danh sách thiết bị', icon:'device-list-page', size:'S', step:'S9', spec:'PG-15', does:'Insert a Device list page (derived).' } ]} ]},
 { id:'devices', en:'Devices', vi:'Thiết bị', groups:[
  { id:'device', en:'Device', vi:'Thiết bị', items:[
   { id:'SR-DEV-01', en:'Device properties', vi:'Thuộc tính thiết bị', icon:'device-properties', size:'L', step:'U2.5', spec:'DL-01', does:'Properties of the device; full dialog DL-01 from U3.10.' },
   { id:'SR-INS-01', en:'Place device', vi:'Đặt thiết bị', icon:'place-device', size:'S', key:'PD', step:'U2.5', spec:'SY-17', does:'Place a symbol of an existing device (PD K1 coil); Tab cycles variants (U3.2).' },
   { id:'SR-INS-02', en:'New device', vi:'Thiết bị mới', icon:'new-device', size:'S', key:'ND', step:'U2.5', spec:'DL-02', does:'New device dialog: tag, part, location (exists since M5-T6).' },
   { id:'SR-DEV-02', en:'Rename tag', vi:'Đổi tag', icon:'rename-tag', size:'S', step:'U2.5', does:'RenameDeviceTag; connector tags follow.' },
   { id:'SR-DEV-03', en:'Change part', vi:'Đổi linh kiện', icon:'change-part', size:'S', step:'U3.2', spec:'CMD-CHGPART', does:'Pick a part, map old pins to new pins; wires on dropped pins are listed.' },
   { id:'SR-DEV-04', en:'Duplicate device', vi:'Nhân bản thiết bị', icon:'duplicate-device', size:'S', step:'U3.10', does:'New device with the same part, not placed.' } ]},
  { id:'navigate', en:'Navigate', vi:'Điều hướng', items:[
   { id:'SR-DEV-05', en:'Show all locations', vi:'Mọi vị trí', icon:'show-all-locations', size:'L', step:'U3.8', spec:'XR-07', does:'List every symbol of the device (page · zone); click jumps.' },
   { id:'SR-DEV-06', en:'Show in Design tab', vi:'Hiện ở tab Thiết kế', icon:'show-in-design', size:'S', step:'U3.9', does:'Reveal the device in the Design tab.' },
   { id:'SR-DEV-07', en:'Go to related', vi:'Tới phần liên quan', icon:'go-to-related', size:'S', step:'U3.8', spec:'XR-05', does:'From a coil to its contacts and back.' } ]},
  { id:'tables', en:'Tables', vi:'Bảng', items:[
   { id:'SR-DEV-08', en:'Devices', vi:'Thiết bị', icon:'devices-table', size:'L', step:'U2.5', does:'Open the Devices table (M5-T5).' },
   { id:'SR-DEV-09', en:'Wires', vi:'Dây', icon:'wires-table', size:'S', step:'U2.5', does:'Open the Wires table (bulk edit in M6-T1).' },
   { id:'SR-DEV-10', en:'ECU pinout', vi:'Sơ đồ chân ECU', icon:'ecu-pinout', size:'S', step:'S9', does:'CR-31: ECU pinout - controllers on the left, the pins of one by connector (channel, signal, wire, CSA, colour, goes to, pages).' },
   { id:'SR-DEV-11', en:'I/O list', vi:'Danh sách I/O', icon:'io-list', size:'S', step:'S9', does:'CR-31: I/O list - every channel of every controller; kind, signal, load, current edited in cells; status OK / over rating / kind not supported / free.' },
   { id:'SR-DEV-12', en:'Networks', vi:'Mạng CAN/LIN', icon:'networks', size:'S', step:'S9', does:'CR-31: Networks - CAN / LIN networks, members with their bus pins, terminations, a drawn bus and its checks.' } ]},
  { id:'project', en:'Project data', vi:'Dữ liệu dự án', items:[
   { id:'SR-DEV-13', en:'Locations', vi:'Vị trí lắp', icon:'locations', size:'S', step:'U3.7', spec:'PR-04', does:'Location manager.' },
   { id:'SR-DEV-14', en:'Colour table', vi:'Bảng màu dây', icon:'colour-table', size:'S', step:'U3.7', spec:'PR-05', does:'Wire colour codes.' },
   { id:'SR-DEV-15', en:'Project properties', vi:'Thuộc tính dự án', icon:'project-properties', size:'S', step:'U3.7', spec:'PR-02', does:'Company, customer, number, vehicle, revisions.' } ]},
  { id:'library', en:'Library', vi:'Thư viện', items:[
   { id:'SR-DEV-16', en:'Update from library', vi:'Cập nhật từ thư viện', icon:'update-from-library', size:'S', step:'S6', spec:'LB-30', does:'Same command as Library ▸ Update from library.' },
   { id:'SR-DEV-17', en:'Promote to library', vi:'Đưa lên thư viện', icon:'promote-to-library', size:'S', step:'S6', spec:'LB-31', does:'Same command as Library ▸ Promote to library.' },
   { id:'SR-DEV-18', en:'Renumber tags', vi:'Đánh lại mã hiệu', icon:'renumber', size:'S', key:'RETAG', step:'S7', spec:'DP-08', does:'Renumber device tags by position: selected, page or project; one undo step.' } ]} ]},
 { id:'check', en:'Check', vi:'Kiểm tra', groups:[
  { id:'drc', en:'DRC', vi:'DRC', items:[
   { id:'SR-CHECK-01', en:'Run DRC', vi:'Chạy DRC', icon:'run-drc', size:'L', key:'F9', step:'U2.5', does:'Run all rules; Output opens on the DRC tab.' },
   { id:'SR-CHECK-02', en:'Rules', vi:'Luật', icon:'rules', size:'S', step:'U3.10', does:'Enable / disable rules and change their severity (project).' },
   { id:'SR-CHECK-03', en:'Show markers', vi:'Hiện dấu lỗi', icon:'drc-markers', size:'T', step:'U3.10', does:'Red / orange markers on items with issues; tooltip = message.' } ]},
  { id:'find', en:'Find problems', vi:'Tìm vấn đề', items:[
   { id:'SR-CHECK-04', en:'Open pins', vi:'Chân hở', icon:'open-pins', size:'S', step:'U3.10', does:'Filter the Design tab to devices with open pins.' },
   { id:'SR-CHECK-05', en:'Unplaced devices', vi:'Thiết bị chưa đặt', icon:'unplaced-devices', size:'S', step:'U3.10', does:'Filter to devices with no symbol.' },
   { id:'SR-CHECK-06', en:'Dangling off-sheet', vi:'Đầu sang trang thiếu', icon:'dangling-off-sheet', size:'S', step:'U3.10', does:'Off-sheet ends whose other end is not drawn.' } ]},
  { id:'reports', en:'Reports', vi:'Báo cáo', items:[
   { id:'SR-CHECK-07', en:'Device list', vi:'Danh sách thiết bị', icon:'device-list', size:'S', step:'S8', spec:'RP-04', does:'Opens the Devices table.' },
   { id:'SR-CHECK-08', en:'Wire list', vi:'Danh sách dây', icon:'wire-list', size:'S', step:'S8', spec:'RP-04', does:'Opens the Wires table.' },
   { id:'SR-CHECK-09', en:'BOM', vi:'Bảng vật tư', icon:'bom', size:'S', step:'S8', spec:'RP-04', does:'Opens the bill of materials table.' },
   { id:'SR-CHECK-10', en:'Export Excel', vi:'Xuất Excel', icon:'export-excel', size:'S', step:'S8', spec:'RP-05', does:'Same command as Output ▸ Export tables.' },
   { id:'SR-CHECK-11', en:'Generic parts', vi:'Chưa gán linh kiện', icon:'generic-parts', size:'S', step:'S2b', spec:'SF-07', does:'Select every device that has no real part assigned yet.' } ]} ]},
 { id:'library', en:'Library', vi:'Thư viện', groups:[
  { id:'libmain', en:'Library', vi:'Thư viện', items:[
   { id:'SR-LIB-01', en:'Library Manager', vi:'Quản lý thư viện', icon:'library', size:'L', key:'Ctrl+Shift+L', step:'S3', spec:'LB-04', does:'Open the Library Manager: every part and symbol of the project and of all sources, with search, filters and details.' },
   { id:'SR-LIB-14', en:'Parts', vi:'Linh kiện', icon:'bom', size:'S', step:'P9', spec:'ADR 0023', does:'Open the Parts page: product groups, the group\'s parts as a table edited in place, each part\'s tabs, New part, Copy from, Import and Export.' },
   { id:'SR-LIB-15', en:'Product groups', vi:'Nhóm sản phẩm', icon:'filter', size:'S', step:'P9', spec:'ADR 0023', does:'Open the product groups of a library of your own as a table: id, names, kind, tag prefix, the fields and functions the group\'s parts start with.' },
   { id:'SR-LIB-16', en:'Function types', vi:'Loại chức năng', icon:'symbol', size:'S', step:'P9', spec:'ADR 0023', does:'Open the function types of a library of your own as a table: id, names, points, links, fields, main or not, I/O.' },
   { id:'SR-LIB-13', en:'Plot frames', vi:'Khung bản vẽ (Plot frame)', icon:'page', size:'S', step:'S9', spec:'TB-11', does:'Open the page of plot frames: every plot frame of the project, the libraries and dcad, with New, Edit, Duplicate, Delete, Set as default, Import and Export.' },
   { id:'SR-LIB-05', en:'Sources', vi:'Nguồn thư viện', icon:'sources', size:'S', step:'S3', spec:'LB-03', does:'Settings ▸ Libraries: add a folder, create a library, order, enable, lock.' },
   { id:'SR-LIB-06', en:'Reload', vi:'Nạp lại', icon:'reload', size:'S', step:'S3', spec:'LB-02', does:'Read all library sources again.' } ]},
  { id:'libnew', en:'Create', vi:'Tạo mới', items:[
   { id:'SR-LIB-02', en:'New part', vi:'Linh kiện mới', icon:'new-part', size:'L', key:'NEWPART', step:'S4', spec:'PE-01', does:'New part from blank, a symbol or a copy; opens the part editor.' },
   { id:'SR-LIB-03', en:'New symbol', vi:'Ký hiệu mới', icon:'new-symbol', size:'L', key:'NEWSYMBOL', step:'S5', spec:'SD-01', does:'New symbol; opens the symbol editor.' },
   { id:'SR-LIB-04', en:'Connector wizard', vi:'Tạo giắc nhanh', icon:'connector-wizard', size:'S', step:'S4', spec:'PE-10', does:'Rows × columns, numbering order and pattern make an n-way connector part.' },
   { id:'SR-LIB-07', en:'Edit part', vi:'Sửa linh kiện', icon:'edit-part', size:'S', step:'S4', spec:'PE-01', does:'Open the part of the selected device in the part editor.' } ]},
  { id:'libproj', en:'Project library', vi:'Thư viện dự án', items:[
   { id:'SR-LIB-09', en:'Update from library', vi:'Cập nhật từ thư viện', icon:'update-part', size:'L', step:'S6', spec:'LB-30', does:'List the project parts and symbols whose library has a newer revision; show the differences; update the chosen ones in one step.' },
   { id:'SR-LIB-10', en:'Promote to library', vi:'Đưa lên thư viện', icon:'promote-part', size:'S', step:'S6', spec:'LB-31', does:'Copy parts and symbols made in the project to a library.' },
   { id:'SR-LIB-08', en:'Purge unused', vi:'Dọn mục không dùng', icon:'purge-unused', size:'S', step:'S6', spec:'LB-35', does:'Remove project parts and symbols nothing uses.' } ]},
  { id:'libx', en:'Exchange', vi:'Trao đổi', items:[
   { id:'SR-LIB-11', en:'Export package', vi:'Xuất gói', icon:'export-package', size:'S', step:'S6', spec:'LB-32', does:'Write a library or the project library as a .dcadlib file.' },
   { id:'SR-LIB-12', en:'Import package', vi:'Nhập gói', icon:'import-package', size:'S', step:'S6', spec:'LB-33', does:'Check and install a .dcadlib file as a library source.' } ]} ]},
 { id:'output', en:'Output', vi:'Xuất bản', groups:[
  { id:'outdoc', en:'Document', vi:'Tài liệu', items:[
   { id:'SR-OUT-01', en:'Export PDF', vi:'Xuất PDF', icon:'export-pdf', size:'L', step:'S8', spec:'RP-01', does:'Multi-page vector PDF: all pages, the current page or a range; colour or black and white.' },
   { id:'SR-OUT-02', en:'Print', vi:'In', icon:'print', size:'L', key:'Ctrl+P', step:'S8', spec:'RP-02', does:'Make a PDF and open it in the system viewer for printing.' } ]},
  { id:'outtab', en:'Tables', vi:'Bảng', items:[
   { id:'SR-OUT-03', en:'Export tables', vi:'Xuất bảng', icon:'export-tables', size:'L', step:'S8', spec:'RP-05', does:'Device list, wire list and BOM to an Excel workbook or CSV files.' },
   { id:'SR-OUT-04', en:'BOM', vi:'Bảng vật tư', icon:'bom', size:'S', step:'S8', spec:'RP-04', does:'Open the bill of materials table.' },
   { id:'SR-OUT-05', en:'Renumber wires', vi:'Đánh lại số dây', icon:'renumber-wires', size:'S', key:'RN', step:'S8', spec:'RP-07', does:'Same command as Wiring ▸ Renumber.' } ]},
  { id:'outrev', en:'Revisions', vi:'Phiên bản', items:[
   { id:'SR-OUT-06', en:'Release revision', vi:'Phát hành phiên bản', icon:'release-revision', size:'L', step:'S9', spec:'CR-48', does:'Give the project its next revision (A, B, C…), check it first and lock the wire numbers.' } ]} ]},
 { id:'view', en:'View', vi:'Xem', groups:[
  { id:'zoom', en:'Zoom', vi:'Thu phóng', items:[
   { id:'SR-VIEW-01', en:'Fit page', vi:'Vừa trang', icon:'fit-page', size:'L', key:'Ctrl+9', step:'U3.1', spec:'CV-02', does:'Whole page in view.' },
   { id:'SR-VIEW-02', en:'Fit content', vi:'Vừa nội dung', icon:'fit-content', size:'S', key:'Ctrl+8', step:'U2.5', spec:'CV-02', does:'All content in view (ZOOM E).' },
   { id:'SR-VIEW-03', en:'Zoom selection', vi:'Vừa vùng chọn', icon:'zoom-selection', size:'S', key:'Ctrl+7', step:'U3.1', spec:'CV-02', does:'Selection in view.' },
   { id:'SR-VIEW-04', en:'Zoom window', vi:'Phóng khung', icon:'zoom-window', size:'S', key:'Z W', step:'U3.1', spec:'CV-02', does:'Drag a rectangle to zoom into.' },
   { id:'SR-VIEW-05', en:'100 %', vi:'100 %', icon:'zoom-100', size:'S', key:'Ctrl+0', step:'U3.1', spec:'CV-02', does:'Real size on screen.' } ]},
  { id:'show', en:'Show', vi:'Hiển thị', items:[
   { id:'SR-VIEW-06', en:'Pin numbers', vi:'Số chân', icon:'pin-numbers', size:'T', step:'U3.2', spec:'SY-13', does:'Show / hide pin numbers (project setting).' },
   { id:'SR-VIEW-07', en:'Wire numbers', vi:'Số dây', icon:'wire-number', size:'T', step:'U3.4', spec:'WR-16', does:'Show / hide wire numbers.' },
   { id:'SR-VIEW-08', en:'Wire colours', vi:'Màu dây', icon:'wire-colour', size:'T', step:'U3.4', spec:'WR-17', does:'Draw wires in their colour (0.5 mm).' },
   { id:'SR-VIEW-09', en:'Cross-references', vi:'Tham chiếu chéo', icon:'cross-references', size:'T', step:'U3.8', spec:'XR-03', does:'Show / hide cross-reference texts.' },
   { id:'SR-VIEW-12', en:'Signal names', vi:'Tên tín hiệu', icon:'signal-name', size:'T', step:'S9', does:'CR-32: show / hide the signal names (project setting, print too).' },
   { id:'SR-VIEW-10', en:'Grid', vi:'Lưới', icon:'grid', size:'T', step:'U3.1', spec:'CV-04', does:'Show / hide the grid (snap independent).' },
   { id:'SR-VIEW-11', en:'DRC markers', vi:'Dấu lỗi DRC', icon:'drc-markers', size:'T', step:'U3.10', does:'Same setting as Check ▸ Show markers.' } ]} ]}
],
ctxTabs: [
 { id:'wiretools', en:'Wire Tools', vi:'Công cụ dây', caption:'Wire', kinds:['wire','wire-graphic'], groups:[
  { id:'wire', en:'Wire', vi:'Dây', items:[
   { id:'SR-WT-01', en:'CSA', vi:'Tiết diện', icon:'csa', size:'C', value:'1.5 mm² ▾', step:'U3.4', does:'CSA of the selected wires.' },
   { id:'SR-WT-02', en:'Colour', vi:'Màu', icon:'wire-colour', size:'C', value:'RD/YE ▾', step:'U3.4', does:'Colour of the selected wires.' },
   { id:'SR-WT-03', en:'Number', vi:'Số dây', icon:'wire-number', size:'C', value:'14', step:'U3.4', does:'Number of a single selected wire.' } ]},
  { id:'routing', en:'Routing', vi:'Định tuyến', items:[
   { id:'SR-WT-04', en:'Reset routing', vi:'Đặt lại đường dây', icon:'reset-routing', size:'L', key:'Ctrl+K', step:'U3.4', spec:'WR-12', does:'Back to Auto.' },
   { id:'SR-WT-05', en:'Add bend', vi:'Thêm điểm gấp', icon:'add-bend', size:'S', step:'U3.4', spec:'WR-13', does:'Split a segment.' },
   { id:'SR-WT-06', en:'Edit segment', vi:'Sửa đoạn', icon:'edit-segment', size:'S', step:'U3.4', spec:'WR-10', does:'Segment handles.' } ]},
  { id:'connect', en:'Connect', vi:'Kết nối', items:[
   { id:'SR-WT-07', en:'Insert splice', vi:'Chèn mối nối', icon:'splice', size:'S', key:'SP', step:'U3.4', spec:'WR-14', does:'Splice at the clicked point.' },
   { id:'SR-WT-08', en:'Highlight net', vi:'Tô sáng mạng', icon:'highlight-net', size:'S', step:'U3.4', does:'As Wiring ▸ Highlight net.' },
   { id:'SR-WT-09', en:'Go to other end', vi:'Tới đầu kia', icon:'go-to-related', size:'S', step:'U3.8', spec:'XR-05', does:'Off-sheet wire → page of the other end.' } ]},
  { id:'harness', en:'Harness', vi:'Bộ dây', items:[
   { id:'SR-WT-10', en:'Assign to harness', vi:'Gán vào bộ dây', icon:'harness', size:'S', step:'U4.2', does:'Assign the selected wires to a harness.' } ]} ]},
 { id:'symtools', en:'Symbol Tools', vi:'Công cụ ký hiệu', caption:'Symbol', kinds:['symbol'], groups:[
  { id:'arrange', en:'Arrange', vi:'Sắp xếp', items:[
   { id:'SR-SYM-01', en:'Rotate', vi:'Xoay', icon:'rotate', size:'L', key:'Space', step:'U2.5', spec:'SE-07', does:'As Home ▸ Rotate.' },
   { id:'SR-SYM-02', en:'Mirror', vi:'Lật', icon:'mirror', size:'S', key:'MI', step:'U2.5', spec:'SE-08', does:'As Home ▸ Mirror.' },
   { id:'SR-SYM-03', en:'Align', vi:'Căn chỉnh', icon:'align', size:'S', key:'AL', step:'U3.5', spec:'SE-13', does:'As Home ▸ Align.' },
   { id:'SR-SYM-04', en:'Lock position', vi:'Khoá vị trí', icon:'lock', size:'T', step:'U3.5', spec:'SE-16', does:'Locked items move only when unlocked.' } ]},
  { id:'symbol', en:'Symbol', vi:'Ký hiệu', items:[
   { id:'SR-SYM-05', en:'Variant', vi:'Biến thể', icon:'variant', size:'C', value:'coil ▾', step:'U3.2', spec:'SY-22', does:'SetSymbolVariant: coil / contact NO / NC / changeover.' },
   { id:'SR-SYM-07', en:'Reset texts', vi:'Đặt lại chữ', icon:'reset-texts', size:'S', step:'U3.2', spec:'SY-12', does:'Tag / description back to their default anchors.' } ]},
  { id:'device', en:'Device', vi:'Thiết bị', items:[
   { id:'SR-SYM-08', en:'Device properties', vi:'Thuộc tính thiết bị', icon:'device-properties', size:'L', step:'U2.5', does:'As Devices ▸ Device properties.' },
   { id:'SR-SYM-09', en:'Show all locations', vi:'Mọi vị trí', icon:'show-all-locations', size:'S', step:'U3.8', spec:'XR-07', does:'As Devices ▸ Show all locations.' },
   { id:'SR-SYM-10', en:'Go to related', vi:'Tới phần liên quan', icon:'go-to-related', size:'S', step:'U3.8', does:'Coil ↔ contacts.' } ]} ]},
 { id:'texttools', en:'Text Tools', vi:'Công cụ chữ', caption:'Text', kinds:['text','label'], groups:[
  { id:'text', en:'Text', vi:'Chữ', items:[
   { id:'SR-TXT-01', en:'Edit text', vi:'Sửa chữ', icon:'edit-text', size:'L', key:'F2', step:'U3.6', spec:'TX-01', does:'Edit in place.' },
   { id:'SR-TXT-02', en:'Height', vi:'Cỡ chữ', icon:'text-height', size:'C', value:'2.5 mm ▾', step:'U3.6', spec:'TX-02', does:'1.8 / 2.5 / 3.5 / 5 / 7 mm or custom.' },
   { id:'SR-TXT-03', en:'Align', vi:'Căn lề', icon:'text-align', size:'C', value:'Left ▾', step:'U3.6', spec:'TX-02', does:'Left / centre / right.' },
   { id:'SR-TXT-04', en:'Rotate', vi:'Xoay', icon:'rotate', size:'S', key:'Space', step:'U3.6', spec:'TX-03', does:'0 / 90 / 180 / 270°.' },
   { id:'SR-TXT-05', en:'Bold', vi:'Đậm', icon:'format_bold', size:'T', step:'U3.6', spec:'TX-02', does:'Bold text.' },
   { id:'SR-TXT-06', en:'Frame', vi:'Khung', icon:'text-frame', size:'T', step:'U3.6', spec:'TX-02', does:'Frame around the text.' } ]} ]}
],
toolStrip: [], // withdrawn by CR-10 (D-65): every tool is on the ribbon
nav: [
 { id:'SC-NAV-01', en:'Project', vi:'Dự án', step:'U3.7', spec:'PG-05', does:'Pages grouped by kind (Cover, Contents, Schematic, Overview, Graphic) with number, description, ● DRC flag; Tables (Devices, Wires; M6 tables greyed); Reports (M6). No devices (CR-10: they are in Devices). Double-click opens; drag reorders pages (one command); F2 edits the description; tree / list switch; filter. U2.5 keeps the M5 page list (parity) until U3.7.' },
 { id:'SC-NAV-02', en:'Devices', vi:'Thiết bị', step:'U3.9', spec:'PN-02, PN-03, PN-05, MD-02', does:'The device tree (renamed from Design by CR-10): device ▸ pieces (coil, contacts, poles, I/O channels, pins); a dot per device (every piece drawn / some / none); a free piece is italic, dragged onto a page or clicked into hand; filter chips All · Not fully placed · Open pins · This page · No real part, and Signals (the derived nets) instead of a sub-tab. Devices grouped by category or location ▸ parent; status ✓ placed and connected · ⚠ open pins · ○ not placed (status icons come with SY-21 in U3.2); expand = symbols (page · zone) and pins; drag a device onto a page to place it (SY-18, U3.2). Signals = derived nets with names; click highlights the net.' },
 { id:'SC-NAV-03', en:'Parts (withdrawn, CR-10)', vi:'Linh kiện', step:'—', spec:'DL-10', does:'Withdrawn: the Part selection dialog DL-10 replaces it. Was: Library by category, search (id, MPN, maker, description), "compatible only" filter; hover shows a large symbol preview; drag onto a page = new device + placement (one undo step); double-click = New device with this part.' },
 { id:'SC-NAV-04', en:'Filters and grouping', vi:'Bộ lọc và nhóm', step:'U3.9', spec:'PN-06', does:'Filters: not placed, open pins, this page; grouping: category / location / none; remembered per project.' },
 { id:'SC-NAV-05', en:'Symbols (withdrawn, CR-10)', vi:'Ký hiệu', step:'—', spec:'DL-09', does:'Withdrawn: the Symbol selection dialog DL-09 replaces it. Was: Every library symbol with thumbnail, localized name, search, category, favourites and recent; a click takes it in hand as a new device of its template part (value in the Tool tab); drag onto a page places it. Reworked in S2b.' }
],
props: [
 { id:'SC-PROP-01', en:'Page (nothing selected)', vi:'Trang (không chọn gì)', step:'U3.7', icon:'page', t:'Page 2 · Lights', s:'Schematic page · A3 landscape',
   secs:[['Page',[['Number','2'],['Description','Lights'],['Kind','Schematic ▾'],['Plot frame','A3 landscape ▾'],['Grid','2.5 mm ▾']]],['Title block',[['Drawn by','(designer)'],['Checked by',''],['Revision','B'],['Date','2026-10-23']]]] },
 { id:'SC-PROP-02', en:'Symbol / device', vi:'Ký hiệu / thiết bị', step:'U3.2', icon:'device-properties', t:'K1 · coil', s:'Device K1 · relay-5p-iso280',
   secs:[['Device',[['Tag','K1'],['Description','Headlamp relay'],['Part','relay-5p-iso280 …'],['Value','—'],['Location','+engine_bay ▾'],['Parent','A1']]],['Symbol',[['Variant','coil ▾'],['Rotation','0° ▾'],['Mirrored','no'],['Pins shown','85, 86'],['Second text','none ▾']]],['Placement',[['Page · zone','2 · 3C'],['Position','220.0, 140.0 mm']]]] },
 { id:'SC-PROP-03', en:'Wire', vi:'Dây', step:'U3.4', icon:'wire', t:'Wire 14', s:'K1.X1.87 → E1.X1.1 · 1.5 RD/YE',
   secs:[['Identity',[['Number','14'],['Signal name','HEADLAMP_LH'],['Number lock','off']]],['Physical',[['CSA','1.5 mm² ▾'],['Colour','RD/YE ▾'],['Wire type','FLRY-B 1.5 ▾'],['Twist group','—'],['Shield group','—']]],['Ends',[['From','K1.X1.87 ↗'],['To','E1.X1.1 ↗']]],['Drawing',[['Routing','Auto ▾'],['Segments','2']]],['Harness',[['Harness','W1 (M7)'],['Length','— (M7)']]]] },
 { id:'SC-PROP-04', en:'Splice', vi:'Mối nối', step:'U3.4', icon:'splice', t:'SP1', s:'Splice · 3 wires',
   secs:[['Device',[['Tag','SP1'],['Location','+engine_bay ▾']]],['Wires',[['In','5 · 1.5 RD'],['Out','14 · 1.5 RD/YE'],['Out','15 · 1.5 RD']]]] },
 { id:'SC-PROP-05', en:'Off-sheet end', vi:'Đầu sang trang', step:'U3.4', icon:'off-sheet', t:'Off-sheet · wire 9', s:'→ page 3 · 2B',
   secs:[['Off-sheet',[['Wire','9'],['Other end','page 3 · 2B · S1.X1.2 ↗'],['Direction','Right ▾']]]] },
 { id:'SC-PROP-06', en:'Signal label', vi:'Nhãn tín hiệu', step:'U3.6', icon:'signal-label', t:'Label HEADLAMP_LH', s:'on wire 14',
   secs:[['Label',[['Signal','HEADLAMP_LH'],['Height','2.5 mm'],['Rotation','0°'],['Net','N12 (read-only)']]]] },
 { id:'SC-PROP-07', en:'Text', vi:'Chữ', step:'U3.6', icon:'text', t:'Text', s:'Note',
   secs:[['Text',[['Text','Headlamp circuit'],['Height','3.5 mm ▾'],['Align','Left ▾'],['Rotation','0° ▾'],['Bold','off'],['Frame','off']]]] },
 { id:'SC-PROP-08', en:'Graphic', vi:'Hình vẽ', step:'U3.6', icon:'graphic', t:'Rectangle', s:'Sheet graphic',
   secs:[['Shape',[['Kind','Rectangle'],['Line width','0.25 mm ▾'],['Dash','Dash-dot ▾'],['Fill','None ▾'],['Locked','no']]]] },
 { id:'SC-PROP-09', en:'Several items', vi:'Nhiều đối tượng', step:'U3.3', icon:'several-items', t:'3 symbols, 2 wires', s:'Mixed selection',
   secs:[['Symbols (3)',[['Rotation','(varies)'],['Location','+engine_bay ▾']]],['Wires (2)',[['CSA','1.5 mm² ▾'],['Colour','(varies)']]]] }
],
tools: [
 { id:'SC-TOOL-01', en:'Wire tool', vi:'Công cụ dây', step:'U3.4', icon:'wire', t:'Wire tool', s:'Pick end pin',
   secs:[['Tool options',[['CSA','1.5 mm² ▾'],['Colour','RD ▾'],['Number','auto (15)'],['Wire type','FLRY-B ▾'],['First bend','horizontal ▾'],['Second wire on a pin','ask ▾'],['Continuous','on']]],['Keys',[['Space','flip first bend'],['Backspace','remove via point'],['O','off-sheet end'],['L','pick pin from list'],['Esc','cancel wire, then leave tool']]]] },
 { id:'SC-TOOL-02', en:'Place device', vi:'Đặt thiết bị', step:'U3.2', icon:'place-device', t:'Place device', s:'K2 · relay-5p-iso280',
   secs:[['Tool options',[['Device','K2 (new) ▾'],['Variant','coil ▾'],['Rotation','0° ▾'],['Repeat placement','on'],['Then place','remaining symbols']]],['Keys',[['Space / R','rotate'],['M','mirror'],['Tab','next variant'],['Esc','cancel']]]] },
 { id:'SC-TOOL-03', en:'Text and graphic tools', vi:'Công cụ chữ và hình', step:'U3.6', icon:'text', t:'Text tool', s:'Click to place',
   secs:[['Tool options',[['Height','2.5 mm ▾'],['Align','Left ▾'],['Line width','0.25 mm ▾'],['Dash','Solid ▾'],['Fill','None ▾']]]] },
 { id:'SC-TOOL-04', en:'Place symbol', vi:'Đặt ký hiệu', step:'S2b', icon:'symbol', t:'Place symbol', s:'F3 · Fuse',
   secs:[['Tool options',[['Device','(new) F3 ▾'],['Part','(generic) Fuse ▾'],['Value','20 ▾ A'],['Rotation','0° ▾'],['Then place remaining symbols','on']]],['Keys',[['V','edit the value'],['Space / R','rotate'],['M','mirror'],['Tab','next role'],['Esc','back, then leave']]]] }
],
ctx: [
 { id:'SC-CTX-01', en:'Empty canvas', vi:'Vùng trống', step:'U2.5', entries:['Repeat <last command>','SR-HOME-01','SR-INS-01','SR-INS-02','SR-INS-10','SR-VIEW-01','SR-PAGE-08'] },
 { id:'SC-CTX-02', en:'Symbol', vi:'Ký hiệu', step:'U2.5', entries:['SR-HOME-09','SR-HOME-10','SR-HOME-11','SR-SYM-05','SR-SYM-07','SR-SYM-04','SR-DEV-05','SR-DEV-07','SR-DEV-06','SR-HOME-03','SR-DEV-01','Delete symbol (Del)','Delete device (Shift+Del)'] },
 { id:'SC-CTX-03', en:'Wire', vi:'Dây', step:'U2.5', entries:['SR-WIRE-10','SR-WT-07','SR-WIRE-07','SR-WIRE-11','SR-WIRE-14','SR-WT-09','SR-WIRE-13','SR-HOME-15','Wire properties… (DL-03)','Delete wire (Del)'] },
 { id:'SC-CTX-04', en:'Wire segment', vi:'Đoạn dây', step:'U3.4', entries:['SR-WIRE-08','SR-WIRE-09','Remove bend','SR-WIRE-07'] },
 { id:'SC-CTX-05', en:'Off-sheet end', vi:'Đầu sang trang', step:'U3.8', entries:['SR-WT-09','Change target pin…','Delete'] },
 { id:'SC-CTX-06', en:'Label / text', vi:'Nhãn / chữ', step:'U3.6', entries:['SR-TXT-01','SR-TXT-02','SR-TXT-04','Properties…','Delete'] },
 { id:'SC-CTX-07', en:'Several items', vi:'Nhiều đối tượng', step:'U3.5', entries:['SR-HOME-09','SR-HOME-10','SR-HOME-11','SR-HOME-12','SR-HOME-03','SR-HOME-07','Properties…','Delete'] },
 { id:'SC-CTX-08', en:'Page (Project tab)', vi:'Trang (tab Dự án)', step:'U3.7', entries:['Open','New page after…','SR-PAGE-02','SR-PAGE-04','SR-PAGE-08','SR-PAGE-03'] },
 { id:'SC-CTX-09', en:'Device (Design tab)', vi:'Thiết bị (tab Thiết kế)', step:'U3.9', entries:['Place','SR-DEV-05','Select on page','SR-DEV-04','SR-DEV-01','Delete device'] },
 { id:'SC-CTX-10', en:'Part (Parts tab)', vi:'Linh kiện (tab Linh kiện)', step:'U3.2', entries:['Place as new device','New device with this part…','Add to favourites','Edit part (S4)','Show in Library Manager (S3)'] },
 { id:'SC-CTX-11', en:'Symbol (Symbols tab)', vi:'Ký hiệu (tab Ký hiệu)', step:'S2b', entries:['Place','Add to favourites','Parts using this symbol… (S3)','Edit symbol (S5)','Duplicate to My library (S5)'] },
 { id:'SC-CTX-12', en:'Row (Library Manager)', vi:'Dòng (Quản lý thư viện)', step:'S3', entries:['Place','New device with this part…','Edit / View','Duplicate…','Copy to library…','Add to favourites','Show file','Delete'] }
],
status: [
 { id:'SC-STAT-01', en:'Page and paper', vi:'Trang và khổ giấy', example:'Page 2/5 · A3', step:'U2.5', does:'Click = Go to page (U3.7).' },
 { id:'SC-STAT-02', en:'Snap target', vi:'Điểm bắt', example:'⌖ pin K1.X1.30', step:'U3.1', does:'Kind and name of the snap under the cursor (CV-05).' },
 { id:'SC-STAT-03', en:'Drag delta', vi:'Độ dời', example:'ΔX 20.0 ΔY 0.0', step:'U3.3', does:'During a drag (CV-07).' },
 { id:'SC-STAT-04', en:'Segment length', vi:'Chiều dài đoạn', example:'L 35.0 mm', step:'U3.4', does:'While drawing a wire.' }
],
docs: [
 { id:'SC-DOC-01', en:'Schematic page', vi:'Trang sơ đồ', icon:'page', step:'U2.5', does:'Canvas document (sheet view). Tab title "2 · Lights".' },
 { id:'SC-DOC-02', en:'Devices table', vi:'Bảng thiết bị', icon:'devices-table', step:'U2.5', does:'Grid (M5-T5); no tool strip.' },
 { id:'SC-DOC-03', en:'Wires table', vi:'Bảng dây', icon:'wires-table', step:'U2.5', does:'Grid; editable with fill and paste from S8 (RP-06).' },
 { id:'SC-DOC-04', en:'BOM table', vi:'Bảng vật tư', icon:'bom', step:'S8', does:'Read-only grid of the bill of materials (RP-04).' },
 { id:'SC-DOC-05', en:'Library Manager', vi:'Quản lý thư viện', icon:'library', step:'S3', does:'Library module document, every workspace (LB-04).' },
 { id:'SC-DOC-06', en:'Part editor', vi:'Trình sửa linh kiện', icon:'edit-part', step:'S4', does:'Library module document, one tab per part (PE-01).' },
 { id:'SC-DOC-07', en:'Symbol editor', vi:'Trình sửa ký hiệu', icon:'symbol', step:'S5', does:'Library module document, one tab per symbol (SD-01).' }
]
};
