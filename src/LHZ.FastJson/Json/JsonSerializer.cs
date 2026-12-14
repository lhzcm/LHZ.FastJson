using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.Json.Attributes;
using LHZ.FastJson.Json.Utils;
using LHZ.FastJson.Utils;

namespace LHZ.FastJson.Json
{
    /// <summary>
    /// JSON serialization class
    /// </summary>
    public sealed class JsonSerializer
    {
        private StringBuilder _jsonStrBuilder = new StringBuilder(128);
        private Stack<object> _objStack = new Stack<object>();
        //Property names are baked into the compiled expressions,
        //so the delegates are cached per naming policy: indexed by (int)CaseStyle.
        private static readonly ConcurrentDictionary<Type, Action<JsonSerializer, object>>[] _serializationActions = CreateSerializationActionCaches();

        //The dictionary serializers are looked up once: the generic one is closed over the
        //dictionary's key/value types when the property expression is built.
        internal static readonly MethodInfo DictionarySerializer = typeof(JsonSerializer).GetMethod(
            "SerializeDictionary", BindingFlags.NonPublic | BindingFlags.Instance, null, new Type[] { typeof(IDictionary) }, null);

        internal static readonly MethodInfo GenericDictionarySerializer = typeof(JsonSerializer)
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
            .First(n => n.Name == "SerializeDictionary" && n.IsGenericMethod);

        /// <summary>
        /// The serializer methods that the compiled expressions call. They are looked up once, by name of the member,
        /// so that renaming a method updates the lookup and a stale name fails at compile time.
        /// </summary>
        internal static class Methods
        {
            private static MethodInfo Get(string name)
            {
                var method = typeof(JsonSerializer).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
                if (method == null)
                {
                    throw new InvalidOperationException("The serializer method " + name + " was not found.");
                }
                return method;
            }

            /// <summary>
            /// The static Serialize method of the compiled serializer of the given type.
            /// </summary>
            internal static MethodInfo SerializeOf(Type type)
            {
                return typeof(JsonSerializerExpression<>).MakeGenericType(type)
                    .GetMethod(nameof(JsonSerializerExpression<object>.Serialize), BindingFlags.Public | BindingFlags.Static);
            }

            internal static readonly MethodInfo ReferenceStackPush = Get(nameof(JsonSerializer.ReferenceStackPush));
            internal static readonly MethodInfo ReferenceStackPop = Get(nameof(JsonSerializer.ReferenceStackPop));
            internal static readonly MethodInfo SerializeBoolean = Get(nameof(JsonSerializer.SerializeBoolean));
            internal static readonly MethodInfo SerializeByte = Get(nameof(JsonSerializer.SerializeByte));
            internal static readonly MethodInfo SerializeChar = Get(nameof(JsonSerializer.SerializeChar));
            internal static readonly MethodInfo SerializeInt16 = Get(nameof(JsonSerializer.SerializeInt16));
            internal static readonly MethodInfo SerializeUInt16 = Get(nameof(JsonSerializer.SerializeUInt16));
            internal static readonly MethodInfo SerializeInt32 = Get(nameof(JsonSerializer.SerializeInt32));
            internal static readonly MethodInfo SerializeUInt32 = Get(nameof(JsonSerializer.SerializeUInt32));
            internal static readonly MethodInfo SerializeInt64 = Get(nameof(JsonSerializer.SerializeInt64));
            internal static readonly MethodInfo SerializeUInt64 = Get(nameof(JsonSerializer.SerializeUInt64));
            internal static readonly MethodInfo SerializeFloat = Get(nameof(JsonSerializer.SerializeFloat));
            internal static readonly MethodInfo SerializeDouble = Get(nameof(JsonSerializer.SerializeDouble));
            internal static readonly MethodInfo SerializeDecimal = Get(nameof(JsonSerializer.SerializeDecimal));
            internal static readonly MethodInfo SerializeDateTime = Get(nameof(JsonSerializer.SerializeDateTime));
            internal static readonly MethodInfo SerializeJsonObject = Get(nameof(JsonSerializer.SerializeJsonObject));
            internal static readonly MethodInfo SerializeEnum = Get(nameof(JsonSerializer.SerializeEnum));
            internal static readonly MethodInfo SerializeGuid = Get(nameof(JsonSerializer.SerializeGuid));
            internal static readonly MethodInfo SerializeSByte = Get(nameof(JsonSerializer.SerializeSByte));
            internal static readonly MethodInfo SerializeDateTimeOffset = Get(nameof(JsonSerializer.SerializeDateTimeOffset));
            internal static readonly MethodInfo SerializeTimeSpan = Get(nameof(JsonSerializer.SerializeTimeSpan));
            internal static readonly MethodInfo SerializeString = Get(nameof(JsonSerializer.SerializeString));
            internal static readonly MethodInfo SerializeAny = Get(nameof(JsonSerializer.SerializeAny));
            internal static readonly MethodInfo SerializeEnumerable = Get(nameof(JsonSerializer.SerializeEnumerable));
            internal static readonly MethodInfo AppendCharToStringBuilder = Get(nameof(JsonSerializer.AppendCharToStringBuilder));
            internal static readonly MethodInfo AppendStringToStringBuilder = Get(nameof(JsonSerializer.AppendStringToStringBuilder));
        }

