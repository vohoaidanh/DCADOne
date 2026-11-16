// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>Changes a device tag; connector tags that follow the default pattern are renamed too.</summary>
public sealed record RenameDeviceTag(DeviceId DeviceId, string NewTag) : DocumentCommand
{
    public override string Description => $"Rename device to {NewTag}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{NewTag}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(DeviceId, out var old))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        var device = DocumentEdits.RetagConnectors(old with { Tag = NewTag.Trim() }, old.Tag);
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, device) });
    }
}
