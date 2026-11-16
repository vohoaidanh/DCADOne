// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>S7 DP-G1: Select all, the selection filter, the cross-reference switch and the Text Tools of the ribbon.</summary>
public sealed partial class SheetEditorViewModel
{
    private static readonly HashSet<string> PageKinds = new(StringComparer.Ordinal)
    {
        EntityKind.Symbol, EntityKind.Wire, EntityKind.Label, EntityKind.Text, EntityKind.SheetGraphic,
    };

    private bool _showCrossReferences = true;

    /// <summary>SR-VIEW-09: cross-reference texts drawn on this page (never affects a PDF).</summary>
    public bool ShowCrossReferences
    {
        get => _showCrossReferences;
        set
        {
            if (_showCrossReferences != value)
            {
                _showCrossReferences = value;
                Rebuild();
            }
        }
    }

    /// <summary>SR-HOME-06 Select all: every item of this page the selection filter lets through. False when there is none.</summary>
    public bool SelectAll()
    {
        EnsureScene();
        var owners = Scene.Items.Select(i => i.Owner).Where(o => PageKinds.Contains(o.Kind) && State.IsSelectable(o)).ToHashSet();
        if (owners.Count == 0)
        {
            return false;
        }

        State.ReplaceSelection(owners);
        return true;
    }

    /// <summary>The selected texts as they are now.</summary>
    public IReadOnlyList<TextNote> SelectedTextNotes =>
        Sheet is { } sheet ? [.. SelectedTexts.Where(sheet.Texts.ContainsKey).Select(id => sheet.Texts[id])] : [];

    /// <summary>The selected labels as they are now.</summary>
    public IReadOnlyList<SignalLabel> SelectedSignalLabels =>
        Sheet is { } sheet ? [.. SelectedLabels.Where(sheet.Labels.ContainsKey).Select(id => sheet.Labels[id])] : [];

    /// <summary>SR-TXT-05 / 06: every selected text bold (framed) unless all are, then none; one step. False with no text selected.</summary>
    public bool ToggleTextStyle(bool frame)
    {
        var texts = SelectedTextNotes;
        if (texts.Count == 0)
        {
            return false;
        }

        var on = !texts.All(t => frame ? t.Framed : t.Bold);
        return ChangeTexts(frame ? "Frame" : "Bold", texts.Select(t => frame ? t with { Framed = on } : t with { Bold = on }), []);
    }

    /// <summary>SR-TXT-02: the height of the selected texts and labels, one step. False with none selected.</summary>
    public bool SetTextHeight(double heightMm)
    {
        var texts = SelectedTextNotes;
        var labels = SelectedSignalLabels;
        return (texts.Count > 0 || labels.Count > 0)
            && ChangeTexts("Text height", texts.Select(t => t with { HeightMm = heightMm }), labels.Select(l => l with { HeightMm = heightMm }));
    }

    /// <summary>SR-TXT-03: the alignment of the selected texts, one step. False with no text selected.</summary>
    public bool SetTextAlign(HorizontalAlign align)
    {
        var texts = SelectedTextNotes;
        return texts.Count > 0 && ChangeTexts("Text alignment", texts.Select(t => t with { HAlign = align }), []);
    }

    private bool ChangeTexts(string description, IEnumerable<TextNote> texts, IEnumerable<SignalLabel> labels)
    {
        var sheet = Sheet!;
        IDocumentCommand[] commands =
        [
            .. texts.Where(t => sheet.Texts[t.Id] != t).Select(t => (IDocumentCommand)new UpdateText(SheetId, t)),
            .. labels.Where(l => sheet.Labels[l.Id] != l).Select(l => (IDocumentCommand)new UpdateLabel(SheetId, l)),
        ];
        return commands.Length == 0 || Execute(new Transaction(description, commands));
    }
}

/// <summary>The kinds the selection filter (SR-HOME-08) lets be selected.</summary>
[Flags]
public enum SelectionFilterKinds
{
    None = 0,
    Symbols = 1,
    Wires = 2,
    Labels = 4,
    Texts = 8,
    Graphics = 16,
    All = Symbols | Wires | Labels | Texts | Graphics,
}
