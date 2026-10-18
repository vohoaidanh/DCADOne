// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

/// <summary>The project was written by a newer dcad; it is refused as a whole (never read partially).</summary>
public sealed class ProjectVersionException : ProjectFormatException
{
    public ProjectVersionException()
    {
    }

    public ProjectVersionException(string message)
        : base(message)
    {
    }

    public ProjectVersionException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public ProjectVersionException(string file, int fileVersion, int supportedVersion)
        : base(
            file,
            $"Format version {fileVersion} was written by a newer dcad; this version reads up to {supportedVersion}. Update dcad to open it.",
            null)
    {
        FileVersion = fileVersion;
        SupportedVersion = supportedVersion;
    }

    public int FileVersion { get; }

    public int SupportedVersion { get; }
}
