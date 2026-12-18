// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Mapping;

namespace Dcad.IO.Project.Library;

/// <summary>CR-40: <c>symbol-groups.json</c> - one library's arrangement of the symbols.</summary>
public static class SymbolGroupsFile
{
    private const string TopLevel = "/";

    /// <exception cref="JsonException">The file is not a valid symbol groups file, or an id in it is not one.</exception>
    public static SymbolGroupLayer Read(byte[] utf8, string path)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        var dto = ProjectFormat.Parse(path, utf8).Deserialize<SymbolGroupsFileDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
        var groups = Map.List(dto.Groups, g => new SymbolGroup
        {
            Id = g.Id,
            Names = Map.Strings(g.Names),
            Parent = g.Parent is null or TopLevel ? null
                : SymbolGroupId.TryParse(g.Parent, out var parent) ? parent
                : throw new JsonException($"Symbol group '{g.Id}' has the parent '{g.Parent}', which is not a group id ('namespace/name', or '/' for the top level)."),
            IsTopLevel = g.Parent == TopLevel,
            Order = g.Order,
        });
        if (groups.GroupBy(g => g.Id).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new JsonException($"Symbol group '{twice.Key}' is in the file twice.");
        }

        return new SymbolGroupLayer
        {
            Groups = groups,
            Functions = Map.Dictionary(
                (dto.Functions ?? []).Select(p => KeyValuePair.Create(
                    FunctionTypeId.TryParse(p.Key, out var id) ? id : throw new JsonException($"'{p.Key}' is not a function type id."), p.Value)),
                "function type"),
            Symbols = Map.Dictionary(
                (dto.Symbols ?? []).Select(p => KeyValuePair.Create(
                    SymbolRef.TryParse(p.Key, out var id) ? id : throw new JsonException($"'{p.Key}' is not a symbol id."), p.Value)),
                "symbol"),
            Hidden = Map.List(dto.Hidden, h => h),
        };
    }

    public static byte[] Write(SymbolGroupLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return DcadJson.Serialize(new SymbolGroupsFileDto
        {
            FormatVersion = ProjectDocument.CurrentFormatVersion,
            Groups = Map.List(layer.Groups.OrderBy(g => g.Id), g => new SymbolGroupDto
            {
                Id = g.Id,
                Parent = g.IsTopLevel ? TopLevel : g.Parent?.Value,
                Names = Map.Strings(g.Names),
                Order = g.Order,
            }),
            Functions = Places(layer.Functions, id => id.Value),
            Symbols = Places(layer.Symbols, id => id.Value),
            Hidden = Map.List(layer.Hidden.Distinct().Order(), h => h),
        });
    }

    private static SortedDictionary<string, SymbolGroupId>? Places<T>(IEnumerable<KeyValuePair<T, SymbolGroupId>> places, Func<T, string> key)
    {
        var sorted = new SortedDictionary<string, SymbolGroupId>(StringComparer.Ordinal);
        foreach (var (item, group) in places)
        {
            sorted[key(item)] = group;
        }

        return sorted.Count == 0 ? null : sorted;
    }
}
