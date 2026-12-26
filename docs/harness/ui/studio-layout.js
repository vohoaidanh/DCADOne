// Harness Studio: WHERE every function stands, and nothing else (owner 2026-12-26: "ta phải thiết kế để sau này thay đổi vị trí và hiển thị được đơn
// giản"). What a function does, its words, its picture and when it can run are in studio-menu.js, by the same name. To move one, move its
// name here; to show it in one more place, write its name there too; to put it away, take its name out. No other file changes.
//   'tidy'              its picture, its words in the hint (in a menu: picture and words)
//   ['tidy', 'Tidy']    with these words; ['tidy', 'Tidy', 'broom'] with this picture too
//   '-'                 a line between
//   '*cover'            every tool of that family, an add-on's too; '*show' and '*print': every thing to show, every print not named elsewhere
// Rule (D-H81): each function is in exactly one menu; the bar, the tray, the small bar, the right button and the keys are short cuts to it.
// node check-features.mjs says when a name is wrong, missing or in two menus.
'use strict';
const LAYOUT = {
  menus: [
    { id: 'home', title: 'Home', groups: [
      ['Undo', ['undo', 'redo']],
      ['Select', ['select', 'selectAll', 'selectSame', 'selectKind']],
      ['Change', ['properties', 'delete']],
      ['Layout', ['turnLeft', 'turnRight', 'tool:bend', 'bendHere', 'straighten', 'tidy']]] },
    { id: 'insert', title: 'Insert', groups: [
      ['Harness', ['bundle', 'tool:cut', 'tool:inline', 'cutHere', 'tool:gland']],
      ['Protection', ['*cover', 'protection']],
      ['On the bundles', ['*attach']],
      ['Tables on the sheet', ['*table', 'sheetMore', 'sheetLess', 'sheetAuto']]] },
    { id: 'harness', title: 'Harness', groups: [
      ['New', ['newHarness', 'genAll']],
      ['This harness', ['settings', 'rename', 'colour', 'merge', 'deleteHarness']],
      ['Its parts', ['addWired', 'moveTo', 'autoFill', 'rechoose', 'todo']],
      ['The whole machine', ['overview', 'schematic', 'nextHarness', 'prevHarness']]] },
    { id: 'wiring', title: 'Wiring', groups: [
      ['Wires', ['wireFind', 'wireAll', 'wireSame', 'wireSize', 'wireColour', 'wireType', 'wireTerm']],
      ['Lengths', ['lengths', 'lengthOf', 'lenTable', 'tool:measure']],
      ['Branches', ['branch']],
      ['Lines of marked wires', ['wireLine', 'markPart', 'markHarness', 'markEach', 'markClear']]] },
    { id: 'view', title: 'View', groups: [
      ['Zoom', ['fit']],
      ['Shown on the drawing', ['show:tables', 'tableOf', 'columns', '*show', 'hideKind', 'showAll', 'showNone']],
      ['Wire sizes', ['mm2', 'awg']]] },
    { id: 'output', title: 'Output', groups: [
      ['Sheet', ['paper', 'sheets', 'titleBlock']],
      ['Print and export', ['print:drawing', '*print', 'printMarked', 'printOverview', 'printAll']]] },
  ],
  bar: [['show:tables', 'Tables'], ['lenTable', 'Lengths', 'straighten'], ['tidy', 'Tidy'], 'fit', ['print:drawing', 'Print', 'print']], // above the drawing
  tray: [['select', 'Select'], ['bundle', 'Bundle'], '-', ['*cut', 'Cut'], ['tool:bend', 'Bend'], ['tool:measure', 'Measure'], '-', ['*cover', 'Protect'], ['*attach', 'Attach'], '-', ['*table', 'Table']], // on the drawing, what is held in the hand
  small: { // the small bar beside what is selected: only what can run now
    part: [['properties', 'Properties'], 'markPart', ['tableOf', 'Table'], 'turnLeft', 'turnRight', 'delete'],
    bundle: [['properties', 'Properties'], 'lengthOf', 'protection', 'cutHere', 'turnLeft', 'turnRight', 'delete'],
    bundles: [['protection', 'Protection'], 'delete'],
    endTable: [['properties', 'Properties'], 'columns', 'delete'], // the table beside a part
    corner: ['straighten', 'delete'], // of a bundle
    breakout: ['turnLeft', 'turnRight', 'delete'],
    wires: [['wireSize', 'Size'], ['wireColour', 'Colour'], ['wireType', 'Type'], ['wireTerm', 'Terminal'], ['wireSame', 'Alike'], 'wireLine', ['properties', 'Properties']], // one or many
    protection: ['selectSame', 'protection', 'hideKind', 'delete'],
    thing: ['selectSame', 'hideKind', 'delete'],
    sheetTable: ['sheetLess', 'sheetMore', 'sheetAuto', 'delete'],
  },
  right: { // the right button: it selects what is under it, then only what can run now
    page: ['fit', 'selectAll', 'tidy', 'show:tables', 'showAll', '-', 'settings'],
    harness: ['settings', 'rename', 'colour', ['markHarness', 'Lines of all its wires'], 'schematic', 'print:drawing', 'merge', '-', 'deleteHarness'],
    part: ['properties', ['tableOf', 'Its table on the drawing'], ['markPart', 'Lines of its wires'], ['schematic', 'Show on the schematic'], 'branch', 'moveTo', '-', 'delete'],
    endTable: ['properties', ['markPart', 'Lines of its wires'], 'columns', '-', 'delete'],
    corner: ['straighten', '-', 'delete'],
    breakout: ['turnLeft', 'turnRight', '-', 'delete'],
    wires: ['properties', ['wireSize', 'Size'], ['wireColour', 'Colour'], ['wireType', 'Type'], ['wireTerm', 'Terminal'], '-', ['wireSame', 'All like it'], 'wireLine'],
    bundle: ['properties', ['lengthOf', 'Length…'], ['protection', 'Protection…'], ['cutHere', 'Cut the harness here…'], ['bendHere', 'Corner in the middle'], 'straighten', '-', 'delete'],
    bundles: [['protection', 'Protection…'], '-', 'delete'],
    protection: ['properties', 'selectSame', ['protection', 'Another protection…'], 'hideKind', '-', 'delete'],
    thing: ['properties', 'selectSame', 'hideKind', '-', 'delete'],
    sheetTable: [['sheetMore', 'One column more'], ['sheetLess', 'One column fewer'], ['sheetAuto', 'Back to where there is room'], '-', 'delete'],
  },
  keys: { 'Ctrl+Z': 'undo', 'Ctrl+Y': 'redo', 'Ctrl+A': 'selectAll', 'Del': 'delete', 'V': 'select', 'R': 'turnRight', 'Shift+R': 'turnLeft', 'B': 'bundle', 'C': 'tool:cut', 'M': 'tool:measure', 'I': 'tool:tab:bom', 'A': 'autoFill', 'L': 'lengths', 'Shift+L': 'lenTable', 'W': 'wireFind',
    'F': 'fit', 'T': 'show:tables', 'H': 'show:marks', 'S': '>view', 'P': 'print:drawing', 'O': 'overview', 'F2': 'rename', 'PageDown': 'nextHarness', 'PageUp': 'prevHarness' }, // '>view' opens a menu
};
