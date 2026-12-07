namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 生產鏈的一筆變化（<see cref="ChainChange"/>）的種類。依序套用一個結果中的所有變化，就能從動作前的狀態得到動作後的狀態
	/// （View 可據此播放飛行動畫、更新顯示，Runtime 據此發布 EventBus 事件）。
	/// </summary>
	public enum ChainChangeKind
	{
		/// <summary>食材排入砧板（ItemId）。砧板原本閒置時，緊接著一筆 <see cref="BoardStarted"/>；否則排在佇列尾端。</summary>
		Enqueued = 0,
		/// <summary>砧板開始處理一份（ItemId）：閒置時排入，或上一份完成後從佇列最前面接上（Time = 上一份的完成時刻）。</summary>
		BoardStarted = 1,
		/// <summary>
		/// 砧板完成一份（ItemId、Destination、Index）。Destination = Pot：已加入鍋中，Index = 在 PotContents 的位置（尾端）；
		/// Destination = Plate：已放上碟子，Index = 在 Plate 的位置（尾端）。
		/// </summary>
		BoardCompleted = 2,
		/// <summary>碟子上的一份加入鍋中（ItemId；Index = 移除前在 Plate 的位置，後面的往前補）。加在 PotContents 尾端。</summary>
		PlateMovedToPot = 3,
		/// <summary>碟子上的一份被丟棄（ItemId；Index = 移除前在 Plate 的位置，後面的往前補）。售價補償由 Runtime / Economy 處理。</summary>
		PlateDiscarded = 4,
		/// <summary>開煮（Items = 開煮時的鍋內清單複本）。</summary>
		CookStarted = 5,
		/// <summary>煮完（Items = 煮掉的食材清單複本，依入鍋順序）。鍋內清空；碟子不受影響（P2-A）。</summary>
		CookCompleted = 6,
		/// <summary>鍋子區模式改變（Mode = 新模式）。</summary>
		ModeChanged = 7,
	}
}
