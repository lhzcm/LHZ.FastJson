using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.JsonClass;
using StringView = LHZ.FastJson.JsonClass.Internal.StringView;

namespace LHZ.FastJson.JsonPath
{
    /// <summary>
    /// Recursive descent parser for the JSONPath grammar of RFC 9535. It also checks that function
    /// expressions are well-typed, so a parsed query cannot fail because of its own structure.
    /// </summary>
    internal sealed class JsonPathParser
    {
        private const int MaxDepth = 128;
        //The integer range allowed by I-JSON
        private const long MaxInteger = 9007199254740991;

        private readonly string _path;
        private int _position;
        private int _depth;

        public JsonPathParser(string path)
        {
            _path = path;
        }

        public JsonPathQuery Parse()
        {
            if (Current != '$')
            {
                throw Expected("'$'");
            }
            var query = ParseQuery();
            if (_position != _path.Length)
            {
                throw Expected("'.' or '['");
            }
            return query;
        }

        #region Characters

        private char Current => Peek(0);

        private char Peek(int offset)
        {
            int index = _position + offset;
            return index < _path.Length ? _path[index] : '\0';
        }

        private bool Take(char expected)
        {
            if (_position < _path.Length && _path[_position] == expected)
            {
                _position++;
                return true;
            }
            return false;
        }

        private void Require(char expected)
        {
            if (!Take(expected))
            {
                throw Expected("'" + expected + "'");
            }
        }

        /// <returns>Whether any blank space was skipped</returns>
        private bool SkipBlank()
        {
            int start = _position;
            while (Current == ' ' || Current == '\t' || Current == '\n' || Current == '\r')
            {
                _position++;
            }
            return _position != start;
        }

        private JsonPathException Expected(string what)
        {
            return JsonExceptions.PathExpected(_path, _position, what);
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static bool IsLowerAlpha(char c)
        {
            return c >= 'a' && c <= 'z';
        }

        #endregion

        #region Queries, segments and selectors

        /// <summary>
        /// A query starting with '$' or '@'.
        /// </summary>
        private JsonPathQuery ParseQuery()
        {
            bool relative = Current == '@';
            _position++;

            var segments = new List<Segment>();
            bool singular = true;
            while (true)
            {
                //Blank space belongs to the query only when a segment follows it
                int end = _position;
                SkipBlank();
                if (Current != '.' && Current != '[')
                {
                    _position = end;
                    break;
                }
                segments.Add(ParseSegment(ref singular));
            }
            return new JsonPathQuery(relative, segments.ToArray(), singular);
        }

        private Segment ParseSegment(ref bool singular)
        {
            if (Take('['))
            {
                return new Segment(false, ParseBracketedSelection(ref singular));
            }

            Require('.');
            bool descendant = Take('.');
            if (descendant)
            {
                singular = false;
                if (Take('['))
                {
                    return new Segment(true, ParseBracketedSelection(ref singular));
                }
            }
            if (Take('*'))
            {
                singular = false;
                return new Segment(descendant, new Selector[] { new WildcardSelector() });
            }
            return new Segment(descendant, new Selector[] { new NameSelector(ParseShorthandName()) });
        }

        /// <summary>
        /// The selectors after '['.
        /// </summary>
        private Selector[] ParseBracketedSelection(ref bool singular)
        {
            //In a singular query the brackets hold exactly one name or index, without blank space
            bool blank = SkipBlank();
            var selectors = new List<Selector>();
            while (true)
            {
                selectors.Add(ParseSelector());
                blank |= SkipBlank();
                if (!Take(','))
                {
                    break;
                }
                SkipBlank();
            }
            if (!Take(']'))
            {
                throw Expected("',' or ']'");
            }

            if (blank || selectors.Count != 1 || !(selectors[0] is NameSelector || selectors[0] is IndexSelector))
            {
                singular = false;
            }
            return selectors.ToArray();
        }

        private Selector ParseSelector()
        {
            char c = Current;
            if (c == '\'' || c == '"')
            {
                return new NameSelector(ParseString());
            }
            if (Take('*'))
            {
                return new WildcardSelector();
            }
            if (Take('?'))
            {
                SkipBlank();
                return new FilterSelector(ParseLogicalExpression());
            }
            if (c == '-' || c == ':' || IsDigit(c))
            {
                return ParseIndexOrSlice();
            }
            throw Expected("a selector");
        }

        private Selector ParseIndexOrSlice()
        {
            long? start = null;
            if (Current != ':')
            {
                start = ParseInteger();
                int end = _position;
                SkipBlank();
                if (Current != ':')
                {
                    _position = end;
                    return new IndexSelector(start.Value);
                }
            }
            Require(':');
            SkipBlank();
            long? stop = ParseOptionalInteger();
            SkipBlank();
            long step = 1;
            if (Take(':'))
            {
                SkipBlank();
                step = ParseOptionalInteger() ?? 1;
            }
            return new SliceSelector(start, stop, step);
        }

        private long? ParseOptionalInteger()
        {
            if (Current == '-' || IsDigit(Current))
            {
                return ParseInteger();
            }
            return null;
        }

        /// <summary>
        /// "0" or an optionally negative integer without leading zeros.
        /// </summary>
        private long ParseInteger()
        {
            int start = _position;
            bool negative = Take('-');
            if (!IsDigit(Current) || (negative && Current == '0'))
            {
                throw Expected("a digit from 1 to 9");
            }
            if (Take('0'))
            {
                if (IsDigit(Current))
                {
                    throw Expected("no digit after a leading zero");
                }
                return 0;
            }

            long value = 0;
            while (IsDigit(Current))
            {
                value = value * 10 + (_path[_position++] - '0');
                if (value > MaxInteger)
                {
                    throw JsonExceptions.PathNumberOutOfRange(start);
                }
            }
            return negative ? -value : value;
        }

        private string ParseShorthandName()
        {
            int start = _position;
            while (_position < _path.Length)
            {
                char c = _path[_position];
                if (c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= 0x80 && !char.IsSurrogate(c))
                    || (IsDigit(c) && _position > start))
                {
                    _position++;
                }
                else if (char.IsHighSurrogate(c) && char.IsLowSurrogate(Peek(1)))
                {
                    _position += 2;
                }
                else
                {
                    break;
                }
            }
            if (_position == start)
            {
                throw Expected("a property name");
            }
            return _path.Substring(start, _position - start);
        }

