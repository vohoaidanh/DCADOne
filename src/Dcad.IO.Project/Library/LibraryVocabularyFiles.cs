// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Mapping;

namespace Dcad.IO.Project.Library;

/// <summary>ADR 0023 §2: <c>functions/&lt;namespace&gt;.json</c> - the function types a library brings.</summary>
public static class FunctionTypesFile
{
    /// <exception cref="JsonException">The file is not a valid function types file.</exception>
    public static IReadOnlyList<FunctionDefinition> Read(byte[] utf8, string path)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        return FromDto(ProjectFormat.Parse(path, utf8).Deserialize<FunctionTypesFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty."));
    }

    internal static IReadOnlyList<FunctionDefinition> FromDto(FunctionTypesFileDto dto) =>
        [.. dto.Functions.Select(f => new FunctionDefinition
        {
            Id = f.Id,
            Names = Map.Strings(f.Names),
            Points = Map.List(f.Points, p => p),
            Optional = Map.List(f.Optional, p => p),
            MinPoints = f.MinPoints,
            Links = Map.List(f.Links, l => new FunctionLink(l.A, l.B, l.Kind)),
            Properties = Map.List(f.Properties, p => p),
            ShortAll = f.ShortAll ?? false,
            Main = f.Main ?? false,
            Source = f.Source ?? f.Group == "source",
            StartsIn = f.StartsIn,
            Connection = f.Connection,
            Io = f.Io,
            Ext = Map.Strings(f.Ext),
        })];

    public static byte[] Write(IEnumerable<FunctionDefinition> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return DcadJson.Serialize(ToDto(types));
    }

    internal static FunctionTypesFileDto ToDto(IEnumerable<FunctionDefinition> types) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Functions = [.. types.OrderBy(t => t.Id).Select(t => new FunctionTypeDto
        {
            Id = t.Id,
            Names = Map.Strings(t.Names),
            Points = Map.List(t.Points, p => p),
            Optional = Map.List(t.Optional, p => p),
            MinPoints = t.MinPoints,
            Links = Map.List(t.Links, l => new FunctionLinkDto { A = l.A, B = l.B, Kind = l.Kind }),
            Properties = Map.List(t.Properties, p => p),
            ShortAll = Map.Flag(t.ShortAll),
            Main = Map.Flag(t.Main),
            Source = Map.Flag(t.Source),
            StartsIn = t.StartsIn,
            Connection = t.Connection,
            Io = t.Io,
            Ext = Map.Strings(t.Ext),
        })],
    };
}

/// <summary>ADR 0023 §2: <c>product-groups.json</c> - the product groups a library brings (and a project's copies, §3).</summary>
public static class ProductGroupsFile
{
    /// <exception cref="JsonException">The file is not a valid product groups file, or a group has a bad kind.</exception>
    public static IReadOnlyList<ProductGroup> Read(byte[] utf8, string path)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        return FromDto(ProjectFormat.Parse(path, utf8).Deserialize<ProductGroupsFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty."));
    }

    internal static IReadOnlyList<ProductGroup> FromDto(ProductGroupsFileDto dto) =>
        [.. dto.Groups.Select(g => new ProductGroup
        {
            Id = g.Id,
            Names = Map.Strings(g.Names),
            Kind = g.Kind is null ? null
                : PartKind.TryParse(g.Kind, out var kind) ? kind
                : throw new JsonException($"Product group '{g.Id}' has the kind '{g.Kind}', which is not a kind (lower-case letters, digits, '.', '-')."),
            TagPrefix = g.TagPrefix,
            Properties = Map.List(g.Properties, p => p),
            Functions = Map.List(g.Functions, f => f),
            Ext = Map.Strings(g.Ext),
        })];

    public static byte[] Write(IEnumerable<ProductGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return DcadJson.Serialize(ToDto(groups));
    }

    internal static ProductGroupsFileDto ToDto(IEnumerable<ProductGroup> groups) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Groups = [.. groups.OrderBy(g => g.Id).Select(g => new ProductGroupDto
        {
            Id = g.Id,
            Names = Map.Strings(g.Names),
            Kind = g.Kind?.Value,
            TagPrefix = g.TagPrefix,
            Properties = Map.List(g.Properties, p => p),
            Functions = Map.List(g.Functions, f => f),
            Ext = Map.Strings(g.Ext),
        })],
    };
}
