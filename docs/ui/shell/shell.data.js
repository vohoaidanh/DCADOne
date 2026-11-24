/* dcad UI specification — shell catalogue shared by every workspace mockup (see shell.md SH-07, shared
   ribbon tabs). Workspace View tabs get these groups appended; Help is the last tab everywhere. */
window.SHELL = {
viewGroups: [
 { id:'panels', en:'Panels', vi:'Bảng', items:[
  { id:'SH-VIEW-01', en:'Left column', vi:'Cột trái', icon:'panel-left', size:'T', key:'Ctrl+B', step:'U2.3', does:'Collapse / expand the left column (SH-08).' },
  { id:'SH-VIEW-02', en:'Properties', vi:'Thuộc tính', icon:'panel-right', size:'T', key:'Ctrl+E', step:'S3', does:'Collapse / expand the right column (Properties, SH-09, CR-10); Ctrl+E shows and focuses it.' },
  { id:'SH-VIEW-03', en:'Output', vi:'Kết quả', icon:'panel-bottom', size:'T', key:'Ctrl+J', step:'U2.3', does:'Open / collapse the Output panel (SH-12).' } ]},
 { id:'window', en:'Window', vi:'Cửa sổ', items:[
  { id:'SH-VIEW-05', en:'Focus mode', vi:'Chế độ tập trung', icon:'focus-mode', size:'T', key:'Ctrl+Shift+F', step:'U2.3', does:'Collapse ribbon, hide left column and Output (SH-18).' },
  { id:'SH-VIEW-06', en:'Full screen', vi:'Toàn màn hình', icon:'full-screen', size:'T', key:'F11', step:'U2.3', does:'Full screen.' },
  { id:'SH-VIEW-07', en:'Reset layout', vi:'Đặt lại bố cục', icon:'reset-layout', size:'S', step:'U2.3', does:'Defaults of SH-01.' },
  { id:'SH-VIEW-10', en:'New window', vi:'Cửa sổ mới', icon:'new-window', size:'S', step:'Deferred', does:'Second view of the same document (SH-30).' } ]},
 { id:'appearance', en:'Appearance', vi:'Giao diện', items:[
  { id:'SH-VIEW-08', en:'Theme', vi:'Chủ đề', icon:'theme', size:'C', value:'System ▾', step:'U2.3', does:'System / Light / Dark.' },
  { id:'SH-VIEW-09', en:'Language', vi:'Ngôn ngữ', icon:'language', size:'C', value:'English ▾', step:'U2.3', does:'English / Tiếng Việt (applies at restart).' } ]}
],
helpTab: { id:'help', en:'Help', vi:'Trợ giúp', groups:[
 { id:'help', en:'Help', vi:'Trợ giúp', items:[
  { id:'SH-HELP-01', en:'User guide', vi:'Hướng dẫn sử dụng', icon:'user-guide', size:'L', key:'F1', step:'U2.4', does:'Open the user guide.' },
  { id:'SH-HELP-02', en:'Keyboard shortcuts', vi:'Phím tắt', icon:'shortcuts', size:'S', step:'U2.4', does:'Searchable shortcut table (SH-17).' },
  { id:'SH-HELP-03', en:'Command reference', vi:'Danh sách lệnh', icon:'command-reference', size:'S', step:'U2.4', does:'Commands and aliases per workspace.' },
  { id:'SH-HELP-04', en:'About DCAD One', vi:'Giới thiệu DCAD One', icon:'info', size:'S', step:'U2.4', does:'Version, licences.' },
  { id:'SH-HELP-05', en:'Welcome page', vi:'Trang chào mừng', icon:'welcome', size:'S', step:'U2.5', does:'Reopens the Welcome page (SH-19).' } ]} ]},
backstage: [
 { id:'SH-FILE-01', en:'Info', vi:'Thông tin', icon:'info', step:'U2.5' },
 { id:'SH-FILE-02', en:'New', vi:'Mới', icon:'project-new', step:'U2.5' },
 { id:'SH-FILE-03', en:'Open', vi:'Mở', icon:'open', step:'U2.5' },
 { id:'SH-FILE-04', en:'Recent', vi:'Gần đây', icon:'recent', step:'U2.5' },
 '-',
 { id:'SH-FILE-05', en:'Save', vi:'Lưu', icon:'save', step:'U2.5' },
 { id:'SH-FILE-06', en:'Save as', vi:'Lưu thành', icon:'save-as', step:'U2.5' },
 { id:'SH-FILE-07', en:'Close', vi:'Đóng', icon:'close-project', step:'U2.5' },
 '-',
 { id:'SH-FILE-08', en:'Import', vi:'Nhập', icon:'import', step:'M6' },
 { id:'SH-FILE-09', en:'Export', vi:'Xuất', icon:'export', step:'M6' },
 { id:'SH-FILE-10', en:'Print', vi:'In', icon:'print', step:'M6' },
 '-',
 { id:'SH-FILE-11', en:'Settings', vi:'Cài đặt', icon:'settings', step:'U2.5' },
 { id:'SH-FILE-12', en:'Exit', vi:'Thoát', icon:'exit', step:'U2.5' }
],
outputTabs: [ ['Output','Kết quả'], ['DRC','DRC'], ['Find results','Kết quả tìm'], ['Command history','Lịch sử lệnh'] ],
workspaces: [ ['Schematic','Sơ đồ'], ['Harness','Bộ dây'], ['Layout','Bố trí'] ]
};
