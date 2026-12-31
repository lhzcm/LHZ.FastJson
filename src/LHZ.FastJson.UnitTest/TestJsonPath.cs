using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.JsonClass;
using NUnit.Framework;

namespace LHZ.FastJson.UnitTest
{
    /// <summary>
    /// JSONPath（PathQuery）的 API 行为。语法与语义的全面覆盖见 <see cref="TestJsonPathCompliance"/>。
    /// </summary>
    public class TestJsonPath
    {
        private const string Store = @"{
  ""store"": {
    ""book"": [
      { ""category"": ""reference"", ""author"": ""Nigel Rees"", ""title"": ""Sayings of the Century"", ""price"": 8.95 },
      { ""category"": ""fiction"", ""author"": ""Evelyn Waugh"", ""title"": ""Sword of Honour"", ""price"": 12.99 },
      { ""category"": ""fiction"", ""author"": ""Herman Melville"", ""title"": ""Moby Dick"", ""isbn"": ""0-553-21311-3"", ""price"": 8.99 },
      { ""category"": ""fiction"", ""author"": ""J. R. R. Tolkien"", ""title"": ""The Lord of the Rings"", ""isbn"": ""0-395-19395-8"", ""price"": 22.99 }
    ],
    ""bicycle"": { ""color"": ""red"", ""price"": 399 }
  }
}";

        private static string[] Values(IEnumerable<IJsonObject> nodes)
        {
            return nodes.Select(n => n.ToString()).ToArray();
        }

        [TestCase("$.store.book[*].author", "\"Nigel Rees\",\"Evelyn Waugh\",\"Herman Melville\",\"J. R. R. Tolkien\"")]
        [TestCase("$..author", "\"Nigel Rees\",\"Evelyn Waugh\",\"Herman Melville\",\"J. R. R. Tolkien\"")]
        [TestCase("$.store..price", "8.95,12.99,8.99,22.99,399")]
        [TestCase("$..book[2].title", "\"Moby Dick\"")]
        [TestCase("$..book[-1].title", "\"The Lord of the Rings\"")]
        [TestCase("$..book[0,1].price", "8.95,12.99")]
        [TestCase("$..book[:2].price", "8.95,12.99")]
        [TestCase("$..book[::-2].price", "22.99,12.99")]
        [TestCase("$..book[?@.isbn].price", "8.99,22.99")]
        [TestCase("$..book[?@.price<10].title", "\"Sayings of the Century\",\"Moby Dick\"")]
        [TestCase("$..book[?@.price < $.store.bicycle.price && match(@.category,'fic.*')].price", "12.99,8.99,22.99")]
        [TestCase("$..book[?search(@.author, 'R+')].price", "8.95,22.99")]
        [TestCase("$..book[?length(@.title) == 9].title", "\"Moby Dick\"")]
        [TestCase("$.store[?count(@.*) == 2].color", "\"red\"")]
        [TestCase("$..book[?value(@..isbn) == '0-553-21311-3'].title", "\"Moby Dick\"")]
        public void StoreExamples(string path, string expected)
        {
            var result = JsonConvert.Deserialize(Store).PathQuery(path);

            Assert.AreEqual(expected, string.Join(",", Values(result)));
        }

        [Test]
        public void ReturnsNodesOfTheTree()
        {
            var root = JsonConvert.Deserialize(Store);

            Assert.AreSame(root, root.PathQuery("$").Single());
            Assert.AreSame(root["store"]["bicycle"], root.PathQuery("$.store.bicycle").Single());
        }

        [Test]
        public void DollarIsTheNodeTheQueryStartsFrom()
        {
            var store = JsonConvert.Deserialize(Store)["store"];

            Assert.AreEqual("\"red\"", store.PathQuery("$.bicycle.color").Single().ToString());
        }

        [Test]
        public void CanBeCalledOnTheClass()
        {
            var root = (JsonObject)JsonConvert.Deserialize(Store);

            Assert.AreEqual("399", root.PathQuery("$.store.bicycle.price").Single().ToString());
        }

        [Test]
        public void NoMatchReturnsAnEmptyList()
        {
            var root = JsonConvert.Deserialize(Store);

            Assert.IsEmpty(root.PathQuery("$.store.car"));
            Assert.IsEmpty(root.PathQuery("$.store.book[10]"));
            //索引选择器对 JSON 对象没有结果
            Assert.IsEmpty(root.PathQuery("$.store[0]"));
        }

        [Test]
        public void MatchedNullIsAJsonNull()
        {
            var result = JsonConvert.Deserialize("{\"a\":null}").PathQuery("$.a");

            Assert.AreEqual(LHZ.FastJson.Enum.JsonType.Null, result.Single().Type);
        }

        [Test]
        public void EscapedPropertyNamesAreMatched()
        {
            var root = JsonConvert.Deserialize("{\"a\\nb\":1,\"c'd\":2}");

            Assert.AreEqual(new[] { "1", "2" }, Values(root.PathQuery("$['a\\nb', 'c\\'d']")));
        }

