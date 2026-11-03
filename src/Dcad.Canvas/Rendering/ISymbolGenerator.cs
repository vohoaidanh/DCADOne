// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Canvas.Rendering;

/// <summary>Generates a <see cref="SymbolDef"/> for a part (or pin subset) that has no hand-drawn symbol.</summary>
public interface ISymbolGenerator
{
    SymbolDef Generate(Part part, IReadOnlyList<LocalPinRef> pins);
}
