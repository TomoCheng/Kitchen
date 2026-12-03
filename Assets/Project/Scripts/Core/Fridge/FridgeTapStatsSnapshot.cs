using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kitchen.Core.Fridge
{
	/// <summary>冰箱輸入統計快照（<see cref="FridgeTapLedger"/> 的匯出 / 匯入格式）。不可變純資料。</summary>
	public sealed class FridgeTapStatsSnapshot
	{
		// Constructor
		/// <param name="totalTaps">生涯總輸入次數（≥ 0）。</param>
		/// <param name="totalReducedSeconds">生涯實際減少的產線秒數（≥ 0，有限值）。</param>
		/// <param name="recentTapTimes">最近的輸入時間（呼叫端的 now，由舊到新），筆數不得超過 totalTaps。</param>
		public FridgeTapStatsSnapshot(long totalTaps, double totalReducedSeconds, IEnumerable<double> recentTapTimes)
		{
			if (totalTaps < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(totalTaps), totalTaps, "Total taps must not be negative.");
			}
			if (!(totalReducedSeconds >= 0d) || double.IsInfinity(totalReducedSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(totalReducedSeconds), totalReducedSeconds, "Total reduced seconds must be a finite number greater than or equal to 0.");
			}
			if (recentTapTimes == null) throw new ArgumentNullException(nameof(recentTapTimes));

			var times = new List<double>(recentTapTimes);
			for (int i = 0; i < times.Count; i++)
			{
				if (double.IsNaN(times[i]) || double.IsInfinity(times[i]))
				{
					throw new ArgumentException($"Recent tap time {i} must be a finite number.", nameof(recentTapTimes));
				}
			}
			if (times.Count > totalTaps)
			{
				throw new ArgumentException($"Recent tap count ({times.Count}) must not exceed total taps ({totalTaps}).", nameof(recentTapTimes));
			}

			TotalTaps = totalTaps;
			TotalReducedSeconds = totalReducedSeconds;
			RecentTapTimes = new ReadOnlyCollection<double>(times);
		}

		// Properties
		public long TotalTaps { get; }
		public double TotalReducedSeconds { get; }
		/// <summary>最近的輸入時間（由舊到新）。</summary>
		public IReadOnlyList<double> RecentTapTimes { get; }

		/// <summary>全新統計（新存檔）。</summary>
		public static FridgeTapStatsSnapshot Empty { get; } = new FridgeTapStatsSnapshot(0, 0d, Array.Empty<double>());
	}
}
