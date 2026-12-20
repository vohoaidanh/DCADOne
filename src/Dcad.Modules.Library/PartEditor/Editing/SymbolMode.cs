// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The symbol mode of the component editor (K-07, D-89): one library symbol on its own, edited by the same session and
/// tools. The draft carries it under a part that only holds it - one port of its pins, one role mapping them one to
/// one - so the pin tool, the pin table and renames work unchanged; only the symbol is saved (an
/// <see cref="ISymbolSaveTarget"/>), never that part.
/// </summary>
public static class SymbolMode
{
    public const string Role = "symbol";

    public const string Port = "P";

    private const string CarrierMaker = "symbol";

    /// <summary>The draft of <paramref name="symbol"/> in symbol mode.</summary>
    public static ComponentDraft Draft(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var part = new Part
        {
            Id = PartId.Parse(CarrierMaker + "/" + symbol.Id.Value.Replace('/', '.')),
            Manufacturer = CarrierMaker,
            Mpn = Name(symbol),
            Description = symbol.Description,
            Group = ProductGroupId.Generic,
            ConnectionPoints = [new PortDef { Id = Port, Pins = [.. symbol.Pins.Select(p => new PinDef { Id = p.Id })] }],
            Functions =
            [
                new PartFunction
                {
                    Id = Role,
                    Type = FunctionTypes.ForSymbol(symbol),
                    Symbol = symbol.Id,
                    Points = ValueDictionary.Create(symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef(Port, p.Id)))),
                },
            ],
        };
        return new ComponentDraft(part) { Symbols = ValueDictionary<SymbolRef, LibrarySymbol>.Empty.SetItem(symbol.Id, symbol) };
    }

    /// <summary>Whether a part is only the carrier <see cref="Draft"/> makes.</summary>
    public static bool IsCarrier(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Id.Manufacturer == CarrierMaker && part.Functions is [{ Id: Role }];
    }

    /// <summary>The symbol a symbol-mode draft edits.</summary>
    public static LibrarySymbol? SymbolOf(ComponentDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.Part.Functions.FirstOrDefault(m => m.Id == Role) is { } map && draft.Symbols.TryGetValue(map.Drawn(), out var symbol) ? symbol : null;
    }

    /// <summary>A session on <paramref name="symbol"/>, checked as a symbol (<see cref="SymbolChecks"/>).</summary>
    /// <param name="typeOf">Finds a function type (the project's copies and the libraries').</param>
    public static PartEditSession Session(LibrarySymbol symbol, IPartSaveTarget target, Func<FunctionTypeId, FunctionDefinition?> typeOf, bool isNew = false)
    {
        ArgumentNullException.ThrowIfNull(typeOf);
        return new PartEditSession(Draft(symbol), target, isNew)
        {
            CheckDraft = d => SymbolOf(d) is { } now ? SymbolChecks.Of(now, typeOf(FunctionTypes.ForSymbol(now))) : [],
        };
    }

    /// <summary>The name to show (<see cref="LibrarySymbol.DisplayName"/>) in the UI language.</summary>
    public static string Name(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.DisplayName(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }

    /// <summary>
    /// SD-09: what saving <paramref name="symbol"/> over <paramref name="stored"/> does to <paramref name="parts"/> (the
    /// parts of the same target that map it). A pin renamed in place rewrites their maps; a removed pin one of them maps
    /// stops the save.
    /// </summary>
    public static SymbolSavePlan Plan(LibrarySymbol? stored, LibrarySymbol symbol, IEnumerable<Part> parts)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(parts);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var removed = new List<string>();
        if (stored is not null)
        {
            var now = symbol.Pins.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var before = stored.Pins.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            for (var i = 0; i < stored.Pins.Count; i++)
            {
                var id = stored.Pins[i].Id;
                if (now.Contains(id))
                {
                    continue;
                }

                if (i < symbol.Pins.Count && !before.Contains(symbol.Pins[i].Id))
                {
                    renamed[id] = symbol.Pins[i].Id;
                }
                else
                {
                    removed.Add(id);
                }
            }
        }

        var mapping = parts.Where(p => p.Functions.Any(m => m.Symbol == symbol.Id)).ToList();
        if (stored is not null && FunctionTypes.ForSymbol(stored) != FunctionTypes.ForSymbol(symbol)
            && mapping.Where(p => p.Functions.Any(m => m.Symbol == symbol.Id && m.Type != FunctionTypes.ForSymbol(symbol))).Select(p => p.Mpn).ToList() is { Count: > 0 } others)
        {
            return new SymbolSavePlan([], renamed, mapping.Count, LibraryStrings.Format(LibraryStrings.SymbolTypeUsed, string.Join(", ", others.Take(5))));
        }

        foreach (var pin in removed)
        {
            var users = mapping.Where(p => p.Functions.Any(m => m.Symbol == symbol.Id && m.Points.ContainsKey(pin))).Select(p => p.Mpn).ToList();
            if (users.Count > 0)
            {
                return new SymbolSavePlan([], renamed, mapping.Count, LibraryStrings.Format(LibraryStrings.SymbolPinMapped, pin, string.Join(", ", users)));
            }
        }

        var rewritten = new List<(Part Old, Part New)>();
        foreach (var part in mapping)
        {
            var maps = part.Functions.Select(m => m.Symbol != symbol.Id ? m : m with
            {
                Points = ValueDictionary.Create(m.Points.Select(kv => new KeyValuePair<string, LocalPinRef>(renamed.GetValueOrDefault(kv.Key, kv.Key), kv.Value))),
            }).ToList();
            var next = part with { Functions = [.. maps] };
            if (!next.Equals(part))
            {
                rewritten.Add((part, next));
            }
        }

        return new SymbolSavePlan(rewritten, renamed, mapping.Count, null);
    }
}

