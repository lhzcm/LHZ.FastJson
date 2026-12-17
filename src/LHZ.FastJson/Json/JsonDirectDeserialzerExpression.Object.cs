using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Json.Attributes;
using LHZ.FastJson.Json.Utils;
using LHZ.FastJson.JsonClass;
using LHZ.FastJson.Utils;

namespace LHZ.FastJson.Json
{
    internal partial class JsonDirectDeserialzerExpression<T>
    {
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
