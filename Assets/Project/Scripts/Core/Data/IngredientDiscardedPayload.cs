using System;

namespace Kitchen.Core.Data
{
	/// <summary>食材丟棄來源（技術文件 3.2 IngredientDiscarded）。</summary>
	public enum IngredientDiscardSource
	{
		/// <summary>碟子（備料區）。</summary>
		Plate = 0,
		/// <summary>鍋中。</summary>
		Pot = 1,
		/// <summary>開啟訂單提示（開新訂單時丟棄鍋內既有食材）。</summary>
		OpenOrderPrompt = 2,
	}

	/// <summary>
	/// IngredientDiscarded 事件 payload（技術文件 3.2 v1.0，新）：食材 id、來源、補償金額。
	/// 補償金額為售價補償（暫依建議 P6）；Economy 於 M3 接線，M1 僅帶值不結算。
	/// </summary>
	public readonly struct IngredientDiscardedPayload
	{
		// Constructor
		public IngredientDiscardedPayload(string ingredientId, IngredientDiscardSource source, int compensation)
		{
			if (string.IsNullOrWhiteSpace(ingredientId))
			{
				throw new ArgumentException("Ingredient id must not be null or empty.", nameof(ingredientId));
			}
			if (!Enum.IsDefined(typeof(IngredientDiscardSource), source))
			{
				throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown ingredient discard source.");
			}
			if (compensation < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(compensation), compensation, "Compensation must not be negative.");
			}

			IngredientId = ingredientId;
			Source = source;
			Compensation = compensation;
		}

		// Properties
		/// <summary>被丟棄的食材 id。</summary>
		public string IngredientId { get; }
		/// <summary>丟棄來源。</summary>
		public IngredientDiscardSource Source { get; }
		/// <summary>售價補償金額（0 = 無補償）。</summary>
		public int Compensation { get; }

		// Public
		public override string ToString() => $"IngredientDiscarded({IngredientId}, {Source}, +{Compensation})";
	}
}
