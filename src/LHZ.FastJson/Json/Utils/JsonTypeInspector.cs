using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using LHZ.FastJson.Utils;

namespace LHZ.FastJson.Json.Utils
{
    /// <summary>
    /// Questions about the shape of a type that the compiled serializers and deserializers ask while they are built:
    /// is it a dictionary, a list, a collection that is created from a sequence, and what are its key / element types.
    /// </summary>
    internal static class JsonTypeInspector
    {
        /// <summary>
        /// Whether the type is, or implements, a generic dictionary interface
        /// (IDictionary&lt;TKey,TValue&gt; or, when the target framework provides it,
        /// IReadOnlyDictionary&lt;TKey,TValue&gt;).
        /// </summary>
        internal static bool IsGenericDictionary(Type type)
        {
            //Only interfaces need the generic path: concrete dictionaries are handled by the
            //non-generic IDictionary check that runs before this one.
            if (!type.IsInterface)
            {
                return false;
            }
            Type keyType, valueType;
            return TryGetDictionaryTypes(type, out keyType, out valueType);
        }

        /// <summary>
        /// Get the key/value types of a type that is, or implements, a generic dictionary interface.
        /// The non-generic IDictionary has no generic arguments and reports false.
        /// </summary>
        internal static bool TryGetDictionaryTypes(Type type, out Type keyType, out Type valueType)
        {
            if (IsGenericDictionaryInterface(type))
            {
                var arguments = type.GetGenericArguments();
                keyType = arguments[0];
                valueType = arguments[1];
                return true;
            }
            foreach (var item in type.GetInterfaces())
            {
                if (IsGenericDictionaryInterface(item))
                {
                    var arguments = item.GetGenericArguments();
                    keyType = arguments[0];
                    valueType = arguments[1];
                    return true;
                }
            }
            keyType = null;
            valueType = null;
            return false;
        }

        private static bool IsGenericDictionaryInterface(Type type)
        {
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IDictionary<,>))
            {
                return true;
            }
#if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
            if (definition == typeof(IReadOnlyDictionary<,>))
            {
                return true;
            }
#endif
            return false;
        }

        /// <summary>
        /// Whether the type is, or implements, a generic list interface
        /// (IList&lt;T&gt;, ICollection&lt;T&gt;, IEnumerable&lt;T&gt; and, when the target
        /// framework provides them, IReadOnlyList&lt;T&gt; / IReadOnlyCollection&lt;T&gt;).
        /// </summary>
        internal static bool IsGenericList(Type type)
        {
            //Only interfaces need the default implementation: concrete collection types are created as they are
            //(List<T>, HashSet<T>, ...) or, when they have no default constructor or no Add (Queue<T>, Stack<T>,
            //ReadOnlyCollection<T>, ...), from a sequence: see TryGetListConstructedCollection.
            return type.IsInterface && IsListInterface(type);
        }

        /// <summary>
        /// Whether the type is a concrete collection that implements <c>ICollection&lt;T&gt;</c> and can be created
        /// without arguments (HashSet&lt;T&gt;, SortedSet&lt;T&gt;, LinkedList&lt;T&gt;, ...): it is filled from a JSON array.
        /// </summary>
        internal static bool IsConcreteGenericCollection(Type type)
        {
            if (type.IsInterface || type.IsAbstract || type.IsArray)
            {
                return false;
            }
            Type elementType;
            return TryGetCollectionElementType(type, out elementType) && type.GetConstructor(EmptyArray<Type>.Value) != null;
        }

        /// <summary>
        /// Whether the type is a framework collection that is created from a sequence instead of being filled with Add.
        /// </summary>
        internal static bool IsListConstructedCollection(Type type)
        {
            Type elementType;
            ConstructorInfo constructor;
            bool reverse;
            return TryGetListConstructedCollection(type, out elementType, out constructor, out reverse);
        }

        /// <summary>
        /// Collections that cannot be created empty and filled with Add (<c>ReadOnlyCollection&lt;T&gt;</c> has no default constructor,
        /// <c>Queue&lt;T&gt;</c>, <c>Stack&lt;T&gt;</c> and the concurrent collections do not implement <c>ICollection&lt;T&gt;</c>), but can be created from a sequence:
        /// the JSON array is read into a <c>List&lt;T&gt;</c> first and passed to that constructor. Only the framework types themselves are matched, not their subclasses.
        /// </summary>
        /// <param name="type">The target type</param>
        /// <param name="elementType">The element type</param>
        /// <param name="constructor">The constructor that takes the sequence</param>
        /// <param name="reverse">
        /// Whether the list must be reversed first. A stack is written from the top and its constructor pushes in order,
        /// so reading it back without reversing would turn the stack upside down.
        /// </param>
        internal static bool TryGetListConstructedCollection(Type type, out Type elementType, out ConstructorInfo constructor, out bool reverse)
        {
            elementType = null;
            constructor = null;
            reverse = false;
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            Type parameterDefinition;
            if (definition == typeof(Queue<>) || definition == typeof(ConcurrentQueue<>) || definition == typeof(ConcurrentBag<>))
            {
                parameterDefinition = typeof(IEnumerable<>);
            }
            else if (definition == typeof(Stack<>) || definition == typeof(ConcurrentStack<>))
            {
                parameterDefinition = typeof(IEnumerable<>);
                reverse = true;
            }
            else if (definition == typeof(ReadOnlyCollection<>))
            {
                parameterDefinition = typeof(IList<>);
            }
            else
            {
                return false;
            }
            elementType = type.GetGenericArguments()[0];
            constructor = type.GetConstructor(new Type[] { parameterDefinition.MakeGenericType(elementType) });
            return constructor != null;
        }

        /// <summary>
        /// Get the element type of a type that is, or implements, <c>ICollection&lt;T&gt;</c>.
        /// </summary>
        internal static bool TryGetCollectionElementType(Type type, out Type elementType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICollection<>))
            {
                elementType = type.GetGenericArguments()[0];
                return true;
            }
            foreach (var item in type.GetInterfaces())
            {
                if (item.IsGenericType && item.GetGenericTypeDefinition() == typeof(ICollection<>))
                {
                    elementType = item.GetGenericArguments()[0];
                    return true;
                }
            }
            elementType = null;
            return false;
        }

        private static bool IsListInterface(Type type)
        {
            if (!type.IsGenericType)
            {
                return false;
            }
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IList<>) || definition == typeof(ICollection<>) || definition == typeof(IEnumerable<>) || definition == typeof(ISet<>))
            {
                return true;
            }
#if NET45_OR_GREATER || NETSTANDARD2_0_OR_GREATER || NETCOREAPP2_0_OR_GREATER
            if (definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>))
            {
                return true;
            }
#endif
            return false;
        }
    }
}
