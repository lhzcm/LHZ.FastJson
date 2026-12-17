using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using LHZ.FastJson;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.Json.Attributes;
using LHZ.FastJson.Json.Utils;
using LHZ.FastJson.JsonClass;
using LHZ.FastJson.Utils;

namespace LHZ.FastJson.Json
{
    internal class JsonDirectDeserialzerExpression<T>
    {
        private static readonly Dictionary<Type, ObjectType> _objectTypes = JsonObjectType.GetObjectTypes();

        //Property names are baked into the compiled expression,
        //so the delegate is cached per naming policy: indexed by (int)CaseStyle.
        private static readonly Func<JsonDirectReader, T>[] _funcDeserialize =
            new Func<JsonDirectReader, T>[JsonConvertOptions.CaseStyleCount];
        private static readonly object _funcDeserializeLock = new object();
        private static readonly Type _type = typeof(T);

        /// <summary>
        /// Get the deserialization delegate for the given naming policy.
        /// </summary>
        private static Func<JsonDirectReader, T> GetDeserializeFunc(JsonDirectReader reader)
        {
            CaseStyle caseStyle = reader.Options.CaseStyle;
            int slot = (int)caseStyle;
            var func = _funcDeserialize[slot];
            if (func != null)
            {
                return func;
            }
            lock (_funcDeserializeLock)
            {
                if (_funcDeserialize[slot] == null)
                {
                    try
                    {
                        _funcDeserialize[slot] = CreateExpression(caseStyle).Compile();
                    }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is NotSupportedException)
                    {
                        //The expression tree cannot be built for this type (for example a collection without a usable constructor)
                        throw JsonExceptions.UnsupportedType(reader, _type, e);
                    }
                }
                return _funcDeserialize[slot];
            }
        }

        public static T Deserialzer(JsonDirectReader jsonObject)
        {
            // if(jsonObject.IsReadEnd)
            //     return default(T);
            return GetDeserializeFunc(jsonObject)(jsonObject);
        }

        #region Exception expressions

        //The compiled deserializers throw through the JsonExceptions factories so that the wording stays in one place
        //and the position / JSON type are read from the reader when the error happens.
        private static MethodCallExpression CreateException(string factoryName, Expression reader, Type target)
        {
            return Expression.Call(typeof(JsonExceptions).GetMethod(factoryName), reader, Expression.Constant(target, typeof(Type)));
        }

        private static MethodCallExpression CreateTypeMismatch(Expression reader, JsonType expected, Type target)
        {
            return Expression.Call(typeof(JsonExceptions).GetMethod("TypeMismatch"), reader, Expression.Constant(expected), Expression.Constant(target, typeof(Type)));
        }

        private static MethodCallExpression CreateNodeMismatch(Expression node, Type target)
        {
            return Expression.Call(typeof(JsonExceptions).GetMethod("NodeMismatch"), node, Expression.Constant(target, typeof(Type)));
        }

        #endregion

