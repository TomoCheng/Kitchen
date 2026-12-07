using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kitchen.Core.Data;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 生產鏈狀態快照（<see cref="ProductionChainState.Export"/> / <see cref="ProductionChainState.Import"/>）。不可變純資料。
	/// Step 9 再把本快照對映到存檔 DTO（技術文件 4.4）：chain_state 的 7 個欄位（board_item、board_queue、board_progress、
	/// board_plate_bound、pot_contents、cooking、cook_progress），加上存檔頂層的 pot_area_mode（<see cref="Mode"/>）與
	/// prep_plates（<see cref="Plate"/>）。chain_state.order_remaining 屬於訂單（M4），不在本快照內。
	///
	/// 刻意**不含任何絕對時間**（沒有已結算時刻、錨點時間）：進度以工作量單位保存，讀檔時從讀檔當下的 now 重新開始。
	/// 因此離線期間不推進（R3），跨 session 的系統時鐘回調也不會讓生產鏈卡住或多算進度。
	/// 參數（工作量、速率、容量）不在快照內，由讀檔當下的設定與升級決定。
	///
	/// 建構時驗證（不合法拋 <see cref="ArgumentException"/> 系列，物件不會建立）：
	/// - 模式已定義；食材 id 不可為 null / 空白；清單不可為 null。
	/// - 進度為有限值且 ≥ 0（不檢查上限：WorkRequired 可能在兩次遊玩之間變小，匯入後的下一次 Tick 照溢出規則完成）。
	/// - 砧板閒置（BoardItem = null）⇒ 佇列為空、砧板進度為 0。
	/// - 烹調中 ⇒ 鍋內不可為空；未烹調 ⇒ 烹調進度為 0。
	/// - 0 ≤ PlateBoundCount ≤ 砧板上 + 佇列中的份數。
	/// 不檢查容量（超過容量的快照照收，見 <see cref="ProductionChainState.Import"/>），也不檢查 id 是否存在於定義資料（由讀檔流程檢查）。
	/// </summary>
	public sealed class ChainSnapshot
	{
		// Constructor
		/// <param name="mode">鍋子區模式。</param>
		/// <param name="boardItem">砧板上正在處理的食材 id；null = 砧板閒置。</param>
		/// <param name="queue">佇列中等待的食材 id（只含等待中的，不含砧板上那份；[0] 為下一份）。</param>
		/// <param name="boardProgress">砧板這一份的進度（工作量單位）。</param>
		/// <param name="potContents">鍋內食材 id（依入鍋順序）。</param>
		/// <param name="isCooking">是否烹調中。</param>
		/// <param name="cookProgress">烹調進度（工作量單位）。</param>
		/// <param name="plate">碟子上的食材 id（緊密清單）。</param>
		/// <param name="plateBoundCount">處理完成後必定上碟的份數（D2）。</param>
		public ChainSnapshot(PotAreaMode mode, string boardItem, IEnumerable<string> queue, double boardProgress,
			IEnumerable<string> potContents, bool isCooking, double cookProgress, IEnumerable<string> plate, int plateBoundCount)
		{
			if (mode != PotAreaMode.Cook && mode != PotAreaMode.Prep)
			{
				throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown pot area mode.");
			}
			if (boardItem != null && string.IsNullOrWhiteSpace(boardItem))
			{
				throw new ArgumentException("Board item must be null (idle) or a non-empty ingredient id.", nameof(boardItem));
			}
			ReadOnlyCollection<string> queueCopy = CopyIds(queue, nameof(queue));
			ReadOnlyCollection<string> potCopy = CopyIds(potContents, nameof(potContents));
			ReadOnlyCollection<string> plateCopy = CopyIds(plate, nameof(plate));
			CheckProgress(boardProgress, nameof(boardProgress));
			CheckProgress(cookProgress, nameof(cookProgress));

			if (boardItem == null)
			{
				if (queueCopy.Count > 0)
				{
					throw new ArgumentException("Queue must be empty when the board is idle (board item is null).", nameof(queue));
				}
				if (boardProgress != 0d)
				{
					throw new ArgumentException("Board progress must be 0 when the board is idle (board item is null).", nameof(boardProgress));
				}
			}
			if (isCooking && potCopy.Count == 0)
			{
				throw new ArgumentException("Pot contents must not be empty while cooking.", nameof(potContents));
			}
			if (!isCooking && cookProgress != 0d)
			{
				throw new ArgumentException("Cook progress must be 0 when not cooking.", nameof(cookProgress));
			}
			int boardAndQueue = (boardItem != null ? 1 : 0) + queueCopy.Count;
			if (plateBoundCount < 0 || plateBoundCount > boardAndQueue)
			{
				throw new ArgumentOutOfRangeException(nameof(plateBoundCount), plateBoundCount,
					$"Plate bound count must be in [0, {boardAndQueue}] (board + queue portions).");
			}

			Mode = mode;
			BoardItem = boardItem;
			Queue = queueCopy;
			BoardProgress = boardProgress;
			PotContents = potCopy;
			IsCooking = isCooking;
			CookProgress = cookProgress;
			Plate = plateCopy;
			PlateBoundCount = plateBoundCount;
		}

		// Properties
		public PotAreaMode Mode { get; }
		/// <summary>砧板上正在處理的食材 id；null = 砧板閒置。</summary>
		public string BoardItem { get; }
		/// <summary>佇列中等待的食材 id（只含等待中的）。</summary>
		public IReadOnlyList<string> Queue { get; }
		/// <summary>砧板這一份的進度（工作量單位，≥ 0）。</summary>
		public double BoardProgress { get; }
		/// <summary>鍋內食材 id。</summary>
		public IReadOnlyList<string> PotContents { get; }
		public bool IsCooking { get; }
		/// <summary>烹調進度（工作量單位，≥ 0；未烹調時 0）。</summary>
		public double CookProgress { get; }
		/// <summary>碟子上的食材 id（緊密清單）。</summary>
		public IReadOnlyList<string> Plate { get; }
		/// <summary>處理完成後必定上碟的份數（D2）。</summary>
		public int PlateBoundCount { get; }

		// Public
		/// <summary>空的生產鏈（新存檔）：砧板閒置、鍋與碟子皆空、未烹調。</summary>
		public static ChainSnapshot Initial(PotAreaMode mode) =>
			new ChainSnapshot(mode, null, Array.Empty<string>(), 0d, Array.Empty<string>(), false, 0d, Array.Empty<string>(), 0);

		public override string ToString() =>
			FormattableString.Invariant(
				$"ChainSnapshot({Mode}, board={BoardItem ?? "idle"}@{BoardProgress}, queue {Queue.Count}, pot {PotContents.Count}{(IsCooking ? FormattableString.Invariant($" cooking@{CookProgress}") : "")}, plate {Plate.Count}, bound {PlateBoundCount})");

		// Private
		private static ReadOnlyCollection<string> CopyIds(IEnumerable<string> ids, string paramName)
		{
			if (ids == null) throw new ArgumentNullException(paramName);

			// 防禦性複製，避免外部持有的集合被修改後影響本物件
			var list = new List<string>(ids);
			for (int i = 0; i < list.Count; i++)
			{
				if (string.IsNullOrWhiteSpace(list[i]))
				{
					throw new ArgumentException($"{paramName}[{i}] must be a non-empty ingredient id.", paramName);
				}
			}
			return new ReadOnlyCollection<string>(list);
		}

		private static void CheckProgress(double progress, string paramName)
		{
			if (!(progress >= 0d) || double.IsInfinity(progress))
			{
				throw new ArgumentOutOfRangeException(paramName, progress, "Progress must be a finite number greater than or equal to 0.");
			}
		}
	}
}
