// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Docking;

/// <summary>Builds the default empty dock layout of the main window (M0 shell).</summary>
internal sealed class DcadDockFactory : Factory
{
    public override IRootDock CreateLayout()
    {
        var welcome = new Document
        {
            Id = "Welcome",
            Title = "Welcome",
            Content = Placeholder("dcad", "Open or create a project to get started (not implemented yet)."),
        };

        var documents = new DocumentDock
        {
            Id = "Documents",
            Title = "Documents",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(welcome),
            ActiveDockable = welcome,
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
                        ToolPane("ProjectPane", "Project", Alignment.Left, 0.2),
                        new ProportionalDockSplitter(),
                        documents,
                        new ProportionalDockSplitter(),
                        ToolPane("PropertiesPane", "Properties", Alignment.Right, 0.2)),
                    ActiveDockable = documents,
                },
                new ProportionalDockSplitter(),
                ToolPane("MessagesPane", "Messages", Alignment.Bottom, 0.2)),
        };

        var root = (RootDock)CreateRootDock();
        root.Id = "Root";
        root.IsCollapsable = false;
        root.VisibleDockables = CreateList<IDockable>(mainLayout);
        root.DefaultDockable = mainLayout;
        root.ActiveDockable = mainLayout;
        return root;
    }

    private ToolDock ToolPane(string id, string title, Alignment alignment, double proportion)
    {
        var tool = new Tool
        {
            Id = id + ".Tool",
            Title = title,
            Content = Placeholder(title, "Empty for now."),
        };

        return new ToolDock
        {
            Id = id,
            Title = title,
            Alignment = alignment,
            Proportion = proportion,
            VisibleDockables = CreateList<IDockable>(tool),
            ActiveDockable = tool,
        };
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
