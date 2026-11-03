// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Kinds of entities that can carry variant expressions or extension data.</summary>
public enum EntityKind
{
    Device,
    Wire,
    Cable,
    Harness,
    Sheet,
    Network,
    Symbol,
}
