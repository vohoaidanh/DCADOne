// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Plugins.DrcBasic;

/// <summary>What the rules say, in the UI's language (<c>Resources/DrcStrings.resx</c> and its vi satellite); a rule names its text and gives
/// the values, never a sentence of its own.</summary>
internal static class DrcText
{
    private static readonly ResourceManager Resources = new("Dcad.Plugins.DrcBasic.Resources.DrcStrings", typeof(DrcText).Assembly);

    /// <summary>The text <paramref name="key"/> with its values; numbers with a point, as everywhere in dcad.</summary>
    public static string Of(string key, params object?[] values) =>
        string.Format(CultureInfo.InvariantCulture, Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key, values);

    /// <summary>A pin as a person reads it: <c>K1.P.85</c>.</summary>
    public static string Pin(ProjectDocument document, PinRef pin)
    {
        ArgumentNullException.ThrowIfNull(document);
        return $"{(document.Devices.TryGetValue(pin.Device, out var device) ? device.Tag : "?")}.{pin.Port}.{pin.Pin}";
    }
}
