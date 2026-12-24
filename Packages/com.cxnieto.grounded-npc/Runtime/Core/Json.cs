using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GroundedNpc
{
    /// Reads and writes JSON as dictionaries, lists, strings, doubles and bools. JsonUtility can't be used off Unity or with free-form objects.
    public static class Json
    {
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string s: Quote(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case IDictionary<string, object> map:
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in map)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Quote(sb, kv.Key);
                        sb.Append(':');
                        Write(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                case IEnumerable list:
                    sb.Append('[');
                    bool start = true;
                    foreach (var item in list)
                    {
                        if (!start) sb.Append(',');
                        start = false;
                        Write(sb, item);
                    }
                    sb.Append(']');
                    break;
                case IFormattable n: sb.Append(n.ToString(null, CultureInfo.InvariantCulture)); break;
                default: throw new ArgumentException("Can't write " + v.GetType());
            }
        }

        static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            sb.Append('"');
        }

        /// Null when the text isn't valid JSON. A model is allowed to be wrong, so this never throws.
        public static Dictionary<string, object> Object(string text)
        {
            int i = 0;
            return text != null && Value(text, ref i, 0, out var v) && End(text, i) ? v as Dictionary<string, object> : null;
        }

        static bool End(string t, int i) { Space(t, ref i); return i == t.Length; }
        static void Space(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        static bool Value(string t, ref int i, int depth, out object v)
        {
            v = null;
            Space(t, ref i);
            if (i >= t.Length || depth > 64) return false;
            switch (t[i])
            {
                case '{': return Map(t, ref i, depth, out v);
                case '[': return List(t, ref i, depth, out v);
                case '"': bool ok = Text(t, ref i, out var s); v = s; return ok;
                case 't': v = true; return Word(t, ref i, "true");
                case 'f': v = false; return Word(t, ref i, "false");
                case 'n': return Word(t, ref i, "null");
            }
            int from = i;
            while (i < t.Length && "+-0123456789.eE".IndexOf(t[i]) >= 0) i++;
            if (!double.TryParse(t.Substring(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return false;
            v = n;
            return true;
        }

        static bool Word(string t, ref int i, string word)
        {
            if (string.CompareOrdinal(t, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        static bool Map(string t, ref int i, int depth, out object v)
        {
            var map = new Dictionary<string, object>();
            v = map;
            i++;
            Space(t, ref i);
            if (i < t.Length && t[i] == '}') { i++; return true; }
            while (true)
            {
                Space(t, ref i);
                if (i >= t.Length || t[i] != '"' || !Text(t, ref i, out var key)) return false;
                Space(t, ref i);
                if (i >= t.Length || t[i++] != ':' || !Value(t, ref i, depth + 1, out var item)) return false;
                map[key] = item;
                Space(t, ref i);
                if (i >= t.Length) return false;
                char c = t[i++];
                if (c == '}') return true;
                if (c != ',') return false;
            }
        }

        static bool List(string t, ref int i, int depth, out object v)
        {
            var list = new List<object>();
            v = list;
            i++;
            Space(t, ref i);
            if (i < t.Length && t[i] == ']') { i++; return true; }
            while (true)
            {
                if (!Value(t, ref i, depth + 1, out var item)) return false;
                list.Add(item);
                Space(t, ref i);
                if (i >= t.Length) return false;
                char c = t[i++];
                if (c == ']') return true;
                if (c != ',') return false;
            }
        }

        static bool Text(string t, ref int i, out string s)
        {
            var sb = new StringBuilder();
            s = null;
            for (i++; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '"') { i++; s = sb.ToString(); return true; }
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= t.Length) return false;
                switch (t[i])
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 >= t.Length || !int.TryParse(t.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)) return false;
                        sb.Append((char)code);
                        i += 4;
                        break;
                    case '"': case '\\': case '/': sb.Append(t[i]); break;
                    default: return false;
                }
            }
            return false;
        }
    }
}
