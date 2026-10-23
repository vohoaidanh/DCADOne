/* dcad UI specification — Harness workspace catalogue (single source for harness.html, formboard.html and
   the generated tables of harness.md; run `node docs/ui/tools/gen-md.mjs` after editing).
   item: { id, en, vi, icon, size L|S|C|T, key?, value?, step, does, spec? } — see assets/spec.js.
   The `step` field is authoritative for every item (PLAN.md U4 rows name the main items only). */
window.HARNESS = {
ribbon: [
 { id:'home', en:'Home', vi:'Trang chủ', groups:[
  { id:'clip', en:'Clipboard', vi:'Bộ nhớ tạm', items:[
   { id:'HR-HOME-01', en:'Paste', vi:'Dán', icon:'content_paste', size:'L', key:'Ctrl+V', step:'U4.3', does:'Paste copied nodes, segments and fixings (topology).' },
   { id:'HR-HOME-02', en:'Copy', vi:'Sao chép', icon:'content_copy', size:'S', key:'Ctrl+C', step:'U4.3', does:'Copy nodes, segments, fixings.' },
   { id:'HR-HOME-03', en:'Delete', vi:'Xoá', icon:'delete', size:'S', key:'Del', step:'U4.3', does:'Delete a segment; the two neighbours join when the node between them holds nothing else.' } ]},
  { id:'select', en:'Select', vi:'Chọn', items:[
   { id:'HR-HOME-04', en:'Select', vi:'Chọn', icon:'arrow_selector_tool', size:'L', key:'Esc', step:'U4.1', does:'Click, window selection, drag nodes (U4.3).' },
   { id:'HR-HOME-05', en:'Select route', vi:'Chọn đường đi', icon:'route', size:'S', step:'U4.4', does:'Select every segment the selected wires / connector run through.' },
   { id:'HR-HOME-12', en:'Select branch', vi:'Chọn nhánh', icon:'account_tree', size:'S', step:'U4.3', does:'Select a whole branch from this node out to its connectors.' } ]},
  { id:'harness', en:'Harness', vi:'Bộ dây', items:[
   { id:'HR-HOME-06', en:'New harness', vi:'Bộ dây mới', icon:'add_circle', size:'L', key:'HN', step:'U4.2', does:'Tag (suggested W3), name, part number, variant.' },
   { id:'HR-HOME-07', en:'Active harness', vi:'Bộ dây đang làm', icon:'cable', size:'C', value:'W1 · Front ▾', step:'U4.2', does:'Same as the title-bar selector (HC-NAV-01); Ctrl+Shift+H.' },
   { id:'HR-HOME-08', en:'Harness properties', vi:'Thuộc tính bộ dây', icon:'tune', size:'S', step:'U4.2', does:'Tag, name, part number, variant, status.' } ]},
  { id:'snap', en:'Snap', vi:'Bắt điểm', items:[
   { id:'HR-HOME-09', en:'Grid snap', vi:'Bắt lưới', icon:'grid_on', size:'T', key:'F7', step:'U4.3', does:'Grid snap on topology / formboard.' },
   { id:'HR-HOME-10', en:'Object snap', vi:'Bắt đối tượng', icon:'my_location', size:'T', key:'F3', step:'U4.3', does:'Snap to nodes, segments, ends.' },
   { id:'HR-HOME-11', en:'Grid', vi:'Lưới', icon:'tag', size:'C', value:'10 mm ▾', step:'U4.3', does:'Topology grid 5 / 10 / 20 mm.' } ]} ]},
 { id:'workflow', en:'Workflow', vi:'Quy trình', groups:[
  { id:'setup', en:'Set up', vi:'Thiết lập', items:[
   { id:'HR-WF-01', en:'Harness wizard', vi:'Trình tạo bộ dây', icon:'auto_awesome', size:'L', step:'U4.2', spec:'M7-T9', does:'Step 1 — propose harnesses from locations, create harnesses + rules in one undo step.' },
   { id:'HR-WF-02', en:'Assignment', vi:'Phân bổ', icon:'assignment', size:'L', step:'U4.2', spec:'M7-T9', does:'Step 2 — open the Assignment grid.' } ]},
  { id:'connect', en:'Connect', vi:'Kết nối', items:[
   { id:'HR-WF-03', en:'Fix cross-harness', vi:'Xử lý dây hai bộ', icon:'call_split', size:'L', step:'U4.2', spec:'M7-T2', does:'Step 3 — inline-connector wizard for HARN002.' },
   { id:'HR-WF-04', en:'Auto-fill parts', vi:'Tự điền linh kiện', icon:'auto_fix_high', size:'L', step:'U4.5', spec:'M7-T14', does:'Step 4 — fill housings / terminals / seals with exactly one valid option.' } ]},
  { id:'topology', en:'Topology', vi:'Topology', items:[
   { id:'HR-WF-05', en:'Draft topology', vi:'Topology nháp', icon:'hub', size:'L', step:'U4.3', spec:'M7-T11', does:'Step 5 — trunk + one branch per connector.' },
   { id:'HR-WF-06', en:'Route wires', vi:'Đi đường dây', icon:'route', size:'L', step:'U4.4', spec:'M7-T4', does:'Step 6 — shortest paths; unrouted wires reported.' } ]},
  { id:'finish', en:'Finish', vi:'Hoàn thiện', items:[
   { id:'HR-WF-07', en:'Protections', vi:'Bảo vệ', icon:'healing', size:'L', step:'U4.6', does:'Step 7 — suggest tape / conduit by bundle Ø.' },
   { id:'HR-WF-08', en:'Check', vi:'Kiểm tra', icon:'fact_check', size:'L', key:'F9', step:'U4.7', spec:'M7-T6', does:'Step 8 — harness DRC.' },
   { id:'HR-WF-09', en:'Formboard', vi:'Bàn gá', icon:'dashboard', size:'L', step:'U4.8', spec:'M7-T8', does:'Step 9 — create / update the formboard drawing.' },
   { id:'HR-WF-10', en:'Outputs', vi:'Xuất tài liệu', icon:'upload', size:'L', step:'U4.9', does:'Step 10 — export shop documents (release itself is M6-T6).' } ]} ]},
 { id:'topology', en:'Topology', vi:'Topology', groups:[
  { id:'draw', en:'Draw', vi:'Vẽ', items:[
   { id:'HR-TOPO-01', en:'Segment', vi:'Đoạn bó', icon:'timeline', size:'L', key:'SG', step:'U4.3', spec:'M7-T3', does:'Click a node / point, click the next point, type the length (mm).' },
   { id:'HR-TOPO-02', en:'Branch', vi:'Rẽ nhánh', icon:'call_split', size:'S', key:'BR', step:'U4.3', does:'Click a segment = split it and create a branch node (CMD-SPLITSEG).' },
   { id:'HR-TOPO-03', en:'Node', vi:'Node', icon:'radio_button_unchecked', size:'S', key:'N', step:'U4.3', does:'Free node.' },
   { id:'HR-TOPO-04', en:'Join nodes', vi:'Gộp node', icon:'merge', size:'S', key:'J', step:'U4.3', does:'Merge two nodes (CMD-SPLITSEG / JoinNodes).' } ]},
  { id:'place', en:'Place', vi:'Đặt', items:[
   { id:'HR-TOPO-05', en:'Connector', vi:'Đầu nối', icon:'settings_input_component', size:'L', key:'X', step:'U4.3', does:'Attach an unplaced connector to an end node (HarnessConnector.NodeId).' },
   { id:'HR-TOPO-06', en:'Splice node', vi:'Node mối nối', icon:'fiber_manual_record', size:'S', key:'SP', step:'U4.3', does:'Splice node on a segment at a position in mm.' },
   { id:'HR-TOPO-07', en:'Fixing', vi:'Kẹp', icon:'push_pin', size:'S', key:'CL', step:'U4.3', does:'Clip / grommet node (part chosen in U4.6).' },
   { id:'HR-TOPO-08', en:'Ground eyelet', vi:'Vòng mass', icon:'vertical_align_bottom', size:'S', step:'U4.3', does:'Ground node.' },
   { id:'HR-TOPO-09', en:'Label', vi:'Nhãn', icon:'label', size:'S', step:'U4.3', does:'Harness label position.' } ]},
  { id:'length', en:'Length', vi:'Chiều dài', items:[
   { id:'HR-TOPO-10', en:'Set length', vi:'Đặt chiều dài', icon:'straighten', size:'L', key:'LEN', step:'U4.3', does:'Real length of the segment, independent of the drawing.' },
   { id:'HR-TOPO-11', en:'Scale to length', vi:'Theo tỉ lệ thật', icon:'aspect_ratio', size:'S', step:'U4.3', spec:'M7-T11', does:'Move nodes so drawing = 1:1 (CMD-ROUTEVIA MoveNodes).' },
   { id:'HR-TOPO-12', en:'Tolerance', vi:'Dung sai', icon:'add', size:'S', step:'U4.3', does:'± mm for the selected segments.' } ]},
  { id:'layout', en:'Layout', vi:'Bố trí', items:[
   { id:'HR-TOPO-16', en:'Straighten', vi:'Nắn thẳng', icon:'horizontal_rule', size:'S', step:'U4.3', does:'Align the nodes of a branch.' },
   { id:'HR-TOPO-17', en:'Rotate branch', vi:'Xoay nhánh', icon:'rotate_90_degrees_cw', size:'S', step:'U4.3', does:'Rotate a branch around its root node.' } ]},
  { id:'edit', en:'Edit harness', vi:'Sửa bộ dây', items:[
   { id:'HR-TOPO-13', en:'Split harness', vi:'Tách bộ dây', icon:'content_cut', size:'S', step:'U4.10', spec:'M7-T13', does:'Region → W1a / W1b with proposed inline connector.' },
   { id:'HR-TOPO-14', en:'Merge harnesses', vi:'Gộp bộ dây', icon:'join_full', size:'S', step:'U4.10', spec:'M7-T13', does:'Remove the inline connector, re-join wires.' },
   { id:'HR-TOPO-15', en:'Inline connector', vi:'Đầu nối trung gian', icon:'compare_arrows', size:'S', step:'U4.10', spec:'M7-T2', does:'Insert an inline connector into a segment.' } ]} ]},
 { id:'components', en:'Components', vi:'Linh kiện', groups:[
  { id:'connector', en:'Connector', vi:'Đầu nối', items:[
   { id:'HR-COMP-01', en:'Housing', vi:'Vỏ giắc', icon:'developer_board', size:'L', step:'U4.5', does:'Housing for the connector; suggested from the port mating parts (CMD-CAVITY SetHousing).' },
   { id:'HR-COMP-02', en:'Terminals', vi:'Đầu cos', icon:'electrical_services', size:'S', step:'U4.5', does:'Terminal by CSA and compatibility.' },
   { id:'HR-COMP-03', en:'Seals', vi:'Gioăng', icon:'water_drop', size:'S', step:'U4.5', does:'Seal by wire outer diameter; plugs for empty cavities (CORE-C5).' },
   { id:'HR-COMP-04', en:'Auto-fill', vi:'Tự điền', icon:'auto_fix_high', size:'L', step:'U4.5', spec:'M7-T14', does:'Fill every cavity with exactly one valid option; others listed.' } ]},
  { id:'protection', en:'Protection', vi:'Bảo vệ', items:[
   { id:'HR-COMP-05', en:'Add protection', vi:'Thêm lớp bảo vệ', icon:'healing', size:'L', key:'PR', step:'U4.6', does:'Tape / conduit / sleeve on the selected segments; size from bundle Ø (CMD-PROT).' },
   { id:'HR-COMP-06', en:'Offsets', vi:'Khoảng lùi', icon:'straighten', size:'S', step:'U4.6', does:'Start / end offsets from the nodes.' },
   { id:'HR-COMP-07', en:'Coverage', vi:'Độ phủ', icon:'percent', size:'C', value:'50 % ▾', step:'U4.6', does:'Tape overlap.' } ]},
  { id:'fixings', en:'Fixings', vi:'Kẹp giữ', items:[
   { id:'HR-COMP-08', en:'Clip part', vi:'Mã kẹp', icon:'push_pin', size:'S', step:'U4.6', does:'Part of the clip node.' },
   { id:'HR-COMP-09', en:'Grommet part', vi:'Mã grommet', icon:'donut_large', size:'S', step:'U4.6', does:'Part of the grommet node.' } ]} ]},
 { id:'wires', en:'Wires', vi:'Dây', groups:[
  { id:'routing', en:'Routing', vi:'Định tuyến', items:[
   { id:'HR-WIRES-01', en:'Route all', vi:'Đi đường tất cả', icon:'route', size:'L', step:'U4.4', does:'Shortest path for every wire without a forced route.' },
   { id:'HR-WIRES-02', en:'Route via', vi:'Ép đường qua', icon:'alt_route', size:'L', key:'RV', step:'U4.4', does:'Select a wire, click the segments it must pass (CMD-ROUTEVIA).' },
   { id:'HR-WIRES-03', en:'Clear forced route', vi:'Bỏ ép đường', icon:'backspace', size:'S', step:'U4.4', does:'Clear RouteViaSegments.' },
   { id:'HR-WIRES-04', en:'Show route', vi:'Xem đường đi', icon:'visibility', size:'S', step:'U4.4', does:'Highlight the segments of the selected wire.' } ]},
  { id:'lengths', en:'Lengths', vi:'Chiều dài', items:[
   { id:'HR-WIRES-05', en:'End allowance', vi:'Phần chừa đầu', icon:'add', size:'C', value:'+30 mm ▾', step:'U4.4', does:'Project default (ProjectSettings.DefaultWireEndAllowanceMm).' },
   { id:'HR-WIRES-06', en:'Rounding', vi:'Làm tròn', icon:'rounded_corner', size:'C', value:'5 mm ▾', step:'U4.4', does:'Round cut lengths up.' },
   { id:'HR-WIRES-07', en:'Length override', vi:'Chiều dài cố định', icon:'edit', size:'S', step:'U4.4', does:'Fixed length for the selected wire.' } ]},
  { id:'wire', en:'Wire', vi:'Dây', items:[
   { id:'HR-WIRES-08', en:'Marker text', vi:'Chữ nhãn dây', icon:'badge', size:'S', step:'U4.4', does:'Text printed on the wire marker.' },
   { id:'HR-WIRES-09', en:'Wire list', vi:'Danh sách dây', icon:'table_view', size:'S', step:'U4.4', does:'Open the Wires table filtered to the active harness.' } ]} ]},
 { id:'formboard', en:'Formboard', vi:'Bàn gá', groups:[
  { id:'create', en:'Create', vi:'Tạo', items:[
   { id:'HR-FB-01', en:'Create formboard', vi:'Tạo bàn gá', icon:'dashboard', size:'L', step:'U4.8', spec:'FB-01', does:'New formboard sheet of the harness: style, paper, tables.' },
   { id:'HR-FB-02', en:'Update', vi:'Cập nhật', icon:'sync', size:'S', step:'U4.8', does:'Re-place new connectors / tables; user positions kept.' } ]},
  { id:'tables', en:'Tables', vi:'Bảng', items:[
   { id:'HR-FB-03', en:'Connector tables', vi:'Bảng đầu nối', icon:'table_chart', size:'T', step:'U4.8', spec:'FB-02', does:'Show / hide the wiring table of every connector.' },
   { id:'HR-FB-04', en:'Table template', vi:'Mẫu bảng', icon:'view_column', size:'C', value:'Standard ▾', step:'U4.8', spec:'FB-02', does:'Compact / Standard / Full / project templates.' },
   { id:'HR-FB-05', en:'Reset table positions', vi:'Đặt lại vị trí bảng', icon:'restart_alt', size:'S', step:'U4.8', spec:'FB-03', does:'Automatic placement again.' } ]},
  { id:'annotate', en:'Annotate', vi:'Chú thích', items:[
   { id:'HR-FB-06', en:'Segment labels', vi:'Nhãn đoạn', icon:'straighten', size:'C', value:'Length + Ø ▾', step:'U4.8', spec:'FB-06', does:'Main and secondary segment labels.' },
   { id:'HR-FB-07', en:'Splice markers', vi:'Dấu mối nối', icon:'close', size:'C', value:'× + tag ▾', step:'U4.8', spec:'FB-06', does:'× or dot, with tag and distance.' },
   { id:'HR-FB-08', en:'Bend radius', vi:'Bán kính gập', icon:'rounded_corner', size:'C', value:'8 mm ▾', step:'U4.8', spec:'FB-06', does:'Rounded bends of bundles.' },
   { id:'HR-FB-09', en:'Dimension', vi:'Kích thước', icon:'straighten', size:'S', key:'DIM', step:'U4.8', spec:'FB-07', does:'Dimension between two nodes with tolerance.' },
   { id:'HR-FB-10', en:'Board fixture', vi:'Cọc bàn gá', icon:'push_pin', size:'S', step:'U4.8', spec:'FB-09', does:'Nail / fork node (NodeKind.Fixture).' },
   { id:'HR-FB-11', en:'BOM balloons', vi:'Số BOM', icon:'looks_one', size:'T', step:'U4.8', spec:'FB-10', does:'Item numbers on the drawing.' } ]},
  { id:'style', en:'Style', vi:'Kiểu', items:[
   { id:'HR-FB-12', en:'Formboard style', vi:'Kiểu bàn gá', icon:'aspect_ratio', size:'C', value:'Annotated ▾', step:'U4.8', spec:'FB-07', does:'Annotated (not to scale) / Dimensioned 1:1.' },
   { id:'HR-FB-13', en:'Display profile', vi:'Hồ sơ hiển thị', icon:'palette', size:'C', value:'Screen ▾', step:'U4.8', spec:'FB-08', does:'Screen / Print colour / Print B&W / Formboard 1:1.' } ]},
  { id:'print', en:'Print', vi:'In', items:[
   { id:'HR-FB-14', en:'Paper', vi:'Khổ giấy', icon:'description', size:'C', value:'A0 ▾', step:'U4.8', does:'Paper of the formboard sheet.' },
   { id:'HR-FB-15', en:'Tiled 1:1', vi:'Chia tờ 1:1', icon:'grid_view', size:'S', step:'U4.8', spec:'FB-12', does:'A3 / A4 tiles with overlap and registration marks.' },
   { id:'HR-FB-16', en:'Export SVG', vi:'Xuất SVG', icon:'image', size:'S', step:'U4.8', spec:'FB-11', does:'Vector export of the drawing.' },
   { id:'HR-FB-17', en:'Export PDF', vi:'Xuất PDF', icon:'picture_as_pdf', size:'S', step:'U4.8', spec:'FB-11', does:'Through the PDF plugin (M6).' } ]} ]},
 { id:'outputs', en:'Outputs', vi:'Tài liệu', groups:[
  { id:'shop', en:'Shop documents', vi:'Tài liệu xưởng', items:[
   { id:'HR-OUT-01', en:'Cut list', vi:'Bảng cắt dây', icon:'content_cut', size:'L', step:'U4.9', spec:'M7b-T5', does:'Sorted by wire type → CSA → colour; strip lengths; CSV for machines.' },
   { id:'HR-OUT-02', en:'Splice sheet', vi:'Bảng mối nối', icon:'fiber_manual_record', size:'S', step:'U4.9', spec:'M7b-T5', does:'Splices, wires, distance to nearest connector.' },
   { id:'HR-OUT-03', en:'Test table', vi:'Bảng thông mạch', icon:'fact_check', size:'S', step:'U4.9', spec:'M7b-T5', does:'Continuity per net.' },
   { id:'HR-OUT-04', en:'Wire markers', vi:'Nhãn dây', icon:'badge', size:'S', step:'U4.9', spec:'M7b-T5', does:'CSV / PDF for label printers.' } ]},
  { id:'reports', en:'Reports', vi:'Báo cáo', items:[
   { id:'HR-OUT-05', en:'Connector charts', vi:'Bảng đầu nối', icon:'table_chart', size:'S', step:'U4.9', spec:'M7b-T2', does:'One chart page per connector (Full template, face view).' },
   { id:'HR-OUT-06', en:'Harness BOM', vi:'Vật tư bộ dây', icon:'inventory_2', size:'S', step:'U4.9', spec:'M7-T7', does:'Housings, terminals, seals, wire metres, protections.' } ]},
  { id:'export', en:'Export', vi:'Xuất', items:[
   { id:'HR-OUT-07', en:'Export all', vi:'Xuất tất cả', icon:'upload', size:'L', step:'U4.9', does:'Every shop document of the harness into one folder.' },
   { id:'HR-OUT-08', en:'Print language', vi:'Ngôn ngữ in', icon:'translate', size:'C', value:'Tiếng Việt ▾', step:'U4.9', does:'Independent of the UI language (PrintSettings.Language).' },
   { id:'HR-OUT-09', en:'KBL', vi:'KBL', icon:'swap_horiz', size:'S', step:'M11', does:'KBL 2.4 export.' } ]} ]},
 { id:'check', en:'Check', vi:'Kiểm tra', groups:[
  { id:'drc', en:'DRC', vi:'DRC', items:[
   { id:'HR-CHECK-01', en:'Run DRC', vi:'Chạy DRC', icon:'fact_check', size:'L', key:'F9', step:'U4.7', does:'All rules incl. HARN001–004, PHYS001–002.' },
   { id:'HR-CHECK-02', en:'Harness rules only', vi:'Chỉ luật bộ dây', icon:'rule', size:'S', step:'U4.7', does:'HARN* and PHYS* only.' } ]},
  { id:'find', en:'Find problems', vi:'Tìm vấn đề', items:[
   { id:'HR-CHECK-03', en:'Unplaced connectors', vi:'Đầu nối chưa đặt', icon:'help_center', size:'S', step:'U4.7', does:'HARN004.' },
   { id:'HR-CHECK-04', en:'Unrouted wires', vi:'Dây chưa đi đường', icon:'route', size:'S', step:'U4.7', does:'Wires without a path.' },
   { id:'HR-CHECK-05', en:'Missing terminals', vi:'Thiếu đầu cos', icon:'electrical_services', size:'S', step:'U4.7', does:'PHYS001.' },
   { id:'HR-CHECK-06', en:'Cross-harness wires', vi:'Dây hai bộ', icon:'call_split', size:'S', step:'U4.7', does:'HARN002.' } ]} ]},
 { id:'view', en:'View', vi:'Xem', groups:[
  { id:'zoom', en:'Zoom', vi:'Thu phóng', items:[
   { id:'HR-VIEW-01', en:'Fit content', vi:'Vừa nội dung', icon:'zoom_out_map', size:'L', key:'Ctrl+8', step:'U4.1', does:'All content in view.' },
   { id:'HR-VIEW-02', en:'Zoom selection', vi:'Vừa vùng chọn', icon:'center_focus_strong', size:'S', key:'Ctrl+7', step:'U4.1', does:'Selection in view.' },
   { id:'HR-VIEW-03', en:'100 %', vi:'100 %', icon:'looks_one', size:'S', key:'Ctrl+0', step:'U4.1', does:'Real size.' } ]},
  { id:'show', en:'Show', vi:'Hiển thị', items:[
   { id:'HR-VIEW-04', en:'Lengths', vi:'Chiều dài', icon:'straighten', size:'T', step:'U4.3', does:'Segment lengths.' },
   { id:'HR-VIEW-05', en:'Bundle Ø', vi:'Ø bó', icon:'radio_button_unchecked', size:'T', step:'U4.4', does:'Ø and wire count per segment.' },
   { id:'HR-VIEW-06', en:'Protections', vi:'Lớp bảo vệ', icon:'healing', size:'T', step:'U4.6', does:'Draw protections.' },
   { id:'HR-VIEW-07', en:'Node names', vi:'Tên node', icon:'label', size:'T', step:'U4.3', does:'Node names.' } ]},
  { id:'colour', en:'Colour by', vi:'Tô màu theo', items:[
   { id:'HR-VIEW-08', en:'Harness', vi:'Bộ dây', icon:'palette', size:'T', step:'U4.10', spec:'HC-VIEW-01', does:'One colour per harness; also on schematic pages.' },
   { id:'HR-VIEW-09', en:'Bundle Ø', vi:'Ø bó', icon:'line_weight', size:'T', step:'U4.4', does:'Line weight by real Ø.' },
   { id:'HR-VIEW-10', en:'Wire count', vi:'Số dây', icon:'format_list_numbered', size:'T', step:'U4.4', does:'Colour scale by wire count.' } ]},
  { id:'compare', en:'Compare', vi:'So sánh', items:[
   { id:'HR-VIEW-11', en:'Split with schematic', vi:'Chia với sơ đồ', icon:'vertical_split', size:'S', step:'U4.10', spec:'HC-VIEW-02', does:'Topology and the schematic page of the selection side by side.' } ]} ]}
],
ctxTabs: [
 { id:'segtools', en:'Segment Tools', vi:'Công cụ đoạn', caption:'Segment', kinds:['segment'], groups:[
  { id:'segment', en:'Segment', vi:'Đoạn', items:[
   { id:'HR-SEG-01', en:'Length', vi:'Chiều dài', icon:'straighten', size:'C', value:'420 mm', step:'U4.3', does:'Real length.' },
   { id:'HR-SEG-02', en:'Tolerance', vi:'Dung sai', icon:'add', size:'C', value:'±10 mm', step:'U4.3', does:'Segment tolerance.' },
   { id:'HR-SEG-03', en:'Split here', vi:'Chia tại đây', icon:'call_split', size:'S', step:'U4.3', does:'Split at the clicked point.' } ]},
  { id:'protection', en:'Protection', vi:'Bảo vệ', items:[
   { id:'HR-SEG-04', en:'Add protection', vi:'Thêm lớp bảo vệ', icon:'healing', size:'L', key:'PR', step:'U4.6', does:'As Components ▸ Add protection.' } ]},
  { id:'wires', en:'Wires', vi:'Dây', items:[
   { id:'HR-SEG-05', en:'Wires in segment', vi:'Dây trong đoạn', icon:'list', size:'S', step:'U4.4', does:'List with CSA / colour in Output.' },
   { id:'HR-SEG-06', en:'Select wires', vi:'Chọn dây', icon:'select_all', size:'S', step:'U4.4', does:'Select every wire through the segment.' } ]} ]},
 { id:'nodetools', en:'Node Tools', vi:'Công cụ node', caption:'Node', kinds:['node'], groups:[
  { id:'node', en:'Node', vi:'Node', items:[
   { id:'HR-NODE-01', en:'Kind', vi:'Loại', icon:'category', size:'C', value:'Branch ▾', step:'U4.3', does:'Branch / Splice / Fixing / Grommet / Ground / Label / Fixture (CMD-NODE).' },
   { id:'HR-NODE-02', en:'Part', vi:'Mã linh kiện', icon:'inventory_2', size:'S', step:'U4.6', does:'Clip / grommet part.' },
   { id:'HR-NODE-03', en:'Rename', vi:'Đổi tên', icon:'edit', size:'S', key:'F2', step:'U4.3', does:'Node name.' },
   { id:'HR-NODE-04', en:'Join', vi:'Gộp', icon:'merge', size:'S', key:'J', step:'U4.3', does:'Join with another node.' },
   { id:'HR-NODE-05', en:'Detach', vi:'Tách', icon:'link_off', size:'S', step:'U4.3', does:'Detach the node from its segments.' } ]} ]},
 { id:'conntools', en:'Connector Tools', vi:'Công cụ đầu nối', caption:'Connector', kinds:['harness-connector'], groups:[
  { id:'connector', en:'Connector', vi:'Đầu nối', items:[
   { id:'HR-CONN-01', en:'Auto-fill', vi:'Tự điền', icon:'auto_fix_high', size:'L', step:'U4.5', does:'Terminals / seals of this connector.' },
   { id:'HR-CONN-02', en:'Housing', vi:'Vỏ giắc', icon:'developer_board', size:'C', value:'housing 3-pos ▾', step:'U4.5', does:'Housing of this connector.' },
   { id:'HR-CONN-03', en:'Open table', vi:'Mở bảng', icon:'table_chart', size:'S', step:'U4.5', does:'Jump to its block in the Connector table.' },
   { id:'HR-CONN-04', en:'Plug empty cavities', vi:'Bịt cavity trống', icon:'block', size:'S', step:'U4.5', does:'Assign plugs to empty cavities (CORE-C5).' } ]},
  { id:'navigate', en:'Navigate', vi:'Điều hướng', items:[
   { id:'HR-CONN-05', en:'Show on schematic', vi:'Xem trên sơ đồ', icon:'schema', size:'S', step:'U4.5', does:'Open the schematic page of the device.' },
   { id:'HR-CONN-06', en:'Detach from node', vi:'Tách khỏi node', icon:'link_off', size:'S', step:'U4.3', does:'Back to Unplaced.' } ]} ]},
 { id:'tabletools', en:'Table Tools', vi:'Công cụ bảng', caption:'Formboard table', kinds:['ext:dcad.harness/fb-table'], groups:[
  { id:'table', en:'Table', vi:'Bảng', items:[
   { id:'HR-TABLE-01', en:'Template', vi:'Mẫu', icon:'view_column', size:'C', value:'Standard ▾', step:'U4.8', does:'Template of this table (overrides the default).' },
   { id:'HR-TABLE-02', en:'Columns', vi:'Cột', icon:'view_week', size:'S', step:'U4.8', does:'Choose columns for this table.' },
   { id:'HR-TABLE-03', en:'Header', vi:'Tiêu đề', icon:'title', size:'T', step:'U4.8', does:'Tag, housing, cavities, view direction.' },
   { id:'HR-TABLE-04', en:'Face view', vi:'Mặt cavity', icon:'grid_view', size:'T', step:'U4.8', does:'Small face view next to the table.' },
   { id:'HR-TABLE-05', en:'Hide empty cavities', vi:'Ẩn cavity trống', icon:'visibility_off', size:'T', step:'U4.8', does:'Hide or show plug rows.' },
   { id:'HR-TABLE-06', en:'Leader line', vi:'Đường dẫn', icon:'north_east', size:'T', step:'U4.8', does:'Leader to the connector when far.' },
   { id:'HR-TABLE-07', en:'Reset position', vi:'Đặt lại vị trí', icon:'restart_alt', size:'S', step:'U4.8', does:'Back to automatic placement.' } ]} ]}
],
toolStrip: {
 'topology': ['HR-HOME-04','HR-TOPO-01','HR-TOPO-02','HR-TOPO-06','HR-TOPO-07','HR-TOPO-05','HR-COMP-05','HR-WIRES-02','-','HR-TOPO-10','HR-TOPO-11','-','HR-VIEW-01'],
 'formboard': ['HR-HOME-04','HR-FB-09','HR-FB-03','HR-FB-10','HR-FB-11','-','HR-VIEW-01']
},
nav: [
 { id:'HC-NAV-01', en:'Project', vi:'Dự án', step:'U4.1', does:'Harnesses W1, W2 ▸ Topology · Formboard · Connector table · BOM / shop docs; Assignment; schematic pages (read-only; double-click switches workspace). Flags ⚠ DRC, 🔒 released. The title-bar "Active harness" selector follows the active document.' },
 { id:'HC-NAV-02', en:'Harness ▸ Objects', vi:'Bộ dây ▸ Đối tượng', step:'U4.1', does:'Folders Unplaced connectors · Unrouted wires (always first) · Connectors (used / total cavities, ✓ / ⚠) · Splices · Nodes · Bundles · Fixings · Protections · Wires · Cables. Drag an unplaced connector onto an end node (U4.3).' },
 { id:'HC-NAV-03', en:'Harness ▸ Changes', vi:'Bộ dây ▸ Thay đổi', step:'U4.10', does:'Schematic changes since the last release that affect this harness: new wires not routed, new connectors not placed, CSA changes that grow a bundle. Baseline from .backup / Git (CORE note H5).' },
 { id:'HC-NAV-04', en:'Parts', vi:'Linh kiện', step:'U4.1', does:'Housings, terminals, seals, clips, grommets, tapes / conduits; "compatible with selection" filter (U4.5).' }
],
props: [
 { id:'HC-PROP-01', en:'Harness (nothing selected)', vi:'Bộ dây (không chọn gì)', step:'U4.1', icon:'cable', t:'Harness W1', s:'Front harness · rev B',
   secs:[['Harness',[['Tag','W1'],['Name','Front harness'],['Part number','(customer P/N)'],['Variant','—'],['Status','in work · rev B']]],['Totals',[['Wire length','14.6 m'],['Segments','8 · 2 220 mm'],['Unrouted','1']]]] },
 { id:'HC-PROP-02', en:'Segment', vi:'Đoạn bó', step:'U4.3', icon:'timeline', t:'Segment S3', s:'SP1 → N2 · 9 wires',
   secs:[['Bundle',[['Wires','9'],['Bundle Ø','7.8 mm'],['Largest wire','1.5 mm²'],['Harnesses','W1']]],['Length',[['Length','420 mm'],['Tolerance','±10 mm'],['Drawn length','150 mm (1:2.8)']]],['Ends',[['Node A','SP1 · splice'],['Node B','N2 · branch']]]] },
 { id:'HC-PROP-03', en:'Node', vi:'Node', step:'U4.3', icon:'radio_button_unchecked', t:'Node N2', s:'Branch · 3 segments',
   secs:[['Node',[['Name','N2'],['Kind','Branch ▾'],['Part','—']]],['Position',[['X, Y','370, 290']]],['Segments',[['S3','420 mm'],['S4','180 mm'],['S5','220 mm']]]] },
 { id:'HC-PROP-04', en:'Connector', vi:'Đầu nối', step:'U4.5', icon:'settings_input_component', t:'E1.X1', s:'E1 Headlamp LH · port X1',
   secs:[['Connector',[['Tag','E1.X1'],['Device','E1 · Headlamp LH ↗'],['Harness','W1 (rule +front_left)'],['Node','X2']]],['Parts',[['Housing','housing 3-pos ▾'],['Cavities','2 / 3 used'],['Missing','cav 2: terminal, seal']]],['Lengths',[['End allowance','+30 mm'],['Longest wire','1 030 mm']]]] },
 { id:'HC-PROP-05', en:'Wire (harness view)', vi:'Dây (góc nhìn bộ dây)', step:'U4.4', icon:'route', t:'Wire 14', s:'K1.X1.87 → E1.X1.1',
   secs:[['Route',[['Segments','S2 · S3 · S6'],['Forced route','no'],['Length','Σ 990 + 30 + 30 → 1 050 mm']]],['Ends',[['A','K1.X1 cav 87 · term-C 6.3'],['B','E1.X1 cav 1 · term-B · seal-B']]]] },
 { id:'HC-PROP-06', en:'Protection', vi:'Lớp bảo vệ', step:'U4.6', icon:'healing', t:'Protection P2', s:'Conduit on S3',
   secs:[['Protection',[['Kind','Conduit ▾'],['Part','NW10 ▾ (fits Ø 7.8)'],['Coverage','—'],['Start offset','20 mm'],['End offset','30 mm'],['Length','370 mm']]]] },
 { id:'HC-PROP-07', en:'Splice node', vi:'Node mối nối', step:'U4.3', icon:'fiber_manual_record', t:'SP1', s:'Splice · on S2 / S3',
   secs:[['Splice',[['Device','SP1 ↗'],['Position','260 mm from N1'],['Wires','5 in · 2 out']]]] }
],
tools: [
 { id:'HC-TOOL-01', en:'Segment tool', vi:'Công cụ đoạn', step:'U4.3', icon:'timeline', t:'Segment tool', s:'Pick next point',
   secs:[['Tool options',[['Ask length after each click','on'],['Default length','100 mm'],['Snap to nodes','on']]],['Keys',[['Enter','accept drawn length'],['Backspace','undo last point'],['Esc','finish']]]] },
 { id:'HC-TOOL-02', en:'Route via tool', vi:'Công cụ ép đường', step:'U4.4', icon:'alt_route', t:'Route via', s:'Wire 14 · click segments',
   secs:[['Tool options',[['Wire','14'],['Segments','S2, S3'],['Mode','add ▾']]]] }
],
ctx: [
 { id:'HC-CTX-01', en:'Empty topology', vi:'Vùng trống topology', step:'U4.3', entries:['Repeat <last command>','HR-WF-05','HR-HOME-01','HR-VIEW-01','HR-HOME-08'] },
 { id:'HC-CTX-02', en:'Segment', vi:'Đoạn', step:'U4.3', entries:['HR-TOPO-10','HR-SEG-03','HR-SEG-04','HR-TOPO-07','HR-TOPO-06','HR-SEG-05','HR-SEG-06','Delete'] },
 { id:'HC-CTX-03', en:'Node', vi:'Node', step:'U4.3', entries:['HR-NODE-03','HR-NODE-01','HR-NODE-02','HR-NODE-04','HR-NODE-05','Delete'] },
 { id:'HC-CTX-04', en:'Connector', vi:'Đầu nối', step:'U4.5', entries:['HR-CONN-03','HR-CONN-01','HR-CONN-02','HR-CONN-05','HR-CONN-06','Properties…'] },
 { id:'HC-CTX-05', en:'Wire (Harness tab)', vi:'Dây (tab Bộ dây)', step:'U4.4', entries:['HR-WIRES-04','HR-WIRES-02','HR-WIRES-03','HR-WIRES-07','Show on schematic'] },
 { id:'HC-CTX-06', en:'Protection', vi:'Lớp bảo vệ', step:'U4.6', entries:['Edit…','HR-COMP-06','Delete'] },
 { id:'HC-CTX-07', en:'Connector table row', vi:'Dòng bảng đầu nối', step:'U4.5', entries:['Auto-fill cavity','Pick terminal…','Pick seal…','Plug cavity','Show on schematic'] },
 { id:'HC-CTX-08', en:'Assignment row', vi:'Dòng phân bổ', step:'U4.2', entries:['Assign to ▸','Add rule from this location','Show on schematic'] },
 { id:'HC-CTX-09', en:'Formboard table', vi:'Bảng trên bàn gá', step:'U4.8', entries:['HR-TABLE-02','HR-TABLE-07','Hide from drawing'] }
],
status: [
 { id:'HC-STAT-01', en:'Harness and revision', vi:'Bộ dây và phiên bản', example:'W1 · rev B', step:'U4.1', does:'Click = Harness properties.' },
 { id:'HC-STAT-02', en:'Topology counts', vi:'Số đoạn / node', example:'8 seg · 9 nodes', step:'U4.3', does:'Of the active topology.' },
 { id:'HC-STAT-03', en:'Unrouted wires', vi:'Dây chưa đi đường', example:'Unrouted 1', step:'U4.4', does:'Orange when > 0; click = Calculation tab.' },
 { id:'HC-STAT-04', en:'Total wire length', vi:'Tổng chiều dài dây', example:'Σ 14.6 m', step:'U4.4', does:'Sum of cut lengths.' },
 { id:'HC-STAT-05', en:'Calculating', vi:'Đang tính', example:'Calculating…', step:'U4.4', does:'Shown when recalculation runs in the background (D-16).' }
],
docs: [
 { id:'HC-DOC-01', en:'Topology', vi:'Topology', icon:'hub', step:'U4.1', does:'Canvas: nodes, bundle segments, connectors, splices, fixings, protections; real length per segment independent of the drawing. Kind registered in U4.1, editing from U4.3.' },
 { id:'HC-DOC-02', en:'Formboard', vi:'Bàn gá', icon:'dashboard', step:'U4.1', does:'Sheet of kind Formboard (CORE-A3) generated from the topology; content from U4.8 (FB-*).' },
 { id:'HC-DOC-03', en:'Connector table', vi:'Bảng đầu nối', icon:'table_chart', step:'U4.1', does:'Grid: one block per connector, one row per cavity, face view on the right; content from U4.5 (HC-TAB-*).' },
 { id:'HC-DOC-04', en:'Assignment', vi:'Phân bổ', icon:'assignment', step:'U4.1', does:'Grid: one row per connector — device, location, harness, source (rule / manual / none); location rules on top. Content from U4.2.' },
 { id:'HC-DOC-05', en:'BOM and shop documents', vi:'Vật tư và tài liệu xưởng', icon:'inventory_2', step:'U4.1', does:'Previews of harness BOM, cut list, splice sheet, test table, wire markers; content from U4.9.' }
]
};
