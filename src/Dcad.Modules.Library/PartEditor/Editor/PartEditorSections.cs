// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>The factory list of the editor's Properties sections (D-78): adding, removing or reordering one touches this
/// list only. Each says which selection it applies to (CE §7).</summary>
public static class PartEditorSections
{
    public static IReadOnlyList<Func<PartEditorContext, PartEditorSection>> All { get; } =
    [
        // D-99: what is selected first, then the component's cards (Component, Electrical data, Advanced, Template).
        context => new PinSection(context),
        context => new SymbolPointSection(context),
        context => new GraphicSection(context),
        context => new FunctionSection(context),
        context => new SymbolSection(context),
        context => new GeneralSection(context),
        context => new AttributesSection(context),
        context => new ShownTextsSection(context),
        context => new TextStylesSection(context),
        context => new AdvancedSection(context),
    ];
}
