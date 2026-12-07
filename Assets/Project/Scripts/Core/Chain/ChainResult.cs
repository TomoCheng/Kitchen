using System;
using System.Collections.Generic;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// <see cref="ProductionChainState"/> 每個動作的結果：依發生順序排列的變化，以及動作是否被接受。
	/// - 每個動作都會先把生產鏈結算到 now；結算造成的變化（砧板完成、煮完…）排在動作本身的變化之前。
	/// - 被拒絕（<see cref="Accepted"/> = false）時動作本身沒有發生，但結算的變化仍在 <see cref="Changes"/> 中，呼叫端照常處理。
	/// - 變化依時間先後排列，容許微秒等級的誤差（見 <see cref="ChainChange.Time"/>：可能比已結算時刻晚至多 2 微秒、相鄰倒序至多 1 微秒）；
	///   清單順序本身才是權威的套用順序。
	/// - default(ChainResult) = 已接受、沒有任何變化（不配置記憶體，供每幀 Tick 的常見情況使用）。
	/// </summary>
	public readonly struct ChainResult
	{
		// Constructor
		internal ChainResult(IReadOnlyList<ChainChange> changes, ChainRejectReason rejectReason)
		{
			_changes = changes;
			RejectReason = rejectReason;
		}

		// Properties
		/// <summary>動作是否已執行（= <see cref="RejectReason"/> 為 None）。Tick / Tap / SetParams 恆為 true。</summary>
		public bool Accepted => RejectReason == ChainRejectReason.None;
		/// <summary>被拒絕的原因；已執行時為 <see cref="ChainRejectReason.None"/>。</summary>
		public ChainRejectReason RejectReason { get; }
		/// <summary>依發生順序排列的變化；恆不為 null。</summary>
		public IReadOnlyList<ChainChange> Changes => _changes ?? Array.Empty<ChainChange>();
		public bool HasChanges => Changes.Count > 0;

		/// <summary>碟子內容是否改變（有上碟、碟子入鍋或丟棄）——Runtime 據此發布 PrepAreaChanged。</summary>
		public bool PlateChanged
		{
			get
			{
				IReadOnlyList<ChainChange> changes = Changes;
				for (int i = 0; i < changes.Count; i++)
				{
					ChainChange c = changes[i];
					if (c.Kind == ChainChangeKind.PlateMovedToPot || c.Kind == ChainChangeKind.PlateDiscarded
						|| (c.Kind == ChainChangeKind.BoardCompleted && c.Destination == ProcessedDestination.Plate))
					{
						return true;
					}
				}
				return false;
			}
		}

		// Public
		/// <summary>是否包含某種變化。</summary>
		public bool Contains(ChainChangeKind kind)
		{
			IReadOnlyList<ChainChange> changes = Changes;
			for (int i = 0; i < changes.Count; i++)
			{
				if (changes[i].Kind == kind) return true;
			}
			return false;
		}

		public override string ToString() =>
			Accepted ? $"ChainResult(accepted, {Changes.Count} changes)" : $"ChainResult(rejected: {RejectReason}, {Changes.Count} changes)";

		// Private
		// default(ChainResult) 時為 null，由 Changes 轉成空清單
		private readonly IReadOnlyList<ChainChange> _changes;
	}
}
