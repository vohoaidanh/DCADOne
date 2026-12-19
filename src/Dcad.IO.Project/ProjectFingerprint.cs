// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Security.Cryptography;
using System.Text;
using Dcad.Core.Model;

namespace Dcad.IO.Project;

/// <summary>
/// CR-48: a short text that is the same for two projects that say the same, on every machine: the hash of the files of the
/// project. The revisions and the locks of the wire numbers are left out, or releasing a project would change it.
/// </summary>
public static class ProjectFingerprint
{
    private const int Length = 16;

    /// <exception cref="InvalidOperationException">The document holds data no file can represent.</exception>
    public static string Of(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var plain = document with
        {
            Revisions = [],
            Wires = document.Wires.SetItems(document.Wires.Where(w => w.Value.NumberLocked).Select(w => KeyValuePair.Create(w.Key, w.Value with { NumberLocked = false }))),
        };
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (path, content) in ProjectFormat.Serialize(plain))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(path));
            hash.AppendData([0]);
            hash.AppendData(SHA256.HashData(content));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, Length));
    }
}
