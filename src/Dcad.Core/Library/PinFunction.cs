// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Electrical function of a pin.</summary>
public enum PinFunction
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
