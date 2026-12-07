using System;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// 工作站參數（技術文件 5.2「數值模型」；砧板與鍋子共用同一組欄位，只差數值）。不可變純資料，數值由設定資料提供。
	/// 工作量單位：0 ~ <see cref="WorkRequired"/>。被動進度 = <see cref="PassiveRate"/> × 經過秒數；每次玩家輸入 +<see cref="TapPower"/>；
	/// 累積到 WorkRequired 即完成一份。auto_tap_rate（掛機自動按鍵）尚未實作，之後另加欄位。
	/// </summary>
	public sealed class StationParams
	{
		// Constructor
		/// <param name="workRequired">完成一份的總工作量（有限值，&gt; 0）。</param>
		/// <param name="passiveRate">每秒自動進度（有限值，&gt; 0）。</param>
		/// <param name="tapPower">每次玩家輸入增加的進度（有限值，≥ 0）。</param>
		public StationParams(float workRequired, float passiveRate, float tapPower)
		{
			if (!(workRequired > 0f) || float.IsInfinity(workRequired))
			{
				throw new ArgumentOutOfRangeException(nameof(workRequired), workRequired,
					"Station work required must be a finite number greater than 0.");
			}
			if (!(passiveRate > 0f) || float.IsInfinity(passiveRate))
			{
				throw new ArgumentOutOfRangeException(nameof(passiveRate), passiveRate,
					"Station passive rate must be a finite number greater than 0.");
			}
			if (!(tapPower >= 0f) || float.IsInfinity(tapPower))
			{
				throw new ArgumentOutOfRangeException(nameof(tapPower), tapPower,
					"Station tap power must be a finite number greater than or equal to 0.");
			}

			WorkRequired = workRequired;
			PassiveRate = passiveRate;
			TapPower = tapPower;
		}

		// Properties
		/// <summary>完成一份的總工作量（&gt; 0）。</summary>
		public float WorkRequired { get; }
		/// <summary>每秒自動進度（&gt; 0，工作量 / 秒）。</summary>
		public float PassiveRate { get; }
		/// <summary>每次玩家輸入增加的進度（≥ 0，工作量）。超過當前這份所需的部分由上層決定帶到下一份或丟棄。</summary>
		public float TapPower { get; }

		/// <summary>不敲擊時完成一份所需的秒數（= WorkRequired ÷ PassiveRate，以 double 計算），恆為有限值且 &gt; 0。</summary>
		public double PassiveSeconds => (double)WorkRequired / PassiveRate;

		// Public
		public override string ToString() =>
			FormattableString.Invariant($"StationParams(work={WorkRequired}, passive={PassiveRate}/s, tap={TapPower})");
	}
}
