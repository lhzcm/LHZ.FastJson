using System;
using System.Globalization;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;

namespace LHZ.FastJson.Json
{
    /// <summary>
    /// Converts one JSON value to a scalar .NET type for the compiled deserializers.
    /// These methods do not depend on the target type, so they are not part of the generic expression class.
    /// </summary>
    internal static class JsonDirectScalarConverters
    {
        /// <summary>
        /// Parse to bool type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        internal static bool ConvertToBoolean(JsonDirectReader jsonDirectReader)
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
        internal static byte ConvertToByte(JsonDirectReader jsonDirectReader)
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
        internal static char ConvertToChar(JsonDirectReader jsonDirectReader)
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
        internal static short ConvertToInt16(JsonDirectReader jsonDirectReader)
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
        internal static ushort ConvertToUInt16(JsonDirectReader jsonDirectReader)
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
        internal static int ConvertToInt32(JsonDirectReader jsonDirectReader)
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
        internal static uint ConvertToUInt32(JsonDirectReader jsonDirectReader)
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
        internal static long ConvertToInt64(JsonDirectReader jsonDirectReader)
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
        internal static ulong ConvertToUInt64(JsonDirectReader jsonDirectReader)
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
        internal static float ConvertToFloat(JsonDirectReader jsonDirectReader)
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
        internal static double ConvertToDouble(JsonDirectReader jsonDirectReader)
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
        internal static decimal ConvertToDecimal(JsonDirectReader jsonDirectReader)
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
        internal static DateTime ConvertToDateTime(JsonDirectReader jsonDirectReader)
        {
            if (jsonDirectReader.JsonType != JsonType.String)
            {
                throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(DateTime));
            }
            return jsonDirectReader.ReadDateTime();
        }

        /// <summary>
        /// Parse to GUID type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        internal static Guid ConvertToGuid(JsonDirectReader jsonDirectReader)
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
        internal static sbyte ConvertToSByte(JsonDirectReader jsonDirectReader)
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
        internal static DateTimeOffset ConvertToDateTimeOffset(JsonDirectReader jsonDirectReader)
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
        internal static TimeSpan ConvertToTimeSpan(JsonDirectReader jsonDirectReader)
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
        /// Parse to string type
        /// </summary>
        /// <param name="jsonDirectReader">JSON Direct Reader</param>
        /// <returns></returns>
        internal static string ConvertToString(JsonDirectReader jsonDirectReader)
        {
            switch(jsonDirectReader.JsonType)
            {
                case JsonType.String : return jsonDirectReader.ReadString();
                case JsonType.Null : return jsonDirectReader.ReadNull<string>();
                default: throw JsonExceptions.TypeMismatch(jsonDirectReader, JsonType.String, typeof(string));
            }
        }

    }
}