        private string ParseString()
        {
            char quote = _path[_position++];
            var result = new StringBuilder();
            while (true)
            {
                if (_position >= _path.Length)
                {
                    throw Expected("the closing quote");
                }
                int start = _position;
                char c = _path[_position++];
                if (c == quote)
                {
                    return result.ToString();
                }

                if (c == '\\')
                {
                    ParseEscape(quote, start, result);
                }
                else if (char.IsHighSurrogate(c) && char.IsLowSurrogate(Current))
                {
                    result.Append(c).Append(_path[_position++]);
                }
                else if (c < 0x20 || char.IsSurrogate(c))
                {
                    throw JsonExceptions.PathInvalidString(start);
                }
                else
                {
                    result.Append(c);
                }
            }
        }

        private void ParseEscape(char quote, int start, StringBuilder result)
        {
            char c = Current;
            _position++;
            switch (c)
            {
                case 'b': result.Append('\b'); return;
                case 'f': result.Append('\f'); return;
                case 'n': result.Append('\n'); return;
                case 'r': result.Append('\r'); return;
                case 't': result.Append('\t'); return;
                case '/': result.Append('/'); return;
                case '\\': result.Append('\\'); return;
                case 'u':
                    char first = ParseHexCharacter(start);
                    if (char.IsHighSurrogate(first) && Take('\\') && Take('u'))
                    {
                        char second = ParseHexCharacter(start);
                        if (char.IsLowSurrogate(second))
                        {
                            result.Append(first).Append(second);
                            return;
                        }
                    }
                    else if (!char.IsSurrogate(first))
                    {
                        result.Append(first);
                        return;
                    }
                    throw JsonExceptions.PathInvalidString(start);
                default:
                    //Only the quote that delimits the string can be escaped
                    if (c != quote)
                    {
                        throw JsonExceptions.PathInvalidString(start);
                    }
                    result.Append(c);
                    return;
            }
        }

