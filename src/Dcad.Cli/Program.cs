// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

// RP-08: every command is CliApp's (testable without a process); exit 0 done, 1 DRC errors, 2 cannot run.
// What a script reads does not change with the language of the machine.
System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

return Dcad.Cli.CliApp.Run(args, Console.Out, Console.Error);
