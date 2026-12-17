using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.Json.Utils;
using LHZ.FastJson.JsonClass;
using LHZ.FastJson.Utils;

namespace LHZ.FastJson.Json
{
    internal partial class JsonDirectDeserialzerExpression<T>
    {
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
            if (!JsonTypeInspector.TryGetDictionaryTypes(curType, out keyType, out valueType))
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
            var genericType = JsonTypeInspector.TryGetCollectionElementType(curType, out collectionElementType)
                ? collectionElementType
                : (curType.IsGenericType ? curType.GetGenericArguments().FirstOrDefault() : null);
            var elementType = genericType ?? typeof(object);
            //Queue<T>, Stack<T>, ReadOnlyCollection<T>, ...: read into a List<T>, then create the collection from it
            Type constructedElementType;
            ConstructorInfo constructedBy;
            bool reverseBeforeConstruct;
            bool constructedFromList = JsonTypeInspector.TryGetListConstructedCollection(curType, out constructedElementType, out constructedBy, out reverseBeforeConstruct);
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

    }
}
