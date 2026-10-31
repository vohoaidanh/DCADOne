// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Recycling;
using Dcad.App.Localization;
using Dcad.Sdk.Ui;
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

    // Per open tab: its content once created, and what stops the shell tracking it (title, shown / hidden).
    private readonly Dictionary<IDockable, (object? Content, Action? StopTracking)> _createdContent = [];
    private readonly Dictionary<IVisibilityAware, int> _shownViews = new(ReferenceEqualityComparer.Instance);
    private DocumentDock? _documents;

    /// <summary>
    /// Keeps each document tab's control while the tab is open (Dock's control recycling, bound on the window's
    /// <c>DockControl</c>): when Dock rebuilds a tab - floating it, re-docking it - it reuses the same control, detached
    /// from its old place, instead of asking for new content. Entries are removed when their tab closes.
    /// </summary>
    public ControlRecycling ControlRecycling { get; } = new();

    /// <summary>Adds a document tab whose content is created on first show (a registered view, M5-T13) and, unless told
    /// otherwise, activates it. The content is created once per open tab (the Sdk contract), however often Dock asks.
    /// The title follows <paramref name="titleSource"/> from now on when given (a tab still in the background is renamed
    /// too), else the content's own <see cref="IDocumentTitle"/> once it exists.</summary>
    public IDockable AddViewDocument(string id, string title, Func<object> content, bool activate = true, IDocumentTitle? titleSource = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var documents = _documents ?? throw new InvalidOperationException("CreateLayout must run first.");
        var document = new Document
        {
            Id = id,
            Title = title,
            CanClose = true,
        };
        if (titleSource is not null)
        {
            _createdContent[document] = (null, TrackTitle(document, titleSource));
        }

        document.Content = (Func<IServiceProvider, object>)(_ =>
        {
            _createdContent.TryGetValue(document, out var created);
            if (created.Content is not { } made)
            {
                made = content();
                _createdContent[document] = (made, TrackVisibility(made) + (created.StopTracking ?? TrackTitle(document, made)));
            }

            return made;
        });
        AddDockable(documents, document);
        if (activate)
        {
            Activate(document);
        }

        return document;
    }

    /// <summary>The tab's title follows its content's <see cref="IDocumentTitle"/> (the content, or its data context when
    /// created), until the tab closes.</summary>
    private static Action? TrackTitle(Document document, object content)
    {
        if (content is IDocumentTitle own)
        {
            return Follow(own);
        }

        if (content is not StyledElement element)
        {
            return null;
        }

        // The data context may arrive (or change) after the content is created: follow whichever it is.
        var stop = element.DataContext is IDocumentTitle first ? Follow(first) : null;

        void OnDataContextChanged(object? sender, EventArgs e)
        {
            stop?.Invoke();
            stop = element.DataContext is IDocumentTitle next ? Follow(next) : null;
        }

        element.DataContextChanged += OnDataContextChanged;
        return () =>
        {
            element.DataContextChanged -= OnDataContextChanged;
            stop?.Invoke();
        };

        Action Follow(IDocumentTitle source)
        {
            void OnTitleChanged(object? sender, EventArgs e) => document.Title = source.Title;

            document.Title = source.Title;
            source.TitleChanged += OnTitleChanged;
            return () => source.TitleChanged -= OnTitleChanged;
        }
    }

    /// <summary>
    /// The one shown / hidden signal for document tabs (<see cref="IVisibilityAware"/>): Dock keeps only the selected tab
    /// of a dock in the visual tree, so a tab's content is attached while on screen and detached while another tab is
    /// selected. The content or its data context hears about it; views need not track it themselves. Returns what
    /// stops the tracking when the tab closes.
    /// </summary>
    private Action? TrackVisibility(object content)
    {
        if (content is not Visual visual)
        {
            return null;
        }

        IVisibilityAware? Target() => content as IVisibilityAware ?? (content as StyledElement)?.DataContext as IVisibilityAware;
        var attached = TopLevel.GetTopLevel(visual) is not null;
        IVisibilityAware? counted = null; // the target this content currently counts as showing

        // Re-evaluated on attach, detach and a DataContext swap: the old target is told it lost this view, the new one
        // that it gained it.
        void Update()
        {
            var target = attached ? Target() : null;
            if (ReferenceEquals(target, counted))
            {
                return;
            }

            if (counted is not null)
            {
                RemoveView(counted);
            }

            counted = target;
            if (target is not null)
            {
                AddView(target);
            }
        }

        void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            attached = true;
            Update();
        }

        void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            attached = false;
            Update();
        }

        void OnDataContextChanged(object? sender, EventArgs e) => Update();

        visual.AttachedToVisualTree += OnAttached;
        visual.DetachedFromVisualTree += OnDetached;
        var element = content as StyledElement;
        if (element is not null)
        {
            element.DataContextChanged += OnDataContextChanged;
        }

        // Created but not on screen yet (Dock attaches it next, or the tab is in the background): hidden until attached,
        // unless another tab already shows the same target.
        if (Target() is { } initial && !_shownViews.ContainsKey(initial))
        {
            initial.IsShown = false;
        }

        Update();

        // The tab closed: whatever this content still counts as showing stops counting, whether or not Dock detached
        // it first, and the shell keeps no reference to the content or its view model.
        return () =>
        {
            visual.AttachedToVisualTree -= OnAttached;
            visual.DetachedFromVisualTree -= OnDetached;
            if (element is not null)
            {
                element.DataContextChanged -= OnDataContextChanged;
            }

            attached = false;
            Update();
        };
    }

    /// <summary>Views are counted per target, so one tab hiding a view model another tab still shows never leaves a
    /// visible view stale.</summary>
    private void AddView(IVisibilityAware target)
    {
        _shownViews[target] = _shownViews.GetValueOrDefault(target) + 1;
        target.IsShown = true;
    }

    private void RemoveView(IVisibilityAware target)
    {
        if (_shownViews.TryGetValue(target, out var count) && count > 1)
        {
            _shownViews[target] = count - 1;
            return;
        }

        _shownViews.Remove(target);
        target.IsShown = false;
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
        if (!_createdContent.Remove(document, out var created))
        {
            return;
        }

        created.StopTracking?.Invoke();
        if (created.Content is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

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
