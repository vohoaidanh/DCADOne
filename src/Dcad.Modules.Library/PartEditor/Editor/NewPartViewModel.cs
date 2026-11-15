// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

/// <summary>A start choice of the New part dialog (a radio button), over an <see cref="IPartStart"/>.</summary>
public sealed partial class StartChoice(IPartStart start, Action<StartChoice> chosen) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public IPartStart Start { get; } = start;

    public string Label => Start.Label;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            chosen(this);
        }
    }
}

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
    private string _maker = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IdText), nameof(IdError), nameof(HasIdError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _partNumber = string.Empty;

    [ObservableProperty]
    private FieldChoice? _selectedCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IdError), nameof(HasIdError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private FieldChoice? _selectedTarget;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private FieldChoice? _selectedSymbol;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private FieldChoice? _selectedPart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsSymbol), nameof(NeedsPart), nameof(StartError), nameof(HasStartError))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private StartChoice? _start;

    /// <param name="copyOf">Save as / Duplicate to edit: the part to copy, chosen already.</param>
    public NewPartViewModel(IUiHost host, Part? copyOf = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _copyOf = copyOf;
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        Categories = [.. PartCategories.Known.Select(c => new FieldChoice(c.Value, CategoryNames.Of(c))).OrderBy(c => c.Label, order)];
        Starts = [.. PartStarts.All.Select(s => new StartChoice(s, chosen => Start = chosen))];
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
        SelectedCategory = Categories.FirstOrDefault(c => c.Value == (copyOf?.Category ?? PartCategory.Generic).Value);
        var startId = copyOf is null ? "blank" : "copy";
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
        if (_copyOf is null && value?.Start.Category is { } category)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == category.Value) ?? SelectedCategory;
        }
    }

    private void OnOptionChanged()
    {
        OnPropertyChanged(nameof(StartError));
        OnPropertyChanged(nameof(HasStartError));
        CreateCommand.NotifyCanExecuteChanged();
    }

    private PartStartInput Input()
    {
        LibrarySymbol? symbol = null;
        if (NeedsSymbol && SelectedSymbol is not null && SymbolRef.TryParse(SelectedSymbol.Value, out var symbolId))
        {
            _host.Library.Catalog.TryGetSymbol(symbolId, out symbol);
        }

        var source = _copyOf ?? (NeedsPart && SelectedPart is not null ? SourcePart(SelectedPart.Value) : null);
        var category = SelectedCategory is null ? PartCategory.Generic : PartCategory.Parse(SelectedCategory.Value);
        return new PartStartInput(Maker, PartNumber, category, symbol, source)
        {
            Options = Options.ToDictionary(o => o.Option.Key, o => o.Value, StringComparer.Ordinal),
            Lookup = SelectedTarget is null ? null : new HostSymbolLookup(_host, PartEditorOpening.TargetOf(_host, SelectedTarget.Value)),
        };
    }

    partial void OnSelectedSymbolChanged(FieldChoice? value)
    {
        // PE-01: the category is pre-filled from the symbol's.
        if (value is not null && SymbolRef.TryParse(value.Value, out var id) && _host.Library.Catalog.TryGetSymbol(id, out var symbol) && symbol.Category is { } category)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == category.Value) ?? SelectedCategory;
        }
    }

    partial void OnSelectedPartChanged(FieldChoice? value)
    {
        if (value is not null && SourcePart(value.Value) is { } part)
        {
            SelectedCategory = Categories.FirstOrDefault(c => c.Value == part.Category.Value) ?? SelectedCategory;
        }
    }

    private Part? SourcePart(string id) =>
        PartId.TryParse(id, out var partId)
            ? _host.Store?.Current.LocalParts.GetValueOrDefault(partId) ?? (_host.Library.Catalog.TryGetPart(partId, out var held) ? held : null)
            : null;

    private bool CanCreate() =>
        Start is not null && SelectedTarget is not null && SelectedCategory is not null && PartStarts.IdFor(Maker, PartNumber) is not null && IdError is null
        && (!NeedsSymbol || SelectedSymbol is not null) && (!NeedsPart || SelectedPart is not null) && StartError is null;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (!CanCreate())
        {
            return;
        }

        Draft = Start!.Start.CreateDraft(Input());
        Result = (Draft.Part, SelectedTarget!.Value);
        _host.Settings.Write(LastTargetKey, SelectedTarget.Value);
        Created?.Invoke(this, EventArgs.Empty);
    }
}
