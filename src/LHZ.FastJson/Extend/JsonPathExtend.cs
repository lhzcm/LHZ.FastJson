using System.Collections.Generic;
using LHZ.FastJson.JsonPath;

namespace LHZ.FastJson
{
    /// <summary>
    /// JSONPath extension methods for <see cref="IJsonObject"/>
    /// </summary>
    public static class JsonPathExtend
    {
        /// <summary>
        /// Select nodes with a JSONPath query (RFC 9535). '$' is the node the method is called on.
        /// </summary>
        /// <param name="node">The node the query starts from</param>
        /// <param name="path">JSONPath query, for example <c>$.store.book[?@.price&lt;10].title</c></param>
        /// <returns>The selected nodes of the tree in the order defined by RFC 9535; empty when nothing matches</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when node or path is null</exception>
        /// <exception cref="Exceptions.JsonPathException">Thrown when the query is not well-formed or not well-typed</exception>
        public static IList<IJsonObject> PathQuery(this IJsonObject node, string path)
        {
            return JsonPathQuery.Select(node, path);
        }
    }
}
