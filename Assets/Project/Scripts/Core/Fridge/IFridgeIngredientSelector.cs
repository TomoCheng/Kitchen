namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 產出請求：某條產線的倒數目標格要產出食材時，交給選擇器的資訊。
	/// 擴充點：M4 的保底 / 需求加權 / 訂單加權（企劃書 3.1 生成中修飾層）可另做選擇器實作（例：包裝 Uniform 的裝飾器），
	/// 所需的額外情境（近期使用、訂單缺料）由該實作自行持有或從外部更新，不必改 FridgeState。
	/// </summary>
	public readonly struct FridgeProductionRequest
	{
		// Constructor
		public FridgeProductionRequest(FridgeLineKind line, int slotIndex, string category)
		{
			Line = line;
			SlotIndex = slotIndex;
			Category = category;
		}

		// Properties
		public FridgeLineKind Line { get; }
		public int SlotIndex { get; }
		/// <summary>類別格的類別；普通格為 null。</summary>
		public string Category { get; }
	}

	/// <summary>
	/// 冰箱食材選擇器（產出內容由外部注入）。亂數來源也由實作在建構時注入，FridgeState 不接觸亂數。
	/// 呼叫順序保證：FridgeState 只在 <see cref="CanProduce"/> 回傳 true 時才呼叫 <see cref="Select"/>，
	/// 且每次產出恰好呼叫一次 Select（可安全地在 Select 中更新保底計數等內部狀態）。
	/// </summary>
	public interface IFridgeIngredientSelector
	{
		/// <summary>此請求是否有任何可產出的食材。不得消耗亂數或改變內部狀態（可能被重複呼叫）。</summary>
		bool CanProduce(FridgeProductionRequest request);

		/// <summary>抽選要產出的食材 id。僅在 CanProduce 為 true 時被呼叫；必須回傳非空 id。</summary>
		string Select(FridgeProductionRequest request);
	}
}
