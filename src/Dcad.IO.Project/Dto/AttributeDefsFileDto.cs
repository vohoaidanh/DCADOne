// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Dto;

/// <summary><c>attribute-defs.json</c> at the root of a library (CORE-B7, PE-09).</summary>
internal sealed class AttributeDefsFileDto : FileDto
{
    public List<AttributeDefDto> Attributes { get; set; } = [];
}

/// <summary>One attribute definition: <c>type</c> is <c>number</c>, <c>text</c> or <c>choice</c>.</summary>
internal sealed class AttributeDefDto
{
    public string Key { get; set; } = string.Empty;

    public string Type { get; set; } = "text";

    /// <summary>CR-19: the quantity of a number (<c>current</c>).</summary>
    public string? Quantity { get; set; }

    /// <summary>The unit a value is shown in; absent = the one that reads best.</summary>
    public string? DisplayUnit { get; set; }

    /// <summary>Read only, written before CR-19: the unit of a number, turned into its quantity.</summary>
    public string? Unit { get; set; }

    public Dictionary<string, string> Names { get; set; } = [];

    public List<string> Categories { get; set; } = [];

    public bool Required { get; set; }

    public List<string> Choices { get; set; } = [];
}
