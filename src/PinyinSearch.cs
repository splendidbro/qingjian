using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Qingjian
{
    public static class PinyinSearch
    {
        static readonly Encoding Gb = LoadGb();
        static readonly int[] Boundaries =
        {
            0xB0A1, 0xB0C5, 0xB2C1, 0xB4EE, 0xB6EA, 0xB7A2, 0xB8C1, 0xB9FE,
            0xBBF7, 0xBFA6, 0xC0AC, 0xC2E8, 0xC4C3, 0xC5B6, 0xC5BE, 0xC6DA,
            0xC8BB, 0xC8F6, 0xCBFA, 0xCDDA, 0xCEF4, 0xD1B9, 0xD4D1, 0xD7FA
        };
        static readonly char[] Letters =
        {
            'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h',
            'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q',
            'r', 's', 't', 'w', 'x', 'y', 'z'
        };
        static readonly Dictionary<char, char> Extra = new Dictionary<char, char>
        {
            { '笺', 'j' }, { '嗯', 'e' }, { '嗨', 'h' }, { '喵', 'm' }, { '哒', 'd' },
            { '咔', 'k' }, { '啰', 'l' }, { '喔', 'w' }, { '噢', 'o' }, { '囧', 'j' },
            { '梓', 'z' }, { '沐', 'm' }, { '岚', 'l' }, { '曦', 'x' }, { '昊', 'h' },
            { '皓', 'h' }, { '鑫', 'x' }, { '淼', 'm' }, { '茗', 'm' }, { '萱', 'x' },
            { '妍', 'y' }, { '婧', 'j' }, { '娅', 'y' }, { '璐', 'l' }, { '璇', 'x' },
            { '瑾', 'j' }, { '玮', 'w' }, { '琛', 'c' }, { '钊', 'z' }, { '铠', 'k' },
            { '铎', 'd' }, { '阈', 'y' }, { '炫', 'x' }, { '睿', 'r' }, { '琪', 'q' },
            { '怡', 'y' }, { '瑜', 'y' }, { '旻', 'm' }, { '茜', 'q' }, { '芙', 'f' },
            { '蓉', 'r' }, { '婷', 't' }, { '姗', 's' }, { '媛', 'y' }, { '瑶', 'y' }
        };

        static Encoding LoadGb()
        {
            try { return Encoding.GetEncoding(936); }
            catch { return null; }
        }

        public static char Initial(char c)
        {
            if (c >= 'A' && c <= 'Z') return (char)(c + 32);
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) return c;
            char mapped;
            if (Extra.TryGetValue(c, out mapped)) return mapped;
            if (c < 0x4E00 || c > 0x9FFF || Gb == null) return '\0';
            byte[] bytes = Gb.GetBytes(new[] { c });
            if (bytes.Length != 2) return '\0';
            int code = (bytes[0] << 8) | bytes[1];
            if (code < Boundaries[0] || code >= Boundaries[Boundaries.Length - 1]) return '\0';
            for (int i = 0; i < Letters.Length; i++)
                if (code >= Boundaries[i] && code < Boundaries[i + 1]) return Letters[i];
            return '\0';
        }

        static bool IsAsciiQuery(string q)
        {
            if (string.IsNullOrEmpty(q)) return false;
            for (int i = 0; i < q.Length; i++)
            {
                char c = q[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            }
            return true;
        }

        public static bool FindMatch(string text, string query, out int start, out int length)
        {
            start = -1; length = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return false;
            string q = query.Trim();
            if (q.Length == 0) return false;
            int direct = text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase);
            if (direct >= 0) { start = direct; length = q.Length; return true; }
            if (!IsAsciiQuery(q)) return false;
            string lower = q.ToLowerInvariant();
            List<char> initials = new List<char>(text.Length);
            List<int> positions = new List<int>(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = Initial(text[i]);
                if (ch != '\0') { initials.Add(ch); positions.Add(i); }
            }
            if (initials.Count < lower.Length) return false;
            string compact = new string(initials.ToArray());
            int hit = compact.IndexOf(lower, StringComparison.Ordinal);
            if (hit < 0) return false;
            start = positions[hit];
            length = positions[hit + lower.Length - 1] - start + 1;
            return true;
        }

        public static List<Tuple<int, int>> FindAllMatches(string text, string query)
        {
            List<Tuple<int, int>> results = new List<Tuple<int, int>>();
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return results;
            string q = query.Trim();
            if (q.Length == 0) return results;
            int offset = 0;
            while (offset < text.Length)
            {
                int found = text.IndexOf(q, offset, StringComparison.CurrentCultureIgnoreCase);
                if (found < 0) break;
                results.Add(Tuple.Create(found, q.Length));
                offset = found + Math.Max(1, q.Length);
            }
            if (results.Count > 0 || !IsAsciiQuery(q)) return results;
            string lower = q.ToLowerInvariant();
            List<char> initials = new List<char>(text.Length);
            List<int> positions = new List<int>(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = Initial(text[i]);
                if (ch != '\0') { initials.Add(ch); positions.Add(i); }
            }
            string compact = new string(initials.ToArray());
            int at = 0;
            while (at < compact.Length)
            {
                int hit = compact.IndexOf(lower, at, StringComparison.Ordinal);
                if (hit < 0) break;
                int s = positions[hit];
                int len = positions[hit + lower.Length - 1] - s + 1;
                results.Add(Tuple.Create(s, len));
                at = hit + Math.Max(1, lower.Length);
            }
            return results;
        }

        public static bool Contains(string text, string query)
        {
            int s, l; return FindMatch(text, query, out s, out l);
        }

        public static bool MatchesNote(Note n, string query)
        {
            if (n == null) return false;
            string q = (query ?? "").Trim();
            if (q.Length == 0) return true;
            if (Contains(n.Title, q) || Contains(n.Body, q)) return true;
            if (n.Todos != null && n.Todos.Any(t => Contains(t.Text, q))) return true;
            return false;
        }
    }
}
