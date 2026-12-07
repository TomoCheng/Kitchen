namespace Kitchen.Core.Chain
{
	/// <summary>砧板處理完成的一份食材的去向（<see cref="ChainChangeKind.BoardCompleted"/>）。</summary>
	public enum ProcessedDestination
	{
		/// <summary>入鍋。</summary>
		Pot = 0,
		/// <summary>上碟（備料區）。</summary>
		Plate = 1,
	}
}
