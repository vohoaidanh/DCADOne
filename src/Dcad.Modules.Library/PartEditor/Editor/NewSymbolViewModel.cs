// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>What a new symbol starts from (CR-52 b).</summary>
public enum SymbolStart
{
    /// <summary>Another symbol's drawing.</summary>
    Symbol,

    /// <summary>A box with the type's points.</summary>
    Box,

    Blank,

    /// <summary>The shapes of an SVG file.</summary>
    File,
}

/// <summary>A card of *Start from*.</summary>
public sealed partial class SymbolStartCard(SymbolStart start, string label, string glyph) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public SymbolStart Start { get; } = start;

    public string Label { get; } = label;

    public string Glyph { get; } = glyph;
}

/// <summary>A symbol to start from, with its picture.</summary>
public sealed record SymbolDrawingCard(LibrarySymbol Symbol)
{
    public string Name { get; } = SymbolMode.Name(Symbol);

    public SymbolDef Picture { get; } = Previews.Of(Symbol);
}

/// <summary>
/// The New symbol dialog (SD-01, CR-52 b): what the symbol draws, what it starts from, its name and the library it goes to;
/// the id is made from the name. What it draws is asked first and has no default, since the symbol is offered for that type
/// only. *Draw* leaves <see cref="Result"/> for the editor; nothing is saved until the editor saves.
/// </summary>
public sealed partial class NewSymbolViewModel : ObservableObject
{
    private static readonly SymbolRef Unnamed = SymbolRef.Parse(SymbolStarts.Namespace + "/new");

