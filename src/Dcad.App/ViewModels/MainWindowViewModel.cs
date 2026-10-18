// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Docking;
using Dock.Model.Controls;

namespace Dcad.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = "dcad";

    public MainWindowViewModel()
    {
        var factory = new DcadDockFactory();
        var layout = factory.CreateLayout();
        factory.InitLayout(layout);
        Layout = layout;
    }

    public IRootDock Layout { get; }
}
