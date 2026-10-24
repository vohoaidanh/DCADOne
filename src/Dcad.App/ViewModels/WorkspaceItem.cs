// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>One entry of the workspace selector (SH-04): a registered workspace and whether it is the active one.</summary>
public sealed record WorkspaceItem(string Id, string Title, bool IsActive);
