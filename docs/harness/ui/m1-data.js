// dcad harness mockup - start data: a small 24 V machine drawn for the mockup so that every harness case is on its pages:
// the main box A30 (a cabinet) with fuses and relays inside, its wall connector X10 (bulkhead, a plug on each side), wires
// that leave it through a gland, an inline connector X20 between two harnesses, a B+ stud and a ground point with several
// ring terminals (the ground point shared by two harnesses), a splice. Port kinds as domain-model.md §5. The schematic pages
// are in m0-schematic.js. The default scenario starts with no harness; "Finished example" has them made.
'use strict';
const START = {
  locations: [
    { code: 'engine_bay', name: 'Engine bay', harness: null },
    { code: 'cabin', name: 'Cabin', harness: null },
    { code: 'chassis', name: 'Chassis', harness: null },
    { code: 'roof', name: 'Roof', harness: null },
  ],
  harnesses: [],
  // ports: kind = connector | stud | ground | terminal | blade | splice; side = a bulkhead port's side of the wall;
  // portLoc = where a port of a device lies when its halves sit in two places (an inline connector)
  devices: [
    { tag: 'A30', desc: 'Main box', loc: 'chassis', ports: {}, isCabinet: true },
    { tag: 'F1', desc: 'Fuse 15 A, work lights', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'F2', desc: 'Fuse 10 A, starting', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'K1', desc: 'Relay, work lights', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'K2', desc: 'Relay, start', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'A2', desc: 'Boom controller', cabinet: 'A30', ports: { X1: 'connector' } },
    { tag: 'X10', desc: 'Wall connector of A30, 12 pins', cabinet: 'A30', ports: { IN: 'connector', OUT: 'connector' },
      side: { IN: 'inside', OUT: 'outside' }, inline: { M: 'IN', F: 'OUT', cavities: 12 } },
    { tag: 'G1', desc: 'Battery 24 V', loc: 'engine_bay', ports: { POS: 'stud', NEG: 'stud' } },
    { tag: 'S1', desc: 'Battery main switch', loc: 'engine_bay', ports: { P: 'stud' } },
    { tag: 'X1', desc: 'B+ stud', loc: 'engine_bay', ports: { P: 'stud' } },
    { tag: 'M1', desc: 'Starter motor', loc: 'engine_bay', ports: { P: 'stud' } },
    { tag: 'GP1', desc: 'Ground point, frame', loc: 'engine_bay', ports: { P: 'ground' } },
    { tag: 'S2', desc: 'Key switch', loc: 'cabin', ports: { X1: 'connector' } },
    { tag: 'S3', desc: 'Work light switch', loc: 'cabin', ports: { X1: 'connector' } },
    { tag: 'X20', desc: 'Inline connector chassis / roof, DT 4-way', ports: { M: 'connector', F: 'connector' }, portLoc: { M: 'chassis', F: 'roof' },
      inline: { M: 'M', F: 'F', cavities: 4 }, isInline: true },
    { tag: 'E1', desc: 'Work light front', loc: 'roof', ports: { X1: 'connector' } },
    { tag: 'E2', desc: 'Work light rear', loc: 'roof', ports: { X1: 'connector' } },
    { tag: 'SP1', desc: 'Splice, lamp grounds', loc: 'roof', ports: { S: 'splice' } },
    { tag: 'B1', desc: 'Boom angle sensor', loc: 'chassis', ports: { X1: 'connector' } },
  ],
  // number, from, to (TAG:PORT.PIN), colour, size mm², signal, the gland it passes (drawn on the schematic). A wire through X10 or X20 is drawn on the schematic as one
  // line through the connector; it is two or three wires with one number (a run, D-H42).
  wires: [
    ['1', 'G1:POS.1', 'S1:P.1', 'RD', 35, 'BAT+'], ['2', 'S1:P.2', 'X1:P.1', 'RD', 35, 'BAT+'], ['3', 'X1:P.1', 'M1:P.30', 'RD', 35, 'BAT+'],
    ['4', 'X1:P.1', 'F1:P.1', 'RD', 6, 'BAT+', 'PG16'], ['5', 'F1:P.1', 'F2:P.1', 'RD', 4, 'BAT+'],
    ['6', 'G1:NEG.1', 'GP1:P.3', 'BK', 35, 'GND'], ['7', 'M1:P.31', 'GP1:P.2', 'BK', 35, 'GND'],
    ['8', 'F2:P.2', 'K2:P.30', 'RD', 2.5, ''], ['9', 'K2:P.87', 'M1:P.50', 'YE', 2.5, 'START', 'PG11'],
    ['10', 'F2:P.2', 'X10:IN.1', 'RD', 1, 'KL30'], ['10', 'X10:OUT.1', 'S2:X1.1', 'RD', 1, 'KL30'],
    ['11', 'S2:X1.2', 'X10:OUT.2', 'YE', 1, 'START_REQ'], ['11', 'X10:IN.2', 'K2:P.86', 'YE', 1, 'START_REQ'],
    ['12', 'K2:P.85', 'X10:IN.3', 'BK', 1, 'GND'], ['12', 'X10:OUT.3', 'GP1:P.1', 'BK', 1, 'GND'],
    ['13', 'F1:P.2', 'K1:P.30', 'RD', 2.5, ''],
    ['14', 'F1:P.2', 'X10:IN.4', 'RD', 1, 'WL_FEED'], ['14', 'X10:OUT.4', 'S3:X1.1', 'RD', 1, 'WL_FEED'],
    ['15', 'S3:X1.2', 'X10:OUT.5', 'WH', 1, 'WL_REQ'], ['15', 'X10:IN.5', 'K1:P.86', 'WH', 1, 'WL_REQ'],
    ['16', 'K1:P.85', 'X10:IN.8', 'BK', 1, 'GND'], ['16', 'X10:OUT.8', 'GP1:P.4', 'BK', 1, 'GND'],
    ['17', 'K1:P.87', 'X10:IN.6', 'WH', 1.5, 'WORKLIGHT_F'], ['17', 'X10:OUT.6', 'X20:M.1', 'WH', 1.5, 'WORKLIGHT_F'], ['17', 'X20:F.1', 'E1:X1.1', 'WH', 1.5, 'WORKLIGHT_F'],
    ['18', 'K1:P.87', 'X10:IN.7', 'WH', 1.5, 'WORKLIGHT_R'], ['18', 'X10:OUT.7', 'X20:M.2', 'WH', 1.5, 'WORKLIGHT_R'], ['18', 'X20:F.2', 'E2:X1.1', 'WH', 1.5, 'WORKLIGHT_R'],
    ['19', 'E1:X1.2', 'SP1:S.1', 'BK', 1.5, 'GND'], ['20', 'E2:X1.2', 'SP1:S.1', 'BK', 1.5, 'GND'],
    ['21', 'SP1:S.1', 'X20:F.3', 'BK', 2.5, 'GND'], ['21', 'X20:M.3', 'GP1:P.5', 'BK', 2.5, 'GND'],
    // the boom angle sensor: a shielded cable W10 from the wall connector X10 to the sensor; inside the box, single wires
    ['22', 'A2:X1.1', 'X10:IN.9', 'BN', 0.5, 'SENS_5V'], ['22', 'X10:OUT.9', 'B1:X1.1', 'BN', 0.5, 'SENS_5V'],
    ['23', 'A2:X1.2', 'X10:IN.10', 'WH', 0.5, 'BOOM_ANGLE'], ['23', 'X10:OUT.10', 'B1:X1.2', 'WH', 0.5, 'BOOM_ANGLE'],
    ['24', 'A2:X1.3', 'X10:IN.11', 'GN', 0.5, 'SENS_GND'], ['24', 'X10:OUT.11', 'B1:X1.3', 'GN', 0.5, 'SENS_GND'],
    ['25', 'A2:X1.4', 'X10:IN.12', 'BK', 0.5, 'SHIELD'], ['25', 'X10:OUT.12', 'B1:X1.4', 'SH', 0.5, 'SHIELD'],
  ],
  // a cable groups pieces of wires as its cores (D-H24, D-H32, D-H44: the shield is core SH); a piece is named by its number
  // and one of its ends. Its outer diameter is what it adds to a bundle.
  cables: [{ tag: 'W10', name: 'Shielded cable 3 × 0.5 mm² + shield', od: 5.8, pieces: [['22', 'X10:OUT.9'], ['23', 'X10:OUT.10'], ['24', 'X10:OUT.11'], ['25', 'X10:OUT.12']] }],
};
// scenario "Finished example": the harnesses an engineer would make for this machine
const EXAMPLE = {
  harnesses: [
    { id: 'h1', tag: 'A30-W', name: 'Main box wiring', pn: 'M24-A30-W', topology: false, cabinet: 'A30', color: '#e67700' },
    { id: 'h2', tag: 'W1', name: 'Engine harness', pn: 'M24-W1', topology: true, cabinet: null, color: '#1f6feb' },
    { id: 'h3', tag: 'W2', name: 'Chassis and cabin harness', pn: 'M24-W2', topology: true, cabinet: null, color: '#2b8a3e' },
    { id: 'h4', tag: 'W3', name: 'Roof harness', pn: 'M24-W3', topology: true, cabinet: null, color: '#7048e8' },
  ],
  defaults: { engine_bay: 'h2', chassis: 'h3', cabin: 'h3', roof: 'h4' },
};
const HARNESS_COLORS = ['#1f6feb', '#2b8a3e', '#7048e8', '#e67700', '#0c8599', '#c2255c', '#5c940d', '#d9480f']; // red last: red dashed = between harnesses
