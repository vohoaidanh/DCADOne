// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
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

/// <summary>A kind of part in step one (CR-52 c): its picture - what it draws - or a glyph when it draws nothing yet.</summary>
public sealed partial class PartKindCard(IPartStart start, SymbolDef? picture) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public IPartStart Start { get; } = start;

    public string Label => Start.Label;

    public SymbolDef? Picture { get; } = picture;

    /// <summary>A picture with something in it.</summary>
    public bool HasPicture => Picture is { } drawn && (drawn.Graphics.Count > 0 || drawn.PinAnchors.Count > 0);

    public string Glyph => Start.Id switch
    {
        "connector" => "⊞",
        "module" => "▦",
        _ => "＋",
    };

    public bool Matches(string words) => SymbolStarts.WithoutAccents(words)
        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .All(w => SymbolStarts.WithoutAccents(Label).Contains(w, StringComparison.OrdinalIgnoreCase) || Start.Id.Contains(w, StringComparison.OrdinalIgnoreCase));
}

/// <summary>A technical value asked in step three (a coil's voltage), by its definition; kept in its base unit (CR-19).</summary>
public sealed partial class PartValueViewModel(AttributeDef definition, string text, Action changed) : ObservableObject
{
    [ObservableProperty]
    private string _text = text;

    public AttributeDef Definition { get; } = definition;

    public string Label { get; } = definition.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
        + (definition.UnitLabel() is { } unit ? $" ({unit})" : string.Empty);

    public bool IsChoice => Definition.Kind == AttributeKind.Choice;

    public IReadOnlyList<string> Choices { get; } = [string.Empty, .. definition.Choices];

    /// <summary>The value to keep; null when what is typed is none.</summary>
    public string? Stored => Definition.ParseValue(Text ?? string.Empty);

    partial void OnTextChanged(string value) => changed();
}

/// <summary>CR-55: a part changed where it is: its target (a library's id or the project), and the library that holds the same part too.</summary>
public sealed record EditedPart(Part Part, string Target, FieldChoice? Also = null);

/// <summary>
/// The New component dialog (PE-01, CR-52 c; one page since CR-55): what it is; its maker and number; its pieces, each with its drawing and
/// its points on the real pins; its technical values. Save, and save and place, finish here; the full editor is for what the page does
/// not ask. *Draw it yourself* leaves the dialog for the symbol editor: the same view model is shown again afterwards, with everything
/// typed (<see cref="PartEditorOpening"/>). The channels of a controller are lines of a table, added by the
/// run (CR-53, <see cref="NewChannelsViewModel"/>); they are no pieces with a picture.
/// </summary>
public sealed partial class NewPartViewModel : ObservableObject, IChannelTable
{
    /// <summary>The last target used (PE-01), in the module's settings.</summary>
    public const string LastTargetKey = "part.lastTarget";

    /// <summary>The maker of the last part made here: offered for the next one.</summary>
    public const string LastMakerKey = "part.lastMaker";

    /// <summary>The product groups offered as kinds before anything is searched, beside the types of <see cref="PartStarts.All"/>.</summary>
    private static readonly string[] CommonGroups = ["electrical/loads/solenoid", "electrical/sensing"];

    private readonly IUiHost _host;
    private readonly Part? _copyOf;
    private readonly EditedPart? _edited;
    private readonly IReadOnlyList<PartKindCard> _common;
    private readonly IReadOnlyList<PartKindCard> _more;
    private readonly IReadOnlyList<SymbolTypeChoice> _types;
    private readonly IReadOnlyList<ChannelType> _channelTypes;
    private readonly AttributeDef? _maxCurrent;
    private readonly Dictionary<string, string> _typedValues = new(StringComparer.Ordinal);
    private Part? _template; // the part as the kind or the copied part gives it, before anything is typed
    private bool _filling;

    [ObservableProperty]
    private string _kindSearch = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private PartKindCard? _kind;

    /// <summary>*Copy an existing part*: the field to choose it is shown.</summary>
    [ObservableProperty]
    private bool _isCopying;

    [ObservableProperty]
    private FieldChoice? _selectedPart;

    /// <summary>The pins no piece has: a module's, a connector's; <c>1..48</c> is a row of them.</summary>
    [ObservableProperty]
    private string _pinsText = string.Empty;

    /// <summary>The types to add a piece of are shown.</summary>
    [ObservableProperty]
    private bool _isAdding;

    [ObservableProperty]
    private string _pieceSearch = string.Empty;

    [ObservableProperty]
    private SymbolTypeChoice? _addedType;

    [ObservableProperty]
    private string _maker = string.Empty;

