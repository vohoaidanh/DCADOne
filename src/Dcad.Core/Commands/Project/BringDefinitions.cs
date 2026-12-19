// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Variants;

namespace Dcad.Core.Commands.Project;

/// <summary>
/// SE-10: what a piece of another project refers to and this one lacks comes into it, so the piece can be pasted: the parts
/// with their symbols, function types and product groups, the locations, the wire colours and the variant options. What this
/// project has under the same id is never replaced. Runs before the commands that add the piece, in one <see cref="Transaction"/>.
/// </summary>
/// <param name="Piece">The piece with the definitions of the project it is from (<see cref="Of"/>).</param>
public sealed record BringDefinitions(ProjectDocument Piece) : DocumentCommand
{
    public override string Description => "Bring definitions";

    /// <summary>The definitions <paramref name="devices"/>, <paramref name="wires"/> and <paramref name="symbols"/> of
    /// <paramref name="source"/> need elsewhere.</summary>
    public static BringDefinitions Of(ProjectDocument source, IEnumerable<Device> devices, IEnumerable<Wire> wires, IEnumerable<SymbolInstance> symbols)
    {
        ArgumentNullException.ThrowIfNull(source);
        var page = new Sheet { Id = default, Number = 1, PlotFrameId = string.Empty, Symbols = ValueDictionary.FromValues(symbols, s => s.Id) };
        return new BringDefinitions(new ProjectDocument
        {
            Meta = source.Meta,
            Devices = ValueDictionary.FromValues(devices, d => d.Id),
            Wires = ValueDictionary.FromValues(wires, w => w.Id),
            Sheets = ValueDictionary.FromValues([page], s => s.Id),
            Locations = source.Locations,
            ColorTable = source.ColorTable,
            Options = source.Options,
            LocalParts = source.LocalParts,
            LocalSymbols = source.LocalSymbols,
            LocalFunctionTypes = source.LocalFunctionTypes,
            LocalProductGroups = source.LocalProductGroups,
        });
    }

    /// <summary><paramref name="document"/> with what it lacked.</summary>
    public ProjectDocument AddTo(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var definitions = new InMemoryPartCatalog(
            Piece.LocalParts.Values, Piece.LocalSymbols.Values, functionTypes: Piece.LocalFunctionTypes.Values, productGroups: Piece.LocalProductGroups.Values);

        // The piece as if it were drawn here, its own project being the library.
        var here = UsedParts.Embed(
            Piece with
            {
                LocalParts = document.LocalParts,
                LocalSymbols = document.LocalSymbols,
                LocalFunctionTypes = document.LocalFunctionTypes,
                LocalProductGroups = document.LocalProductGroups,
            },
            definitions);

        var expressions = Piece.Devices.Values.Select(d => d.VariantExpr).Concat(Piece.Wires.Values.Select(w => w.VariantExpr));
        return document with
        {
            LocalParts = here.LocalParts,
            LocalSymbols = here.LocalSymbols,
            LocalFunctionTypes = here.LocalFunctionTypes,
            LocalProductGroups = here.LocalProductGroups,
            // The rule that gives a location's connectors to a harness is about the harnesses of the other project.
            Locations = WithMissing(document.Locations, Piece.Locations, Piece.Devices.Values.Select(d => d.Location).OfType<string>(), l => l with { HarnessId = null }),
            ColorTable = WithMissing(document.ColorTable, Piece.ColorTable, Piece.Wires.Values.SelectMany(w => w.Color.Split('/')), c => c),
            Options = WithMissing(document.Options, Piece.Options, expressions.SelectMany(OptionsOf), o => o),
        };
    }

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context) => CommandResult.Success(AddTo(document));

    private static IEnumerable<string> OptionsOf(string? expression) =>
        !string.IsNullOrWhiteSpace(expression) && VariantExpression.TryParse(expression, out var parsed, out _) ? parsed.ReferencedCodes : [];

    private static ValueDictionary<string, T> WithMissing<T>(ValueDictionary<string, T> own, ValueDictionary<string, T> source, IEnumerable<string> used, Func<T, T> brought)
    {
        foreach (var code in used)
        {
            if (!own.ContainsKey(code) && source.TryGetValue(code, out var definition))
            {
                own = own.Add(code, brought(definition));
            }
        }

        return own;
    }
}