        private char ParseHexCharacter(int start)
        {
            int value = 0;
            for (int i = 0; i < 4; i++)
            {
                char c = Current;
                _position++;
                int digit;
                if (IsDigit(c))
                {
                    digit = c - '0';
                }
                else if (c >= 'a' && c <= 'f')
                {
                    digit = c - 'a' + 10;
                }
                else if (c >= 'A' && c <= 'F')
                {
                    digit = c - 'A' + 10;
                }
                else
                {
                    throw JsonExceptions.PathInvalidString(start);
                }
                value = value * 16 + digit;
            }
            return (char)value;
        }

        #endregion

        #region Filter expressions

        private LogicalExpression ParseLogicalExpression()
        {
            Enter();
            var operands = new List<LogicalExpression>();
            do
            {
                SkipBlank();
                operands.Add(ParseAndExpression());
            }
            while (TakeOperator('|'));
            _depth--;
            return operands.Count == 1 ? operands[0] : new OrExpression(operands.ToArray());
        }

        private LogicalExpression ParseAndExpression()
        {
            var operands = new List<LogicalExpression>();
            do
            {
                SkipBlank();
                operands.Add(ParseBasicExpression());
            }
            while (TakeOperator('&'));
            return operands.Count == 1 ? operands[0] : new AndExpression(operands.ToArray());
        }

        /// <summary>
        /// Skip blank space and take "||" or "&amp;&amp;" when it follows.
        /// </summary>
        private bool TakeOperator(char c)
        {
            SkipBlank();
            if (Current == c && Peek(1) == c)
            {
                _position += 2;
                return true;
            }
            return false;
        }

        private void Enter()
        {
            if (++_depth > MaxDepth)
            {
                throw JsonExceptions.PathNestedTooDeep(_position, MaxDepth);
            }
        }

        /// <summary>
        /// A parenthesized expression, a comparison or a test (of a query or a function result).
        /// </summary>
        private LogicalExpression ParseBasicExpression()
        {
            if (Take('!'))
            {
                SkipBlank();
                if (Current == '(')
                {
                    return new NotExpression(ParseParenthesized());
                }
                if (Current == '@' || Current == '$')
                {
                    return new NotExpression(new ExistenceExpression(ParseQuery()));
                }
                if (IsLowerAlpha(Current))
                {
                    int functionStart = _position;
                    return new NotExpression(ToTest(ParseFunction(), functionStart));
                }
                throw Expected("'(', a query or a function");
            }
            if (Current == '(')
            {
                return ParseParenthesized();
            }

            int start = _position;
            var operand = ParseOperand();
            SkipBlank();
            if (!TryParseComparisonOperator(out var comparisonOperator))
            {
                if (operand.Query != null)
                {
                    return new ExistenceExpression(operand.Query);
                }
                if (operand.Function != null)
                {
                    return ToTest(operand, start);
                }
                throw Expected("a comparison operator");
            }

            var left = ToComparable(operand, start);
            SkipBlank();
            start = _position;
            var right = ToComparable(ParseOperand(), start);
            return new ComparisonExpression(left, comparisonOperator, right);
        }

        private LogicalExpression ParseParenthesized()
        {
            Require('(');
            var expression = ParseLogicalExpression();
            SkipBlank();
            Require(')');
            return expression;
        }

        private bool TryParseComparisonOperator(out ComparisonOperator comparisonOperator)
        {
            char first = Current;
            bool orEqual = Peek(1) == '=';
            comparisonOperator = ComparisonOperator.Equal;
            switch (first)
            {
                case '=' when orEqual: comparisonOperator = ComparisonOperator.Equal; break;
                case '!' when orEqual: comparisonOperator = ComparisonOperator.NotEqual; break;
                case '<': comparisonOperator = orEqual ? ComparisonOperator.LessOrEqual : ComparisonOperator.Less; break;
                case '>': comparisonOperator = orEqual ? ComparisonOperator.GreaterOrEqual : ComparisonOperator.Greater; break;
                default: return false;
            }
            _position += orEqual ? 2 : 1;
            return true;
        }

        /// <summary>
        /// A literal, a query or a function expression; exactly one member of the result is set
        /// (for a function: <see cref="Operand.Function"/> and either Value or Logical).
        /// </summary>
        private struct Operand
        {
            public JsonPathQuery Query;
            public IJsonObject Literal;
            public string Function;
            public ValueExpression Value;
            public LogicalExpression Logical;
        }

