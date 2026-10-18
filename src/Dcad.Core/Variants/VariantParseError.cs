// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Variants;

/// <summary>Why a variant expression could not be parsed; <paramref name="Position"/> is a 0-based character index.</summary>
public sealed record VariantParseError(int Position, string Message);
