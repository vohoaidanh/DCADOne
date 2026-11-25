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

/// <summary>Reads and writes one library title block file (CR-35 step 7): <c>{ formatVersion, titleBlock }</c>, the block in the form a
/// plot frame holds its copy in.</summary>
public static class TitleBlockFile
{
    public static byte[] Write(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return DcadJson.Serialize(new TitleBlockFileDto
        {
            FormatVersion = ProjectDocument.CurrentFormatVersion,
            TitleBlock = PlotFrameMapper.BlockToDto(block),
        });
    }

    /// <exception cref="ProjectFormatException">The file is malformed or from a newer dcad.</exception>
    public static TitleBlock Read(byte[] utf8, string path, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        ArgumentNullException.ThrowIfNull(path);
        var files = new Dictionary<string, JsonNode> { [path] = ProjectFormat.Parse(path, utf8) };
        (migrations ?? MigrationRunner.Default).Migrate(files);
        try
        {
            var dto = files[path].Deserialize<TitleBlockFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
            return PlotFrameMapper.BlockFromDto(dto.TitleBlock);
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
