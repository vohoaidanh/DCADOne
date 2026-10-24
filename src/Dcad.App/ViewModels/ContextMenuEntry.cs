// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;

namespace Dcad.App.ViewModels;

/// <summary>One entry of a canvas context menu (SH-28): label, keys shown at the right, and the command it runs
/// (the same command as the ribbon item). <see cref="IsSeparatorBefore"/> draws a line above it.</summary>
public sealed record ContextMenuEntry(string Label, string? Keys, ICommand Command, bool IsSeparatorBefore = false);
