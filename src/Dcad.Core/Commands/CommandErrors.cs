// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Commands;

/// <summary>Precondition failures shared by commands. Codes: <c>{KIND}_NOT_FOUND</c>, <c>{KIND}_ALREADY_EXISTS</c>.</summary>
internal static class CommandErrors
{
    public static CommandResult NotFound(string kind, object id) =>
        CommandResult.Failure($"{kind.ToUpperInvariant()}_NOT_FOUND", $"{kind} '{id}' does not exist.", $"{kind.ToLowerInvariant()}:{id}");

    public static CommandResult AlreadyExists(string kind, object id) =>
        CommandResult.Failure($"{kind.ToUpperInvariant()}_ALREADY_EXISTS", $"{kind} '{id}' already exists.", $"{kind.ToLowerInvariant()}:{id}");
}
