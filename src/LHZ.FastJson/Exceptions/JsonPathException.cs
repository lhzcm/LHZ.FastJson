using System;

namespace LHZ.FastJson.Exceptions
{
    /// <summary>
    /// The exception that is thrown when a JSONPath query is not well-formed or not well-typed (RFC 9535).
    /// </summary>
    public class JsonPathException : Exception
    {
        private readonly int _position;

        /// <summary>
        /// Initializes a new instance of the <see cref="JsonPathException"/> class.
        /// </summary>
        /// <param name="position">The zero-based character position in the query where the problem was detected</param>
        /// <param name="msg">The error message</param>
        public JsonPathException(int position, string msg) : base(msg)
        {
            this._position = position;
        }

        /// <summary>
        /// The zero-based character position in the query where the problem was detected.
        /// </summary>
        public int Position { get { return _position; } }
    }
}
