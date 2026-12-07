using System;
using Kitchen.Core.Data;
using Kitchen.Core.Services;
using UnityEngine;

namespace Kitchen.Data
{
	/// <summary>
	/// 全域遊戲常數（技術文件 2.3、5.1、5.2、5.7、5.11）。集中一份，供 Inspector 與調試面板（5.10）即時調整。
	/// 此 SO 是 View 側資產：Game.Core 不引用本類別，也不依賴 ScriptableObject；
	/// Core 只透過 <see cref="ToFridgeParams"/>、<see cref="ToChainParams"/>、<see cref="CreateIdentity"/> 等轉換後的純資料使用這些值。
	/// 調試面板之後改的就是同一份 config，改完重新呼叫轉換方法取得新的 Core 參數即可。
	/// 時鐘回調門檻（<see cref="ClockRollbackThresholdSeconds"/>；交接計畫 v0.2 §6.1-5 於 2026/12/04 定案）是單一純量，
	/// 由 Runtime 於讀檔（技術文件 5.7）時直接傳給 Core 的偵測純函式，不另設轉換方法。
	/// </summary>
	[CreateAssetMenu(fileName = "GameConfig", menuName = "Kitchen/Game Config")]
	public sealed class GameConfig : ScriptableObject
	{
		// Properties
		/// <summary>每條產線產出 1 個的基礎秒數（&gt; 0，產線模型，企劃書 3.1）＝ 冰箱速度 0 級時的實際倒數時間。</summary>
		public float ProduceIntervalSeconds => _produceIntervalSeconds;
		/// <summary>每升一級 fridge_speed 的加速比例（≥ 0，0.05 = 每級 +5%）。</summary>
		public float SpeedBonusPerLevel => _speedBonusPerLevel;
		/// <summary>每次玩家輸入讓每條正在倒數的產線剩餘時間減少的秒數（≥ 0，不受速度倍率影響；企劃書 3.1）。</summary>
		public float TapSeconds => _tapSeconds;
		/// <summary>冰箱輸入統計保存的最近輸入時間筆數（&gt; 0，傳給 FridgeState 建構子的 recentTapCapacity）。</summary>
		public int RecentTapCapacity => _recentTapCapacity;
		/// <summary>冰箱初始格數（5.1：12）；讀檔時 fridge_capacity &lt;= 0 以此補值（5.7）。</summary>
		public int InitialSlotCount => _initialSlotCount;
		/// <summary>冰箱格子欄數（5.1：3）。</summary>
		public int SlotColumns => _slotColumns;
		/// <summary>冰箱格子列數，由 InitialSlotCount / SlotColumns 推得（5.1：4）。SlotColumns 非正值時回傳 0。</summary>
		public int SlotRows => _slotColumns > 0 ? _initialSlotCount / _slotColumns : 0;
		/// <summary>暱稱未設定時的預設顯示名稱（5.11 IPlayerIdentity）。</summary>
		public string DefaultNickname => _defaultNickname;
		/// <summary>
		/// 時鐘回調門檻秒數（有限值且 &gt; 0，起測 60）。上次記錄時間比目前時間晚超過此秒數，視為系統時鐘被往回調：
		/// 產線從當下重新倒數並記防作弊旗標；未超過此值的倒退照常等時間追上（技術文件 5.1、5.7）。
		/// </summary>
		public float ClockRollbackThresholdSeconds => _clockRollbackThresholdSeconds;

		// Public
		/// <summary>
		/// 轉成 Core 的 <see cref="FridgeParams"/>。值不合法時由 FridgeParams 建構子拋
		/// <see cref="ArgumentOutOfRangeException"/>（fail fast，不默默修正數值）。
		/// </summary>
		public FridgeParams ToFridgeParams()
		{
			return new FridgeParams(_produceIntervalSeconds, _speedBonusPerLevel, _tapSeconds);
		}

