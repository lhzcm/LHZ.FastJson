# Changelog

[中文](CHANGELOG_CN.md)

This document records important changes to LHZ.FastJson.

## Unreleased

### Added

- JSONPath queries (RFC 9535): `PathQuery(path)` on `JsonObject` and `IJsonObject` selects nodes of a parsed tree, with wildcards, descendant segments, slices, filters and the functions `length`, `count`, `match`, `search` and `value`. An invalid query throws the new `JsonPathException`. See the README for the limitations of `match` / `search`.

## 3.1.0 - 2026-12-29

This release reads `Queue<T>`, `Stack<T>`, `ReadOnlyCollection<T>` and the concurrent collections, makes the untyped parser share the reader of typed deserialization, and removes `NumberType`.

### Breaking changes

- Removed the `NumberType` enum and the `JsonNumber.NumberType` property. The untyped parser used to guess `Long` or `Double` from the text of a number; a number is now kept as text and converted to the type that is asked for. Read it with `JsonNumber.Value` or its `IConvertible` methods (`ToInt64`, `ToDouble`, ...) instead.

### Features

- `Queue<T>`, `Stack<T>`, `ReadOnlyCollection<T>`, `ConcurrentQueue<T>`, `ConcurrentStack<T>` and `ConcurrentBag<T>` can be deserialized from a JSON array. They are created from a sequence, because they have no default constructor or no `Add`. A stack is written from its top and read back the same way (the first array element becomes the top), so serializing and deserializing a `Stack<T>` or `ConcurrentStack<T>` keeps the order. Subclasses of these types are still not supported.

### Improvements

- The untyped parser (`JsonReader`, `JsonConvert.Deserialize(string)`) now reads with the same reader as typed deserialization (`JsonDirectReader`), so the two share one implementation of the JSON grammar (comments, whitespace, escapes, numbers, nesting depth). About 400 lines of separate pointer-based parsing code are gone.

## 3.0.3 - 2026-12-14

This release adds `sbyte`, `DateTimeOffset`, `TimeSpan` and set collections, and fixes property names with escape sequences, non-finite numbers and enums.

### Breaking changes

- Serializing a `float` or `double` that is `NaN` or infinite now throws `JsonSerializationException`. It used to write the bare tokens `NaN` / `Infinity`, which are not valid JSON.
- A class that implements `ICollection<T>` and has a default constructor is now read from a JSON array instead of a JSON object (see the collection support below).
- `JsonSerializer.DictionarySerializer` and `JsonSerializer.GenericDictionarySerializer` are no longer public. They were undocumented and only used to build the compiled serializers.

### Features

- `sbyte` is supported: it is written as a number and read back with a range check (a value outside -128..127 is a `JsonDeserializationException`). Before, it was written as `{}` and could not be read.
- `DateTimeOffset` is written as an ISO 8601 string that keeps the offset (`"2024-01-02T03:04:05.678+08:00"`, fractional seconds up to 7 digits, trailing zeros omitted) and read back with the same offset. A string without an offset is read with the local offset. `JsonConvertOptions.DateTimeFormat` applies to `DateTime` only, because a custom format would drop the offset. Before, it was written as an object with the properties of the struct (`Ticks`, `TotalDays`, ...) and could not be read.
- `TimeSpan` is written as a string in the invariant constant format (`"01:30:00"`, `"-00:00:01"`, `"1.02:03:04.0050000"`) and read back from it, independent of the current culture. Before, it was written as an object with the properties of the struct.
- Collections that implement `ICollection<T>` and have a default constructor can be deserialized from a JSON array: `HashSet<T>` (duplicates are dropped), `SortedSet<T>`, `LinkedList<T>` and subclasses of them. The interface `ISet<T>` is read into a `HashSet<T>`. `Queue<T>`, `Stack<T>` and `ReadOnlyCollection<T>` are still not supported.

### Fixes

