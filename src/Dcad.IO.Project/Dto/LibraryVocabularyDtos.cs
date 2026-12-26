// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Dto;

/// <summary>ADR 0023: <c>functions/&lt;namespace&gt;.json</c> of a library - the function types it brings.</summary>
internal sealed class FunctionTypesFileDto : FileDto
{
    public List<FunctionTypeDto> Functions { get; set; } = [];
}

internal sealed class FunctionTypeDto
{
    public required FunctionTypeId Id { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }

    /// <summary>Read, never written: since CR-40 a library's <c>symbol-groups.json</c> says where a type's symbols are listed;
    /// the old group <c>source</c> said what <see cref="Source"/> says.</summary>
    public string? Group { get; set; }

    /// <summary>The points in order by their default names; absent for a dynamic type.</summary>
    public List<string>? Points { get; set; }

    public List<string>? Optional { get; set; }

    /// <summary>A dynamic type: at least this many points, named 1…n.</summary>
    public int? MinPoints { get; set; }

    public List<FunctionLinkDto>? Links { get; set; }

    /// <summary>The block's technical-data fields, by property id.</summary>
    public List<string>? Properties { get; set; }

    public bool? ShortAll { get; set; }

    public bool? Main { get; set; }

    public bool? Source { get; set; }

    /// <summary>The product group a part or device of this type starts in, when no group starts with it.</summary>
    public ProductGroupId? StartsIn { get; set; }

    /// <summary>CR-54: what a wire lands on at a device of this type with no part; absent = a connector.</summary>
    public PortKind? Connection { get; set; }

    public IoKind? Io { get; set; }

    public SortedDictionary<string, string>? Ext { get; set; }
}

internal sealed class FunctionLinkDto
{
    public required string A { get; set; }

    public required string B { get; set; }

    public InternalLinkKind Kind { get; set; }
}

/// <summary>ADR 0023: <c>product-groups.json</c> of a library - its product groups.</summary>
internal sealed class ProductGroupsFileDto : FileDto
{
    public List<ProductGroupDto> Groups { get; set; } = [];
}

internal sealed class ProductGroupDto
{
    public required ProductGroupId Id { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }

    public string? Kind { get; set; }

    public string? TagPrefix { get; set; }

    public List<string>? Properties { get; set; }

    public List<FunctionTypeId>? Functions { get; set; }

    public SortedDictionary<string, string>? Ext { get; set; }
}

/// <summary>CR-40: <c>symbol-groups.json</c> of a library - the groups symbols are listed in and what stands in them.</summary>
internal sealed class SymbolGroupsFileDto : FileDto
{
    public List<SymbolGroupDto>? Groups { get; set; }

    /// <summary>Group id by function type id.</summary>
    public SortedDictionary<string, SymbolGroupId>? Functions { get; set; }

    /// <summary>Group id by symbol id.</summary>
    public SortedDictionary<string, SymbolGroupId>? Symbols { get; set; }

    public List<SymbolRef>? Hidden { get; set; }
}

internal sealed class SymbolGroupDto
{
    public required SymbolGroupId Id { get; set; }

    /// <summary>A group id, or <c>/</c> for the top level; absent leaves it to the library below.</summary>
    public string? Parent { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }

    public int? Order { get; set; }
}
