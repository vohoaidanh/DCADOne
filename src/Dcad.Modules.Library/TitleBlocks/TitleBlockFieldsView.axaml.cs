// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>The Fields list of the title block editor (CR-46); everything it does is <see cref="TitleBlockFieldsViewModel"/>.</summary>
public sealed partial class TitleBlockFieldsView : UserControl
{
    public TitleBlockFieldsView() => InitializeComponent();
}
