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

/// <summary>The steps of New part (CR-52 c).</summary>
public enum NewPartStep
{
    Kind,
    Pieces,
    Number,
}

/// <summary>
/// The New part dialog (PE-01, CR-52 c), in three steps: what kind of part; its pieces, each with its drawing and its points on the
/// real pins; its maker, number, library and technical values. Save, and save and place, finish here; the full editor is for what the
/// steps do not ask. *Draw a new one* leaves the dialog for the symbol editor: the same view model is shown again afterwards, on the
/// same step with everything typed (<see cref="PartEditorOpening"/>). The channels of a controller are lines of a table, added by the
/// run (CR-53, <see cref="NewChannelsViewModel"/>); they are no pieces with a picture.
/// </summary>
public sealed partial class NewPartViewModel : ObservableObject, IChannelTable
{
    /// <summary>The last target used (PE-01), in the module's settings.</summary>
    public const string LastTargetKey = "part.lastTarget";

    /// <summary>The product groups offered as kinds before anything is searched, beside the types of <see cref="PartStarts.All"/>.</summary>
    private static readonly string[] CommonGroups = ["electrical/loads/solenoid", "electrical/sensing"];

    private readonly IUiHost _host;
    private readonly Part? _copyOf;
    private readonly IReadOnlyList<PartKindCard> _common;
    private readonly IReadOnlyList<PartKindCard> _more;
    private readonly IReadOnlyList<SymbolTypeChoice> _types;
    private readonly IReadOnlyList<ChannelType> _channelTypes;
    private readonly AttributeDef? _maxCurrent;
    private readonly Dictionary<string, string> _typedValues = new(StringComparer.Ordinal);
    private Part? _template; // the part as the kind or the copied part gives it, before anything is typed
    private bool _filling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKindStep), nameof(IsPiecesStep), nameof(IsNumberStep), nameof(Title))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    private NewPartStep _step = NewPartStep.Kind;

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
    public NewPartViewModel(IUiHost host, Part? copyOf = null, string? startId = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _copyOf = copyOf;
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
        Targets = PartEditorOpening.Targets(host);
        var last = host.Settings.Read(LastTargetKey);
        _selectedTarget = Targets.FirstOrDefault(t => t.Value == last) ?? Targets.FirstOrDefault(t => t.Value == "user.local") ?? (Targets.Count > 0 ? Targets[0] : null);
        FilterKinds();
        FilterTypes();
        if (copyOf is not null)
        {
            Maker = copyOf.Manufacturer;
            PartNumber = copyOf.Mpn + "-copy";
            Description = copyOf.Description;
            Start(Copy(copyOf), copyOf.Group);
            Step = NewPartStep.Number;
        }
        else if (_common.FirstOrDefault(c => c.Start.Id == startId) is { } chosen)
        {
            Kind = chosen;
            Step = NewPartStep.Pieces;
        }

        Update();
    }

    /// <summary>The dialog closes: the part is made, a drawing is wanted, or it was given up.</summary>
    public event EventHandler? Closed;

    public bool IsKindStep => Step == NewPartStep.Kind;

    public bool IsPiecesStep => Step == NewPartStep.Pieces;

    public bool IsNumberStep => Step == NewPartStep.Number;

    /// <summary>"New part: Relay".</summary>
    public string Title => Kind is { } kind && Step != NewPartStep.Kind ? $"{LibraryStrings.NewPartTitle}: {kind.Label}" : LibraryStrings.NewPartTitle;

    /// <summary>The kinds to choose from: the common ones, or what the search finds among every group of the libraries.</summary>
    public ObservableCollection<PartKindCard> Kinds { get; } = [];

    public IReadOnlyList<FieldChoice> Parts { get; }

    public IReadOnlyList<FieldChoice> Categories { get; }

    public IReadOnlyList<FieldChoice> Targets { get; }

    /// <summary>The questions of the chosen kind (a connector's rows and columns), answered in step two.</summary>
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

    /// <summary>The field of the pins no piece has.</summary>
    public bool ShowsPins => IsEditable && (ShowsChannels || Pieces.Count == 0 || PinsText.Trim().Length > 0);

    /// <summary>The technical values the kind and its pieces have.</summary>
    public ObservableCollection<PartValueViewModel> Values { get; } = [];

    public bool HasValues => Values.Count > 0;

    /// <summary>The id maker and part number give, live (PE-01).</summary>
    public string IdText => PartStarts.IdFor(Maker, PartNumber)?.Value ?? string.Empty;

    /// <summary>A page can take the part: a project is open.</summary>
    public bool CanPlace => _host.Store is not null;

    /// <summary>The first thing the step still needs, said in the footer; null when it can go on.</summary>
    public string? ToDo => Step switch
    {
        NewPartStep.Kind => IsCopying ? (SelectedPart is null ? LibraryStrings.NewPartChoosePart : null) : Kind is null ? LibraryStrings.PartToDoKind : null,
        NewPartStep.Pieces => PiecesProblem(),
        _ => PiecesProblem() ?? NumberProblem(),
    };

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
