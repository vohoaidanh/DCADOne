// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

internal static class DeviceFunctionErrors
{
    public static CommandResult HasPart(Device device) =>
        CommandResult.Failure("FUNCTION_DEVICE_HAS_PART", $"Device '{device.Tag}' has a part; its functions are the part's.", $"device:{device.Id}");
}
