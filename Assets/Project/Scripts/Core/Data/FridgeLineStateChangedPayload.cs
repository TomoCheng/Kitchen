using System;
using Kitchen.Core.Fridge;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// FridgeLineStateChanged 事件 payload（技術文件 3.2 v1.0，新）：產線、狀態、倒數格索引（-1 = 無）。
	/// 由 Runtime 依 FridgeState 查詢結果發布；UI 的計時圖示只畫在倒數格（5.1）。
	/// </summary>
	public readonly struct FridgeLineStateChangedPayload
	{
		// Constants
		/// <summary>無倒數格時的 slotIndex。</summary>
		public const int NoCountdownSlot = -1;

		// Constructor
		public FridgeLineStateChangedPayload(FridgeLineKind line, FridgeLineStatus status, int countdownSlotIndex)
		{
			if (!Enum.IsDefined(typeof(FridgeLineKind), line))
			{
				throw new ArgumentOutOfRangeException(nameof(line), line, "Unknown fridge line kind.");
			}
			if (!Enum.IsDefined(typeof(FridgeLineStatus), status))
			{
				throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown fridge line status.");
			}
			if (countdownSlotIndex < NoCountdownSlot)
			{
				throw new ArgumentOutOfRangeException(nameof(countdownSlotIndex), countdownSlotIndex, "Countdown slot index must be -1 (none) or non-negative.");
			}
			// 交叉驗證：只有 Counting 代表倒數中，須指向一個格子（>= 0）；
			// 其餘非倒數狀態（NoSlots / Full / NoIngredients）沒有倒數格，slotIndex 須為 -1。
			if (status == FridgeLineStatus.Counting && countdownSlotIndex < 0)
			{
				throw new ArgumentException(
					FormattableString.Invariant($"Status '{status}' is counting and requires a countdown slot index >= 0 (got {countdownSlotIndex})."),
					nameof(countdownSlotIndex));
			}
			if (status != FridgeLineStatus.Counting && countdownSlotIndex != NoCountdownSlot)
			{
				throw new ArgumentException(
					FormattableString.Invariant($"Status '{status}' is not counting and must use countdown slot index {NoCountdownSlot} (got {countdownSlotIndex})."),
					nameof(countdownSlotIndex));
			}

			Line = line;
			Status = status;
			CountdownSlotIndex = countdownSlotIndex;
		}

		// Properties
		/// <summary>產線（普通 / 類別）。</summary>
		public FridgeLineKind Line { get; }
		/// <summary>產線狀態。</summary>
		public FridgeLineStatus Status { get; }
		/// <summary>目前倒數的格子索引；-1 = 無倒數。</summary>
		public int CountdownSlotIndex { get; }

		// Public
		public override string ToString() => $"FridgeLineStateChanged({Line}, {Status}, countdown slot {CountdownSlotIndex})";
	}
}
