// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>Content of a shell tab whose feature a later plan step delivers (e.g. the Parts tab, U3.2).</summary>
public sealed record PlaceholderViewModel(string Title, string Text);