        [Test]
        public void WorksOnManuallyBuiltTrees()
        {
            var array = new JsonArray();
            array.AddJsonObject(new JsonNumber(1.5));
            array.AddJsonObject(new JsonNumber(3L));
            array.AddJsonObject(new JsonString("x"));
            array.AddJsonObject(JsonBoolean.True);
            array.AddJsonObject(JsonNull.Null);
            var root = new JsonContent();
            root.AddJsonProperty("items", array);

            Assert.AreEqual(new[] { "3" }, Values(root.PathQuery("$.items[?@ > 2]")));
            Assert.AreEqual(new[] { "true" }, Values(root.PathQuery("$.items[?@ == true]")));
            Assert.AreEqual(new[] { "null" }, Values(root.PathQuery("$.items[?@ == null]")));
        }

        [Test]
        public void NumbersDoNotDependOnTheCurrentCulture()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                var array = new JsonArray();
                array.AddJsonObject(new JsonNumber(1.5));

                Assert.AreEqual(1, array.PathQuery("$[?@ == 1.5]").Count);
                Assert.AreEqual(1, JsonConvert.Deserialize("[1.5]").PathQuery("$[?@ < 2.25]").Count);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Test]
        public void LargeIntegersCompareExactly()
        {
            var root = JsonConvert.Deserialize("[9007199254740992,9007199254740993,18446744073709551615]");

            Assert.AreEqual(new[] { "9007199254740993" }, Values(root.PathQuery("$[?@ == 9007199254740993]")));
            Assert.AreEqual(new[] { "18446744073709551615" }, Values(root.PathQuery("$[?@ > 18446744073709551614]")));
        }

        [Test]
        public void TinyAndHugeNumbersKeepTheirOrder()
        {
            var root = JsonConvert.Deserialize("[1e-40,0,1e40]");

            Assert.AreEqual(new[] { "0" }, Values(root.PathQuery("$[?@ == 0]")));
            Assert.AreEqual(new[] { "1e40" }, Values(root.PathQuery("$[?@ > 1e39]")));
        }

        [Test]
        public void StringsAreOrderedByCodePoint()
        {
            //U+1F600 在码点上大于 U+FF21，但它的第一个 UTF-16 单元小于 U+FF21
            var root = JsonConvert.Deserialize("[\"\uFF21\",\"\\ud83d\\ude00\"]");

            Assert.AreEqual(1, root.PathQuery("$[?@ > '\uFF21']").Count);
        }

        [TestCase("a.b", "aXb", true)]
        [TestCase("a.b", "a\\nb", false)]
        [TestCase("^a$", "^a$", true)]
        [TestCase("\\\\d", "1", false)] //\d 不是 I-Regexp
        [TestCase("(?=a)a", "a", false)] //断言不是 I-Regexp
        [TestCase("a{2,1}", "aa", false)]
        [TestCase("[^a-c]{2}", "de", true)]
        public void MatchUsesIRegexp(string pattern, string input, bool expected)
        {
            var root = JsonConvert.Deserialize("[\"" + input + "\"]");

            Assert.AreEqual(expected ? 1 : 0, root.PathQuery("$[?match(@, '" + pattern + "')]").Count);
        }

        [TestCase("", 0)]
        [TestCase("store", 0)]
        [TestCase("$.store.", 8)]
        [TestCase("$.store ", 7)]
        [TestCase("$[01]", 3)]
        [TestCase("$[?@.a == @.*]", 10)]
        [TestCase("$[?length(@.a)]", 3)]
        [TestCase("$[?foo(@.a)]", 3)]
        public void InvalidPathReportsThePosition(string path, int position)
        {
            var root = JsonConvert.Deserialize(Store);

            var exception = Assert.Throws<JsonPathException>(() => root.PathQuery(path));

            Assert.AreEqual(position, exception.Position, exception.Message);
        }

        [Test]
        public void DeeplyNestedFilterIsRejected()
        {
            string path = "$[?" + new string('(', 100000) + "@" + new string(')', 100000) + "]";

            Assert.Throws<JsonPathException>(() => JsonConvert.Deserialize("[]").PathQuery(path));
        }

        [Test]
        public void DescendantSegmentHandlesVeryDeepTrees()
        {
            var root = new JsonArray();
            var current = root;
            for (int i = 0; i < 100000; i++)
            {
                var child = new JsonArray();
                current.AddJsonObject(child);
                current = child;
            }

            Assert.AreEqual(100000, root.PathQuery("$..*").Count);
        }

        [Test]
        public void NullArgumentsAreRejected()
        {
            var root = JsonConvert.Deserialize("{}");

            Assert.Throws<ArgumentNullException>(() => root.PathQuery(null));
            Assert.Throws<ArgumentNullException>(() => ((IJsonObject)null).PathQuery("$"));
        }
    }
}