        private Operand ParseOperand()
        {
            char c = Current;
            if (c == '@' || c == '$')
            {
                return new Operand { Query = ParseQuery() };
            }
            if (c == '\'' || c == '"')
            {
                return new Operand { Literal = new JsonString(ParseString()) };
            }
            if (c == '-' || IsDigit(c))
            {
                return new Operand { Literal = ParseNumber() };
            }
            if (IsLowerAlpha(c))
            {
                int start = _position;
                string name = ParseFunctionName();
                if (Current == '(')
                {
                    _position = start;
                    return ParseFunction();
                }
                switch (name)
                {
                    case "true": return new Operand { Literal = JsonBoolean.True };
                    case "false": return new Operand { Literal = JsonBoolean.False };
                    case "null": return new Operand { Literal = JsonNull.Null };
                }
                _position = start;
            }
            throw Expected("a literal, a query or a function");
        }

        private JsonNumber ParseNumber()
        {
            int start = _position;
            Take('-');
            if (Take('0'))
            {
                if (IsDigit(Current))
                {
                    throw Expected("no digit after a leading zero");
                }
            }
            else
            {
                ParseDigits();
            }
            if (Take('.'))
            {
                ParseDigits();
            }
            if (Take('e') || Take('E'))
            {
                if (!Take('+'))
                {
                    Take('-');
                }
                ParseDigits();
            }
            //Keep the number text like the JSON reader does; it is converted when compared
            return new JsonNumber(new StringView(_path.Substring(start, _position - start)));
        }

        private void ParseDigits()
        {
            if (!IsDigit(Current))
            {
                throw Expected("a digit");
            }
            while (IsDigit(Current))
            {
                _position++;
            }
        }

        private string ParseFunctionName()
        {
            int start = _position;
            while (IsLowerAlpha(Current) || Current == '_' || IsDigit(Current))
            {
                _position++;
            }
            return _path.Substring(start, _position - start);
        }

        private Operand ParseFunction()
        {
            Enter();
            int start = _position;
            string name = ParseFunctionName();
            if (name != "length" && name != "count" && name != "value" && name != "match" && name != "search")
            {
                throw JsonExceptions.PathUnknownFunction(start, name);
            }
            Require('(');
            SkipBlank();

            var function = new Operand { Function = name };
            switch (name)
            {
                case "length":
                    function.Value = new LengthExpression(ParseValueArgument());
                    break;
                case "count":
                    function.Value = new CountExpression(ParseNodesArgument());
                    break;
                case "value":
                    function.Value = new QueryValueExpression(ParseNodesArgument());
                    break;
                default:
                    var input = ParseValueArgument();
                    SkipBlank();
                    Require(',');
                    SkipBlank();
                    function.Logical = new RegexExpression(input, ParseValueArgument(), name == "match");
                    break;
            }

            SkipBlank();
            Require(')');
            _depth--;
            return function;
        }

        /// <summary>
        /// An argument of ValueType: a literal, a singular query or a function returning a value.
        /// </summary>
        private ValueExpression ParseValueArgument()
        {
            int start = _position;
            return ToComparable(ParseOperand(), start);
        }

        /// <summary>
        /// An argument of NodesType: any query. No function returns a node list.
        /// </summary>
        private JsonPathQuery ParseNodesArgument()
        {
            if (Current != '@' && Current != '$')
            {
                throw Expected("a query");
            }
            return ParseQuery();
        }

        private static ValueExpression ToComparable(Operand operand, int start)
        {
            if (operand.Literal != null)
            {
                return new LiteralExpression(operand.Literal);
            }
            if (operand.Query != null && operand.Query.IsSingular)
            {
                return new QueryValueExpression(operand.Query);
            }
            if (operand.Value != null)
            {
                return operand.Value;
            }
            throw JsonExceptions.PathNotComparable(start);
        }

        private static LogicalExpression ToTest(Operand function, int start)
        {
            if (function.Logical == null)
            {
                throw JsonExceptions.PathNotTestable(start, function.Function);
            }
            return function.Logical;
        }

        #endregion
    }
}
