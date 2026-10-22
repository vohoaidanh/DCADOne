// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>A menu item for a registered view (View menu) or command (Tools menu): its header and the id/name it runs.</summary>
public sealed record ContributionMenuItem(string Header, string Key);

/// <summary>A settings page as shown in the Settings dialog: its title and created content.</summary>
public sealed record SettingsPageItem(string Title, object Content);

/// <summary>A contributed property editor shown for the current selection: its title and created content.</summary>
public sealed record ContributedEditor(string Title, object Content);
