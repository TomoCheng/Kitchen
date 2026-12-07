using System;
using Kitchen.Core.Data;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 工作站的工作進度（技術文件 5.2 狀態機：Idle → Working → Done → Idle；砧板與鍋子共用）。純 C#，不依賴 Unity，不發 EventBus。
	///
	/// 數值模型：工作量單位 0 ~ WorkRequired。被動進度 = PassiveRate × 經過秒數；每次玩家輸入 +TapPower；進度 ≥ WorkRequired 即完成一份。
	///
	/// 時間模型（錨點，避免每幀累加的誤差，與冰箱 T3 同一思路）：
	/// - Core 不讀時鐘，所有時間由呼叫端傳入 now（秒，double）。
	/// - 進度以「錨點」表示：progress(now) = AnchorWork + PassiveRate × max(0, now − AnchorTime)。
	///   只有開始、敲擊、換參數會移動錨點；單純的時間經過（Tick）不改任何欄位，所以一次大跨度與多次小跨度的結果完全相同（幀率無關）。
	/// - 完成時刻以時間點計算：CompletionTime = AnchorTime + max(0, WorkRequired − AnchorWork) ÷ PassiveRate。
	/// - 時間倒退（now &lt; AnchorTime）：進度停在 AnchorWork（不產生負進度），錨點不往回移，等時間追上——倒退掉的時間不會被折算為進度。
	///
	/// 溢出（D3）：<see cref="TryComplete"/> 回傳完成時刻與該時刻已超出的工作量，站回到閒置；由上層決定帶到下一份
	/// （<c>Start(completion.Time, completion.OverflowWork)</c>）或丟棄（不再 Start）。溢出量 ≥ WorkRequired 時，下一份一開始就已到期，可連續完成。
	///
	/// 閒置的站不吃敲擊、不預存（R5）：<see cref="Tap"/> 在閒置時不做任何事。
	/// 參數不合法時拋 <see cref="ArgumentOutOfRangeException"/> / <see cref="ArgumentNullException"/>（狀態不變）。
	/// </summary>
	public sealed class StationProgress
	{
		// Constructor
		public StationProgress(StationParams parameters)
		{
			_params = parameters ?? throw new ArgumentNullException(nameof(parameters));
		}

		// Properties
		/// <summary>目前參數。以 <see cref="SetParams"/> 替換（會先把進度結算到替換時刻）。</summary>
		public StationParams Params => _params;

		/// <summary>是否正在處理一份（Working）；false = 閒置（Idle）。</summary>
		public bool IsWorking { get; private set; }

		/// <summary>錨點時間：最後一次開始 / 敲擊 / 換參數的時刻（閒置時為 0）。</summary>
		public double AnchorTime { get; private set; }

		/// <summary>錨點時的工作量（≥ 0，可能 ≥ WorkRequired：敲擊溢出、尚未呼叫 <see cref="TryComplete"/>；閒置時為 0）。</summary>
		public double AnchorWork { get; private set; }

		/// <summary>
		/// 依目前錨點、只靠被動推進時完成的時刻（≥ AnchorTime；錨點時已達標則 = AnchorTime）。閒置時為 <see cref="double.PositiveInfinity"/>。
		/// </summary>
		public double CompletionTime => IsWorking ? AnchorTime + RemainingWorkAtAnchor() / _params.PassiveRate : double.PositiveInfinity;

		// Public
		/// <summary>now 時的進度（工作量，夾在 0 ~ WorkRequired；閒置時為 0）。</summary>
		public double GetProgress(double now)
		{
			CheckTime(now);
			if (!IsWorking) return 0d;

			double work = WorkAt(now);
			double required = _params.WorkRequired;
			return work < 0d ? 0d : work > required ? required : work;
		}

		/// <summary>now 時的完成比例（0 ~ 1，供進度條；閒置時為 0）。</summary>
		public double GetRatio(double now) => GetProgress(now) / _params.WorkRequired;

		/// <summary>
		/// 從 now 起只靠被動推進、到完成還需的秒數（≥ 0；閒置或已到期時為 0）。
		/// 時間倒退時包含「等時間追上錨點」的部分（= CompletionTime − now）。
		/// </summary>
		public double GetSecondsToComplete(double now)
		{
			CheckTime(now);
			if (!IsWorking) return 0d;

			double seconds = CompletionTime - now;
			return seconds > 0d ? seconds : 0d;
		}

		/// <summary>在 now 時是否已到期（正在處理且完成時刻 ≤ now，容許 <see cref="CompletionEpsilon"/> 的捨入誤差）。</summary>
		public bool IsDue(double now)
		{
			CheckTime(now);
			return IsWorking && CompletionTime <= now + CompletionEpsilon;
		}

		/// <summary>
		/// 開始處理一份（Idle → Working）。錨點 = (now, initialWork)。
		/// initialWork 用來帶入上一份的溢出（見 <see cref="StationCompletion"/>）；≥ WorkRequired 時一開始就已到期。
		/// 已在處理中時拋 <see cref="InvalidOperationException"/>（狀態不變）。
		/// </summary>
		/// <param name="now">開始時刻（有限值）。</param>
		/// <param name="initialWork">起始工作量（有限值，≥ 0）。</param>
		public void Start(double now, double initialWork = 0d)
		{
			CheckTime(now);
			if (!(initialWork >= 0d) || double.IsInfinity(initialWork))
			{
				throw new ArgumentOutOfRangeException(nameof(initialWork), initialWork, "Initial work must be a finite number greater than or equal to 0.");
			}
			if (IsWorking)
			{
				throw new InvalidOperationException("Station is already working; complete the current portion before starting another.");
			}

			IsWorking = true;
			AnchorTime = now;
			AnchorWork = initialWork;
		}

		/// <summary>
		/// 一次玩家輸入：正在處理時，先把錨點移到 now（時間倒退時錨點不動），再加上 TapPower。
		/// 閒置時不做任何事、不預存（R5）。不會自行完成：超過 WorkRequired 的部分留在 AnchorWork，由 <see cref="TryComplete"/> 結算為溢出。
		/// </summary>
		/// <returns>這一下是否作用在本站（= 呼叫時 <see cref="IsWorking"/>）。</returns>
		public bool Tap(double now)
		{
			CheckTime(now);
			if (!IsWorking) return false;

			Rebase(now);
			AnchorWork += _params.TapPower;
			return true;
		}

		/// <summary>
		/// 若在 now 時已到期，完成這一份：回傳完成時刻與該時刻已超出的工作量，站回到閒置（Working → Done → Idle）。
		/// 未到期或閒置時回傳 false（狀態不變）。溢出的去留由上層決定（見 <see cref="StationCompletion"/>）。
		/// </summary>
		public bool TryComplete(double now, out StationCompletion completion)
		{
			if (!IsDue(now))
			{
				completion = default;
				return false;
			}

			double overflow = AnchorWork - _params.WorkRequired;
			completion = new StationCompletion(CompletionTime, overflow > 0d ? overflow : 0d);
			Reset();
			return true;
		}

		/// <summary>回到閒置並捨棄目前這一份的進度（不完成、不回傳溢出）。供讀檔重建狀態使用；參數不變。</summary>
		public void Reset()
		{
			IsWorking = false;
			AnchorTime = 0d;
			AnchorWork = 0d;
		}

		/// <summary>
		/// 替換參數（升級或調試面板）。正在處理時先把進度結算到 now（舊速率），再換參數：
		/// - 只換速率 / 敲擊量時，已完成的工作量不變，之後以新速率推進；
		/// - WorkRequired 改變時保留已完成的比例（同冰箱換速度等級的規則；例：100 中完成 40，換成 50 → 20），
		///   因此換參數本身不會讓這一份瞬間完成。
		/// 時間倒退時錨點不往回移（同 <see cref="Tap"/>）。
		/// </summary>
		public void SetParams(StationParams parameters, double now)
		{
			if (parameters == null) throw new ArgumentNullException(nameof(parameters));
			CheckTime(now);

			if (IsWorking)
			{
				Rebase(now);
				float oldRequired = _params.WorkRequired;
				float newRequired = parameters.WorkRequired;
				if (oldRequired != newRequired)
				{
					AnchorWork = AnchorWork / oldRequired * newRequired;
				}
			}
			_params = parameters;
		}

		// Private
		/// <summary>
		/// 完成判定的時間容差（秒）：Unix 秒量級（約 1.7e9）下 double 的解析度約 2.4e-7 秒，取 1 微秒吸收捨入誤差（與冰箱相同）。
		/// </summary>
		internal const double CompletionEpsilon = 1e-6;

		/// <summary>
		/// 剩餘工作量的相對容差：參數是 float，換成 double 累加時會有表示誤差（float 相對精度約 6e-8；例：3 × 0.1f 以 double 加總小於 0.3f），
		/// 不應讓「剛好完成」變成差一點點。取 WorkRequired 的百萬分之一（100 工作量 → 0.0001，遠小於任何可感知的進度）。
		/// </summary>
		private const double WorkEpsilonRatio = 1e-6;

		private StationParams _params;

		/// <summary>錨點時距離完成還差的工作量（≥ 0；差距在容差內視為 0）。</summary>
		private double RemainingWorkAtAnchor()
		{
			double required = _params.WorkRequired;
			double remaining = required - AnchorWork;
			return remaining <= required * WorkEpsilonRatio ? 0d : remaining;
		}

		/// <summary>now 時的工作量（未夾上限；時間倒退時 = AnchorWork）。</summary>
		private double WorkAt(double now)
		{
			double elapsed = now - AnchorTime;
			return elapsed > 0d ? AnchorWork + _params.PassiveRate * elapsed : AnchorWork;
		}

		/// <summary>把錨點移到 now（只往前移；時間倒退時不動，倒退掉的時間不折算為進度）。</summary>
		private void Rebase(double now)
		{
			if (now <= AnchorTime) return;

			AnchorWork = WorkAt(now);
			AnchorTime = now;
		}

		private static void CheckTime(double now)
		{
			if (double.IsNaN(now) || double.IsInfinity(now))
			{
				throw new ArgumentOutOfRangeException(nameof(now), now, "Time must be a finite number.");
			}
		}
	}
}
