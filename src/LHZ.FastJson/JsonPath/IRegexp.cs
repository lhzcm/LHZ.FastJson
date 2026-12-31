using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LHZ.FastJson.JsonPath
{
    /// <summary>
    /// Translates an I-Regexp (RFC 9485) into a .NET regular expression.
    /// I-Regexp is a small subset of the .NET syntax, and some characters mean something else in it,
    /// so the pattern is parsed and written again instead of being passed through.
    /// Character classes and \p{..} work on UTF-16 code units, not on supplementary characters.
    /// </summary>
    internal sealed class IRegexp
    {
        private const int MaxDepth = 128;
        //Any single code point except line feed and carriage return
        private const string AnyCharacter = @"(?:[^\n\r\uD800-\uDFFF]|[\uD800-\uDBFF][\uDC00-\uDFFF])";

        private readonly string _pattern;
        private readonly StringBuilder _result = new StringBuilder();
        private int _position;
        private int _depth;

        private IRegexp(string pattern)
        {
            _pattern = pattern;
        }

        /// <summary>
        /// Create the regular expression, or null when the pattern is not a valid I-Regexp.
        /// </summary>
        public static Regex Create(string pattern, bool wholeString)
        {
            var translator = new IRegexp(pattern);
            if (!translator.ReadBranches() || translator._position != pattern.Length)
            {
                return null;
            }

            string result = translator._result.ToString();
            if (wholeString)
            {
                result = @"\A(?:" + result + @")\z";
            }
            try
            {
#if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
                //The pattern may come from the data, so limit the time spent backtracking
                return new Regex(result, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
#else
                return new Regex(result, RegexOptions.CultureInvariant);
#endif
            }
            catch (ArgumentException)
            {
                //For example a{2,1} or [z-a]
                return null;
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        private char Current => _position < _pattern.Length ? _pattern[_position] : '\0';

        private bool Take(char expected)
        {
            if (_position < _pattern.Length && _pattern[_position] == expected)
            {
                _position++;
                return true;
            }
            return false;
        }

        private bool ReadBranches()
        {
            while (true)
            {
                while (_position < _pattern.Length && Current != '|' && Current != ')')
                {
                    if (!ReadAtom() || !ReadQuantifier())
                    {
                        return false;
                    }
                }
                if (!Take('|'))
                {
                    return true;
                }
                _result.Append('|');
            }
        }

        private bool ReadAtom()
        {
            char c = _pattern[_position];
            switch (c)
            {
                case '.':
                    _position++;
                    _result.Append(AnyCharacter);
                    return true;
                case '\\':
                    return ReadEscape(out _);
                case '[':
                    return ReadClass();
                case '(':
                    _position++;
                    if (++_depth > MaxDepth)
                    {
                        return false;
                    }
                    _result.Append("(?:");
                    if (!ReadBranches() || !Take(')'))
                    {
                        return false;
                    }
                    _result.Append(')');
                    _depth--;
                    return true;
                case '*':
                case '+':
                case '?':
                case '{':
                case '}':
                case ']':
                    return false;
            }

            if (char.IsHighSurrogate(c) && _position + 1 < _pattern.Length && char.IsLowSurrogate(_pattern[_position + 1]))
            {
                //A following quantifier must apply to the whole surrogate pair
                _result.Append("(?:");
                AppendCharacter(c);
                AppendCharacter(_pattern[_position + 1]);
                _result.Append(')');
                _position += 2;
                return true;
            }
            AppendCharacter(c);
            _position++;
            return true;
        }

        private bool ReadQuantifier()
        {
            char c = Current;
            if (c == '*' || c == '+' || c == '?')
            {
                _result.Append(c);
                _position++;
                return true;
            }

            int start = _position;
            if (!Take('{'))
            {
                return true;
            }
            if (!ReadDigits())
            {
                return false;
            }
            if (Take(','))
            {
                ReadDigits();
            }
            if (!Take('}'))
            {
                return false;
            }
            _result.Append(_pattern, start, _position - start);
            return true;
        }

        private bool ReadDigits()
        {
            int start = _position;
            while (Current >= '0' && Current <= '9')
            {
                _position++;
            }
            return _position > start;
        }

        /// <summary>
        /// Read an escape sequence. <paramref name="character"/> is the escaped character,
        /// or null for a category escape (\p{..} / \P{..}), which cannot be the bound of a range.
        /// </summary>
        private bool ReadEscape(out char? character)
        {
            character = null;
            _position++;
            char c = Current;
            _position++;
            switch (c)
            {
                case 'n': character = '\n'; break;
                case 'r': character = '\r'; break;
                case 't': character = '\t'; break;
                case 'p':
                case 'P':
                    return ReadCategory(c);
                default:
                    if ("()*+-.?[\\]^{|}".IndexOf(c) < 0)
                    {
                        return false;
                    }
                    character = c;
                    break;
            }
            AppendCharacter(character.Value);
            return true;
        }

        private bool ReadCategory(char escape)
        {
            if (!Take('{'))
            {
                return false;
            }
            int start = _position;
            while (_position < _pattern.Length && Current != '}')
            {
                _position++;
            }
            string category = _pattern.Substring(start, _position - start);
            if (!Take('}') || !IsCategory(category))
            {
                return false;
            }
            _result.Append('\\').Append(escape).Append('{').Append(category).Append('}');
            return true;
        }

        private static bool IsCategory(string category)
        {
            if (category.Length < 1 || category.Length > 2)
            {
                return false;
            }
            string subcategories;
            switch (category[0])
            {
                case 'L': subcategories = "lmotu"; break;
                case 'M': subcategories = "cen"; break;
                case 'N': subcategories = "dlo"; break;
                case 'P': subcategories = "cdefios"; break;
                case 'Z': subcategories = "lps"; break;
                case 'S': subcategories = "ckmo"; break;
                case 'C': subcategories = "cfno"; break;
                default: return false;
            }
            return category.Length == 1 || subcategories.IndexOf(category[1]) >= 0;
        }

        private bool ReadClass()
        {
            _position++;
            _result.Append('[');
            if (Take('^'))
            {
                _result.Append('^');
            }

            bool empty = true;
            if (Take('-'))
            {
                AppendCharacter('-');
                empty = false;
            }
            while (!Take(']'))
            {
                if (Take('-'))
                {
                    //A literal '-' is only allowed at the start or the end
                    if (!Take(']'))
                    {
                        return false;
                    }
                    AppendCharacter('-');
                    _result.Append(']');
                    return true;
                }
                if (!ReadClassCharacter(out bool isCategory))
                {
                    return false;
                }
                empty = false;

                if (!isCategory && Current == '-' && _position + 1 < _pattern.Length && _pattern[_position + 1] != ']')
                {
                    _position++;
                    _result.Append('-');
                    if (!ReadClassCharacter(out bool endIsCategory) || endIsCategory)
                    {
                        return false;
                    }
                }
            }
            _result.Append(']');
            return !empty;
        }

        private bool ReadClassCharacter(out bool isCategory)
        {
            isCategory = false;
            if (_position >= _pattern.Length)
            {
                return false;
            }
            char c = _pattern[_position];
            if (c == '\\')
            {
                bool valid = ReadEscape(out char? character);
                isCategory = character == null;
                return valid;
            }
            if (c == '-' || c == '[' || c == ']')
            {
                return false;
            }
            AppendCharacter(c);
            _position++;
            return true;
        }

        /// <summary>
        /// Write a literal character as \uXXXX, so that it never has a special meaning in .NET.
        /// </summary>
        private void AppendCharacter(char c)
        {
            _result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
        }
    }
}
