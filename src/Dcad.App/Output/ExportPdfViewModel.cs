// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.Output;

/// <summary>Which pages an export takes (RP-01).</summary>
public enum PdfPageChoice
{
    All,
    Current,
    Range,
}

/// <summary>A language of the title block, as the dialog lists it.</summary>
public sealed record PdfLanguage(string Code, string Name);

/// <summary>
/// RP-01 Export PDF and RP-02 Print (D-46): which pages, colour or black and white, the title block's language, where
/// the file goes. The export runs off the UI thread over the snapshot it was opened with, says which page it is on and
/// can be cancelled; nothing partial is left (<see cref="PdfExporter.ExportToFile"/>). Print writes to the temp folder
/// and the window opens the file in the system viewer. The shell's, not a module's: every page kind of the project
/// is printed through it.
/// </summary>
public sealed partial class ExportPdfViewModel : ObservableObject
{
    private readonly ProjectDocument _document;
    private readonly IPartCatalog _catalog;
    private readonly SheetId? _currentPage;
    private readonly Action<string, MessageSeverity> _report;
    private readonly Action<string>? _rememberFolder;
    private CancellationTokenSource? _running;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAll), nameof(IsCurrent), nameof(IsRange), nameof(RangeError))]
    private PdfPageChoice _pages;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeError))]
    private string _rangeText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsColour))]
    private bool _blackAndWhite;

    [ObservableProperty]
    private PdfLanguage _language;

    [ObservableProperty]
    private bool _coverFirst;

    [ObservableProperty]
    private string _filePath;

    [ObservableProperty]
    private bool _openWhenDone = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _progressText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    /// <param name="document">The snapshot to export: later edits do not change this export.</param>
    /// <param name="currentPage">The page shown when the dialog opened, if a page is.</param>
    /// <param name="suggestedPath">Where the file goes by default (Export only).</param>
    /// <param name="print">Print (RP-02): no file row, the temp folder, always opened.</param>
    /// <param name="rememberFolder">Told the folder of a file written, so the next export starts there.</param>
    public ExportPdfViewModel(ProjectDocument document, IPartCatalog catalog, SheetId? currentPage, string suggestedPath, bool print,
        Action<string, MessageSeverity> report, Action<string>? rememberFolder = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(report);
        _document = document;
        _catalog = catalog;
        _currentPage = currentPage is { } page && document.Sheets.ContainsKey(page) ? page : null;
        _report = report;
        _rememberFolder = rememberFolder;
        IsPrint = print;
        _filePath = suggestedPath ?? string.Empty;
        Languages = [new("vi", Strings.LanguageNameVietnamese), new("en", Strings.LanguageNameEnglish)];
        _language = Languages.FirstOrDefault(l => l.Code == document.Settings.Print.Language) ?? Languages[0];
        HasCoverPages = document.Sheets.Values.Any(s => s.Kind is SheetKind.Cover or SheetKind.Contents);
        _coverFirst = HasCoverPages;
        _rangeText = _currentPage is { } current ? document.Sheets[current].Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
    }

    /// <summary>The file was written (and should be opened when <see cref="OpenWhenDone"/>): the dialog's work is done.</summary>
    public event EventHandler<string>? Exported;

    /// <summary>Cancel while idle: the dialog closes.</summary>
    public event EventHandler? Closed;

    public bool IsPrint { get; }

    public bool IsExport => !IsPrint;

    public string Title => IsPrint ? Strings.PdfPrintTitle : Strings.PdfExportTitle;

    public string ActionText => IsPrint ? Strings.PdfPrint : Strings.PdfExport;

    public string AllText => Strings.Format(Strings.PdfPagesAll, _document.Sheets.Count);

    public bool HasCurrentPage => _currentPage is not null;

    public bool HasCoverPages { get; }

    public IReadOnlyList<PdfLanguage> Languages { get; }

    public bool IsAll
    {
        get => Pages == PdfPageChoice.All;
        set
        {
            if (value)
            {
                Pages = PdfPageChoice.All;
            }
        }
    }

    public bool IsCurrent
    {
        get => Pages == PdfPageChoice.Current;
        set
        {
            if (value)
            {
                Pages = PdfPageChoice.Current;
            }
        }
    }

    public bool IsRange
    {
        get => Pages == PdfPageChoice.Range;
        set
        {
            if (value)
            {
                Pages = PdfPageChoice.Range;
            }
        }
    }

    public bool IsColour
    {
        get => !BlackAndWhite;
        set => BlackAndWhite = !value;
    }

    public bool IsIdle => !IsBusy;

    public bool HasError => Error is not null;

    /// <summary>What is wrong with the range typed, said under it as it is typed; null when the range is not used or right.</summary>
    public string? RangeError
    {
        get
        {
            if (Pages != PdfPageChoice.Range)
            {
                return null;
            }

            var range = PageRanges.Parse(RangeText, _document);
            return range.MissingPage is { } missing ? Strings.Format(Strings.PdfPageMissing, missing)
                : range.BadPart is { } bad ? Strings.Format(Strings.PdfRangeInvalid, bad)
                : null;
        }
    }

    /// <summary>The pages the choices name, in print order (cover and contents first when asked); empty when none.</summary>
    public IReadOnlyList<SheetId> SelectedPages()
    {
        IReadOnlyList<SheetId> sheets = Pages switch
        {
            PdfPageChoice.Current when _currentPage is { } page => [page],
            PdfPageChoice.Current => [],
            PdfPageChoice.Range => PageRanges.Parse(RangeText, _document) is { IsValid: true } range ? range.Sheets : [],
            _ => PageRanges.All(_document),
        };
        if (!CoverFirst || sheets.Count < 2)
        {
            return sheets;
        }

        return [.. sheets.OrderBy(id => _document.Sheets[id].Kind is SheetKind.Cover ? 0 : _document.Sheets[id].Kind is SheetKind.Contents ? 1 : 2)];
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ExportAsync()
    {
        Error = null;
        if (_document.Sheets.Count == 0)
        {
            Error = Strings.PdfNoPages;
            return;
        }

        if (RangeError is { } rangeError)
        {
            Error = rangeError;
            return;
        }

        var sheets = SelectedPages();
        if (sheets.Count == 0)
        {
            Error = Pages == PdfPageChoice.Current ? Strings.PdfNoCurrentPage : Strings.PdfNoPages;
            return;
        }

        var path = IsPrint ? PrintPath() : FilePath.Trim();
        if (path.Length == 0)
        {
            Error = Strings.PdfNoFile;
            return;
        }

        using var running = new CancellationTokenSource();
        _running = running;
        IsBusy = true;
        ProgressText = Strings.Format(Strings.PdfProgress, 0, sheets.Count);
        var options = new PdfOptions
        {
            Catalog = _catalog,
            BlackAndWhite = BlackAndWhite,
            Language = Language.Code,
            Progress = new Progress<(int Page, int Count)>(p => ProgressText = Strings.Format(Strings.PdfProgress, p.Page, p.Count)),
        };
        try
        {
            await Task.Run(() => PdfExporter.ExportToFile(path, _document, sheets, options, running.Token), running.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            _report(Strings.PdfCancelled, MessageSeverity.Warning);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Error = Strings.Format(Strings.PdfWriteFailed, path, ex.Message);
            return;
        }
        finally
        {
            _running = null;
            IsBusy = false;
            ProgressText = null;
        }

        if (!IsPrint)
        {
            _rememberFolder?.Invoke(Path.GetDirectoryName(Path.GetFullPath(path))!);
        }

        _report(Strings.Format(Strings.PdfExported, path, sheets.Count), MessageSeverity.Success);
        Exported?.Invoke(this, path);
    }

    /// <summary>While exporting: stops it (nothing is left). Otherwise: closes the dialog.</summary>
    [RelayCommand]
    private void Cancel()
    {
        if (_running is { } running)
        {
            running.Cancel();
            return;
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The file Export writes by default: the last folder of this project, else its <c>output</c> folder, named
    /// <c>&lt;project&gt;-&lt;yyyy-MM-dd&gt;.pdf</c>.</summary>
    public static string SuggestedPath(string? projectFolder, string? lastFolder, string projectName, DateTimeOffset today)
    {
        var folder = !string.IsNullOrWhiteSpace(lastFolder) ? lastFolder
            : projectFolder is { } project ? Path.Combine(project, "output")
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Path.Combine(folder, $"{SafeName(projectName)}-{today:yyyy-MM-dd}.pdf");
    }

    /// <summary>A project name fit for a file name: characters a file name cannot hold become '_'.</summary>
    public static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string([.. (name ?? string.Empty).Trim().Select(c => invalid.Contains(c) ? '_' : c)]);
        return safe.Length == 0 ? "dcad" : safe;
    }

    private string PrintPath() =>
        Path.Combine(Path.GetTempPath(), "dcad-print", $"{SafeName(_document.Meta.Name)}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
}
