namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 生產鏈動作被拒絕的原因（狀態不允許，不是參數錯誤；參數錯誤一律拋例外）。
	/// 被拒絕時動作本身沒有發生，但動作前「結算到 now」造成的變化仍在 <see cref="ChainResult.Changes"/> 中，呼叫端照常處理。
	/// </summary>
	public enum ChainRejectReason
	{
		/// <summary>未拒絕（動作已執行）。</summary>
		None = 0,
		/// <summary>排入：已達統一上限（鍋內〔烹調中的不算〕+ 碟子 + 砧板上 + 佇列中 ≥ 容量），提示「鍋已滿」。</summary>
		CapacityFull = 1,
		/// <summary>開煮：已在烹調中；碟子入鍋（單個 / 全部）：烹調中不能加入鍋中（R1）。</summary>
		PotCooking = 2,
		/// <summary>開煮：鍋內沒有食材（R6：鍋內 ≥ 1 份才能開煮）。</summary>
		PotEmpty = 3,
		/// <summary>全部加入鍋中：碟子上沒有食材。</summary>
		PlateEmpty = 4,
	}
}
