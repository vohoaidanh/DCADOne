// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>A tab of the left column (SH-08: Project · Design · Parts and plugin panels) or of the Output panel
/// (SH-12: Output · DRC · Find results · Command history and plugin panels). <see cref="Content"/> is a view model
/// shown through the window's data templates, or a plugin's own control. A plugin panel passes a factory instead: its
/// content is created the first time the tab is shown, so start-up does not build every plugin's UI.</summary>
public sealed partial class PanelTabViewModel(string id, string label, string icon, Func<object> createContent) : ObservableObject
{
    private readonly Lazy<object> _content = new(createContent);

    public PanelTabViewModel(string id, string label, string icon, object content)
        : this(id, label, icon, () => content)
    {
    }

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Count shown after the label, e.g. the DRC issues "(3)"; null shows nothing.</summary>
    [ObservableProperty]
    private int? _badge;

    public string Id { get; } = id;

    public string Label { get; } = label;

    public string Icon { get; } = icon;

    /// <summary>The tab's content, created on first use.</summary>
    public object Content => _content.Value;
}
