using System;
using System.Collections.Generic;
using System.Globalization;
using LHZ.FastJson.Enum;
using LHZ.FastJson.JsonClass;

namespace LHZ.FastJson.JsonPath
{
    /// <summary>
    /// Comparison and length semantics of JSON values in filter expressions (RFC 9535 2.3.5.2.2 and 2.4.4).
    /// A null reference stands for "Nothing".
    /// </summary>
    internal static class JsonPathValues
    {
        public static bool AreEqual(IJsonObject left, IJsonObject right)
        {
            if (left == null || right == null)
            {
                return left == null && right == null;
            }
            if (left.Type != right.Type)
            {
                return false;
            }
            switch (left.Type)
            {
                case JsonType.Null:
                    return true;
                case JsonType.Boolean:
                    return (bool)left.Value == (bool)right.Value;
                case JsonType.String:
                    return string.Equals((string)left.Value, (string)right.Value, StringComparison.Ordinal);
                case JsonType.Number:
                    return TryCompareNumbers(left, right, out int order) && order == 0;
                case JsonType.Array:
                    return AreEqualArrays((JsonArray)left, (JsonArray)right);
                default:
                    return AreEqualObjects((JsonContent)left, (JsonContent)right);
            }
        }

        /// <summary>
        /// Only numbers and strings have an order.
        /// </summary>
        public static bool IsLess(IJsonObject left, IJsonObject right)
        {
            if (left == null || right == null || left.Type != right.Type)
            {
                return false;
            }
            switch (left.Type)
            {
                case JsonType.String:
                    return CompareByCodePoint((string)left.Value, (string)right.Value) < 0;
                case JsonType.Number:
                    return TryCompareNumbers(left, right, out int order) && order < 0;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The function length(): Nothing for values other than strings, arrays and objects.
        /// </summary>
        public static IJsonObject Length(IJsonObject value)
        {
            if (value == null)
            {
                return null;
            }
            if (value is JsonArray array)
            {
                return new JsonNumber((long)array.Length);
            }
            if (value is JsonContent content)
            {
                return new JsonNumber((long)((IDictionary<JsonPropertyName, IJsonObject>)content.Value).Count);
            }
            if (value.Type != JsonType.String)
            {
                return null;
            }

            //Count code points: a surrogate pair is one character
            string text = (string)value.Value;
            long length = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (i > 0 && char.IsSurrogatePair(text[i - 1], text[i]))
                {
                    continue;
                }
                length++;
            }
            return new JsonNumber(length);
        }

        private static bool AreEqualArrays(JsonArray left, JsonArray right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }
            for (int i = 0; i < left.Length; i++)
            {
                if (!AreEqual(left[i] ?? JsonNull.Null, right[i] ?? JsonNull.Null))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool AreEqualObjects(JsonContent left, JsonContent right)
        {
            var leftProperties = (IDictionary<JsonPropertyName, IJsonObject>)left.Value;
            var rightProperties = (IDictionary<JsonPropertyName, IJsonObject>)right.Value;
            if (leftProperties.Count != rightProperties.Count)
            {
                return false;
            }
            foreach (var property in leftProperties)
            {
                if (!rightProperties.TryGetValue(property.Key, out var value)
                    || !AreEqual(property.Value ?? JsonNull.Null, value ?? JsonNull.Null))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Compare by Unicode scalar values. This differs from an ordinal comparison of UTF-16 code units
        /// only in that surrogates (supplementary characters) sort after U+E000-U+FFFF.
        /// </summary>
        private static int CompareByCodePoint(string left, string right)
        {
            int length = Math.Min(left.Length, right.Length);
            for (int i = 0; i < length; i++)
            {
                if (left[i] != right[i])
                {
                    return Rank(left[i]) - Rank(right[i]);
                }
            }
            return left.Length - right.Length;
        }

        private static int Rank(char value)
        {
            if (value >= 0xE000)
            {
                return value - 0x800;
            }
            return value >= 0xD800 ? value + 0x2000 : value;
        }

        /// <summary>
        /// Compare as double first. Values that are equal as double are compared again as decimal,
        /// so that integers beyond 2^53 are still distinguished while very small numbers do not become 0.
        /// </summary>
        /// <returns>false when the numbers have no order (NaN)</returns>
        private static bool TryCompareNumbers(IJsonObject left, IJsonObject right, out int order)
        {
            double leftValue = ReadNumber(left, out string leftText);
            double rightValue = ReadNumber(right, out string rightText);
            order = 0;
            if (double.IsNaN(leftValue) || double.IsNaN(rightValue))
            {
                return false;
            }

            order = leftValue.CompareTo(rightValue);
            if (order == 0
                && decimal.TryParse(leftText, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal leftExact)
                && decimal.TryParse(rightText, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal rightExact))
            {
                order = leftExact.CompareTo(rightExact);
            }
            return true;
        }

        private static double ReadNumber(IJsonObject number, out string text)
        {
            object value = number.Value;
            if (value is double doubleValue)
            {
                text = doubleValue.ToString("R", CultureInfo.InvariantCulture);
                return doubleValue;
            }

            text = ((IConvertible)value).ToString(CultureInfo.InvariantCulture);
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return parsed;
            }
            //.NET Framework fails to parse numbers outside the range of double
            return text.StartsWith("-", StringComparison.Ordinal) ? double.NegativeInfinity : double.PositiveInfinity;
        }
    }
}
