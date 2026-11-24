// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Adds or replaces a sheet frame.</summary>
public sealed record SetPlotFrame(PlotFrame Frame) : DocumentCommand
{
    public override string Description => $"Set plot frame {Frame.Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Frame.Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (FrameValidator.Validate(Frame) is [var invalid, ..])
        {
            return CommandResult.Failure("TEMPLATE_INVALID", invalid.Message, invalid.Subject);
        }

        return CommandResult.Success(document with { PlotFrames = document.PlotFrames.SetItem(Frame.Id, Frame) });
    }
}
