// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;

namespace Dcad.IO.Project.Library;

/// <summary>
/// <c>attribute-defs.json</c> at the root of a library (CORE-B7, PE-09): the attribute definitions it brings. A source
/// may carry its own file; <see cref="LibraryStore"/> merges them by key, the highest-priority source first.
/// </summary>
public static class AttributeDefsFile
{
    /// <exception cref="JsonException">The file is not a valid attribute definitions file.</exception>
    public static IReadOnlyList<AttributeDef> Read(byte[] bytes, string path)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var dto = ProjectFormat.Parse(path, bytes).Deserialize<AttributeDefsFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
        var defs = new List<AttributeDef>();
        foreach (var a in dto.Attributes)
        {
            if (string.IsNullOrWhiteSpace(a.Key))
            {
                throw new JsonException("An attribute has no key.");
            }

            var kind = a.Type switch
            {
                "number" => AttributeKind.Number,
                "text" => AttributeKind.Text,
                "choice" => AttributeKind.Choice,
                _ => throw new JsonException($"Attribute '{a.Key}' has the unknown type '{a.Type}' (number, text or choice)."),
            };
            defs.Add(new AttributeDef(a.Key, kind)
            {
                Unit = string.IsNullOrWhiteSpace(a.Unit) ? null : a.Unit,
                Names = ValueDictionary.Create(a.Names),
                Categories = [.. a.Categories.Select(PartCategory.Parse)],
                Required = a.Required,
                Choices = [.. a.Choices],
            });
        }

        return defs;
    }
}
