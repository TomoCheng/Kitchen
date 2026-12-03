using System;

namespace Kitchen.Core.Fridge
{
	/// <summary>一次產出結果：哪條產線、在哪一格、產出哪個食材。</summary>
	public readonly struct FridgeProduction : IEquatable<FridgeProduction>
	{
		// Constructor
		public FridgeProduction(FridgeLineKind line, int slotIndex, string ingredientId)
		{
			Line = line;
			SlotIndex = slotIndex;
			IngredientId = ingredientId;
		}

		// Properties
		public FridgeLineKind Line { get; }
		public int SlotIndex { get; }
		public string IngredientId { get; }

		// Public
		public bool Equals(FridgeProduction other) =>
			Line == other.Line && SlotIndex == other.SlotIndex && string.Equals(IngredientId, other.IngredientId, StringComparison.Ordinal);

		public override bool Equals(object obj) => obj is FridgeProduction other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = (int)Line;
				hash = hash * 397 ^ SlotIndex;
				hash = hash * 397 ^ (IngredientId == null ? 0 : StringComparer.Ordinal.GetHashCode(IngredientId));
				return hash;
			}
		}

		public static bool operator ==(FridgeProduction left, FridgeProduction right) => left.Equals(right);
		public static bool operator !=(FridgeProduction left, FridgeProduction right) => !left.Equals(right);

		public override string ToString() => $"FridgeProduction({Line}, slot {SlotIndex}, {IngredientId})";
	}
}
