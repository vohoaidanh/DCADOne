// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.IO.Project.Dto;

/// <summary><c>cables.json</c>: multi-core cables, sorted by tag then id.</summary>
internal sealed class CablesFileDto : FileDto
{
    public required List<CableDto> Cables { get; set; }
}

internal sealed class CableDto
{
    public required Guid Id { get; set; }

    public required string Tag { get; set; }

    public required PartId Part { get; set; }

    public List<CableCoreDto>? Cores { get; set; }

    public PinRefDto? ShieldA { get; set; }

    public PinRefDto? ShieldB { get; set; }

    public Guid? Harness { get; set; }

    public string? Variant { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class CableCoreDto
{
    public required string Core { get; set; }

    public required Guid Wire { get; set; }
}
