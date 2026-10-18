// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

/// <summary>An interrupted save; <see cref="BackupId"/> holds the version saved before it (null for a first save).</summary>
public sealed record SaveRecovery(string? BackupId);
