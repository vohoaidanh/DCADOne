// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>
/// Export package (LB-32, <c>LIBEXPORT</c>): a library source or *This project* (written as a library with id
/// <c>project.&lt;name&gt;</c>) to a <c>.dcadlib</c>; parts whose licence starts with <c>Proprietary</c> are listed and left out
/// while *Leave out restricted parts* is on. The view picks the file and hands its stream to <see cref="Export"/>.
/// </summary>
public sealed partial class ExportPackageViewModel : ObservableObject
{
    private readonly IUiHost _host;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Restricted), nameof(RestrictedText), nameof(SuggestedFileName))]
    private FieldChoice? _source;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RestrictedText))]
    private bool _leaveOutRestricted = true;

    [ObservableProperty]
    private string? _error;

    public ExportPackageViewModel(IUiHost host, string? sourceId = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        Sources =
        [
            .. host.Library.Sources.Where(s => !s.Missing).Select(s => new FieldChoice(s.Id, s.Name)),
            .. host.Store is null ? [] : new[] { new FieldChoice(LibraryIndex.ProjectId, LibraryStrings.ThisProject) },
        ];
        _source = Sources.FirstOrDefault(s => s.Value == sourceId) ?? (Sources.Count > 0 ? Sources[0] : null);
    }

    public event EventHandler? Closed;

    public IReadOnlyList<FieldChoice> Sources { get; }

    /// <summary>The parts of the chosen source whose licence is restricted.</summary>
    public IReadOnlyList<Part> Restricted => [.. Parts().Where(IsRestricted)];

    public string RestrictedText => Restricted.Count == 0
        ? string.Empty
        : LibraryStrings.Format(LeaveOutRestricted ? LibraryStrings.ExportLeftOut : LibraryStrings.ExportRestrictedIncluded, Restricted.Count,
            string.Join(", ", Restricted.Select(p => p.Id.Value).Take(5)));

    public string SuggestedFileName => (Source?.Value == LibraryIndex.ProjectId ? ProjectLibraryId() : Source?.Value ?? "library") + ".dcadlib";

    /// <summary>Writes the package; false with <see cref="Error"/> set when it could not.</summary>
    public bool Export(Stream output, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (Source is not { } source)
        {
            return false;
        }

        bool Include(Part part) => !LeaveOutRestricted || !IsRestricted(part);
        LibraryResult result;
        if (source.Value == LibraryIndex.ProjectId && _host.Store?.Current is { } document)
        {
            result = _host.Library.ExportPackage(output, ProjectLibraryId(), document.Meta.Name, [.. document.LocalParts.Values.Where(Include)], [.. document.LocalSymbols.Values]);
        }
        else
        {
            result = _host.Library.ExportPackage(source.Value, output, Include);
        }

        if (!result.Succeeded)
        {
            Error = result.Error;
            return false;
        }

        _host.Report(LibraryStrings.Format(LibraryStrings.ExportDone, source.Label, fileName ?? SuggestedFileName), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>LIBEXPORT [&lt;source id&gt;]: the Export package dialog.</summary>
    public static Task RunAsync(IUiHost host, string? sourceId = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ShowDialogAsync(new ExportPackageDialog { DataContext = new ExportPackageViewModel(host, string.IsNullOrWhiteSpace(sourceId) ? null : sourceId.Trim()) });
    }

    private IEnumerable<Part> Parts() => Source?.Value == LibraryIndex.ProjectId
        ? _host.Store?.Current.LocalParts.Values ?? []
        : _host.Library.Catalog.Parts.Where(p => p.SourceLibrary == Source?.Value);

    private static bool IsRestricted(Part part) => part.Provenance?.License?.StartsWith("Proprietary", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary><c>project.&lt;slug of the project name&gt;</c>, a valid library id.</summary>
    private string ProjectLibraryId()
    {
        var name = _host.Store?.Current.Meta.Name ?? "project";
        var slug = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
        {
            slug.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '-');
        }

        var text = string.Join("-", slug.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return "project." + (text.Length == 0 ? "library" : text);
    }
}

/// <summary>
/// Import package (LB-33, <c>LIBIMPORT</c>): the view picks the file and gives it to <see cref="Load"/>; every check runs
/// before anything is written and names the entry that failed. Then name, id, version, counts, the target folder
/// (<c>&lt;Documents&gt;/dcad/&lt;id&gt;</c>) and, when a source of that id is loaded, *Replace "{0}" version {1} with {2}?*.
/// </summary>
public sealed partial class ImportPackageViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private byte[]? _package;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo), nameof(InfoText), nameof(ReplaceText), nameof(IsReplace))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private LibraryPackageInfo? _info;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private string _targetFolder = string.Empty;

    [ObservableProperty]
    private string? _error;

    public ImportPackageViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    public event EventHandler? Closed;

    public bool HasInfo => Info is not null;

    public string InfoText => Info is { } i ? LibraryStrings.Format(LibraryStrings.ImportInfo, i.Name, i.Id, i.Version ?? "–", i.Parts, i.Symbols) : string.Empty;

    private LibrarySource? Existing => Info is { } i ? _host.Library.Sources.FirstOrDefault(s => s.Id == i.Id) : null;

    /// <summary>A loaded source has the package's id: the import replaces it.</summary>
    public bool IsReplace => Existing is not null;

    public string ReplaceText => Existing is { } old && Info is { } i
        ? LibraryStrings.Format(LibraryStrings.ImportReplace, old.Name, old.Version ?? "–", i.Version ?? "–")
        : string.Empty;

    /// <summary>Reads the package and checks it (nothing is written); false with <see cref="Error"/> when it is refused.</summary>
    public bool Load(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);
        using (var copy = new MemoryStream())
        {
            package.CopyTo(copy);
            _package = copy.ToArray();
        }

        using var read = new MemoryStream(_package, writable: false);
        var (info, error) = _host.Library.InspectPackage(read);
        Info = info;
        Error = error;
        if (info is not null)
        {
            TargetFolder = Existing?.Path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "dcad", info.Id);
        }

        return info is not null;
    }

    private bool CanImport() => Info is not null && TargetFolder.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanImport))]
    private void Import()
    {
        if (_package is null || Info is not { } info)
        {
            return;
        }

        using var stream = new MemoryStream(_package, writable: false);
        var result = _host.Library.ImportPackage(stream, TargetFolder.Trim(), replace: IsReplace);
        if (!result.Succeeded)
        {
            Error = result.Error;
            return;
        }

        _host.Report(LibraryStrings.Format(LibraryStrings.ImportDone, info.Name, info.Parts, info.Symbols), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>LIBIMPORT: the Import package dialog.</summary>
    public static Task RunAsync(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ShowDialogAsync(new ImportPackageDialog { DataContext = new ImportPackageViewModel(host) });
    }
}
