// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>One line of the Fields list: the heading of a group, or a field with whether the block prints it.</summary>
public sealed record TitleBlockFieldRow(FrameField? Field, string Name, string Owner = "", bool IsPrinted = false)
{
    public bool IsHeading => Field is null;

    /// <summary>The block defines it, so its name and kind can be changed.</summary>
    public bool IsOwn => Field is { IsStandard: false };
}

/// <summary>A choice of a drop-down: a value and its words.</summary>
public sealed record FieldOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// CR-46: the Fields list of the title block editor - every field by group, ticked when the block prints it. A tick takes a field in
/// hand and the next click puts it there; clearing the tick takes its texts off. Under it the form of a field of one's own.
/// </summary>
public sealed partial class TitleBlockFieldsViewModel : ObservableObject
{
    private readonly TitleBlockEditSession _session;
    private readonly Action<FrameField?> _take;
    private readonly Action<string?> _say;
    private FrameField? _edited;

    [ObservableProperty]
    private FrameField? _inHand;

    /// <summary>What ISO 7200 asks for that the block lacks: a note, never a refusal.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIsoNote))]
    private string _isoNote = string.Empty;

    [ObservableProperty]
    private bool _isFormOpen;

    [ObservableProperty]
    private string _ownName = string.Empty;

    [ObservableProperty]
    private string _ownNameVi = string.Empty;

