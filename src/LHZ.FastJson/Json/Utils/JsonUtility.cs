using LHZ.FastJson.Enum;
using LHZ.FastJson.Json.Attributes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace LHZ.FastJson.Json.Utils
{
    internal static class JsonUtility
    {
        /// <summary>
        /// Determine if properties with the same name exist
        /// </summary>
        /// <param name="properties"></param>
        /// <param name="SameName">The duplicate name</param>
        /// <returns></returns>
        public static bool HasSameNameProperty(IEnumerable<PropertyInfo> properties, CaseStyle caseStyle, out string SameName)
        {
            HashSet<string> names = new HashSet<string>();
            foreach (PropertyInfo property in properties)
            {
                string propertyName = GetPropertyName(property, caseStyle);
                if (names.Contains(propertyName))
                {
                    SameName = propertyName;
                    return true;
                }
                names.Add(propertyName);
            }
            SameName = null;
            return false;
        }
        /// <summary>
        /// Append a string as a quoted JSON string, escaping quotes, backslashes and control characters.
        /// </summary>
        /// <param name="builder">The builder to append to</param>
        /// <param name="value">The text to quote</param>
        public static void AppendQuoted(StringBuilder builder, string value)
        {
            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }
                        break;
                }
            }
            builder.Append('"');
        }

        /// <summary>
        /// Get the JSON property name corresponding to the type property
        /// </summary>
        /// <param name="propertyInfo">The property</param>
        /// <param name="caseStyle">The naming style (ignored when JsonProperty is set)</param>
        /// <returns>JSON property name</returns>
        public static string GetPropertyName(PropertyInfo propertyInfo, CaseStyle caseStyle)
        {
            string propertyName = propertyInfo.Name;
            var jsonPropertyAttr = Attribute.GetCustomAttribute(propertyInfo, typeof(JsonPropertyAttribute)) as JsonPropertyAttribute;
            if (jsonPropertyAttr != null)
            {
                return jsonPropertyAttr.PropertyName;
            }
            return JsonConvertOptions.ConvertName(propertyName, caseStyle);
        }
    }
}