        private static ConcurrentDictionary<Type, Action<JsonSerializer, object>>[] CreateSerializationActionCaches()
        {
            var caches = new ConcurrentDictionary<Type, Action<JsonSerializer, object>>[JsonConvertOptions.CaseStyleCount];
            for (int i = 0; i < caches.Length; i++)
            {
                caches[i] = new ConcurrentDictionary<Type, Action<JsonSerializer, object>>();
            }
            return caches;
        }
        private void ReferenceStackPush(object obj)
        {
            foreach (var item in _objStack)
            {
                if (obj == item)
                    throw JsonExceptions.CircularReference(obj.GetType());
            }
            _objStack.Push(obj);
        }
        private void ReferenceStackPop()
        {
            _objStack.Pop();
        }

        private readonly JsonConvertOptions _options;
        public JsonConvertOptions JsonConvertOptions => _options;

        //Scratch buffer for the allocation-free ISO 8601 DateTime writer (created on first use)
        private char[] _dateTimeBuffer;

        /// <summary>
        /// Initialize the serializer with an object
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        public JsonSerializer()
            : this(null)
        {
        }
        /// <summary>
        /// Initialize the serializer with an object and options
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        /// <param name="options">Serialization options (null uses the defaults)</param>
        public JsonSerializer(JsonConvertOptions options)
        {
            this._options = JsonConvertOptions.Resolve(options);
        }

        /// <summary>
        /// Serialization method
        /// </summary>
        /// <returns>JSON string</returns>
        public string Serialize<T>(T serializeObject)
        {
            if (serializeObject == null)
            {
                return "null";
            }
            Type type = typeof(T);
            Type realType = null;
            if(type.IsValueType || type.IsSealed || type == (realType = serializeObject.GetType()))
            {
                JsonSerializerExpression<T>.Serialize(this, serializeObject);
                return _jsonStrBuilder.ToString();
            }
            var del = GetSerializationAction(realType);
            del(this, serializeObject);
            return _jsonStrBuilder.ToString();
        }

        /// <summary>
        /// Get the serialization method for the given object type
        /// </summary>
        /// <param name="objType">Object type</param>
        /// <returns>Serialization delegate method</returns>
        private Action<JsonSerializer, object> GetSerializationAction(Type objType)
        {
            var cache = _serializationActions[(int)_options.CaseStyle];
            Action<JsonSerializer, object> action;
            if (cache.TryGetValue(objType, out action))
            {
                return action;
            }
            action = CreateSerializationExpression(objType).Compile();
            cache[objType] = action;
            return action;
        }
        /// <summary>
        /// Create a serialization expression
        /// </summary>
        /// <param name="objType">Object type</param>
        /// <returns>Serialization expression</returns>
        private Expression<Action<JsonSerializer, object>> CreateSerializationExpression(Type objType)
        {
            //Current object
            var serializerObjParameter = Expression.Parameter(typeof(JsonSerializer), "serializerObjParameter");
            //Serialization object parameter
            var objParameter = Expression.Parameter(typeof(object));
            //Convert to target object
            var obj = Expression.Convert(objParameter, objType);
            //Expression
            Expression exp = Expression.Call(Methods.SerializeOf(objType), serializerObjParameter, obj);
            return Expression.Lambda<Action<JsonSerializer, object>>(exp, serializerObjParameter, objParameter);
        }
        /// <summary>
        /// bool type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeBoolean(bool obj)
        {
            if ((bool)obj)
                _jsonStrBuilder.Append("true");
            else
                _jsonStrBuilder.Append("false");
        }

