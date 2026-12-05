using System;

namespace Kitchen.Core.Services
{
	/// <summary>
	/// 時鐘回調檢查結果（<see cref="ClockRollbackDetector.Check"/> 的回傳值）。不可變純資料，欄位皆為基本型別，方便之後寫入存檔的防作弊資料。
	/// </summary>
	public readonly struct ClockRollbackCheck : IEquatable<ClockRollbackCheck>
	{
		// Constructor
		/// <param name="isRollback">是否判定為回調（倒退秒數超過門檻）。</param>
		/// <param name="rewindSeconds">時鐘倒退的秒數（有限值 ≥ 0）；判定為回調時必須 &gt; 0。</param>
		public ClockRollbackCheck(bool isRollback, double rewindSeconds)
		{
			if (!(rewindSeconds >= 0d) || double.IsInfinity(rewindSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(rewindSeconds), rewindSeconds, "Rewind seconds must be a finite number greater than or equal to 0.");
			}
			if (isRollback && !(rewindSeconds > 0d))
			{
				throw new ArgumentOutOfRangeException(nameof(rewindSeconds), rewindSeconds, "A clock rollback must have rewind seconds greater than 0.");
			}

			IsRollback = isRollback;
			RewindSeconds = rewindSeconds;
		}

		// Properties
		/// <summary>沒有倒退（時間前進、相同、或沒有上次紀錄）。等同 default。</summary>
		public static ClockRollbackCheck None => default;

		/// <summary>是否判定為回調（倒退秒數嚴格大於門檻）。為 true 時讀檔流程應呼叫 <see cref="Fridge.FridgeState.RestartCountdowns"/> 並記防作弊旗標。</summary>
		public bool IsRollback { get; }

		/// <summary>
		/// 時鐘倒退的秒數（上次記錄的時間 − 目前時間，≥ 0）。時間前進、相同或沒有上次紀錄時為 0。
		/// 未達門檻的小幅倒退也回報實際秒數（<see cref="IsRollback"/> 為 false），是否記錄由呼叫端決定。
		/// </summary>
		public double RewindSeconds { get; }

		// Public
		public bool Equals(ClockRollbackCheck other) => IsRollback == other.IsRollback && RewindSeconds.Equals(other.RewindSeconds);

		public override bool Equals(object obj) => obj is ClockRollbackCheck other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				return (IsRollback ? 1 : 0) * 397 ^ RewindSeconds.GetHashCode();
			}
		}

		public static bool operator ==(ClockRollbackCheck left, ClockRollbackCheck right) => left.Equals(right);
		public static bool operator !=(ClockRollbackCheck left, ClockRollbackCheck right) => !left.Equals(right);

		public override string ToString() =>
			FormattableString.Invariant($"ClockRollbackCheck({(IsRollback ? "rollback" : "ok")}, rewind={RewindSeconds}s)");
	}
}
