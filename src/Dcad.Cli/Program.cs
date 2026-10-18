// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;

if (args.Length > 0)
{
    // Exit with an error so scripts and CI never mistake "nothing happened" for success.
    Console.Error.WriteLine($"dcad-cli: unknown command '{args[0]}' (no commands are implemented yet).");
    return 2;
}

var version = Assembly.GetExecutingAssembly()
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
Console.WriteLine($"dcad-cli {version} - command line interface (no commands implemented yet)");
return 0;
