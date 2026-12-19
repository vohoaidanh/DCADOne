// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.Sdk.Ui;

/// <summary>
/// What a property edit becomes (D-73): the document commands for every selected entity - the shell runs them as one
/// <see cref="Transaction"/>, so one undo step - or an error for an invalid value. A field never executes anything itself.
/// </summary>
public sealed record PropertyEdit(IReadOnlyList<IDocumentCommand> Commands, string? Error)
{
    /// <summary>Run by the shell after the commands succeeded: a side effect outside the document (a "last used" value).</summary>
    public Action? Applied { get; init; }

    /// <summary>Nothing to change (the value is already the document's).</summary>
    public static PropertyEdit None { get; } = new([], null);

    public static PropertyEdit Of(IEnumerable<IDocumentCommand> commands) => new([.. commands], null);

    public static PropertyEdit Invalid(string error) => new([], error);
}

/// <summary>
/// One row of a property section: a label, how to read the value of each selected entity from a snapshot (the shell
/// shows the common value or <i>(varies)</i>), and how an edit becomes commands. No <see cref="Write"/> = read only.
/// The editor is told by the field (D-110): <see cref="IsToggle"/> = a check box, <see cref="Choices"/> = a fixed drop-down,
/// <see cref="Suggestions"/> = an editable drop-down of the project's values, else a text box; <see cref="Unit"/> follows the value.
/// </summary>
public sealed class PropertyField(
    string label,
    Func<ProjectDocument, IReadOnlyList<string>> read,
    Func<ProjectDocument, string, PropertyEdit>? write = null,
    IReadOnlyList<string>? choices = null)
{
    public string Label { get; } = label;

    public Func<ProjectDocument, IReadOnlyList<string>> Read { get; } = read ?? throw new ArgumentNullException(nameof(read));

    public Func<ProjectDocument, string, PropertyEdit>? Write { get; } = write;

    /// <summary>The value of a <see cref="IsToggle"/> field that is on.</summary>
    public const string True = "true";

    /// <summary>The value of a <see cref="IsToggle"/> field that is off.</summary>
    public const string False = "false";

    public IReadOnlyList<string>? Choices { get; } = choices;

    /// <summary>D-110: a check box; the values read and written are <see cref="True"/> / <see cref="False"/> (mixed = indeterminate).</summary>
    public bool IsToggle { get; init; }

    /// <summary>D-110: values offered while typing (the signal names the project has); anything else may still be typed. Null = none.</summary>
    public Func<ProjectDocument, IReadOnlyList<string>>? Suggestions { get; init; }

    /// <summary>CR-32: the value may be taken away - a <see cref="Suggestions"/> drop-down lists "(none)" first, and picking it
    /// writes an empty value (also over a mixed selection).</summary>
    public bool Clearable { get; init; }

    /// <summary>CR-46: the value that counts while this one is empty (the project's, for a page's field): shown muted in the empty
    /// editor, and a button takes the own value away again. Null, or an empty text = none.</summary>
    public Func<ProjectDocument, string?>? Fallback { get; init; }

    /// <summary>CR-46: what an empty editor shows when there is no <see cref="Fallback"/> ("YYYY-MM-DD").</summary>
    public string? Example { get; init; }

    /// <summary>CR-46: something wrong with the value that does not stop it ("printed too small to read"), said under the editor.</summary>
    public Func<ProjectDocument, string?>? Warning { get; init; }

    /// <summary>CR-46: a second text on the same row, with no label of its own on screen (the date beside who signed).</summary>
    public PropertyField? Beside { get; init; }

    /// <summary>CR-28: what the field is for and how to use it, said beside its label (an info mark with a tooltip).</summary>
    public string? Hint { get; init; }

    /// <summary>D-110: the unit the value is in, shown after it ("mm", "°", "mm²" or "AWG" by the project). Null = none.</summary>
    public Func<ProjectDocument, string?>? Unit { get; init; }

    /// <summary>A check box over booleans: <paramref name="read"/> gives each selected entity's value.</summary>
    public static PropertyField Toggle(string label, Func<ProjectDocument, IEnumerable<bool>> read, Func<ProjectDocument, bool, PropertyEdit>? write = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        return new PropertyField(label, d => [.. read(d).Select(b => b ? True : False)], write is null ? null : (d, v) => write(d, v == True)) { IsToggle = true };
    }

    /// <summary>S9: colours the value can be picked from (a wire's colour from the project's colour table). CR-28: with
    /// <see cref="Choices"/> the field is a drop-down of these swatches; without, a text box with a palette button. A swatch
    /// with an empty value is "none". Null = none.</summary>
    public Func<ProjectDocument, IReadOnlyList<ColourSwatch>>? Swatches { get; init; }
}

