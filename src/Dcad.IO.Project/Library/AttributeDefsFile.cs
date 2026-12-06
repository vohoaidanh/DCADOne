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
            defs.Add(FromDto(a));
        }

        return defs;
    }

    /// <exception cref="JsonException">The definition has no key or an unknown type.</exception>
    internal static AttributeDef FromDto(AttributeDefDto a)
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
        var quantity = a.Quantity ?? (Quantities.TryGetByUnit(a.Unit, out var byUnit) ? byUnit.Id : null);
        return new AttributeDef(LegacyAttributes.Key(a.Key), kind)
        {
            Quantity = string.IsNullOrWhiteSpace(quantity) ? null : quantity,
            DisplayUnit = string.IsNullOrWhiteSpace(a.DisplayUnit) ? null : a.DisplayUnit,
            Names = ValueDictionary.Create(a.Names),
            Categories = [.. a.Categories.Select(ProductGroupId.Parse)],
            Required = a.Required,
            Choices = [.. a.Choices],
        };
    }

    internal static AttributeDefDto ToDto(AttributeDef d) => new()
    {
        Key = d.Key,
        Type = d.Kind switch { AttributeKind.Number => "number", AttributeKind.Choice => "choice", _ => "text" },
        Quantity = d.Quantity,
        DisplayUnit = d.DisplayUnit,
        Names = d.Names.OrderBy(n => n.Key, StringComparer.Ordinal).ToDictionary(n => n.Key, n => n.Value),
        Categories = [.. d.Categories.Select(c => c.Value)],
        Required = d.Required,
        Choices = [.. d.Choices],
    };
}
