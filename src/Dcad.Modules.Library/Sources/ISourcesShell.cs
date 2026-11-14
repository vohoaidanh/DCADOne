// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Modules.Library.Sources;

/// <summary>What the Libraries page needs from the screen it is shown on: a folder picker and the file manager. The view
/// implements it; tests give their own (D-70: the view model never touches a window).</summary>
public interface ISourcesShell
{
    Task<string?> PickFolderAsync(string title);

    void OpenFolder(string path);
}
