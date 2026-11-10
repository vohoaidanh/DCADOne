// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>The anchor names dcad reads. A symbol without one falls back to the default position of that text.</summary>
public static class SymbolAnchorNames
{
    public const string Tag = "label.tag";
    public const string Description = "label.description";
    public const string Part = "label.part";
    public const string Value = "label.value";
    public const string CrossReference = "xref";
    public const string Contacts = "contacts";
}
