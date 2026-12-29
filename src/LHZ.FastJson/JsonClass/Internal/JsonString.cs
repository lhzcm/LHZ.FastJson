using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;

namespace LHZ.FastJson.JsonClass.Internal
{
    /// <summary>
    /// JSON string type
    /// </summary>
    internal sealed class JsonString : JsonClass.JsonString
    {
        private int _position;
        internal override int Position => _position;
        internal JsonString(StringView value, int position) : base(value)
        {
            this._position = position;
        }
        /// <summary>
        /// Convert hexadecimal character to integer
        /// </summary>
        /// <param name="value">Hexadecimal character to convert</param>
        /// <param name="result">Output integer value</param>
        /// <returns>True if conversion is successful, false otherwise</returns>
        #if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        #endif
        public static bool TryHexToInt(char value, out int result)
        {
            if (value >= '0' && value <= '9')
            {
                result = value - '0';
                return true;
            }
            if (value >= 'a' && value <= 'f')
            {
                result = value - 'a' + 10;
                return true;
            }
            if (value >= 'A' && value <= 'F')
            {
                result = value - 'A' + 10;
                return true;
            }
            result = 0;
            return false;
        }
    }
}