        /// <summary>
        /// byte type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeByte(byte obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// sbyte type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeSByte(sbyte obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// char type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeChar(char obj)
        {
            SerializeString(obj.ToString());
        }

        /// <summary>
        /// int16 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeInt16(short obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// uint16 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeUInt16(ushort obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }


        /// <summary>
        /// int32 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeInt32(int obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// uint32 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeUInt32(uint obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// int64 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeInt64(long obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// uint64 type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeUInt64(ulong obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// float type serialization
        /// </summary>
        /// <param name="obj"></param>
        private void SerializeFloat(float obj)
        {
            if(float.IsNaN(obj) || float.IsInfinity(obj))
            {
                throw JsonExceptions.ValueException(typeof(float));
            }
            _jsonStrBuilder.Append(FormatFloat(obj));
        }

#if !NET5_0_OR_GREATER
        /// <summary>
        /// Whether the runtime formats floating-point numbers as the shortest string that round-trips (.NET Core 3.0 and later).
        /// .NET Framework formats double with 15 digits and float with 7 digits, which loses the last bits, and it formats
        /// negative zero as "0". The netstandard2.0 build runs on both kinds of runtime, so this is detected once at run time.
        /// </summary>
        private static readonly bool ShortestRoundTripFormat = double.Epsilon.ToString(CultureInfo.InvariantCulture) == "5E-324";
#endif

        /// <summary>
        /// Format a double so that parsing the text gives back exactly the same value.
        /// </summary>
        internal static string FormatDouble(double value)
        {
            string text = value.ToString(CultureInfo.InvariantCulture);
#if !NET5_0_OR_GREATER
            if (ShortestRoundTripFormat)
            {
                return text;
            }
            if (value == 0)
            {
                return BitConverter.DoubleToInt64Bits(value) < 0 ? "-0" : "0";
            }
            double parsed;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && parsed == value)
            {
                return text;
            }
            //15 digits were not enough: 17 significant digits always round-trip
            return value.ToString("G17", CultureInfo.InvariantCulture);
#else
            return text;
#endif
        }

