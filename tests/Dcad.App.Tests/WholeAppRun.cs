// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Parts;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;

namespace Dcad.App.Tests;

/// <summary>The tests that run the whole app in a language: it is the language of every thread of the process, so no other test runs beside them.</summary>
[CollectionDefinition(nameof(AppLanguage), DisableParallelization = true)]
public sealed class AppLanguage;

/// <summary>
/// F7: the app as a user starts it - its window, empty settings, libraries on disk - in one language. Every dialog a command opens is
/// shown, read and answered by the test (or closed). What is on screen is read for words of the other language: a caption that is a text
/// of the English resources in a Vietnamese app, a Vietnamese one in an English app. <c>DCAD_UI_SCREENSHOTS=1</c> keeps the pictures in
/// docs/ui/shots/S9/&lt;language&gt;.
/// </summary>
internal sealed partial class WholeAppRun : IDialogService, IProjectDialogService, IDisposable
{
    private readonly CultureInfo _before = CultureInfo.CurrentUICulture;
    private readonly CultureInfo? _beforeOfThreads = CultureInfo.DefaultThreadCurrentUICulture;
    private readonly string _name;
    private readonly string? _shots;
    private readonly ForeignWords _foreign;
    private readonly BindingWatch _bindings = new();
    private int _shot;

