// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Dto;

/// <summary>One library symbol: <c>symbols/&lt;namespace&gt;/&lt;id&gt;.json</c> in a project (embedded copy) or a library. Lists keep their order.</summary>
internal sealed class SymbolFileDto : FileDto
{
    public required SymbolRef Id { get; set; }

    public string? Description { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }

    public FunctionTypeId? Function { get; set; }

    public ProductGroupId? Category { get; set; }

    public List<string>? Keywords { get; set; }

    /// <summary>Written only when false.</summary>
    public bool? Palette { get; set; }

    public List<PrimitiveDto>? Graphics { get; set; }

    public List<LibrarySymbolPinDto>? Pins { get; set; }

    public List<SymbolAnchorDto>? Anchors { get; set; }

    public required int Revision { get; set; }

    public string? SourceLibrary { get; set; }
}

internal sealed class LibrarySymbolPinDto
{
    public required string Id { get; set; }

    public required PointDto Position { get; set; }

    public required Direction Outward { get; set; }

    /// <summary>Written only when true (ADR 0020 §6).</summary>
    public bool? Optional { get; set; }

    /// <summary>ADR 0021 §4: the channel kind the pin takes when bound.</summary>
    public IoKind? IoKind { get; set; }
}