        /// <summary>
        /// Get deserialization expression tree
        /// </summary>
        /// <param name="caseStyle">The naming style used to match property names</param>
        /// <returns></returns>
        private static Expression<Func<JsonDirectReader, T>> CreateExpression(CaseStyle caseStyle)
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");
            var curType = _type;
            ObjectType objectType = GetObjectType(curType);
            switch (objectType)
            {
                case ObjectType.Boolean:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, bool>)ConvertToBoolean).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.Byte:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, byte>)ConvertToByte).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Char:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, char>)ConvertToChar).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int16:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, short>)ConvertToInt16).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt16:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, ushort>)ConvertToUInt16).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int32:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, int>)ConvertToInt32).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt32:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, uint>)ConvertToUInt32).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int64:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, long>)ConvertToInt64).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt64:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, ulong>)ConvertToUInt64).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Float:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, float>)ConvertToFloat).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Double:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, double>)ConvertToDouble).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Decimal:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, decimal>)ConvertToDecimal).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.DateTime:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, DateTime>)ConvertToDateTime).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.Guid:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, Guid>)ConvertToGuid).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.SByte:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, sbyte>)ConvertToSByte).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.DateTimeOffset:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, DateTimeOffset>)ConvertToDateTimeOffset).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.TimeSpan:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, TimeSpan>)ConvertToTimeSpan).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.String:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call( 
                        ((Func<JsonDirectReader, string>)ConvertToString).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Enum: return ConvertToEnum();
                case ObjectType.Nullable: return ConvertToNullable();
                case ObjectType.Dictionary: return ConvertToDictionary();
                case ObjectType.Array: return ConvertToArray();
                case ObjectType.List: return ConvertToList();
                case ObjectType.Enumerable: return ConvertToList();
                //case ObjectType.Enumerable:  
                default:
                    return ConvertToObject(caseStyle);
            }
        }
        /// <summary>
        /// Get the type of the object
        /// </summary>
        /// <param name="type">Deserialization object type</param>
        /// <returns></returns>
        private static ObjectType GetObjectType(Type type)
        {
            ObjectType objType;
            if (JsonObjectType.ObjectTypes.TryGetValue(type, out objType))
            {
                return objType;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
                return ObjectType.Nullable;
            else if (type.IsEnum)
                return ObjectType.Enum;
            else if (typeof(JsonObject).IsAssignableFrom(type))
                return ObjectType.Object;
            else if (typeof(IDictionary).IsAssignableFrom(type) || IsGenericDictionary(type))
                return ObjectType.Dictionary;
            else if (type.IsArray)
                return ObjectType.Array;
            else if (typeof(IList).IsAssignableFrom(type) || type == typeof(ICollection) || IsGenericList(type) || IsConcreteGenericCollection(type) || IsListConstructedCollection(type))
                return ObjectType.List;
            else if (type == typeof(Guid))
                return ObjectType.Guid;
            //else if (typeof(IEnumerable).IsAssignableFrom(type))
            //    return ObjectType.Enumerable;
            else
                return ObjectType.Object;

        }

        /// <summary>
        /// Whether the type is, or implements, a generic dictionary interface
        /// (IDictionary&lt;TKey,TValue&gt; or, when the target framework provides it,
        /// IReadOnlyDictionary&lt;TKey,TValue&gt;).
        /// </summary>
        private static bool IsGenericDictionary(Type type)
        {
            //Only interfaces need the generic path: concrete dictionaries are handled by the
            //non-generic IDictionary check that runs before this one.
            if (!type.IsInterface)
            {
                return false;
            }
            Type keyType, valueType;
            return TryGetDictionaryTypes(type, out keyType, out valueType);
        }

        /// <summary>
        /// Get the key/value types of a type that is, or implements, a generic dictionary interface.
        /// The non-generic IDictionary has no generic arguments and reports false.
        /// </summary>
        private static bool TryGetDictionaryTypes(Type type, out Type keyType, out Type valueType)
        {
            if (IsGenericDictionaryInterface(type))
            {
                var arguments = type.GetGenericArguments();
                keyType = arguments[0];
                valueType = arguments[1];
                return true;
            }
            foreach (var item in type.GetInterfaces())
            {
                if (IsGenericDictionaryInterface(item))
                {
                    var arguments = item.GetGenericArguments();
                    keyType = arguments[0];
                    valueType = arguments[1];
                    return true;
                }
            }
            keyType = null;
            valueType = null;
            return false;
        }

        private static bool IsGenericDictionaryInterface(Type type)
        {
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IDictionary<,>))
            {
                return true;
            }
#if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
            if (definition == typeof(IReadOnlyDictionary<,>))
            {
                return true;
            }
#endif
            return false;
        }

        /// <summary>
        /// Whether the type is, or implements, a generic list interface
        /// (IList&lt;T&gt;, ICollection&lt;T&gt;, IEnumerable&lt;T&gt; and, when the target
        /// framework provides them, IReadOnlyList&lt;T&gt; / IReadOnlyCollection&lt;T&gt;).
        /// </summary>
        private static bool IsGenericList(Type type)
        {
            //Only interfaces need the default implementation: concrete collection types
            //(List<T>, HashSet<T>, Queue<T>, ...) are instantiated as they are.
            return type.IsInterface && IsListInterface(type);
        }

        /// <summary>
        /// Whether the type is a concrete collection that implements <c>ICollection&lt;T&gt;</c> and can be created
        /// without arguments (HashSet&lt;T&gt;, SortedSet&lt;T&gt;, LinkedList&lt;T&gt;, ...): it is filled from a JSON array.
        /// </summary>
        private static bool IsConcreteGenericCollection(Type type)
        {
            if (type.IsInterface || type.IsAbstract || type.IsArray)
            {
                return false;
            }
            Type elementType;
            return TryGetCollectionElementType(type, out elementType) && type.GetConstructor(EmptyArray<Type>.Value) != null;
        }

        /// <summary>
        /// Whether the type is a framework collection that is created from a sequence instead of being filled with Add.
        /// </summary>
        private static bool IsListConstructedCollection(Type type)
        {
            Type elementType;
            ConstructorInfo constructor;
            bool reverse;
            return TryGetListConstructedCollection(type, out elementType, out constructor, out reverse);
        }

        /// <summary>
        /// Collections that cannot be created empty and filled with Add (<c>ReadOnlyCollection&lt;T&gt;</c> has no default constructor,
        /// <c>Queue&lt;T&gt;</c>, <c>Stack&lt;T&gt;</c> and the concurrent collections do not implement <c>ICollection&lt;T&gt;</c>), but can be created from a sequence:
        /// the JSON array is read into a <c>List&lt;T&gt;</c> first and passed to that constructor. Only the framework types themselves are matched, not their subclasses.
        /// </summary>
        /// <param name="type">The target type</param>
        /// <param name="elementType">The element type</param>
        /// <param name="constructor">The constructor that takes the sequence</param>
        /// <param name="reverse">
        /// Whether the list must be reversed first. A stack is written from the top and its constructor pushes in order,
        /// so reading it back without reversing would turn the stack upside down.
        /// </param>
        private static bool TryGetListConstructedCollection(Type type, out Type elementType, out ConstructorInfo constructor, out bool reverse)
        {
            elementType = null;
            constructor = null;
            reverse = false;
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            Type parameterDefinition;
            if (definition == typeof(Queue<>) || definition == typeof(ConcurrentQueue<>) || definition == typeof(ConcurrentBag<>))
            {
                parameterDefinition = typeof(IEnumerable<>);
            }
            else if (definition == typeof(Stack<>) || definition == typeof(ConcurrentStack<>))
            {
                parameterDefinition = typeof(IEnumerable<>);
                reverse = true;
            }
            else if (definition == typeof(ReadOnlyCollection<>))
            {
                parameterDefinition = typeof(IList<>);
            }
            else
            {
                return false;
            }
            elementType = type.GetGenericArguments()[0];
            constructor = type.GetConstructor(new Type[] { parameterDefinition.MakeGenericType(elementType) });
            return constructor != null;
        }

        /// <summary>
        /// Get the element type of a type that is, or implements, <c>ICollection&lt;T&gt;</c>.
        /// </summary>
        private static bool TryGetCollectionElementType(Type type, out Type elementType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICollection<>))
            {
                elementType = type.GetGenericArguments()[0];
                return true;
            }
            foreach (var item in type.GetInterfaces())
            {
                if (item.IsGenericType && item.GetGenericTypeDefinition() == typeof(ICollection<>))
                {
                    elementType = item.GetGenericArguments()[0];
                    return true;
                }
            }
            elementType = null;
            return false;
        }

        private static bool IsListInterface(Type type)
        {
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IList<>) || definition == typeof(ICollection<>) || definition == typeof(IEnumerable<>) || definition == typeof(ISet<>))
            {
                return true;
            }
