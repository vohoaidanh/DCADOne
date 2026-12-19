// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>
/// The one editor a property row asks for (D-110). A row makes only this one: with every kind made and the others hidden, the rows of a
/// controller took seconds to appear at each selection.
/// </summary>
public sealed class PropertyEditorTemplate : IDataTemplate
{
    public IDataTemplate? Text { get; set; }

    public IDataTemplate? Suggest { get; set; }

    public IDataTemplate? Choice { get; set; }

    public IDataTemplate? Swatch { get; set; }

    public IDataTemplate? Toggle { get; set; }

    public IDataTemplate? ReadOnly { get; set; }

    public bool Match(object? data) => data is PropertyFieldViewModel;

    public Control? Build(object? param)
    {
        var template = param switch
        {
            PropertyFieldViewModel { IsToggle: true } => Toggle,
            PropertyFieldViewModel { IsReadOnlyText: true } => ReadOnly,
            PropertyFieldViewModel { IsSwatchChoice: true } => Swatch,
            PropertyFieldViewModel { IsChoice: true } => Choice,
            PropertyFieldViewModel { IsSuggest: true } => Suggest,
            _ => Text,
        };
        return template?.Build(param);
    }
}
