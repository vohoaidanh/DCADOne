// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>New component: what each change and each button does.</summary>
public sealed partial class NewPartViewModel
{
    partial void OnKindSearchChanged(string value) => FilterKinds();

    partial void OnKindChanged(PartKindCard? value)
    {
        foreach (var card in _common.Concat(_more))
        {
            card.IsSelected = card == value;
        }

        if (value is null)
        {
            return;
        }

        IsCopying = false;
        Options.Clear();
        foreach (var option in value.Start.Options)
        {
            Options.Add(new StartOptionViewModel(option, StartAgain));
        }

        OnPropertyChanged(nameof(HasOptions));
        _typedValues.Clear();
        StartAgain();
    }

    partial void OnIsCopyingChanged(bool value)
    {
        if (value)
        {
            Kind = null;
            Options.Clear();
            OnPropertyChanged(nameof(HasOptions));
        }

        Update();
    }

    partial void OnSelectedPartChanged(FieldChoice? value)
    {
        if (value is not null && SourcePart(value.Value) is { } part)
        {
            _typedValues.Clear();
            Description = part.Description;
            Start(Copy(part), part.Group);
        }

        Update();
    }

    partial void OnPinsTextChanged(string value) => Update();

    partial void OnPieceSearchChanged(string value) => FilterTypes();

    partial void OnAddedTypeChanged(SymbolTypeChoice? value)
    {
        if (value is null || _filling)
        {
            return;
        }

        IsAdding = false;
        var added = new PartFunction { Id = FreeId(value.Type.Id.Id), Type = value.Type.Id, Name = value.Type.NameIn("en"), Points = PointsOf(value.Type) };
        if (ChannelTypeOf(added) is { } channel)
        {
            AddChannel(added with { Name = channel.Prefix }, channel, isNew: true);
        }
        else
        {
            AddPiece(added);
        }

        AddedType = null;
        Update();
    }

    partial void OnMakerChanged(string value) => Update();

    partial void OnPartNumberChanged(string value) => Update();

    partial void OnSelectedTargetChanged(FieldChoice? value) => Update();

    partial void OnSelectedCategoryChanged(FieldChoice? value)
    {
        FillValues();
        Update();
    }

