// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Commands;

/// <summary>Services a command may use. Commands never access files, clocks or the network.</summary>
public sealed record CommandContext(IPartCatalog Parts)
{
    public static CommandContext Default { get; } = new(InMemoryPartCatalog.Empty);
}
