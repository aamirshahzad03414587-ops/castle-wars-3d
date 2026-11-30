using System;
using System.Collections.Generic;
using System.Text;

namespace CastleWars.Simulation
{
    /// <summary>
    /// A simple profanity filter for chat (t74u). Words on the list are masked as f***, after folding case and common
    /// look-alike digits (0→o, 1→i, 3→e, 4→a, 5→s, @→a, $→s). A few roots are matched inside longer words; the rest
    /// only as whole words (with an optional plural s), so "Scunthorpe"-style false hits stay rare. Not a moderation system.
    /// </summary>
    public static class ChatFilter
    {
        private static readonly string[] Roots = { "fuck", "shit", "nigg", "motherf" };
        private static readonly HashSet<string> Words = new HashSet<string>
        {
            "ass", "asshole", "cunt", "bastard", "bitch", "bollocks", "cock", "crap", "damn", "dick", "fag", "faggot", "piss", "prick",
            "pussy", "retard", "slut", "twat", "wank", "wanker", "whore", "arse", "arsehole", "bellend", "dickhead", "douche"
        };

        public static bool IsProfane(string word)
        {
            string w = Fold(word);
            if (w.Length == 0) return false;
            foreach (var r in Roots) if (w.Contains(r)) return true;
            if (Words.Contains(w)) return true;
            if (w.Length > 2 && w.EndsWith("s") && Words.Contains(w.Substring(0, w.Length - 1))) return true;
            if (w.Length > 3 && w.EndsWith("es") && Words.Contains(w.Substring(0, w.Length - 2))) return true;
            return false;
        }

        public static string Mask(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                if (!IsWordChar(text[i])) { sb.Append(text[i]); i++; continue; }
                int start = i;
                while (i < text.Length && IsWordChar(text[i])) i++;
                string word = text.Substring(start, i - start);
                if (IsProfane(word)) { sb.Append(word[0]); sb.Append('*', word.Length - 1); }
                else sb.Append(word);
            }
            return sb.ToString();
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '@' || c == '$';

        private static string Fold(string word)
        {
            var sb = new StringBuilder(word.Length);
            foreach (char ch in word.ToLowerInvariant())
            {
                switch (ch)
                {
                    case '0': sb.Append('o'); break;
                    case '1': sb.Append('i'); break;
                    case '3': sb.Append('e'); break;
                    case '4': case '@': sb.Append('a'); break;
                    case '5': case '$': sb.Append('s'); break;
                    default: if (char.IsLetter(ch)) sb.Append(ch); break;
                }
            }
            return sb.ToString();
        }
    }
}