		/// <summary>
		/// 轉成砧板的 Core <see cref="StationParams"/>（技術文件 5.2）。值不合法時由 StationParams 建構子拋
		/// <see cref="ArgumentOutOfRangeException"/>（fail fast，不默默修正數值）。
		/// </summary>
		public StationParams ToBoardParams()
		{
			return new StationParams(_boardWorkRequired, _boardPassiveRate, _boardTapPower);
		}

		/// <summary>
		/// 轉成鍋子的 Core <see cref="StationParams"/>（技術文件 5.2）。值不合法時由 StationParams 建構子拋
		/// <see cref="ArgumentOutOfRangeException"/>（fail fast，不默默修正數值）。
		/// </summary>
		public StationParams ToPotParams()
		{
			return new StationParams(_potWorkRequired, _potPassiveRate, _potTapPower);
		}

		/// <summary>
		/// 轉成 Core 的 <see cref="ProductionChainParams"/>（砧板 + 鍋子 + 鍋容量 / 統一上限）。
		/// 任一值不合法時由 StationParams / ProductionChainParams 建構子拋 <see cref="ArgumentOutOfRangeException"/>
		/// （fail fast，不默默修正數值）。
		/// </summary>
		public ProductionChainParams ToChainParams()
		{
			return new ProductionChainParams(ToBoardParams(), ToPotParams(), _potCapacity);
		}

		/// <summary>
		/// 以存檔中的暱稱建立 Core 的 <see cref="LocalPlayerIdentity"/>；savedNickname 為 null / 空白時回退為 DefaultNickname。
		/// DefaultNickname 空白時由 LocalPlayerIdentity 建構子拋 <see cref="ArgumentException"/>。
		/// </summary>
		public LocalPlayerIdentity CreateIdentity(string savedNickname)
		{
			return new LocalPlayerIdentity(savedNickname, _defaultNickname);
		}

		// Unity
		private void OnValidate()
		{
			// 只警告、不拋例外：OnValidate 在 Inspector 編輯中途也會被呼叫，拋例外會干擾編輯
			bool fridgeBasicValid = true;
			if (!(_produceIntervalSeconds > 0f) || float.IsInfinity(_produceIntervalSeconds))
			{
				Debug.LogWarning($"[GameConfig] Produce interval must be a finite number greater than 0 (current: {_produceIntervalSeconds}).", this);
				fridgeBasicValid = false;
			}
			if (!(_speedBonusPerLevel >= 0f) || float.IsInfinity(_speedBonusPerLevel))
			{
				Debug.LogWarning($"[GameConfig] Speed bonus per level must be a finite number >= 0 (current: {_speedBonusPerLevel}).", this);
				fridgeBasicValid = false;
			}
			if (!(_tapSeconds >= 0f) || float.IsInfinity(_tapSeconds))
			{
				Debug.LogWarning($"[GameConfig] Tap seconds must be a finite number >= 0 (current: {_tapSeconds}).", this);
				fridgeBasicValid = false;
			}
			if (_recentTapCapacity < 1)
			{
				Debug.LogWarning($"[GameConfig] Recent tap capacity must be at least 1 (current: {_recentTapCapacity}).", this);
			}
			if (_initialSlotCount <= 0)
			{
				Debug.LogWarning($"[GameConfig] Initial slot count must be greater than 0 (current: {_initialSlotCount}).", this);
			}
			if (_slotColumns <= 0)
			{
				Debug.LogWarning($"[GameConfig] Slot columns must be greater than 0 (current: {_slotColumns}).", this);
			}
			else if (_initialSlotCount % _slotColumns != 0)
			{
				Debug.LogWarning($"[GameConfig] Initial slot count ({_initialSlotCount}) must be divisible by slot columns ({_slotColumns}).", this);
			}
			// 兩站都要檢查並各自警告，不可用 && 短路
			bool boardBasicValid = WarnIfStationInvalid("Board", _boardWorkRequired, _boardPassiveRate, _boardTapPower);
			bool potBasicValid = WarnIfStationInvalid("Pot", _potWorkRequired, _potPassiveRate, _potTapPower);
			bool potCapacityValid = true;
			if (_potCapacity < 1)
			{
				Debug.LogWarning($"[GameConfig] Pot capacity must be at least 1 (current: {_potCapacity}).", this);
				potCapacityValid = false;
			}
			if (string.IsNullOrWhiteSpace(_defaultNickname))
			{
				Debug.LogWarning("[GameConfig] Default nickname must not be empty.", this);
			}
			if (!(_clockRollbackThresholdSeconds > 0f) || float.IsInfinity(_clockRollbackThresholdSeconds))
			{
				Debug.LogWarning($"[GameConfig] Clock rollback threshold must be a finite number greater than 0 (current: {_clockRollbackThresholdSeconds}).", this);
			}

			// 基本檢查都通過時，才以 Core 的實際規則補抓極端等級下的溢位 / 下溢，確保執行期 ToFridgeParams 不會失敗；
			// 基本檢查失敗時上面已警告過，不再讓建構子重複報同一個錯誤
			if (fridgeBasicValid)
			{
				try
				{
					_ = new FridgeParams(_produceIntervalSeconds, _speedBonusPerLevel, _tapSeconds);
				}
				catch (ArgumentOutOfRangeException e)
				{
					Debug.LogWarning($"[GameConfig] Current fridge values would be rejected by FridgeParams: {e.Message}", this);
				}
			}

			// 同上：生產鏈的基本檢查都通過時，才以 Core 建構子補抓上面沒涵蓋到的規則（例如 Core 之後新增的跨欄位限制），
			// 確保執行期 ToChainParams 不會失敗
			if (boardBasicValid && potBasicValid && potCapacityValid)
			{
				try
				{
					_ = ToChainParams();
				}
				catch (ArgumentOutOfRangeException e)
				{
					Debug.LogWarning($"[GameConfig] Current board / pot values would be rejected by ProductionChainParams: {e.Message}", this);
				}
			}
		}

