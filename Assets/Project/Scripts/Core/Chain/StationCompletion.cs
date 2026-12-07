using System;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 工作站完成一份的結果（<see cref="StationProgress.TryComplete"/>）：完成的時刻，以及在該時刻已超出的工作量。
	/// 上層決定溢出的去留：
	/// - 帶到下一份：<c>Start(completion.Time, completion.OverflowWork)</c>。被動推進多出的時間會因為下一份從 <see cref="Time"/>（早於 now）開始而自然帶過去；
	///   敲擊多出的工作量由 <see cref="OverflowWork"/> 帶過去。兩者都帶 = 下一份在 now 的進度恰為「這份完成後多出的全部進度」。
	/// - 丟棄：不呼叫 Start（站保持閒置）。
	/// </summary>
	public readonly struct StationCompletion : IEquatable<StationCompletion>
	{
		// Constructor
		public StationCompletion(double time, double overflowWork)
		{
			Time = time;
			OverflowWork = overflowWork;
		}

		// Properties
		/// <summary>完成時刻（與呼叫端傳入的 now 同一時間軸）。被動完成 = 進度剛好到達所需工作量的時刻；敲擊完成 = 該次敲擊的時刻。</summary>
		public double Time { get; }
		/// <summary>完成時刻已超出所需工作量的部分（≥ 0，工作量單位；被動完成時為 0，敲擊溢出時 &gt; 0）。</summary>
		public double OverflowWork { get; }

		// Public
		public bool Equals(StationCompletion other) => Time.Equals(other.Time) && OverflowWork.Equals(other.OverflowWork);
		public override bool Equals(object obj) => obj is StationCompletion other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				return Time.GetHashCode() * 397 ^ OverflowWork.GetHashCode();
			}
		}

		public static bool operator ==(StationCompletion left, StationCompletion right) => left.Equals(right);
		public static bool operator !=(StationCompletion left, StationCompletion right) => !left.Equals(right);

		public override string ToString() => FormattableString.Invariant($"StationCompletion(t={Time}, overflow={OverflowWork})");
	}
}
