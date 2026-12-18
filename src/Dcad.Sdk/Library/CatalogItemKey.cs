// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Sdk.Library;

/// <summary>How the lists of used and favourite items name a part or a symbol: by item, not by copy, so the project's copy and the
/// library's are one.</summary>
public static class CatalogItemKey
{
    public static string Of(PartId part) => "part|" + part.Value;

    public static string Of(SymbolRef symbol) => "symbol|" + symbol.Value;
}
