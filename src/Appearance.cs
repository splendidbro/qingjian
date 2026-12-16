using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;

namespace Qingjian
{
    // Appearance is stored with notes, so snapshots retain custom colors without credentials.
    [DataContract]
    public sealed class NoteAppearance
    {
        [DataMember] public string Color = "cream";
        [DataMember] public int Transparency;
        [DataMember] public int TextSize;
        [DataMember] public int LineSpacing = 155;
        [DataMember] public bool Dense;
        public static NoteAppearance From(Note n)
        { return new NoteAppearance { Color = n.Color, Transparency = n.Transparency, TextSize = n.TextSize, LineSpacing = n.LineSpacing, Dense = n.Dense }; }
        public void Normalize()
        {
            Color = AppearanceColors.Normalize(Color); Transparency = Math.Max(0, Math.Min(85, Transparency));
            if (TextSize != 0) TextSize = Math.Max(12, Math.Min(24, TextSize));
            if (!new[] { 125, 155, 185 }.Contains(LineSpacing)) LineSpacing = 155;
        }
        public void Apply(Note n)
        { n.Color = Color; n.Transparency = Transparency; n.TextSize = TextSize; n.LineSpacing = LineSpacing; n.Dense = Dense; }
        public static NoteAppearance Theme(string key)
        {
            switch (key)
            {
                case "paper": return new NoteAppearance { Color = "cream", TextSize = 14 };
                case "green": return new NoteAppearance { Color = "sage", TextSize = 14, Transparency = 10 };
                case "gray": return new NoteAppearance { Color = "#666A6D", TextSize = 14, Transparency = 15, LineSpacing = 125, Dense = true };
                case "dark": return new NoteAppearance { Color = "#252B32", TextSize = 14, Transparency = 5 };
                default: throw new ArgumentException("未知主题。", "key");
            }
        }
    }
    public static class AppearanceColors
    {
        static readonly string[] names = { "cream", "sage", "rose", "blue", "lilac" };
        static readonly string[] values = { "#FFFBF0", "#F2F8F4", "#FDF2F4", "#F0F6FC", "#F5F2FB" };
        public static bool TryHex(string input, out string hex)
        {
            hex = null; string s = (input ?? "").Trim(); if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6 || s.Any(c => !Uri.IsHexDigit(c))) return false;
            hex = "#" + s.ToUpperInvariant(); return true;
        }
        public static string Normalize(string color)
        { string hex; return names.Contains(color) ? color : TryHex(color, out hex) ? hex : "cream"; }
        public static string Hex(string color)
        { string valid = Normalize(color); int index = Array.IndexOf(names, valid); return index < 0 ? valid : values[index]; }
        public static double Luminance(string color)
        {
            string hex = Hex(color); double[] rgb = new double[3];
            for (int i = 0; i < 3; i++) { double v = int.Parse(hex.Substring(1 + i * 2, 2), NumberStyles.HexNumber) / 255.0; rgb[i] = v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
            return rgb[0] * .2126 + rgb[1] * .7152 + rgb[2] * .0722;
        }
        public static bool LightText(string color) { return Luminance(color) < .179; }
        public static void Remember(Document doc, string color)
        {
            string hex; if (!TryHex(color, out hex)) return;
            if (doc.RecentColors == null) doc.RecentColors = new List<string>();
            doc.RecentColors.RemoveAll(x => string.Equals(x, hex, StringComparison.OrdinalIgnoreCase));
            doc.RecentColors.Insert(0, hex); if (doc.RecentColors.Count > 8) doc.RecentColors.RemoveRange(8, doc.RecentColors.Count - 8);
        }
    }
}
