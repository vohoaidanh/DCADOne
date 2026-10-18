// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

internal static class Files
{
    public static readonly DateTimeOffset Now = new(2026, 10, 18, 0, 0, 0, TimeSpan.Zero);

    public static ProjectDocument Minimal() => ProjectDocument.Create("Demo", Now);

    public static string Text(this IReadOnlyDictionary<string, byte[]> files, string path) => Encoding.UTF8.GetString(files[path]);

    /// <summary>Serializes a document, then replaces one file with <paramref name="json"/>.</summary>
    public static Dictionary<string, byte[]> With(this ProjectDocument document, string path, string json)
    {
        var files = ProjectFormat.Serialize(document).ToDictionary();
        files[path] = Encoding.UTF8.GetBytes(json);
        return files;
    }
}