		// Private
		/// <summary>
		/// 依 <see cref="StationParams"/> 的規則檢查一個工作站的三個值；不合法的值各自警告（不拋例外）。全部合法時回傳 true。
		/// </summary>
		private bool WarnIfStationInvalid(string stationName, float workRequired, float passiveRate, float tapPower)
		{
			bool valid = true;
			if (!(workRequired > 0f) || float.IsInfinity(workRequired))
			{
				Debug.LogWarning($"[GameConfig] {stationName} work required must be a finite number greater than 0 (current: {workRequired}).", this);
				valid = false;
			}
			if (!(passiveRate > 0f) || float.IsInfinity(passiveRate))
			{
				Debug.LogWarning($"[GameConfig] {stationName} passive rate must be a finite number greater than 0 (current: {passiveRate}).", this);
				valid = false;
			}
			if (!(tapPower >= 0f) || float.IsInfinity(tapPower))
			{
				Debug.LogWarning($"[GameConfig] {stationName} tap power must be a finite number >= 0 (current: {tapPower}).", this);
				valid = false;
			}
			return valid;
		}

		// Serialized properties
		[Header("Fridge")]
		[Tooltip("每條產線產出 1 個的基礎秒數（> 0，產線模型，企劃書 3.1）：冰箱速度 0 級時的值。實際間隔 = 此值 / (1 + 等級 × 每級加成)。")]
		[Min(0.01f)]
		[SerializeField] private float _produceIntervalSeconds = 30f;

		[Tooltip("每升一級冰箱速度（付費升級 fridge_speed，0 起算）的加速比例（≥ 0）。0.05 = 每級 +5%。")]
		[Min(0f)]
		[SerializeField] private float _speedBonusPerLevel = 0.05f;

		[Tooltip("每次玩家輸入讓每條正在倒數的產線剩餘時間 −N 秒（≥ 0，不受速度倍率影響；企劃書 3.1）。超過當前格剩餘時間的部分會帶到下一格。")]
		[Min(0f)]
		[SerializeField] private float _tapSeconds = 1f;