/// <summary>What a symbol save does (SD-09): the parts whose maps are rewritten, the pins renamed, how many parts of the
/// target map it, or why it cannot be saved.</summary>
public sealed record SymbolSavePlan(IReadOnlyList<(Part Old, Part New)> Rewritten, IReadOnlyDictionary<string, string> Renamed, int PartsMapping, string? Stop)
{
    /// <summary>The save preview lines (K-07).</summary>
    public IReadOnlyList<string> Lines()
    {
        var lines = Renamed.Select(r => LibraryStrings.Format(LibraryStrings.PreviewPinRenamed, r.Key, r.Value)).ToList();
        if (Rewritten.Count > 0)
        {
            lines.Add(LibraryStrings.Format(LibraryStrings.PreviewMapsRewritten, Rewritten.Count, string.Join(", ", Rewritten.Select(r => r.New.Mpn).Take(5))));
        }

        return lines;
    }
}

/// <summary>A target that saves the symbol of a symbol-mode draft (K-07), never the part carrying it.</summary>
public interface ISymbolSaveTarget : IPartSaveTarget
{
    /// <summary>What saving <paramref name="symbol"/> here does (SD-09), for the save preview.</summary>
    SymbolSavePlan Plan(LibrarySymbol symbol);
}

/// <summary>A library source (SD-09): the symbol file, then the files of the same source's parts whose maps follow a
/// rename (each revision + 1 by the service), one reload.</summary>
public sealed class LibrarySymbolTarget(ILibraryService library, string sourceId) : ISymbolSaveTarget
{
    private readonly LibraryPartTarget _source = new(library, sourceId);

    public string SourceId { get; } = sourceId;

    public string Name => _source.Name;

    public bool IsReadOnly => _source.IsReadOnly;

    public SymbolSavePlan Plan(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var stored = library.Catalog.TryGetSymbol(symbol.Id, out var held) && library.SourceOf(symbol.Id) == SourceId ? held : null;
        return SymbolMode.Plan(stored, symbol, library.Catalog.Parts.Where(p => p.SourceLibrary == SourceId));
    }

    public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(symbols);
        if (symbols.Count == 0)
        {
            return new PartSaveOutcome(true, null, part);
        }

        var symbol = symbols[0];
        if (previous is null && library.Catalog.TryGetSymbol(symbol.Id, out _))
        {
            return new PartSaveOutcome(false, LibraryStrings.Format(LibraryStrings.SymbolIdTaken, symbol.Id.Value));
        }

        var plan = Plan(symbol);
        if (plan.Stop is not null)
        {
            return new PartSaveOutcome(false, plan.Stop);
        }

        using var reload = library.DeferReload();
        var saved = library.SaveSymbol(SourceId, symbol);
        if (!saved.Succeeded)
        {
            return new PartSaveOutcome(false, saved.Error);
        }

        foreach (var (_, next) in plan.Rewritten)
        {
            var result = library.SavePart(SourceId, next);
            if (!result.Succeeded)
            {
                return new PartSaveOutcome(false, result.Error);
            }
        }

        return new PartSaveOutcome(true, null, part);
    }
}

/// <summary>The open project's own symbols (SD-09): one <see cref="Transaction"/> "Update symbol {0}" - the symbol, then
/// the project's parts whose maps follow a rename (their devices re-pinned as the part target does).</summary>
public sealed class ProjectSymbolTarget(Func<DocumentStore?> store) : ISymbolSaveTarget
{
    public string Name => LibraryStrings.ThisProject;

    public bool IsReadOnly => false;

    public SymbolSavePlan Plan(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var document = store()?.Current;
        return SymbolMode.Plan(document?.LocalSymbols.GetValueOrDefault(symbol.Id), symbol, document?.LocalParts.Values ?? []);
    }

    public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(symbols);
        if (store() is not { } open)
        {
            return new PartSaveOutcome(false, LibraryStrings.NoProject);
        }

        if (symbols.Count == 0)
        {
            return new PartSaveOutcome(true, null, part);
        }

        var symbol = symbols[0];
        if (previous is null && open.Current.LocalSymbols.ContainsKey(symbol.Id))
        {
            return new PartSaveOutcome(false, LibraryStrings.Format(LibraryStrings.SymbolIdTaken, symbol.Id.Value));
        }

        var plan = Plan(symbol);
        if (plan.Stop is not null)
        {
            return new PartSaveOutcome(false, plan.Stop);
        }

        IDocumentCommand[] commands =
        [
            new AddLocalSymbol(symbol),
            .. plan.Rewritten.Select(r => (IDocumentCommand)new UpdateLocalPart(r.New) { PinMap = PartDiff.Compare(r.Old, r.New).PinMap }),
        ];
        var result = open.Execute(new Transaction(LibraryStrings.Format(LibraryStrings.UpdateSymbolStep, symbol.Id.Value), commands));
        return result.Succeeded
            ? new PartSaveOutcome(true, null, part)
            : new PartSaveOutcome(false, string.Join("; ", result.Errors.Select(e => e.Message)));
    }
}
