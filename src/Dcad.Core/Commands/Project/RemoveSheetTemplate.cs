// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Removes a sheet template that no sheet uses and that is not the default.</summary>
public sealed record RemoveSheetTemplate(string TemplateId) : DocumentCommand
{
    public override string Description => $"Remove sheet template {TemplateId}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{TemplateId}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.SheetTemplates.ContainsKey(TemplateId))
        {
            return CommandErrors.NotFound("Template", TemplateId);
        }

        if (document.Sheets.Values.Any(s => s.TemplateId == TemplateId))
        {
            return CommandResult.Failure("TEMPLATE_IN_USE", $"Template '{TemplateId}' is used by sheets.", $"template:{TemplateId}");
        }

        return document.Settings.DefaultSheetTemplateId == TemplateId
            ? CommandResult.Failure("TEMPLATE_IS_DEFAULT", $"Template '{TemplateId}' is the project default.", $"template:{TemplateId}")
            : CommandResult.Success(document with { SheetTemplates = document.SheetTemplates.Remove(TemplateId) });
    }
}
