using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WfsLiveWallpaper.Common
{
    /// <summary>
    /// Lightweight zero-dependency JSON parser and serializer for .NET Framework 4.x.
    /// Keeps WfsEngine free of System.Web.Extensions or third-party JSON bloat.
    /// </summary>
    public static class MiniJson
    {
        public static object Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            using (var sr = new StringReader(json))
            {
                return ParseValue(sr);
            }
        }

        public static Dictionary<string, object> DeserializeObject(string json)
        {
            return Deserialize(json) as Dictionary<string, object>;
        }

        public static string Serialize(object obj, bool pretty = false)
        {
            var sb = new StringBuilder();
            SerializeValue(obj, sb, pretty, 0);
            return sb.ToString();
        }

        public static string GetString(Dictionary<string, object> dict, string key, string fallback = "")
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
                return Convert.ToString(val, CultureInfo.InvariantCulture);
            return fallback;
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback = false)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                if (val is bool) return (bool)val;
                bool b;
                if (bool.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out b)) return b;
            }
            return fallback;
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int fallback = 0)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToInt32(val, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        public static long GetLong(Dictionary<string, object> dict, string key, long fallback = 0L)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToInt64(val, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        public static double GetDouble(Dictionary<string, object> dict, string key, double fallback = 0.0)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToDouble(val, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        private static void SkipWhitespace(StringReader sr)
        {
            while (sr.Peek() != -1 && char.IsWhiteSpace((char)sr.Peek()))
                sr.Read();
        }

        private static object ParseValue(StringReader sr)
        {
            SkipWhitespace(sr);
            int p = sr.Peek();
            if (p == -1) return null;
            char c = (char)p;
            if (c == '{') return ParseObject(sr);
            if (c == '[') return ParseArray(sr);
            if (c == '"') return ParseString(sr);
            if (c == 't' || c == 'f') return ParseBool(sr);
            if (c == 'n') { ReadWord(sr); return null; }
            if (c == '-' || char.IsDigit(c)) return ParseNumber(sr);
            throw new FormatException("Unexpected JSON character: " + c);
        }

        private static Dictionary<string, object> ParseObject(StringReader sr)
        {
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            sr.Read(); // '{'
            while (true)
            {
                SkipWhitespace(sr);
                int p = sr.Peek();
                if (p == -1) break;
                if ((char)p == '}') { sr.Read(); break; }
                if ((char)p == ',') { sr.Read(); continue; }

                string key = ParseString(sr);
                SkipWhitespace(sr);
                if (sr.Peek() == ':') sr.Read();
                object val = ParseValue(sr);
                dict[key] = val;
            }
            return dict;
        }

        private static List<object> ParseArray(StringReader sr)
        {
            var list = new List<object>();
            sr.Read(); // '['
            while (true)
            {
                SkipWhitespace(sr);
                int p = sr.Peek();
                if (p == -1) break;
                if ((char)p == ']') { sr.Read(); break; }
                if ((char)p == ',') { sr.Read(); continue; }
                list.Add(ParseValue(sr));
            }
            return list;
        }

        private static string ParseString(StringReader sr)
        {
            var sb = new StringBuilder();
            sr.Read(); // '"'
            while (sr.Peek() != -1)
            {
                char c = (char)sr.Read();
                if (c == '"') break;
                if (c == '\\')
                {
                    if (sr.Peek() == -1) break;
                    char esc = (char)sr.Read();
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            var hex = new char[4];
                            for (int i = 0; i < 4 && sr.Peek() != -1; i++)
                                hex[i] = (char)sr.Read();
                            sb.Append((char)Convert.ToInt32(new string(hex), 16));
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static bool ParseBool(StringReader sr)
        {
            string w = ReadWord(sr);
            return string.Equals(w, "true", StringComparison.Ordinal);
        }

        private static string ReadWord(StringReader sr)
        {
            var sb = new StringBuilder();
            while (sr.Peek() != -1 && char.IsLetter((char)sr.Peek()))
                sb.Append((char)sr.Read());
            return sb.ToString();
        }

        private static object ParseNumber(StringReader sr)
        {
            var sb = new StringBuilder();
            bool isFloat = false;
            while (sr.Peek() != -1)
            {
                char c = (char)sr.Peek();
                if (char.IsDigit(c) || c == '-' || c == '+')
                {
                    sb.Append((char)sr.Read());
                }
                else if (c == '.' || c == 'e' || c == 'E')
                {
                    isFloat = true;
                    sb.Append((char)sr.Read());
                }
                else break;
            }
            string num = sb.ToString();
            if (!isFloat)
            {
                long l;
                if (long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                    return l;
            }
            double d;
            double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
            return d;
        }

        private static void SerializeValue(object val, StringBuilder sb, bool pretty, int indent)
        {
            if (val == null) { sb.Append("null"); return; }
            if (val is bool) { sb.Append(((bool)val) ? "true" : "false"); return; }
            if (val is string) { SerializeString((string)val, sb); return; }
            if (val is IDictionary) { SerializeObject((IDictionary)val, sb, pretty, indent); return; }
            if (val is IEnumerable) { SerializeArray((IEnumerable)val, sb, pretty, indent); return; }
            if (val is IConvertible)
            {
                sb.Append(Convert.ToString(val, CultureInfo.InvariantCulture));
                return;
            }
            SerializeString(val.ToString(), sb);
        }

        private static void SerializeObject(IDictionary dict, StringBuilder sb, bool pretty, int indent)
        {
            sb.Append('{');
            bool first = true;
            foreach (DictionaryEntry de in dict)
            {
                if (!first) sb.Append(',');
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                SerializeString(Convert.ToString(de.Key, CultureInfo.InvariantCulture), sb);
                sb.Append(pretty ? ": " : ":");
                SerializeValue(de.Value, sb, pretty, indent + 1);
                first = false;
            }
            if (!first && pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append('}');
        }

        private static void SerializeArray(IEnumerable arr, StringBuilder sb, bool pretty, int indent)
        {
            sb.Append('[');
            bool first = true;
            foreach (object item in arr)
            {
                if (!first) sb.Append(',');
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                SerializeValue(item, sb, pretty, indent + 1);
                first = false;
            }
            if (!first && pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append(']');
        }

        private static void SerializeString(string s, StringBuilder sb)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
