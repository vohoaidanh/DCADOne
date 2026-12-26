// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Putting parts, symbols, devices, channel boxes and grounds in hand: what the palette, the dialogs and the typed commands end in. A part of <see cref="SchematicPages"/>.</summary>
public sealed class PlacingActions
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal PlacingActions(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    private readonly CatalogMemory _partChoice = new();

    private readonly CatalogMemory _symbolChoice = new();

    /// <summary>DL-10 (SR-INS-04, P): the Part selection dialog over the project and the catalog; null without a project.</summary>
    public CatalogSelectionViewModel? NewPartSelection() =>
        _host.Store is { } store
            ? new CatalogSelectionViewModel(SchematicStrings.PartDialogTitle, SchematicStrings.PartsSearch, SchematicStrings.PartDialogNote,
                CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library), _host.Settings, _partChoice)
            : null;

    /// <summary>DL-09 (SR-INS-17, Y): the Symbol selection dialog over the project and the catalog; null without a project.</summary>
    public CatalogSelectionViewModel? NewSymbolSelection() =>
        _host.Store is { } store
            ? new CatalogSelectionViewModel(SchematicStrings.SymbolDialogTitle, SchematicStrings.SymbolsSearch, SchematicStrings.SymbolDialogNote,
                CatalogRows.Symbols(store.Current, store.Context.Parts, _host.Library), _host.Settings, _symbolChoice)
            : null;

    /// <summary>
    /// NEWDEVICE (D-74): the New device dialog, with <paramref name="partText"/> (a part id) already chosen when given;
    /// its Choose part… goes to the Part selection dialog (DL-10) and back, keeping what was typed. A bad id is said,
    /// and the dialog opens without a part. What goes wrong is reported here: the caller discards the task.
    /// </summary>
    public async Task NewDeviceAsync(string? partText = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        try
        {
            var dialog = new NewDeviceViewModel(store, _pages.Dialogs.LastLocation);
            if (!string.IsNullOrWhiteSpace(partText) && !(PartId.TryParse(partText.Trim(), out var id) && dialog.Select(id)))
            {
                _host.Report(SchematicStrings.Format(SchematicStrings.UnknownLibraryId, "NEWDEVICE", partText.Trim()), MessageSeverity.Warning);
            }

            while (true)
            {
                await _host.ShowDialogAsync(new NewDeviceDialog { DataContext = dialog }).ConfigureAwait(true);
                if (dialog.CreatedDeviceId is not null)
                {
                    _pages.Dialogs.LastLocation = dialog.SelectedLocation?.Code; // CR-23: the next new device starts there
                }

                if (!dialog.WantsPart)
                {
                    return;
                }

                var selection = new CatalogSelectionViewModel(
                    SchematicStrings.NewDeviceChooseTitle,
                    SchematicStrings.PartsSearch,
                    SchematicStrings.NewDeviceChooseNote,
                    CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library),
                    _host.Settings,
                    _newDeviceChoice)
                {
                    AcceptLabel = SchematicStrings.CatalogChoose,
                };
                await ShowSelectionAsync(selection, s => CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library)).ConfigureAwait(true);
                dialog.PartRequestAnswered(); // Cancel, or the same part again, must not send the user back here
                if (selection.Chosen is PartId chosen)
                {
                    dialog.Select(chosen);
                }
            }
        }
