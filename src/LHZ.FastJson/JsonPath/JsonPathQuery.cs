using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LHZ.FastJson.Enum;
using LHZ.FastJson.JsonClass;

namespace LHZ.FastJson.JsonPath
{
    /// <summary>
    /// A parsed JSONPath query (RFC 9535): a root identifier ($ or @) followed by segments.
    /// </summary>
    internal sealed class JsonPathQuery
    {
        private readonly Segment[] _segments;

        /// <summary>
        /// Whether the query starts at the current node (@) instead of the root ($).
        /// </summary>
        private readonly bool _relative;

        /// <summary>
        /// Whether the query is written as a singular query, which selects at most one node
        /// and can therefore be used in a comparison.
        /// </summary>
        public bool IsSingular { get; }

        public JsonPathQuery(bool relative, Segment[] segments, bool isSingular)
        {
            _relative = relative;
            _segments = segments;
            IsSingular = isSingular;
        }

        public static IList<IJsonObject> Select(IJsonObject node, string path)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }
            return new JsonPathParser(path).Parse().Evaluate(node, node);
        }

        public List<IJsonObject> Evaluate(IJsonObject current, IJsonObject root)
        {
            var nodes = new List<IJsonObject> { _relative ? current : root };
            foreach (var segment in _segments)
            {
                var results = new List<IJsonObject>();
                foreach (var node in nodes)
                {
                    segment.Apply(node, root, results);
                }
                nodes = results;
            }
            return nodes;
        }

        /// <summary>
        /// Append the children of an array or an object; other values have none.
        /// </summary>
        internal static void AddChildren(IJsonObject node, List<IJsonObject> children)
        {
            if (node is JsonArray array)
            {
                foreach (var item in array)
                {
                    children.Add(item ?? JsonNull.Null);
                }
            }
            else if (node is JsonContent content)
            {
                foreach (var property in content)
                {
                    children.Add(property.Value ?? JsonNull.Null);
                }
            }
        }
    }

    internal sealed class Segment
    {
        private readonly bool _descendant;
        private readonly Selector[] _selectors;

        public Segment(bool descendant, Selector[] selectors)
        {
            _descendant = descendant;
            _selectors = selectors;
        }

        public void Apply(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            if (!_descendant)
            {
                ApplySelectors(node, root, results);
                return;
            }

            //Visit the node and its descendants in pre-order. An explicit stack cannot overflow on deep trees
            var pending = new Stack<IJsonObject>();
            var children = new List<IJsonObject>();
            pending.Push(node);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                ApplySelectors(current, root, results);
                children.Clear();
                JsonPathQuery.AddChildren(current, children);
                for (int i = children.Count - 1; i >= 0; i--)
                {
                    pending.Push(children[i]);
                }
            }
        }

        private void ApplySelectors(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            foreach (var selector in _selectors)
            {
                selector.Select(node, root, results);
            }
        }
    }

    #region Selectors

    internal abstract class Selector
    {
        public abstract void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results);
    }

    internal sealed class NameSelector : Selector
    {
        private readonly JsonPropertyName _name;

        public NameSelector(string name)
        {
            _name = new JsonPropertyName(name);
        }

        public override void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            if (node is JsonContent content
                && ((IDictionary<JsonPropertyName, IJsonObject>)content.Value).TryGetValue(_name, out var value))
            {
                results.Add(value ?? JsonNull.Null);
            }
        }
    }

    internal sealed class WildcardSelector : Selector
    {
        public override void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            JsonPathQuery.AddChildren(node, results);
        }
    }

    internal sealed class IndexSelector : Selector
    {
        private readonly long _index;

        public IndexSelector(long index)
        {
            _index = index;
        }

        public override void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            if (node is JsonArray array)
            {
                long index = _index < 0 ? array.Length + _index : _index;
                if (index >= 0 && index < array.Length)
                {
                    results.Add(array[(int)index] ?? JsonNull.Null);
                }
            }
        }
    }

    internal sealed class SliceSelector : Selector
    {
        private readonly long? _start;
        private readonly long? _end;
        private readonly long _step;

        public SliceSelector(long? start, long? end, long step)
        {
            _start = start;
            _end = end;
            _step = step;
        }

        //RFC 9535 2.3.4.2.2
        public override void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            if (_step == 0 || !(node is JsonArray array))
            {
                return;
            }

            long length = array.Length;
            long start = Normalize(_start ?? (_step > 0 ? 0 : length - 1), length);
            long end = _end.HasValue ? Normalize(_end.Value, length) : (_step > 0 ? length : -1);

            if (_step > 0)
            {
                long upper = Math.Min(Math.Max(end, 0), length);
                for (long i = Math.Min(Math.Max(start, 0), length); i < upper; i += _step)
                {
                    results.Add(array[(int)i] ?? JsonNull.Null);
                }
            }
            else
            {
                long lower = Math.Min(Math.Max(end, -1), length - 1);
                for (long i = Math.Min(Math.Max(start, -1), length - 1); i > lower; i += _step)
                {
                    results.Add(array[(int)i] ?? JsonNull.Null);
                }
            }
        }

        private static long Normalize(long index, long length)
        {
            return index >= 0 ? index : length + index;
        }
    }

    internal sealed class FilterSelector : Selector
    {
        private readonly LogicalExpression _filter;

        public FilterSelector(LogicalExpression filter)
        {
            _filter = filter;
        }

        public override void Select(IJsonObject node, IJsonObject root, List<IJsonObject> results)
        {
            var children = new List<IJsonObject>();
            JsonPathQuery.AddChildren(node, children);
            foreach (var child in children)
            {
                if (_filter.Test(child, root))
                {
                    results.Add(child);
                }
            }
        }
    }

    #endregion

    #region Filter expressions

    /// <summary>
    /// An expression with a true / false result (LogicalType).
    /// </summary>
    internal abstract class LogicalExpression
    {
        public abstract bool Test(IJsonObject current, IJsonObject root);
    }

    internal sealed class OrExpression : LogicalExpression
    {
        private readonly LogicalExpression[] _operands;

        public OrExpression(LogicalExpression[] operands)
        {
            _operands = operands;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            foreach (var operand in _operands)
            {
                if (operand.Test(current, root))
                {
                    return true;
                }
            }
            return false;
        }
    }

    internal sealed class AndExpression : LogicalExpression
    {
        private readonly LogicalExpression[] _operands;

        public AndExpression(LogicalExpression[] operands)
        {
            _operands = operands;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            foreach (var operand in _operands)
            {
                if (!operand.Test(current, root))
                {
                    return false;
                }
            }
            return true;
        }
    }

    internal sealed class NotExpression : LogicalExpression
    {
        private readonly LogicalExpression _operand;

        public NotExpression(LogicalExpression operand)
        {
            _operand = operand;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            return !_operand.Test(current, root);
        }
    }

    internal sealed class ExistenceExpression : LogicalExpression
    {
        private readonly JsonPathQuery _query;

        public ExistenceExpression(JsonPathQuery query)
        {
            _query = query;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            return _query.Evaluate(current, root).Count > 0;
        }
    }

    internal enum ComparisonOperator
    {
        Equal,
        NotEqual,
        Less,
        LessOrEqual,
        Greater,
        GreaterOrEqual
    }

    internal sealed class ComparisonExpression : LogicalExpression
    {
        private readonly ValueExpression _left;
        private readonly ComparisonOperator _operator;
        private readonly ValueExpression _right;

        public ComparisonExpression(ValueExpression left, ComparisonOperator comparisonOperator, ValueExpression right)
        {
            _left = left;
            _operator = comparisonOperator;
            _right = right;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            var left = _left.Evaluate(current, root);
            var right = _right.Evaluate(current, root);
            switch (_operator)
            {
                case ComparisonOperator.Equal: return JsonPathValues.AreEqual(left, right);
                case ComparisonOperator.NotEqual: return !JsonPathValues.AreEqual(left, right);
                case ComparisonOperator.Less: return JsonPathValues.IsLess(left, right);
                case ComparisonOperator.LessOrEqual: return JsonPathValues.IsLess(left, right) || JsonPathValues.AreEqual(left, right);
                case ComparisonOperator.Greater: return JsonPathValues.IsLess(right, left);
                default: return JsonPathValues.IsLess(right, left) || JsonPathValues.AreEqual(left, right);
            }
        }
    }

    /// <summary>
    /// The functions match() (the whole string) and search() (any substring).
    /// </summary>
    internal sealed class RegexExpression : LogicalExpression
    {
        private readonly ValueExpression _input;
        private readonly ValueExpression _pattern;
        private readonly bool _wholeString;

        //A filter is evaluated for every node: reuse the last regular expression while the pattern is the same
        private string _lastPattern;
        private Regex _lastRegex;

        public RegexExpression(ValueExpression input, ValueExpression pattern, bool wholeString)
        {
            _input = input;
            _pattern = pattern;
            _wholeString = wholeString;
        }

        public override bool Test(IJsonObject current, IJsonObject root)
        {
            var input = _input.Evaluate(current, root);
            var pattern = _pattern.Evaluate(current, root);
            if (input == null || input.Type != JsonType.String || pattern == null || pattern.Type != JsonType.String)
            {
                return false;
            }

            string patternText = (string)pattern.Value;
            if (!string.Equals(patternText, _lastPattern, StringComparison.Ordinal))
            {
                _lastRegex = IRegexp.Create(patternText, _wholeString);
                _lastPattern = patternText;
            }
            return _lastRegex != null && _lastRegex.IsMatch((string)input.Value);
        }
    }

    /// <summary>
    /// An expression with a JSON value as result (ValueType). A null reference means "Nothing",
    /// which is different from a JSON null.
    /// </summary>
    internal abstract class ValueExpression
    {
        public abstract IJsonObject Evaluate(IJsonObject current, IJsonObject root);
    }

    internal sealed class LiteralExpression : ValueExpression
    {
        private readonly IJsonObject _value;

        public LiteralExpression(IJsonObject value)
        {
            _value = value;
        }

        public override IJsonObject Evaluate(IJsonObject current, IJsonObject root)
        {
            return _value;
        }
    }

    /// <summary>
    /// A singular query used as a value, and the function value().
    /// </summary>
    internal sealed class QueryValueExpression : ValueExpression
    {
        private readonly JsonPathQuery _query;

        public QueryValueExpression(JsonPathQuery query)
        {
            _query = query;
        }

        public override IJsonObject Evaluate(IJsonObject current, IJsonObject root)
        {
            var nodes = _query.Evaluate(current, root);
            return nodes.Count == 1 ? nodes[0] : null;
        }
    }

    internal sealed class CountExpression : ValueExpression
    {
        private readonly JsonPathQuery _query;

        public CountExpression(JsonPathQuery query)
        {
            _query = query;
        }

        public override IJsonObject Evaluate(IJsonObject current, IJsonObject root)
        {
            return new JsonNumber((long)_query.Evaluate(current, root).Count);
        }
    }

    internal sealed class LengthExpression : ValueExpression
    {
        private readonly ValueExpression _argument;

        public LengthExpression(ValueExpression argument)
        {
            _argument = argument;
        }

        public override IJsonObject Evaluate(IJsonObject current, IJsonObject root)
        {
            return JsonPathValues.Length(_argument.Evaluate(current, root));
        }
    }

    #endregion
}
