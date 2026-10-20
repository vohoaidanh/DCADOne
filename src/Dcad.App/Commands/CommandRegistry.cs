// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Commands;

/// <summary>
/// Resolves typed text (a command's name or one of its aliases, case-insensitive) to its
/// <see cref="CommandDescriptor"/>. The single source both the command line and any menu/toolbar
/// item invoke, per docs/07-ui-ux.md section 4: "Command line and toolbar invoke the same command
/// objects."
/// </summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDescriptor> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CommandDescriptor> _commands = [];

    public IReadOnlyList<CommandDescriptor> Commands => _commands;

    public void Register(CommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        _commands.Add(descriptor);
        _byKey[descriptor.Name] = descriptor;
        foreach (var alias in descriptor.Aliases)
        {
            _byKey[alias] = descriptor;
        }
    }

    public bool TryResolve(string input, out CommandDescriptor? descriptor) =>
        _byKey.TryGetValue(input.Trim(), out descriptor);
}
