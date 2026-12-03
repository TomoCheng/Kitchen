using System;
using System.Collections.Generic;
using Kitchen.Core.Data;
using Kitchen.Core.Fridge;
using Kitchen.Core.Services;

namespace Kitchen.Core.Tests
{
	/// <summary>冰箱測試共用工具：固定亂數序列、測試用食材池。</summary>
	internal static class FridgeTestUtil
	{
		/// <summary>M0 起始池（與 Assets/Project/Data/ingredients.json 的類型標籤一致，只保留冰箱用得到的欄位）。</summary>
		public static List<IngredientData> StarterPool() => new List<IngredientData>
		{
			Ingredient("tomato", "vegetable", "tomato_family", "sour_family"),
			Ingredient("egg", "protein", "egg_family"),
			Ingredient("sugar", "seasoning", "sugar_family", "sweet_family"),
			Ingredient("salt", "seasoning", "salt_family", "salty_family"),
			Ingredient("lemon", "fruit", "lemon_family", "sour_family"),
			Ingredient("soy_sauce", "seasoning", "soy_family", "salty_family"),
			Ingredient("onion", "vegetable", "onion_family"),
			Ingredient("chili", "vegetable", "chili_family", "spicy_family"),
			Ingredient("bitter_melon", "vegetable", "bittermelon_family"),
		};

		public static IngredientData Ingredient(string id, params string[] categories) =>
			new IngredientData(id, "ingredient." + id, categories, FlavorVector.Zero, 1, 1, 1, id);

		/// <summary>測試用基礎秒數（只是測試夾具值，不是設計值；斷言一律由建出來的 FridgeParams 推算）。</summary>
		public const float TestBaseSeconds = 30f;
		/// <summary>測試用最近輸入保存筆數。</summary>
		public const int TestTapCapacity = 16;

		/// <summary>每級 +50%、Tap 1 秒（倍率好算：等級 2 = 2 倍）。</summary>
		public static FridgeParams Params(float baseSeconds = TestBaseSeconds, float bonus = 0.5f, float tap = 1f) =>
			new FridgeParams(baseSeconds, bonus, tap);

		/// <summary>某參數與等級下產出 1 個的實際秒數（與 FridgeState 同一來源）。</summary>
		public static double Duration(FridgeParams p, int level) => p.EffectiveIntervalSeconds(level);

		/// <summary>由字元建立格子：'N' = 普通格，其他字元依對照表轉為類別格（'V' = vegetable、'P' = protein、'X' = 不存在的類別）。</summary>
		public static FridgeSlotDefinition[] Slots(string layout)
		{
			var slots = new FridgeSlotDefinition[layout.Length];
			for (int i = 0; i < layout.Length; i++)
			{
				switch (layout[i])
				{
					case 'N': slots[i] = FridgeSlotDefinition.Normal; break;
					case 'V': slots[i] = FridgeSlotDefinition.ForCategory("vegetable"); break;
					case 'P': slots[i] = FridgeSlotDefinition.ForCategory("protein"); break;
					case 'X': slots[i] = FridgeSlotDefinition.ForCategory("dessert"); break;
					default: throw new ArgumentException($"Unknown slot char '{layout[i]}'.");
				}
			}
			return slots;
		}

		/// <summary>以起始池 + 固定序列（全 0，即永遠抽第一個候選）建立冰箱。</summary>
		public static FridgeState NewFridge(string layout, FridgeParams parameters = null, IRandomSource random = null,
			IEnumerable<IngredientData> pool = null, int tapCapacity = TestTapCapacity)
		{
			var selector = new UniformIngredientSelector(pool ?? StarterPool(), random ?? new SequenceRandom(0));
			return new FridgeState(Slots(layout), parameters ?? Params(), selector, tapCapacity);
		}

		/// <summary>建立快照：產線狀態以 (hasCountdown, start, target, offset) 指定，統計為空。</summary>
		public static FridgeSnapshot Snapshot(FridgeLineSnapshot normal, FridgeLineSnapshot category, params string[] contents) =>
			new FridgeSnapshot(contents, normal, category, FridgeTapStatsSnapshot.Empty);

		public static FridgeLineSnapshot Counting(double start, double target, double offset = 0d) =>
			new FridgeLineSnapshot(true, start, target, offset);

		public static FridgeLineSnapshot Idle(double offset = 0d) => new FridgeLineSnapshot(false, 0d, 0d, offset);
	}

	/// <summary>固定序列亂數：依序循環回傳給定值；值超出要求範圍時照樣回傳（讓呼叫端的範圍檢查可被測到）。</summary>
	internal sealed class SequenceRandom : IRandomSource
	{
		public SequenceRandom(params int[] values)
		{
			if (values == null || values.Length == 0) throw new ArgumentException("Sequence must not be empty.");
			_values = values;
		}

		public int Calls { get; private set; }
		public List<int> RequestedRanges { get; } = new List<int>();

		public int Next(int maxExclusive)
		{
			RequestedRanges.Add(maxExclusive);
			return _values[Calls++ % _values.Length];
		}

		private readonly int[] _values;
	}
}
