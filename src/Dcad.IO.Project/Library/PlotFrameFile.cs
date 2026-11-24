// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Mapping;
using Dcad.IO.Project.Migrations;

namespace Dcad.IO.Project.Library;

/// <summary>Reads and writes one library plot frame file (CR-34 / CR-35): <c>{ formatVersion, plotFrame }</c>, the plot frame in the
/// form the project file uses for its own.</summary>
public static class PlotFrameFile
{
    public static byte[] Write(PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return DcadJson.Serialize(new PlotFrameFileDto
        {
            FormatVersion = ProjectDocument.CurrentFormatVersion,
            PlotFrame = PlotFrameMapper.ToDto(frame with { SourceLibrary = null }),
        });
    }

    /// <exception cref="ProjectFormatException">The file is malformed or from a newer dcad.</exception>
    public static PlotFrame Read(byte[] utf8, string path, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        ArgumentNullException.ThrowIfNull(path);
        var files = new Dictionary<string, JsonNode> { [path] = LegacyPlotFrames.UpgradeFile(ProjectFormat.Parse(path, utf8)) };
        (migrations ?? MigrationRunner.Default).Migrate(files);
        try
        {
            var dto = files[path].Deserialize<PlotFrameFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
            return PlotFrameMapper.FromDto(dto.PlotFrame);
        }
        catch (JsonException ex)
        {
            throw ProjectFormatException.FromJson(path, ex);
        }
        catch (NotSupportedException ex)
        {
            throw new ProjectFormatException(path, ex.Message, ex);
        }
    }
}
