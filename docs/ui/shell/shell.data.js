/* dcad UI specification — shell catalogue shared by every workspace mockup (see shell.md SH-07, shared
   ribbon tabs). Workspace View tabs get these groups appended; Help is the last tab everywhere. */
window.SHELL = {
viewGroups: [
 { id:'panels', en:'Panels', vi:'Bảng', items:[
  { id:'SH-VIEW-01', en:'Left column', vi:'Cột trái', icon:'left_panel_open', size:'T', key:'Ctrl+B', step:'U2.3', does:'Collapse / expand the left column (SH-08).' },
  { id:'SH-VIEW-02', en:'Properties', vi:'Thuộc tính', icon:'tune', size:'S', key:'Ctrl+E', step:'U2.3', does:'Focus the Properties panel (SH-09).' },
  { id:'SH-VIEW-03', en:'Output', vi:'Kết quả', icon:'terminal', size:'T', key:'Ctrl+J', step:'U2.3', does:'Open / collapse the Output panel (SH-12).' },
  { id:'SH-VIEW-04', en:'Quick tools', vi:'Công cụ nhanh', icon:'view_sidebar', size:'T', step:'U2.3', does:'Show / hide the tool strip (SH-11).' } ]},
 { id:'window', en:'Window', vi:'Cửa sổ', items:[
  { id:'SH-VIEW-05', en:'Focus mode', vi:'Chế độ tập trung', icon:'fullscreen', size:'T', key:'Ctrl+Shift+F', step:'U2.3', does:'Collapse ribbon, hide left column and Output (SH-18).' },
  { id:'SH-VIEW-06', en:'Full screen', vi:'Toàn màn hình', icon:'open_in_full', size:'T', key:'F11', step:'U2.3', does:'Full screen.' },
  { id:'SH-VIEW-07', en:'Reset layout', vi:'Đặt lại bố cục', icon:'restart_alt', size:'S', step:'U2.3', does:'Defaults of SH-01.' },
  { id:'SH-VIEW-10', en:'New window', vi:'Cửa sổ mới', icon:'open_in_new', size:'S', step:'Deferred', does:'Second view of the same document (SH-30).' } ]},
 { id:'appearance', en:'Appearance', vi:'Giao diện', items:[
  { id:'SH-VIEW-08', en:'Theme', vi:'Chủ đề', icon:'contrast', size:'C', value:'System ▾', step:'U2.3', does:'System / Light / Dark.' },
  { id:'SH-VIEW-09', en:'Language', vi:'Ngôn ngữ', icon:'translate', size:'C', value:'English ▾', step:'U2.3', does:'English / Tiếng Việt (applies at restart).' } ]}
],
helpTab: { id:'help', en:'Help', vi:'Trợ giúp', groups:[
 { id:'help', en:'Help', vi:'Trợ giúp', items:[
  { id:'SH-HELP-01', en:'User guide', vi:'Hướng dẫn sử dụng', icon:'menu_book', size:'L', key:'F1', step:'U2.4', does:'Open the user guide.' },
  { id:'SH-HELP-02', en:'Keyboard shortcuts', vi:'Phím tắt', icon:'keyboard', size:'S', step:'U2.4', does:'Searchable shortcut table (SH-17).' },
  { id:'SH-HELP-03', en:'Command reference', vi:'Danh sách lệnh', icon:'terminal', size:'S', step:'U2.4', does:'Commands and aliases per workspace.' },
  { id:'SH-HELP-04', en:'About dcad', vi:'Giới thiệu dcad', icon:'info', size:'S', step:'U2.4', does:'Version, licences.' },
  { id:'SH-HELP-05', en:'Welcome page', vi:'Trang chào mừng', icon:'dashboard', size:'S', step:'U2.5', does:'Reopens the Welcome page (SH-19).' } ]} ]},
backstage: [
 { id:'SH-FILE-01', en:'Info', vi:'Thông tin', icon:'info', step:'U2.5' },
 { id:'SH-FILE-02', en:'New', vi:'Mới', icon:'note_add', step:'U2.5' },
 { id:'SH-FILE-03', en:'Open', vi:'Mở', icon:'folder_open', step:'U2.5' },
 { id:'SH-FILE-04', en:'Recent', vi:'Gần đây', icon:'history', step:'U2.5' },
 '-',
 { id:'SH-FILE-05', en:'Save', vi:'Lưu', icon:'save', step:'U2.5' },
 { id:'SH-FILE-06', en:'Save as', vi:'Lưu thành', icon:'save_as', step:'U2.5' },
 { id:'SH-FILE-07', en:'Close', vi:'Đóng', icon:'close', step:'U2.5' },
 '-',
 { id:'SH-FILE-08', en:'Import', vi:'Nhập', icon:'download', step:'M6' },
 { id:'SH-FILE-09', en:'Export', vi:'Xuất', icon:'upload', step:'M6' },
 { id:'SH-FILE-10', en:'Print', vi:'In', icon:'print', step:'M6' },
 '-',
 { id:'SH-FILE-11', en:'Settings', vi:'Cài đặt', icon:'settings', step:'U2.5' },
 { id:'SH-FILE-12', en:'Exit', vi:'Thoát', icon:'logout', step:'U2.5' }
],
outputTabs: [ ['Output','Kết quả'], ['DRC','DRC'], ['Find results','Kết quả tìm'], ['Command history','Lịch sử lệnh'] ],
workspaces: [ ['Schematic','Sơ đồ'], ['Harness','Bộ dây'], ['Layout','Bố trí'] ]
};
