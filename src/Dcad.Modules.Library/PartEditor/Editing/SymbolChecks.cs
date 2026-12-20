// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// CR-52 b: the checks of a symbol on its own - never those of the part that only carries it. A drawing not finished yet is
/// saved all the same (warnings); only what no library could read stops the save.
/// </summary>
public static class SymbolChecks
{
    public static IReadOnlyList<PartCheck> Of(LibrarySymbol symbol, FunctionDefinition? type)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var checks = new List<PartCheck>();
        var points = SymbolPoints.Of(symbol, type);
        foreach (var error in SymbolValidator.Validate(symbol))
        {
            checks.Add(new PartCheck(PartCheckSeverity.Error, error.Code, error.Code == "SYMBOL_ALL_PINS_OPTIONAL"
                ? LibraryStrings.Format(LibraryStrings.CheckSymbolNoNeededPin, Names(points, SymbolPointState.Missing)) : error.Message, "pins"));
        }

        if (type is null)
        {
            checks.Add(new PartCheck(PartCheckSeverity.Warning, "SYMBOL_FUNCTION_UNKNOWN", LibraryStrings.Format(LibraryStrings.CheckFunctionTypeUnknown, FunctionTypes.ForSymbol(symbol).Value), "functionType"));
        }

        if (points.Any(p => p.State == SymbolPointState.Missing))
        {
            checks.Add(new PartCheck(PartCheckSeverity.Warning, "SYMBOL_POINTS_MISSING", LibraryStrings.Format(LibraryStrings.CheckPointsMissing, Names(points, SymbolPointState.Missing)), "pins"));
        }

        if (points.Any(p => p.State == SymbolPointState.Extra))
        {
            checks.Add(new PartCheck(PartCheckSeverity.Warning, "SYMBOL_POINTS_EXTRA", LibraryStrings.Format(LibraryStrings.CheckPointsExtra, Names(points, SymbolPointState.Extra)), "pins"));
        }

        return checks;
    }

    private static string Names(IEnumerable<SymbolPoint> points, SymbolPointState state) => string.Join(", ", points.Where(p => p.State == state).Select(p => p.Name));
}
