using System;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 冰箱格子定義（類型 + 類別值）。不可變純資料。
	/// 由存檔的 fridge_slots（<see cref="Kitchen.Core.Data.FridgeSlotState"/>，字串型別名稱）轉換而來；
	/// 字串 → 種類的對應由 Runtime 依設定處理，不在 Core 寫死。
	/// </summary>
	public sealed class FridgeSlotDefinition
	{
		// Constructor
		/// <param name="kind">格子種類。</param>
		/// <param name="category">類別格的食材類型（例：vegetable）；普通格必須為 null。</param>
		public FridgeSlotDefinition(FridgeLineKind kind, string category = null)
		{
			switch (kind)
			{
				case FridgeLineKind.Normal:
					if (category != null)
					{
						throw new ArgumentException("Normal fridge slot must not have a category.", nameof(category));
					}
					break;
				case FridgeLineKind.Category:
					if (string.IsNullOrWhiteSpace(category))
					{
						throw new ArgumentException("Category fridge slot must have a non-empty category.", nameof(category));
					}
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown fridge slot kind.");
			}

			Kind = kind;
			Category = category;
		}

		// Properties
		public FridgeLineKind Kind { get; }
		/// <summary>類別格的食材類型；普通格為 null。</summary>
		public string Category { get; }

		/// <summary>普通格（共用實例，不可變）。</summary>
		public static FridgeSlotDefinition Normal { get; } = new FridgeSlotDefinition(FridgeLineKind.Normal);

		// Public
		public static FridgeSlotDefinition ForCategory(string category) => new FridgeSlotDefinition(FridgeLineKind.Category, category);

		public override string ToString() => Category == null ? $"FridgeSlot({Kind})" : $"FridgeSlot({Kind}, {Category})";
	}
}
