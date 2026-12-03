using System;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 單一產線的倒數時間狀態（時間戳模型，T3）。不可變純資料，用於匯出 / 匯入與 UI 查詢。
	/// 時間軸：StartTime / TargetTime 是該產線的「有效時間」= now + TimeOffset（見 <see cref="FridgeState"/>）。
	/// </summary>
	public sealed class FridgeLineSnapshot
	{
		// Constructor
		/// <param name="hasCountdown">是否有進行中的倒數。false 時 startTime / targetTime 不使用（一律存為 0）。</param>
		/// <param name="startTime">目前倒數的開始時間（有效時間，秒）。</param>
		/// <param name="targetTime">目前倒數的完成時間（有效時間，秒），必須 &gt; startTime。</param>
		/// <param name="timeOffset">
		/// 該產線累積的時間偏移（秒，≥ 0）：加到這條產線的輸入秒數總和（只在產線倒數中才會加）。
		/// 包含產線因此填滿 / 停產時沒有用到的超出部分，因此大於等於、而不一定等於輸入統計的「實際減少秒數」
		/// （<see cref="FridgeTapLedger.TotalReducedSeconds"/>，那邊會扣掉未使用的超出部分，且為兩條產線的合計）。
		/// </param>
		public FridgeLineSnapshot(bool hasCountdown, double startTime, double targetTime, double timeOffset)
		{
			if (!(timeOffset >= 0d) || double.IsInfinity(timeOffset))
			{
				throw new ArgumentOutOfRangeException(nameof(timeOffset), timeOffset, "Fridge line time offset must be a finite number greater than or equal to 0.");
			}
			if (hasCountdown)
			{
				if (double.IsNaN(startTime) || double.IsInfinity(startTime))
				{
					throw new ArgumentOutOfRangeException(nameof(startTime), startTime, "Fridge line start time must be a finite number.");
				}
				if (double.IsNaN(targetTime) || double.IsInfinity(targetTime) || !(targetTime > startTime))
				{
					throw new ArgumentOutOfRangeException(nameof(targetTime), targetTime, "Fridge line target time must be a finite number greater than the start time.");
				}
			}

			HasCountdown = hasCountdown;
			StartTime = hasCountdown ? startTime : 0d;
			TargetTime = hasCountdown ? targetTime : 0d;
			TimeOffset = timeOffset;
		}

		// Properties
		public bool HasCountdown { get; }
		public double StartTime { get; }
		public double TargetTime { get; }
		public double TimeOffset { get; }

		/// <summary>沒有倒數、偏移為 0 的初始狀態（新存檔）。</summary>
		public static FridgeLineSnapshot Initial { get; } = new FridgeLineSnapshot(false, 0d, 0d, 0d);

		// Public
		public override string ToString() =>
			HasCountdown
				? FormattableString.Invariant($"FridgeLine(start={StartTime}, target={TargetTime}, offset={TimeOffset})")
				: FormattableString.Invariant($"FridgeLine(idle, offset={TimeOffset})");
	}
}
