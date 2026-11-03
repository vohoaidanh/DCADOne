// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core.Library;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Mapping;
using Dcad.IO.Project.Migrations;

namespace Dcad.IO.Project.Library;

/// <summary>Reads and writes one library symbol file (same format in projects and libraries).</summary>
public static class SymbolFile
{
    public static byte[] Write(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return DcadJson.Serialize(SymbolMapper.ToDto(symbol));
    }

    /// <exception cref="ProjectFormatException">The file is malformed or from a newer dcad.</exception>
    public static LibrarySymbol Read(byte[] utf8, string path, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        ArgumentNullException.ThrowIfNull(path);
        var files = new Dictionary<string, JsonNode> { [path] = ProjectFormat.Parse(path, utf8) };
        (migrations ?? MigrationRunner.Default).Migrate(files);
        try
        {
            var dto = files[path].Deserialize<SymbolFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
            return SymbolMapper.FromDto(dto);
        }
        catch (JsonException ex)
        {
            throw ProjectFormatException.FromJson(path, ex);
        }
        catch (InvalidDataException ex)
        {
            throw new ProjectFormatException(path, ex.Message, ex);
        }
    }
}
