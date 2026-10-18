// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>An option code used in variant expressions, e.g. <c>LED</c>.</summary>
public sealed record VariantOption(string Code, string Description);
