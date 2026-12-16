using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Qingjian
{
    public static class LinkDetector
    {
        static readonly Regex UrlPattern = new Regex(@"https?://[^\s<>""'`\u3000\uFF0C\u3002\uFF01\uFF1F\uFF1B\uFF1A\u3001\)\]\u300D\u300F\uFF09]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static List<string> FindUrls(string text)
        {
            List<string> results = new List<string>();
            if (string.IsNullOrEmpty(text)) return results;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in UrlPattern.Matches(text))
            {
                string candidate = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']');
                Uri uri;
                if (Uri.TryCreate(candidate, UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && seen.Add(candidate))
                    results.Add(candidate);
            }
            return results;
        }

        public static string UrlAt(string text, int charIndex)
        {
            if (string.IsNullOrEmpty(text) || charIndex < 0 || charIndex > text.Length) return null;
            foreach (Match m in UrlPattern.Matches(text))
            {
                string candidate = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']');
                if (charIndex >= m.Index && charIndex <= m.Index + candidate.Length)
                {
                    Uri uri;
                    if (Uri.TryCreate(candidate, UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                        return candidate;
                }
            }
            return null;
        }

        public static string FormatNoteForCopy(Note note)
        {
            if (note == null) return "";
            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(note.Title)) sb.AppendLine(note.Title.Trim());
            if (note.Kind == "todo")
            {
                foreach (Todo t in note.Todos)
                    sb.AppendLine((t.Done ? "[x] " : "[ ] ") + t.Text);
            }
            else if (!string.IsNullOrEmpty(note.Body))
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(note.Body);
            }
            return sb.ToString().TrimEnd();
        }
    }
}
