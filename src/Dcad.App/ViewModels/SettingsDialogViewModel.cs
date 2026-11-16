// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>
/// The Settings dialog (docs/ui SH-21): the registered <see cref="ISettingsPage"/>s in a list, the selected one's content
/// beside it, <i>Reset this page</i> and <i>Reset all</i>. Pages save their own changes at once, so the dialog has no
/// OK / Apply - only Close. A page's content or reset that fails (a plugin bug) is reported; it never breaks the dialog.
/// </summary>
public sealed partial class SettingsDialogViewModel : ObservableObject, IDisposable
{
    private static readonly System.Text.CompositeFormat ResetFailedFormat = System.Text.CompositeFormat.Parse(Strings.SettingsResetFailed);
    private readonly IUiHost _host;
    private readonly Func<string, Func<object>, object> _contentOrError;
    private readonly Action<string> _report;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetPageCommand))]
    private SettingsPageViewModel? _selectedPage;

    /// <param name="contentOrError">Creates a page's content behind the shell's fault barrier (an error placeholder
    /// when it throws).</param>
    /// <param name="report">Where a failed reset is reported (Output).</param>
    public SettingsDialogViewModel(IEnumerable<ISettingsPage> pages, IUiHost host, Func<string, Func<object>, object> contentOrError, Action<string> report, string? pageId = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(contentOrError);
        ArgumentNullException.ThrowIfNull(report);
        _host = host;
        _contentOrError = contentOrError;
        _report = report;
        // The shell's own pages (General, Appearance) come first, then the modules' and plugins' in their order.
        Pages = [.. pages.OrderBy(p => p.Id.StartsWith("dcad.", StringComparison.Ordinal) ? 0 : 1).Select(p => new SettingsPageViewModel(p, TitleOf(p), CanReset(p)))];
        SelectedPage = Pages.FirstOrDefault(p => p.Id == pageId) ?? (Pages.Count > 0 ? Pages[0] : null);
    }

    public IReadOnlyList<SettingsPageViewModel> Pages { get; }

    /// <summary>Puts the selected page's settings back to their defaults and shows them.</summary>
    [RelayCommand(CanExecute = nameof(CanResetPage))]
    private void ResetPage()
    {
        if (SelectedPage is { } page)
        {
            Reset(page);
        }
    }

    private bool CanResetPage() => SelectedPage is { CanReset: true };

    /// <summary>Resets every page that can be reset; one failing does not stop the others.</summary>
    [RelayCommand(CanExecute = nameof(CanResetAll))]
    private void ResetAll()
    {
        foreach (var page in Pages.Where(p => p.CanReset))
        {
            Reset(page);
        }
    }

    private bool CanResetAll() => Pages.Any(p => p.CanReset);

    /// <summary>The selected page's content is created when it is first shown, not for every page when the dialog opens.</summary>
    partial void OnSelectedPageChanged(SettingsPageViewModel? value)
    {
        if (value is { Content: null })
        {
            Show(value);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around plugin settings pages.")]
    private void Reset(SettingsPageViewModel page)
    {
        try
        {
            page.Page.Reset(_host);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            _report(string.Format(System.Globalization.CultureInfo.CurrentCulture, ResetFailedFormat, page.Title, ex.Message));
        }

        // Shown again from the saved settings, reset or not, so the page never shows values that are not saved.
        if (page.Content is not null)
        {
            Show(page);
        }
    }

    private void Show(SettingsPageViewModel page)
    {
        var previous = page.Content;
        page.Content = _contentOrError(page.Title, () => page.Page.CreateContent(_host));
        (previous as IDisposable)?.Dispose();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a plugin's own member.")]
    private static string TitleOf(ISettingsPage page)
    {
        try
        {
            return page.Title;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            return page.Id;
        }
    }

    /// <summary>A page whose <see cref="ISettingsPage.CanReset"/> throws is treated as one that cannot be reset (and is
    /// reported, since its reset would otherwise silently disappear).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a plugin's own member.")]
    private bool CanReset(ISettingsPage page)
    {
        try
        {
            return page.CanReset;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            _report(string.Format(System.Globalization.CultureInfo.CurrentCulture, ResetFailedFormat, TitleOf(page), ex.Message));
            return false;
        }
    }

    /// <summary>The dialog closed: pages' content holding subscriptions or caches is released.</summary>
    public void Dispose()
    {
        foreach (var page in Pages)
        {
            (page.Content as IDisposable)?.Dispose();
            page.Content = null;
        }
    }
}

/// <summary>One page in the Settings dialog's list: its title, whether it can be reset, and its content once shown.</summary>
public sealed partial class SettingsPageViewModel(ISettingsPage page, string title, bool canReset) : ObservableObject
{
    [ObservableProperty]
    private object? _content;

    internal ISettingsPage Page { get; } = page;

    public string Id => Page.Id;

    public string Title { get; } = title;

    public bool CanReset { get; } = canReset;
}
