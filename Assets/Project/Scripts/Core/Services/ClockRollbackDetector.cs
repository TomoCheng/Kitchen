using System;

namespace Kitchen.Core.Services
{
	/// <summary>
	/// 系統時鐘回調偵測（2026/12/04 定案：時鐘被往回調視為作弊；local 只做最基本偵測，真正權威留給未來 server）。
	/// 純函式：不讀時鐘、不持有狀態，相同輸入必得相同輸出。
	/// - 比較「上次記錄的時間」與「目前時間」：倒退秒數嚴格大於門檻才判定為回調（剛好等於門檻不算）。
	/// - 未達門檻的小幅倒退不判定，冰箱維持「等時間追上」的行為（見 <see cref="Fridge.FridgeState"/> 的時間模型）。
	/// - 門檻由呼叫端從設定資料（GameConfig）傳入，不寫死在此。
	/// 讀檔流程（Step 9）：FridgeState.Import → 本檢查 → 判定為回調時呼叫 <see cref="Fridge.FridgeState.RestartCountdowns"/> 並記防作弊旗標 → 第一次 Tick。
	/// </summary>
	public static class ClockRollbackDetector
	{
		// Public
		/// <summary>
		/// 檢查時鐘是否被往回調。上次記錄的時間 ≤ 0（沒有紀錄，例：新存檔、last_active == 0）時不偵測，回傳 <see cref="ClockRollbackCheck.None"/>。
		/// 參數不合法時拋 <see cref="ArgumentOutOfRangeException"/>（即使沒有紀錄也會檢查，設定錯誤不會被新存檔掩蓋）。
		/// </summary>
		/// <param name="lastRecordedTime">上次記錄的時間（Unix 秒，有限值）；≤ 0 代表沒有紀錄。</param>
		/// <param name="now">目前時間（Unix 秒，有限值）。</param>
		/// <param name="thresholdSeconds">判定門檻（秒，有限值 &gt; 0）。</param>
		public static ClockRollbackCheck Check(double lastRecordedTime, double now, double thresholdSeconds)
		{
			if (double.IsNaN(lastRecordedTime) || double.IsInfinity(lastRecordedTime))
			{
				throw new ArgumentOutOfRangeException(nameof(lastRecordedTime), lastRecordedTime, "Last recorded time must be a finite number.");
			}
			if (double.IsNaN(now) || double.IsInfinity(now))
			{
				throw new ArgumentOutOfRangeException(nameof(now), now, "Time must be a finite number.");
			}
			if (!(thresholdSeconds > 0d) || double.IsInfinity(thresholdSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(thresholdSeconds), thresholdSeconds, "Clock rollback threshold must be a finite number greater than 0.");
			}

			if (lastRecordedTime <= 0d) return ClockRollbackCheck.None;

			double rewind = lastRecordedTime - now;
			if (!(rewind > 0d)) return ClockRollbackCheck.None;
			// 兩個有限值相減仍可能溢位成無限大（只有接近 double 上限的極端輸入），以最大有限值表示，維持結果可存檔
			if (double.IsInfinity(rewind)) rewind = double.MaxValue;
			return new ClockRollbackCheck(rewind > thresholdSeconds, rewind);
		}
	}
}
