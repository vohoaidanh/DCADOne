// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>
/// Runs a command that does not derive from <see cref="DocumentCommand"/> (e.g. a plugin's own
/// <see cref="IDocumentCommand"/>) with the same guarantees as a built-in one: used library parts are embedded and the
/// result is rejected if it introduces an invariant violation. <see cref="DocumentStore"/> wraps every such command, so
/// no change reaches the document without validation.
/// </summary>
internal sealed record ValidatedCommand(IDocumentCommand Inner) : DocumentCommand
{
    public override string Description => Inner.Description;

    public override string DescriptionKey => Inner.DescriptionKey;

    public override IReadOnlyList<string> DescriptionArguments => Inner.DescriptionArguments;

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context) => Inner.Apply(document, context);
}
