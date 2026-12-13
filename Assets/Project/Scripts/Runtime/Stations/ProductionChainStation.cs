using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using Kitchen.Core.Chain;
using Kitchen.Core.Data;
using Kitchen.Core.Events;
using Kitchen.Data;
using Kitchen.Systems;
using Tomo.Core;
using UnityEngine;

namespace Kitchen.Stations
{
	/// <summary>
	/// 生產鏈站（砧板佇列 → 砧板 → 鍋 / 碟子；技術文件 3、3.2、5.2）：持有 Core 的 <see cref="ProductionChainState"/>，以 <see cref="GameClock.Now"/> 驅動，
	/// 並依 Core 的回傳結果（<see cref="ChainResult"/>）發布事件。規則全部在 Core，本類別只負責「何時呼叫、以哪個 now 呼叫、呼叫後發布什麼」。
	///
	/// 場景設定：在 GameManager._managerList 中排在 DefinitionManager 之後（M1 為最後一格，InputTapService 之後），GameConfig 由 Inspector 指定。
	///
	/// 生命週期（<see cref="StationPhase"/>）：
	/// - Uninitialized →（Initialize 成功）Ready；設定錯誤或定義資料未載入 → Disabled（記錄錯誤、停用元件，不中斷整個初始化）。
	/// - 重新 Initialize 一律先 Shutdown（回到 Uninitialized、退訂、清掉狀態）；OnDestroy 同樣 Shutdown 並退訂。
	/// - IngredientTaken 不論是否就緒都訂閱（Awake 起）：未就緒時收到冰箱取料只記錯誤（食材已離開冰箱，無處可放）。
	///
	/// 邏輯轉移點（技術文件 3）：冰箱 → 砧板佇列於「取料瞬間」——收到 IngredientTaken（來源為冰箱格）當下同步 <see cref="ProductionChainState.Enqueue"/>；
	/// 砧板 → 鍋 / 碟子於「處理完成瞬間」——由 Core 結算（Tick / Tap / 動作開頭的結算）時決定去向。飛行動畫（Step 10）只是表現，不影響這兩個時點。
	///
	/// 每幀流程（同一幀內都用同一個 now，見 <see cref="GameClock"/>）：
	/// - 輸入服務的 Update（−1000）發 InputTapped：本站只記數，不在回呼裡 Tap。
	/// - EventSystem 的 Update 處理 pointer down：冰箱格 TryTake → FridgeStation 發 IngredientTaken → 本站同步 Enqueue。
	/// - 本站 Update（<see cref="ExecutionOrder"/> 1000）：<see cref="ProductionChainState.Tick"/>。
	/// - 本站 LateUpdate：依序套用本幀累積的 InputTapped（<see cref="ProductionChainState.Tap"/>，同一個 now）。
	/// 因此同一下點擊既取料又敲擊時，同一幀「先 Enqueue、再 Tap」（已定案 2026/12/07，技術文件 5.2）：砧板原本閒置時，新排入的這份吃得到這一下。
	/// 在本站 LateUpdate 之後才發布的 IngredientTaken（例：執行順序更晚的腳本在 LateUpdate 取料）以同一個 now 排入，但吃不到本幀的敲擊（不預存）。
	///
	/// 查詢 API 的時間點（G7）：所有查詢值都是 Core 最後一次結算（<see cref="ProductionChainState.SettledTime"/>）時的狀態，不是「本幀 now」。
	/// 本站在 Update（1000）Tick、LateUpdate Tap；UI 在預設順序（0）讀取時看到的是上一幀結算的值，進度條晚一幀屬可接受範圍。
	/// UI 不可自己依經過時間外插進度（會與 Core 的完成時刻不一致，例如外插到 100% 但這一份其實已被結算為完成並換下一份）。
	///
	/// 內容版本（使用者 2026/12/09 定案 D1：不新增 EventBus 頻道）：<see cref="ContentVersion"/> 在內容（砧板 / 佇列 / 鍋 / 碟子 / 烹調狀態 / 模式 / 就緒狀態）
	/// 有任何變化時 +1。UI 每幀比對版本號，變了才重建清單；進度值（ratio、剩餘秒數）不改版本號，UI 每幀輪詢。
	/// 不產生變化清單、但會改變查詢值的 Core 呼叫，呼叫端必須無條件 +1：之後的 SetParams（調試面板 / M3 升級；
	/// Capacity / CanEnqueue / RemainingCapacity / BoardWorkRequired / PotWorkRequired 會變，即使結果沒有變化）、Import（Step 9 讀檔）。
	///
	/// 發布規則（技術文件 3.2）：
	/// - 每個 Core 結果先看 <see cref="ChainResult.HasChanges"/>，沒有變化直接返回（每幀零配置）。被拒絕的結果仍可能帶有結算造成的變化，照樣處理。
	/// - 結果的 <see cref="ChainResult.PlateChanged"/> 為真時發 PrepAreaChanged（payload = 該結果處理後的碟子清單）。本站是 PrepAreaChanged 唯一的發布者。
	/// - Step 7 本站不發布 IngredientTaken。碟子（備料區）取料的 IngredientTaken 由誰發布留到 Step 8 決定
	///   （技術文件 3.2 的發布者寫「冰箱 / 備料區」）。
	/// - 事件一律先排入佇列、再依序發布（同 FridgeStation）：在 PrepAreaChanged 的回呼內再取料（→ IngredientTaken → 本站 Enqueue）是安全的，
	///   新的事件排在目前這一批之後發布，不會觸發 EventBus 的同名重入拒絕。
	///
	/// 時間與動畫（G6）：<see cref="ChainChange.Time"/> 可能早於 now（結算出的完成時刻），也可能比 SettledTime 晚至多 2 微秒（同刻容差）。
	/// 之後（Step 10）以 Time − now 排程飛行動畫時，一律夾到 ≤ 0（已經發生的就立即播放）；清單順序才是權威的套用順序。
	///
	/// 缺料時不自動替代食材：本站只排入冰箱實際送來的 id，不改變、不補足。
	/// </summary>
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(ProductionChainStation.ExecutionOrder)]
	public class ProductionChainStation : Singleton<ProductionChainStation>
	{
		// Constants
		/// <summary>
		/// 腳本執行順序：晚於預設順序（0）的 EventSystem / UI，讓同一幀的取料（Enqueue）先於本站 LateUpdate 的 Tap。
		/// 與 FridgeStation 相同；兩站之間的先後不影響結果（彼此只經 EventBus 溝通，Enqueue 在收到事件當下同步完成）。
		/// </summary>
		public const int ExecutionOrder = 1000;

		// Properties
		/// <summary>初始化成功、可以使用。為 false 時（初始化前或因設定錯誤停用）查詢一律回傳空值 / 0 / false。</summary>
		public bool IsReady => _phase == StationPhase.Ready;

		/// <summary>
		/// 內容版本號：砧板 / 佇列 / 鍋 / 碟子 / 烹調狀態 / 模式 / 就緒狀態有任何變化就 +1（會溢位繞回，只比較是否相等）。
		/// 未就緒時也可讀（就緒狀態改變時同樣 +1，UI 據此重建為空畫面或完整畫面）。進度值變化不改版本號。
		/// 容量與工作量（<see cref="Capacity"/>、<see cref="CanEnqueue"/>、<see cref="BoardWorkRequired"/>…）也屬內容：
		/// 之後接 SetParams（調試面板 / M3）時，不論結果有沒有變化都要 +1。
		/// </summary>
		public int ContentVersion => _contentVersion;

		// ---- 容量（統一上限 P7：鍋內〔烹調中那一鍋不算〕+ 碟子 + 砧板上 + 佇列中）----
		/// <summary>統一上限（鍋容量，取自 GameConfig 的 ToChainParams）。未就緒時為 0。</summary>
		public int Capacity => IsReady ? _state.Params.PotCapacity : 0;
		/// <summary>計入統一上限的份數。未就緒時為 0。</summary>
		public int CountedPortions => IsReady ? _state.CountedPortions : 0;
		/// <summary>還能排入的份數（≥ 0）。未就緒時為 0。</summary>
		public int RemainingCapacity => IsReady ? _state.RemainingCapacity : 0;
		/// <summary>
		/// 是否還能排入一份（冰箱食材可點擊；false 時冰箱 UI 應提示「鍋已滿」且不可取料）。未就緒時為 false。
		/// 結算永遠不改變份數（Core 的保證），因此不需先 Tick：**非巢狀**取料（例：UI 的 pointer down 直接呼叫 TryTake）時，
		/// 取料前讀到 true，緊接著的 Enqueue 必定被接受（IngredientTaken 在 TryTake 內同步發布、本站同步排入）。
		/// 限制：在冰箱事件的回呼內巢狀呼叫 TryTake 時，FridgeStation 把 IngredientTaken 排到目前這一批事件之後才發，
		/// 本站要等到那時才排入——同一個回呼內連取多份時每次都讀到同一個值，超出的份數會被拒絕而遺失。
		/// 巢狀且要連續取料的呼叫端（M2 訂單取料會碰到）應改讀 <see cref="RemainingCapacity"/>，並自行扣掉同一批已取走、尚未排入的份數。
		/// </summary>
		public bool CanEnqueue => IsReady && _state.CanEnqueue;

		// ---- 砧板 ----
		/// <summary>砧板上正在處理的食材 id；砧板閒置或未就緒時為 null。</summary>
		public string BoardItem => IsReady ? _state.BoardItem : null;
		/// <summary>砧板正在處理一份。未就緒時為 false。</summary>
		public bool IsBoardWorking => IsReady && _state.IsBoardWorking;
		/// <summary>
		/// 佇列中等待的食材 id（不含砧板上那份；[0] 為下一份）。未就緒時為空清單。
		/// 唯讀的即時檢視，請用索引迴圈迭代（foreach IReadOnlyList 在 Mono 上會裝箱）。使用限制（<see cref="PotContents"/>、<see cref="Plate"/> 同）：
		/// - 不可跨過 <see cref="ContentVersion"/> 的變化保存清單引用；版本號一變就重新讀本屬性（需要保存內容時請複製）。
		/// - 未就緒時回傳的是共用的空清單（不是本站的狀態）；Shutdown → Initialize 會換掉內部狀態，之前取得的引用不再反映本站。
		/// - 走訪途中若觸發取料或其他動作（例：在迴圈內呼叫會發事件的方法），清單會被改動、索引錯位；請先走訪完再動作。
		/// </summary>
		public IReadOnlyList<string> BoardQueue => IsReady ? _state.Queue : EmptyIds;
		/// <summary>砧板這一份的完成比例（0 ~ 1；閒置或未就緒時 0）。</summary>
		public double BoardRatio => IsReady ? _state.BoardRatio : 0d;
		/// <summary>砧板這一份的進度（工作量，0 ~ <see cref="BoardWorkRequired"/>；閒置或未就緒時 0）。</summary>
		public double BoardProgress => IsReady ? _state.BoardProgress : 0d;
		/// <summary>砧板處理一份的總工作量（進度條的分母）。未就緒時為 0。</summary>
		public float BoardWorkRequired => IsReady ? _state.Params.Board.WorkRequired : 0f;
		/// <summary>不敲擊時砧板這一份還需的秒數（閒置或未就緒時 0）。</summary>
		public double BoardSecondsRemaining => IsReady ? _state.BoardSecondsRemaining : 0d;

		// ---- 鍋 ----
		/// <summary>
		/// 鍋內食材 id（依入鍋順序；烹調中為正在烹調的那一鍋）。未就緒時為空清單（共用）。
		/// 唯讀的即時檢視：不可跨過 <see cref="ContentVersion"/> 的變化保存引用，版本號一變就重新讀；其餘限制同 <see cref="BoardQueue"/>。
		/// </summary>
		public IReadOnlyList<string> PotContents => IsReady ? _state.PotContents : EmptyIds;
		/// <summary>是否烹調中。未就緒時為 false。</summary>
		public bool IsCooking => IsReady && _state.IsCooking;
		/// <summary>是否可開煮（鍋內 ≥ 1 份且不在烹調中）。未就緒時為 false。</summary>
		public bool CanStartCook => IsReady && _state.CanStartCook;
		/// <summary>烹調完成比例（0 ~ 1；未烹調或未就緒時 0）。</summary>
		public double CookRatio => IsReady ? _state.CookRatio : 0d;
		/// <summary>烹調進度（工作量，0 ~ <see cref="PotWorkRequired"/>；未烹調或未就緒時 0）。</summary>
		public double CookProgress => IsReady ? _state.CookProgress : 0d;
		/// <summary>烹調一鍋的總工作量（進度條的分母；不隨份數改變）。未就緒時為 0。</summary>
		public float PotWorkRequired => IsReady ? _state.Params.Pot.WorkRequired : 0f;
		/// <summary>不敲擊時烹調還需的秒數（未烹調或未就緒時 0）。</summary>
		public double CookSecondsRemaining => IsReady ? _state.CookSecondsRemaining : 0d;

		// ---- 碟子（備料區）----
		/// <summary>
		/// 碟子上的食材 id（緊密清單，依上碟順序）。未就緒時為空清單（共用）。
		/// 唯讀的即時檢視：不可跨過 <see cref="ContentVersion"/> 的變化保存引用，版本號一變就重新讀；其餘限制同 <see cref="BoardQueue"/>。
		/// </summary>
		public IReadOnlyList<string> Plate => IsReady ? _state.Plate : EmptyIds;
		/// <summary>處理完成後必定上碟的份數（D2：開煮當下砧板上 + 佇列中的份數，一定是最前面那幾份）。未就緒時為 0。</summary>
		public int PlateBoundCount => IsReady ? _state.PlateBoundCount : 0;

		// ---- 模式 ----
		/// <summary>鍋子區模式。M1 Step 7 固定為烹調模式；未就緒時為 default（Cook）。</summary>
		public PotAreaMode Mode => IsReady ? _state.Mode : default;

		// Public
		public override async UniTask Initialize()
		{
			await base.Initialize();

			// 重新初始化時先清掉上一次的狀態與訂閱；鏈上還有食材時記警告（不無聲丟掉）
			WarnIfDiscardingContent();
			Shutdown();
			// 不論初始化成敗都訂閱：未就緒（Disabled）時收到冰箱取料要記錯誤（食材已離開冰箱）
			EventBus.IngredientTaken.Subscribe(OnIngredientTaken);

			if (!TryCreateState(out ProductionChainState state))
			{
				_phase = StationPhase.Disabled;
				enabled = false;
				BumpContentVersion();
				return;
			}

			_state = state;
			_phase = StationPhase.Ready;
			// 先前初始化失敗（Disabled）時元件被停用；這次成功就恢復，Update / LateUpdate 才會執行
			enabled = true;
			EventBus.InputTapped.Subscribe(OnInputTapped);
			// [Step 8 鍋子區] 在這裡訂閱：
			// - PotAreaModeChanged(mode) → Process(_state.SetMode(mode, GameClock.Now))、Flush。
			// - EarlyCookRequested → Process(_state.StartCook(GameClock.Now))、Flush（拒絕原因 PotCooking / PotEmpty 交給 UI 提示）。
			// - 碟子操作（MovePlateToPot / MoveAllPlateToPot / DiscardFromPlate）：介面待 Step 8 定；PlateDiscarded 另發 IngredientDiscarded（售價補償 P6）。
			// 屆時移除除錯指令「Start Cook」（DebugStartCook）。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			SubscribeDebugLog();
#endif

			// [Step 9 存檔] 讀檔流程插在這裡（第一次 Tick 之前）：
			// _state.Import(快照, GameClock.Now) → BumpContentVersion()（Import 不產生變化清單）→ 下方的 Tick(now) 照常處理回傳的變化
			// → 排入一次 PrepAreaChanged（匯入的碟子內容，供 SaveManager / 訂單取料檢查）→ Flush。
			// 匯入前先剔除定義資料中不存在的食材 id（FlavorSum 遇未知 id 會拋例外）。初始模式改由存檔的 pot_area_mode 提供（見 InitialMode）。
			Process(_state.Tick(GameClock.Now), "Tick");
			BumpContentVersion();
			Flush();
		}

		// Private
		/// <summary>生產鏈站生命週期。</summary>
		private enum StationPhase
		{
			/// <summary>尚未初始化（GameManager 非同步初始化中，Update 可能先跑）。查詢回傳空值；收到冰箱取料只記錯誤。</summary>
			Uninitialized = 0,
			/// <summary>可以使用：每幀 Tick、LateUpdate 套用敲擊、收到冰箱取料即排入。</summary>
			Ready = 1,
			/// <summary>初始化失敗（設定錯誤、定義資料未載入），已記錄錯誤並停用。查詢回傳空值；收到冰箱取料只記錯誤。</summary>
			Disabled = 2,
		}

		private enum PendingEventKind
		{
			PrepAreaChanged = 0,
			// [Step 8] IngredientDiscarded（碟子丟棄的售價補償）
		}

		/// <summary>待發布的事件。payload 在排入時建立（內容是排入當下的快照；不合法時於操作當下拋出，而非延到發布時）。</summary>
		private readonly struct PendingEvent
		{
			// Constructor
			private PendingEvent(PendingEventKind kind, PrepAreaChangedPayload prepArea)
			{
				Kind = kind;
				PrepArea = prepArea;
			}

			// Properties
			public PendingEventKind Kind { get; }
			public PrepAreaChangedPayload PrepArea { get; }

			// Public
			public static PendingEvent ForPrepAreaChanged(PrepAreaChangedPayload payload) =>
				new PendingEvent(PendingEventKind.PrepAreaChanged, payload);
		}

		/// <summary>M1 固定的初始鍋子區模式（P3：首次為烹調模式）。Step 9 起改由存檔的 pot_area_mode 提供（取代 <see cref="InitialMode"/> 的實作）。</summary>
		private const PotAreaMode M1InitialMode = PotAreaMode.Cook;

		/// <summary>未就緒時查詢清單的回傳值（不配置記憶體）。</summary>
		private static readonly IReadOnlyList<string> EmptyIds = Array.Empty<string>();

		/// <summary>建立生產鏈時的鍋子區模式（唯一取用點；Step 9 接存檔時只改這裡）。</summary>
		private PotAreaMode InitialMode => M1InitialMode;

		private void Awake()
		{
			// 初始化前（GameManager 非同步初始化中）也要收得到冰箱取料，才能在食材遺失時記錯誤。
			// EventBus.ResetAll 在 SubsystemRegistration（早於任何 Awake）執行，不會清掉這個訂閱；重複訂閱會被 EventBus 忽略。
			EventBus.IngredientTaken.Subscribe(OnIngredientTaken);
		}

		private void Update()
		{
			// GameManager 以非同步依序初始化各 manager，Update 可能早於本站初始化完成
			if (!IsReady) return;

			Process(_state.Tick(GameClock.Now), "Tick");
			Flush();
		}

		private void LateUpdate()
		{
			if (!IsReady || _pendingTaps == 0) return;

			// 先取出計數再處理：處理期間（事件回呼內）新收到的輸入留到下一幀
			int taps = _pendingTaps;
			_pendingTaps = 0;
			double now = GameClock.Now;
			for (int i = 0; i < taps; i++)
			{
				Process(_state.Tap(now), "Tap");
			}
			Flush();
		}

		private void OnDisable()
		{
			// 停用期間不累積輸入（重新啟用時不會一次補上停用期間的點擊）
			_pendingTaps = 0;
		}

		private void OnDestroy()
		{
			Shutdown();
		}

		private void OnInputTapped()
		{
			// 不立即 Tap：記數到本幀 LateUpdate 再以同一個 now 處理，保證同一幀的取料（Enqueue）先於 Tap
			if (!IsReady || !isActiveAndEnabled) return;
			_pendingTaps++;
		}

		/// <summary>
		/// 冰箱取料（技術文件 3：取料瞬間即邏輯進入砧板佇列）。只處理來源為冰箱格的（手動與訂單取用者皆排入砧板，5.2）；
		/// 來源為碟子的屬於 Step 8 的碟子流程，這裡不處理。
		/// 元件停用（enabled = false）但已就緒時仍照常排入：食材已離開冰箱，不排入就會遺失。
		/// </summary>
		private void OnIngredientTaken(IngredientTakenPayload payload)
		{
			if (payload.Source != IngredientTakenSource.FridgeSlot) return;

			if (!IsReady)
			{
				Debug.LogError(
					$"[ProductionChainStation] Ingredient '{payload.IngredientId}' was taken from fridge slot {payload.SlotIndex} ({payload.Taker}) " +
					$"while the production chain station is {_phase}; the ingredient is lost. " +
					"Callers must check ProductionChainStation.CanEnqueue before taking from the fridge.", this);
				return;
			}

			ChainResult result = _state.Enqueue(payload.IngredientId, GameClock.Now);
			if (!result.Accepted)
			{
				Debug.LogError(
					$"[ProductionChainStation] Ingredient '{payload.IngredientId}' was taken from fridge slot {payload.SlotIndex} ({payload.Taker}) " +
					$"but the chopping board rejected it ({result.RejectReason}); the ingredient is lost. " +
					"Callers must check ProductionChainStation.CanEnqueue before taking from the fridge.", this);
			}
			// 被拒絕時動作本身沒有發生，但結算造成的變化仍要處理
			Process(result, "Enqueue");
			Flush();
		}

		/// <summary>建立 ProductionChainState。失敗時記錄錯誤並回傳 false（不拋例外，不中斷 GameManager 的初始化）。</summary>
		private bool TryCreateState(out ProductionChainState state)
		{
			state = null;
			if (_config == null)
			{
				Debug.LogError("[ProductionChainStation] GameConfig is not assigned in the Inspector. The production chain station is disabled.", this);
				return false;
			}
			if (!IsDefinitionLoaded()) return false;

			try
			{
				ProductionChainParams parameters = _config.ToChainParams();
				state = new ProductionChainState(parameters, InitialMode, GameClock.Now);
				Debug.Log($"[ProductionChainStation] Ready: {parameters}, initial mode {state.Mode}.", this);
				return true;
			}
			catch (ArgumentException ex)
			{
				// 含 ArgumentOutOfRangeException：GameConfig 的砧板 / 鍋子數值不合法
				Debug.LogError($"[ProductionChainStation] Invalid board / pot settings: {ex.Message} The production chain station is disabled.", this);
			}
			catch (Exception ex)
			{
				Debug.LogError(
					$"[ProductionChainStation] Unexpected error while creating the production chain: {ex.GetType().Name}: {ex.Message} " +
					"The production chain station is disabled.", this);
				Debug.LogException(ex, this);
			}
			state = null;
			return false;
		}

		/// <summary>
		/// 定義資料必須已載入（DefinitionManager 排在本站之前初始化）：鏈上的食材 id 之後要交給 FlavorSum（Step 8）與讀檔剔除（Step 9），
		/// 定義資料不在時不接受任何食材。不符時記錄錯誤並回傳 false（本站進 Disabled）。
		/// </summary>
		private bool IsDefinitionLoaded()
		{
			DefinitionManager definitions = DefinitionManager.Instance;
			if (definitions == null)
			{
				Debug.LogError("[ProductionChainStation] DefinitionManager is not in the scene. The production chain station is disabled.", this);
				return false;
			}
			if (!definitions.IsLoaded)
			{
				Debug.LogError(
					"[ProductionChainStation] DefinitionManager has not finished loading: GameManager._managerList order is wrong — " +
					"ProductionChainStation must be listed after DefinitionManager. The production chain station is disabled.", this);
				return false;
			}
			return true;
		}

		/// <summary>
		/// 重新 Initialize 前（不含 OnDestroy）：鏈上還有食材（計入上限的份數 &gt; 0）或正在烹調時，記一筆警告寫出將被丟掉的份數。
		/// Step 7 沒有存檔，重新初始化會從空的生產鏈開始；Step 9 起應先存檔或改走讀檔流程。
		/// </summary>
		private void WarnIfDiscardingContent()
		{
			if (!IsReady) return;

			int counted = _state.CountedPortions;
			bool cooking = _state.IsCooking;
			if (counted <= 0 && !cooking) return;

			int cookingPortions = cooking ? _state.PotContents.Count : 0;
			Debug.LogWarning(
				$"[ProductionChainStation] Re-initializing discards {counted + cookingPortions} portion(s) on the production chain " +
				$"(board {(_state.BoardItem != null ? 1 : 0)}, queue {_state.Queue.Count}, pot {(cooking ? 0 : _state.PotContents.Count)}, " +
				$"plate {_state.Plate.Count}, cooking pot {cookingPortions}).", this);
		}

		/// <summary>清掉狀態、訂閱與待發布事件，回到 Uninitialized。</summary>
		private void Shutdown()
		{
			EventBus.IngredientTaken.Unsubscribe(OnIngredientTaken);
			EventBus.InputTapped.Unsubscribe(OnInputTapped);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			UnsubscribeDebugLog();
#endif
			_phase = StationPhase.Uninitialized;
			_state = null;
			_pendingTaps = 0;
			_pending.Clear();
			BumpContentVersion();
		}

		/// <summary>
		/// 處理一個 Core 結果：沒有變化直接返回（每幀的常見情況，不配置記憶體）；有變化時內容版本 +1，
		/// 碟子有變化時排入 PrepAreaChanged。不發布（呼叫端最後 Flush）。被拒絕的結果也要經過這裡（結算的變化仍有效）。
		/// </summary>
		/// <param name="result">Core 回傳的結果。</param>
		/// <param name="action">動作名稱（只用於除錯 log，請傳字串常值）。</param>
		private void Process(ChainResult result, string action)
		{
			if (!result.HasChanges) return;

			BumpContentVersion();

			IReadOnlyList<ChainChange> changes = result.Changes;
			for (int i = 0; i < changes.Count; i++)
			{
				ChainChange change = changes[i];
				if (change.Kind == ChainChangeKind.CookCompleted)
				{
					LogCookCompleted(change);
				}
				// [Step 8] PlateDiscarded → 排入 IngredientDiscarded（來源碟子、售價補償）。
				// [Step 10] 飛行動畫：以 min(0, change.Time − now) 為延遲排程（Time 可能早於 now，或晚於 SettledTime 至多 2 微秒）。
			}

			if (result.PlateChanged)
			{
				// payload 建構時複製碟子清單：內容是這個結果處理後的狀態，之後的動作不影響已排入的事件
				_pending.Enqueue(PendingEvent.ForPrepAreaChanged(new PrepAreaChangedPayload(_state.Plate)));
			}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
			LogResult(result, action);
#endif
		}

		/// <summary>
		/// 煮完（Step 7：開煮只有除錯指令，煮完只在 log 印出內容）。
		/// [Step 8] 改為交給成菜流程（評分 / DishCompleted 屬 M2），並移除這個 log。
		/// </summary>
		private void LogCookCompleted(ChainChange change)
		{
			IReadOnlyList<string> items = change.Items;
			Debug.Log($"[ProductionChainStation] Cooked {items.Count} portion(s): [{string.Join(", ", items)}] (Step 7: logged only; no dish is produced yet).", this);
		}

		/// <summary>依序發布佇列中的事件。巢狀呼叫（事件回呼內再取料 → Enqueue）時直接返回，由外層迴圈接著發布新排入的事件。</summary>
		private void Flush()
		{
			if (_isFlushing) return;

			_isFlushing = true;
			try
			{
				while (_pending.Count > 0)
				{
					Publish(_pending.Dequeue());
				}
			}
			finally
			{
				_isFlushing = false;
			}
		}

		private static void Publish(in PendingEvent pending)
		{
			switch (pending.Kind)
			{
				case PendingEventKind.PrepAreaChanged:
					EventBus.PrepAreaChanged.Publish(pending.PrepArea);
					break;
				default:
					Debug.LogError($"[ProductionChainStation] Unknown pending event kind {pending.Kind}.");
					break;
			}
		}

		private void BumpContentVersion()
		{
			unchecked
			{
				_contentVersion++;
			}
		}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
		// --- 除錯工具（Editor / 開發版；正式版不含）---
		// 事件 log 開關、Inspector 的 ContextMenu（元件右上角 ⋮ 選單）。PrepAreaChanged 的 log 經 EventBus 收事件（與 UI 相同路徑），可驗證事件確實有發布。

		private void SubscribeDebugLog()
		{
			EventBus.PrepAreaChanged.Subscribe(LogPrepAreaChanged);
		}

		private void UnsubscribeDebugLog()
		{
			EventBus.PrepAreaChanged.Unsubscribe(LogPrepAreaChanged);
		}

		private void LogPrepAreaChanged(PrepAreaChangedPayload payload)
		{
			if (!_logEvents) return;
			Debug.Log(FormattableString.Invariant(
				$"[ProductionChainStation] t={GameClock.SessionElapsedSeconds:F2}s PrepAreaChanged [{string.Join(", ", payload.PlateContents)}]"), this);
		}

		/// <summary>一個結果的所有變化合成一筆 log（log 關閉時不組字串）。時間以距 session 開始的秒數表示。</summary>
		private void LogResult(ChainResult result, string action)
		{
			if (!_logEvents) return;

			var sb = new StringBuilder();
			sb.Append(FormattableString.Invariant($"[ProductionChainStation] t={GameClock.SessionElapsedSeconds:F2}s {action}"));
			if (!result.Accepted) sb.Append(" (rejected: ").Append(result.RejectReason).Append(')');
			IReadOnlyList<ChainChange> changes = result.Changes;
			for (int i = 0; i < changes.Count; i++)
			{
				sb.Append("\n  ").Append(Describe(changes[i]));
			}
			Debug.Log(sb.ToString(), this);
		}

		private static string Describe(ChainChange change)
		{
			double t = change.Time - GameClock.SessionStartUnixSeconds;
			switch (change.Kind)
			{
				case ChainChangeKind.BoardCompleted:
					return FormattableString.Invariant($"{change.Kind} {change.ItemId} -> {change.Destination}[{change.Index}] @{t:F3}s");
				case ChainChangeKind.PlateMovedToPot:
				case ChainChangeKind.PlateDiscarded:
					return FormattableString.Invariant($"{change.Kind} {change.ItemId} plate[{change.Index}] @{t:F3}s");
				case ChainChangeKind.CookStarted:
				case ChainChangeKind.CookCompleted:
					return FormattableString.Invariant($"{change.Kind} [{string.Join(", ", change.Items)}] @{t:F3}s");
				case ChainChangeKind.ModeChanged:
					return FormattableString.Invariant($"{change.Kind} {change.Mode} @{t:F3}s");
				default:
					return FormattableString.Invariant($"{change.Kind} {change.ItemId} @{t:F3}s");
			}
		}

		/// <summary>
		/// 除錯開煮（使用者 2026/12/09 定案 D2）：以當下鍋內內容開煮，煮完只在 log 印出內容。
		/// [Step 8] 由正式的烹調鈕（EarlyCookRequested）取代，屆時移除本指令。
		/// 注意：Step 7 沒有碟子操作，開煮當下砧板 / 佇列上的份數與烹調中完成的份數會上碟並一直佔用統一上限（重新 Play 才會清空）。
		/// </summary>
		[ContextMenu("Debug/Start Cook")]
		private void DebugStartCook()
		{
			if (!Application.isPlaying || !IsReady)
			{
				Debug.LogWarning($"[ProductionChainStation] Debug commands need Play Mode and a ready station (current: {_phase}).", this);
				return;
			}

			ChainResult result = _state.StartCook(GameClock.Now);
			// 份數取自 CookStarted 變化的 Items（開煮當下的鍋內複本），不讀之後的 PotContents：
			// 同一次結算內就煮完（鍋被清空）或事件回呼內的動作都可能讓之後讀到的鍋內不同
			string message = result.Accepted
				? $"[ProductionChainStation] Debug: started cooking {CookStartedPortions(result)} portion(s)."
				: $"[ProductionChainStation] Debug: cannot start cooking ({result.RejectReason}).";
			Process(result, "StartCook");
			Flush();
			Debug.Log(message, this);
		}

		/// <summary>結果中 CookStarted 變化的份數（沒有 CookStarted 時為 0）。</summary>
		private static int CookStartedPortions(ChainResult result)
		{
			IReadOnlyList<ChainChange> changes = result.Changes;
			for (int i = 0; i < changes.Count; i++)
			{
				if (changes[i].Kind == ChainChangeKind.CookStarted) return changes[i].Items.Count;
			}
			return 0;
		}

		[ContextMenu("Debug/Log Chain State")]
		private void DebugLogChainState()
		{
			if (!Application.isPlaying || !IsReady)
			{
				Debug.LogWarning($"[ProductionChainStation] Debug commands need Play Mode and a ready station (current: {_phase}).", this);
				return;
			}

			var sb = new StringBuilder();
			sb.Append(FormattableString.Invariant(
				$"[ProductionChainStation] State at t={GameClock.SessionElapsedSeconds:F2}s (settled t={_state.SettledTime - GameClock.SessionStartUnixSeconds:F3}s), version {_contentVersion}"));
			sb.Append("\n  mode: ").Append(_state.Mode);
			sb.Append(FormattableString.Invariant(
				$"\n  board: {_state.BoardItem ?? "-"} {_state.BoardProgress:F1}/{_state.Params.Board.WorkRequired} ({_state.BoardRatio:P0}, {_state.BoardSecondsRemaining:F2}s left)"));
			AppendIds(sb, "\n  queue: ", _state.Queue);
			AppendIds(sb, "\n  pot: ", _state.PotContents);
			sb.Append(FormattableString.Invariant(
				$"\n  cooking: {_state.IsCooking} {_state.CookProgress:F1}/{_state.Params.Pot.WorkRequired} ({_state.CookRatio:P0}, {_state.CookSecondsRemaining:F2}s left)"));
			AppendIds(sb, "\n  plate: ", _state.Plate);
			sb.Append(FormattableString.Invariant(
				$"\n  plate bound: {_state.PlateBoundCount}, counted {_state.CountedPortions}/{_state.Params.PotCapacity}, can enqueue {_state.CanEnqueue}, pending taps {_pendingTaps}"));
			Debug.Log(sb.ToString(), this);
		}

		private static void AppendIds(StringBuilder sb, string label, IReadOnlyList<string> ids)
		{
			sb.Append(label).Append('[');
			for (int i = 0; i < ids.Count; i++)
			{
				if (i > 0) sb.Append(", ");
				sb.Append(ids[i]);
			}
			sb.Append(']');
		}
#endif

		// Variable
		private StationPhase _phase = StationPhase.Uninitialized;
		private ProductionChainState _state;
		/// <summary>本幀收到、尚未處理的 InputTapped 次數（於 LateUpdate 處理）。</summary>
		private int _pendingTaps;
		/// <summary>內容版本號（見 <see cref="ContentVersion"/>）。</summary>
		private int _contentVersion;
		/// <summary>待發布事件（依排入順序發布）。</summary>
		private readonly Queue<PendingEvent> _pending = new Queue<PendingEvent>();
		/// <summary>正在發布佇列中的事件（巢狀排入只排入、不另外發布）。</summary>
		private bool _isFlushing;

		// Serialized properties
		[Tooltip("全域遊戲常數（砧板 / 鍋子的工作量、被動速率、敲擊量，鍋容量 / 統一上限）。")]
		[SerializeField] private GameConfig _config;

		// 除錯設定只在 Editor / 開發版讀取。欄位本身不以 #if 包住：序列化欄位在不同建置間存在與否不一致，
		// 會造成場景序列化版面不符；正式版只是不讀取它們（故關閉「未使用」警告）。
#pragma warning disable 0169, 0414, 0649
		[Header("Debug (Editor / Development Build only)")]
		[Tooltip("在 Console 記錄生產鏈的變化（排入、砧板開始 / 完成、開煮 / 煮完）與 PrepAreaChanged。Play 中可隨時切換。")]
		[SerializeField] private bool _logEvents = true;
#pragma warning restore 0169, 0414, 0649
	}
}