- Escape sequences in property names and dictionary keys (`\"`, `\\`, `\n`, `\uXXXX`) are now decoded by `JsonConvert.Deserialize<T>` and by the untyped parser (`JsonReader`). Before, `\"` made the parse fail and the other sequences were kept as literal text, so a dictionary key or a `[JsonProperty]` name with special characters could not be read back after being serialized.
- `[JsonProperty]` names and the property names of `JsonContent` are now escaped when written. Before, a name containing a quote or a backslash produced invalid JSON.
- Enums of every underlying type (`byte`, `sbyte`, `short`, `ushort`, `uint`, `long`, `ulong`) are read back, including `ulong` values above `long.MaxValue`. A number that is not a defined member is accepted, so `[Flags]` combinations and values added in a later version of the enum are no longer rejected.

## 3.0.2 - 2026-12-04

This release adds support for JSON comments and fixes floating-point round-trip issues.

### Features

- JSON comments are now supported: single-line (`// comment`) and multi-line (`/* comment */`) comments are automatically skipped during parsing. Both `JsonReader` and `JsonDirectReader` accept comments before JSON values. Unclosed multi-line comments are rejected with `JsonReadException`.

### Fixes

- On .NET Framework (the `net40`, `net45` and `net46` builds, and the `netstandard2.0` build when it runs on .NET Framework) `double` and `float` values did not always read back as exactly the same value: .NET Framework formats them with 15 and 7 significant digits, so many values lost their last bit, and `float.MaxValue` was written as `3.402823E+38`. A value is now written with 17 (`double`) or 9 (`float`) significant digits when the shorter text does not round-trip. .NET Core 3.0 and later already write the shortest round-trip text and are unchanged.
- On .NET Framework `-0.0` was written as `0` and `-0` was read back as `+0`. Negative zero is now written as `-0` and read back with its sign on every runtime.

### Tests

- Added 28 comprehensive test cases for comment parsing (12 for `JsonDirectReader`, 16 for `JsonReader`) covering single-line, multi-line, edge cases and error handling. All tests pass on .NET Framework 4.8, .NET 8.0, and .NET 10.0.
- The unit tests run on .NET 10 and .NET 8, and on .NET Framework 4.8 when run on Windows (`dotnet test -f net48`). The CI workflow runs on Linux and Windows. The library's `net40`, `net45`, `net5.0` and `netstandard2.0` builds are still only compiled, not tested, because NUnit 4 needs .NET Framework 4.6.2 or later.
- Assertions that pinned the exact text of a floating-point number now always check that the text reads back as the same value, and check the exact text only on runtimes that write the shortest round-trip form.
- Known platform difference: a date string with an offset beyond +/-14:00 (for example `+15:00`) is rejected by the strict ISO 8601 parser, but the `DateTime.TryParse` fallback accepts it on .NET Framework (it rejects it on .NET Core).

## 3.0.1 - 2026-11-30

This release reads indented JSON, makes every exception follow one model (a single hierarchy, English messages with the position, no leaked framework exceptions), and adds a large set of tests.

### Breaking changes

- Exception messages are now in English (they were Chinese) and follow a single format, a description followed by the position, for example `Unterminated string at position 4.`. Control characters in messages are escaped. Code that matches on message text must be updated.
- Serialization failures (a circular reference, or two properties that map to the same JSON property name) throw the new `JsonSerializationException` instead of a bare `System.Exception`. It derives from `Exception`, so `catch (Exception)` keeps working, and the offending type is available as `SerializedType`.
- `JsonDirectDeserializationException` now derives from `JsonDeserializationException`, which derives from `JsonReadException`. One `catch (JsonDeserializationException)` handles every "valid JSON, wrong type" error, and existing `catch` clauses keep working. `JsonDeserializationException` gained constructors that take a position, so it no longer needs a parsed node.
- Failures while converting a value are reported as `JsonDeserializationException` (thrown as `JsonDirectDeserializationException`) with the position, the JSON type and the target type, and the original exception as `InnerException`. They used to leak `OverflowException`, `FormatException`, `InvalidCastException` or `ArgumentException`: numbers that do not fit or are not valid for the target type, invalid enum names or values, invalid GUIDs, dictionary keys that cannot be converted, duplicate dictionary keys, and types that cannot be deserialized at all (for example `ReadOnlyCollection<T>`).
- `JsonContent.AddJsonProperty` throws `ArgumentException` (with the parameter name) for a duplicate property, and the untyped parser (`JsonConvert.Deserialize(string)`) reports a duplicate property name in the input as `JsonReadException` with a position. Both used to throw a bare `System.Exception`.

