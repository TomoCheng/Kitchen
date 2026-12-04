using System;

namespace Kitchen.Core.Data
{
	/// <summary>食材取用來源（技術文件 3.2 IngredientTaken）。</summary>
	public enum IngredientTakenSource
	{
		/// <summary>冰箱格子（帶 slotIndex）。</summary>
		FridgeSlot = 0,
		/// <summary>備料區碟子。</summary>
		Plate = 1,
	}

	/// <summary>取用者（技術文件 3.2 IngredientTaken）。</summary>
	public enum IngredientTaker
	{
		/// <summary>手動取料。</summary>
		Manual = 0,
		/// <summary>訂單（生產鏈控制器）取料。</summary>
		Order = 1,
	}

	/// <summary>
	/// IngredientTaken 事件 payload（技術文件 3.2 v1.0，新）：來源（冰箱格 slotIndex 或碟子）、食材 id、取用者。
	/// 訂閱者：砧板佇列、冰箱 UI、需求加權統計。
	/// </summary>
	public readonly struct IngredientTakenPayload
	{
		// Constants
		/// <summary>來源為碟子時的 slotIndex。</summary>
		public const int NoSlot = -1;

		// Constructor
		public IngredientTakenPayload(IngredientTakenSource source, int slotIndex, string ingredientId, IngredientTaker taker)
		{
			if (!Enum.IsDefined(typeof(IngredientTakenSource), source))
			{
				throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown ingredient taken source.");
			}
			if (!Enum.IsDefined(typeof(IngredientTaker), taker))
			{
				throw new ArgumentOutOfRangeException(nameof(taker), taker, "Unknown ingredient taker.");
			}
			if (string.IsNullOrWhiteSpace(ingredientId))
			{
				throw new ArgumentException("Ingredient id must not be null or empty.", nameof(ingredientId));
			}
			if (source == IngredientTakenSource.FridgeSlot && slotIndex < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Fridge slot source requires a non-negative slot index.");
			}
			if (source == IngredientTakenSource.Plate && slotIndex != NoSlot)
			{
				throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Plate source must use slot index -1.");
			}

			Source = source;
			SlotIndex = slotIndex;
			IngredientId = ingredientId;
			Taker = taker;
		}

		// Properties
		/// <summary>取用來源。</summary>
		public IngredientTakenSource Source { get; }
		/// <summary>來源為冰箱格時的格子索引；來源為碟子時 = -1。</summary>
		public int SlotIndex { get; }
		/// <summary>被取用的食材 id。</summary>
		public string IngredientId { get; }
		/// <summary>取用者（手動 / 訂單）。</summary>
		public IngredientTaker Taker { get; }

		// Public
		public override string ToString() => $"IngredientTaken({IngredientId}, {Source}, slot {SlotIndex}, {Taker})";
	}
}
