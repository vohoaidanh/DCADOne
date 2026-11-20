// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Ribbon;

/// <summary>
/// The Wiring tab's wire defaults (SR-WIRE-04…06): CSA, colour and number for new wires, from the module's
/// <see cref="WireDefaults"/>. Picking a CSA or colour with wires selected also applies it to them, as one undo step;
/// the typed commands WIRECOLOR / WIRENUMBER do the same from the command line (and from the combos' "Type…").
/// </summary>
public static class WireDefaultEdits
{
    /// <summary>The usual automotive cross-sections (mm²) the CSA combo offers.</summary>
    public static IReadOnlyList<double> StandardCsas { get; } = [0.35, 0.5, 0.75, 1, 1.5, 2.5, 4, 6, 10, 16, 25, 35, 50];

    public static string FormatCsa(double csa) => csa.ToString("0.###", CultureInfo.InvariantCulture) + " mm²";

    /// <summary>A CSA as <see cref="FormatCsa"/> writes it, or a bare number; false unless it is above zero.</summary>
    public static bool TryParseCsa(string? text, out double csa)
    {
        csa = 0;
        return text is not null
            && double.TryParse(text.Replace("mm²", string.Empty, StringComparison.Ordinal).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out csa)
            && csa > 0;
    }

    /// <summary>The CSA for new wires, and for the selected wires.</summary>
    public static void SetCsa(IUiHost host, double csa)
    {
        ArgumentNullException.ThrowIfNull(host);
        SchematicPages.For(host).WireDefaults.LastCsaMm2 = csa;
        ApplyToSelectedWires(host, "WIRECSA", $"Wire CSA {FormatCsa(csa)}", w => w with { CsaMm2 = csa });
    }

    /// <summary>The colour for new wires, and for the selected wires; false (and a report) when it is not one colour or a
    /// BASE/STRIPE pair of the project's colour table.</summary>
    public static bool SetColor(IUiHost host, string color)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(color);
        var code = color.Trim().ToUpperInvariant();
        var table = host.Store?.Current.ColorTable;
        var parts = code.Split('/');
        if (code.Length == 0 || parts.Length > 2 || parts.Any(p => p.Length == 0)
            || (table is { Count: > 0 } && parts.Any(p => !table.ContainsKey(p))))
        {
            host.Report(SchematicStrings.Said("WIRECOLOR", SchematicStrings.MsgUnknownColour, color.Trim()), MessageSeverity.Warning);
            return false;
        }

