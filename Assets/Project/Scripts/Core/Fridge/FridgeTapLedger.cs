using System;
using System.Collections.Generic;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 冰箱輸入統計帳本（純資料，不做任何判定或限制）。供統計顯示（最近一分鐘輸入次數、生涯減少秒數）
	/// 與之後的防作弊分析使用。
	/// - 生涯總輸入次數、生涯實際減少秒數：累加值。
	/// - 最近輸入時間：固定容量的環形緩衝，超過容量時丟棄最舊的；容量由設定資料提供。
	///   容量需大於「時間窗內可能的最大輸入次數」，查詢結果才精確；超過時查詢結果會被容量截斷（= 至少這麼多次）。
	/// </summary>
	public sealed class FridgeTapLedger
	{
		// Constructor
		/// <param name="recentCapacity">最近輸入時間的保存筆數（&gt; 0）。</param>
		public FridgeTapLedger(int recentCapacity)
		{
			if (recentCapacity <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(recentCapacity), recentCapacity, "Recent tap capacity must be greater than 0.");
			}

			_recent = new double[recentCapacity];
		}

		// Properties
		public int RecentCapacity => _recent.Length;
		/// <summary>生涯總輸入次數（每次 Tap 呼叫 +1，不論當下是否有產線在倒數）。</summary>
		public long TotalTaps { get; private set; }
		/// <summary>
		/// 生涯實際減少的產線秒數（各產線分別計算後加總：兩條產線同時倒數時，一次輸入計 2 × TapSeconds）。
		/// 只計入正在倒數的產線；輸入讓產線填滿或停產時，超出的部分不計入（那部分沒有換到產出）。
		/// </summary>
		public double TotalReducedSeconds { get; private set; }
		/// <summary>目前保存的最近輸入筆數（≤ RecentCapacity）。</summary>
		public int RecentCount => _count;

		// Public
		/// <summary>記錄一次輸入。</summary>
		/// <param name="now">輸入時間（與 FridgeState 相同時間軸）。</param>
		/// <param name="reducedSeconds">這次輸入實際減少的產線秒數（≥ 0）。</param>
		public void Record(double now, double reducedSeconds)
		{
			if (double.IsNaN(now) || double.IsInfinity(now))
			{
				throw new ArgumentOutOfRangeException(nameof(now), now, "Tap time must be a finite number.");
			}
			if (!(reducedSeconds >= 0d) || double.IsInfinity(reducedSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(reducedSeconds), reducedSeconds, "Reduced seconds must be a finite number greater than or equal to 0.");
			}

			TotalTaps++;
			TotalReducedSeconds += reducedSeconds;
			Push(now);
		}

		/// <summary>
		/// 計算時間窗 (now − windowSeconds, now] 內的輸入次數（例：windowSeconds = 60 → 最近一分鐘）。
		/// 時間晚於 now 的紀錄（時鐘倒退）不計入。結果最多為 RecentCount。
		/// </summary>
		public int CountTapsInWindow(double now, double windowSeconds)
		{
			if (double.IsNaN(now) || double.IsInfinity(now))
			{
				throw new ArgumentOutOfRangeException(nameof(now), now, "Query time must be a finite number.");
			}
			if (!(windowSeconds >= 0d) || double.IsInfinity(windowSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(windowSeconds), windowSeconds, "Window must be a finite number greater than or equal to 0.");
			}

			double from = now - windowSeconds;
			int result = 0;
			for (int i = 0; i < _count; i++)
			{
				double t = _recent[i];
				if (t > from && t <= now) result++;
			}
			return result;
		}

		/// <summary>最近輸入時間（由舊到新，複本）。</summary>
		public IReadOnlyList<double> GetRecentTapTimes()
		{
			var list = new double[_count];
			int oldest = (_head - _count + _recent.Length) % _recent.Length;
			for (int i = 0; i < _count; i++) list[i] = _recent[(oldest + i) % _recent.Length];
			return list;
		}

		public FridgeTapStatsSnapshot Export() => new FridgeTapStatsSnapshot(TotalTaps, TotalReducedSeconds, GetRecentTapTimes());

		/// <summary>匯入統計。最近輸入筆數超過容量時（例：設定調小）只保留最新的 RecentCapacity 筆。</summary>
		public void Import(FridgeTapStatsSnapshot snapshot)
		{
			if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

			TotalTaps = snapshot.TotalTaps;
			TotalReducedSeconds = snapshot.TotalReducedSeconds;
			_head = 0;
			_count = 0;
			IReadOnlyList<double> times = snapshot.RecentTapTimes;
			for (int i = Math.Max(0, times.Count - _recent.Length); i < times.Count; i++) Push(times[i]);
		}

		// Private
		private readonly double[] _recent;
		// 下一筆寫入位置
		private int _head;
		private int _count;

		private void Push(double time)
		{
			_recent[_head] = time;
			_head = (_head + 1) % _recent.Length;
			if (_count < _recent.Length) _count++;
		}
	}
}
