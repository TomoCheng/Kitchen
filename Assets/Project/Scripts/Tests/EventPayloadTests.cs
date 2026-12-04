using System;
using System.Collections.Generic;
using Kitchen.Core.Data;
using Kitchen.Core.Fridge;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class RecipeTests
	{
		[Test]
		public void Constructor_AssignsNameAndItems()
		{
			var recipe = new Recipe("酸香番茄炒蛋", new[] { "tomato", "tomato", "egg" });

			Assert.AreEqual("酸香番茄炒蛋", recipe.Name);
			CollectionAssert.AreEqual(new[] { "tomato", "tomato", "egg" }, recipe.Items);
		}

		[Test]
		public void Constructor_CopiesItems()
		{
			var source = new List<string> { "tomato", "egg" };
			var recipe = new Recipe("r", source);

			source.Add("salt");
			source[0] = "sugar";

			CollectionAssert.AreEqual(new[] { "tomato", "egg" }, recipe.Items);
		}

		[Test]
		public void Items_IsReadOnly()
		{
			var recipe = new Recipe("r", new[] { "tomato" });

			Assert.IsFalse(recipe.Items is List<string>);
			Assert.Throws<NotSupportedException>(() => ((IList<string>)recipe.Items).Add("egg"));
		}

		[Test]
		public void Constructor_EmptyNameAndItems_Allowed()
		{
			var recipe = new Recipe(string.Empty, new string[0]);

			Assert.AreEqual(string.Empty, recipe.Name);
			Assert.AreEqual(0, recipe.Items.Count);
		}

		[Test]
		public void Constructor_NullArguments_Throw()
		{
			Assert.Throws<ArgumentNullException>(() => new Recipe(null, new[] { "tomato" }));
			Assert.Throws<ArgumentNullException>(() => new Recipe("r", null));
		}

		[TestCase(null)]
		[TestCase("")]
		[TestCase("  ")]
		public void Constructor_InvalidItem_Throws(string item)
		{
			var ex = Assert.Throws<ArgumentException>(() => new Recipe("r", new[] { "tomato", item }));

			StringAssert.Contains("items[1]", ex.Message);
		}
	}

	public class DishRecordTests
	{
		private static DishRecord Make(
			string dishId = "tomato_egg_stirfry",
			string route = DishRoutes.Sour,
			int tier = 4,
			string maker = "Chef_Lin",
			float score = 0.93f)
		{
			return new DishRecord(dishId, route, "S", tier, new DishAffix("sour_ingredient_bonus", 0.124f), maker, 1782541920L, score);
		}

		[Test]
		public void Constructor_AssignsAllFields()
		{
			DishRecord record = Make();

			Assert.AreEqual("tomato_egg_stirfry", record.DishId);
			Assert.AreEqual("sour", record.Route);
			Assert.AreEqual("S", record.Rank);
			Assert.AreEqual(4, record.Tier);
			Assert.AreEqual("sour_ingredient_bonus", record.Affix.Type);
			Assert.AreEqual(0.124f, record.Affix.Value);
			Assert.AreEqual("Chef_Lin", record.Maker);
			Assert.AreEqual(1782541920L, record.Timestamp);
			Assert.AreEqual(0.93f, record.Score);
			Assert.IsFalse(record.IsFailedDish);
		}

		[Test]
		public void FailedDish_NullDishIdRouteRankAffix_Allowed()
		{
			var record = new DishRecord(null, null, null, 0, null, "Chef_Lin", 0L, 0f);

			Assert.IsTrue(record.IsFailedDish);
			Assert.IsNull(record.Affix);
		}

		[TestCase("")]
		[TestCase("  ")]
		public void Constructor_BlankDishId_Throws(string dishId)
		{
			Assert.Throws<ArgumentException>(() => Make(dishId: dishId));
		}

		[TestCase("bitter")]
		[TestCase("Sour")]
		public void Constructor_InvalidRoute_Throws(string route)
		{
			Assert.Throws<ArgumentException>(() => Make(route: route));
		}

		[Test]
		public void Constructor_BalancedRoute_Allowed()
		{
			Assert.AreEqual(DishRoutes.Balanced, Make(route: DishRoutes.Balanced).Route);
		}

		[Test]
		public void Constructor_NegativeTier_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Make(tier: -1));
		}

		[Test]
		public void Constructor_NullMaker_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => Make(maker: null));
		}

		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_NonFiniteScore_Throws(float score)
		{
			Assert.Throws<ArgumentException>(() => Make(score: score));
		}

		[Test]
		public void Affix_InvalidArguments_Throw()
		{
			Assert.Throws<ArgumentException>(() => new DishAffix(null, 0.1f));
			Assert.Throws<ArgumentException>(() => new DishAffix(" ", 0.1f));
			Assert.Throws<ArgumentException>(() => new DishAffix("gold_bonus", float.NaN));
		}
	}

	public class EventPayloadTests
	{
		[Test]
		public void GoldChanged_AssignsFields()
		{
			var payload = new GoldChangedPayload(500, -12);

			Assert.AreEqual(500L, payload.NewValue);
			Assert.AreEqual(-12L, payload.Delta);
		}

		[Test]
		public void InventoryChanged_Validates()
		{
			// [舊 v0.8] 已被 FridgeSlotChanged 取代、無頻道使用；型別暫予保留，驗證仍成立。
			var payload = new InventoryChangedPayload("egg", 0);
			Assert.AreEqual("egg", payload.IngredientId);
			Assert.AreEqual(0, payload.NewCount);

			Assert.Throws<ArgumentException>(() => new InventoryChangedPayload(null, 1));
			Assert.Throws<ArgumentException>(() => new InventoryChangedPayload("", 1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new InventoryChangedPayload("egg", -1));
		}

		[Test]
		public void FridgeSlotChanged_Validates()
		{
			var payload = new FridgeSlotChangedPayload(2, "tomato", FridgeSlotChangeReason.Produced);
			Assert.AreEqual(2, payload.SlotIndex);
			Assert.AreEqual("tomato", payload.IngredientId);
			Assert.AreEqual(FridgeSlotChangeReason.Produced, payload.Reason);

			// null ingredientId = 空格（合法）
			Assert.IsNull(new FridgeSlotChangedPayload(0, null, FridgeSlotChangeReason.Taken).IngredientId);

			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeSlotChangedPayload(-1, "egg", FridgeSlotChangeReason.Produced));
			Assert.Throws<ArgumentException>(() => new FridgeSlotChangedPayload(0, "  ", FridgeSlotChangeReason.Produced));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeSlotChangedPayload(0, "egg", (FridgeSlotChangeReason)99));
		}

		[Test]
		public void FridgeLineStateChanged_Validates()
		{
			// 合法情境 1：Counting + 指向某格（>= 0）
			var counting = new FridgeLineStateChangedPayload(FridgeLineKind.Category, FridgeLineStatus.Counting, 4);
			Assert.AreEqual(FridgeLineKind.Category, counting.Line);
			Assert.AreEqual(FridgeLineStatus.Counting, counting.Status);
			Assert.AreEqual(4, counting.CountdownSlotIndex);

			// 合法情境 2：非倒數狀態 + -1（無倒數格）
			var full = new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Full, FridgeLineStateChangedPayload.NoCountdownSlot);
			Assert.AreEqual(FridgeLineStatus.Full, full.Status);
			Assert.AreEqual(-1, full.CountdownSlotIndex);

			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineStateChangedPayload((FridgeLineKind)9, FridgeLineStatus.Counting, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineStateChangedPayload(FridgeLineKind.Normal, (FridgeLineStatus)9, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Counting, -2));
		}

		[Test]
		public void FridgeLineStateChanged_CrossValidatesStatusAndSlot()
		{
			// Counting 必須指向某格：Counting + (-1) 非法
			Assert.Throws<ArgumentException>(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Counting, FridgeLineStateChangedPayload.NoCountdownSlot));

			// 非倒數狀態不可有倒數格：各非 Counting 狀態 + 正值 slot 皆非法
			Assert.Throws<ArgumentException>(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Full, 0));
			Assert.Throws<ArgumentException>(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Category, FridgeLineStatus.NoSlots, 2));
			Assert.Throws<ArgumentException>(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Category, FridgeLineStatus.NoIngredients, 3));

			// 兩個合法情境：Counting + 0、Full + -1
			Assert.DoesNotThrow(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Counting, 0));
			Assert.DoesNotThrow(() =>
				new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Full, FridgeLineStateChangedPayload.NoCountdownSlot));
		}

		[Test]
		public void IngredientTaken_Validates()
		{
			var fromSlot = new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, 3, "egg", IngredientTaker.Manual);
			Assert.AreEqual(IngredientTakenSource.FridgeSlot, fromSlot.Source);
			Assert.AreEqual(3, fromSlot.SlotIndex);
			Assert.AreEqual("egg", fromSlot.IngredientId);
			Assert.AreEqual(IngredientTaker.Manual, fromSlot.Taker);

			var fromPlate = new IngredientTakenPayload(IngredientTakenSource.Plate, IngredientTakenPayload.NoSlot, "lemon", IngredientTaker.Order);
			Assert.AreEqual(-1, fromPlate.SlotIndex);

			Assert.Throws<ArgumentException>(() => new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, 0, " ", IngredientTaker.Manual));
			// 冰箱格來源需要非負 slotIndex
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, -1, "egg", IngredientTaker.Manual));
			// 碟子來源必須用 slotIndex -1
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientTakenPayload(IngredientTakenSource.Plate, 0, "egg", IngredientTaker.Manual));
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientTakenPayload((IngredientTakenSource)9, 0, "egg", IngredientTaker.Manual));
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, 0, "egg", (IngredientTaker)9));
		}

		[Test]
		public void PrepAreaChanged_Validates()
		{
			var payload = new PrepAreaChangedPayload(new[] { "egg", "lemon" });
			CollectionAssert.AreEqual(new[] { "egg", "lemon" }, payload.PlateContents);

			// 空碟子合法
			Assert.AreEqual(0, new PrepAreaChangedPayload(new string[0]).PlateContents.Count);

			Assert.Throws<ArgumentNullException>(() => new PrepAreaChangedPayload(null));
			Assert.Throws<ArgumentException>(() => new PrepAreaChangedPayload(new[] { "egg", " " }));
		}

		[Test]
		public void PrepAreaChanged_CopiesContents_AndIsReadOnly()
		{
			var source = new List<string> { "egg", "lemon" };
			var payload = new PrepAreaChangedPayload(source);

			source.Add("salt");
			source[0] = "sugar";

			CollectionAssert.AreEqual(new[] { "egg", "lemon" }, payload.PlateContents);
			Assert.Throws<NotSupportedException>(() => ((IList<string>)payload.PlateContents).Add("salt"));
		}

		[Test]
		public void IngredientDiscarded_Validates()
		{
			var payload = new IngredientDiscardedPayload("tomato", IngredientDiscardSource.Pot, 3);
			Assert.AreEqual("tomato", payload.IngredientId);
			Assert.AreEqual(IngredientDiscardSource.Pot, payload.Source);
			Assert.AreEqual(3, payload.Compensation);

			// 0 補償合法
			Assert.AreEqual(0, new IngredientDiscardedPayload("egg", IngredientDiscardSource.Plate, 0).Compensation);

			Assert.Throws<ArgumentException>(() => new IngredientDiscardedPayload(" ", IngredientDiscardSource.Pot, 1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientDiscardedPayload("egg", (IngredientDiscardSource)9, 1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new IngredientDiscardedPayload("egg", IngredientDiscardSource.Pot, -1));
		}

		[Test]
		public void PotAreaMode_HasCookAndPrep()
		{
			Assert.AreEqual(PotAreaMode.Cook, default(PotAreaMode));
			Assert.AreEqual(2, Enum.GetValues(typeof(PotAreaMode)).Length);
		}

		[Test]
		public void UpgradePurchased_Validates()
		{
			var payload = new UpgradePurchasedPayload("pot_speed", 2);
			Assert.AreEqual("pot_speed", payload.UpgradeId);
			Assert.AreEqual(2, payload.NewLevel);

			Assert.Throws<ArgumentException>(() => new UpgradePurchasedPayload(" ", 1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new UpgradePurchasedPayload("pot_speed", -1));
		}

		[Test]
		public void RecordShelved_Validates()
		{
			var payload = new RecordShelvedPayload(0, 2);
			Assert.AreEqual(0, payload.RecordIndex);
			Assert.AreEqual(2, payload.Slot);

			Assert.Throws<ArgumentOutOfRangeException>(() => new RecordShelvedPayload(-1, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new RecordShelvedPayload(0, -1));
		}

		[Test]
		public void SaveRequested_Validates()
		{
			Assert.AreEqual("quit", new SaveRequestedPayload("quit").Reason);
			Assert.AreEqual(string.Empty, new SaveRequestedPayload(string.Empty).Reason);
			Assert.Throws<ArgumentNullException>(() => new SaveRequestedPayload(null));
		}

		[Test]
		public void OrderState_DefaultIsIdle()
		{
			Assert.AreEqual(OrderState.Idle, default(OrderState));
			Assert.AreEqual(5, Enum.GetValues(typeof(OrderState)).Length);
		}
	}
}
