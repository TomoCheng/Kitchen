using System;

namespace Kitchen.Core.Data
{
	/// <summary>冰箱格子變動的原因（技術文件 3.2 FridgeSlotChanged）。</summary>
	public enum FridgeSlotChangeReason
	{
		/// <summary>產出：產線生成食材填入空格（M1）。</summary>
		Produced = 0,
		/// <summary>取用：被手動或訂單取走（M1）。</summary>
		Taken = 1,
		/// <summary>出售：手動出售（M3+）。</summary>
		Sold = 2,
		/// <summary>轉換：轉換家族（M3+）。</summary>
		Converted = 3,
		/// <summary>購買：商店補貨（M3+）。</summary>
		Bought = 4,
		/// <summary>整理：整理鈕移位（M3）。</summary>
		Organized = 5,
		/// <summary>自動出售（M3+）。</summary>
		AutoSold = 6,
	}

	/// <summary>
	/// FridgeSlotChanged 事件 payload（技術文件 3.2 v1.0，取代舊 InventoryChanged）：
	/// 格子索引、食材 id（null = 空格）、變動原因。冰箱 Core 不直接發 Bus，由 Runtime 依回傳結果發布（5.1）。
	/// </summary>
	public readonly struct FridgeSlotChangedPayload
	{
		// Constructor
		public FridgeSlotChangedPayload(int slotIndex, string ingredientId, FridgeSlotChangeReason reason)
		{
			if (slotIndex < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Fridge slot index must not be negative.");
			}
			if (ingredientId != null && ingredientId.Trim().Length == 0)
			{
				throw new ArgumentException("Ingredient id must be null (empty slot) or non-empty.", nameof(ingredientId));
			}
			if (!Enum.IsDefined(typeof(FridgeSlotChangeReason), reason))
			{
				throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown fridge slot change reason.");
			}

			SlotIndex = slotIndex;
			IngredientId = ingredientId;
			Reason = reason;
		}

		// Properties
		/// <summary>變動的格子索引。</summary>
		public int SlotIndex { get; }
		/// <summary>變動後的食材 id；null = 空格。</summary>
		public string IngredientId { get; }
		/// <summary>變動原因。</summary>
		public FridgeSlotChangeReason Reason { get; }

		// Public
		public override string ToString() => $"FridgeSlotChanged(slot {SlotIndex}, {IngredientId ?? "<empty>"}, {Reason})";
	}
}
