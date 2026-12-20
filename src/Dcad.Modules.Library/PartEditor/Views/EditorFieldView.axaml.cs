// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>One <see cref="Editor.EditorField"/> as a row: its label and the editor its kind needs.</summary>
public sealed partial class EditorFieldView : UserControl
{
    public EditorFieldView() => InitializeComponent();
}
