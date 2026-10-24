// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Dcad.App.Localization;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Sdk.Ui;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Docking;

/// <summary>Builds the default dock layout of the main window: project tree, document tabs,
/// properties, command line and messages panels (M5-T2/T4), plus the panels plugins contribute
/// (M5-T13), each beside the built-in panel at its <see cref="IPanelContribution.Placement"/>.
/// Document tabs - sheets, the Devices grid, any registered view - are added with <see cref="AddViewDocument"/>.</summary>
internal sealed class DcadDockFactory(
    CommandLineViewModel commandLine,
    ProjectTreeViewModel projectTree,
    PropertiesViewModel properties,
    DrcPanelViewModel drc,
    IReadOnlyList<IPanelContribution> panels,
    IUiHost host) : Factory
{
    /// <summary>Dock id prefix of a contributed panel's tool.</summary>
    public const string PanelPrefix = "Panel:";

    private readonly Dictionary<string, IDockable> _panes = [];
    private DocumentDock? _documents;

    /// <summary>
    /// The named panes built by <see cref="CreateLayout"/> (keys: "ProjectPane", "PropertiesPane",
    /// "MessagesPane", "CommandPane"), for <see cref="Factory.HideDockable(IDockable)"/>/
    /// <see cref="Factory.RestoreDockable(IDockable)"/> calls by direct reference. The string-id
    /// overloads of those methods go through <see cref="Factory.DockableLocator"/>, which this
    /// factory does not populate, so callers use these references instead.
    /// </summary>
    public IDockable? GetPane(string id) => _panes.GetValueOrDefault(id);

    /// <summary>Adds a document tab whose content is created on first show (a registered view, M5-T13) and, unless told otherwise, activates it.</summary>
    public IDockable AddViewDocument(string id, string title, Func<object> content, bool activate = true)
    {
        ArgumentNullException.ThrowIfNull(content);
        var documents = _documents ?? throw new InvalidOperationException("CreateLayout must run first.");
        var document = new Document
        {
            Id = id,
            Title = title,
            CanClose = true,
            Content = (Func<IServiceProvider, object>)(_ => content()),
        };
        AddDockable(documents, document);
        if (activate)
        {
            Activate(document);
        }

        return document;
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

        var bottomRow = new ProportionalDock
        {
            Id = "BottomLayout",
            Orientation = Dock.Model.Core.Orientation.Horizontal,
            Proportion = 0.2,
            VisibleDockables = CreateList<IDockable>(
                CommandPane(),
                new ProportionalDockSplitter(),
                ToolPane("MessagesPane", Strings.PanelMessagesTitle, Strings.PanelMessagesBody, Alignment.Bottom, 0.5, PanelPlacement.Bottom,
                    _ => new DrcPaneView { DataContext = drc })),
        };

        var mainLayout = new ProportionalDock
        {
            Id = "MainLayout",
            Orientation = Dock.Model.Core.Orientation.Vertical,
            VisibleDockables = CreateList<IDockable>(
                new ProportionalDock
                {
                    Id = "UpperLayout",
                    Orientation = Dock.Model.Core.Orientation.Horizontal,
                    Proportion = 0.8, // the drawing gets the height; Output stays small (SH-12)
                    VisibleDockables = CreateList<IDockable>(
                        // docs/ui D-09 (SH-08, SH-09): one left column - navigation on top, Properties below (45 / 55).
                        new ProportionalDock
                        {
                            Id = "LeftColumn",
                            Orientation = Dock.Model.Core.Orientation.Vertical,
                            Proportion = 0.22,
                            VisibleDockables = CreateList<IDockable>(
                                ToolPane("ProjectPane", Strings.PanelProjectTitle, Strings.PanelProjectBody, Alignment.Left, 0.45, PanelPlacement.Left,
                                    _ => new ProjectPaneView { DataContext = projectTree }),
                                new ProportionalDockSplitter(),
                                ToolPane("PropertiesPane", Strings.PanelPropertiesTitle, Strings.PanelPropertiesBody, Alignment.Left, 0.55, PanelPlacement.Right,
                                    _ => new PropertiesPaneView { DataContext = properties })),
                        },
                        new ProportionalDockSplitter(),
                        documents),
                    ActiveDockable = documents,
                },
                new ProportionalDockSplitter(),
                bottomRow),
        };

        var root = (RootDock)CreateRootDock();
        root.Id = "Root";
        root.IsCollapsable = false;
        root.VisibleDockables = CreateList<IDockable>(mainLayout);
        root.DefaultDockable = mainLayout;
        root.ActiveDockable = mainLayout;
        return root;
    }

    /// <summary>A tool pane: its built-in tool first, then the contributed panels placed there.</summary>
    private ToolDock ToolPane(string id, string title, string body, Alignment alignment, double proportion, PanelPlacement placement, Func<IServiceProvider, object>? content = null)
    {
        var tool = new Tool
        {
            Id = id + ".Tool",
            Title = title,
            Content = content ?? Placeholder(title, body),
        };

        var tools = new List<IDockable> { tool };
        tools.AddRange(panels.Where(p => p.Placement == placement).Select(p => new Tool
        {
            Id = PanelPrefix + p.Id,
            Title = p.Title,
            Content = (Func<IServiceProvider, object>)(_ => p.CreateContent(host)),
        }));

        var toolDock = new ToolDock
        {
            Id = id,
            Title = title,
            Alignment = alignment,
            Proportion = proportion,
            VisibleDockables = CreateList(tools.ToArray()),
            ActiveDockable = tool,
        };
        _panes[id] = toolDock;
        return toolDock;
    }

    private ToolDock CommandPane()
    {
        var tool = new Tool
        {
            Id = "CommandPane.Tool",
            Title = Strings.PanelCommandTitle,
            Content = (Func<IServiceProvider, object>)(_ => new CommandPaneView { DataContext = commandLine }),
        };

        var toolDock = new ToolDock
        {
            Id = "CommandPane",
            Title = Strings.PanelCommandTitle,
            Alignment = Alignment.Bottom,
            Proportion = 0.5,
            VisibleDockables = CreateList<IDockable>(tool),
            ActiveDockable = tool,
        };
        _panes["CommandPane"] = toolDock;
        return toolDock;
    }

    private static Func<IServiceProvider, object> Placeholder(string header, string text) =>
        _ => new Border
        {
            Padding = new Thickness(12),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = header, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.7 },
                },
            },
        };
}
