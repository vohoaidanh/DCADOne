// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Commands;

/// <summary>
/// Base of all built-in commands: <see cref="Execute"/> performs the change (and its cascades), library parts
/// the result uses are embedded (<see cref="UsedParts.Embed"/>), then the result is rejected if it introduces
/// any new invariant violation (<see cref="DocumentValidator"/>).
/// </summary>
public abstract record DocumentCommand : IDocumentCommand
{
    public abstract string Description { get; }

    /// <inheritdoc cref="IDocumentCommand.DescriptionKey"/>
    public virtual string DescriptionKey => GetType().Name;

    /// <inheritdoc cref="IDocumentCommand.DescriptionArguments"/>
    public virtual IReadOnlyList<string> DescriptionArguments => [];

    public CommandResult Apply(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var result = Execute(document, context);
        if (!result.Succeeded)
        {
            return result;
        }

        var after = UsedParts.Embed(result.Document, context.Parts);
        var introduced = DocumentValidator.IntroducedErrors(document, after, context.Parts);
        return introduced.Count == 0 ? CommandResult.Success(after) : CommandResult.Failure(introduced);
    }

    /// <summary>Performs the change without validating the result.</summary>
    protected internal abstract CommandResult Execute(ProjectDocument document, CommandContext context);
}
