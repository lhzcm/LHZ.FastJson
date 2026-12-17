using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.Json.Utils;
using LHZ.FastJson.JsonClass;

namespace LHZ.FastJson.Json
{
    internal partial class JsonDirectDeserialzerExpression<T>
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
                        ((Func<JsonDirectReader, bool>)JsonDirectScalarConverters.ConvertToBoolean).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.Byte:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, byte>)JsonDirectScalarConverters.ConvertToByte).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Char:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, char>)JsonDirectScalarConverters.ConvertToChar).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int16:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, short>)JsonDirectScalarConverters.ConvertToInt16).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt16:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, ushort>)JsonDirectScalarConverters.ConvertToUInt16).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int32:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, int>)JsonDirectScalarConverters.ConvertToInt32).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt32:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, uint>)JsonDirectScalarConverters.ConvertToUInt32).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Int64:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, long>)JsonDirectScalarConverters.ConvertToInt64).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.UInt64:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, ulong>)JsonDirectScalarConverters.ConvertToUInt64).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Float:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, float>)JsonDirectScalarConverters.ConvertToFloat).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Double:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, double>)JsonDirectScalarConverters.ConvertToDouble).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.Decimal:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, decimal>)JsonDirectScalarConverters.ConvertToDecimal).Method, jsonObjectParameter),  jsonObjectParameter);
                case ObjectType.DateTime:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, DateTime>)JsonDirectScalarConverters.ConvertToDateTime).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.Guid:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, Guid>)JsonDirectScalarConverters.ConvertToGuid).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.SByte:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, sbyte>)JsonDirectScalarConverters.ConvertToSByte).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.DateTimeOffset:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, DateTimeOffset>)JsonDirectScalarConverters.ConvertToDateTimeOffset).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.TimeSpan:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call(
                        ((Func<JsonDirectReader, TimeSpan>)JsonDirectScalarConverters.ConvertToTimeSpan).Method, jsonObjectParameter), jsonObjectParameter);
                case ObjectType.String:
                    return Expression.Lambda<Func<JsonDirectReader, T>>(Expression.Call( 
                        ((Func<JsonDirectReader, string>)JsonDirectScalarConverters.ConvertToString).Method, jsonObjectParameter),  jsonObjectParameter);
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
            else if (typeof(IDictionary).IsAssignableFrom(type) || JsonTypeInspector.IsGenericDictionary(type))
                return ObjectType.Dictionary;
            else if (type.IsArray)
                return ObjectType.Array;
            else if (typeof(IList).IsAssignableFrom(type) || type == typeof(ICollection) || JsonTypeInspector.IsGenericList(type) || JsonTypeInspector.IsConcreteGenericCollection(type) || JsonTypeInspector.IsListConstructedCollection(type))
                return ObjectType.List;
            else if (type == typeof(Guid))
                return ObjectType.Guid;
            //else if (typeof(IEnumerable).IsAssignableFrom(type))
            //    return ObjectType.Enumerable;
            else
                return ObjectType.Object;

        }
    }
}
