// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Removes a sheet frame that no sheet uses and that is not the default.</summary>
public sealed record RemovePlotFrame(string PlotFrameId) : DocumentCommand
{
    public override string Description => $"Remove sheet frame {PlotFrameId}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{PlotFrameId}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.PlotFrames.ContainsKey(PlotFrameId))
        {
            return CommandErrors.NotFound("Template", PlotFrameId);
        }

        if (document.Sheets.Values.Any(s => s.PlotFrameId == PlotFrameId))
        {
            return CommandResult.Failure("TEMPLATE_IN_USE", $"Template '{PlotFrameId}' is used by sheets.", $"frame:{PlotFrameId}");
        }

        return document.Settings.DefaultPlotFrameId == PlotFrameId
            ? CommandResult.Failure("TEMPLATE_IS_DEFAULT", $"Template '{PlotFrameId}' is the project default.", $"frame:{PlotFrameId}")
            : CommandResult.Success(document with { PlotFrames = document.PlotFrames.Remove(PlotFrameId) });
    }
}
