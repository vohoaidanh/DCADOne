// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Library;

/// <summary>Manifest of a loaded library (<c>library.json</c>) and the folder it came from.</summary>
/// <param name="Id">Stable library id (recorded as <c>sourceLibrary</c> in embedded copies).</param>
/// <param name="Name">Display name.</param>
/// <param name="Version">Library version, if given.</param>
/// <param name="Author">Author, if given.</param>
/// <param name="License">License of the library content, if given.</param>
/// <param name="Root">Folder the library was loaded from.</param>
public sealed record LibraryInfo(string Id, string Name, string? Version, string? Author, string? License, string Root);
