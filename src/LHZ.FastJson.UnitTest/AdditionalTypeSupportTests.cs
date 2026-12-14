using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LHZ.FastJson.Exceptions;
using LHZ.FastJson.Json.Attributes;
using NUnit.Framework;

namespace LHZ.FastJson.UnitTest
{
    public class AdditionalTypesModel
    {
        public sbyte Small { get; set; }
        public sbyte? MaybeSmall { get; set; }
    }

    public class SByteSupportTests
    {
        [TestCase(-128)]
        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(127)]
        public void RoundTripsAtTheLimits(int number)
        {
            sbyte value = (sbyte)number;
            Assert.That(JsonConvert.Serialize(value), Is.EqualTo(number.ToString(CultureInfo.InvariantCulture)));
            Assert.That(JsonConvert.Deserialize<sbyte>(number.ToString(CultureInfo.InvariantCulture)), Is.EqualTo(value));
        }

        [TestCase("128")]
        [TestCase("-129")]
        [TestCase("1.5")]
        public void OutOfRangeOrFractionalNumbersAreDeserializationErrors(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<sbyte>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void StringIsATypeMismatch()
        {
            Assert.That(() => JsonConvert.Deserialize<sbyte>("\"1\""), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void WorksInCollectionsAndNullableProperties()
        {
            var list = new List<sbyte> { -128, 0, 127 };
            Assert.That(JsonConvert.Serialize(list), Is.EqualTo("[-128,0,127]"));
            Assert.That(JsonConvert.Deserialize<List<sbyte>>("[-128,0,127]"), Is.EqualTo(list));
            Assert.That(JsonConvert.Deserialize<sbyte[]>("[-1,2]"), Is.EqualTo(new sbyte[] { -1, 2 }));

            var model = JsonConvert.Deserialize<AdditionalTypesModel>("{\"Small\":-5,\"MaybeSmall\":null}");
            Assert.That(model.Small, Is.EqualTo((sbyte)-5));
            Assert.That(model.MaybeSmall, Is.Null);
            model = JsonConvert.Deserialize<AdditionalTypesModel>("{\"MaybeSmall\":7}");
            Assert.That(model.MaybeSmall, Is.EqualTo((sbyte)7));
        }

        [Test]
        public void WorksAsDictionaryValue()
        {
            var map = new Dictionary<string, sbyte> { ["a"] = -3 };
            Assert.That(JsonConvert.Serialize(map), Is.EqualTo("{\"a\":-3}"));
            Assert.That(JsonConvert.Deserialize<Dictionary<string, sbyte>>("{\"a\":-3}")["a"], Is.EqualTo((sbyte)-3));
        }
    }
}