/// <summary>One colour of a palette: the value it writes, its RGB (0xRRGGBB) and its name.</summary>
public sealed record ColourSwatch(string Value, uint Rgb, string Label);

/// <summary>A titled group of fields in the Properties column.</summary>
public sealed record PropertySection(string Title, IReadOnlyList<PropertyField> Fields)
{
    /// <summary>CR-46: links under the fields, each running a command by name (*Project properties…*).</summary>
    public IReadOnlyList<PropertyAction> Links { get; init; } = [];

    /// <summary>CR-46: the section in a few words, at the right of its header ("A3 · Landscape").</summary>
    public Func<ProjectDocument, string?>? Summary { get; init; }

    /// <summary>CR-46: folded until it is opened.</summary>
    public bool StartsFolded { get; init; }
}

/// <summary>D-109: a page of the Properties dialog that is not a list of fields (a device's connections): its title and how
/// to make its content (an Avalonia control in the app). A content whose data context is an <see cref="IPropertyPageContent"/>
/// can close the dialog (after a "Go to").</summary>
public sealed record PropertyPage(string Title, Func<object> Content);

/// <summary>D-109: the data context of a <see cref="PropertyPage"/> that may close the dialog it is shown in.</summary>
public interface IPropertyPageContent
{
    /// <summary>Raised to close the dialog (the page took the user elsewhere).</summary>
    event EventHandler? CloseRequested;
}

/// <summary>A button over the sections that runs a command by name (Change part…).</summary>
public sealed record PropertyAction(string Label, string Command);

/// <summary>What one contribution shows for the selection (D-72). Everything is optional.</summary>
public sealed class PropertyContent
{
    public IReadOnlyList<PropertySection> Sections { get; init; } = [];

    /// <summary>The header line: "3 symbols, 2 wires", "Wire 14"; re-read on every document change.</summary>
    public Func<ProjectDocument, string?>? Header { get; init; }

    /// <summary>The line under the header ("K1.X1.87 → E1.X1.1 · 1.5 RD"); re-read on every document change.</summary>
    public Func<ProjectDocument, string?>? Detail { get; init; }

    /// <summary>The selection holds more than one kind of thing (the shell says so under the header).</summary>
    public bool IsMixed { get; init; }

    /// <summary>A preview shown over the sections (an Avalonia control in the app).</summary>
    public object? Preview { get; init; }

    public IReadOnlyList<PropertyAction> Actions { get; init; } = [];

    /// <summary>D-109: pages the Properties dialog shows after the sections (the column does not show them).</summary>
    public IReadOnlyList<PropertyPage> Pages { get; init; } = [];

    /// <summary>A document change after which the sections themselves differ (a part change gives other choices); the
    /// shell then asks again. Without it, a change only re-reads the values.</summary>
    public Func<DocumentChangedEventArgs, bool>? RebuildWhen { get; init; }
}

/// <summary>What a property contribution is given: the host, the open project and the selection, already pruned to
/// what exists in <see cref="DocumentStore.Current"/>.</summary>
public sealed record PropertyContext(IUiHost Host, DocumentStore Store, IReadOnlySet<EntityRef> Selection);

/// <summary>
/// Property sections for a selection (D-72): the shell's Properties column is only the frame - layout, <i>(varies)</i>,
/// errors, one transaction per edit - and asks every contribution, by <see cref="Order"/>, what to show. A module or a
/// plugin adds its own sections this way, never by changing the shell.
/// </summary>
public interface IPropertySectionContribution
{
    string Id { get; }

    /// <summary>Lower first.</summary>
    int Order { get; }

    /// <summary>Called whenever the selection changes; null (or empty content) = nothing for this selection.</summary>
    PropertyContent? Create(PropertyContext context);
}
