// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Recycling;
using Dcad.Sdk.Ui;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Docking;

/// <summary>
/// The document area of the main window (SH-10): one tab strip of documents - sheets, the Devices grid, any
/// document kind's tab - added with <see cref="AddViewDocument"/>. The left and right columns, Output panel and
/// status bar are fixed shell regions (docs/ui/shell, D-63, D-64 / SH-12), not dock panes.
/// </summary>
internal sealed class DcadDockFactory : Factory
{
    /// <summary>Id prefix of a contributed panel (now a left-column or Output tab).</summary>
    public const string PanelPrefix = "Panel:";

    // Per open tab: its content once created, the control Dock shows for it, and what stops the shell tracking it
    // (title, shown / hidden).
    private readonly Dictionary<IDockable, (object Content, Control Shown, Action? StopTracking)> _createdContent = [];
    private readonly Dictionary<IVisibilityAware, int> _shownViews = new(ReferenceEqualityComparer.Instance);
    private DocumentDock? _documents;

    /// <summary>
    /// Keeps each document tab's control while the tab is open (Dock's control recycling, bound on the window's
    /// <c>DockControl</c>): when Dock rebuilds a tab - floating it, re-docking it - it reuses the same control, detached
    /// from its old place, instead of asking for new content. Entries are removed when their tab closes.
    /// </summary>
    public ControlRecycling ControlRecycling { get; } = new();

    /// <summary>Adds a document tab whose content is created on first show (a document kind's, or the Welcome page) and, unless told
    /// otherwise, activates it. The content is created once per open tab (the Sdk contract), however often Dock asks.
    /// The title follows the content's own <see cref="IDocumentTitle"/> once it exists. Content that is not a control (a
    /// view model, or the error placeholder of content that failed to build) is shown through the app's data templates
    /// - Dock itself only accepts a control and would throw while laying the tab out.</summary>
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
                var made = content();
                // A wrapped view model is the wrapper's data context, so it is told it is shown and gives the title as
                // the data context of a view would.
                var shown = made as Control ?? new ContentControl { Content = made, DataContext = made };
                created = (made, shown, TrackVisibility(shown) + TrackTitle(document, shown));
                _createdContent[document] = created;
                ContentCreated?.Invoke(this, document);
            }

            return created.Shown;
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

    /// <summary>Raised when a tab's content is created (on its first show), so contracts it implements can be followed.</summary>
    public event EventHandler<IDockable>? ContentCreated;

    /// <summary>The tab's content, or its data context, as <typeparamref name="T"/> (an Sdk contract such as
    /// <see cref="ISaveableDocument"/>); null before the content exists or when neither implements it.</summary>
    public T? ContentOf<T>(IDockable document)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!_createdContent.TryGetValue(document, out var created))
        {
            return null;
        }

        return created.Content as T ?? (created.Content as StyledElement)?.DataContext as T ?? created.Shown.DataContext as T;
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

    /// <summary>The document tabs of the main window in tab order (tabs floated into their own window are not cycled).</summary>
    public IReadOnlyList<IDockable> DocumentTabs => _documents?.VisibleDockables is { } tabs ? [.. tabs] : [];

    /// <summary>Puts the given tabs first in the main window's document area, in this order (a floated tab is left where it is).
    /// Moving a tab activates it: the caller brings the right one to the front afterwards.</summary>
    public void ArrangeDocuments(IEnumerable<IDockable> order)
    {
        if (_documents is not { VisibleDockables: { } tabs } documents)
        {
            return;
        }

        var position = 0;
        foreach (var tab in order.Where(tabs.Contains))
        {
            if (!ReferenceEquals(tabs[position], tab))
            {
                MoveDockable(documents, tab, tabs[position]);
            }

            position++;
        }
    }

    /// <summary>The tab in front in the main window's document area, or null.</summary>
    public IDockable? FrontDocument => _documents?.ActiveDockable;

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
        // The Welcome page (SH-19) is the shell's own document tab, added and closed by the shell like any other.
        var documents = new DocumentDock
        {
            Id = "Documents",
            Title = "Documents",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(),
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
}
