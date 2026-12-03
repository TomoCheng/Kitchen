namespace Kitchen.Core.Fridge
{
	/// <summary>產線目前狀態（由格子內容與選擇器即時推得，供 UI 顯示原因）。</summary>
	public enum FridgeLineStatus
	{
		/// <summary>正在倒數（或將在下一次 Tick 開始倒數）。</summary>
		Counting = 0,
		/// <summary>該產線沒有任何格子（例：尚未解鎖類別格）。</summary>
		NoSlots = 1,
		/// <summary>該產線所有格子都已佔滿 → 停產；一有空格即從當下重新開始倒數（停產期間不累積）。</summary>
		Full = 2,
		/// <summary>
		/// 倒數目標格（最左上空格）沒有任何可產出的食材（例：類別格的類別在食材池中沒有食材、食材池為空）。
		/// 停產規則同 Full：倒數取消、輸入不累積；選擇器的池改變或目標格改變後，從當下重新開始倒數。
		/// </summary>
		NoIngredients = 3,
	}
}
