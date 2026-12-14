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
        public DateTimeOffset Moment { get; set; }
        public DateTimeOffset? MaybeMoment { get; set; }
        public TimeSpan Span { get; set; }
        public TimeSpan? MaybeSpan { get; set; }
        public HashSet<string> Tags { get; set; }
        public ISet<int> Numbers { get; set; }
    }

    public class IntSetSubclass : HashSet<int>
    {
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

    public class DateTimeOffsetSupportTests
    {
        private static readonly TimeSpan Plus8 = TimeSpan.FromHours(8);

        [Test]
        public void IsWrittenAsAnIso8601StringThatKeepsTheOffset()
        {
            Assert.That(JsonConvert.Serialize(new DateTimeOffset(2024, 1, 2, 3, 4, 5, Plus8)), Is.EqualTo("\"2024-01-02T03:04:05+08:00\""));
            Assert.That(JsonConvert.Serialize(new DateTimeOffset(2024, 1, 2, 3, 4, 5, 678, Plus8)), Is.EqualTo("\"2024-01-02T03:04:05.678+08:00\""));
            Assert.That(JsonConvert.Serialize(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero)), Is.EqualTo("\"2024-01-02T03:04:05+00:00\""));
            Assert.That(JsonConvert.Serialize(new DateTimeOffset(2024, 1, 2, 3, 4, 5, new TimeSpan(-5, -30, 0))), Is.EqualTo("\"2024-01-02T03:04:05-05:30\""));
        }

        [TestCase(8, 0, 0)]
        [TestCase(0, 0, 0)]
        [TestCase(-5, -30, 0)]
        [TestCase(14, 0, 1234567)]
        [TestCase(-12, 0, 1)]
        public void RoundTripsWithTheSameOffsetAndTicks(int hours, int minutes, int extraTicks)
        {
            var value = new DateTimeOffset(2024, 2, 29, 23, 59, 58, new TimeSpan(hours, minutes, 0)).AddTicks(extraTicks);
            var back = JsonConvert.Deserialize<DateTimeOffset>(JsonConvert.Serialize(value));
            Assert.That(back, Is.EqualTo(value));
            Assert.That(back.Offset, Is.EqualTo(value.Offset));
            Assert.That(back.Ticks, Is.EqualTo(value.Ticks));
        }

        [Test]
        public void RoundTripsTheLimitsOfTheType()
        {
            var min = new DateTimeOffset(DateTime.MinValue, TimeSpan.Zero);
            var max = new DateTimeOffset(DateTime.MaxValue, TimeSpan.Zero);
            Assert.That(JsonConvert.Deserialize<DateTimeOffset>(JsonConvert.Serialize(min)), Is.EqualTo(min));
            Assert.That(JsonConvert.Deserialize<DateTimeOffset>(JsonConvert.Serialize(max)), Is.EqualTo(max));
        }

        [Test]
        public void ReadsZAndOffsetsWithAndWithoutFractions()
        {
            Assert.That(JsonConvert.Deserialize<DateTimeOffset>("\"2024-01-02T03:04:05Z\""), Is.EqualTo(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero)));
            var withFraction = JsonConvert.Deserialize<DateTimeOffset>("\"2024-01-02T03:04:05.5+08:00\"");
            Assert.That(withFraction, Is.EqualTo(new DateTimeOffset(2024, 1, 2, 3, 4, 5, 500, Plus8)));
            Assert.That(withFraction.Offset, Is.EqualTo(Plus8));
        }

        [Test]
        public void ReadingIsIndependentOfTheCurrentCulture()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
                var value = new DateTimeOffset(2024, 1, 2, 3, 4, 5, Plus8);
                Assert.That(JsonConvert.Serialize(value), Is.EqualTo("\"2024-01-02T03:04:05+08:00\""));
                Assert.That(JsonConvert.Deserialize<DateTimeOffset>("\"2024-01-02T03:04:05+08:00\""), Is.EqualTo(value));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [Test]
        public void TheDateTimeFormatOptionDoesNotDropTheOffset()
        {
            var options = new JsonConvertOptions { DateTimeFormat = "yyyy-MM-dd HH:mm:ss" };
            var value = new DateTimeOffset(2024, 1, 2, 3, 4, 5, Plus8);
            Assert.That(JsonConvert.Serialize(value, options), Is.EqualTo("\"2024-01-02T03:04:05+08:00\""));
        }

        [TestCase("\"not a date\"")]
        [TestCase("\"\"")]
        [TestCase("\"2024-13-45T00:00:00+08:00\"")]
        public void InvalidStringsAreDeserializationErrors(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<DateTimeOffset>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [TestCase("123")]
        [TestCase("true")]
        [TestCase("{}")]
        public void NonStringJsonIsATypeMismatch(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<DateTimeOffset>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void WorksInPropertiesNullablesAndCollections()
        {
            var model = new AdditionalTypesModel
            {
                Moment = new DateTimeOffset(2024, 1, 2, 3, 4, 5, Plus8),
                MaybeMoment = null
            };
            var back = JsonConvert.Deserialize<AdditionalTypesModel>(JsonConvert.Serialize(model));
            Assert.That(back.Moment, Is.EqualTo(model.Moment));
            Assert.That(back.Moment.Offset, Is.EqualTo(Plus8));
            Assert.That(back.MaybeMoment, Is.Null);

            model.MaybeMoment = new DateTimeOffset(2025, 6, 7, 8, 9, 10, TimeSpan.FromHours(-3));
            back = JsonConvert.Deserialize<AdditionalTypesModel>(JsonConvert.Serialize(model));
            Assert.That(back.MaybeMoment, Is.EqualTo(model.MaybeMoment));

            var list = new List<DateTimeOffset> { model.Moment, model.MaybeMoment.Value };
            Assert.That(JsonConvert.Deserialize<List<DateTimeOffset>>(JsonConvert.Serialize(list)), Is.EqualTo(list));
        }

        [Test]
        public void ObjectTypedValuesStillSerializeAsStrings()
        {
            object boxed = new DateTimeOffset(2024, 1, 2, 3, 4, 5, Plus8);
            Assert.That(JsonConvert.Serialize(boxed), Is.EqualTo("\"2024-01-02T03:04:05+08:00\""));
            var map = new Dictionary<string, object> { ["at"] = boxed };
            Assert.That(JsonConvert.Serialize(map), Is.EqualTo("{\"at\":\"2024-01-02T03:04:05+08:00\"}"));
        }
    }

    public class TimeSpanSupportTests
    {
        [Test]
        public void IsWrittenInTheInvariantConstantFormat()
        {
            Assert.That(JsonConvert.Serialize(TimeSpan.FromMinutes(90)), Is.EqualTo("\"01:30:00\""));
            Assert.That(JsonConvert.Serialize(TimeSpan.Zero), Is.EqualTo("\"00:00:00\""));
            Assert.That(JsonConvert.Serialize(TimeSpan.FromSeconds(-1)), Is.EqualTo("\"-00:00:01\""));
            Assert.That(JsonConvert.Serialize(new TimeSpan(1, 2, 3, 4, 5)), Is.EqualTo("\"1.02:03:04.0050000\""));
        }

        [Test]
        public void RoundTrips()
        {
            var values = new[]
            {
                TimeSpan.Zero, TimeSpan.FromMinutes(90), TimeSpan.FromSeconds(-1), new TimeSpan(1, 2, 3, 4, 5),
                new TimeSpan(1), new TimeSpan(-1), TimeSpan.FromDays(365.25), TimeSpan.MinValue, TimeSpan.MaxValue
            };
            foreach (var value in values)
            {
                Assert.That(JsonConvert.Deserialize<TimeSpan>(JsonConvert.Serialize(value)), Is.EqualTo(value), value.ToString());
            }
        }

        [Test]
        public void ReadingAndWritingAreIndependentOfTheCurrentCulture()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var value = new TimeSpan(0, 1, 2, 3, 400);
                Assert.That(JsonConvert.Serialize(value), Is.EqualTo("\"01:02:03.4000000\""));
                Assert.That(JsonConvert.Deserialize<TimeSpan>("\"01:02:03.4000000\""), Is.EqualTo(value));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [TestCase("\"abc\"")]
        [TestCase("\"\"")]
        [TestCase("\"25:61:61\"")]
        public void InvalidStringsAreDeserializationErrors(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<TimeSpan>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [TestCase("90")]
        [TestCase("null")]
        [TestCase("[]")]
        public void NonStringJsonIsAnError(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<TimeSpan>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void WorksInPropertiesNullablesAndCollections()
        {
            var model = new AdditionalTypesModel { Span = TimeSpan.FromHours(26), MaybeSpan = null };
            var back = JsonConvert.Deserialize<AdditionalTypesModel>(JsonConvert.Serialize(model));
            Assert.That(back.Span, Is.EqualTo(TimeSpan.FromHours(26)));
            Assert.That(back.MaybeSpan, Is.Null);

            model.MaybeSpan = TimeSpan.FromMilliseconds(1500);
            back = JsonConvert.Deserialize<AdditionalTypesModel>(JsonConvert.Serialize(model));
            Assert.That(back.MaybeSpan, Is.EqualTo(TimeSpan.FromMilliseconds(1500)));

            var map = new Dictionary<string, TimeSpan> { ["a"] = TimeSpan.FromSeconds(5) };
            Assert.That(JsonConvert.Deserialize<Dictionary<string, TimeSpan>>(JsonConvert.Serialize(map))["a"], Is.EqualTo(TimeSpan.FromSeconds(5)));
        }
    }

    public class SetCollectionSupportTests
    {
        [Test]
        public void HashSetRoundTripsAndRemovesDuplicates()
        {
            var set = new HashSet<string> { "a", "b" };
            var back = JsonConvert.Deserialize<HashSet<string>>(JsonConvert.Serialize(set));
            Assert.That(back, Is.EquivalentTo(set));
            Assert.That(JsonConvert.Deserialize<HashSet<int>>("[1,2,2,3,1]"), Is.EquivalentTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void EmptyAndNullSets()
        {
            Assert.That(JsonConvert.Deserialize<HashSet<int>>("[]"), Is.Empty);
            Assert.That(JsonConvert.Deserialize<HashSet<int>>("null"), Is.Null);
        }

        [Test]
        public void SetsInsideObjectsKeepTheirTypes()
        {
            var model = JsonConvert.Deserialize<AdditionalTypesModel>("{\"Tags\":[\"x\",\"y\",\"x\"],\"Numbers\":[3,4,3]}");
            Assert.That(model.Tags, Is.EquivalentTo(new[] { "x", "y" }));
            Assert.That(model.Tags, Is.TypeOf<HashSet<string>>());
            Assert.That(model.Numbers, Is.EquivalentTo(new[] { 3, 4 }));
            Assert.That(model.Numbers, Is.TypeOf<HashSet<int>>());

            model = JsonConvert.Deserialize<AdditionalTypesModel>("{\"Tags\":null,\"Numbers\":null}");
            Assert.That(model.Tags, Is.Null);
            Assert.That(model.Numbers, Is.Null);
        }

        [Test]
        public void SetsOfStructuredAndNestedElements()
        {
            var back = JsonConvert.Deserialize<HashSet<DateTimeOffset>>("[\"2024-01-02T03:04:05+08:00\",\"2024-01-02T03:04:05+08:00\"]");
            Assert.That(back.Count, Is.EqualTo(1));

            var nested = JsonConvert.Deserialize<List<HashSet<int>>>("[[1,1],[2]]");
            Assert.That(nested.Select(n => n.Count), Is.EqualTo(new[] { 1, 1 }));

            var map = JsonConvert.Deserialize<Dictionary<string, HashSet<int>>>("{\"a\":[1,2,2]}");
            Assert.That(map["a"], Is.EquivalentTo(new[] { 1, 2 }));
        }

        [Test]
        public void SortedSetKeepsItsOrderAndLinkedListKeepsDuplicates()
        {
            Assert.That(JsonConvert.Deserialize<SortedSet<int>>("[3,1,2,1]"), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(JsonConvert.Deserialize<LinkedList<int>>("[3,1,3]"), Is.EqualTo(new[] { 3, 1, 3 }));
        }

        [Test]
        public void SubclassOfAGenericSetUsesTheElementTypeOfTheBaseCollection()
        {
            var set = JsonConvert.Deserialize<IntSetSubclass>("[1,2,2]");
            Assert.That(set, Is.EquivalentTo(new[] { 1, 2 }));
        }

        [TestCase("{}")]
        [TestCase("1")]
        [TestCase("\"a\"")]
        public void NonArrayJsonIsATypeMismatch(string json)
        {
            Assert.That(() => JsonConvert.Deserialize<HashSet<int>>(json), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void ElementErrorsAreReportedAsDeserializationErrors()
        {
            Assert.That(() => JsonConvert.Deserialize<HashSet<int>>("[1,\"x\"]"), Throws.InstanceOf<JsonDeserializationException>());
        }

        [Test]
        public void ExistingCollectionTypesAreUnchanged()
        {
            Assert.That(JsonConvert.Deserialize<List<int>>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(JsonConvert.Deserialize<int[]>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(JsonConvert.Deserialize<IList<int>>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(JsonConvert.Deserialize<ICollection<int>>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(JsonConvert.Deserialize<IEnumerable<int>>("[1,2]"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(JsonConvert.Deserialize<Dictionary<string, int>>("{\"a\":1}")["a"], Is.EqualTo(1));
        }
    }
}
