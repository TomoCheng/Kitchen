using System;
using System.Collections.Generic;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// <see cref="FridgeState.Take"/> 的結果：取走的食材，以及取用前把產線結算到 now 時產出的食材。
	/// View 應先依 <see cref="Produced"/> 發布產出事件，再發布取用事件。
	/// </summary>
	public readonly struct FridgeTakeResult
	{
		// Constructor
		public FridgeTakeResult(string ingredientId, IReadOnlyList<FridgeProduction> produced)
		{
			IngredientId = ingredientId;
			_produced = produced;
		}

		// Properties
		/// <summary>取走的食材 id；該格（在結算前）是空格時為 null。</summary>
		public string IngredientId { get; }
		/// <summary>結算產生的產出（依產線、再依完成先後）；恆不為 null。</summary>
		public IReadOnlyList<FridgeProduction> Produced => _produced ?? Array.Empty<FridgeProduction>();

		// Public
		public override string ToString() => $"FridgeTakeResult({IngredientId ?? "empty"}, produced {Produced.Count})";

		// Private
		// default(FridgeTakeResult) 時為 null，由 Produced 轉成空清單
		private readonly IReadOnlyList<FridgeProduction> _produced;
	}
}
