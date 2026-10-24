// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Ribbon;

/// <summary>How a ribbon item is drawn (SH-05): large icon over a two-line label, small one-line row,
/// a pressed/unpressed toggle, or a label with a value box.</summary>
public enum RibbonItemSize
{
    Large,
    Small,
    Toggle,
    Combo,
}

/// <summary>One ribbon item of the spec catalogue: its spec id (also its label key, with '-' as '_'),
/// size, shortcut or alias text, the plan step that delivers it, its icon name and, for a combo, the
/// value shown in its box.</summary>
public sealed record RibbonItemDefinition(string Id, RibbonItemSize Size, string? Shortcut, string Step, string Icon, string? Value);

/// <summary>A ribbon group: label key and items in display order.</summary>
public sealed record RibbonGroupDefinition(string LabelKey, IReadOnlyList<RibbonItemDefinition> Items);

/// <summary>A ribbon tab: id, label key and groups in display order. A contextual tab (SH-06) also has the label key
/// of its caption and the entity kinds (<c>wire</c>, <c>symbol</c>, …) whose selection shows it.</summary>
public sealed record RibbonTabDefinition(
    string Id,
    string LabelKey,
    IReadOnlyList<RibbonGroupDefinition> Groups,
    string? CaptionKey = null,
    IReadOnlyList<string>? ContextKinds = null);
