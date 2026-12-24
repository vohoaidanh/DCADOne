// dcad harness mockup M1 - start data: samples/machine-24v.dcad (devices, wires) with the locations, cabinet A30 and
// harnesses of docs/harness/acceptance.md (scenario "Finished example"; the default scenario starts with none). Port kinds are the mockup's choice per device (domain-model.md §5).
'use strict';
const START = {
  locations: [
    { code: 'engine_bay', name: 'Engine bay', harness: null },
    { code: 'cabin', name: 'Cabin', harness: null },
    { code: 'chassis', name: 'Chassis', harness: null },
    { code: 'roof', name: 'Roof', harness: null },
    { code: 'rear', name: 'Rear', harness: null },
  ],
  // the schematic is done (step 1 of workflow.md); no harness is made yet
  harnesses: [],
  // ports: kind = connector | stud | ground | terminal | blade; side for a bulkhead's ports
  devices: [
    { tag: 'A1', desc: 'Machine controller', loc: 'cabin', ports: { X1: 'connector', X2: 'connector' } },
    { tag: 'A30', desc: 'Cabinet', loc: 'cabin', ports: {}, isCabinet: true },
    { tag: 'B1', desc: 'Hydraulic pressure', loc: 'chassis', ports: { X1: 'connector' } },
    { tag: 'E1', desc: 'Work light front', loc: 'roof', ports: { X1: 'connector' } },
    { tag: 'E2', desc: 'Work light rear', loc: 'roof', ports: { X1: 'connector' } },
    { tag: 'E3', desc: 'Beacon', loc: 'roof', ports: { X1: 'connector' } },
    { tag: 'F1', desc: 'Main fuse', loc: 'engine_bay', ports: { P: 'stud' } },
    { tag: 'F2', desc: 'Controller supply', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'F3', desc: 'Safety circuit', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'F4', desc: 'Lights and beacon', cabinet: 'A30', ports: { P: 'blade' } },
    { tag: 'G1', desc: 'Batteries 2 x 12 V', loc: 'engine_bay', ports: { NEG: 'stud', POS: 'stud' } },
    { tag: 'G2', desc: 'Alternator', loc: 'engine_bay', ports: { B: 'stud', X1: 'connector' } },
    { tag: 'GP1', desc: 'Chassis ground', ports: { P: 'ground' } },
    { tag: 'H1', desc: 'Horn', loc: 'engine_bay', ports: { P: 'blade' } },
    { tag: 'K1', desc: 'Start relay', cabinet: 'A30', ports: { P: 'connector' } },
    { tag: 'K2', desc: 'Beacon relay', cabinet: 'A30', ports: { P: 'connector' } },
    { tag: 'K3', desc: 'Safety relay', cabinet: 'A30', ports: { P: 'terminal' } },
    { tag: 'M1', desc: 'Starter', loc: 'engine_bay', ports: { P: 'stud', S: 'stud' } },
    { tag: 'S1', desc: 'Battery main switch', loc: 'engine_bay', ports: { P: 'stud' } },
    { tag: 'S2', desc: 'Ignition switch', loc: 'cabin', ports: { P: 'connector' } },
    { tag: 'S3', desc: 'Work light switch', loc: 'cabin', ports: { X1: 'connector' } },
    { tag: 'S4', desc: 'Emergency stop', loc: 'cabin', ports: { X1: 'connector' } },
    { tag: 'X10', desc: 'Bulkhead connector A30, 12 pins', cabinet: 'A30', ports: { IN: 'connector', OUT: 'connector' },
      side: { IN: 'inside', OUT: 'outside' }, inline: { M: 'IN', F: 'OUT', cavities: 12 } },
    { tag: 'Y1', desc: 'Boom up', loc: 'chassis', ports: { X1: 'connector' } },
    { tag: 'Y2', desc: 'Boom down', loc: 'chassis', ports: { X1: 'connector' } },
  ],
  // number, from, to (TAG:PORT.PIN), colour, size mm², signal
  wires: [
    ['1', 'G1:POS.1', 'S1:P.1', 'RD', 70, ''], ['2', 'S1:P.2', 'F1:P.1', 'RD', 70, ''], ['3', 'F1:P.2', 'M1:P.30', 'RD', 70, 'BAT+'],
    ['4', 'G2:B.B+', 'F1:P.2', 'RD', 16, 'BAT+'], ['5', 'G1:NEG.1', 'GP1:P.1', 'BN', 70, ''], ['6', 'F1:P.2', 'F2:P.1', 'RD', 6, 'BAT+'],
    ['7', 'F1:P.2', 'S2:P.30', 'RD', 2.5, 'BAT+'], ['8', 'S2:P.50', 'K1:P.86', 'YE', 1, 'START_REQ'], ['9', 'K1:P.85', 'GP1:P.1', 'BN', 1, ''],
    ['10', 'F1:P.2', 'K1:P.30', 'RD', 4, 'BAT+'], ['11', 'K1:P.87', 'M1:S.50', 'YE', 4, 'START'], ['12', 'M1:P.31', 'GP1:P.1', 'BN', 70, ''],
    ['20', 'F2:P.2', 'A1:X1.1', 'RD', 2.5, 'ECU+'], ['21', 'F2:P.2', 'K3:P.13', 'RD', 2.5, 'ECU+'], ['22', 'K3:P.14', 'A1:X1.2', 'RD', 2.5, 'ACT+'],
    ['23', 'A1:X1.3', 'GP1:P.2', 'BN', 2.5, ''], ['24', 'A1:X1.4', 'GP1:P.2', 'BN', 2.5, ''], ['25', 'S2:P.15', 'A1:X1.5', 'GN', 0.75, 'KL15'],
    ['26', 'F2:P.2', 'S3:X1.1', 'RD', 0.75, 'ECU+'], ['27', 'S3:X1.2', 'A1:X1.27', 'WH', 0.75, 'WORKLIGHT_REQ'],
    ['28', 'A1:X2.9', 'B1:X1.1', 'OG', 0.5, 'SUP5V'], ['29', 'B1:X1.2', 'A1:X2.1', 'VT', 0.5, 'PRESSURE'], ['30', 'B1:X1.3', 'A1:X2.11', 'BU', 0.5, 'SGND'],
    ['40', 'A1:X1.6', 'Y1:X1.1', 'GY', 1, 'BOOM_UP'], ['41', 'A1:X1.7', 'Y2:X1.1', 'GY', 1, 'BOOM_DOWN'],
    ['42', 'A1:X1.8', 'E1:X1.1', 'WH', 1.5, 'WORKLIGHT_F'], ['43', 'A1:X1.9', 'E2:X1.1', 'WH', 1.5, 'WORKLIGHT_R'],
    ['44', 'Y1:X1.2', 'GP1:P.3', 'BN', 1, ''], ['45', 'Y2:X1.2', 'GP1:P.3', 'BN', 1, ''], ['46', 'E1:X1.2', 'GP1:P.3', 'BN', 1.5, ''],
    ['47', 'E2:X1.2', 'GP1:P.3', 'BN', 1.5, ''], ['48', 'F4:P.2', 'K2:P.86', 'RD', 0.75, 'LIGHT+'], ['49', 'K2:P.85', 'A1:X1.18', 'PK', 0.75, 'BEACON_ON'],
    ['60', 'F1:P.2', 'F3:P.1', 'RD', 1.5, 'BAT+'], ['61', 'F1:P.2', 'F4:P.1', 'RD', 6, 'BAT+'], ['62', 'F3:P.2', 'K3:P.A1', 'RD', 1, 'SAFETY+'],
    ['63', 'K3:P.A2', 'GP1:P.4', 'BN', 1, ''], ['64', 'K3:P.S11', 'S4:X1.11', 'YE', 0.75, 'ESTOP_CH1'], ['65', 'S4:X1.12', 'K3:P.S12', 'YE', 0.75, 'ESTOP_CH1'],
    ['66', 'K3:P.S21', 'S4:X1.21', 'GN', 0.75, 'ESTOP_CH2'], ['67', 'S4:X1.22', 'K3:P.S22', 'GN', 0.75, 'ESTOP_CH2'],
    ['68', 'F4:P.2', 'K2:P.30', 'RD', 1.5, 'LIGHT+'], ['69', 'K2:P.87', 'E3:X1.1', 'OG', 1, 'BEACON'], ['70', 'E3:X1.2', 'GP1:P.4', 'BN', 1, ''],
    ['71', 'A1:X1.10', 'H1:P.1', 'VT', 1, 'HORN'], ['72', 'H1:P.2', 'GP1:P.4', 'BN', 1, ''],
  ],
};
// scenario "Finished example": the harnesses and location defaults of acceptance.md, as an engineer would have made them
const EXAMPLE = {
  harnesses: [
    { id: 'h1', tag: 'W1', name: 'Engine bay harness', pn: 'M24-W1', topology: true, cabinet: null, color: '#d9480f' },
    { id: 'h2', tag: 'W2', name: 'Cabin harness', pn: 'M24-W2', topology: true, cabinet: null, color: '#1f6feb' },
    { id: 'h3', tag: 'W3', name: 'Chassis and roof harness', pn: 'M24-W3', topology: true, cabinet: null, color: '#2b8a3e' },
    { id: 'h4', tag: 'A30-W', name: 'Cabinet A30 wiring', pn: 'M24-A30-W', topology: false, cabinet: 'A30', color: '#7048e8' },
  ],
  defaults: { engine_bay: 'h1', cabin: 'h2', chassis: 'h3', roof: 'h3' },
};
const HARNESS_COLORS = ['#1f6feb', '#2b8a3e', '#7048e8', '#e67700', '#0c8599', '#c2255c', '#5c940d', '#d9480f']; // red last: red dashed = between harnesses
