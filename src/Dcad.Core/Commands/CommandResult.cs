// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Commands;

/// <summary>The new document, or the reasons why the command was rejected.</summary>
public sealed class CommandResult
{
    private CommandResult(ProjectDocument? document, IReadOnlyList<ValidationError> errors)
    {
        Document = document;
        Errors = errors;
    }

    public ProjectDocument? Document { get; }

    public IReadOnlyList<ValidationError> Errors { get; }

    [MemberNotNullWhen(true, nameof(Document))]
    public bool Succeeded => Document is not null;

    public static CommandResult Success(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new(document, []);
    }

    public static CommandResult Failure(IEnumerable<ValidationError> errors)
    {
        var list = errors.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }

        return new(null, list);
    }

    public static CommandResult Failure(string code, string message, string subject) =>
        Failure([new ValidationError(code, message, subject)]);

    public override string ToString() => Succeeded ? "Success" : "Failure: " + string.Join("; ", Errors);
}
