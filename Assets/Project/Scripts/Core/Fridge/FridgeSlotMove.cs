using System;

namespace Kitchen.Core.Fridge
{
	/// <summary>整理格子時一個食材的移動（供 View 播放動畫；數值以 FridgeState 為準）。</summary>
	public readonly struct FridgeSlotMove : IEquatable<FridgeSlotMove>
	{
		// Constructor
		public FridgeSlotMove(int fromIndex, int toIndex, string ingredientId)
		{
			FromIndex = fromIndex;
			ToIndex = toIndex;
			IngredientId = ingredientId;
		}

		// Properties
		public int FromIndex { get; }
		public int ToIndex { get; }
		public string IngredientId { get; }

		// Public
		public bool Equals(FridgeSlotMove other) =>
			FromIndex == other.FromIndex && ToIndex == other.ToIndex && string.Equals(IngredientId, other.IngredientId, StringComparison.Ordinal);

		public override bool Equals(object obj) => obj is FridgeSlotMove other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = FromIndex;
				hash = hash * 397 ^ ToIndex;
				hash = hash * 397 ^ (IngredientId == null ? 0 : StringComparer.Ordinal.GetHashCode(IngredientId));
				return hash;
			}
		}

		public static bool operator ==(FridgeSlotMove left, FridgeSlotMove right) => left.Equals(right);
		public static bool operator !=(FridgeSlotMove left, FridgeSlotMove right) => !left.Equals(right);

		public override string ToString() => $"FridgeSlotMove({IngredientId}: {FromIndex} -> {ToIndex})";
	}
}
