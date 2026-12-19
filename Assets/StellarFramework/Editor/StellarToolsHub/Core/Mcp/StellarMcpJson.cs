using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StellarFramework.Editor
{
    /// <summary>
    /// 零外部依赖的轻量 RFC-8259 JSON 解析与序列化工具，供 StellarFramework MCP 与更新检查使用。
    /// </summary>
    public static class StellarMcpJson
    {
        public static object Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            var parser = new Parser(json);
            return parser.ParseValue();
        }

        public static string Serialize(object value, bool pretty = false)
        {
            var sb = new StringBuilder(256);
            WriteValue(sb, value, pretty, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            switch (value)
            {
                case string str:
                    WriteString(sb, str);
                    return;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    return;
                case int i:
                    sb.Append(i.ToString(CultureInfo.InvariantCulture));
                    return;
                case long l:
                    sb.Append(l.ToString(CultureInfo.InvariantCulture));
                    return;
                case float f:
                    if (float.IsNaN(f) || float.IsInfinity(f)) sb.Append("0");
                    else sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case double d:
                    if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("0");
                    else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case decimal dec:
                    sb.Append(dec.ToString(CultureInfo.InvariantCulture));
                    return;
                case IDictionary dict:
                    WriteObject(sb, dict, pretty, indent);
                    return;
                case IEnumerable enumerable:
                    WriteArray(sb, enumerable, pretty, indent);
                    return;
                default:
                    WriteString(sb, value.ToString());
                    return;
            }
        }

        private static void WriteObject(StringBuilder sb, IDictionary dict, bool pretty, int indent)
        {
            sb.Append('{');
            bool first = true;
            foreach (DictionaryEntry entry in dict)
            {
                if (!first)
                {
                    sb.Append(',');
                }

                first = false;
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent + 1);
                }

                WriteString(sb, entry.Key?.ToString() ?? string.Empty);
                sb.Append(pretty ? ": " : ":");
                WriteValue(sb, entry.Value, pretty, indent + 1);
            }

            if (pretty && !first)
            {
                sb.Append('\n');
                AppendIndent(sb, indent);
            }

            sb.Append('}');
        }

        private static void WriteArray(StringBuilder sb, IEnumerable items, bool pretty, int indent)
        {
            sb.Append('[');
            bool first = true;
            foreach (object item in items)
            {
                if (!first)
                {
                    sb.Append(',');
                }

                first = false;
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent + 1);
                }

                WriteValue(sb, item, pretty, indent + 1);
            }

            if (pretty && !first)
            {
                sb.Append('\n');
                AppendIndent(sb, indent);
            }

            sb.Append(']');
        }

        private static void AppendIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++)
            {
                sb.Append("  ");
            }
        }

        private static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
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
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }

            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _json;
            private int _pos;

            public Parser(string json)
            {
                _json = json ?? string.Empty;
                _pos = 0;
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _json.Length)
                {
                    return null;
                }

                char c = _json[_pos];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': return ParseLiteral("true", true);
                    case 'f': return ParseLiteral("false", false);
                    case 'n': return ParseLiteral("null", null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }

                        return null;
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                _pos++; // '{'
                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _json.Length) break;
                    if (_json[_pos] == '}')
                    {
                        _pos++;
                        break;
                    }

                    if (_json[_pos] != '"')
                    {
                        break;
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ':')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }

                    object val = ParseValue();
                    dict[key] = val;

                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                    }
                    else if (_pos < _json.Length && _json[_pos] == '}')
                    {
                        _pos++;
                        break;
                    }
                    else
                    {
                        break;
                    }
                }

                return dict;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _pos++; // '['
                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _json.Length) break;
                    if (_json[_pos] == ']')
                    {
                        _pos++;
                        break;
                    }

                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                    }
                    else if (_pos < _json.Length && _json[_pos] == ']')
                    {
                        _pos++;
                        break;
                    }
                    else
                    {
                        break;
                    }
                }

                return list;
            }

            private string ParseString()
            {
                var sb = new StringBuilder();
                _pos++; // '"'
                while (_pos < _json.Length)
                {
                    char c = _json[_pos++];
                    if (c == '"')
                    {
                        break;
                    }

                    if (c == '\\' && _pos < _json.Length)
                    {
                        char esc = _json[_pos++];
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
                                if (_pos + 4 <= _json.Length &&
                                    int.TryParse(_json.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                {
                                    sb.Append((char)code);
                                    _pos += 4;
                                }
                                break;
                            default:
                                sb.Append(esc);
                                break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                return sb.ToString();
            }

            private object ParseLiteral(string expected, object result)
            {
                if (_pos + expected.Length <= _json.Length &&
                    string.Compare(_json, _pos, expected, 0, expected.Length, StringComparison.Ordinal) == 0)
                {
                    _pos += expected.Length;
                    return result;
                }

                return null;
            }

            private object ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;
                if (_pos < _json.Length && _json[_pos] == '-') _pos++;
                while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9') _pos++;
                if (_pos < _json.Length && _json[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9') _pos++;
                }

                if (_pos < _json.Length && (_json[_pos] == 'e' || _json[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (_pos < _json.Length && (_json[_pos] == '+' || _json[_pos] == '-')) _pos++;
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9') _pos++;
                }

                string raw = _json.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                {
                    return l;
                }

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    return d;
                }

                return 0;
            }

            private void SkipWhitespace()
            {
                while (_pos < _json.Length && char.IsWhiteSpace(_json[_pos]))
                {
                    _pos++;
                }
            }
        }
    }
}