### Fixes

- Typed deserialization (`JsonConvert.Deserialize<T>`) now accepts whitespace after scalar values (numbers, strings, booleans, `null`, `DateTime`) before the next `,`, `}` or `]`, so indented (pretty-printed) JSON can be read. Previously only whitespace before a value was accepted, and input such as `{"a":1 ,"b":2}` or `{\n  "a": 1\n}` failed with `JsonReadException`. Missing commas (`[1 2]`) and unfinished input that ends in whitespace are still rejected.
- Input that ends in the middle of a token now always throws `JsonReadException` instead of `IndexOutOfRangeException`: a property name at the end of the input (`{"a"`), a trailing comma before a property name (`{"a":1,`), and a string cut inside an escape sequence (`"abc\` or `"\u12`).
- Dictionary keys of numeric types are converted with the invariant culture, so `{"1.5":1}` works for `Dictionary<double, T>` under cultures that use a comma as the decimal separator.
- `JsonReader` with a null or empty string throws `ArgumentNullException` with a proper parameter name and message (the message used to be passed as the parameter name).
- The error for an unexpected character after an object value said that `:` or `}` was expected; it now says `,` or `}`.
- The package description and release notes in the NuGet metadata are in English.

### Tests

- Added exception contract tests (hierarchy, position, wrapped conversion errors, English messages) and a guard test that fails when Chinese text appears in the library source.
- Added serialization, deserialization, round-trip, whitespace and truncated-input tests (every proper prefix of a valid document must be rejected with `JsonReadException`). Problems that are confirmed but not fixed yet are recorded as ignored tests in `KnownIssueTests.cs`.

## 3.0.0 - 2026-11-26

This release removes custom converters to keep the library small, and compiles a strongly typed serializer for each type.

### Breaking changes

- Removed custom converters to keep the library small and the conversion path lean. `IJsonCustomConverter`, `JsonCustomConvert<T>`, `JsonCustomConvertItem` and `JsonCustomConverterException` are gone, together with the overloads that accepted converters: `JsonConvert.Deserialize<T>(string, params IJsonCustomConverter[])`, `JsonConvert.Deserialize<T>(string, JsonConvertOptions, params IJsonCustomConverter[])` and `JsonSerializer(object, params IJsonCustomConverter[])`. The `JsonSerializer(object, JsonConvertOptions, params IJsonCustomConverter[])` constructor is now `JsonSerializer(object, JsonConvertOptions)`, and `JsonDeserializer<T>.Deserialize()` no longer takes converters. The compiled deserializers no longer pass a converter table through every nested call. To control how a value is written, map it to a supported type (for example a `string` property), or build it from `JsonContent` / `JsonArray` nodes and assign them to an `object`-typed property, which the serializer writes verbatim.
- `CaseStyle` moved from the `LHZ.FastJson` namespace to `LHZ.FastJson.Enum`, next to the other enums. Add `using LHZ.FastJson.Enum;` where `CaseStyle` is used, for example `new JsonConvertOptions { CaseStyle = CaseStyle.CamelCase }`.
- Serializing a collection (array, list or other `IEnumerable`) that contains itself now throws `System.Exception` ("循环引用"), the same exception as circular references between objects or dictionaries, instead of `InvalidOperationException`. Code that caught `InvalidOperationException` for this case must catch `Exception` instead.

### Performance

- Serialization compiles a strongly typed serializer for each type and naming style. Value-type and sealed properties call it directly, so nullable value-type properties are no longer boxed: in the benchmarks, serializing an object with three nullable properties that have values takes about 20% less time and allocates 80 B less.

## 2.1.2 - 2026-11-24

This release fixes dictionary serialization for generic interface types and makes interface-typed collections and dictionaries deserializable.

### Fixes

- Dictionary properties declared as `IDictionary<TKey,TValue>` or `IReadOnlyDictionary<TKey,TValue>` are written as JSON objects (`{"k":1}`) instead of arrays of `{"Key":"k","Value":1}` objects. Types that are, or implement, `IDictionary<,>` / `IReadOnlyDictionary<,>` are classified as dictionaries and the key/value types are resolved from that interface, so generic dictionary subclasses no longer throw `ArgumentException` while the serializer expression is built.
- Interface-typed collections and dictionaries can now be deserialized: `IDictionary<TKey,TValue>`, `IReadOnlyDictionary<TKey,TValue>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>` as well as the non-generic `IDictionary`, `IList`, `ICollection` and `IEnumerable`. They are materialized as `Dictionary<TKey, TValue>` / `List<T>` (`Dictionary<string, object>` / `List<object>` for the non-generic interfaces). Previously they threw `JsonDirectDeserializationException` ("the type is an interface or abstract type").
- Dictionary keys are converted to the declared key type during deserialization, so `Dictionary<int, string>` works instead of failing on the string key.
- `IJsonObject` nodes are written verbatim by the serializer, so `object`-typed properties and untyped collections (which deserialize to `JsonObject` nodes) serialize back to the same JSON.

## 2.1.1 - 2026-11-20

This release switches `DateTime` to the ISO 8601 round-trip format with a faster reader and writer, and applies custom serialize converters to primitive-typed properties.

### Breaking changes

- `DateTime` is now serialized in the ISO 8601 round-trip form (the same as System.Text.Json / Newtonsoft.Json) instead of `yyyy-MM-dd HH:mm:ss`. Fractional seconds (up to 7 digits, trailing zeros omitted) and the `DateTimeKind` are kept: `"2024-01-02T03:04:05.678Z"` (Utc), `"2024-01-02T03:04:05.678+08:00"` (Local), `"2024-01-02T03:04:05.678"` (Unspecified). Set `JsonConvertOptions.DateTimeFormat = "yyyy-MM-dd HH:mm:ss"` to keep the old output.

### Features

- Added `JsonConvertOptions.DateTimeFormat` to serialize `DateTime` with a custom format (invariant culture); the format is also accepted during deserialization.

### Fixes

- `DateTime` deserialization no longer depends on the current culture. ISO 8601 (`T` or space separator, optional fraction, `Z` or `±hh:mm` offset) and the legacy `yyyy-MM-dd HH:mm:ss` form are handled by a dedicated parser; other strings fall back to an invariant-culture parse. `Z` gives `Utc`, an offset gives a `Local` time, no offset gives `Unspecified`.
- Invalid date strings now throw `JsonDirectDeserializationException` with the position and the offending text.
- Custom serialize converters now apply to object properties of built-in types (numbers, `bool`, `char`, `string`, `DateTime`, `Guid`, enums, dictionaries, collections); previously these properties ignored converters. Converters that do not customize serialization keep the fast built-in path.
- Fixed enum serialization throwing `ArgumentException` when an enum was a root value, collection element, dictionary value or `object`-typed property.

### Performance

- Allocation-free `DateTime` writer and parser. On a 1000-item `List<DateTime>`: serialization ~23% faster with ~21% less memory, deserialization ~3.8x faster with ~80% less memory.

## 2.0.1 - 2026-11-17

This release adds per-call naming style (camelCase / snake_case / kebab-case) and nesting-depth options, and removes the legacy deserialization engine.

### Features

- Added the `JsonConvertOptions` class, passed per call to `JsonConvert.Serialize` / `Deserialize` / `TryDeserialize` (and to `JsonSerializer`, `JsonDeserializer<T>`, `JsonReader`). There is no global mutable configuration.
- Added the `CaseStyle` enum (`PascalCase`, `CamelCase`, `SnakeCase`, `KebabCase`) and `JsonConvertOptions.CaseStyle`: property names are converted to the selected style during serialization (e.g. `UserName` -> `userName` / `user_name` / `user-name`, `URLValue` -> `urlValue` / `url_value` / `url-value`) and names in that style are matched automatically during deserialization. The default `PascalCase` keeps declared names unchanged. Dictionary keys are not converted.
- Added `JsonConvertOptions.ConvertName(name, style)` to convert a name to a given style.
- Names configured via the `JsonProperty` attribute always take precedence over naming style conversion.
- Compiled serialization/deserialization expressions are cached per naming policy, so different options can be used concurrently without recompilation.
- Added `JsonConvertOptions.MaxDepth` (default 64) to limit the nesting depth accepted by `JsonReader` and the direct deserializer.
- Removed the legacy `IJsonObject`-based deserialization engine (`JsonDeserialzerExpression`). The default `JsonCustomConvert<T>` deserialization now goes through the direct engine.
- Known limitation: the default `JsonCustomConvert<T>` converter (no custom delegates) serializes/deserializes with default options and does not inherit the options of the enclosing call.
- Fixed the direct deserialization engine (`JsonDirectDeserialzerExpression`) ignoring the `JsonProperty` attribute; it now behaves consistently with serialization.

## 2.0.0 - 2026-08-13

This release introduces a new direct-stream deserialization engine that reads JSON strings directly without building an intermediate object tree, delivering significant performance gains and partial JSON support.

### Features

- Added direct-stream deserialization via `JsonDirectReader` and `JsonDirectDeserialzerExpression`, replacing the previous two-phase (parse-then-convert) pipeline. `JsonDeserializer<T>` now deserializes straight from the raw JSON string.
- Added support for partial JSON input during deserialization.

### Breaking Changes

- Removed the `IJsonObject` and `JsonReader` constructors from `JsonDeserializer<T>`; only the `string` constructor remains.
- Removed the `JsonCommonExtend.ToObject<T>()` extension method.
- Added `JsonDirectDeserializationException` (derived from `JsonReadException`) for direct deserialization errors, exposing `JsonType` and `TargetType`.

### Improvements

- `JsonPropertyName` hash codes are now computed eagerly in the constructor, eliminating lazy hash computation during dictionary lookups.
- The direct deserializer now handles hash collisions correctly.

## 1.9.1 - 2026-08-04

This release removes the deprecated JSON formatting system and applies multiple performance optimizations.

### Removed

- Removed deprecated `IJsonFormat` interface, `JsonFormatter` class, `DateTimeJsonFormat` class, and `JsonFormatterException` exception. Use `IJsonCustomConverter` for custom formatting instead.
- Removed deprecated `JsonSerializer` constructor and `_formater` field.
- Removed commented-out generic `IJsonCustomConverter<T>` interface code.

### Improvements

- **StringBuilder.Append(char) optimization**: Replaced `Append("[")` with `Append('[')` in `JsonArray` and `JsonContent` to avoid string allocation overhead.
- **Empty array caching**: Replaced `new Type[0]` / `new Type[] { }` with `EmptyArray<Type>.Value` in `JsonDeserialzerExpression` to eliminate repeated empty array allocations.
- **Extended AggressiveInlining**: `StringView` now applies `[MethodImpl(MethodImplOptions.AggressiveInlining)]` for `NETSTANDARD2_0_OR_GREATER` and `NETCOREAPP2_0_OR_GREATER` in addition to `NET45_OR_GREATER`.
- Simplified `SerializeDateTime` to always use standard `yyyy-MM-dd HH:mm:ss` format.
- Made `GetObjectType` method static in `JsonSerializer`.
- Removed unnecessary field initializer in `JsonCustomConverter` (`_serializeValidate = false`).
- Added `CultureInfo.CurrentCulture` to `DateTime.Parse` call in `JsonDeserialzerExpression`.

### New

- Added `Utils/EmptyArray.cs` utility class providing cached empty typed arrays.

## 1.9.0 - 2026-07-11

This release introduces a two-tier `JsonClass` architecture, zero-allocation string parsing, and comprehensive English documentation.

### Features

- Added `JsonClass.Internal` namespace with internal-only subclasses (`Internal.JsonArray`, `Internal.JsonBoolean`, `Internal.JsonContent`, `Internal.JsonNull`, `Internal.JsonNumber`, `Internal.JsonString`) that carry position metadata and support lazy escape-sequence resolution.
- `StringView` now implements `System.IConvertible`, enabling deferred number parsing — `JsonNumber` stores a `StringView` and parses only when a specific numeric conversion is requested.

### Improvements

- **Zero-allocation string parsing**: `JsonReader.ReadStringLiteral` now returns `StringView` directly instead of building a `StringBuilder`, eliminating heap allocations during JSON string parsing.
- **Faster boolean/null parsing**: `GetJsonBoolean` and `GetJsonNull` now compare characters directly via pointer arithmetic instead of creating intermediate `StringView` objects.
- **Lazy escape resolution**: Escape sequences (`\n`, `\t`, `\uXXXX`, etc.) are no longer resolved during parsing; resolution is deferred to `Internal.JsonString.Value` and only performed on first access.
- **JsonPropertyName hash caching**: Pre-computed DJB2 hash passed directly to `JsonPropertyName` constructor, avoiding duplicate hash computation during dictionary lookups.
- **NET5+ optimization**: `JsonContent.AddJsonProperty` uses `Dictionary.TryAdd` on .NET 5+ for a lock-free fast path.
- **Thread-safe expression caching**: `JsonDeserialzerExpression` now uses `Interlocked` for concurrent dictionary access, reducing race conditions during first-time deserialization.
- `StringView` moved from global namespace to `LHZ.FastJson.JsonClass` for proper scoping.

### Breaking Changes

- `JsonBoolean` and `JsonNull` constructors are now `internal`. Use `JsonBoolean.True`, `JsonBoolean.False`, or `JsonNull.Null` static properties instead.
- Removed deprecated `GetValue()` method from `JsonString`. Use `.Value` or `.ToString()` instead.
- `JsonString.ToJsonStringBuilder()` renamed to `ToStringBuilder()` to match the `IJsonObject` interface contract.

### Documentation

- All XML doc comments translated from Chinese to English across the entire library.
- Added new XML doc comments for previously undocumented members (`JsonReader` constructor, `StructConvertResult`, `StringView`, etc.).
- Enabled `GenerateDocumentationFile` in `.csproj` to produce XML documentation on build.
- Added `wiki.md` with comprehensive bilingual (Chinese/English) usage documentation.

### Tests

- Added `RegressionTests` class covering edge cases: trailing characters, malformed numbers, Unicode escapes, default `DateTime` formatting, nullable properties, null collection elements, and duplicate `[JsonProperty]` names.
- Enhanced existing test coverage in `TestJsonDeserizlizer`, `TestJsonReder`, and `TestJsonSerizlizer`.

## 1.8.5 - 2026-06-29

This release refactors the JSON parsing and JsonClass infrastructure, introducing `StringView` and `JsonPropertyName` for improved performance and code structure.

### Features

- Added `StringView` struct for optimized string view operations, reducing memory allocations during JSON parsing.
- Added `JsonPropertyName` class to standardize property name handling in JsonClass types.

### Improvements

- Refactored `JsonReader` to improve JSON parsing performance and code structure.
- Optimized all JsonClass types (`JsonArray`, `JsonBoolean`, `JsonContent`, `JsonNull`, `JsonNumber`, `JsonObject`, `JsonString`) with cleaner implementations.
- Improved `JsonDeserialzerExpression` expression tree generation logic.
- Updated `IJsonObject` interface for better extensibility.

### Tests

- Enhanced unit test coverage for the refactored components.

## 1.8.4 - 2026-06-24

This release adds serialization and deserialization support for the `Guid` type.

### Features

- Added `Guid` type to the `ObjectType` enum, enabling proper type routing for GUID values.
- Added `Guid` serialization support in `JsonSerializer`, outputting GUIDs in standard hyphenated format.
- Added `Guid` deserialization support in `JsonDeserialzerExpression` via a dedicated `ConvertToGuid` method.

### Tests

- Added round-trip serialization/deserialization test for `Guid` in `TestJsonSerizlizer`.
- Added deserialization test for `Guid` in `TestJsonDeserizlizer`.

## 1.8.3 - 2026-06-24

This release optimizes IJsonObject deserialization and internationalizes the project documentation.

### Improvements

- Optimized IJsonObject type deserialization: when the target type is assignable from `IJsonObject` (e.g., `System.Object`), the library now returns the raw `IJsonObject` object directly instead of performing unnecessary conversion, improving performance and correctness.
- Reorganized `using` statements in `JsonDeserialzerExpression.cs` to follow standard conventions (System usings first).

### Documentation

- Added English versions of README (`README.md`) and Changelog (`CHANGELOG.md`), with Chinese versions renamed to `README_CN.md` and `CHANGELOG_CN.md` respectively.
- Added language switcher links between Chinese and English documentation.

## 1.8.2 - 2026-06-22

This release focuses on Enum serialization fixes, correct type handling for IJsonObject deserialization, and adds performance benchmarks.

### Fixes

- Fixed Enum serialization by refactoring `SerializeEnum(object, Type)` to `SerializeEnum(System.Enum)`, simplifying the call and resolving potential type conversion errors.
- Fixed incorrect type assignment when deserializing to `IJsonObject` and its subclasses (such as `JsonContent`) by using `Expression.Convert` to ensure type safety.

### Improvements

- Added `[Flags]` attribute to the `JsonCustomConvertItem` enum, enabling bit flag combinations.
- Updated the `[Obsolete]` message for `JsonConvert.Serialize(object, IJsonFormat[])` to provide clearer guidance on alternatives.

### Tests

- Added a new performance benchmark project `LHZ.FastJson.Benchmark`, covering serialization, deserialization, and JsonReader performance tests.
- Added regression tests covering Enum serialization, IJsonObject deserialization, and other scenarios.

## 1.8.1 - 2026-06-10

This release focuses on JSON specification compliance, null-value stability, custom converter propagation, and thread safety.

### Fixes

- Strengthened `JsonReader` validation: added trailing character checks after parsing, and support for standard negative numbers, exponential numbers, and `\uXXXX` Unicode escape sequences.
- Rejected invalid JSON input, including leading-zero numbers, missing digits after decimal points, and trailing commas in arrays.
- Fixed a null-reference exception when serializing default `DateTime` values without a legacy formatter configured.
- Fixed serialization issues for `Nullable<T>` properties, collection elements, and dictionary values when they are `null`.
- Fixed string escaping for property names, dictionary keys, and `JsonString.ToJsonString()` to prevent generating invalid JSON.
- Fixed an issue where duplicate `JsonProperty` name detection was not working.
- Fixed an issue where `[JsonIgnored(JsonMethods.Deserialize)]` would skip subsequent properties during deserialization.
- Fixed an issue where custom converters were not propagated to inner elements of arrays, lists, dictionaries, and `Nullable<T>`.
- Switched numeric deserialization to use `InvariantCulture` to avoid being affected by system locale settings.
- Fixed an issue where custom serialization with validation enabled would invoke the custom function twice.
- Changed the serialization expression cache to a thread-safe cache, reducing race conditions during concurrent first-time serialization.

### Tests

- Added regression tests covering strict JSON reading, default `DateTime` serialization, `Nullable<T>`, collection/dictionary `null` values, duplicate property names, ignored properties, and nested custom converters.
