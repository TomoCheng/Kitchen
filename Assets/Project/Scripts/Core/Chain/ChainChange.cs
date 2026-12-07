using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kitchen.Core.Data;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 生產鏈的一筆變化（<see cref="ChainResult.Changes"/> 的元素）。不可變純資料，只帶可序列化的值（食材 id、索引、模式），不帶物件引用。
	/// 各欄位只在對應的 <see cref="Kind"/> 有意義（見 <see cref="ChainChangeKind"/>）；不適用的欄位為預設值
	/// （ItemId = null、Index = -1、Items = 空清單、Destination = Pot、Mode = Cook）。
	/// </summary>
	public readonly struct ChainChange
	{
		// Constructor
		private ChainChange(ChainChangeKind kind, double time, string itemId, ProcessedDestination destination, int index,
			IReadOnlyList<string> items, PotAreaMode mode)
		{
			Kind = kind;
			Time = time;
			ItemId = itemId;
			Destination = destination;
			Index = index;
			_items = items;
			Mode = mode;
		}

		// Properties
		public ChainChangeKind Kind { get; }
		/// <summary>
		/// 變化發生的時刻（與呼叫端傳入的 now 同一時間軸）。結算產生的變化為其實際發生時刻（例：砧板完成時刻，可能早於 now）；
		/// 動作本身的變化為動作的結算時刻（<see cref="ProductionChainState.SettledTime"/>）。同一結果內依時間先後排列。
		/// 容差：完成判定容許 1 微秒的捨入誤差，因此 Time 可能比 SettledTime 晚至多 2 微秒，
		/// 同刻視同的砧板完成與煮完之間也可能倒序至多 1 微秒（先砧板）。Runtime 以 Time − now 計算動畫延遲時請夾到 ≤ 0。
		/// </summary>
		public double Time { get; }
		/// <summary>食材 id（Enqueued / BoardStarted / BoardCompleted / PlateMovedToPot / PlateDiscarded）。</summary>
		public string ItemId { get; }
		/// <summary>砧板完成的去向（BoardCompleted）。</summary>
		public ProcessedDestination Destination { get; }
		/// <summary>
		/// 位置：BoardCompleted = 加入後在 PotContents / Plate 的索引（依 Destination）；PlateMovedToPot / PlateDiscarded = 移除前在 Plate 的索引。其餘為 -1。
		/// </summary>
		public int Index { get; }
		/// <summary>食材清單（CookStarted = 開煮時的鍋內內容、CookCompleted = 煮掉的內容；複本，不會再變動）。其餘為空清單。</summary>
		public IReadOnlyList<string> Items => _items ?? Array.Empty<string>();
		/// <summary>新模式（ModeChanged）。</summary>
		public PotAreaMode Mode { get; }

		// Public
		public override string ToString()
		{
			switch (Kind)
			{
				case ChainChangeKind.BoardCompleted:
					return FormattableString.Invariant($"{Kind}({ItemId} -> {Destination}[{Index}], t={Time})");
				case ChainChangeKind.PlateMovedToPot:
				case ChainChangeKind.PlateDiscarded:
					return FormattableString.Invariant($"{Kind}({ItemId}, plate[{Index}], t={Time})");
				case ChainChangeKind.CookStarted:
				case ChainChangeKind.CookCompleted:
					return FormattableString.Invariant($"{Kind}([{string.Join(", ", Items)}], t={Time})");
				case ChainChangeKind.ModeChanged:
					return FormattableString.Invariant($"{Kind}({Mode}, t={Time})");
				default:
					return FormattableString.Invariant($"{Kind}({ItemId}, t={Time})");
			}
		}

		// Internal（只由 ProductionChainState 建立）
		internal static ChainChange Enqueued(string itemId, double time) =>
			new ChainChange(ChainChangeKind.Enqueued, time, itemId, default, -1, null, default);

		internal static ChainChange BoardStarted(string itemId, double time) =>
			new ChainChange(ChainChangeKind.BoardStarted, time, itemId, default, -1, null, default);

		internal static ChainChange BoardCompleted(string itemId, ProcessedDestination destination, int index, double time) =>
			new ChainChange(ChainChangeKind.BoardCompleted, time, itemId, destination, index, null, default);

		internal static ChainChange PlateMovedToPot(string itemId, int plateIndex, double time) =>
			new ChainChange(ChainChangeKind.PlateMovedToPot, time, itemId, default, plateIndex, null, default);

		internal static ChainChange PlateDiscarded(string itemId, int plateIndex, double time) =>
			new ChainChange(ChainChangeKind.PlateDiscarded, time, itemId, default, plateIndex, null, default);

		internal static ChainChange CookStarted(IEnumerable<string> items, double time) =>
			new ChainChange(ChainChangeKind.CookStarted, time, null, default, -1, Copy(items), default);

		internal static ChainChange CookCompleted(IEnumerable<string> items, double time) =>
			new ChainChange(ChainChangeKind.CookCompleted, time, null, default, -1, Copy(items), default);

		internal static ChainChange ModeChanged(PotAreaMode mode, double time) =>
			new ChainChange(ChainChangeKind.ModeChanged, time, null, default, -1, null, mode);

		// Private
		// default(ChainChange) 時為 null，由 Items 轉成空清單
		private readonly IReadOnlyList<string> _items;

		private static IReadOnlyList<string> Copy(IEnumerable<string> items) => new ReadOnlyCollection<string>(new List<string>(items));
	}
}
