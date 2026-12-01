using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiarsDen.Net
{
    /// <summary>
    /// Minimal streaming JSON writer. We write views by hand (not with a reflection serializer) so the exact
    /// shape the phone page expects, and what is left out for privacy, is explicit in <see cref="ViewJson"/>.
    /// </summary>
    public sealed class JsonWriter
    {
        readonly StringBuilder sb = new StringBuilder(2048);
        readonly Stack<bool> first = new Stack<bool>();
        bool afterName;

        void Sep()
        {
            if (afterName) { afterName = false; return; }
            if (first.Count == 0) return;
            if (first.Peek()) { first.Pop(); first.Push(false); }
            else sb.Append(',');
        }

        public JsonWriter BeginObject() { Sep(); sb.Append('{'); first.Push(true); return this; }
        public JsonWriter EndObject() { first.Pop(); sb.Append('}'); return this; }
        public JsonWriter BeginArray() { Sep(); sb.Append('['); first.Push(true); return this; }
        public JsonWriter EndArray() { first.Pop(); sb.Append(']'); return this; }

        public JsonWriter Name(string name)
        {
            Sep();
            WriteString(name);
            sb.Append(':');
            afterName = true;
            return this;
        }

        public JsonWriter Value(string s) { Sep(); if (s == null) sb.Append("null"); else WriteString(s); return this; }
        public JsonWriter Value(int i) { Sep(); sb.Append(i.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(long i) { Sep(); sb.Append(i.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(bool b) { Sep(); sb.Append(b ? "true" : "false"); return this; }
        public JsonWriter Null() { Sep(); sb.Append("null"); return this; }

        public JsonWriter Prop(string name, string v) => Name(name).Value(v);
        public JsonWriter Prop(string name, int v) => Name(name).Value(v);
        public JsonWriter Prop(string name, bool v) => Name(name).Value(v);

        void WriteString(string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case (char)0x2028: sb.Append("\\u2028"); break;
                    case (char)0x2029: sb.Append("\\u2029"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public override string ToString() => sb.ToString();
    }

    /// <summary>
    /// Minimal JSON reader for the small messages phones send. Objects become
    /// <c>Dictionary&lt;string, object&gt;</c>, arrays <c>List&lt;object&gt;</c>, numbers <c>double</c>.
    /// Throws <see cref="FormatException"/> on bad input. Depth-limited so hostile input can't blow the stack.
    /// </summary>
    public static class JsonReader
    {
        const int MaxDepth = 32;

        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("null input");
            int i = 0;
            var v = ParseValue(json, ref i, 0);
            SkipWs(json, ref i);
            if (i != json.Length) throw new FormatException("trailing characters at " + i);
            return v;
        }

        /// <summary>Parse and return the top-level object, or null if it isn't valid JSON or isn't an object.</summary>
        public static Dictionary<string, object> TryParseObject(string json)
        {
            try { return Parse(json) as Dictionary<string, object>; }
            catch (FormatException) { return null; }
        }

        static object ParseValue(string s, ref int i, int depth)
        {
            if (depth > MaxDepth) throw new FormatException("too deep");
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end");
            char c = s[i];
            switch (c)
            {
                case '{': return ParseObject(s, ref i, depth);
                case '[': return ParseArray(s, ref i, depth);
                case '"': return ParseString(s, ref i);
                case 't': Expect(s, ref i, "true"); return true;
                case 'f': Expect(s, ref i, "false"); return false;
                case 'n': Expect(s, ref i, "null"); return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
                    throw new FormatException("unexpected '" + c + "' at " + i);
            }
        }

        static Dictionary<string, object> ParseObject(string s, ref int i, int depth)
        {
            var d = new Dictionary<string, object>();
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new FormatException("expected key at " + i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("expected ':' at " + i);
                i++;
                d[key] = ParseValue(s, ref i, depth + 1);
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("unterminated object");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new FormatException("expected ',' or '}' at " + i);
            }
        }

        static List<object> ParseArray(string s, ref int i, int depth)
        {
            var list = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i, depth + 1));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("unterminated array");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return list; }
                throw new FormatException("expected ',' or ']' at " + i);
            }
        }

        static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c < 0x20) throw new FormatException("unescaped control character");
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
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
                        if (i + 4 > s.Length) throw new FormatException("bad \\u escape");
                        for (int j = 0; j < 4; j++)
                        {
                            char digit = s[i + j];
                            if (!((digit >= '0' && digit <= '9') || (digit >= 'a' && digit <= 'f') || (digit >= 'A' && digit <= 'F')))
                                throw new FormatException("bad \\u escape");
                        }
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("bad escape \\" + e);
                }
            }
            throw new FormatException("unterminated string");
        }

        static double ParseNumber(string s, ref int i)
        {
            int start = i;
            if (s[i] == '-') i++;
            if (i >= s.Length) throw new FormatException("bad number at " + start);
            if (s[i] == '0') i++;
            else
            {
                if (s[i] < '1' || s[i] > '9') throw new FormatException("bad number at " + start);
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            }
            if (i < s.Length && s[i] == '.')
            {
                int digits = ++i;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                if (i == digits) throw new FormatException("missing fractional digits");
            }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                int digits = i;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                if (i == digits) throw new FormatException("missing exponent digits");
            }
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                || double.IsInfinity(d) || double.IsNaN(d))
                throw new FormatException("bad number at " + start);
            return d;
        }

        static void Expect(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw new FormatException("expected " + word + " at " + i);
            i += word.Length;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }
    }
}
