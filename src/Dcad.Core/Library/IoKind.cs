// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Kind of ECU / controller I/O channel.</summary>
public enum IoKind
{
    DigitalIn,
    AnalogInVoltage,
    AnalogInCurrent,
    AnalogInResistive,
    FrequencyIn,
    HighSideOut,
    LowSideOut,
    HalfBridgeOut,
    PwmOut,
    AnalogOut,
    SensorSupply,
    SensorGround,
    PowerIn,
    GroundIn,
    Can,
    CanFd,
    Lin,
    Ethernet,
    Other,
}