    private readonly IUiHost _host;
    private readonly List<LibrarySymbol> _extra; // drawings of other types the user chose, listed first
    private readonly IReadOnlyList<SymbolTypeChoice> _types;
    private readonly string _language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi" ? "vi" : "en";
    private IReadOnlyList<Primitive> _shapes = [];
    private byte[]? _file;
    private bool _startChosen;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasType), nameof(ShowsCount), nameof(PointsText))]
    private SymbolTypeChoice? _selectedType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsDrawings), nameof(ShowsCount), nameof(ShowsFile))]
    private SymbolStart _start = SymbolStart.Symbol;

    [ObservableProperty]
    private SymbolDrawingCard? _selectedDrawing;

    /// <summary>How many pins the box of a type with any number of them gets.</summary>
    [ObservableProperty]
    private string _pinCount = "2";

    [ObservableProperty]
    private string _fileHeight = "10";

    [ObservableProperty]
    private string? _fileName;

    [ObservableProperty]
    private string? _fileNote;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private FieldChoice? _selectedTarget;

    /// <param name="copyOf">Save as / Duplicate to edit: the symbol to start from.</param>
    /// <param name="type">What it has to draw (a piece of a new part): chosen, and the only one offered.</param>
    public NewSymbolViewModel(IUiHost host, LibrarySymbol? copyOf = null, FunctionTypeId? type = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _extra = copyOf is null ? [] : [copyOf];
        _types = type is { } asked
            ? PartEditorOpening.TypeOf(host, asked) is { } only ? [new SymbolTypeChoice(only)] : []
            : SymbolTypeChoice.All(host.Library.Catalog);
        Starts =
        [
            new(SymbolStart.Symbol, LibraryStrings.SymbolStartSymbol, "⧉"),
            new(SymbolStart.Box, LibraryStrings.SymbolStartBox, "▭"),
            new(SymbolStart.Blank, LibraryStrings.SymbolStartBlank, "＋"),
            new(SymbolStart.File, LibraryStrings.SymbolStartFile, "SVG"),
        ];
        Targets = PartEditorOpening.Targets(host);
        var last = host.Settings.Read(NewPartViewModel.LastTargetKey);
        _selectedTarget = Targets.FirstOrDefault(t => t.Value == last) ?? Targets.FirstOrDefault(t => t.Value == "user.local") ?? (Targets.Count > 0 ? Targets[0] : null);
        PickSymbol = ShowSymbolPickerAsync;
        FilterTypes();
        MarkStart();
        if (copyOf is not null)
        {
            SelectedType = Types.FirstOrDefault(t => t.Type.Id == FunctionTypes.ForSymbol(copyOf));
            Name = SymbolMode.Name(copyOf);
        }
        else if (type is not null)
        {
            SelectedType = Types.FirstOrDefault();
        }

        Update();
    }

    /// <summary>The dialog is done: created, or given up.</summary>
    public event EventHandler? Closed;

    /// <summary>The types the search leaves, by name.</summary>
    public ObservableCollection<SymbolTypeChoice> Types { get; } = [];

    public IReadOnlyList<SymbolStartCard> Starts { get; }

    /// <summary>The symbols that draw the type already.</summary>
    public ObservableCollection<SymbolDrawingCard> Drawings { get; } = [];

    public IReadOnlyList<FieldChoice> Targets { get; }

    public bool HasType => SelectedType is not null;

    public bool ShowsDrawings => Start == SymbolStart.Symbol;

    public bool ShowsCount => Start == SymbolStart.Box && SelectedType is { Type.IsDynamic: true };

    public bool ShowsFile => Start == SymbolStart.File;

    /// <summary>"Its points: 1, 2."</summary>
    public string PointsText => SelectedType is { } type ? LibraryStrings.Format(LibraryStrings.SymbolPointsLine, type.Points) : string.Empty;

    /// <summary>The id the name gives, shown small.</summary>
    public string IdText => Id?.Value ?? string.Empty;

    public SymbolDef? Preview { get; private set; }

    /// <summary>Why *Draw* is off: the first thing left to answer; null when nothing is.</summary>
    public string? ToDo => Targets.Count == 0 ? LibraryStrings.NoWritableTarget
        : SelectedType is null ? LibraryStrings.SymbolToDoType
        : Start == SymbolStart.Symbol && SelectedDrawing is null ? LibraryStrings.SymbolToDoDrawing
        : Start == SymbolStart.File && _shapes.Count == 0 ? LibraryStrings.SymbolToDoFile
        : Id is null ? LibraryStrings.SymbolToDoName
        : null;

    /// <summary>The symbol to draw and where it is saved, once *Draw* ran.</summary>
    public (LibrarySymbol Symbol, string Target)? Result { get; private set; }

    /// <summary>The symbol selection of *Another symbol…*: the dialog by default; tests answer it.</summary>
    public Func<IReadOnlyList<LibrarySymbol>, Task<LibrarySymbol?>> PickSymbol { get; set; }

    private SymbolRef? Id => SymbolStarts.IdFor(Name, id => PartEditorOpening.IsTaken(_host, id));

    partial void OnSearchChanged(string value) => FilterTypes();

    partial void OnSelectedTypeChanged(SymbolTypeChoice? value)
    {
        if (value is null)
        {
            return; // the list is being filtered; FilterTypes puts the choice back
        }

        var held = SelectedDrawing;
        Drawings.Clear();
        foreach (var symbol in _extra.Concat(Offered().Where(s => FunctionTypes.ForSymbol(s) == value.Type.Id)).DistinctBy(s => s.Id))
        {
            Drawings.Add(new SymbolDrawingCard(symbol));
        }

        SelectedDrawing = Drawings.FirstOrDefault(d => d.Symbol.Id == held?.Symbol.Id) ?? Drawings.FirstOrDefault();
        if (!_startChosen)
        {
            Start = Drawings.Count > 0 ? SymbolStart.Symbol : SymbolStart.Box;
        }

        Update();
    }

    partial void OnStartChanged(SymbolStart value)
    {
        MarkStart();
        Update();
    }

    partial void OnSelectedDrawingChanged(SymbolDrawingCard? value) => Update();

    partial void OnPinCountChanged(string value) => Update();

    partial void OnFileHeightChanged(string value) => ReadFile();

    partial void OnNameChanged(string value) => Update();

    partial void OnSelectedTargetChanged(FieldChoice? value) => Update();

    [RelayCommand]
    private void ChooseStart(SymbolStartCard? card)
    {
        if (card is not null)
        {
            _startChosen = true;
            Start = card.Start;
        }
    }

    /// <summary>A drawing of another type: it is listed beside the type's own and chosen.</summary>
    [RelayCommand]
    private async Task ChooseOtherAsync()
    {
        if (await PickSymbol(Offered()).ConfigureAwait(true) is not { } symbol)
        {
            return;
        }

        if (Drawings.FirstOrDefault(d => d.Symbol.Id == symbol.Id) is not { } card)
        {
            card = new SymbolDrawingCard(symbol);
            _extra.Insert(0, symbol);
            Drawings.Insert(0, card);
        }

        SelectedDrawing = card;
    }

    /// <summary>The bytes of the chosen file (the view picks it).</summary>
    public void UseFile(string name, byte[] bytes)
    {
        FileName = name;
        _file = bytes;
        ReadFile();
    }

    /// <summary>The file could not be read.</summary>
    public void FileFailed(string message) => FileNote = message;

    [RelayCommand(CanExecute = nameof(CanDraw))]
    private void Draw()
    {
        if (!CanDraw() || Id is not { } id || Made(id) is not { } symbol)
        {
            return;
        }

        Result = (symbol, SelectedTarget!.Value);
        _host.Settings.Write(NewPartViewModel.LastTargetKey, SelectedTarget.Value);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    private bool CanDraw() => ToDo is null && SelectedTarget is not null;

    private IReadOnlyList<LibrarySymbol> Offered() =>
        [.. (_host.Store?.Current.LocalSymbols.Values ?? []).Concat(_host.Library.Catalog.Symbols).DistinctBy(s => s.Id).OrderBy(s => s.Id)];

    private LibrarySymbol? Made(SymbolRef id)
    {
        if (SelectedType?.Type is not { } type)
        {
            return null;
        }

        var blank = SymbolStarts.Blank(id, _language, Name, type);
        return Start switch
        {
            SymbolStart.Symbol => SelectedDrawing is { } drawing ? SymbolStarts.From(blank, drawing.Symbol, type) : null,
            SymbolStart.Box => SymbolStarts.Box(blank, type, int.TryParse(PinCount.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 2),
            SymbolStart.File => _shapes.Count > 0 ? SymbolStarts.Shapes(blank, _shapes) : null,
            _ => blank,
        };
    }

    private void ReadFile()
    {
        if (_file is { } bytes)
        {
            var height = double.TryParse(FileHeight.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 10;
            var read = SvgImport.Read(bytes, height);
            _shapes = read.Shapes;
            FileNote = read.Error ?? LibraryStrings.Format(LibraryStrings.SvgImported, read.Shapes.Count, read.Skipped);
        }

        Update();
    }

    private void FilterTypes()
    {
        var held = SelectedType;
        Types.Clear();
        foreach (var type in _types.Where(t => t.Matches(Search)))
        {
            Types.Add(type);
        }

        SelectedType = held is not null && Types.Contains(held) ? held : null;
        if (held is not null && SelectedType is null)
        {
            Drawings.Clear();
            SelectedDrawing = null;
            Update();
        }
    }

    private void MarkStart()
    {
        foreach (var card in Starts)
        {
            card.IsSelected = card.Start == Start;
        }
    }

    private void Update()
    {
        Preview = Made(Id ?? Unnamed) is { } symbol && (symbol.Graphics.Count > 0 || symbol.Pins.Count > 0) ? Previews.Of(symbol) : null;
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(IdText));
        OnPropertyChanged(nameof(ToDo));
        DrawCommand.NotifyCanExecuteChanged();
    }

    private async Task<LibrarySymbol?> ShowSymbolPickerAsync(IReadOnlyList<LibrarySymbol> symbols)
    {
        var picker = new SymbolPickerViewModel(symbols);
        await _host.ShowDialogAsync(new Views.SymbolPickerDialog { DataContext = picker }).ConfigureAwait(true);
        return picker.Result;
    }
}
