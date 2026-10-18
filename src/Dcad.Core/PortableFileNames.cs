// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>Rules for file and folder names that must work on Windows, Linux and macOS.</summary>
public static class PortableFileNames
{
    private static readonly HashSet<string> ReservedStems = new(StringComparer.OrdinalIgnoreCase)
    {
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    };

    /// <summary>
    /// True if Windows treats <paramref name="name"/> as a device (<c>nul</c>, <c>com1.json</c>...) or
    /// silently changes it (leading/trailing dot or space).
    /// </summary>
    public static bool IsReserved(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0 || name[0] == '.' || name[^1] == '.' || name[0] == ' ' || name[^1] == ' ')
        {
            return true;
        }

        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return ReservedStems.Contains(dot < 0 ? name : name[..dot]);
    }
}
