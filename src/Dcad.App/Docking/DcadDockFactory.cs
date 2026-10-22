// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Dcad.App.Localization;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Docking;

/// <summary>Builds the default dock layout of the main window: project tree, document tabs,
/// properties, command line and messages panels (M5-T2/T4).</summary>
internal sealed class DcadDockFactory(
    CommandLineViewModel commandLine,
    DeviceGridViewModel deviceGrid,
    ProjectTreeViewModel projectTree,
    PropertiesViewModel properties,
    DrcPanelViewModel drc) : Factory
{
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

    /// <summary>Adds a sheet tab (M5-T7) hosting a <see cref="SheetView"/> for <paramref name="editor"/> and makes it the active document.</summary>
    public IDockable AddSheetDocument(string id, SheetEditorViewModel editor)
    {
        var documents = _documents ?? throw new InvalidOperationException("CreateLayout must run first.");
        var document = new Document
        {
            Id = id,
            Title = editor.Title,
            CanClose = true,
            Content = (Func<IServiceProvider, object>)(_ => new SheetView { DataContext = editor }),
        };
        AddDockable(documents, document);
        Activate(document);
        return document;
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

        var devices = new Document
        {
            Id = "Devices",
            Title = Strings.DocumentDevicesTitle,
            Content = (Func<IServiceProvider, object>)(_ => new DeviceGridView { DataContext = deviceGrid }),
        };

        var documents = new DocumentDock
        {
            Id = "Documents",
            Title = "Documents",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(welcome, devices),
            ActiveDockable = welcome,
        };
        _documents = documents;

        var bottomRow = new ProportionalDock
        {
            Id = "BottomLayout",
            Orientation = Dock.Model.Core.Orientation.Horizontal,
            VisibleDockables = CreateList<IDockable>(
                CommandPane(),
                new ProportionalDockSplitter(),
                ToolPane("MessagesPane", Strings.PanelMessagesTitle, Strings.PanelMessagesBody, Alignment.Bottom, 0.5,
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
                    VisibleDockables = CreateList<IDockable>(
                        ToolPane("ProjectPane", Strings.PanelProjectTitle, Strings.PanelProjectBody, Alignment.Left, 0.2,
                            _ => new ProjectPaneView { DataContext = projectTree }),
                        new ProportionalDockSplitter(),
                        documents,
                        new ProportionalDockSplitter(),
                        ToolPane("PropertiesPane", Strings.PanelPropertiesTitle, Strings.PanelPropertiesBody, Alignment.Right, 0.2,
                            _ => new PropertiesPaneView { DataContext = properties })),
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

    private ToolDock ToolPane(string id, string title, string body, Alignment alignment, double proportion, Func<IServiceProvider, object>? content = null)
    {
        var tool = new Tool
        {
            Id = id + ".Tool",
            Title = title,
            Content = content ?? Placeholder(title, body),
        };

        var toolDock = new ToolDock
        {
            Id = id,
            Title = title,
            Alignment = alignment,
            Proportion = proportion,
            VisibleDockables = CreateList<IDockable>(tool),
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