    [RelayCommand]
    private void ChooseKind(PartKindCard? card)
    {
        if (card is not null)
        {
            Kind = card;
            Update();
            KindChosen?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The kind was picked: the first empty field takes the focus.</summary>
    public event EventHandler? KindChosen;

    [RelayCommand]
    private void StartCopy() => IsCopying = true;

    [RelayCommand]
    private void ToggleAdding() => IsAdding = !IsAdding;

    [RelayCommand(CanExecute = nameof(CanFinish))]
    private Task SaveAsync() => FinishAsync(place: false);

    [RelayCommand(CanExecute = nameof(CanFinish))]
    private Task SaveAndPlaceAsync() => FinishAsync(place: true);

    /// <summary>*Open the full editor*: the part as it is, not saved yet.</summary>
    [RelayCommand(CanExecute = nameof(CanFinish))]
    private void OpenEditor()
    {
        if (Made() is { } part)
        {
            Finish(part);
        }
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    private bool CanFinish() => ToDo is null;

    private async Task FinishAsync(bool place)
    {
        if (!CanFinish() || Made() is not { } part || SelectedTarget is not { } target)
        {
            return;
        }

        var (session, saved) = await SaveToAsync(part, target.Value).ConfigureAwait(true);
        if (saved.Succeeded && ChangesLibraryToo && _edited?.Also is { } library)
        {
            (_, saved) = await SaveToAsync(part, library.Value).ConfigureAwait(true);
        }

        if (!saved.Succeeded)
        {
            Error = saved.Message;
            return;
        }

        IsSaved = true;
        PlaceAfter = place;
        _host.Report(LibraryStrings.Format(LibraryStrings.EditorSaved, part.Mpn, session.Draft.Revision, target.Label), MessageSeverity.Success);
        Finish(session.Draft);
    }

    private async Task<(PartEditSession Session, PartSaveResult Saved)> SaveToAsync(Part part, string target)
    {
        var session = EditSession(part, target);
        return (session, await session.SaveAsync([new ChecksStep(), new IdFreeStep((t, id) => PartEditorOpening.IsTaken(_host, t, id))]).ConfigureAwait(true));
    }

    /// <summary>The page's part as a session of its target: a new part, or what was changed on the part it holds - the devices of the project
    /// follow a pin that is called something else, and a wire on a pin taken away stops the save (K-06).</summary>
    internal PartEditSession EditSession(Part part, string target)
    {
        var where = PartEditorOpening.TargetOf(_host, target);
        if (_edited is null || PartEditorOpening.HeldBy(_host, target, part.Id) is not { } held)
        {
            return new PartEditSession(new ComponentDraft(part), where, isNew: true, PartEditorOpening.CheckSources(_host));
        }

        var session = new PartEditSession(held, where, isNew: false, PartEditorOpening.CheckSources(_host));
        session.Apply(new PartEdit(LibraryStrings.EditPartTitle, was => part with { Revision = was.Revision, SourceLibrary = was.SourceLibrary, Provenance = was.Provenance }));
        return session;
    }

    private void Finish(Part part)
    {
        Result = (part, SelectedTarget!.Value);
        _host.Settings.Write(LastTargetKey, SelectedTarget.Value);
        _host.Settings.Write(LastMakerKey, part.Manufacturer);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    // --- The kind and its template -------------------------------------------------------------------------------------

    private PartKindCard Card(IPartStart start)
    {
        SymbolDef? picture = null;
        if (Template(start, start.Options.ToDictionary(o => o.Key, o => o.Default, StringComparer.Ordinal)) is { } part)
        {
            picture = part.Functions.Count > 0 ? SymbolFor(part.Functions[0]) is { } symbol ? Previews.Of(symbol) : null
                : part.ConnectionPoints.Any(p => p.Pins.Count > 0) ? Previews.Generated(part) : null;
        }

        return new PartKindCard(start, picture);
    }

    /// <summary>The part a kind gives with these answers, under a stand-in maker and number; null when it refuses them.</summary>
    private static Part? Template(IPartStart start, IReadOnlyDictionary<string, string> options)
    {
        var input = new PartStartInput("maker", "new", start.Category ?? ProductGroupId.Generic) { Options = options };
        return start.Check(input) is null ? start.Create(input) : null;
    }

    private Dictionary<string, string> Answers() => Options.ToDictionary(o => o.Option.Key, o => o.Value, StringComparer.Ordinal);

    private void StartAgain()
    {
        if (Kind?.Start is { } start)
        {
            Start(Template(start, Answers()), start.Category ?? ProductGroupId.Generic);
        }
    }

    private void Start(Part? template, ProductGroupId group)
    {
        _template = template;
        Names = new PinNames([.. (template?.ConnectionPoints ?? []).Select(p => p.Id)]);
        _filling = true;
        try
        {
            Pieces.Clear();
            var used = (template?.Functions ?? []).SelectMany(f => f.Points.Values).ToHashSet();
            Channels.Clear();
            PickedChannels.Clear();
            foreach (var function in template?.Functions ?? [])
            {
                if (ChannelTypeOf(function) is { } channel)
                {
                    AddChannel(function, channel, isNew: false);
                }
                else
                {
                    AddPiece(function);
                }
            }

            var others = (template?.ConnectionPoints ?? []).SelectMany(p => p.Pins.Select(pin => (At: new LocalPinRef(p.Id, pin.Id), pin.Name))).Where(p => !used.Contains(p.At)).ToList();
            var plain = ShowsChannels ? _channelTypes.FirstOrDefault(t => t.IsPlain) : null;
            PinsText = plain is null ? string.Join(", ", others.Select(p => Names.Write(p.At))) : string.Empty;
            foreach (var (at, name) in plain is null ? [] : others)
            {
                AddChannel(PlainPin(plain!, at, name), plain!, isNew: false);
            }
        }
        finally
        {
            _filling = false;
        }

        NewChannels.Connector = Names.First;
        NewChannels.Propose();

        SelectedCategory = Categories.FirstOrDefault(c => c.Value == group.Value);
        FilterTypes();
        FillValues();
        Update();
    }

    /// <summary>A copy with every function written out (a one-block part stores none), so each is a piece here.</summary>
    private Part Copy(Part source) => PartFunctions.WrittenOut(
        PartStarts.All.Single(s => s.NeedsPart).Create(new PartStartInput("maker", "new", source.Group, source)), _host.Library.Catalog);

    private void FilterKinds()
    {
        var searching = KindSearch.Trim().Length > 0;
        Kinds.Clear();
        foreach (var card in searching ? _common.Concat(_more).Where(c => c.Matches(KindSearch)) : _common)
        {
            Kinds.Add(card);
        }
    }

    private Part? SourcePart(string id) =>
        PartId.TryParse(id, out var partId)
            ? _host.Store?.Current.LocalParts.GetValueOrDefault(partId) ?? (_host.Library.Catalog.TryGetPart(partId, out var held) ? held : null)
            : null;

    private void Update()
    {
        if (_filling)
        {
            return;
        }

        OnPropertyChanged(nameof(ToDo));
        OnPropertyChanged(nameof(IdText));
        OnPropertyChanged(nameof(HasPieces));
        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(ShowsPins));
        OnPropertyChanged(nameof(ShowsChannels));
        OnPropertyChanged(nameof(ChannelsText));
        NewChannels.Refresh();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndPlaceCommand.NotifyCanExecuteChanged();
        OpenEditorCommand.NotifyCanExecuteChanged();
    }
}
