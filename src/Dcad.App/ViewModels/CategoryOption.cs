// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.App.ViewModels;

/// <summary>An entry of the part picker's category filter; <see cref="Value"/> null means "all categories".</summary>
public sealed record CategoryOption(ProductGroupId? Value, string Label)
{
    public override string ToString() => Label;
}
