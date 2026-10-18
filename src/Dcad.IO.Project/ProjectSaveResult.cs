// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

/// <param name="FilesWritten">Files created or replaced.</param>
/// <param name="FilesDeleted">Files of the previous version that no longer exist in the document.</param>
/// <param name="BackupId">Backup of the previous version, or null when nothing was replaced.</param>
public sealed record ProjectSaveResult(int FilesWritten, int FilesDeleted, string? BackupId)
{
    public bool Changed => FilesWritten > 0 || FilesDeleted > 0;
}
