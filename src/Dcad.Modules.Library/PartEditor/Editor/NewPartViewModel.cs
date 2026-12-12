// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>An answer box of a type's option (D-88): text, or a choice.</summary>
public sealed partial class StartOptionViewModel(StartOption option, Action changed) : ObservableObject
{
    [ObservableProperty]
    private string _value = option.Default;

    public StartOption Option { get; } = option;

    public string Label => Option.Label;

    public bool IsChoice => Option.Choices is not null;

    public IReadOnlyList<OptionChoice> Choices => Option.Choices ?? [];

    public OptionChoice? SelectedChoice
    {
        get => Choices.FirstOrDefault(c => c.Value == Value);
        set
        {
            if (value is not null)
            {
                Value = value.Value;
            }
        }
    }

    partial void OnValueChanged(string value)
    {
        OnPropertyChanged(nameof(SelectedChoice));
        changed();
    }
}

/// <summary>A start choice of the New component dialog - a card of the type gallery (D-100) - over an
/// <see cref="IPartStart"/>: its group, its picture (what the type draws by default) or a glyph when it draws nothing yet.</summary>
public sealed partial class StartChoice(IPartStart start, Action<StartChoice> chosen) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public IPartStart Start { get; } = start;

    public string Label => Start.Label;

    public string Group => Start.Id switch
    {
        "relay" or "fuse" or "switch" => LibraryStrings.GroupSwitching,
        "lamp" or "motor" => LibraryStrings.GroupLoads,
        "connector" or "splice" or "ground" => LibraryStrings.GroupWiring,
        "module" => LibraryStrings.GroupElectronics,
        _ => LibraryStrings.GroupOtherWays,
    };

    public SymbolDef? Thumbnail { get; init; }

    /// <summary>A picture with something in it (a type that starts with an empty drawing shows its glyph).</summary>
    public bool HasThumbnail => Thumbnail is { } picture && (picture.Graphics.Count > 0 || picture.PinAnchors.Count > 0);

    public string Glyph => Start.Id switch
    {
        "symbol" => "⧉",
        "copy" => "⎘",
        "module" => "▦",
        "ground" => "⏚",
        "splice" => "●",
        _ => "＋",
    };

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            chosen(this);
        }
    }
}

/// <summary>A heading of the type gallery and its cards (D-100).</summary>
public sealed record StartGroup(string Title, IReadOnlyList<StartChoice> Choices);

/// <summary>
/// The New part dialog (PE-01): start from blank, a symbol or a copy of a part (the list of <see cref="PartStarts.All"/>),
/// maker, part number, the id they give (live, said when taken or invalid), category, and where to save. Create leaves
/// <see cref="Result"/> for the editor to open; nothing is saved until the editor saves.
/// </summary>
public sealed partial class NewPartViewModel : ObservableObject
{
    /// <summary>The last target used (PE-01), in the module's settings.</summary>
    public const string LastTargetKey = "part.lastTarget";