        SchematicPages.For(host).WireDefaults.LastColor = code;
        ApplyToSelectedWires(host, "WIRECOLOR", $"Wire colour {code}", w => w with { Color = code });
        return true;
    }

    private static void ApplyToSelectedWires(IUiHost host, string name, string description, Func<Wire, Wire> change)
    {
        if (host.Store is not { } store)
        {
            return;
        }

        var commands = host.Selection.Wires
            .Select(id => store.Current.Wires.GetValueOrDefault(id))
            .OfType<Wire>()
            .Select(w => (Old: w, New: change(w)))
            .Where(x => x.New != x.Old)
            .Select(x => (IDocumentCommand)new UpdateWire(x.New))
            .ToList();
        if (commands.Count > 0 && store.Execute(new Transaction(description, commands)) is { Succeeded: false } result)
        {
            host.Report(SchematicStrings.Said(name, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }
    }
}

/// <summary>A wire-default combo: raises <see cref="Changed"/> when the defaults change, and - for what depends on the
/// project (the colour table, whether a typed number was used) - when the project or its document changes; one that
/// shows the selected wires (the Wire Tools tab) also when the selection changes.</summary>
internal abstract class WireDefaultChoices : IRibbonChoices
{
    private DocumentStore? _store;

    protected WireDefaultChoices(IUiHost host, bool followsDocument, bool followsSelection = false)
    {
        Host = host;
        FollowsSelection = followsSelection;
        Defaults = SchematicPages.For(host).WireDefaults;
        Defaults.Changed += (_, _) => RaiseChanged();
        if (followsSelection)
        {
            host.Selection.Changed += (_, _) => RaiseChanged();
        }

        if (followsDocument)
        {
            Follow();
            host.StoreChanged += (_, _) => Follow();
        }
    }

    public event EventHandler? Changed;

    public abstract string Current { get; }

    public abstract IReadOnlyList<string> Options { get; }

    protected IUiHost Host { get; }

    protected WireDefaults Defaults { get; }

    public abstract void Choose(string choice);

    /// <summary>The combo shows the selected wires' value instead of the defaults.</summary>
    protected bool FollowsSelection { get; }

    /// <summary>What the selected wires have in common; empty when they differ or no wire is selected.</summary>
    protected string CommonOfSelected(Func<Wire, string> value)
    {
        if (Host.Store?.Current is not { } document)
        {
            return string.Empty;
        }

        var values = Host.Selection.Wires.Where(document.Wires.ContainsKey).Select(id => value(document.Wires[id])).Distinct(StringComparer.Ordinal).ToList();
        return values.Count == 1 ? values[0] : string.Empty;
    }

    private void Follow()
    {
        if (ReferenceEquals(_store, Host.Store))
        {
            return;
        }

        if (_store is not null)
        {
            _store.DocumentChanged -= OnDocumentChanged;
        }

        _store = Host.Store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnDocumentChanged;
        }

        RaiseChanged();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>SR-WIRE-04: the CSA for new wires (and the selected ones). SR-WT-01 (<paramref name="ofSelection"/>) shows the selected wires' CSA instead.</summary>
internal sealed class CsaChoices(IUiHost host, bool ofSelection = false) : WireDefaultChoices(host, followsDocument: ofSelection, followsSelection: ofSelection)
{
    public override string Current => FollowsSelection ? CommonOfSelected(w => WireDefaultEdits.FormatCsa(w.CsaMm2)) : WireDefaultEdits.FormatCsa(Defaults.LastCsaMm2);

    public override IReadOnlyList<string> Options => [.. WireDefaultEdits.StandardCsas.Select(WireDefaultEdits.FormatCsa)];

    public override void Choose(string choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (WireDefaultEdits.TryParseCsa(choice, out var csa))
        {
            WireDefaultEdits.SetCsa(Host, csa);
        }
    }
}

/// <summary>SR-WIRE-05: the colour for new wires (and the selected ones) from the project's colour table; "Type…" asks
/// for any code or BASE/STRIPE pair on the command line (WIRECOLOR). SR-WT-02 (<paramref name="ofSelection"/>) shows the selected wires' colour instead.</summary>
internal sealed class ColorChoices(IUiHost host, bool ofSelection = false) : WireDefaultChoices(host, followsDocument: true, followsSelection: ofSelection), IRibbonChoices
{
    public override string Current => FollowsSelection ? CommonOfSelected(w => w.Color) : Defaults.LastColor;

    public override IReadOnlyList<string> Options =>
        [.. (Host.Store?.Current.ColorTable.Keys ?? []).Order(StringComparer.Ordinal), SchematicStrings.RibbonTypeOption];

    /// <summary>S9: each colour shows its swatch.</summary>
    public uint? ColourOf(string choice) =>
        Host.Store?.Current.ColorTable.TryGetValue(choice, out var colour) == true ? colour.Rgb : null;

    public override void Choose(string choice)
    {
        if (choice == SchematicStrings.RibbonTypeOption)
        {
            Host.RunCommand("WIRECOLOR");
        }
        else
        {
            WireDefaultEdits.SetColor(Host, choice);
        }
    }
}

/// <summary>SR-WIRE-06: the number of the next new wire - "auto" (the next free one) or a typed one (WIRENUMBER).</summary>
internal sealed class NumberChoices(IUiHost host) : WireDefaultChoices(host, followsDocument: true)
{
    public override string Current =>
        Host.Store?.Current is { } document && Defaults.TypedNumberPending(document) ? Defaults.NextNumber! : SchematicStrings.WireNumberAuto;

    public override IReadOnlyList<string> Options => [SchematicStrings.WireNumberAuto, SchematicStrings.RibbonTypeOption];

    public override void Choose(string choice)
    {
        if (choice == SchematicStrings.RibbonTypeOption)
        {
            Host.RunCommand("WIRENUMBER");
        }
        else
        {
            Defaults.NextNumber = null;
        }
    }
}

/// <summary>The active page's grid step (SR-HOME-20, docs/ui CV-04).</summary>
internal sealed class GridStepChoices : IRibbonChoices
{
    private static readonly double[] Steps = [1, 2.5, 5, 10];
    private static readonly string[] Labels = [.. Steps.Select(Format)];
    private readonly SchematicPages _pages;

    public GridStepChoices(IUiHost host)
    {
        _pages = SchematicPages.For(host);
        _pages.ActivePageChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;

    public string Current => Format(_pages.Active?.GridStepMm ?? SheetEditorViewModel.DefaultGridStepMm);

    public IReadOnlyList<string> Options => Labels;

    public void Choose(string choice)
    {
        var index = Array.IndexOf(Labels, choice);
        if (_pages.Active is { } page && index >= 0)
        {
            page.GridStepMm = Steps[index];
        }
    }

    private static string Format(double step) => step.ToString("0.###", CultureInfo.InvariantCulture) + " mm";
}

/// <summary>SR-WT-03: the number of the one selected wire; "Type…" asks for another (WIRENO).</summary>
internal sealed class SelectedWireNumberChoices(IUiHost host) : WireDefaultChoices(host, followsDocument: true, followsSelection: true)
{
    public override string Current => Host.Selection.Wires.Count == 1 ? CommonOfSelected(w => w.Number) : string.Empty;

    public override IReadOnlyList<string> Options => [SchematicStrings.RibbonTypeOption];

    public override void Choose(string choice) => Host.RunCommand("WIRENO");
}