    public WholeAppRun(string language, string name)
    {
        Language = language;
        _name = name;
        CultureInfo.CurrentUICulture = language == "en" ? CultureInfo.InvariantCulture : new CultureInfo(language);
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture; // the background threads too, as App does at the start
        _foreign = ForeignWords.For(language);
        Folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(Folder);
        if (Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1")
        {
            _shots = Path.Combine(RepoRoot(), "docs", "ui", "shots", "S9", language);
            Directory.CreateDirectory(_shots);
        }

        Settings = new AppSettingsStore(Path.Combine(Folder, "settings", "settings.json"));
        Settings.TryUpdate(s => s with { Language = language });
        Library = new LibraryService(Settings, Path.Combine(RepoRoot(), "library"), Path.Combine(Folder, "my"), deleteFile: File.Delete);
        Shell = new MainWindowViewModel(Settings, projectDialogs: this, dialogs: this, libraryService: Library);
        Window = new MainWindow { DataContext = Shell, Width = 1600, Height = 940 };
        Window.Show();
        Settle();
    }

    public string Language { get; }

    public string Folder { get; }

    public AppSettingsStore Settings { get; }

    public LibraryService Library { get; }

    public MainWindowViewModel Shell { get; }

    public MainWindow Window { get; }

    /// <summary>The answers to the next dialogs, in the order they open; a dialog with none is closed.</summary>
    public Queue<Func<Window, Task>> Answers { get; } = new();

    /// <summary>The last dialog: done once it was answered.</summary>
    public Task Shown { get; private set; } = Task.CompletedTask;

    /// <summary>The dialog being answered (<see cref="Look(Window, string)"/> reads it as it is then).</summary>
    public Window? Dialog { get; private set; }

    /// <summary>The folder of the next New project.</summary>
    public string? NewProjectFolder { get; set; }

    /// <summary>The kinds of the dialogs shown so far.</summary>
    public HashSet<string> Dialogs { get; } = [];

    /// <summary>Words of the other language, each with where it was read first.</summary>
    public IEnumerable<string> Wrong
    {
        get
        {
            var data = ProjectTexts();
            return _wrong.Where(w => !data.Contains(w.Key) && !CommandName().IsMatch(w.Key)).Select(w => $"{w.Key}   [{w.Value}]");
        }
    }

    /// <summary>Texts of the libraries and drawings that are no captions (the ids of a part's functions, a page title in the drawing's
    /// own language).</summary>
    public HashSet<string> Data { get; } = new(StringComparer.Ordinal) { "coil", "fuse", "Cover", "Contents", "Device list" };

    private readonly SortedDictionary<string, string> _wrong = new(StringComparer.Ordinal);

    /// <summary>Everything read, for a person to look over.</summary>
    public SortedSet<string> Read { get; } = new(StringComparer.Ordinal);

    public static string RepoRoot()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, "dcad.slnx")))
            {
                return at.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root.");
    }

    public static void Settle() => Dispatcher.UIThread.RunJobs();

    /// <summary>Waits for work that takes its time while the window goes on - here, not by an await: what the window does meanwhile would
    /// then run in the language of the test machine.</summary>
    public static void Wait(Task work)
    {
        while (!work.IsCompleted)
        {
            Settle();
            Thread.Sleep(5);
        }

        work.GetAwaiter().GetResult();
        Settle();
    }

    public static T Wait<T>(Task<T> work)
    {
        Wait((Task)work);
        return work.Result;
    }

    /// <summary>Runs a typed command and lets the window catch up.</summary>
    public void Run(string command)
    {
        Shell.CommandLine.Invoke(command);
        Settle();
    }

    /// <summary>The next dialog is <typeparamref name="T"/>'s; <paramref name="answer"/> fills it in and presses its button.</summary>
    public void Answer<T>(Action<T> answer)
        where T : class =>
        AnswerAsync<T>(viewModel =>
        {
            answer(viewModel);
            return Task.CompletedTask;
        });

    /// <summary>As <see cref="Answer"/>, for a button that takes its time (<see cref="Shown"/> waits for it).</summary>
    public void AnswerAsync<T>(Func<T, Task> answer)
        where T : class =>
        Answers.Enqueue(dialog => answer(Assert.IsType<T>(dialog.DataContext)));

    /// <summary>Reads the main window (and keeps its picture).</summary>
    public void Look(string where) => Look(Window, where);

    public Task ShowAsync(object dialog) => Shown = AnswerDialogAsync(dialog);

    private async Task AnswerDialogAsync(object dialog)
    {
        var window = Assert.IsAssignableFrom<Window>(dialog);
        Dialogs.Add(window.GetType().Name);
        Dialog = window;
        window.Show();
        try
        {
            Look(window, window.GetType().Name);
            if (Answers.TryDequeue(out var answer))
            {
                await answer(window);
                Settle();
                Look(window, window.GetType().Name + " answered");
            }
        }
        finally
        {
            if (window.IsVisible)
            {
                window.Close();
            }
        }
    }

    public Task<string?> PickNewProjectFolderAsync() => Task.FromResult(NewProjectFolder);

    public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

    public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

    public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Discard);

    public void Dispose()
    {
        _bindings.Dispose();
        Window.Close();
        Settle();
        Library.Dispose();
        if (_shots is not null)
        {
            File.WriteAllLines(Path.Combine(_shots, _name + "-read.txt"), Read);
            File.WriteAllLines(Path.Combine(_shots, _name + "-wrong.txt"), Wrong);
        }

        CultureInfo.CurrentUICulture = _before;
        CultureInfo.DefaultThreadCurrentUICulture = _beforeOfThreads;
    }

    /// <summary>The lines of the Output panel are read too.</summary>
    public void ReadOutput(string where, int from)
    {
        foreach (var line in Shell.CommandLine.Log.Lines.Skip(from))
        {
            Check(string.Concat(line.Parts.Select(p => p.Text)), where + " (output)");
        }
    }

    [GeneratedRegex("^[A-Z]{3,}( .*)?$")]
    private static partial Regex CommandName();

    /// <summary>Every word the open project holds: tags, descriptions, page titles, pin names. They stay in the language they were typed in.</summary>
    private HashSet<string> ProjectTexts()
    {
        var texts = new HashSet<string>(Data, StringComparer.Ordinal);
        if (Shell.Session.Store?.Current is { } document)
        {
            foreach (var (_, bytes) in Dcad.IO.Project.ProjectFormat.Serialize(document))
            {
                using var json = System.Text.Json.JsonDocument.Parse(bytes);
                Collect(json.RootElement, texts);
            }
        }

        return texts;
    }

    private static void Collect(System.Text.Json.JsonElement element, HashSet<string> into)
    {
        switch (element.ValueKind)
        {
            case System.Text.Json.JsonValueKind.String:
                into.Add(element.GetString()!);
                break;
            case System.Text.Json.JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, into);
                }

                break;
            case System.Text.Json.JsonValueKind.Object:
                foreach (var item in element.EnumerateObject())
                {
                    Collect(item.Value, into);
                }

                break;
        }
    }

    public void Look(Window window, string where)
    {
        if (!window.IsVisible)
        {
            return;
        }

        Settle();
        Assert.True(_bindings.Broken.Count == 0, $"{_name}, {where}: a place on the screen is empty, its binding finds nothing:\n{string.Join('\n', _bindings.Broken)}");
        foreach (var visual in window.GetVisualDescendants().OfType<Control>().Where(v => v.IsEffectivelyVisible))
        {
            if (visual is TextBlock { Text.Length: > 0 } text)
            {
                Check(text.Text, where);
            }

            if (visual is TextBox { PlaceholderText.Length: > 0 } box)
            {
                Check(box.PlaceholderText, where + " (placeholder)");
            }

            if (ToolTip.GetTip(visual) is string { Length: > 0 } tip)
            {
                Check(tip, where + " (tooltip)");
            }
        }

        Check(window.Title ?? string.Empty, where + " (title)");
        if (_shots is not null)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(Path.Combine(_shots, string.Create(CultureInfo.InvariantCulture, $"{_name}-{++_shot:000}-{Regex.Replace(where, "[^A-Za-z0-9]+", "-")}.png")), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
    }

    private void Check(string text, string where)
    {
        var said = text.Trim();
        Read.Add(said.ReplaceLineEndings(" / "));
        if (_foreign.IsForeign(said))
        {
            _wrong.TryAdd(said.ReplaceLineEndings(" / "), where);
        }
    }
}