    [ObservableProperty]
    private string _partNumber = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private FieldChoice? _selectedCategory;

    [ObservableProperty]
    private FieldChoice? _selectedTarget;

    [ObservableProperty]
    private string? _error;

    /// <param name="copyOf">Save as / Duplicate to edit: the part to copy, chosen already.</param>
    /// <param name="startId">The kind chosen when the dialog opens (NEWCONNECTOR: <c>connector</c>).</param>
    /// <param name="edited">CR-55: the part to change where it is kept, on the same page a new one is made on.</param>
    public NewPartViewModel(IUiHost host, Part? copyOf = null, string? startId = null, EditedPart? edited = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _copyOf = copyOf;
        _edited = edited;
        var catalog = host.Library.Catalog;
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        var groups = catalog.ProductGroups.Where(g => ProductGroups.KindOf(catalog, g.Id) == PartKind.Device && ProductGroups.StartingFunctionsOf(catalog, g.Id).Count > 0).ToList();
        var types = PartStarts.All.Where(s => !s.NeedsPart).ToList();
        _common =
        [
            .. types.Where(s => s.Id is not ("connector" or "module" or "blank")).Select(Card),
            .. groups.Where(g => CommonGroups.Contains(g.Id.Value)).Select(g => Card(PartStarts.OfGroup(catalog, g))),
            .. types.Where(s => s.Id is "connector" or "module" or "blank").Select(Card),
        ];
        _more = [.. groups.Where(g => _common.All(c => c.Start.Category != g.Id)).Select(g => Card(PartStarts.OfGroup(catalog, g))).OrderBy(c => c.Label, order)];
        _types = SymbolTypeChoice.All(catalog);
        _channelTypes = PartChannels.TypesOf(catalog, host.Store?.Current);
        _maxCurrent = host.Library.AttributeDefs.FirstOrDefault(d => d.Key == DeviceIo.MaxCurrent);
        NewChannels = new NewChannelsViewModel(this, _channelTypes, _maxCurrent);
        PickedChannels.CollectionChanged += (_, _) => TellPicked();
        Categories = [.. PartCategories.Of(catalog).Select(c => new FieldChoice(c.Value, CategoryNames.Of(catalog, c))).OrderBy(c => c.Label, order)];
        var parts = (host.Store?.Current.LocalParts.Values ?? []).Concat(catalog.Parts).DistinctBy(p => p.Id).OrderBy(p => p.Id);
        Parts = [.. parts.Select(p => new FieldChoice(p.Id.Value, $"{p.Id}  ·  {p.Description}"))];
        Makers = [.. catalog.Parts.Select(p => p.Manufacturer).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).Order(order)];
        Targets = PartEditorOpening.Targets(host);
        var last = host.Settings.Read(LastTargetKey);
        _selectedTarget = Targets.FirstOrDefault(t => t.Value == last) ?? Targets.FirstOrDefault(t => t.Value == "user.local") ?? (Targets.Count > 0 ? Targets[0] : null);
        _maker = host.Settings.Read(LastMakerKey) ?? string.Empty;
        FilterKinds();
        FilterTypes();
        if (edited is not null)
        {
            Targets = [Targets.FirstOrDefault(t => t.Value == edited.Target) ?? new FieldChoice(edited.Target, edited.Target)];
            SelectedTarget = Targets[0];
            Maker = edited.Part.Manufacturer;
            PartNumber = edited.Part.Mpn;
            Description = edited.Part.Description;
            Start(PartFunctions.WrittenOut(edited.Part, catalog), edited.Part.Group);
        }
        else if (copyOf is not null)
        {
            Maker = copyOf.Manufacturer;
            PartNumber = copyOf.Mpn + "-copy";
            Description = copyOf.Description;
            Start(Copy(copyOf), copyOf.Group);
        }
        else if (_common.FirstOrDefault(c => c.Start.Id == startId) is { } chosen)
        {
            Kind = chosen;
        }

