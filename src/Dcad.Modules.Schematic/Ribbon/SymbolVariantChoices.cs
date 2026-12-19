// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Ribbon;

/// <summary>SR-SYM-05: the role of the one selected symbol (SY-22), following the selection and the document (undo, Properties, Change part).</summary>
internal sealed class SymbolVariantChoices : IRibbonChoices
{
    private readonly IUiHost _host;
    private DocumentStore? _store;

    public SymbolVariantChoices(IUiHost host)
    {
        _host = host;
        host.Selection.Changed += (_, _) => RaiseChanged();
        host.StoreChanged += (_, _) => Follow();
        Follow();
    }

    public event EventHandler? Changed;

    public string Current => Selected() is { } selected ? selected.Symbol.Function ?? string.Empty : string.Empty;

    public IReadOnlyList<string> Options
    {
        get
        {
            if (Selected() is not { } selected || selected.Symbol.IsBox || _host.Store is not { } store || !store.Current.Devices.TryGetValue(selected.Symbol.DeviceId, out var device)
                || !DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part))
            {
                return [];
            }

            return SymbolResolver.Roles(store.Current, store.Context.Parts, part);
        }
    }

    public void Choose(string choice)
    {
        if (Selected() is { } selected && selected.Symbol.Function != choice && _host.Store is { } store)
        {
            var result = store.Execute(new SetSymbolVariant(selected.Sheet, selected.Symbol.Id, choice));
            if (!result.Succeeded)
            {
                _host.Report(string.Join(" ", result.Errors.Select(e => e.Message)), MessageSeverity.Warning);
            }

            RaiseChanged();
        }
    }

    private void Follow()
    {
        if (_store is not null)
        {
            _store.DocumentChanged -= OnDocumentChanged;
        }

        _store = _host.Store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnDocumentChanged;
        }

        RaiseChanged();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private (SheetId Sheet, SymbolInstance Symbol)? Selected()
    {
        if (_host.Store is not { } store || _host.Selection.Symbols.Count != 1)
        {
            return null;
        }

        var id = _host.Selection.Symbols.First();
        foreach (var sheet in store.Current.Sheets.Values)
        {
            if (sheet.Symbols.TryGetValue(id, out var symbol))
            {
                return (sheet.Id, symbol);
            }
        }

        return null;
    }
}
