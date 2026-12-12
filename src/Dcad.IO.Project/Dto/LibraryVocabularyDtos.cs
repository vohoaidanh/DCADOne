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
