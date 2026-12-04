namespace Kitchen.Core.Data
{
	/// <summary>
	/// 鍋子區模式（技術文件 3.2 PotAreaModeChanged、5.3）：決定砧板處理完成的去向。
	/// </summary>
	public enum PotAreaMode
	{
		/// <summary>烹調模式：處理完成直接入鍋。</summary>
		Cook = 0,
		/// <summary>備料模式：處理完成上碟（備料區）。</summary>
		Prep = 1,
	}
}
