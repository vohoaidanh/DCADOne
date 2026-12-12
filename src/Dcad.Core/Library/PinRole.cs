// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>ADR 0023 §2: what a pin carries (power, ground, signal, CAN-H …) - not a piece of the part, which is a function.</summary>
public enum PinRole
{
    Signal,
    Power,
    Ground,
    CanH,
    CanL,
    LinBus,
    Shield,
    NotConnected,
    Other,
}
