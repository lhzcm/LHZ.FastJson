using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq.Expressions;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;

namespace LHZ.FastJson.Json
{
    internal partial class JsonDirectDeserialzerExpression<T>
    {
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




    }
}
