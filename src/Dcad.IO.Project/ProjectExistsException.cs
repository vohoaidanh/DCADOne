// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

/// <summary><see cref="ProjectStorage.Create"/> was asked to write a new project into <see cref="Folder"/>, which already
/// holds one. An <see cref="IOException"/>, so a caller that only reports IO failures still shows it.</summary>
public class ProjectExistsException : IOException
{
    public ProjectExistsException()
    {
    }

    public ProjectExistsException(string folder)
        : base($"'{folder}' already contains a dcad project; choose another folder.")
    {
        Folder = folder;
    }

    public ProjectExistsException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>The folder that already holds a project.</summary>
    public string? Folder { get; }
}
