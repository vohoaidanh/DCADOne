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

/// <summary>Reads and writes one library page template file (CR-34): <c>{ formatVersion, template }</c>, the template in the
/// form the project file uses for its own.</summary>
public static class TemplateFile
{
    public static byte[] Write(SheetTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return DcadJson.Serialize(new TemplateFileDto
        {
            FormatVersion = ProjectDocument.CurrentFormatVersion,
            Template = SheetTemplateMapper.ToDto(template with { SourceLibrary = null }),
        });
    }

    /// <exception cref="ProjectFormatException">The file is malformed or from a newer dcad.</exception>
    public static SheetTemplate Read(byte[] utf8, string path, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        ArgumentNullException.ThrowIfNull(path);
        var files = new Dictionary<string, JsonNode> { [path] = ProjectFormat.Parse(path, utf8) };
        (migrations ?? MigrationRunner.Default).Migrate(files);
        try
        {
            var dto = files[path].Deserialize<TemplateFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
            return SheetTemplateMapper.FromDto(dto.Template);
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
