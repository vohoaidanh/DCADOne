// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Recycling;
using Dcad.App.Localization;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Docking;

/// <summary>
/// The document area of the main window (SH-10): one tab strip of documents - sheets, the Devices grid, any
/// registered view - added with <see cref="AddViewDocument"/>. The left column, Output panel, tool strip and
/// status bar are fixed shell regions (docs/ui/shell, D-09 / SH-12), not dock panes.
/// </summary>
internal sealed class DcadDockFactory : Factory
{
    /// <summary>Id prefix of a contributed panel (now a left-column or Output tab).</summary>
    public const string PanelPrefix = "Panel:";

    private readonly Dictionary<IDockable, object> _createdContent = [];
    private DocumentDock? _documents;

    /// <summary>
    /// Keeps each document tab's control while the tab is open (Dock's control recycling, bound on the window's
    /// <c>DockControl</c>): when Dock rebuilds a tab - floating it, re-docking it - it reuses the same control, detached
    /// from its old place, instead of asking for new content. Entries are removed when their tab closes.
    /// </summary>
    public ControlRecycling ControlRecycling { get; } = new();

    /// <summary>Adds a document tab whose content is created on first show (a registered view, M5-T13) and, unless told
    /// otherwise, activates it. The content is created once per open tab (the Sdk contract), however often Dock asks.</summary>
    public IDockable AddViewDocument(string id, string title, Func<object> content, bool activate = true)
    {
        ArgumentNullException.ThrowIfNull(content);
        var documents = _documents ?? throw new InvalidOperationException("CreateLayout must run first.");
        var document = new Document
        {
            Id = id,
            Title = title,
            CanClose = true,
        };
        document.Content = (Func<IServiceProvider, object>)(_ =>
        {
            if (!_createdContent.TryGetValue(document, out var created))
            {
                _createdContent[document] = created = content();
            }

            return created;
        });
        AddDockable(documents, document);
        if (activate)
        {
            Activate(document);
        }

        return document;
    }

    /// <summary>
    /// Releases what <paramref name="document"/>'s content factory created, once its tab is closed: content that is
    /// <see cref="IDisposable"/> (a plugin view holding subscriptions or caches) is disposed, so closing a tab never
    /// leaks it. Only the created content itself - never its DataContext, which may be a long-lived shared view model.
    /// </summary>
    public void ReleaseContent(IDockable document)
    {
        ArgumentNullException.ThrowIfNull(document);
        ControlRecycling.Remove(document);
        if (_createdContent.Remove(document, out var created) && created is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    /// <summary>The open document tab with this dock id, or null.</summary>
    public IDockable? FindDocument(string id) => _documents?.VisibleDockables?.FirstOrDefault(d => d.Id == id);

    public void Activate(IDockable document)
    {
        ArgumentNullException.ThrowIfNull(document);
        SetActiveDockable(document);
        if (document.Owner is IDock owner)
        {
            SetFocusedDockable(owner, document);
        }
    }

    public override IRootDock CreateLayout()
    {
        var welcome = new Document
        {
            Id = "Welcome",
            Title = Strings.DocumentWelcomeTitle,
            Content = Placeholder(Strings.DocumentWelcomeTitle, Strings.DocumentWelcomeBody),
        };

        var documents = new DocumentDock
        {
            Id = "Documents",
            Title = "Documents",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(welcome),
            ActiveDockable = welcome,
        };
        _documents = documents;

        var root = (RootDock)CreateRootDock();
        root.Id = "Root";
        root.IsCollapsable = false;
        root.VisibleDockables = CreateList<IDockable>(documents);
        root.DefaultDockable = documents;
        root.ActiveDockable = documents;
        return root;
    }

    private static Func<IServiceProvider, object> Placeholder(string header, string text) =>
        _ => new Border
        {
            Padding = new Thickness(24),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = header, FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.7 },
                },
            },
        };
}