		[Tooltip("輸入統計保存的最近輸入時間筆數（≥ 1），用於「最近 60 秒輸入次數」與之後的防作弊分析。須大於 60 秒內可能的最多輸入次數（例：8 次/秒 × 60 = 480），否則統計會被截斷；這些時間戳會寫入存檔，故須保持有上限。")]
		[Min(1)]
		[SerializeField] private int _recentTapCapacity = 600;

		[Tooltip("冰箱初始格數（> 0）。讀檔時 fridge_capacity <= 0 以此補值。必須能被欄數整除。")]
		[Min(1)]
		[SerializeField] private int _initialSlotCount = 12;

		[Tooltip("冰箱格子欄數（> 0）。列數 = 初始格數 / 欄數。")]
		[Min(1)]
		[SerializeField] private int _slotColumns = 3;

		// 砧板與鍋子共用 StationParams，起測值相同（技術文件 5.2 數值表）。升級曲線（passive_rate 每級 ×1.12、tap_power 每級 +2）
		// 與 auto_tap_rate 屬 M3，尚未實作，這裡只有 0 級的基礎值。
		[Header("Board")]
		[Tooltip("砧板處理 1 份食材的總工作量（> 0；技術文件 5.2 work_required，起測 100，固定、不升級）。被動進度與敲擊進度都以此為單位累積，達到即完成 1 份。")]
		[Min(0.01f)]
		[SerializeField] private float _boardWorkRequired = 100f;

		[Tooltip("砧板每秒自動進度（> 0；技術文件 5.2 passive_rate，起測 10 = 不敲擊時 100 ÷ 10 = 10 秒完成 1 份）。")]
		[Min(0.01f)]
		[SerializeField] private float _boardPassiveRate = 10f;

		[Tooltip("每次玩家輸入讓處理中的砧板 +N 進度（≥ 0；技術文件 5.2 tap_power，起測 8）。閒置時不吃敲擊；完成時多出的進度帶到佇列下一份，佇列空則不保留。")]
		[Min(0f)]
		[SerializeField] private float _boardTapPower = 8f;

		[Header("Pot")]
		[Tooltip("鍋子烹調 1 鍋的總工作量（> 0；技術文件 5.2 work_required，起測 100，固定、不升級）。不隨鍋內份數改變。")]
		[Min(0.01f)]
		[SerializeField] private float _potWorkRequired = 100f;

		[Tooltip("鍋子每秒自動進度（> 0；技術文件 5.2 passive_rate，起測 10 = 不敲擊時 100 ÷ 10 = 10 秒煮完）。")]
		[Min(0.01f)]
		[SerializeField] private float _potPassiveRate = 10f;

		[Tooltip("每次玩家輸入讓烹調中的鍋子 +N 進度（≥ 0；技術文件 5.2 tap_power，起測 8）。閒置時不吃敲擊；煮完時多出的進度一律丟棄。")]
		[Min(0f)]
		[SerializeField] private float _potTapPower = 8f;

		[Tooltip("鍋容量 / 統一上限（≥ 1，起測 10；技術文件 9.1、9.1.3 P7 / 企劃書 3.3、P7）：鍋內 + 碟子 + 砧板上 + 佇列中的份數 ≤ 此值（烹調進行中，鍋內正在烹調的那一鍋不計入）。達上限時冰箱食材不可點擊（提示「鍋已滿」）。手動與訂單皆同。")]
		[Min(1)]
		[SerializeField] private int _potCapacity = 10;

		[Header("Player")]
		[Tooltip("玩家未設定暱稱時的預設顯示名稱（不可空白）。")]
		[SerializeField] private string _defaultNickname = "Chef";

		[Header("Clock")]
		[Tooltip("時鐘回調門檻秒數（> 0，起測 60）。讀檔時上次記錄時間比目前時間晚超過此秒數，視為系統時鐘被往回調：產線從當下重新倒數並記防作弊旗標；未超過（≤）此值的倒退照常等時間追上（不產出、不給負進度）。Inspector 下限 1 秒，避免網路校時等微小調整被誤判。")]
		[Min(1f)]
		[SerializeField] private float _clockRollbackThresholdSeconds = 60f;
	}
}
