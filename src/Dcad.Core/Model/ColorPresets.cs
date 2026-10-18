// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Built-in color tables. Two-color wires are written <c>BASE/STRIPE</c>.</summary>
public static class ColorPresets
{
    public const string Iec60757Name = "iec60757";
    public const string JisName = "jis";
    public const string SaeWordsName = "sae-words";

    public static ValueDictionary<string, ColorDefinition> Iec60757 { get; } = Build(
        ("BK", 0x000000, "Black", "Đen"), ("BN", 0x8B4513, "Brown", "Nâu"), ("RD", 0xE00000, "Red", "Đỏ"),
        ("OG", 0xFF8C00, "Orange", "Cam"), ("YE", 0xFFD700, "Yellow", "Vàng"), ("GN", 0x008000, "Green", "Xanh lá"),
        ("BU", 0x0050C8, "Blue", "Xanh dương"), ("VT", 0x8A2BE2, "Violet", "Tím"), ("GY", 0x808080, "Grey", "Xám"),
        ("WH", 0xFFFFFF, "White", "Trắng"), ("PK", 0xFFA0C0, "Pink", "Hồng"), ("TQ", 0x40E0D0, "Turquoise", "Xanh ngọc"),
        ("GD", 0xD4AF37, "Gold", "Vàng kim"), ("SR", 0xC0C0C0, "Silver", "Bạc"));

    public static ValueDictionary<string, ColorDefinition> Jis { get; } = Build(
        ("B", 0x000000, "Black", "Đen"), ("W", 0xFFFFFF, "White", "Trắng"), ("R", 0xE00000, "Red", "Đỏ"),
        ("G", 0x008000, "Green", "Xanh lá"), ("Y", 0xFFD700, "Yellow", "Vàng"), ("L", 0x0050C8, "Blue", "Xanh dương"),
        ("BR", 0x8B4513, "Brown", "Nâu"), ("O", 0xFF8C00, "Orange", "Cam"), ("P", 0xFFA0C0, "Pink", "Hồng"),
        ("GR", 0x808080, "Grey", "Xám"), ("V", 0x8A2BE2, "Violet", "Tím"), ("LG", 0x90EE90, "Light green", "Xanh lá nhạt"),
        ("SB", 0x87CEEB, "Sky blue", "Xanh da trời"));

    public static ValueDictionary<string, ColorDefinition> SaeWords { get; } = Build(
        ("BLK", 0x000000, "Black", "Đen"), ("WHT", 0xFFFFFF, "White", "Trắng"), ("RED", 0xE00000, "Red", "Đỏ"),
        ("GRN", 0x008000, "Green", "Xanh lá"), ("YEL", 0xFFD700, "Yellow", "Vàng"), ("BLU", 0x0050C8, "Blue", "Xanh dương"),
        ("BRN", 0x8B4513, "Brown", "Nâu"), ("ORN", 0xFF8C00, "Orange", "Cam"), ("PNK", 0xFFA0C0, "Pink", "Hồng"),
        ("GRY", 0x808080, "Gray", "Xám"), ("VIO", 0x8A2BE2, "Violet", "Tím"), ("TAN", 0xD2B48C, "Tan", "Nâu nhạt"),
        ("LT BLU", 0x87CEEB, "Light blue", "Xanh dương nhạt"), ("LT GRN", 0x90EE90, "Light green", "Xanh lá nhạt"),
        ("DK BLU", 0x00008B, "Dark blue", "Xanh dương đậm"), ("DK GRN", 0x006400, "Dark green", "Xanh lá đậm"));

    /// <summary>Returns the preset with the given name, or null.</summary>
    public static ValueDictionary<string, ColorDefinition>? Find(string name) => name switch
    {
        Iec60757Name => Iec60757,
        JisName => Jis,
        SaeWordsName => SaeWords,
        _ => null,
    };

    private static ValueDictionary<string, ColorDefinition> Build(params (string Code, uint Rgb, string En, string Vi)[] colors) =>
        ValueDictionary.FromValues(
            colors.Select(c => new ColorDefinition(c.Code, c.Rgb)
            {
                Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", c.En), new KeyValuePair<string, string>("vi", c.Vi)]),
            }),
            c => c.Code);
}
