using System;
using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Data;
using Kitchen.Core.Fridge;
using Kitchen.Core.Services;
using NUnit.Framework;
using static Kitchen.Core.Tests.FridgeTestUtil;

namespace Kitchen.Core.Tests
{
	public class UniformIngredientSelectorTests
	{
		private static FridgeProductionRequest NormalRequest() => new FridgeProductionRequest(FridgeLineKind.Normal, 0, null);
		private static FridgeProductionRequest CategoryRequest(string category) => new FridgeProductionRequest(FridgeLineKind.Category, 0, category);

		[Test]
		public void Constructor_InvalidArguments_Throw()
		{
			Assert.Throws<ArgumentNullException>(() => new UniformIngredientSelector(null, new SequenceRandom(0)));
			Assert.Throws<ArgumentNullException>(() => new UniformIngredientSelector(StarterPool(), null));
			Assert.Throws<ArgumentException>(() => new UniformIngredientSelector(new IngredientData[] { null }, new SequenceRandom(0)));
			Assert.Throws<ArgumentException>(() =>
				new UniformIngredientSelector(new[] { Ingredient("egg", "protein"), Ingredient("egg", "protein") }, new SequenceRandom(0)));
		}

		[Test]
		public void Normal_PicksFromWholePoolByRandomIndex()
		{
			var random = new SequenceRandom(0, 8, 3);
			var selector = new UniformIngredientSelector(StarterPool(), random);

			Assert.AreEqual("tomato", selector.Select(NormalRequest()));
			Assert.AreEqual("bitter_melon", selector.Select(NormalRequest()));
			Assert.AreEqual("salt", selector.Select(NormalRequest()));
			CollectionAssert.AreEqual(new[] { 9, 9, 9 }, random.RequestedRanges);
		}

		[TestCase("vegetable", new[] { "tomato", "onion", "chili", "bitter_melon" })]
		[TestCase("protein", new[] { "egg" })]
		[TestCase("seasoning", new[] { "sugar", "salt", "soy_sauce" })]
		[TestCase("fruit", new[] { "lemon" })]
		public void Category_PicksOnlyIngredientsWithThatCategory(string category, string[] expected)
		{
			var random = new SequenceRandom(Enumerable.Range(0, expected.Length).ToArray());
			var selector = new UniformIngredientSelector(StarterPool(), random);

			var picked = new List<string>();
			for (int i = 0; i < expected.Length; i++) picked.Add(selector.Select(CategoryRequest(category)));

			CollectionAssert.AreEqual(expected, picked);
			Assert.IsTrue(random.RequestedRanges.All(r => r == expected.Length));
		}

		[Test]
		public void CanProduce_ReflectsCandidates()
		{
			var selector = new UniformIngredientSelector(StarterPool(), new SequenceRandom(0));

			Assert.IsTrue(selector.CanProduce(NormalRequest()));
			Assert.IsTrue(selector.CanProduce(CategoryRequest("vegetable")));
			Assert.IsFalse(selector.CanProduce(CategoryRequest("dessert")));
			Assert.IsFalse(selector.CanProduce(CategoryRequest("Vegetable")), "類別比對區分大小寫（Ordinal）");
		}

		[Test]
		public void CanProduce_DoesNotConsumeRandom()
		{
			var random = new SequenceRandom(0);
			var selector = new UniformIngredientSelector(StarterPool(), random);

			selector.CanProduce(NormalRequest());
			selector.CanProduce(CategoryRequest("vegetable"));

			Assert.AreEqual(0, random.Calls);
		}

		[Test]
		public void EmptyPool_CannotProduce_AndSelectThrows()
		{
			var selector = new UniformIngredientSelector(new IngredientData[0], new SequenceRandom(0));

			Assert.IsFalse(selector.CanProduce(NormalRequest()));
			Assert.Throws<InvalidOperationException>(() => selector.Select(NormalRequest()));
			Assert.Throws<InvalidOperationException>(() => selector.Select(CategoryRequest("dessert")));
		}

		[TestCase(-1)]
		[TestCase(9)]
		public void RandomOutOfRange_Throws(int value)
		{
			var selector = new UniformIngredientSelector(StarterPool(), new SequenceRandom(value));

			Assert.Throws<InvalidOperationException>(() => selector.Select(NormalRequest()));
		}

		[Test]
		public void Pool_IsDefensivelyCopied()
		{
			List<IngredientData> pool = StarterPool();
			var selector = new UniformIngredientSelector(pool, new SequenceRandom(0));

			pool.Clear();

			Assert.AreEqual("tomato", selector.Select(NormalRequest()));
		}

		[Test]
		public void SystemRandomSource_IsUniformEnough()
		{
			// 粗略分布檢查（固定種子，確定性）：9 種各約 1/9
			var selector = new UniformIngredientSelector(StarterPool(), new SystemRandomSource(42));
			var counts = new Dictionary<string, int>();
			const int draws = 9000;
			for (int i = 0; i < draws; i++)
			{
				string id = selector.Select(NormalRequest());
				counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
			}

			Assert.AreEqual(9, counts.Count);
			foreach (int count in counts.Values) Assert.That(count, Is.InRange(800, 1200));
		}

		[Test]
		public void SystemRandomSource_InvalidRange_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new SystemRandomSource(1).Next(0));
		}
	}
}