    [ObservableProperty]
    private FieldOption<FieldOwner> _ownOwner;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChoices))]
    private FieldOption<FrameFieldKind> _ownKind;

    /// <summary>The choices, with commas between them.</summary>
    [ObservableProperty]
    private string _ownChoices = string.Empty;

    [ObservableProperty]
    private string? _formError;

    /// <param name="session">The block edited.</param>
    /// <param name="take">Takes a field in hand (the canvas waits for its place), or lets go with null.</param>
    /// <param name="say">Says why something was not done; null clears it.</param>
    public TitleBlockFieldsViewModel(TitleBlockEditSession session, Action<FrameField?> take, Action<string?> say)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _take = take ?? throw new ArgumentNullException(nameof(take));
        _say = say ?? throw new ArgumentNullException(nameof(say));
        Owners = [.. new[] { FieldOwner.ProjectThenPage, FieldOwner.Project, FieldOwner.Page }.Select(o => new FieldOption<FieldOwner>(o, OwnerText(o)))];
        Kinds = [new(FrameFieldKind.Text, PlotFrameStrings.FieldKindText), new(FrameFieldKind.Date, PlotFrameStrings.FieldKindDate), new(FrameFieldKind.Choice, PlotFrameStrings.FieldKindChoice)];
        _ownOwner = Owners[0];
        _ownKind = Kinds[0];
        Refresh();
    }

    public ObservableCollection<TitleBlockFieldRow> Rows { get; } = [];

    public IReadOnlyList<FieldOption<FieldOwner>> Owners { get; }

    public IReadOnlyList<FieldOption<FrameFieldKind>> Kinds { get; }

    public bool IsEditable => !_session.IsReadOnly;

    public bool HasChoices => OwnKind?.Value == FrameFieldKind.Choice;

    public bool HasIsoNote => IsoNote.Length > 0;

    /// <summary>The list for the block as it is now.</summary>
    public void Refresh()
    {
        var block = _session.State;
        var printed = FrameFields.Of(block);
        var keys = printed.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A field the block prints but nobody defined is an own one too.
        var own = block.OwnFields.Concat(printed.Where(p => !p.IsStandard && !block.OwnFields.Any(o => string.Equals(o.Key, p.Key, StringComparison.OrdinalIgnoreCase))));
        Rows.Clear();
        foreach (var group in new[] { FieldGroup.Page, FieldGroup.Document, FieldGroup.Project, FieldGroup.SignOff, FieldGroup.Own })
        {
            Rows.Add(new TitleBlockFieldRow(null, FrameFieldNames.Of(group)));
            foreach (var field in group == FieldGroup.Own ? own : FrameFields.Standard.Where(f => f.Group == group))
            {
                Rows.Add(new TitleBlockFieldRow(field, FrameFieldNames.Of(field), OwnerText(field.Owner), keys.Contains(field.Key) || field == InHand));
            }
        }

        var missing = FrameFields.MissingOfIso(printed);
        IsoNote = missing.Count == 0 ? string.Empty : PlotFrameStrings.Format(PlotFrameStrings.FieldsIsoNote, string.Join(", ", missing.Select(FrameFieldNames.Of)));
    }

    partial void OnInHandChanged(FrameField? value) => Refresh();

    /// <summary>The tick of a row: prints the field (the next click on the block says where), or takes it off.</summary>
    [RelayCommand]
    private void Toggle(TitleBlockFieldRow? row)
    {
        _say(null);
        if (row?.Field is { } field && !_session.IsReadOnly)
        {
            if (InHand == field)
            {
                _take(null);
            }
            else if (!row.IsPrinted)
            {
                _take(field);
            }
            else if (TitleBlockFieldEdits.Remove(_session.State, field, out var shared) is { } edit)
            {
                _session.Apply(edit);
            }
            else
            {
                _say(PlotFrameStrings.Format(PlotFrameStrings.FieldShared, shared ?? string.Empty));
            }
        }

        Refresh(); // a tick that did nothing goes back
    }

    /// <summary>Opens the form: empty, or with an own field to change.</summary>
    [RelayCommand]
    private void OpenForm(TitleBlockFieldRow? row)
    {
        _edited = row?.Field;
        OwnName = _edited?.NameFor("en") ?? string.Empty;
        OwnNameVi = _edited is not null && _edited.Names.TryGetValue("vi", out var vi) ? vi : string.Empty;
        OwnOwner = Owners.FirstOrDefault(o => o.Value == _edited?.Owner) ?? Owners[0];
        OwnKind = Kinds.FirstOrDefault(k => k.Value == _edited?.Kind) ?? Kinds[0];
        OwnChoices = _edited is null ? string.Empty : string.Join(", ", _edited.Choices);
        FormError = null;
        IsFormOpen = true;
    }

    [RelayCommand]
    private void CloseForm() => IsFormOpen = false;

    /// <summary>Keeps the own field; a new one is taken in hand at once, so it is put on the block.</summary>
    [RelayCommand]
    private void KeepOwn()
    {
        var choices = OwnChoices.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList();
        FormError = string.IsNullOrWhiteSpace(OwnName) ? PlotFrameStrings.FieldNeedsName
            : HasChoices && choices.Count == 0 ? PlotFrameStrings.FieldNeedsChoices : null;
        if (FormError is not null)
        {
            return;
        }

        var names = new List<KeyValuePair<string, string>> { new("en", OwnName.Trim()) };
        if (!string.IsNullOrWhiteSpace(OwnNameVi))
        {
            names.Add(new("vi", OwnNameVi.Trim()));
        }

        var field = new FrameField
        {
            Key = _edited?.Key ?? TitleBlockFieldEdits.KeyFor(OwnName, _session.State),
            Names = ValueDictionary.Create(names),
            Owner = OwnOwner.Value,
            Kind = OwnKind.Value,
            Choices = HasChoices ? [.. choices] : [],
        };
        IsFormOpen = false;
        if (_session.Apply(TitleBlockFieldEdits.Define(field)) && _edited is null)
        {
            _take(field);
        }
    }

    private static string OwnerText(FieldOwner owner) => owner switch
    {
        FieldOwner.Project => PlotFrameStrings.FieldOwnerProject,
        FieldOwner.ProjectThenPage => PlotFrameStrings.FieldOwnerBoth,
        FieldOwner.Automatic => PlotFrameStrings.FieldOwnerAutomatic,
        _ => PlotFrameStrings.FieldOwnerPage,
    };
}
