using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 冰箱狀態快照（供之後存檔 schema v2 使用）。不可變純資料。
	/// 只含「會變動的狀態」：每格內容 + 每條產線的倒數時間戳與時間偏移 + 輸入統計；格子類型配置（fridge_slots）另行保存。
	/// 時間戳與呼叫端傳入的 now 同一時間軸（建議 Unix 秒），因此讀檔後第一次 Tick 會自然結算離線期間的產出。
	/// </summary>
	public sealed class FridgeSnapshot
	{
		// Constructor
		/// <param name="slotContents">每格內容（依格索引），null = 空格；空字串 / 空白視為不合法。</param>
		/// <param name="normalLine">普通格產線狀態。</param>
		/// <param name="categoryLine">類別格產線狀態。</param>
		/// <param name="tapStats">輸入統計。</param>
		public FridgeSnapshot(IEnumerable<string> slotContents, FridgeLineSnapshot normalLine, FridgeLineSnapshot categoryLine, FridgeTapStatsSnapshot tapStats)
		{
			if (slotContents == null) throw new ArgumentNullException(nameof(slotContents));

			var contents = new List<string>(slotContents);
			for (int i = 0; i < contents.Count; i++)
			{
				if (contents[i] != null && string.IsNullOrWhiteSpace(contents[i]))
				{
					throw new ArgumentException($"Fridge slot {i} content must be null (empty) or a non-empty ingredient id.", nameof(slotContents));
				}
			}

			SlotContents = new ReadOnlyCollection<string>(contents);
			NormalLine = normalLine ?? throw new ArgumentNullException(nameof(normalLine));
			CategoryLine = categoryLine ?? throw new ArgumentNullException(nameof(categoryLine));
			TapStats = tapStats ?? throw new ArgumentNullException(nameof(tapStats));
		}

		// Properties
		/// <summary>每格內容（null = 空格）。</summary>
		public IReadOnlyList<string> SlotContents { get; }
		public FridgeLineSnapshot NormalLine { get; }
		public FridgeLineSnapshot CategoryLine { get; }
		public FridgeTapStatsSnapshot TapStats { get; }

		// Public
		public FridgeLineSnapshot GetLine(FridgeLineKind line) => line == FridgeLineKind.Normal ? NormalLine : CategoryLine;
	}
}
