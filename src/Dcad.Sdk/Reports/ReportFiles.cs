// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Reports;

/// <summary>
/// RP-05 / RP-08: where an export of tables goes and how it is written - the one copy the shell's Export tables and
/// the command line share. Every file is written beside its target and moved over it once all are written, so a
/// failure leaves no partial file and the old ones as they were.
/// </summary>
public static class ReportFiles
{
    /// <summary>A project name fit for a file name: characters a file name cannot hold become '_'; empty → "dcad".</summary>
    public static string SafeName(string? name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string([.. (name ?? string.Empty).Trim().Select(c => invalid.Contains(c) ? '_' : c)]);
        return safe.Length == 0 ? "dcad" : safe;
    }

    /// <summary>The files <paramref name="renderer"/> writes for <paramref name="reportIds"/> at <paramref name="target"/>:
    /// one per report in the target folder (<c>&lt;project&gt;-&lt;report id&gt;&lt;ext&gt;</c>) when it writes a file per
    /// report, else the target file itself.</summary>
    public static IReadOnlyList<string> FilesFor(IReportRenderer renderer, string target, string projectName, IReadOnlyList<string> reportIds)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(reportIds);
        return renderer.OneFilePerReport
            ? [.. reportIds.Select(id => Path.Combine(target, $"{SafeName(projectName)}-{id}{renderer.Extension}"))]
            : [target];
    }

    /// <summary>Writes <paramref name="reports"/> to <paramref name="files"/> (from <see cref="FilesFor"/>, in the same
    /// order), creating their folders.</summary>
    public static void Write(IReportRenderer renderer, IReadOnlyList<LocalizedReport> reports, IReadOnlyList<string> files, ReportInfo info)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(reports);
        ArgumentNullException.ThrowIfNull(files);
        if (renderer.OneFilePerReport && files.Count != reports.Count)
        {
            throw new ArgumentException("One file per report is needed.", nameof(files));
        }

        var temps = new List<string>(files.Count);
        try
        {
            for (var i = 0; i < files.Count; i++)
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(files[i]))!;
                Directory.CreateDirectory(directory);
                var temp = Path.Combine(directory, $".{Path.GetFileName(files[i])}.{Guid.NewGuid():N}.tmp");
                temps.Add(temp);
                using var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                renderer.Write(stream, renderer.OneFilePerReport ? [reports[i]] : reports, info);
            }

            for (var i = 0; i < files.Count; i++)
            {
                File.Move(temps[i], files[i], overwrite: true);
            }
        }
        finally
        {
            foreach (var temp in temps.Where(File.Exists))
            {
                File.Delete(temp);
            }
        }
    }
}