        /// <summary>
        /// Format a float so that parsing the text gives back exactly the same value.
        /// </summary>
        internal static string FormatFloat(float value)
        {
            string text = value.ToString(CultureInfo.InvariantCulture);
#if !NET5_0_OR_GREATER
            if (ShortestRoundTripFormat)
            {
                return text;
            }
            if (value == 0)
            {
                return BitConverter.DoubleToInt64Bits(value) < 0 ? "-0" : "0";
            }
            float parsed;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && parsed == value)
            {
                return text;
            }
            //7 digits were not enough: 9 significant digits always round-trip
            return value.ToString("G9", CultureInfo.InvariantCulture);
#else
            return text;
#endif
        }

        /// <summary>
        /// double type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeDouble(double obj)
        {
            if(double.IsNaN(obj) || double.IsInfinity(obj))
            {
                throw JsonExceptions.ValueException(typeof(double));
            }
            _jsonStrBuilder.Append(FormatDouble(obj));
        }
        private void SerializeDecimal(decimal obj)
        {
            _jsonStrBuilder.Append(obj.ToString(CultureInfo.InvariantCulture));
        }
        /// <summary>
        /// DateTime type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeDateTime(DateTime obj)
        {
            string format = _options.DateTimeFormat;
            if (format != null)
            {
                SerializeString(obj.ToString(format, CultureInfo.InvariantCulture));
                return;
            }
            if (_dateTimeBuffer == null)
            {
                _dateTimeBuffer = new char[DateTimeFormatter.MaxIsoLength + 2];
            }
            DateTimeFormatter.WriteIsoQuoted(_jsonStrBuilder, obj, _dateTimeBuffer);
        }
        /// <summary>
        /// DateTimeOffset type serialization: an ISO 8601 string that keeps the offset
        /// (<c>2024-01-02T03:04:05.678+08:00</c>; fractional seconds up to 7 digits, trailing zeros omitted).
        /// <see cref="JsonConvertOptions.DateTimeFormat"/> only applies to DateTime: a custom DateTime format would drop the offset.
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeDateTimeOffset(DateTimeOffset obj)
        {
            SerializeString(obj.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// TimeSpan type serialization: the invariant constant format (<c>[-][d.]hh:mm:ss[.fffffff]</c>)
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeTimeSpan(TimeSpan obj)
        {
            SerializeString(obj.ToString("c", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// JSON node serialization: the node already holds its JSON text, so it is appended as-is
        /// </summary>
        /// <param name="obj">JSON node to serialize</param>
        private void SerializeJsonObject(IJsonObject obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            obj.ToStringBuilder(_jsonStrBuilder);
        }
        /// <summary>
        /// Enum type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeEnum(System.Enum obj)
        {
            _jsonStrBuilder.Append(obj.ToString("D"));
        }
        /// <summary>
        /// Guid type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeGuid(Guid obj)
        {
            SerializeString(obj.ToString());
        }
        /// <summary>
        /// String type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeString(string obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            _jsonStrBuilder.Append('"');
            for (int i = 0; i < obj.Length; i++)
            {
                char current = obj[i];
                if (current < 0x20 || current == '"' || current == '\\')
                {
                    _jsonStrBuilder.Append(CharParaphrase(current));
                }
                else
                {
                    _jsonStrBuilder.Append(current);
                }
            }
            _jsonStrBuilder.Append('"');
        }

        private void SerializePropertyName(string name)
        {
            SerializeString(name);
            _jsonStrBuilder.Append(':');
        }

        private void SerializeAny(object obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            var type = obj.GetType();
            var action = GetSerializationAction(obj.GetType());
            action(this, obj);
        }

        /// <summary>
        /// Dictionary type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeDictionary(IDictionary obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            ReferenceStackPush(obj);
            _jsonStrBuilder.Append('{');
            int i = 0;
            foreach (DictionaryEntry item in obj)
            {
                if (i == 0)
                    SerializePropertyName(item.Key.ToString());
                else
                {
                    _jsonStrBuilder.Append(',');
                    SerializePropertyName(item.Key.ToString());
                }
                SerializeAny(item.Value);
                i++;
            }
            _jsonStrBuilder.Append('}');
            ReferenceStackPop();
        }
        /// <summary>
        /// Dictionary type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeDictionary<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            ReferenceStackPush(obj);
            _jsonStrBuilder.Append('{');
            int i = 0;
            foreach (var item in obj)
            {
                if (i == 0)
                    SerializePropertyName(item.Key.ToString());
                else
                {
                    _jsonStrBuilder.Append(',');
                    SerializePropertyName(item.Key.ToString());
                }
                SerializeAny(item.Value);
                i++;
            }
            _jsonStrBuilder.Append('}');
            ReferenceStackPop();
        }
        /// <summary>
        /// Enumerable type serialization
        /// </summary>
        /// <param name="obj">Object to serialize</param>
        private void SerializeEnumerable(IEnumerable obj)
        {
            if (obj == null)
            {
                _jsonStrBuilder.Append("null");
                return;
            }
            ReferenceStackPush(obj);
            _jsonStrBuilder.Append('[');
            int i = 0;
            foreach (var item in obj)
            {
                if (i != 0)
                    _jsonStrBuilder.Append(',');
                SerializeAny(item);
                i++;
            }
            _jsonStrBuilder.Append(']');
            ReferenceStackPop();
        }
        
        private void AppendCharToStringBuilder(char cvalue)
        {
            _jsonStrBuilder.Append(cvalue);
        }
        private void AppendStringToStringBuilder(string str)
        {
            _jsonStrBuilder.Append(str);
        }

        /// <summary>
        /// Character escaping
        /// </summary>
        /// <param name="paraphrase">Character to escape</param>
        /// <returns>Escaped string</returns>
        private static string CharParaphrase(char paraphrase)
        {
            switch (paraphrase)
            {
                case '"': return "\\\"";
                case '\\': return "\\\\";
                case '\n': return "\\n";
                case '\t': return "\\t";
                case '\b': return "\\b";
                case '\f': return "\\f";
                case '\r': return "\\r";
                default : return "\\u" + ((int)paraphrase).ToString("x4");
            }
        }
    }
}
