// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A tab of the part editor (D-78): a view model with its own data template, made by the factory list
/// <see cref="PartEditorSections.All"/>. A section reads the draft on every change and makes edits; it holds no part.</summary>
public abstract partial class PartEditorSection : ObservableObject
{
    /// <summary>D-99: a card of Properties is open or folded; the Advanced and Template cards start folded.</summary>
    [ObservableProperty]
    private bool _isExpanded = true;

    public abstract string Id { get; }

    public abstract string Title { get; }

    /// <summary>The draft changed (an edit, undo, redo, a save); <paramref name="editable"/> false = read only.</summary>
    public abstract void Refresh(Part part, bool editable);

    /// <summary>True when this section shows the field a check names (PE-08: a click on the check opens it).</summary>
    public virtual bool Shows(string field) => false;

    /// <summary>CE §7: the Properties pane shows the sections of the selection; the component's by default.</summary>
    public virtual bool AppliesTo(EditorSelection selection) => selection?.Kind == SelectionKind.Component;

    /// <summary>The selection changed (or the draft did): a section of a function or a pin reads which one.</summary>
    public virtual void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
    }
}

/// <summary>A button of a section (CE §7: *Edit a copy for this part*, *Auto-map*…).</summary>
public sealed record SectionAction(string Label, ICommand Command);

/// <summary>What a section is made from: the session to edit and the services it may read.</summary>
public sealed record PartEditorContext(PartEditSession Session, ILibraryService Library)
{
    /// <summary>Where a function's symbol comes from and who else uses it (D-86).</summary>
    public ISymbolLookup? Lookup { get; init; }

    /// <summary>P9: opens a symbol in the symbol editor (a part's function is drawn by a symbol, never edited in the part).</summary>
    public Action<Dcad.Core.SymbolRef>? OpenSymbol { get; init; }

    /// <summary>CR-52 b: finds a function type (the project's copies and the libraries').</summary>
    public Func<Dcad.Core.FunctionTypeId, FunctionDefinition?> TypeOf { get; init; } = id => FunctionTypes.Find(Library.Catalog, id);

    /// <summary>CR-52 b: selects a pin of the symbol by its name (the point that was just renamed stays selected).</summary>
    public Action<string>? SelectPoint { get; init; }

    /// <summary>K-07: the editor holds one symbol on its own (the part's data is not shown).</summary>
    public bool IsSymbolMode => Session.Target is ISymbolSaveTarget;
}
