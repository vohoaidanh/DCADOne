// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A symbol the picker offers: its id, its name and where it comes from.</summary>
public sealed record SymbolPickRow(LibrarySymbol Symbol)
{
    public string Id => Symbol.Id.Value;

    public string Detail => string.Join("  ·  ", new[] { Symbol.Description, Symbol.SourceLibrary ?? string.Empty }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

/// <summary>
/// The symbol selection of the component editor (DL-09 in this module, CE §9): *Add function ▸ From a library symbol…*.
/// A search over id, name and keywords, a list and a preview; Choose leaves <see cref="Result"/>.
/// </summary>
public sealed partial class SymbolPickerViewModel : ObservableObject
{
    private readonly IReadOnlyList<LibrarySymbol> _symbols;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
    private SymbolPickRow? _selected;

    [ObservableProperty]
    private SymbolDef? _preview;

    public SymbolPickerViewModel(IEnumerable<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        _symbols = [.. symbols.OrderBy(s => s.Id)];
        Filter();
    }

    public ObservableCollection<SymbolPickRow> Rows { get; } = [];

    /// <summary>The symbol chosen, once Choose was pressed.</summary>
    public LibrarySymbol? Result { get; private set; }

    public event EventHandler? Closed;

    partial void OnSearchChanged(string value) => Filter();

    partial void OnSelectedChanged(SymbolPickRow? value) => Preview = value is null ? null : Previews.Of(value.Symbol);

    private void Filter()
    {
        var words = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Rows.Clear();
        foreach (var symbol in _symbols.Where(s => words.All(w => Matches(s, w))))
        {
            Rows.Add(new SymbolPickRow(symbol));
        }

        Selected = Rows.FirstOrDefault(r => r.Symbol == Selected?.Symbol) ?? Rows.FirstOrDefault();
    }

    private static bool Matches(LibrarySymbol symbol, string word) =>
        symbol.Id.Value.Contains(word, StringComparison.OrdinalIgnoreCase)
        || symbol.Description.Contains(word, StringComparison.OrdinalIgnoreCase)
        || symbol.Names.Values.Any(n => n.Contains(word, StringComparison.OrdinalIgnoreCase))
        || symbol.Keywords.Any(k => k.Contains(word, StringComparison.OrdinalIgnoreCase));

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void Choose()
    {
        Result = Selected?.Symbol;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private bool CanChoose() => Selected is not null;

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