    private readonly IUiHost _host;
    private readonly Part? _copyOf;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IdText), nameof(IdError), nameof(HasIdError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private string _maker = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IdText), nameof(IdError), nameof(HasIdError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private string _partNumber = string.Empty;

    [ObservableProperty]
    private FieldChoice? _selectedCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IdError), nameof(HasIdError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private FieldChoice? _selectedTarget;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private FieldChoice? _selectedSymbol;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private FieldChoice? _selectedPart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsSymbol), nameof(NeedsPart), nameof(StartError), nameof(HasStartError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateAndPlaceCommand))]
    private StartChoice? _start;

    /// <param name="copyOf">Save as / Duplicate to edit: the part to copy, chosen already.</param>
    /// <param name="startId">The type chosen when the dialog opens (NEWCONNECTOR: <c>connector</c>); blank when null.</param>
    public NewPartViewModel(IUiHost host, Part? copyOf = null, string? startId = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _copyOf = copyOf;
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        Categories = [.. PartCategories.Of(host.Library.Catalog).Select(c => new FieldChoice(c.Value, CategoryNames.Of(host.Library.Catalog, c))).OrderBy(c => c.Label, order)];
        Starts = [.. PartStarts.All.Select(s => new StartChoice(s, chosen => Start = chosen) { Thumbnail = TypePicture(s) })];
        StartGroups = [.. Starts.GroupBy(s => s.Group).Select(g => new StartGroup(g.Key, [.. g]))];
        Symbols = [.. host.Library.Catalog.Symbols.OrderBy(s => s.Id).Select(s => new FieldChoice(s.Id.Value, string.IsNullOrWhiteSpace(s.Description) ? s.Id.Value : $"{s.Id}  ·  {s.Description}"))];
        var parts = (host.Store?.Current.LocalParts.Values ?? []).Concat(host.Library.Catalog.Parts).DistinctBy(p => p.Id).OrderBy(p => p.Id);
        Parts = [.. parts.Select(p => new FieldChoice(p.Id.Value, $"{p.Id}  ·  {p.Description}"))];
        Targets =
        [
            .. host.Library.Sources.Where(s => s is { ReadOnly: false, Missing: false, Enabled: true } && s.Kind != LibrarySourceKind.Bundled)
                .Select(s => new FieldChoice(s.Id, s.Name)),
            .. host.Store is null ? [] : new[] { new FieldChoice(LibraryIndex.ProjectId, LibraryStrings.ThisProject) },
        ];
        var last = host.Settings.Read(LastTargetKey);
        SelectedTarget = Targets.FirstOrDefault(t => t.Value == last) ?? Targets.FirstOrDefault(t => t.Value == "user.local") ?? (Targets.Count > 0 ? Targets[0] : null);
        SelectedCategory = Categories.FirstOrDefault(c => c.Value == (copyOf?.Group ?? ProductGroupId.Generic).Value);
        startId = copyOf is not null ? "copy" : Starts.Any(s => s.Start.Id == startId) ? startId : "blank";
        Starts.First(s => s.Start.Id == startId).IsSelected = true;
        if (copyOf is not null)
        {
            Maker = copyOf.Manufacturer;
            PartNumber = copyOf.Mpn + "-copy";
        }
    }

    /// <summary>Raised when Create succeeded; the dialog closes on it.</summary>
    public event EventHandler? Created;

    public IReadOnlyList<StartChoice> Starts { get; }

    /// <summary>D-100: the type gallery - the types under their headings, in list order.</summary>
    public IReadOnlyList<StartGroup> StartGroups { get; }

    /// <summary>D-100: what the chosen type and answers give, drawn live (the first drawing, else the box of the pins).</summary>
    public SymbolDef? Preview { get; private set; }

    public bool HasPreview => Preview is not null;

    /// <summary>D-100 *You get*: drawings, pins, links - and the required properties left to fill after.</summary>
    public string YouGet { get; private set; } = string.Empty;

    /// <summary>The drawings the part will have, by role ("coil · contact").</summary>
    public string PreviewRoles { get; private set; } = string.Empty;

    [RelayCommand]
    private void SelectStart(StartChoice? choice)
    {
        if (choice is not null)
        {
            Start = choice;
        }
    }

    public IReadOnlyList<FieldChoice> Categories { get; }

    public IReadOnlyList<FieldChoice> Symbols { get; }

    public IReadOnlyList<FieldChoice> Parts { get; }

    public IReadOnlyList<FieldChoice> Targets { get; }

    /// <summary>The questions of the chosen type (D-88), answered in place.</summary>
    public System.Collections.ObjectModel.ObservableCollection<StartOptionViewModel> Options { get; } = [];

    public bool HasOptions => Options.Count > 0;

    /// <summary>Why the type's answers make no part (a connector pattern that repeats an id…).</summary>
    public string? StartError => Start?.Start.Check(Input()) is { } error ? error : null;

    public bool HasStartError => StartError is not null;

    /// <summary>The draft of the part (with the symbols the type draws), once Create ran.</summary>
    public ComponentDraft? Draft { get; private set; }

    public bool NeedsSymbol => Start?.Start.NeedsSymbol == true;

    /// <summary>A copy asks for its part, unless the dialog was opened as Save as of a given one.</summary>
    public bool NeedsPart => Start?.Start.NeedsPart == true && _copyOf is null;

    public bool HasTargets => Targets.Count > 0;

    /// <summary>The id maker and part number give, live (PE-01).</summary>
    public string IdText => PartStarts.IdFor(Maker, PartNumber)?.Value ?? string.Empty;

    /// <summary>Why Create is disabled, said under the id: no valid id, or one the target already holds.</summary>
    public string? IdError
    {
        get
        {
            if (Maker.Trim().Length == 0 && PartNumber.Trim().Length == 0)
            {
                return null;
            }

            if (PartStarts.IdFor(Maker, PartNumber) is not { } id)
            {
                return LibraryStrings.NewPartIdInvalid;
            }

            return SelectedTarget is { } target && PartEditorOpening.IsTaken(_host, PartEditorOpening.TargetOf(_host, target.Value), id)
                ? LibraryStrings.Format(LibraryStrings.IdTaken, id.Value, target.Label)
                : null;
        }
    }

    public bool HasIdError => IdError is not null;

    /// <summary>D-100 *Create and place*: the editor saves the new part and puts it in hand on the open page.</summary>
    public bool PlaceAfter { get; private set; }

    /// <summary>A page can take the part: a project is open.</summary>
    public bool CanPlaceAfter => _host.Store is not null;

    /// <summary>The part to edit and its target, once Create ran.</summary>
    public (Part Part, string Target)? Result { get; private set; }

    partial void OnStartChanged(StartChoice? value)
    {
        Options.Clear();
        foreach (var option in value?.Start.Options ?? [])
        {
            Options.Add(new StartOptionViewModel(option, OnOptionChanged));
        }

        OnPropertyChanged(nameof(HasOptions));
        foreach (var choice in Starts)
        {
            choice.IsSelected = choice == value;
        }

        if (_copyOf is null && value?.Start.Category is { } category)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == category.Value) ?? SelectedCategory;
        }

        UpdatePreview();
    }

    private void OnOptionChanged()
    {
        OnPropertyChanged(nameof(StartError));
        OnPropertyChanged(nameof(HasStartError));
        CreateCommand.NotifyCanExecuteChanged();
        CreateAndPlaceCommand.NotifyCanExecuteChanged();
        UpdatePreview();
    }

    partial void OnSelectedCategoryChanged(FieldChoice? value) => UpdatePreview();

    /// <summary>D-100: the preview and *You get* follow the type, its answers, the symbol or part chosen and the category.</summary>
    private void UpdatePreview()
    {
        var draft = PreviewDraft();
        Preview = draft is null ? null : PictureOf(draft);
        PreviewRoles = draft is null ? string.Empty : string.Join("  ·  ", draft.Part.Functions.Select(m => m.Id));
        if (draft is null)
        {
            YouGet = LibraryStrings.NewPartNoPreview;
        }
        else
        {
            var part = draft.Part;
            var toFill = PartAttributes.DefinitionsOf(part, _host.Library.Catalog, _host.Library.AttributeDefs).Count(d => d.Required && !part.Properties.ContainsKey(d.Key));
            YouGet = LibraryStrings.Format(LibraryStrings.NewPartYouGet, part.Functions.Count, part.ConnectionPoints.Sum(p => p.Pins.Count), part.InternalLinks.Count)
                + (toFill > 0 ? "  ·  " + LibraryStrings.Format(LibraryStrings.NewPartToFill, toFill) : string.Empty);
        }

        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(PreviewRoles));
        OnPropertyChanged(nameof(YouGet));
    }

    /// <summary>The draft the answers would give, with a stand-in maker and number while they are empty; null when the
    /// answers give none yet (a symbol or a part still to choose, an answer the type refuses).</summary>
    private ComponentDraft? PreviewDraft()
    {
        if (Start is null)
        {
            return null;
        }

        var input = Input() with
        {
            Maker = PartStarts.IdFor(Maker, PartNumber) is null ? "maker" : Maker,
            PartNumber = PartStarts.IdFor(Maker, PartNumber) is null ? "new" : PartNumber,
        };
        if ((NeedsSymbol && input.Symbol is null) || (NeedsPart && input.Source is null) || Start.Start.Check(input) is not null)
        {
            return null;
        }

        try
        {
            return Start.Start.CreateDraft(input);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>A type's picture in the gallery: what it draws with its default answers.</summary>
    private SymbolDef? TypePicture(IPartStart start)
    {
        if (start.NeedsSymbol || start.NeedsPart)
        {
            return null;
        }

        try
        {
            var input = new PartStartInput("maker", "new", start.Category ?? ProductGroupId.Generic)
            {
                Options = start.Options.ToDictionary(o => o.Key, o => o.Default, StringComparer.Ordinal),
            };
            return start.Check(input) is null ? PictureOf(start.CreateDraft(input)) : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The first drawing of a draft (its own symbol, else the library's), else the box of its pins.</summary>
    private SymbolDef? PictureOf(ComponentDraft draft)
    {
        if (draft.Part.Functions.Count > 0 && draft.Part.Functions[0] is var map)
        {
            if (draft.Symbols.TryGetValue(map.Drawn(), out var own))
            {
                return Previews.Of(own);
            }

            if (_host.Library.Catalog.TryGetSymbol(map.Drawn(), out var held))
            {
                return Previews.Of(held);
            }
        }

        return draft.Part.ConnectionPoints.Any(p => p.Pins.Count > 0) ? Previews.Generated(draft.Part) : null;
    }

    private PartStartInput Input()
    {
        LibrarySymbol? symbol = null;
        if (NeedsSymbol && SelectedSymbol is not null && SymbolRef.TryParse(SelectedSymbol.Value, out var symbolId))
        {
            _host.Library.Catalog.TryGetSymbol(symbolId, out symbol);
        }

        var source = _copyOf ?? (NeedsPart && SelectedPart is not null ? SourcePart(SelectedPart.Value) : null);
        var category = SelectedCategory is null ? ProductGroupId.Generic : ProductGroupId.Parse(SelectedCategory.Value);
        return new PartStartInput(Maker, PartNumber, category, symbol, source)
        {
            Options = Options.ToDictionary(o => o.Option.Key, o => o.Value, StringComparer.Ordinal),
            Lookup = SelectedTarget is null ? null : new HostSymbolLookup(_host, PartEditorOpening.TargetOf(_host, SelectedTarget.Value)),
        };
    }

    partial void OnSelectedSymbolChanged(FieldChoice? value)
    {
        UpdatePreview();
        // PE-01, ADR 0023 §8: the category is pre-filled from the group the symbol's block starts.
        if (value is not null && SymbolRef.TryParse(value.Value, out var id) && _host.Library.Catalog.TryGetSymbol(id, out var symbol)
            && ProductGroups.StartingWith(_host.Library.Catalog, FunctionTypes.ForSymbol(symbol)) is { } category)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == category.Value) ?? SelectedCategory;
        }
    }

    partial void OnSelectedPartChanged(FieldChoice? value)
    {
        UpdatePreview();
        if (value is not null && SourcePart(value.Value) is { } part)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == part.Group.Value) ?? SelectedCategory;
        }
    }

    private Part? SourcePart(string id) =>
        PartId.TryParse(id, out var partId)
            ? _host.Store?.Current.LocalParts.GetValueOrDefault(partId) ?? (_host.Library.Catalog.TryGetPart(partId, out var held) ? held : null)
            : null;

    private bool CanCreate() =>
        Start is not null && SelectedTarget is not null && SelectedCategory is not null && PartStarts.IdFor(Maker, PartNumber) is not null && IdError is null
        && (!NeedsSymbol || SelectedSymbol is not null) && (!NeedsPart || SelectedPart is not null) && StartError is null;

    private bool _placeAfter;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void CreateAndPlace()
    {
        _placeAfter = CanPlaceAfter;
        Create();
        _placeAfter = false;
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (!CanCreate())
        {
            return;
        }

        Draft = Start!.Start.CreateDraft(Input());
        PlaceAfter = _placeAfter;
        Result = (Draft.Part, SelectedTarget!.Value);
        _host.Settings.Write(LastTargetKey, SelectedTarget.Value);
        Created?.Invoke(this, EventArgs.Empty);
    }
}
