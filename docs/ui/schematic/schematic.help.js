// dcad UI specification — CR-29: what each Schematic ribbon item does and how to use it, in the user's words (en, vi).
// gen-app-ribbon.mjs writes each entry into SchematicRibbon(.vi).resx as <item key>_Help; the ribbon shows it in the
// item's tooltip under its name and shortcut. Keep each one short: what it does, then how (steps, keys).
// Items that run the same command share one text (the constants below).
(function () {
  const H = (en, vi) => ({ en, vi });

  const wire = H(
    'Draw a wire from pin to pin. Click a pin, then click the other pin; the route is drawn for you. Click on empty space for a bend you want, Esc ends. A letter on the canvas: W.',
    'Vẽ dây từ chân đến chân. Nhấp một chân, rồi nhấp chân kia; đường đi tự vẽ. Nhấp vào chỗ trống để đặt điểm gấp theo ý, Esc để kết thúc. Phím tắt trên trang: W.');
  const offSheet = H(
    'End the wire you are drawing at this point and carry it on another page: while drawing a wire press O (or this button), click where the arrow goes, then open the other page and click the target pin.',
    'Kết thúc dây đang vẽ tại đây và nối tiếp ở trang khác: khi đang vẽ dây nhấn O (hoặc nút này), nhấp chỗ đặt mũi tên, rồi mở trang kia và nhấp chân đích.');
  // CR-32: one item on two tabs (Insert, Wiring).
  const signalName = H(
    'Name a signal (e.g. +12V_BAT, CAN_H) so people reading the drawing and the tables know what the wire carries. With wires selected they are named at once; else click the wire. The name is drawn on the wire on every page it is on (View ▸ Signal names shows or hides it) and goes to the Wires table, I/O list, ECU pinout and exports. It does not connect anything: use Off-sheet end to carry a wire to another page. Pick (none) in Properties or delete its labels to take the name away. Key L.',
    'Đặt tên tín hiệu (ví dụ +12V_BAT, CAN_H) để người đọc bản vẽ và các bảng biết dây mang gì. Đang chọn dây thì đặt tên ngay cho các dây đó; nếu không thì nhấp vào dây. Tên được vẽ trên dây ở mọi trang có dây đó (View ▸ Tên tín hiệu để hiện hoặc ẩn) và có trong bảng dây, I/O list, sơ đồ chân ECU, file xuất. Tên không nối dây nào cả: muốn nối sang trang khác dùng Đầu sang trang. Chọn (không có) trong Properties hoặc xoá các nhãn của nó để bỏ tên. Phím L.');
  const newPage = H(
    'Add a page to the project after the current one and open it.',
    'Thêm một trang mới vào dự án sau trang hiện tại và mở nó.');
  const resetRouting = H(
    'Give the selected wires back their automatic route (after you moved segments by hand). With nothing selected it asks whether to do it for the whole page.',
    'Trả các dây đang chọn về đường đi tự động (sau khi đã kéo đoạn dây bằng tay). Không chọn gì thì hỏi có làm cho cả trang không.');
  const addBend = H(
    'Select one wire, then click this and click a point on a segment: the segment gets a step there you can drag. The wire becomes manually routed.',
    'Chọn một dây, bấm nút này rồi nhấp một điểm trên đoạn dây: đoạn đó có thêm một bậc để kéo. Dây chuyển sang đi tay.');
  const editSegment = H(
    'The Select tool: click a wire to see its grips, drag a segment to move it parallel to itself.',
    'Công cụ chọn: nhấp vào dây để hiện tay nắm, kéo một đoạn để dời song song.');
  const highlightNet = H(
    'Select a wire: every wire and pin connected to it (on all pages) is highlighted, so you see the whole net.',
    'Chọn một dây: mọi dây và chân nối với nó (trên mọi trang) được tô sáng để thấy cả net.');
  const splice = H(
    'Insert a splice (a joint) into a wire: click the point on the wire. The wire is split in two at the splice; a third wire can then start from it.',
    'Chèn mối nối (splice) vào dây: nhấp vào điểm trên dây. Dây được cắt đôi tại mối nối; có thể vẽ dây thứ ba từ đó.');
  const rotate = H(
    'Turn the selected symbols or texts 90°. While placing a symbol, press R or Space.',
    'Xoay ký hiệu hoặc chữ đang chọn 90°. Khi đang đặt ký hiệu, nhấn R hoặc Space.');
  const mirror = H(
    'Mirror the selected symbols left to right. While placing a symbol, press M.',
    'Lật ngang ký hiệu đang chọn. Khi đang đặt ký hiệu, nhấn M.');
  const align = H(
    'Select two or more symbols, then pick how to line them up (left, centre, top…). One undo step.',
    'Chọn từ hai ký hiệu trở lên, rồi chọn cách căn (trái, giữa, trên…). Một bước hoàn tác.');
  const properties = H(
    'Show the Properties panel of the selection. A double click on an item opens its properties dialog.',
    'Hiện bảng Thuộc tính của mục đang chọn. Nhấp đúp vào một mục để mở hộp thoại thuộc tính.');
  const deviceProperties = H(
    'Open the properties dialog of the selected device: tag, part, location, its symbols and connections.',
    'Mở hộp thoại thuộc tính của thiết bị đang chọn: tên, linh kiện, vị trí, các ký hiệu và kết nối.');
  const showLocations = H(
    'List every place the selected device is drawn (page and zone); click a row to go there.',
    'Liệt kê mọi chỗ thiết bị đang chọn được vẽ (trang và ô); nhấp một dòng để đến đó.');
  const goToRelated = H(
    'Jump between the pieces of a device drawn apart: from a relay coil to its contacts and back.',
    'Nhảy giữa các phần của một thiết bị vẽ rời: từ cuộn dây rơ-le sang tiếp điểm và ngược lại.');
  const devicesTable = H(
    'Open the Devices table: every device of the project, editable like a spreadsheet (paste from Excel works).',
    'Mở bảng Thiết bị: mọi thiết bị của dự án, sửa như bảng tính (dán từ Excel được).');
  const wiresTable = H(
    'Open the Wires table: every wire with its ends, CSA, colour and number; edit cells or paste many at once.',
    'Mở bảng Dây: mọi dây với hai đầu, tiết diện, màu và số; sửa từng ô hoặc dán nhiều ô một lần.');
  const bom = H(
    'Open the bill of materials: the parts of the project with their quantities.',
    'Mở bảng vật tư (BOM): các linh kiện của dự án và số lượng.');
  const exportTables = H(
    'Write the device list, wire list and BOM to an Excel workbook or CSV files.',
    'Xuất danh sách thiết bị, danh sách dây và BOM ra tệp Excel hoặc CSV.');
  const renumber = H(
    'Give the wires new numbers: choose the scope (selection, page, project), start and step. Locked numbers are kept.',
    'Đánh số lại dây: chọn phạm vi (đang chọn, trang, dự án), số bắt đầu và bước nhảy. Số đã khoá được giữ nguyên.');
  const promote = H('Copy parts and symbols made in this project to a library of yours, so other projects can use them.', 'Chép các linh kiện và ký hiệu tạo trong dự án này sang thư viện của bạn, để dự án khác dùng được.');
  const updateParts = H(
    'List the parts and symbols of the project that have a newer version in the library, show what changed and update the ones you pick.',
    'Liệt kê linh kiện và ký hiệu trong dự án có bản mới hơn trong thư viện, cho xem thay đổi và cập nhật những cái bạn chọn.');
  const pageProperties = H(
    'Edit the page: number, description, paper, plot frame and title-block values.',
    'Sửa thông tin trang: số, mô tả, khổ giấy, khung tên và các giá trị trong khung tên.');

  window.SCHEMATIC_HELP = {
    // Home
    'SR-HOME-01': H('Paste what you copied: it follows the cursor, click to put it down. Pasted devices get new tags and wires new numbers.',
      'Dán phần đã sao chép: nó đi theo con trỏ, nhấp để đặt. Thiết bị dán ra có tên mới, dây có số mới.'),
    'SR-HOME-02': H('Copy the selection, then delete it.', 'Sao chép phần đang chọn rồi xoá nó.'),
    'SR-HOME-03': H('Copy the selected symbols, the wires between them, texts and graphics.',
      'Sao chép ký hiệu đang chọn, dây giữa chúng, chữ và hình vẽ.'),
    'SR-HOME-04': H('Copy and paste the selection at once, a little to the right and down; the copy is selected.',
      'Sao chép và dán ngay phần đang chọn, lệch sang phải và xuống dưới một chút; bản sao được chọn.'),
    'SR-HOME-05': H('The normal tool: click to select, Shift adds, Ctrl toggles, drag a window to select many, drag an item to move it. Esc comes back here.',
      'Công cụ mặc định: nhấp để chọn, Shift để thêm, Ctrl để bật/tắt, kéo khung để chọn nhiều, kéo một mục để di chuyển. Esc quay về đây.'),
    'SR-HOME-06': H('Select everything on the page.', 'Chọn mọi thứ trên trang.'),
    'SR-HOME-07': H('Select a symbol first: every symbol of the same part on the page is selected too.',
      'Chọn một ký hiệu trước: mọi ký hiệu cùng linh kiện trên trang cũng được chọn.'),
    'SR-HOME-08': H('Choose which kinds of items a click or window can select (symbols, wires, labels, texts, graphics).',
      'Chọn loại đối tượng mà cú nhấp hoặc khung chọn được phép chọn (ký hiệu, dây, nhãn, chữ, hình vẽ).'),
    'SR-HOME-09': H('Move the selection: click a base point, then where it goes. You can type a distance, e.g. @20,0.',
      'Di chuyển phần đang chọn: nhấp điểm gốc, rồi nhấp điểm đến. Có thể gõ khoảng dời, ví dụ @20,0.'),
    'SR-HOME-10': rotate,
    'SR-HOME-11': mirror,
    'SR-HOME-12': align,
    'SR-HOME-13': H('Delete the selection. A device whose last symbol you delete is removed from the project too; wires to the deleted symbols go with them.',
      'Xoá phần đang chọn. Thiết bị bị xoá ký hiệu cuối cùng cũng bị xoá khỏi dự án; dây nối vào ký hiệu bị xoá cũng mất theo.'),
    'SR-HOME-14': properties,
    'SR-HOME-15': H('Like the Format Painter: select an item with the look you want, click this, then click other items of the same kind - wires take its CSA, colour and type, texts its style, symbols its rotation. Esc ends.',
      'Như "chổi định dạng": chọn mục có kiểu mong muốn, bấm nút này, rồi nhấp lần lượt các mục cùng loại - dây nhận tiết diện, màu, loại dây; chữ nhận kiểu chữ; ký hiệu nhận góc xoay. Esc để dừng.'),
    'SR-HOME-16': H('Find tags, wire numbers, signal names and texts in the page or the whole project, and replace them.',
      'Tìm tên thiết bị, số dây, tên tín hiệu và chữ trong trang hoặc cả dự án, và thay thế.'),
    'SR-HOME-17': H('On: points you click and drag land on the grid (F7).', 'Bật: điểm nhấp và kéo bám vào lưới (F7).'),
    'SR-HOME-18': H('On: the cursor catches pins, wire ends and segments nearby (F3).', 'Bật: con trỏ tự bắt vào chân, đầu dây và đoạn dây gần đó (F3).'),
    'SR-HOME-19': H('On: moves go only horizontally or vertically (F8).', 'Bật: chỉ di chuyển theo phương ngang hoặc dọc (F8).'),
    'SR-HOME-20': H('The grid step of the page. Library symbols have their pins on 2.5 mm: keep 2.5 mm or a multiple so wires meet pins.',
      'Bước lưới của trang. Chân ký hiệu thư viện nằm trên lưới 2,5 mm: giữ 2,5 mm hoặc bội số để dây khớp chân.'),

    // Insert
    'SR-INS-01': H('Place a symbol of a device that already exists (one not drawn yet, or another piece of it): type its tag, e.g. PD K1. Tab switches the piece.',
      'Đặt ký hiệu của một thiết bị đã có (chưa vẽ, hoặc một phần khác của nó): gõ tên, ví dụ PD K1. Tab để đổi phần.'),
    'SR-INS-02': H('Create a device without drawing it yet: tag, part and location in a dialog. Place it later from the Devices tab.',
      'Tạo thiết bị mà chưa vẽ: nhập tên, linh kiện, vị trí trong hộp thoại. Đặt lên trang sau từ thẻ Thiết bị.'),
    'SR-INS-03': H('Place another symbol of the device you placed last.', 'Đặt thêm một ký hiệu của thiết bị vừa đặt gần nhất.'),
    'SR-INS-04': H('Put a part or a symbol on the page. Part tab (P) when you know what will be bought: each click a new device of it. Symbol tab (Y) to draw the function first and assign the part later (Devices tab, Assign part).',
      'Đặt linh kiện hoặc ký hiệu lên trang. Tab Linh kiện (P) khi đã biết sẽ mua gì: mỗi lần nhấp là một thiết bị mới. Tab Ký hiệu (Y) để vẽ chức năng trước, gán linh kiện sau (tab Thiết bị, Gán linh kiện).'),
    'SR-INS-05': wire,
    'SR-INS-06': splice,
    'SR-INS-07': H('Place a ground symbol: click where it goes. Then pick which ground point it is on from the list (Enter keeps the one shown, or pick a new one). Each symbol is another connection to that ground point. The first time, GND1 is made with no question.',
      'Đặt ký hiệu mát: nhấp chỗ đặt. Sau đó chọn ký hiệu thuộc điểm mát nào trong danh sách (Enter giữ điểm đang hiện, hoặc chọn điểm mới). Mỗi ký hiệu là thêm một điểm nối vào điểm mát đó. Lần đầu tự tạo GND1, không hỏi.'),
    'SR-INS-08': offSheet,
    'SR-INS-09': signalName,
    'SR-INS-10': H('Write a free note on the page: click where it goes, type, Enter.', 'Viết ghi chú tự do trên trang: nhấp chỗ đặt, gõ chữ, Enter.'),
    'SR-INS-11': H('Draw a line: click the start, then the end.', 'Vẽ đường thẳng: nhấp điểm đầu, rồi điểm cuối.'),
    'SR-INS-12': H('Draw a rectangle: click one corner, then the opposite one.', 'Vẽ hình chữ nhật: nhấp một góc, rồi góc đối diện.'),
    'SR-INS-13': H('Draw an ellipse: click one corner of its box, then the opposite one.', 'Vẽ hình elip: nhấp một góc khung bao, rồi góc đối diện.'),
    'SR-INS-14': H('Draw a polyline: click each point, Enter or a double click ends.', 'Vẽ đường gấp khúc: nhấp từng điểm, Enter hoặc nhấp đúp để kết thúc.'),
    'SR-INS-16': newPage,

    // Wiring
    'SR-WIRE-01': wire,
    'SR-WIRE-02': offSheet,
    'SR-WIRE-03': H('While drawing a wire, pick the target pin from a searchable list instead of clicking it (useful for a pin on another page). Key L in WIRE.',
      'Khi đang vẽ dây, chọn chân đích từ danh sách có tìm kiếm thay vì nhấp (tiện khi chân ở trang khác). Phím L trong lệnh WIRE.'),
    'SR-WIRE-04': H('The CSA new wires get. With wires selected, it is set on them too.', 'Tiết diện cho dây vẽ mới. Nếu đang chọn dây, áp luôn cho các dây đó.'),
    'SR-WIRE-05': H('The colour new wires get, from the project colour table. With wires selected, it is set on them too.',
      'Màu cho dây vẽ mới, lấy từ bảng màu của dự án. Nếu đang chọn dây, áp luôn cho các dây đó.'),
    'SR-WIRE-06': H('The number the next wire gets: the next free one, or one you type.', 'Số cho dây tiếp theo: số trống kế tiếp, hoặc số bạn gõ.'),
    'SR-WIRE-07': resetRouting,
    'SR-WIRE-08': editSegment,
    'SR-WIRE-09': addBend,
    'SR-WIRE-10': highlightNet,
    'SR-WIRE-11': signalName,
    'SR-WIRE-12': H('Select a wire: the pins of its net are listed in Output.', 'Chọn một dây: các chân của net đó được liệt kê ở bảng Output.'),
    'SR-WIRE-13': H('Select a wire: its CSA and colour are given to every wire of the same net.', 'Chọn một dây: tiết diện và màu của nó được áp cho mọi dây cùng net.'),
    'SR-WIRE-14': H('Select two or more wires (e.g. CAN_H and CAN_L) and click: they get one twist group, so the harness keeps them twisted together.',
      'Chọn từ hai dây trở lên (ví dụ CAN_H và CAN_L) rồi bấm: chúng vào cùng một nhóm xoắn, bó dây sẽ giữ chúng xoắn với nhau.'),
    'SR-WIRE-17': renumber,
    'SR-WIRE-18': H('Lock the numbers of the selected wires so renumbering keeps them; click again to unlock.',
      'Khoá số của các dây đang chọn để khi đánh số lại vẫn giữ nguyên; bấm lại để mở khoá.'),
    'SR-WT-01': H('The CSA of the selected wires.', 'Tiết diện của các dây đang chọn.'),
    'SR-WT-02': H('The colour of the selected wires.', 'Màu của các dây đang chọn.'),
    'SR-WT-03': H('The number of the selected wire.', 'Số của dây đang chọn.'),
    'SR-WT-04': resetRouting,
    'SR-WT-05': addBend,
    'SR-WT-06': editSegment,
    'SR-WT-07': splice,
    'SR-WT-08': highlightNet,
    'SR-WT-09': H('For a wire that goes to another page: open that page and show the other end.',
      'Với dây đi sang trang khác: mở trang đó và hiện đầu dây bên kia.'),

    // Page
    'SR-PAGE-01': newPage,
    'SR-PAGE-02': H('Copy this page, with new devices or showing the same devices again.', 'Sao chép trang này, với thiết bị mới hoặc vẽ lại cùng các thiết bị.'),
    'SR-PAGE-03': H('Delete this page: its drawings only, or also the devices drawn only here.', 'Xoá trang này: chỉ hình vẽ, hoặc cả các thiết bị chỉ vẽ ở trang này.'),
    'SR-PAGE-04': H('Give the pages new numbers (start, step), with a preview of old and new.', 'Đánh số lại các trang (bắt đầu, bước), xem trước số cũ và mới.'),
    'SR-PAGE-05': H('Open the previous page.', 'Mở trang trước.'),
    'SR-PAGE-06': H('Open the next page.', 'Mở trang sau.'),
    'SR-PAGE-07': H('Go to a page by number, part of its description, or page.zone (e.g. 2.3B).', 'Đến trang theo số, một phần mô tả, hoặc trang.ô (ví dụ 2.3B).'),
    'SR-PAGE-08': pageProperties,
    'SR-PAGE-09': H("The paper and title block of this page: pick one of the project's frames, or More plot frames… to see every frame with a picture and apply it to more pages.", 'Khổ giấy và khung tên của trang này: chọn một khung của dự án, hoặc Khung bản vẽ khác… để xem mọi khung kèm hình và áp cho nhiều trang.'),
    'SR-PAGE-10': pageProperties,
    'SR-PAGE-11': H('Add a cover page; its content comes from the project properties.', 'Thêm trang bìa; nội dung lấy từ thông tin dự án.'),
    'SR-PAGE-12': H('Add a contents page listing the pages; it updates itself.', 'Thêm trang mục lục liệt kê các trang; tự cập nhật.'),
    'SR-PAGE-13': H('Add a page listing every device with its part, location and pages; it updates itself.', 'Thêm trang liệt kê mọi thiết bị kèm linh kiện, vị trí và trang vẽ; tự cập nhật.'),

    // Devices
    'SR-DEV-01': deviceProperties,
    'SR-DEV-02': H('Give the selected device a new tag; its connector tags follow.', 'Đổi tên thiết bị đang chọn; tên các giắc của nó đổi theo.'),
    'SR-DEV-03': H('Give the selected device another part: pick the part, then say which new pin each old pin becomes. Wires on pins that go away are listed. Several devices drawn from symbols at once: Devices tab, right-click, Assign part.',
      'Đổi linh kiện cho thiết bị đang chọn: chọn linh kiện, rồi ghép chân cũ sang chân mới. Dây trên các chân bị bỏ sẽ được liệt kê. Gán cho nhiều thiết bị vẽ từ ký hiệu cùng lúc: tab Thiết bị, chuột phải, Gán linh kiện.'),
    'SR-DEV-04': H('Make a new device with the same part as the selected one (not drawn yet).', 'Tạo thiết bị mới cùng linh kiện với thiết bị đang chọn (chưa vẽ).'),
    'SR-DEV-05': showLocations,
    'SR-DEV-06': H('Show the selected device in the Devices tab on the left.', 'Hiện thiết bị đang chọn trong thẻ Thiết bị ở bên trái.'),
    'SR-DEV-07': goToRelated,
    'SR-DEV-08': devicesTable,
    'SR-DEV-09': wiresTable,
    'SR-DEV-10': H('Open the ECU pinout: pick a controller on the left, see every pin of it by connector - channel, signal, wire, CSA, colour and where it goes. Double click a pin to see it on its page.',
      'Mở sơ đồ chân ECU: chọn bộ điều khiển bên trái, xem mọi chân theo giắc - kênh, tín hiệu, dây, tiết diện, màu và nối đến đâu. Nhấp đúp một chân để xem trên trang.'),
    'SR-DEV-11': H('Open the I/O list: every channel of every controller with its load and current against the channel rating; a red status is over rating. Kind, signal, load and current are edited in the cells.',
      'Mở danh sách I/O: mọi kênh của mọi bộ điều khiển với tải và dòng so với định mức của kênh; trạng thái đỏ là quá định mức. Sửa loại, tín hiệu, tải và dòng ngay trong ô.'),
    'SR-DEV-12': H('Open the networks (CAN, LIN…): make a network, add its members and their bus pins, mark where it is terminated; its checks are said under it.',
      'Mở mạng truyền thông (CAN, LIN…): tạo mạng, thêm các thiết bị thành viên và chân bus, đánh dấu chỗ có điện trở cuối; các lỗi kiểm tra hiện ngay bên dưới.'),
    'SR-DEV-13': H('Set up the locations of the project (engine bay, dashboard, cab…) that devices are placed in.',
      'Thiết lập các vị trí lắp đặt của dự án (khoang máy, táp-lô, cabin…) để gán cho thiết bị.'),
    'SR-DEV-14': H('The wire colour codes of the project (RD, BK, YE…) with their names and screen colours.',
      'Bảng mã màu dây của dự án (RD, BK, YE…) với tên và màu hiển thị.'),
    'SR-DEV-15': H('Company, customer, project number, vehicle and revisions; they fill the title blocks.',
      'Công ty, khách hàng, số dự án, xe và các lần sửa đổi; dùng để điền khung tên.'),
    'SR-DEV-16': updateParts,
    'SR-DEV-17': promote,
    'SR-DEV-18': H('Renumber device tags by their position on the page (left to right, top to bottom): selection, page or project. One undo step.',
      'Đánh số lại tên thiết bị theo vị trí trên trang (trái sang phải, trên xuống dưới): phần đang chọn, trang hoặc dự án. Một bước hoàn tác.'),

    // Check
    'SR-CHECK-01': H('Check the project (open pins, duplicate tags, wires without CSA…); the issues are listed in Output - click one to see it.',
      'Kiểm tra dự án (chân hở, trùng tên, dây thiếu tiết diện…); lỗi liệt kê ở bảng Output - nhấp một dòng để xem.'),
    'SR-CHECK-02': H('Turn check rules on or off and set how serious each one is, for this project.', 'Bật/tắt các quy tắc kiểm tra và đặt mức độ cho từng quy tắc, cho dự án này.'),
    'SR-CHECK-03': H('Show red and orange marks on the items that have issues.', 'Hiện dấu đỏ và cam trên các mục có lỗi.'),
    'SR-CHECK-04': H('Show only the devices that have pins without a wire, in the Devices tab.', 'Chỉ hiện các thiết bị có chân chưa nối dây, trong thẻ Thiết bị.'),
    'SR-CHECK-05': H('Show only the devices not drawn on any page, in the Devices tab.', 'Chỉ hiện các thiết bị chưa được vẽ ở trang nào, trong thẻ Thiết bị.'),
    'SR-CHECK-06': H('List the off-sheet wire ends whose other end is not drawn yet.', 'Liệt kê các đầu dây sang trang khác mà đầu kia chưa được vẽ.'),
    'SR-CHECK-07': devicesTable,
    'SR-CHECK-08': wiresTable,
    'SR-CHECK-09': bom,
    'SR-CHECK-10': exportTables,
    'SR-CHECK-11': H('Select every device that still has a temporary (generic) part instead of a real one.', 'Chọn mọi thiết bị còn dùng linh kiện tạm (generic) thay vì linh kiện thật.'),

    // Output
    'SR-OUT-01': H('Make a PDF of all pages, this page or a range, in colour or black and white.', 'Xuất PDF tất cả trang, trang này hoặc một khoảng trang, màu hoặc đen trắng.'),
    'SR-OUT-02': H('Make a PDF and open it in the system viewer to print.', 'Tạo PDF và mở bằng trình xem của máy để in.'),
    'SR-OUT-03': exportTables,
    'SR-OUT-04': bom,
    'SR-OUT-05': renumber,
    'SR-OUT-06': H('Give the project its next revision: index, date, author and what changed. It is checked first, and the title blocks show the new revision.\nEvery wire number is locked, so a renumber never changes a released number. The status bar says when the drawing has changed since.', 'Đặt phiên bản tiếp theo cho dự án: ký hiệu, ngày, người làm và nội dung thay đổi. Dự án được kiểm tra trước, và khung tên hiện phiên bản mới.\nMọi số dây được khoá, nên đánh lại số không làm đổi số đã phát hành. Thanh trạng thái báo khi bản vẽ đã đổi so với bản phát hành.'),

    // Library
    'SR-LIB-01': H('Open the Library Manager: every part and symbol of the project and the libraries, with search, filters and details.',
      'Mở Quản lý thư viện: mọi linh kiện và ký hiệu của dự án và các thư viện, có tìm kiếm, bộ lọc và chi tiết.'),
    'SR-LIB-14': H('Open the Parts page (as in EPLAN parts management): pick a product group on the left, edit its parts in the table - one cell, a pasted block (Ctrl+V), fill down (Ctrl+D) or replace in a column - and each part\'s functions, pins and data in the tabs on the right. New part starts with the group\'s functions.', 'Mở trang Linh kiện (như quản lý linh kiện của EPLAN): chọn nhóm sản phẩm bên trái, sửa linh kiện ngay trong bảng - từng ô, dán một khối (Ctrl+V), điền xuống (Ctrl+D) hoặc thay trong cột - và chức năng, chân, thông số của từng linh kiện ở các thẻ bên phải. Linh kiện mới có sẵn các chức năng của nhóm.'),
    'SR-LIB-15': H('Open the product groups of one of your libraries as a table (as EPLAN\'s product groups): add a group, name it, give the fields and the functions its new parts start with, then Save. A path like electrical/relays/latching places it in the tree.', 'Mở các nhóm sản phẩm của một thư viện của bạn dưới dạng bảng (như nhóm sản phẩm của EPLAN): thêm nhóm, đặt tên, khai báo các trường và chức năng mà linh kiện mới của nhóm có sẵn, rồi Lưu. Đường dẫn như electrical/relays/latching đặt nhóm vào cây.'),
    'SR-LIB-16': H('Open the function types of one of your libraries as a table: points (A1, A2), links written as A1-A2 Coil; 11-14 ContactNO, technical-data fields, main function or not, I/O kind. A type is checked before it is saved.', 'Mở các loại chức năng của một thư viện của bạn dưới dạng bảng: điểm nối (A1, A2), liên kết viết dạng A1-A2 Coil; 11-14 ContactNO, các trường thông số, có là chức năng chính không, loại I/O. Mỗi loại được kiểm tra trước khi lưu.'),
    'SR-LIB-13': H('Open the page of plot frames: the paper, margins, reference grid and title block of every plot frame, with the ones in your libraries. Make a company plot frame with its own revision history rows.', 'Mở trang khung bản vẽ (Plot frame): khổ giấy, lề, lưới tham chiếu và khung tên của mọi plot frame, kể cả của thư viện. Tạo plot frame riêng của công ty, có các dòng lịch sử sửa đổi.'),
    'SR-LIB-02': H('Make a new part in three steps: its kind, its drawings and pins, its part number. An existing part can be copied too.', 'Tạo linh kiện mới theo ba bước: loại, hình và chân, mã hàng. Cũng có thể chép từ linh kiện có sẵn.'),
    'SR-LIB-03': H('Make a new symbol: say what it draws and what it starts from, then draw it in the symbol editor.', 'Tạo ký hiệu mới: chọn nó vẽ cái gì và bắt đầu từ đâu, rồi vẽ trong trình soạn ký hiệu.'),
    'SR-LIB-04': H('Make a connector part from rows, columns and a numbering pattern.', 'Tạo linh kiện giắc từ số hàng, số cột và kiểu đánh số.'),
    'SR-LIB-05': H('Choose the library folders dcad reads, their order, and which are locked.', 'Chọn các thư mục thư viện dcad đọc, thứ tự và thư mục nào bị khoá.'),
    'SR-LIB-06': H('Read every library folder again (after files changed outside dcad).', 'Đọc lại mọi thư mục thư viện (khi tệp bị đổi bên ngoài dcad).'),
    'SR-LIB-07': H('Open the part of the selected device in the component editor.', 'Mở linh kiện của thiết bị đang chọn trong trình soạn linh kiện.'),
    'SR-LIB-08': H('Remove the parts and symbols the project carries but nothing uses.', 'Xoá các linh kiện và ký hiệu có trong dự án nhưng không còn dùng.'),
    'SR-LIB-09': updateParts,
    'SR-LIB-10': promote,
    'SR-LIB-11': H('Save a library as one .dcadlib file to give to someone.', 'Lưu một thư viện thành một tệp .dcadlib để gửi cho người khác.'),
    'SR-LIB-12': H('Check and install a .dcadlib file as a library.', 'Kiểm tra và cài một tệp .dcadlib thành thư viện.'),

    // View
    'SR-VIEW-01': H('Show the whole page.', 'Xem toàn bộ trang.'),
    'SR-VIEW-02': H('Show everything drawn on the page.', 'Xem toàn bộ phần đã vẽ trên trang.'),
    'SR-VIEW-03': H('Zoom to the selection.', 'Phóng to vào phần đang chọn.'),
    'SR-VIEW-04': H('Drag a rectangle to zoom into it.', 'Kéo một khung để phóng to vào đó.'),
    'SR-VIEW-05': H('Show the page at its real size.', 'Xem trang ở kích thước thật.'),
    'SR-VIEW-06': H('Show or hide pin numbers.', 'Hiện hoặc ẩn số chân.'),
    'SR-VIEW-07': H('Show or hide wire numbers.', 'Hiện hoặc ẩn số dây.'),
    'SR-VIEW-08': H('Draw wires in their own colours.', 'Vẽ dây theo màu thật của dây.'),
    'SR-VIEW-12': H('Show or hide the signal names drawn on the wires, on screen and in print. The names stay in the tables either way.',
      'Hiện hoặc ẩn tên tín hiệu vẽ trên dây, cả trên màn hình và bản in. Tên vẫn có trong các bảng dù hiện hay ẩn.'),
    'SR-VIEW-09': H('Show or hide the cross-references (where the other end or piece is drawn).', 'Hiện hoặc ẩn tham chiếu chéo (nơi vẽ đầu dây hoặc phần còn lại).'),
    'SR-VIEW-10': H('Show or hide the grid; snapping is set apart (F7).', 'Hiện hoặc ẩn lưới; bám lưới bật riêng (F7).'),
    'SR-VIEW-11': H('Show the check marks on the items that have issues.', 'Hiện dấu lỗi kiểm tra trên các mục có lỗi.'),

    // Symbol tools
    'SR-SYM-01': rotate,
    'SR-SYM-02': mirror,
    'SR-SYM-03': align,
    'SR-SYM-04': H('Lock the selected symbols so they cannot be moved by accident; click again to unlock.', 'Khoá ký hiệu đang chọn để không bị dời nhầm; bấm lại để mở khoá.'),
    'SR-SYM-05': H('Which drawing the symbol uses (e.g. coil, NO or NC contact).', 'Kiểu hình vẽ của ký hiệu (ví dụ cuộn dây, tiếp điểm thường mở hay thường đóng).'),
    'SR-SYM-07': H('Put the tag and description texts of the symbol back where the symbol has them.', 'Đưa chữ tên và mô tả của ký hiệu về vị trí mặc định.'),
    'SR-SYM-08': deviceProperties,
    'SR-SYM-09': showLocations,
    'SR-SYM-10': goToRelated,

    // Text tools
    'SR-TXT-01': H('Edit the selected text in place (F2); Enter ends.', 'Sửa chữ đang chọn ngay tại chỗ (F2); Enter để xong.'),
    'SR-TXT-02': H('The height of the selected texts.', 'Chiều cao của chữ đang chọn.'),
    'SR-TXT-03': H('Left, centre or right alignment of the selected texts.', 'Căn trái, giữa hoặc phải cho chữ đang chọn.'),
    'SR-TXT-04': H('Turn the selected texts 90°.', 'Xoay chữ đang chọn 90°.'),
    'SR-TXT-05': H('Bold on or off for the selected texts.', 'Bật/tắt chữ đậm cho chữ đang chọn.'),
    'SR-TXT-06': H('A frame around the selected texts, on or off.', 'Bật/tắt khung quanh chữ đang chọn.'),
  };
})();
