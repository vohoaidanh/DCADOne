// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json.Nodes;

namespace Dcad.IO.Project.Library;

/// <summary>
/// CR-35: the plot frame was called a sheet template. A project written before the rename keeps its frames under
/// <c>sheetTemplates</c>, the default under <c>settings.defaultSheetTemplateId</c> and a page's frame under <c>template</c>; they
/// are read into the new keys once, when the file is parsed. Nothing writes the old names (no migrator, CR-04).
/// </summary>
internal static class LegacyPlotFrames
{
    /// <summary>Renames the old keys of <paramref name="node"/> in place; true when it changed anything.</summary>
    public static bool Upgrade(string path, JsonNode node)
    {
        var changed = false;
        if (node is not JsonObject root)
        {
            return false;
        }

        if (path == ProjectLayout.ProjectFile)
        {
            changed |= Rename(root, "sheetTemplates", "plotFrames");
            if (root["settings"] is JsonObject settings)
            {
                changed |= Rename(settings, "defaultSheetTemplateId", "defaultPlotFrameId");
            }
        }
        else if (ProjectLayout.Classify(path) == ProjectFileKind.Sheet)
        {
            changed |= Rename(root, "template", "plotFrame");
        }

        return changed;
    }

    private static bool Rename(JsonObject owner, string from, string to)
    {
        if (owner.ContainsKey(to) || !owner.ContainsKey(from))
        {
            return false;
        }

        var value = owner[from];
        owner.Remove(from);
        owner[to] = value;
        return true;
    }
}