/// <summary>Tells a text of the app's other language from one of its own, by the resource files themselves.</summary>
internal sealed partial class ForeignWords
{
    /// <summary>A format needs this many letters of its own before it can be told from data.</summary>
    private const int FormatLetters = 8;

    private readonly HashSet<string> _texts = new(StringComparer.Ordinal);
    private readonly List<Regex> _formats = [];
    private readonly bool _isEnglish;

    private ForeignWords(bool isEnglish) => _isEnglish = isEnglish;

    [GeneratedRegex("[ăâđêôơưĂÂĐÊÔƠƯàáạảãằắặẳẵầấậẩẫèéẹẻẽềếệểễìíịỉĩòóọỏõồốộổỗờớợởỡùúụủũừứựửữỳýỵỷỹ]")]
    private static partial Regex Vietnamese();

    public static ForeignWords For(string language)
    {
        var words = new ForeignWords(language == "en");
        if (words._isEnglish)
        {
            return words; // Vietnamese is told by its letters
        }

        var own = new HashSet<string>(StringComparer.Ordinal);
        var other = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(WholeAppRun.RepoRoot(), "src"), "*.vi.resx", SearchOption.AllDirectories).Where(f => !IsBuilt(f)))
        {
            var english = Texts(file.Replace(".vi.resx", ".resx", StringComparison.Ordinal));
            foreach (var (key, value) in Texts(file))
            {
                own.Add(value);
                if (english.TryGetValue(key, out var text) && text != value)
                {
                    other.Add(text);
                }
            }
        }

        foreach (var text in other.Where(t => !own.Contains(t)))
        {
            if (!text.Contains('{', StringComparison.Ordinal))
            {
                words._texts.Add(text);
            }
            else if (Regex.Replace(text, @"\{[^}]*\}", string.Empty).Count(char.IsLetter) >= FormatLetters)
            {
                words._formats.Add(new Regex("^" + Regex.Replace(Regex.Escape(text), @"\\\{[^}]*\}", ".*") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant));
            }
        }

        return words;
    }

    public bool IsForeign(string text) =>
        _isEnglish ? Vietnamese().IsMatch(text) && text != "Tiếng Việt" : text.Length > 1 && (_texts.Contains(text) || _formats.Any(f => f.IsMatch(text)));

    private static bool IsBuilt(string file) => file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

    private static Dictionary<string, string> Texts(string file) =>
        XDocument.Load(file).Root!.Elements("data").ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")!.Value.Trim(), StringComparer.Ordinal);
}
