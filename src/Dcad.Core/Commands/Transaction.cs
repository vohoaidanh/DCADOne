// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>Runs several commands as one undo step; the result is validated once at the end (all or nothing).</summary>
public sealed record Transaction : DocumentCommand
{
    private readonly string _description;

    public Transaction(string description, IEnumerable<IDocumentCommand> commands)
    {
        _description = description;
        Commands = ValueList.From(commands);
    }

    public override string Description => _description;

    /// <summary>A transaction's words are its maker's, already in the user's language: no key to look up.</summary>
    public override string DescriptionKey => string.Empty;

    public ValueList<IDocumentCommand> Commands { get; }

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        var current = document;
        foreach (var command in Commands)
        {
            var result = command is DocumentCommand builtIn ? builtIn.Execute(current, context) : command.Apply(current, context);
            if (!result.Succeeded)
            {
                return result;
            }

            current = result.Document;
        }

        return CommandResult.Success(current);
    }
}