#if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
            if (definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>))
            {
                return true;
            }
#endif
            return false;
        }

        /// <summary>
        /// Parse to bool type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static bool ConvertToBoolean(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Boolean)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Boolean, typeof(bool));
            }
            return jsonDirectReader.ReadBoolean();
        }

        /// <summary>
        /// Parse to byte type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static byte ConvertToByte(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(Byte));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToByte(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Byte), e);
            }
        }

        /// <summary>
        /// Parse to char type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static char ConvertToChar(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(Char));
            }
            int position = jsonDirectReader.Position;
            var str = jsonDirectReader.ReadString();
            if (str.Length != 1)
            {
                throw JsonExceptions.InvalidChar(position);
            }
            return str[0];
        }

        /// <summary>
        /// Parse to int16 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static short ConvertToInt16(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(Int16));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToInt16(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Int16), e);
            }
        }
        /// <summary>
        /// Parse to uint16 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static ushort ConvertToUInt16(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(UInt16));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToUInt16(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(UInt16), e);
            }
        }

        /// <summary>
        /// Parse to int32 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static int ConvertToInt32(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(int));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToInt32(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Int32), e);
            }
        }
        /// <summary>
        /// Parse to uint32 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static uint ConvertToUInt32(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(uint));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToUInt32(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(UInt32), e);
            }
        }

        /// <summary>
        /// Parse to int64 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static long ConvertToInt64(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(long));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToInt64(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Int64), e);
            }
        }

        /// <summary>
        /// Parse to uint64 type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static ulong ConvertToUInt64(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(ulong));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToUInt64(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(UInt64), e);
            }
        }

        /// <summary>
        /// Parse to single-precision floating-point type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static float ConvertToFloat(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(float));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToSingle(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Single), e);
            }
        }
        /// <summary>
        /// Parse to double-precision floating-point type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static double ConvertToDouble(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(double));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToDouble(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Double), e);
            }
        }
        /// <summary>
        /// Parse to decimal type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static decimal ConvertToDecimal(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(decimal));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToDecimal(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(Decimal), e);
            }
        }

        /// <summary>
        /// Parse to DateTime type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static DateTime ConvertToDateTime(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(DateTime));
            }
            return jsonDirectReader.ReadDateTime();
        }

        /// <summary>
        /// Parse to enum
        /// </summary>
        /// <returns></returns>
        private static object ConvertToEnum(JsonDirectReader jsonDirectReader)
        {
            var type = _type;
            JsonType jsonType = jsonDirectReader.JsonType;
            int position = jsonDirectReader.Position;
            if (jsonType == JsonType.String)
            {
                string text = jsonDirectReader.ReadString();
                try
                {
                    EnumConverter converter = new EnumConverter(type);
                    return converter.ConvertFromString(text);
                }
                catch (Exception e) when (e is FormatException || e is ArgumentException)
                {
                    throw JsonExceptions.InvalidEnumName(position, type, text, e);
                }
            }
            else if (jsonType == JsonType.Number)
            {
                var number = jsonDirectReader.ReadNumber();
                try
                {
                    if(type.GetEnumUnderlyingType() == typeof(UInt64))
                    {
                        ulong value = number.ToUInt64(CultureInfo.InvariantCulture);
                        return System.Enum.ToObject(type, value);
                    }
                    else
                    {
                        long value = number.ToInt64(CultureInfo.InvariantCulture);
                        return System.Enum.ToObject(type, value);
                    }
                    // if (!System.Enum.IsDefined(type, value))
                    // {
                    //     throw JsonExceptions.EnumValueNotDefined(position, type, value);
                    // }
                    //return System.Enum.ToObject(type, value);
                }
                catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException)
                {
                    throw JsonExceptions.InvalidEnumNumber(position, number.ToString(), type, e);
                }
            }
            else
            {
                throw JsonExceptions.EnumTypeMismatch(jsonDirectReader, type);
            }
        }
        /// <summary>
        /// Parse to GUID type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static Guid ConvertToGuid(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(Guid));
            }
            int position = jsonDirectReader.Position;
            string text = jsonDirectReader.ReadString();
            try
            {
                return Guid.Parse(text);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidGuid(position, text, e);
            }
        }
        /// <summary>
        /// Parse to sbyte type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static sbyte ConvertToSByte(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.Number)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.Number, typeof(SByte));
            }
            int position = jsonDirectReader.Position;
            var number = jsonDirectReader.ReadNumber();
            try
            {
                return number.ToSByte(CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw JsonExceptions.InvalidNumber(position, number.ToString(), typeof(SByte), e);
            }
        }

        /// <summary>
        /// Parse to DateTimeOffset type: an ISO 8601 string. The offset is kept; a string without an offset is read with the local offset.
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static DateTimeOffset ConvertToDateTimeOffset(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(DateTimeOffset));
            }
            int position = jsonDirectReader.Position;
            string text = jsonDirectReader.ReadString();
            DateTimeOffset result;
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
            {
                return result;
            }
            throw JsonExceptions.InvalidDateTimeOffset(position, text);
        }

        /// <summary>
        /// Parse to TimeSpan type: the invariant format <c>[-][d.]hh:mm:ss[.fffffff]</c>
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static TimeSpan ConvertToTimeSpan(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(TimeSpan));
            }
            int position = jsonDirectReader.Position;
            string text = jsonDirectReader.ReadString();
            TimeSpan result;
            if (TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out result))
            {
                return result;
            }
            throw JsonExceptions.InvalidTimeSpan(position, text);
        }

        /// <summary>
        /// Parse to enum
        /// </summary>
        /// <returns>Enum</returns>
        private static Expression<Func<JsonDirectReader, T>> ConvertToEnum()
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");

            return Expression.Lambda<Func<JsonDirectReader, T>>(
                Expression.Convert(
                    Expression.Call(((Func<JsonDirectReader, object>)ConvertToEnum).Method, jsonObjectParameter),
                    _type),
                jsonObjectParameter);
        }




        /// <summary>
        /// Parse to string type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        private static string ConvertToString(JsonDirectReader jsonDirectReader)
        {
            switch(jsonDirectReader.JsonType)
            {
                case JsonType.String : return jsonDirectReader.ReadString();
                case JsonType.Null : return jsonDirectReader.ReadNull<string>();
                default: throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(string));
            }
        }

        /// <summary>
        /// Convert a JSON property name to the key type of a dictionary.
        /// </summary>
        private static object ConvertDictionaryKey(string key, Type keyType, Type dictionaryType, JsonDirectReader reader)
        {
            try
            {
                return Convert.ChangeType(key, keyType, CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException || e is InvalidCastException || e is OverflowException)
            {
                throw JsonExceptions.InvalidDictionaryKey(reader, dictionaryType, keyType, key, e);
            }
        }

        /// <summary>
        /// Add an entry to a dictionary; a duplicate key is reported as a deserialization error.
        /// </summary>
        private static void AddDictionaryEntry(IDictionary dictionary, object key, object value, Type dictionaryType, JsonDirectReader reader)
        {
            try
            {
                dictionary.Add(key, value);
            }
            catch (ArgumentException e)
            {
                throw JsonExceptions.DuplicateDictionaryKey(reader, dictionaryType, Convert.ToString(key, CultureInfo.InvariantCulture), e);
            }
        }

        /// <summary>
        /// Parse to dictionary type
        /// </summary>
        /// <returns>Deserialized dictionary expression</returns>
        private static Expression<Func<JsonDirectReader, T>> ConvertToDictionary()
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");
            var curType = _type;

            //The key/value types of the dictionary interface; the non-generic IDictionary
            //has no generic arguments, so it defaults to string keys and object values.
            Type keyType, valueType;
            if (!TryGetDictionaryTypes(curType, out keyType, out valueType))
            {
                keyType = typeof(string);
                valueType = typeof(object);
            }
            //Interfaces and abstract types cannot be instantiated: use Dictionary<TKey, TValue> instead
            var dictionaryType = curType;
            if (curType.IsInterface || curType.IsAbstract)
            {
                var defaultDictionary = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
                if (curType.IsAssignableFrom(defaultDictionary))
                {
                    dictionaryType = defaultDictionary;
                }
            }

            var result = Expression.Variable(curType, "result");
            var dictionary = Expression.Variable(dictionaryType, "dictionary");
            var enumerator = Expression.Variable(typeof(IEnumerator<KeyValuePair<JsonPropertyName, JsonDirectReader>>), "enumerator");
            var keyValue = Expression.Variable(typeof(KeyValuePair<JsonPropertyName, JsonDirectReader>), "keyValue");
            var returnLabel = Expression.Label("returnLable");
            var loopLabel = Expression.Label("loopLabel");

            List<Expression> expres = new List<Expression>();
            List<Expression> loopexpres = new List<Expression>();

            //Determine if the object can be instantiated
            if (dictionaryType.GetConstructor(EmptyArray<Type>.Value) == null)
            {
                var exception = CreateException("NoDefaultConstructor", jsonObjectParameter, curType);
                return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Throw(exception, curType), jsonObjectParameter);
            }

            //Determine if the JSON object is null
            expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
                Expression.Block(new Expression[]{Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), Expression.Return(returnLabel)})));

            //Determine if it is JsonContent; if not, throw an exception
            expres.Add(Expression.IfThen(Expression.NotEqual(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Content)),
                Expression.Throw(CreateTypeMismatch(jsonObjectParameter, JsonType.Content, curType))));

            expres.Add(Expression.Assign(dictionary, Expression.New(dictionaryType)));
            expres.Add(Expression.Assign(enumerator, Expression.Call(
                Expression.Call(jsonObjectParameter, typeof(JsonDirectReader).GetMethod("ReadContent")),
                typeof(IEnumerable<KeyValuePair<JsonPropertyName, JsonDirectReader>>).GetMethod("GetEnumerator"))));

            loopexpres.Add(Expression.IfThen(Expression.IsFalse(Expression.Call(enumerator, typeof(IEnumerator).GetMethod("MoveNext"))), Expression.Break(loopLabel)));
            loopexpres.Add(Expression.Assign(keyValue, Expression.Property(enumerator, "Current")));

            //Keys are JSON strings: convert them to the dictionary's key type when it is not string
            Expression keyExpression = Expression.Call(Expression.Property(keyValue, "Key"), "ToString", EmptyArray<Type>.Value);
            if (keyType != typeof(string))
            {
                keyExpression = Expression.Call(((Func<string, Type, Type, JsonDirectReader, object>)ConvertDictionaryKey).Method,
                    keyExpression, Expression.Constant(keyType, typeof(Type)), Expression.Constant(curType, typeof(Type)), jsonObjectParameter);
            }
            keyExpression = Expression.Convert(keyExpression, typeof(object));

            Expression valueExpression = Expression.Call(
                typeof(JsonDirectDeserialzerExpression<>).MakeGenericType(valueType).GetMethod("Deserialzer", new Type[] { typeof(JsonDirectReader) }),
                Expression.Property(keyValue, "Value"));
            loopexpres.Add(Expression.Call(((Action<IDictionary, object, object, Type, JsonDirectReader>)AddDictionaryEntry).Method,
                Expression.Convert(dictionary, typeof(IDictionary)), keyExpression, Expression.Convert(valueExpression, typeof(object)),
                Expression.Constant(curType, typeof(Type)), jsonObjectParameter));

            expres.Add(Expression.Loop(Expression.Block(loopexpres), loopLabel));
            expres.Add(Expression.Assign(result, Expression.Convert(dictionary, curType)));
            expres.Add(Expression.Label(returnLabel));
            expres.Add(result);

            return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(new ParameterExpression[] { result, dictionary, enumerator, keyValue }, expres), jsonObjectParameter);
        }

        /// <summary>
        /// Parse to array
        /// </summary>
        /// <returns>Deserialized array expression</returns>
        private static Expression<Func<JsonDirectReader, T>> ConvertToArray()
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");

            var curType = _type;
            var elementType = curType.GetElementType();

            var result = Expression.Variable(curType, "result");
            var list = Expression.Variable(typeof(List<>).MakeGenericType(elementType), "list");
            var enumerator = Expression.Variable(typeof(IEnumerator<JsonDirectReader>), "enumerator");
            var item = Expression.Variable(typeof(JsonDirectReader), "item");
            var i = Expression.Variable(typeof(int), "i");
            var returnLabel = Expression.Label("returnLable");
            var loopLabel = Expression.Label("loopLabel");

            List<Expression> expres = new List<Expression>();
            List<Expression> loopexpres = new List<Expression>();

            //Determine if the JSON object is null
            expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
                Expression.Block(new Expression[]{Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), Expression.Return(returnLabel)})));
            //Determine if the JSON object is an array type
            expres.Add(
            Expression.IfThen(Expression.NotEqual(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Array)),
                Expression.Throw(CreateTypeMismatch(jsonObjectParameter, JsonType.Array, curType))));

            //Initialize list and enumerator
            expres.Add(Expression.Assign(list, Expression.New(typeof(List<>).MakeGenericType(elementType))));
            expres.Add(Expression.Assign(enumerator, Expression.Call(
                Expression.Call(jsonObjectParameter, typeof(JsonDirectReader).GetMethod("ReadArray")),
                typeof(IEnumerable<JsonDirectReader>).GetMethod("GetEnumerator"))));

            //Loop
            loopexpres.Add(Expression.IfThen(Expression.IsFalse(Expression.Call(enumerator, typeof(IEnumerator).GetMethod("MoveNext"))), Expression.Break(loopLabel)));
            loopexpres.Add(Expression.Assign(item, Expression.Convert(Expression.Property(enumerator, "Current"), typeof(JsonDirectReader))));
            loopexpres.Add(Expression.Call(list, typeof(List<>).MakeGenericType(elementType).GetMethod("Add"),
                Expression.Call(typeof(JsonDirectDeserialzerExpression<>).MakeGenericType(elementType).GetMethod("Deserialzer", new Type[] { typeof(JsonDirectReader) }), item)));

            expres.Add(Expression.Loop(Expression.Block(loopexpres), loopLabel));

            //Convert list to array
            expres.Add(Expression.Assign(result, Expression.Call(list, typeof(List<>).MakeGenericType(elementType).GetMethod("ToArray"))));
            expres.Add(Expression.Label(returnLabel));
            expres.Add(result);
            return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(new ParameterExpression[] { list, enumerator, item, result }, expres), jsonObjectParameter);
        }
        /// <summary>
        /// Parse to list collection
        /// </summary>
        /// <returns>List collection</returns>
        private static Expression<Func<JsonDirectReader, T>> ConvertToList()
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");

            var curType = _type;
            //Get the generic type; non-generic collection types fall back to object elements
            Type collectionElementType;
            var genericType = TryGetCollectionElementType(curType, out collectionElementType)
                ? collectionElementType
                : (curType.IsGenericType ? curType.GetGenericArguments().FirstOrDefault() : null);
            var elementType = genericType ?? typeof(object);
            //Queue<T>, Stack<T>, ReadOnlyCollection<T>, ...: read into a List<T>, then create the collection from it
            Type constructedElementType;
            ConstructorInfo constructedBy;
            bool reverseBeforeConstruct;
            bool constructedFromList = TryGetListConstructedCollection(curType, out constructedElementType, out constructedBy, out reverseBeforeConstruct);
            if (constructedFromList)
            {
                elementType = constructedElementType;
            }

            var result = Expression.Variable(curType, "result");
            var enumerator = Expression.Variable(typeof(IEnumerator<JsonDirectReader>), "enumerator");
            var item = Expression.Variable(typeof(JsonDirectReader), "item");
            var returnLabel = Expression.Label("returnLable");
            var loopLabel = Expression.Label();

            List<Expression> expres = new List<Expression>();
            List<Expression> loopexpres = new List<Expression>();

            //Interfaces and abstract types cannot be instantiated: use List<T> instead
            var listType = curType;
            if (curType.IsInterface || curType.IsAbstract)
            {
                //ISet<T> is read into a HashSet<T>, the other interfaces into a List<T>
                var defaultList = curType.IsGenericType && curType.GetGenericTypeDefinition() == typeof(ISet<>)
                    ? typeof(HashSet<>).MakeGenericType(elementType)
                    : typeof(List<>).MakeGenericType(elementType);
                if (curType.IsAssignableFrom(defaultList))
                {
                    listType = defaultList;
                }
                else
                {
                    var exception = CreateException("NoCollectionImplementation", jsonObjectParameter, curType);
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Throw(exception, curType), jsonObjectParameter);
                }
            }
            if (constructedFromList)
            {
                listType = typeof(List<>).MakeGenericType(elementType);
            }
            var list = Expression.Variable(listType, "list");

            //Determine if the JSON object is null
            expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
                Expression.Block(new Expression[]{Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), Expression.Return(returnLabel)})));

            //Determine if the JSON object is an array type
            expres.Add(
            Expression.IfThen(Expression.NotEqual(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Array)),
                Expression.Throw(CreateTypeMismatch(jsonObjectParameter, JsonType.Array, curType))));
            //Initialize List and enumerator
            expres.Add(Expression.Assign(list, Expression.New(listType)));
            expres.Add(Expression.Assign(enumerator, Expression.Call(
                Expression.Call(jsonObjectParameter, typeof(JsonDirectReader).GetMethod("ReadArray")),
                typeof(IEnumerable<JsonDirectReader>).GetMethod("GetEnumerator"))));
            //Loop to assign List values
            loopexpres.Add(Expression.IfThen(Expression.IsFalse(Expression.Call(enumerator, typeof(IEnumerator).GetMethod("MoveNext"))), Expression.Break(loopLabel)));
            loopexpres.Add(Expression.Assign(item, Expression.Convert(Expression.Property(enumerator, "Current"), typeof(JsonDirectReader))));
            //Collections such as LinkedList<T> only implement Add explicitly, through ICollection<T>
            Expression addTarget = list;
            var addMethod = listType.GetMethod("Add", new Type[] { elementType });
            if (addMethod == null)
            {
                var collectionType = typeof(ICollection<>).MakeGenericType(elementType);
                addMethod = collectionType.GetMethod("Add");
                addTarget = Expression.Convert(list, collectionType);
            }
            loopexpres.Add(Expression.Call(addTarget, addMethod,
                Expression.Call(typeof(JsonDirectDeserialzerExpression<>).MakeGenericType(elementType).GetMethod("Deserialzer", new Type[] { typeof(JsonDirectReader) }), item)));
            expres.Add(Expression.Loop(Expression.Block(loopexpres), loopLabel));
            if (constructedFromList)
            {
                if (reverseBeforeConstruct)
                {
                    expres.Add(Expression.Call(list, listType.GetMethod("Reverse", EmptyArray<Type>.Value)));
                }
                expres.Add(Expression.Assign(result, Expression.New(constructedBy, list)));
            }
            else
            {
                expres.Add(Expression.Assign(result, Expression.Convert(list, curType)));
            }
            expres.Add(Expression.Label(returnLabel));
            expres.Add(result);
            return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(new ParameterExpression[] { enumerator, item, result, list }, expres), jsonObjectParameter);

        }

        /// <summary>
        /// Parse to object
        /// </summary>
        /// <returns>Object</returns>
        private static Expression<Func<JsonDirectReader, T>> ConvertToObject(CaseStyle caseStyle)
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");

            var curType = _type;

            List<Expression> expres = new List<Expression>();
            List<ParameterExpression> variables = new List<ParameterExpression>();
            List<MemberBinding> bindings = new List<MemberBinding>();
            List<Expression> loopBody = new List<Expression>();

            var result = Expression.Variable(curType, "result");
            var enumerator = Expression.Variable(typeof(IEnumerator<KeyValuePair<JsonPropertyName, JsonDirectReader>>), "enumerator");
            var kvp = Expression.Variable(typeof(KeyValuePair<JsonPropertyName, JsonDirectReader>), "kvp");
            variables.Add(result);
            variables.Add(enumerator);
            variables.Add(kvp);
            

            var returnLabel = Expression.Label(typeof(T), "returnLabel");
            var loopBreak = Expression.Label("loopBreak");

            //Determine if the JSON object is null; value types cannot be null
            if (curType.IsValueType)
            {
               expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
               Expression.Throw(CreateException("NullForValueType", jsonObjectParameter, curType))));
            }
            else
            {
                expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
                Expression.Block(new Expression[]{Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), Expression.Return(returnLabel, Expression.Default(curType))})));
            }
            //Check if the type if assignable to JsonObject
            if (curType.IsAssignableFrom(typeof(JsonObject)))
            {
                expres.Add(Expression.Return(returnLabel, Expression.Call(jsonObjectParameter, "ReadAsJsonObject", EmptyArray<Type>.Value)));
                expres.Add(Expression.Label(returnLabel, result));
                return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
            }
            else if (typeof(JsonObject).IsAssignableFrom(curType))
            {
                var jsonObj = Expression.Variable(typeof(JsonObject), "jsonObj");
                variables.Add(jsonObj);
                expres.Add(Expression.Assign(jsonObj, Expression.Call(jsonObjectParameter, "ReadAsJsonObject", EmptyArray<Type>.Value)));
                if(typeof(JsonArray).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.Array)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
                else if(typeof(JsonBoolean).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.Boolean)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
                else if(typeof(JsonContent).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.Content)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
                else if(typeof(JsonNull).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.Null)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
                else if(typeof(JsonNumber).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.Number)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
                else if(typeof(JsonString).IsAssignableFrom(curType))
                {
                    expres.Add(Expression.IfThenElse(Expression.Equal(Expression.Property(jsonObj, "Type"), Expression.Constant(JsonType.String)),
                    Expression.Return(returnLabel, Expression.Convert(jsonObj, curType)),
                    Expression.Throw(CreateNodeMismatch(jsonObj, curType))));
                    expres.Add(Expression.Label(returnLabel, result));
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
                }
            }
            //Check if the type is an interface or abstract type
            if (curType.IsInterface || curType.IsAbstract)
            {
                expres.Add(Expression.Throw(CreateException("AbstractType", jsonObjectParameter, curType)));
                expres.Add(Expression.Label(returnLabel, Expression.Default(curType)));
                return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
            }
            //Check if the type has a default constructor (value types are always constructible)
            if (!curType.IsValueType && curType.GetConstructor(EmptyArray<Type>.Value) == null)
            {
                expres.Add(Expression.Throw(CreateException("NoDefaultConstructor", jsonObjectParameter, curType)));
                expres.Add(Expression.Label(returnLabel, Expression.Default(curType)));
                return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
            }

            //Type check: must be Content
            expres.Add(Expression.IfThen(
                Expression.NotEqual(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Content)),
                Expression.Throw(CreateTypeMismatch(jsonObjectParameter, JsonType.Content, curType))));

            //Get writable instance properties and create variables for each.
            //Static properties and indexers cannot be used with MemberInit.
            var groups = curType.GetProperties()
            .Where(n => n.CanWrite)
            .Where(n => n.GetIndexParameters().Length == 0)
            .Where(n => {
                var setter = n.GetSetMethod(true);
                return setter != null && !setter.IsStatic;
            })
            //Ignore Attribute
            .Where(n => !Attribute.GetCustomAttributes(n).Any(x => x is JsonIgnoredAttribute a && (a.JsonIgnoredMethod & JsonMethods.Deserialize) == JsonMethods.Deserialize))
            //The JSON name of the property (JsonProperty attribute wins; camelCase is applied when configured)
            .Select(n => new KeyValuePair<JsonPropertyName, PropertyInfo>(new JsonPropertyName(JsonUtility.GetPropertyName(n, caseStyle)), n))
            .GroupBy(n=>n.Key.HashCode);
            var propVarMap = new Dictionary<System.Reflection.PropertyInfo, ParameterExpression>();
            List<SwitchCase> switchCases = new List<SwitchCase>();
            foreach(var item in groups)
            {
                
                Expression ifExp = null;
                foreach(var propertie in item)
                {
                    var propertyValue = Expression.Variable(propertie.Value.PropertyType, propertie.Value.Name + "propertyValue");
                    variables.Add(propertyValue);
                    propVarMap[propertie.Value] = propertyValue;
                    bindings.Add(Expression.Bind(propertie.Value, propertyValue));
                    var deserializerMethod = typeof(JsonDirectDeserialzerExpression<>).MakeGenericType(propertie.Value.PropertyType)
                    .GetMethod("Deserialzer", new Type[] { typeof(JsonDirectReader) });
                    if(ifExp == null)
                    {
                        ifExp = Expression.IfThenElse(Expression.Equal(Expression.Constant(propertie.Key), Expression.Property(kvp, "Key")),
                            Expression.Assign(propertyValue, Expression.Call(deserializerMethod, Expression.Property(kvp, "Value"))),
                            Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value));
                    }
                    else
                    {
                        ifExp = Expression.IfThenElse(Expression.Equal(Expression.Constant(propertie.Key), Expression.Property(kvp, "Key")),
                            Expression.Assign(propertyValue, Expression.Call(deserializerMethod, Expression.Property(kvp, "Value"))),
                            ifExp);
                    }
                }
                switchCases.Add(Expression.SwitchCase(ifExp,Expression.Constant(item.Key)));
            }
            loopBody.Add(Expression.Switch(typeof(void), Expression.Call(Expression.Property(kvp, "Key"), "GetHashCode", EmptyArray<Type>.Value), Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), null, switchCases.ToArray()));
            expres.Add(Expression.Assign(enumerator,
                Expression.Call(
                    Expression.Call(jsonObjectParameter, typeof(JsonDirectReader).GetMethod("ReadContent")),
                    typeof(IEnumerable<KeyValuePair<JsonPropertyName, JsonDirectReader>>).GetMethod("GetEnumerator"))));

            // Loop: while (enumerator.MoveNext()) { kvp = enumerator.Current; ... }
            loopBody.Insert(0, Expression.IfThen(
                Expression.IsFalse(Expression.Call(enumerator, typeof(IEnumerator).GetMethod("MoveNext"))),
                Expression.Break(loopBreak)));
            loopBody.Insert(1, Expression.Assign(kvp, Expression.Property(enumerator, "Current")));

            expres.Add(Expression.Loop(Expression.Block(loopBody), loopBreak));

            // result = new T { Prop1 = propVar1, ... }
            expres.Add(Expression.Assign(result, Expression.MemberInit(Expression.New(curType), bindings)));
            expres.Add(Expression.Label(returnLabel, result));

            return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(variables, expres), jsonObjectParameter);
        }

        private static Expression<Func<JsonDirectReader, T>> ConvertToNullable()
        {
            ParameterExpression jsonObjectParameter = Expression.Parameter(typeof(JsonDirectReader), "jsonDirectReader");
            var curType = _type;

            List<Expression> expres = new List<Expression>();

            var result = Expression.Variable(curType, "result");
            var returnLabel = Expression.Label("returnLable");

            //Get the generic type
            var genericType = curType.GetGenericArguments().FirstOrDefault();
            if (genericType == null)
            {
                return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Throw(CreateException("InvalidNullableType", jsonObjectParameter, curType)), jsonObjectParameter);
            }
            //Determine if the JSON object is null
            expres.Add(Expression.IfThen(Expression.Equal(Expression.Property(jsonObjectParameter, "JsonType"), Expression.Constant(JsonType.Null)),
                Expression.Block(new Expression[]{Expression.Call(jsonObjectParameter, "SkipCurrentObject", EmptyArray<Type>.Value), Expression.Return(returnLabel)})));
            expres.Add(Expression.Assign(result, Expression.New(curType.GetConstructor(new Type[] { genericType }),
                Expression.Call(typeof(JsonDirectDeserialzerExpression<>).MakeGenericType(genericType).GetMethod("Deserialzer", new Type[] { typeof(JsonDirectReader) }), jsonObjectParameter))));

            expres.Add(Expression.Label(returnLabel));
            expres.Add(result);

            return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Block(new ParameterExpression[] { result }, expres), jsonObjectParameter);
        }
    }
}
