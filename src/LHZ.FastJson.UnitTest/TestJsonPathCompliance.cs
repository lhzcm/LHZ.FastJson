using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LHZ.FastJson.Enum;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.JsonClass;
using NUnit.Framework;

namespace LHZ.FastJson.UnitTest
{
    /// <summary>
    /// RFC 9535 官方合规测试集（JsonPathCompliance/cts.json）。
    /// </summary>
    public class TestJsonPathCompliance
    {
        private static IEnumerable<TestCaseData> Cases()
        {
            string path = Path.Combine(TestContext.CurrentContext.TestDirectory, "JsonPathCompliance", "cts.json");
            var suite = JsonConvert.Deserialize(File.ReadAllText(path, Encoding.UTF8));
            int index = 0;
            foreach (var test in (JsonArray)suite["tests"])
            {
                var testCase = (JsonContent)test;
                yield return new TestCaseData(testCase).SetArgDisplayNames((index++) + " " + (string)testCase["name"].Value);
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void Compliance(JsonContent testCase)
        {
            string selector = (string)testCase["selector"].Value;
            if (testCase["invalid_selector"] != null)
            {
                var document = JsonConvert.Deserialize("{}");
                Assert.Throws<JsonPathException>(() => document.PathQuery(selector), selector);
                return;
            }

            var actual = testCase["document"].PathQuery(selector);

            //节点顺序不确定的用例用 results 列出所有合法结果
            var expected = testCase["result"] != null
                ? new[] { (JsonArray)testCase["result"] }
                : ((JsonArray)testCase["results"]).Cast<JsonArray>().ToArray();

            Assert.IsTrue(expected.Any(list => SameList(list, actual)),
                "selector: " + selector + "\nexpected: " + string.Join(" | ", expected.Select(n => n.ToString()).ToArray())
                + "\nactual: [" + string.Join(",", actual.Select(n => n.ToString()).ToArray()) + "]");
        }

        private static bool SameList(JsonArray expected, IList<IJsonObject> actual)
        {
            return expected.Length == actual.Count && expected.Zip(actual, Same).All(n => n);
        }

        private static bool Same(IJsonObject left, IJsonObject right)
        {
            if (left.Type != right.Type)
            {
                return false;
            }
            switch (left.Type)
            {
                case JsonType.Array:
                    var leftArray = (JsonArray)left;
                    var rightArray = (JsonArray)right;
                    return leftArray.Length == rightArray.Length && leftArray.Zip(rightArray, Same).All(n => n);
                case JsonType.Content:
                    var leftContent = (JsonContent)left;
                    var rightContent = (JsonContent)right;
                    return leftContent.Count() == rightContent.Count()
                        && leftContent.All(n => rightContent[n.Key] != null && Same(n.Value, rightContent[n.Key]));
                default:
                    return left.ToString() == right.ToString();
            }
        }
    }
}
