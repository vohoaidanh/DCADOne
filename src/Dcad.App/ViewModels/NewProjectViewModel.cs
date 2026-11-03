// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.Core;
using Dcad.IO.Project;

namespace Dcad.App.ViewModels;

/// <summary>
/// The New Project dialog (PR-01 step 1; the template and title block steps are U3.7): a project name and a parent
/// folder make the folder <c>parent/Name.dcad</c>. A folder that would be refused is reported here, before anything is
/// written; one that holds a project is left to the Replace question of <see cref="ProjectSessionViewModel"/>.
/// </summary>
public sealed partial class NewProjectViewModel : ObservableObject
{
    private const string Extension = ".dcad";

    // Refused on every platform, so a project made on Linux still opens on Windows.
    private const string BadNameCharacters = "<>:\"/\\|?*";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetFolder), nameof(Error), nameof(CanCreate))]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetFolder), nameof(Error), nameof(CanCreate))]
    private string _parentFolder;

    // The name this dialog suggested: until the user types another one it follows the parent folder.
    private string _suggestedName;

    public NewProjectViewModel(string parentFolder)
    {
        ArgumentNullException.ThrowIfNull(parentFolder);
        _parentFolder = parentFolder;
        _suggestedName = FreeName(parentFolder);
        _name = _suggestedName;
        Error = FindError();
    }

    /// <summary>Where the project will be created, or null while the name or the parent folder cannot make one.</summary>
    public string? TargetFolder =>
        BadName(Stem()) is null && Path.IsPathFullyQualified(Parent())
            ? Path.Combine(Parent(), Stem() + Extension)
            : null;

    /// <summary>Why the project cannot be created, or null when it can. Read from the disk once per change: the
    /// bindings ask for it and <see cref="CanCreate"/> several times, and a parent folder can be on a slow share.</summary>
    public string? Error { get; private set; }

    public bool CanCreate => Error is null;

    /// <summary>The folder a new project starts in: beside the last project, else the user's documents.</summary>
    public static string DefaultParent(IEnumerable<string> recentProjects)
    {
        ArgumentNullException.ThrowIfNull(recentProjects);
        var beside = recentProjects
            .Select(p => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(p)))
            .FirstOrDefault(Directory.Exists);
        if (beside is not null)
        {
            return beside;
        }

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return documents.Length > 0 ? documents : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    partial void OnNameChanged(string value) => Error = FindError();

    partial void OnParentFolderChanged(string value)
    {
        if (Name == _suggestedName)
        {
            _suggestedName = FreeName(value);
            Name = _suggestedName;
        }

        Error = FindError();
    }

    private string Parent() => Clean(ParentFolder);

    private static string Clean(string? folder) => (folder ?? string.Empty).Trim();

    private string? FindError()
    {
        if (BadName(Stem()) is { } badName)
        {
            return badName;
        }

        return TargetFolder is { } target && CanHoldProjects(Parent()) ? Refusal(target) : Strings.NewProjectNoFolder;
    }

    private string Stem()
    {
        var name = (Name ?? string.Empty).Trim();
        return name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? name[..^Extension.Length].TrimEnd() : name;
    }

    private static string? BadName(string stem)
    {
        if (stem.Length == 0)
        {
            return Strings.NewProjectNoName;
        }

        return stem.Any(c => char.IsControl(c) || BadNameCharacters.Contains(c)) || PortableFileNames.IsReserved(stem)
            ? Strings.NewProjectBadName
            : null;
    }

    /// <summary>Whether <paramref name="parent"/> is a folder or can be made: the nearest folder that exists has only
    /// portable names under it, and no file stands in the way.</summary>
    private static bool CanHoldProjects(string parent)
    {
        try
        {
            string? folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
            while (folder is not null && !Directory.Exists(folder))
            {
                if (File.Exists(folder) || BadName(Path.GetFileName(folder)) is not null)
                {
                    return false; // a file, a character no folder may have, or a root that is not there
                }

                folder = Path.GetDirectoryName(folder);
            }

            return folder is not null;
        }
        catch (ArgumentException)
        {
            return false; // a path the system refuses outright
        }
    }

    /// <summary>Why <see cref="ProjectStorage.Create"/> would refuse <paramref name="target"/>; null when it can be used.</summary>
    private static string? Refusal(string target)
    {
        try
        {
            var taken = File.Exists(target) || ProjectStorage.HoldsOtherFiles(target);
            return taken ? Strings.NewProjectFolderTaken.Replace("{0}", target, StringComparison.Ordinal) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    /// <summary>The default name, numbered past what is already in <paramref name="parent"/>.</summary>
    private static string FreeName(string parent)
    {
        var name = Strings.NewProjectDefaultName;
        var folder = Clean(parent);
        if (!Path.IsPathFullyQualified(folder))
        {
            return name;
        }

        var candidate = name;
        for (var number = 2; Path.Exists(Path.Combine(folder, candidate + Extension)); number++)
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"{name} {number}");
        }

        return candidate;
    }
}
