// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>CE §7, a connection point: the part pin it is and that pin's data; renaming comes with the pin table (S4 e).</summary>
public sealed class PinSection : PartEditorSection
{
    public const string SectionId = "pin";

    private const string NotDrawn = "-";

    private readonly PartEditSession _session;
    private readonly List<EditorField> _fixed;
    private LocalPinRef? _pin;
    private string? _symbolPin;
    private string? _role;
    private string _title = string.Empty;

    public PinSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Session;
        _session = session;
        void Apply(IPartEdit edit) => session.Apply(edit);
        IReadOnlyList<FieldChoice> functions = [.. Enum.GetValues<PinFunction>().Select(f => new FieldChoice(f.ToString(), PinFunctionName(f)))];
        _fixed =
        [
            // CE-13: a new designation renames the part pin; links and every map follow (one step).
            new("partPin", LibraryStrings.FieldPartPin, FieldKind.Text, _ => _pin?.Pin ?? "?",
                v => _pin is { } pin ? PinEdits.Rename(session.Draft, pin, v) : null, Apply),
            new("port", LibraryStrings.FieldPort, FieldKind.ReadOnly, _ => _pin?.Port ?? string.Empty, null, Apply),
            new("pinName", LibraryStrings.FieldPinName, FieldKind.Text, p => PinOf(p)?.Name ?? string.Empty,
                v => Cell(PinCells.Name, v), Apply),
            new("pinFunction", LibraryStrings.FieldPinFunction, FieldKind.Choice, p => (PinOf(p)?.Function ?? PinFunction.Signal).ToString(),
                v => Cell(PinCells.Function, v), Apply, functions),
            new("maxCurrent", LibraryStrings.FieldMaxCurrent, FieldKind.Text, p => Number(PinOf(p)?.MaxCurrentA),
                v => Cell(PinCells.MaxCurrent, v), Apply),
            new("csa", LibraryStrings.FieldCsa, FieldKind.Text, p => Number(PinOf(p)?.RecommendedCsaMm2),
                v => Cell(PinCells.Csa, v), Apply),
            new("ioKind", LibraryStrings.FieldIoKind, FieldKind.Choice, p => PinOf(p)?.Io is { } io ? IoKinds.Code(io.Kind) : "-",
                v => Cell(PinCells.IoKind, v), Apply,
                [new FieldChoice("-", "–"), .. IoKinds.All.Select(k => new FieldChoice(IoKinds.Code(k), $"{IoKinds.Code(k)}  {k}"))]),
            new("channel", LibraryStrings.FieldChannel, FieldKind.Text, p => PinOf(p)?.Io?.ChannelName ?? string.Empty,
                v => Cell(PinCells.Channel, v), Apply),
            new("symbolPin", LibraryStrings.FieldSymbolPin, FieldKind.ReadOnly, _ => _symbolPin ?? "–", null, Apply),
        ];
        Fields = _fixed;
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public IReadOnlyList<EditorField> Fields { get; private set; }

    public LocalPinRef? Pin => _pin;

    public static string PinFunctionName(PinFunction function) => function switch
    {
        PinFunction.Signal => LibraryStrings.PinFnSignal,
        PinFunction.Power => LibraryStrings.PinFnPower,
        PinFunction.Ground => LibraryStrings.PinFnGround,
        PinFunction.CanH => LibraryStrings.PinFnCanH,
        PinFunction.CanL => LibraryStrings.PinFnCanL,
        PinFunction.LinBus => LibraryStrings.PinFnLinBus,
        PinFunction.Shield => LibraryStrings.PinFnShield,
        PinFunction.NotConnected => LibraryStrings.PinFnNotConnected,
        _ => LibraryStrings.PinFnOther,
    };

    /// <summary>A part pin, or one connection point alone (an unmapped one of a shared drawing shows ? to map).</summary>
    public override bool AppliesTo(EditorSelection selection) =>
        selection?.Kind == SelectionKind.Pin
        || (selection?.Kind == SelectionKind.Drawing && selection.Items is { Pins.Count: 1, Primitives.Count: 0, Anchors.Count: 0 });

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var function = selection?.Role is { } role ? functions.FirstOrDefault(f => f.Role == role) : null;
        _role = function?.Role;
        if (selection?.Kind == SelectionKind.Drawing && selection.Items.Pins.Count == 1)
        {
            _symbolPin = selection.Items.Pins.First();
            _pin = function?.PartPinOf(_symbolPin);
        }
        else
        {
            _pin = selection?.Pin;
            _symbolPin = _pin is { } pin ? function?.SymbolPinOf(pin) : null;
        }

        _title = LibraryStrings.Format(LibraryStrings.SectionPin, _pin?.Pin ?? _symbolPin ?? "?");

        // CE-13 mapping by clicking: which part pin this connection point is drawn as.
        if (_role is { } mapRole && _symbolPin is { } symbolPin)
        {
            IReadOnlyList<FieldChoice> pins =
            [
                new(NotDrawn, LibraryStrings.NotDrawn),
                .. _session.Draft.ConnectionPoints.SelectMany(port => port.Pins.Select(x => new FieldChoice($"{port.Id}.{x.Id}", $"{port.Id}.{x.Id}  {x.Name}".TrimEnd()))),
            ];
            var drawnAs = new EditorField("drawnAs", LibraryStrings.FieldDrawnAs, FieldKind.Choice, _ => _pin is { } p ? $"{p.Port}.{p.Pin}" : NotDrawn,
                v => PinEdits.MapPin(mapRole, symbolPin, v == NotDrawn ? null : ParseRef(v)), e => _session.Apply(e), pins);
            Fields = [drawnAs, .. _fixed];
        }
        else
        {
            Fields = _fixed;
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Fields));
    }

    private static LocalPinRef? ParseRef(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 ? new LocalPinRef(text[..dot], text[(dot + 1)..]) : null;
    }

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var field in Fields)
        {
            field.Refresh(part, editable && PinOf(part) is not null);
        }
    }

    public override bool Shows(string field) => field == "pins";

    /// <summary>Empty = none; otherwise a number ≥ 0 (a comma is read as the decimal point).</summary>
    internal static bool ParseNumber(string text, out double? value)
    {
        value = null;
        var trimmed = text.Trim().Replace(',', '.');
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n >= 0)
        {
            value = n;
            return true;
        }

        return false;
    }

    private static string Number(double? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>The same edit the pin grid makes for this cell (D-98).</summary>
    private IPartEdit? Cell(string cell, string value) =>
        _pin is { } pin ? PinCells.Edit(_session.Draft, pin, cell, value) : null;

    private PinDef? PinOf(Part part) =>
        _pin is { } pin ? part.ConnectionPoints.FirstOrDefault(p => p.Id == pin.Port)?.Pins.FirstOrDefault(x => x.Id == pin.Pin) : null;
}
