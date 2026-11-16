// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Replaces the color table with a preset, or merges the preset's missing codes into it.</summary>
public sealed record ApplyColorPreset(string Preset, bool ReplaceExisting) : DocumentCommand
{
    public override string Description => $"Apply color preset {Preset}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Preset}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (ColorPresets.Find(Preset) is not { } preset)
        {
            return CommandResult.Failure("PRESET_UNKNOWN", $"Color preset '{Preset}' does not exist.", $"preset:{Preset}");
        }

        if (ReplaceExisting)
        {
            return CommandResult.Success(document with { ColorTable = preset, Settings = document.Settings with { ColorPreset = Preset } });
        }

        var table = document.ColorTable;
        foreach (var color in preset.Values.Where(c => !table.ContainsKey(c.Code)))
        {
            table = table.Add(color.Code, color);
        }

        return CommandResult.Success(document with { ColorTable = table });
    }
}
