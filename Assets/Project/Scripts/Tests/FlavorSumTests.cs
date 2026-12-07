using System;
using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class FlavorSumTests
	{
		// 測試夾具值（不是設計值）
		private static IngredientData Ingredient(string id, int sour, int sweet, int bitter, int salty, int spicy) =>
			new IngredientData(id, "ingredient." + id, new[] { "test" }, new FlavorVector(sour, sweet, bitter, salty, spicy), 1, 1, 1, id);

		private static Dictionary<string, IngredientData> Defs() => new Dictionary<string, IngredientData>
		{
			["tomato"] = Ingredient("tomato", 3, 1, 0, 0, 0),
			["egg"] = Ingredient("egg", 0, 1, 0, 1, 0),
			["chili"] = Ingredient("chili", 0, 0, 1, 0, 4),
			["minus"] = Ingredient("minus", -2, 0, 0, -1, 0),
		};

		[Test]
		public void Empty_IsZero()
		{
			Assert.AreEqual(FlavorVector.Zero, FlavorSum.Of(new string[0], Defs()));
		}

		[Test]
		public void Sums_EachPortion_IncludingDuplicates()
		{
			FlavorVector sum = FlavorSum.Of(new[] { "tomato", "egg", "tomato", "chili" }, Defs());

			Assert.AreEqual(new FlavorVector(6, 3, 1, 1, 4), sum);
		}

		[Test]
		public void Sums_NegativeValues()
		{
			Assert.AreEqual(new FlavorVector(1, 1, 0, -1, 0), FlavorSum.Of(new[] { "tomato", "minus" }, Defs()));
		}

		[Test]
		public void OrderDoesNotMatter()
		{
			Dictionary<string, IngredientData> defs = Defs();

			Assert.AreEqual(FlavorSum.Of(new[] { "egg", "chili", "tomato" }, defs), FlavorSum.Of(new[] { "tomato", "egg", "chili" }, defs));
		}

		[Test]
		public void SumOfConcatenation_EqualsSumOfParts()
		{
			// 加總哪些 id 由呼叫端決定；分段加總再相加與一次加總相同
			Dictionary<string, IngredientData> defs = Defs();
			var first = new List<string> { "tomato", "egg" };
			var second = new List<string> { "chili", "tomato" };

			FlavorVector whole = FlavorSum.Of(first.Concat(second), defs);

			Assert.AreEqual(FlavorSum.Of(first, defs) + FlavorSum.Of(second, defs), whole);
		}

		[Test]
		public void UnknownId_Throws()
		{
			var e = Assert.Throws<ArgumentException>(() => FlavorSum.Of(new[] { "tomato", "dragonfruit" }, Defs()));
			StringAssert.Contains("dragonfruit", e.Message);
		}

		[TestCase(null)]
		[TestCase("")]
		[TestCase("  ")]
		public void InvalidId_Throws(string id)
		{
			Assert.Throws<ArgumentException>(() => FlavorSum.Of(new[] { "tomato", id }, Defs()));
		}

		[Test]
		public void NullDefinitionEntry_Throws()
		{
			Dictionary<string, IngredientData> defs = Defs();
			defs["ghost"] = null;

			Assert.Throws<ArgumentException>(() => FlavorSum.Of(new[] { "ghost" }, defs));
		}

		[Test]
		public void NullArguments_Throw()
		{
			Assert.AreEqual("ids", Assert.Throws<ArgumentNullException>(() => FlavorSum.Of(null, Defs())).ParamName);
			Assert.AreEqual("defs", Assert.Throws<ArgumentNullException>(() => FlavorSum.Of(new string[0], null)).ParamName);
		}
	}
}
