using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.JsonClass.Internal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security;
using System.Text;

namespace LHZ.FastJson
{
    /// <summary>
    /// JSON string parsing class
    /// </summary>
    unsafe
    public class JsonReader : IJsonReader
    {
        private readonly string _jsonString;
        private readonly JsonConvertOptions _options;
        private JsonClass.JsonObject _jsonObject;
        private int _startPosition;
        private int _endPosition = -1;
        internal int EndPosition => _endPosition;
        /// <summary>
        /// Determine if it is a JSON string
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        /// <param name="exception">Exception information</param>
        /// <returns></returns>
        public static bool IsJsonString(string jsonString, out Exception exception)
        {
            return IsJsonString(jsonString, null, out exception);
        }

        /// <summary>
        /// Determine if it is a JSON string
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        /// <param name="options">Options (null uses the defaults)</param>
        /// <param name="exception">Exception information</param>
        /// <returns></returns>
        public static bool IsJsonString(string jsonString, JsonConvertOptions options, out Exception exception)
        {
            var jsonReader = new JsonReader(jsonString, options);
            try
            {
                jsonReader.JsonRead();
                exception = null;
                return true;
            }
            catch(Exception ex)
            {
                exception = ex;
                return false;
            }
        }

        /// <summary>
        /// Whether it is a valid JSON string
        /// </summary>
        public bool IsValidJson
        {
            get
            {
                //TODO: A separate method for validating JSON can be implemented later to improve performance
                try
                {
                    JsonRead();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Initialize JsonReader
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        public JsonReader(string jsonString)
            : this(jsonString, (JsonConvertOptions)null)
        {
        }
        /// <summary>
        /// Initialize JsonReader with options
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        /// <param name="options">Options (null uses the defaults)</param>
        public JsonReader(string jsonString, JsonConvertOptions options)
        {
            _jsonString = jsonString;
            _options = JsonConvertOptions.Resolve(options);
        }
        /// <summary>
        /// Initialize JsonReader
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        /// <param name="startPosition">start read position</param>
        public JsonReader(string jsonString, int startPosition)
            : this(jsonString, startPosition, null)
        {
        }
        /// <summary>
        /// Initialize JsonReader with options
        /// </summary>
        /// <param name="jsonString">JSON string</param>
        /// <param name="startPosition">start read position</param>
        /// <param name="options">Options (null uses the defaults)</param>
        public JsonReader(string jsonString, int startPosition, JsonConvertOptions options)
        {
            _jsonString = jsonString;
            _options = JsonConvertOptions.Resolve(options);
            if(_jsonString.Length <= startPosition)
            {
                throw new ArgumentException("startPosition must be smaller than jsonstring length!");
            }
            else if(startPosition < 0)
            {
                throw new ArgumentException("startPosition must be >= 0");
            }
            _startPosition = startPosition;
        }
        /// <summary>
        /// Parse string
        /// </summary>
        /// <returns>JSON object</returns>
        public JsonClass.JsonObject JsonRead()
        {
            if (_jsonObject != null)
            {
                return _jsonObject;
            }
            if (string.IsNullOrEmpty(_jsonString))
            {
                throw new ArgumentNullException("jsonString", "The JSON string must not be null or empty.");
            }
            var jsonDirectReader = new JsonDirectReader(_jsonString, _options, _startPosition);
            _jsonObject = GetJsonObject(jsonDirectReader);
            _endPosition = jsonDirectReader.Position;
            jsonDirectReader.SkipWhitespace();

            if(_startPosition == 0 && jsonDirectReader.Position != _jsonString.Length)
            {
                throw JsonExceptions.TrailingCharacters(jsonDirectReader.Position);
            }
            return _jsonObject;
        }

        /// <summary>
        /// Parse JSON object
        /// </summary>
        /// <returns>JSON object</returns>
        private JsonClass.JsonObject GetJsonObject(JsonDirectReader jsonDirectReader)
        {
            switch(jsonDirectReader.JsonType)
            {
                case JsonType.Content : return GetJsonContent(jsonDirectReader);
                case JsonType.String : return GetJsonString(jsonDirectReader);
                case JsonType.Number: return GetJsonNumber(jsonDirectReader);
                case JsonType.Null: return GetJsonNull(jsonDirectReader);
                case JsonType.Array: return GetJsonArray(jsonDirectReader);
                case JsonType.Boolean: return GetJsonBoolean(jsonDirectReader);
            }
            throw new JsonReadException(jsonDirectReader.Position, "can't not get json object!");
        }
        /// <summary>
        /// Parse JSON String object
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonString GetJsonString(JsonDirectReader jsonDirectReader)
        {
            int position = jsonDirectReader.Position;
            return new JsonString(new StringView(jsonDirectReader.ReadString()), position);
        }
        
        /// <summary>
        /// Check if it's a number
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        public static bool IsDigit(char value)
        {
            return value >= '0' && value <= '9';
        }
        /// <summary>
        /// Check if it's 1 to 9
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        public static bool IsOneToNine(char value)
        {
            return value >= '1' && value <= '9';
        }
        /// <summary>
        /// Parse JSON Number object
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonNumber GetJsonNumber(JsonDirectReader jsonDirectReader)
        {
            int position = jsonDirectReader.Position;
            return new JsonNumber(jsonDirectReader.ReadNumber(), position);
        }
        /// <summary>
        /// Parse JSON Boolean object
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonBoolean GetJsonBoolean(JsonDirectReader jsonDirectReader)
        {
            int position = jsonDirectReader.Position;
            bool value = jsonDirectReader.ReadBoolean();
            return new JsonBoolean(value, position);
        }
        /// <summary>
        /// Parse JSON Null
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonNull GetJsonNull(JsonDirectReader jsonDirectReader)
        {
            int position = jsonDirectReader.Position;
            jsonDirectReader.SkipCurrentObject();
            return new JsonNull(position);
        }
        /// <summary>
        /// Parse JSON Content object
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonContent GetJsonContent(JsonDirectReader jsonDirectReader)
        {
            JsonContent content = new JsonContent(jsonDirectReader.Position);
            foreach(var item in jsonDirectReader.ReadContent())
            {
                try
                {
                    content.AddJsonProperty(item.Key, GetJsonObject(item.Value));
                }
                catch (ArgumentException e)
                {
                    throw JsonExceptions.DuplicateProperty(item.Key.Name.Offset - 1, item.Key.ToString(), e);
                }
            }
            return content;
        }
        /// <summary>
        /// Parse JSON Array object
        /// </summary>
        /// <returns>JSON object</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        private JsonArray GetJsonArray(JsonDirectReader jsonDirectReader)
        {
            JsonArray jsonArray = new JsonArray(jsonDirectReader.Position);
            foreach(var item in jsonDirectReader.ReadArray())
            {
                jsonArray.AddJsonObject(GetJsonObject(jsonDirectReader));
            }
            return jsonArray;
        }
        
    }
}