        Update();
    }

    /// <summary>The dialog closes: the part is made, a drawing is wanted, or it was given up.</summary>
    public event EventHandler? Closed;

    /// <summary>What a copy copies is settled; anything else can still become another kind.</summary>
    public bool CanChooseKind => _copyOf is null && _edited is null;

    /// <summary>A part that exists is changed: its maker and number, which are its id, stay.</summary>
    public bool IsEditing => _edited is not null;

    /// <summary>The id of the part that is changed; null for a new one.</summary>
    public string? IdOfEdited => _edited?.Part.Id.Value;

    /// <summary>The library that holds the part too, when it is the project's copy that is changed; null when none does.</summary>
    public string? AlsoLibraryText => _edited?.Also is { } also ? LibraryStrings.Format(LibraryStrings.EditAlsoIn, also.Label) : null;

    /// <summary>The library's copy is changed with the project's.</summary>
    [ObservableProperty]
    private bool _changesLibraryToo = true;

    /// <summary>What is to be known before anything is typed: the part is dcad's own, so a copy of it is made. Null for nothing.</summary>
    public string? Note { get; init; }

    /// <summary>The makers the libraries know.</summary>
    public IReadOnlyList<string> Makers { get; }

    /// <summary>The known maker that begins with what is typed, written as the libraries write it; null when none or several do.</summary>
    public string? MakerFor(string typed) =>
        typed is { Length: > 1 } && Makers.Where(m => m.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).Take(2).ToList() is [var only] ? only : null;

    /// <summary>"New part: Relay".</summary>
    public string Title => _edited is { } edited ? $"{LibraryStrings.EditPartTitle}: {edited.Part.Manufacturer} {edited.Part.Mpn}" : Kind is { } kind ? $"{LibraryStrings.NewPartTitle}: {kind.Label}" : LibraryStrings.NewPartTitle;

    /// <summary>The kinds to choose from: the common ones, or what the search finds among every group of the libraries.</summary>
    public ObservableCollection<PartKindCard> Kinds { get; } = [];

    public IReadOnlyList<FieldChoice> Parts { get; }

    public IReadOnlyList<FieldChoice> Categories { get; }

    public IReadOnlyList<FieldChoice> Targets { get; private set; }

    /// <summary>The questions of the chosen kind (a connector's rows and columns), answered beside the pieces.</summary>
    public ObservableCollection<StartOptionViewModel> Options { get; } = [];

    public bool HasOptions => Options.Count > 0;

    public ObservableCollection<PartPieceViewModel> Pieces { get; } = [];

    public bool HasPieces => Pieces.Count > 0;

    /// <summary>The types of *Add a piece*, those of the kind first.</summary>
    public ObservableCollection<SymbolTypeChoice> PieceTypes { get; } = [];

    /// <summary>How the pins of the part are written.</summary>
    private PinNames Names { get; set; } = new([]);

    /// <summary>There is a part to type the pieces and pins of.</summary>
    public bool IsEditable => _template is not null;

    /// <summary>The field of the pins no piece has; those of a controller are lines of its table.</summary>
    public bool ShowsPins => IsEditable && ((Pieces.Count == 0 && !ShowsChannels) || PinsText.Trim().Length > 0);

    /// <summary>The technical values the kind and its pieces have.</summary>
    public ObservableCollection<PartValueViewModel> Values { get; } = [];

    public bool HasValues => Values.Count > 0;

    /// <summary>The id maker and part number give, live (PE-01).</summary>
    public string IdText => PartStarts.IdFor(Maker, PartNumber)?.Value ?? string.Empty;

    /// <summary>A page can take the part: a project is open.</summary>
    public bool CanPlace => _host.Store is not null;

    /// <summary>A new part goes onto the page it is made for; one that is changed is there already.</summary>
    public bool PlacesByDefault => CanPlace && !IsEditing;

    /// <summary>The first thing still missing, said in the footer; null when it can be saved.</summary>
    public string? ToDo => _template is null && IsCopying ? LibraryStrings.NewPartChoosePart
        : _template is null && Kind is null ? LibraryStrings.PartToDoKind
        : PiecesProblem() ?? NumberProblem();

    /// <summary>The part made and its target.</summary>
    public (Part Part, string Target)? Result { get; private set; }

    /// <summary>It is saved: there is nothing left to open.</summary>
    public bool IsSaved { get; private set; }

    public bool PlaceAfter { get; private set; }

    /// <summary>The piece a symbol is to be drawn for; the dialog is shown again once it is (<see cref="Resume"/>).</summary>
    public PartPieceViewModel? DrawFor { get; private set; }

    /// <summary>Back from the symbol editor: the symbol drawn is the piece's, when it is of its type.</summary>
    public void Resume(LibrarySymbol? drawn)
    {
        var piece = DrawFor;
        DrawFor = null;
        Error = null;
        if (piece is null || drawn is null)
        {
            return;
        }

        if (FunctionTypes.ForSymbol(drawn) != piece.TypeId)
        {
            Error = LibraryStrings.Format(LibraryStrings.PieceDrawingOther, SymbolMode.Name(drawn), piece.Name);
            return;
        }

        piece.UseDrawing(drawn);
    }
}
