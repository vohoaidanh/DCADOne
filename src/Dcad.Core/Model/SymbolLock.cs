// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// A locked symbol (SE-16) does not move: a drag, a nudge, a turn and an alignment leave it where it is, and a window
/// selection does not take it (only a click does). The lock is the symbol's own extension data, so it is saved with it.
/// </summary>
public static class SymbolLock
{
    /// <summary>The key of the lock in <see cref="SymbolInstance.Ext"/>.</summary>
    public const string Key = "dcad.ui.locked";

    public static bool IsLocked(SymbolInstance symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Ext.ContainsKey(Key);
    }
}