#pragma warning disable CA1031 // a fault barrier around two dialogs: reported on the Output line, never lost
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
#pragma warning restore CA1031
        {
            _host.Report(SchematicStrings.Said("NEWDEVICE", ex.Message), MessageSeverity.Error);
        }
    }

    private readonly CatalogMemory _newDeviceChoice = new();

    /// <summary>Shows a selection dialog whose rows are read again whenever the libraries change while it is open (LB-12).</summary>
    internal async Task ShowSelectionAsync(CatalogSelectionViewModel selection, Func<DocumentStore, IReadOnlyList<CatalogRow>>? rows)
    {
        void OnLibraryChanged(object? sender, EventArgs e)
        {
            if (_host.Store is { } store)
            {
                selection.Reload(rows is null ? null : () => rows(store));
            }
        }

        _host.Library.Changed += OnLibraryChanged;
        try
        {
            await _host.ShowDialogAsync(new CatalogSelectionDialog { DataContext = selection }).ConfigureAwait(true);
        }
        finally
        {
            _host.Library.Changed -= OnLibraryChanged;
        }
    }

    /// <summary>PLACEPART (P): the Insert dialog on its Part tab (CR-37 a).</summary>
    public Task ChoosePartAsync() => InsertAsync(InsertPartTab);

    /// <summary>PLACESYM (Y): the Insert dialog on its Symbol tab (CR-37 a).</summary>
    public Task ChooseSymbolAsync() => InsertAsync(InsertSymbolTab);

    /// <summary>The Insert dialog's tab keys.</summary>
    public const string InsertPartTab = "part";

    public const string InsertSymbolTab = "symbol";

    /// <summary>
    /// CR-37 a: the Insert dialog (EPLAN's Insert Center) - a Part tab (CR-10's DL-10: each click a new device of the part) and a Symbol
    /// tab (DL-09: draw the function first, give it a part later), switched inside; it opens on <paramref name="tab"/>. A part chosen is in hand as PLACEPART puts it, a symbol as PLACESYM does.
    /// </summary>
    private async Task InsertAsync(string tab)
    {
        if (_pages.Active is null)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, tab == InsertSymbolTab ? "PLACESYM" : "PLACEPART"), MessageSeverity.Warning);
            return;
        }

        if (InsertSelection(tab) is not { } selection)
        {
            return;
        }

        await ShowSelectionAsync(selection, null).ConfigureAwait(true);
        if (selection.Chosen is PartId part)
        {
            PlacePart(part);
        }
        else if (selection.Chosen is SymbolRef symbol)
        {
            PlaceSymbol(symbol);
        }

        if (selection.Chosen is not null && selection.Rotation != Rotation.R0)
        {
            _pages.Active?.PlacementSetRotation(selection.Rotation); // CR-39: in hand as the preview showed it
        }
    }

    /// <summary>The Insert dialog's view model on <paramref name="tab"/>; null without a project.</summary>
    public CatalogSelectionViewModel? InsertSelection(string tab)
    {
        if (tab is not (InsertPartTab or InsertSymbolTab))
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Not a tab of the Insert dialog.");
        }

        if (_host.Store is not { } store)
        {
            return null;
        }

        CatalogTab[] tabs =
        [
            new(InsertPartTab, SchematicStrings.InsertTabPart, SchematicStrings.PartDialogTitle, SchematicStrings.PartsSearch, SchematicStrings.PartDialogNote,
                () => CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library), _partChoice) { Purpose = SchematicStrings.InsertPartPurpose, IsParts = true },
            new(InsertSymbolTab, SchematicStrings.InsertTabSymbol, SchematicStrings.SymbolDialogTitle, SchematicStrings.SymbolsSearch, SchematicStrings.SymbolDialogNote,
                () => CatalogRows.Symbols(store.Current, store.Context.Parts, _host.Library), _symbolChoice) { Purpose = SchematicStrings.InsertSymbolPurpose },
        ];
        return new CatalogSelectionViewModel(tabs, tab, _host.Settings) { ProjectName = store.Current.Meta.Name };
    }

    /// <summary>Placing a device from the Project tab arms PLACEDEVICE on the active page (the next click places it).</summary>
    public void PlaceDevice(DeviceId deviceId, string? role = null)
    {
        if (_pages.Active is not { } page)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PLACEDEVICE"), MessageSeverity.Warning);
            return;
        }

        PlaceOn(page, deviceId, role);
    }

    /// <summary>
    /// A device goes in hand on <paramref name="page"/>: its piece <paramref name="role"/>, or its next one. CR-50: a controller with no
    /// piece named asks which channels to draw in a box first; false then (nothing is in hand yet).
    /// </summary>
    internal bool PlaceOn(SheetEditorViewModel page, DeviceId deviceId, string? role)
    {
        if (role is null && _host.Store is { } store && store.Current.Devices.TryGetValue(deviceId, out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part) && ChannelBox.Suits(store.Current, store.Context.Parts, part))
        {
            BackgroundTask.Run(NewBoxAsync(page, part, deviceId, []));
            return false;
        }

        page.UsePlaceDevice(deviceId, role);
        return true;
    }

    /// <summary>
    /// CHANNELBOX (CR-50): the channels of the box selected are chosen again; with channels of one controller selected, they are offered
    /// for a new box they move into.
    /// </summary>
    public async Task ChannelBoxAsync()
    {
        if (_pages.Active is not { } page || _host.Store is not { } store || page.Sheet is not { } sheet)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "CHANNELBOX"), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        if (page.SelectedBox is { } box && document.Devices.TryGetValue(box.DeviceId, out var device)
            && DeviceParts.TryBody(document, store.Context.Parts, device, out var part))
        {
            var viewModel = new Boxes.ChannelBoxViewModel(document, store.Context.Parts, sheet.Id, part, box);
            await _host.ShowDialogAsync(new Boxes.ChannelBoxDialog { DataContext = viewModel }).ConfigureAwait(true);
            if (viewModel.Result is { } result && ReferenceEquals(_host.Store, store) && _pages.IsOpen(page))
            {
                page.SetBoxFunctions(box.Id, result.Functions, result.TakenOutAlone);
            }

            return;
        }

        if (ChannelsSelected(page) is { } channels)
        {
            await NewBoxAsync(page, channels.Part, channels.Device, channels.Functions).ConfigureAwait(true);
            return;
        }

        _host.Report(SchematicStrings.Said("CHANNELBOX", SchematicStrings.BoxSelectFirst), MessageSeverity.Warning);
    }

    /// <summary>The channels of one controller that are selected on <paramref name="page"/>, each drawn alone; null for any other selection.</summary>
    internal (DeviceId Device, Part Part, IReadOnlyList<string> Functions)? ChannelsSelected(SheetEditorViewModel page)
    {
        if (_host.Store is not { } store || page.Sheet is not { } sheet)
        {
            return null;
        }

        var symbols = page.SelectedSymbols.Select(id => sheet.Symbols[id]).ToList();
        return symbols.Count > 0 && symbols.TrueForAll(s => s.Only is not null && s.DeviceId == symbols[0].DeviceId)
            && store.Current.Devices.TryGetValue(symbols[0].DeviceId, out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part)
            && ChannelBox.Suits(store.Current, store.Context.Parts, part)
                ? (device.Id, part, [.. symbols.OrderByDescending(s => s.Position.Y).ThenBy(s => s.Position.X).SelectMany(s => s.Functions)])
                : null;
    }

    /// <summary>CR-50: which channels a new box draws - of <paramref name="device"/>, or (null) chosen in the dialog: a new device of the
    /// part or one that has channels left. The box then goes in hand, or the channels one by one.</summary>
    private async Task NewBoxAsync(SheetEditorViewModel page, Part part, DeviceId? device, IReadOnlyList<string> chosen)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Boxes.ChannelBoxViewModel(store.Current, store.Context.Parts, page.SheetId, part, device, chosen);
        if (device is { } full && viewModel.Rows.All(r => !r.CanChoose))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.BoxNothingLeft, store.Current.Devices[full].Tag));
            return;
        }

        await _host.ShowDialogAsync(new Boxes.ChannelBoxDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is not { } result || !ReferenceEquals(_host.Store, store) || !_pages.IsOpen(page))
        {
            return;
        }

        if (!result.OneByOne)
        {
            page.UsePlaceBox(result.Device, part.Id, result.Functions);
        }
        else if (result.Device is { } existing)
        {
            page.UsePlaceDevice(existing);
        }
        else
        {
            page.UsePlacePart(part.Id);
        }
    }

    /// <summary>A chosen (or dropped) part arms PLACEDEVICE on the active page: each click places a new device.</summary>
    /// <summary>
    /// GROUND / GND (SR-INS-07, CR-29, CR-30): a ground symbol in hand at once - as EPLAN and Capital place a ground or
    /// potential symbol straight from the ribbon. Without <paramref name="tag"/> it belongs to the ground point used last,
    /// else the first one, else a new one (GND1, made by the first click); when the project had ground points, the first
    /// click then asks which one it belongs to, with them listed and a new one offered (<see cref="AskGroundPoint"/>).
    /// <c>GROUND G2</c> picks or makes another with no question. Enter repeats it.
    /// </summary>
    /// <param name="style">The ground symbol's style when one was picked (the palette); null = the project's.</param>
    public void PlaceGround(string tag, string? style = null)
    {
        if (_pages.Active is not { } page || _host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "GROUND"), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        var grounds = GroundPoints(document, store.Context.Parts);
        var device = tag.Length > 0
            ? grounds.FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase))
            : grounds.FirstOrDefault(d => d.Id == _lastGround) ?? grounds.FirstOrDefault();
        var name = device?.Tag ?? (tag.Length > 0 ? tag : DeviceTagSuggester.Suggest(store.Context.Parts, ProductGroupId.GroundPoint, document.Devices.Values.Select(d => d.Tag)));
        var id = device?.Id ?? DeviceId.New();
        _lastGround = id;
        _groundToAsk = tag.Length == 0 && device is not null ? (page, id) : null;
        page.UsePlaceGround(id, name, style);
        _pages.InHand = Dcad.Sdk.Library.CatalogItemKey.Of(GroundStyle.SymbolOf(style ?? document.Settings.Drawing.GroundSymbol));
        _host.Report(SchematicStrings.Said("GROUND", SchematicStrings.GroundClickToPlace, name));
        _host.RepeatWith($"GROUND {name}");
    }

    private DeviceId? _lastGround;

    // CR-30: the ground placing whose first click asks which ground point the symbol belongs to.
    private (SheetEditorViewModel Editor, DeviceId Device)? _groundToAsk;

    /// <summary>Whether <paramref name="device"/>, just placed on that page, is the ground whose point is to be asked. The first placing on the page
    /// answers it, whatever it placed.</summary>
    internal bool TakesGroundQuestion(SheetEditorViewModel editor, DeviceId device)
    {
        if (_groundToAsk is not { } ask || ask.Editor != editor)
        {
            return false;
        }

        _groundToAsk = null;
        return ask.Device == device;
    }

    /// <summary>
    /// CR-30: after a ground symbol is placed: which ground point it belongs to - Enter keeps <paramref name="device"/>, the
    /// project's other ground points and a new one are listed to pick (typing a new name makes that one). Another answer
    /// places it again for that ground point, in the same undo step.
    /// </summary>
    internal void AskGroundPoint(SheetEditorViewModel editor, DeviceId device)
    {
        if (_host.Store is not { } store || editor.LastPlacedSymbol is not { } placed || !store.Current.Devices.TryGetValue(device, out var current))
        {
            return;
        }

        var document = store.Current;
        var fresh = DeviceTagSuggester.Suggest(store.Context.Parts, ProductGroupId.GroundPoint, document.Devices.Values.Select(d => d.Tag));
        var values = GroundValues(document, store.Context.Parts, device).Append(new CommandValue(fresh, SchematicStrings.GroundNewPoint)).ToList();
        _host.Ask("GROUND", SchematicStrings.Format(SchematicStrings.GroundWhichPoint, current.Tag), values, answer =>
        {
            var tag = answer.Trim();
            if (tag.Length == 0 || string.Equals(tag, current.Tag, StringComparison.OrdinalIgnoreCase) || _host.Store is not { } now)
            {
                return null;
            }

            var target = GroundPoints(now.Current, now.Context.Parts).FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase));
            var id = target?.Id ?? DeviceId.New();
            if (editor.PlaceGroundAgain(placed, id, target?.Tag ?? tag))
            {
                _lastGround = id;
                _host.Report(SchematicStrings.Said("GROUND", SchematicStrings.GroundMovedTo, target?.Tag ?? tag));
            }

            return null;
        });
    }

    /// <summary>CR-30: the project's ground points to pick from - tag, then how many symbols draw it (and its description);
    /// <paramref name="inUse"/> is said to be the one in use.</summary>
    internal static IEnumerable<CommandValue> GroundValues(ProjectDocument document, IPartCatalog parts, DeviceId? inUse = null) =>
        GroundPoints(document, parts).Select(d =>
        {
            var symbols = document.Sheets.Values.Sum(s => s.Symbols.Values.Count(x => x.DeviceId == d.Id));
            var detail = SchematicStrings.Format(SchematicStrings.GroundSymbolCount, symbols);
            detail = string.IsNullOrWhiteSpace(d.Description) ? detail : $"{d.Description} · {detail}";
            return new CommandValue(d.Tag, d.Id == inUse ? $"{SchematicStrings.GroundInUse} · {detail}" : detail);
        });

    /// <summary>The ground point devices of the project, by tag.</summary>
    internal static List<Device> GroundPoints(ProjectDocument document, IPartCatalog parts) =>
        [.. document.Devices.Values
            .Where(d => ConnectionDevices.Is(d, FunctionTypes.GroundPoint))
            .OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase)];

    public void PlacePart(PartId partId)
    {
        if (_pages.Active is not { } page)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PLACEDEVICE"), MessageSeverity.Warning);
            return;
        }

        if (_host.Store is { } store && PartResolver.TryResolve(store.Current, store.Context.Parts, partId, out var part) && ChannelBox.Suits(store.Current, store.Context.Parts, part))
        {
            _host.RepeatWith($"PLACEPART {partId}");
            BackgroundTask.Run(NewBoxAsync(page, part, null, [])); // CR-50: a controller asks which channels _pages page draws
            return;
        }

        if (page.UsePlacePart(partId))
        {
            _host.RepeatWith($"PLACEPART {partId}"); // DP-02: Enter takes the same part in hand again
        }
    }

    /// <summary>
    /// <c>PLACEPART &lt;id&gt;</c> / <c>PLACESYM &lt;id&gt;</c>, how another module places by name (D-70: the Library Manager's
    /// Place): the page last worked on comes back to the front when another tab (the manager) is active, then the part
    /// or symbol is in hand there. Says why when the id is unknown or the project has no page.
    /// </summary>
    public void PlaceById(string command, string text, bool symbol)
    {
        if (_pages.Active is null)
        {
            var page = _pages.LastPage is { } last && _host.Store?.Current.Sheets.ContainsKey(last) == true ? last
                : _host.Store?.Current.Sheets.Values.OrderBy(s => s.Number).Select(s => (SheetId?)s.Id).FirstOrDefault();
            if (page is { } sheet)
            {
                _pages.Open(sheet);
            }
        }

        if (symbol && SymbolRef.TryParse(text, out var symbolRef))
        {
            PlaceSymbol(symbolRef);
        }
        else if (!symbol && PartId.TryParse(text, out var partId))
        {
            PlacePart(partId);
        }
        else
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.UnknownLibraryId, command, text), MessageSeverity.Warning);
        }
    }

    /// <summary>Placing a symbol arms PLACESYM on the active page: its template part, with <paramref name="value"/> or the last one placed (SF-03).</summary>
    public void PlaceSymbol(SymbolRef symbolRef, string? value = null)
    {
        if (_pages.Active is not { } page)
        {
            _host.Report(SchematicStrings.PlaceSymbolOpenPage, MessageSeverity.Warning);
            return;
        }

        // CR-55: a ground symbol belongs to a ground point of the project, wherever it was picked (GROUND).
        if (GroundStyle.All.FirstOrDefault(s => GroundStyle.SymbolOf(s) == symbolRef) is { } ground)
        {
            PlaceGround(string.Empty, ground);
            return;
        }

        if (page.UsePlaceSymbol(symbolRef, value))
        {
            _host.RepeatWith($"PLACESYM {symbolRef}"); // DP-02
        }
    }
}
