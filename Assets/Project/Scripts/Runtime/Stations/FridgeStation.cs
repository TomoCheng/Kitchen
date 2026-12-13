using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using Kitchen.Core.Data;
using Kitchen.Core.Events;
using Kitchen.Core.Fridge;
using Kitchen.Core.Services;
using Kitchen.Data;
using Kitchen.Systems;
using Tomo.Core;
using UnityEngine;

namespace Kitchen.Stations
{
	/// <summary>
	/// 冰箱站（技術文件 5.1、3.2）：持有 Core 的 <see cref="FridgeState"/>，以 <see cref="GameClock.Now"/> 驅動，並依 Core 的回傳結果發布冰箱事件。
	/// 規則全部在 Core，本類別只負責「何時呼叫、以哪個 now 呼叫、呼叫後發布什麼」。
	///
	/// 場景設定：在 GameManager._managerList 中排在 DefinitionManager 之後（初始化時要取食材池），GameConfig 由 Inspector 指定。
	///
	/// 生命週期（<see cref="StationPhase"/>）：Uninitialized →（Initialize 成功）Ready；設定錯誤時 → Disabled（記錄錯誤、停用元件，不中斷整個初始化）。
	///
	/// 每幀流程（同一幀內都用同一個 now，見 <see cref="GameClock"/>）：
	/// - Update：<see cref="FridgeState.Tick"/>，發布產出。
	/// - 其他系統呼叫 <see cref="TryTake"/>（UI 的點擊於 EventSystem 的 Update 處理）：立即以本幀 now 取用並發布。
	///   Take 會自行先結算到 now，因此與本幀 Tick 的先後不影響結果。
	/// - LateUpdate：依序處理本幀累積的 InputTapped（<see cref="FridgeState.Tap"/>）。
	/// 輸入不在收到 InputTapped 當下處理、而延到 LateUpdate：同一次點擊既取料又加速時，保證「先 Take、再 Tap」（FridgeState 的輸入順序約定）。
	/// 本類別的執行順序排在預設之後（<see cref="ExecutionOrder"/>），其他腳本在自己的 LateUpdate 中取料也同樣先於 Tap。
	/// 在本站 LateUpdate 之後才發布的 InputTapped（例：執行順序更晚的腳本）於下一幀的 LateUpdate 以下一幀的 now 處理。
	///
	/// 發布規則（技術文件 3.2）：
	/// - 每個產出依序發 IngredientGenerated(production)，接著 FridgeSlotChanged(slot, id, Produced)。
	/// - 取料：先發結算造成的產出（同上），再發 FridgeSlotChanged(slot, null, Taken)、IngredientTaken(FridgeSlot, slot, id, taker)。
	/// - 每次操作最後比對兩條產線的（狀態、倒數格）與上次發布的值，有變化才發 FridgeLineStateChanged。
	///   倒數格只在 Counting 時 ≥ 0，其餘狀態一律 -1（Core 的 GetCountdownSlot 在 NoIngredients 時仍回傳目標格，此處轉為 -1）。
	/// - 進度值（GetProgress / GetRemainingSeconds）不進 Bus（工作站內部狀態），UI 每幀輪詢查詢 API。
	/// - 初始化結尾先 Tick 一次（倒數立即開始；Step 9 讀檔時即結算離線產出），再發布一次兩條產線的狀態。
	///   注意：View 於所有 manager 初始化後才建立，收不到這一次，建立時應以查詢 API 取初始狀態。
	///
	/// 輸入時機（已定案 2026/12/06，技術文件 3.2）：按下就算。輸入服務（Step 4）在鍵盤任意鍵、滑鼠左 / 右 / 中鍵按下的那一幀發 InputTapped
	/// （不等放開；滾輪與滑鼠側鍵不算；點在 UI 上也算），冰箱格以 IPointerDownHandler 在按下時取料（不用放開才觸發的 Button.onClick）。
	/// 按下那一幀的實際順序：輸入服務的 Update（<see cref="InputTapService.ExecutionOrder"/> −1000）發 InputTapped，本站只記數
	/// → EventSystem 的 Update 處理 pointer down，冰箱格呼叫 <see cref="TryTake"/>（Take）→ 本站 LateUpdate 才 Tap。
	/// 因此同一下點擊在同一幀「先 Take、再 Tap」，且兩者用同一個 now（收到 InputTapped 早於 Take，但 Tap 延到 LateUpdate，不受影響）。
	/// 前提：Input System 以 dynamic update 處理事件（預設）；若改成 fixed update，按下與 Update 可能落在不同幀，上述保證不成立。
	///
	/// 重入（EventBus 禁止在派發中再發布同名事件）：本類別的事件一律先排入佇列、再依序發布。
	/// 在本站任一冰箱事件的回呼內呼叫 <see cref="TryTake"/> 是安全的：取用與回傳值照常立即生效（同步），
	/// 只有它的事件會排在「目前這一批事件」之後才發布，因此不會觸發重入被拒、事件也不會遺失。
	/// 代價：回呼內查詢到的格子內容可能已比正在派發的事件新（例：處理某格的 Produced 事件時，該格可能已被同一批回呼取走）；
	/// 訂閱者應以事件順序更新自己的顯示，查詢 API 只代表「目前」狀態。
	/// 例外：若在「其他發布者」正在派發本站也會發的事件時呼叫 TryTake（例：備料區發布的 IngredientTaken 回呼內），
	/// 本站的事件會被 EventBus 以重入拒絕，因此此時 TryTake 直接回傳 false 並記錄錯誤（狀態不變），呼叫端應改在回呼結束後再取料。
	/// </summary>
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(FridgeStation.ExecutionOrder)]
	public class FridgeStation : Singleton<FridgeStation>
	{
		// Constants
		/// <summary>腳本執行順序：晚於預設順序（0）的腳本，讓同一幀其他腳本的取料先於本站 LateUpdate 的 Tap。</summary>
		public const int ExecutionOrder = 1000;

		// Properties
		/// <summary>初始化成功、可以使用。為 false 時（初始化前或因設定錯誤停用）查詢回傳空值、取料一律失敗。</summary>
		public bool IsReady => _phase == StationPhase.Ready;
		/// <summary>格數（列優先索引，index = row × <see cref="SlotColumns"/> + col）。未就緒時為 0。</summary>
		public int SlotCount => IsReady ? _state.SlotCount : 0;
		/// <summary>欄數（初始化時取自 GameConfig）。未就緒時為 0。</summary>
		public int SlotColumns => IsReady ? _slotColumns : 0;
		/// <summary>列數（無條件進位：格數不能被欄數整除時最後一列不滿）。未就緒時為 0。</summary>
		public int SlotRows => SlotColumns > 0 ? (SlotCount + SlotColumns - 1) / SlotColumns : 0;

		// Public
		public override async UniTask Initialize()
		{
			await base.Initialize();

			// 重新初始化時先清掉上一次的狀態與訂閱
			Shutdown();

			if (!TryCreateState(out FridgeState state))
			{
				_phase = StationPhase.Disabled;
				enabled = false;
				return;
			}

			_state = state;
			_slotColumns = _config.SlotColumns;
			_phase = StationPhase.Ready;
			// 先前初始化失敗（Disabled）時元件被停用；這次成功就恢復，Update / LateUpdate 才會執行
			enabled = true;
			EventBus.InputTapped.Subscribe(OnInputTapped);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			SubscribeDebugLog();
#endif

			// [Step 9 存檔] 讀檔流程插在這裡（第一次 Tick 之前）：
			// FridgeState.Import(快照) → ClockRollbackDetector.Check(存檔的 last_active, GameClock.Now, 門檻) → 判定為回調時 RestartCountdowns(GameClock.Now, SpeedLevel)。
			// 第一次 Tick：讓倒數立即開始（第一幀的 GetRemainingSeconds / GetProgress 就有值）；讀檔後這一次即結算離線期間的產出。
			EnqueueProductions(_state.Tick(GameClock.Now, SpeedLevel));
			// 初始狀態：兩條產線各發一次（M1 沒有類別格，類別格產線為 NoSlots）
			EnqueueLineStates(force: true);
			Flush();
		}

		/// <summary>
		/// 取走某格食材（手動點擊或訂單取料；技術文件 3「冰箱 → 砧板於取料瞬間邏輯轉移」）。以本幀 now 呼叫 <see cref="FridgeState.Take"/>，
		/// 成功時依序發布結算產出、FridgeSlotChanged(Taken)、IngredientTaken、有變化的產線狀態。
		/// 回傳 false（不改狀態、不發事件）的情況：空格、未就緒、索引或取用者不合法（後兩者記錄錯誤）、
		/// 其他發布者正在派發本站的事件（見類別說明「重入」）。參數不合法時不拋例外。
		/// 空格時不呼叫 Take：到期的倒數由下一次 Tick 產出，結果與在此結算相同。
		/// </summary>
		/// <param name="slotIndex">格索引（0 ~ <see cref="SlotCount"/> − 1）。</param>
		/// <param name="taker">取用者（手動 / 訂單）。</param>
		/// <param name="ingredientId">取走的食材 id；失敗時為 null。</param>
		public bool TryTake(int slotIndex, IngredientTaker taker, out string ingredientId)
		{
			ingredientId = null;
			if (!IsReady)
			{
				Debug.LogWarning($"[FridgeStation] TryTake(slot {slotIndex}) ignored: the fridge station is {_phase}.", this);
				return false;
			}
			if (!IsValidSlot(slotIndex))
			{
				Debug.LogError($"[FridgeStation] TryTake: slot index {slotIndex} is out of range [0, {_state.SlotCount}).", this);
				return false;
			}
			// 必須在 Take 之前檢查：取用者不合法時 IngredientTakenPayload 會拋例外，那時狀態已經改了
			if (!Enum.IsDefined(typeof(IngredientTaker), taker))
			{
				Debug.LogError($"[FridgeStation] TryTake: unknown ingredient taker {taker}.", this);
				return false;
			}
			if (!_isFlushing && TryGetForeignDispatch(out string channelName))
			{
				Debug.LogError(
					$"[FridgeStation] TryTake(slot {slotIndex}) rejected: called while another publisher is dispatching '{channelName}'; " +
					"the fridge events would be dropped as re-entrant. Take after the callback returns instead.", this);
				return false;
			}
			if (_state.GetContent(slotIndex) == null) return false;

			FridgeTakeResult result = _state.Take(slotIndex, GameClock.Now, SpeedLevel);
			// 先發布結算造成的產出，再發布取用（FridgeTakeResult 的約定）
			EnqueueProductions(result.Produced);
			string id = result.IngredientId;
			if (id != null)
			{
				_pending.Enqueue(PendingEvent.ForSlotChanged(new FridgeSlotChangedPayload(slotIndex, null, FridgeSlotChangeReason.Taken)));
				_pending.Enqueue(PendingEvent.ForTaken(new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, slotIndex, id, taker)));
			}
			EnqueueLineStates(force: false);
			Flush();

			ingredientId = id;
			return id != null;
		}

		/// <summary>該格內容（食材 id）；空格或未就緒時回傳 null。索引不合法時記錄錯誤並回傳 null。</summary>
		public string GetContent(int slotIndex)
		{
			if (!IsReady) return null;
			if (!IsValidSlot(slotIndex))
			{
				Debug.LogError($"[FridgeStation] GetContent: slot index {slotIndex} is out of range [0, {_state.SlotCount}).", this);
				return null;
			}
			return _state.GetContent(slotIndex);
		}

		/// <summary>產線狀態（由目前格子內容即時推得；發布期間可能比正在派發的事件新）。未就緒時回傳 NoSlots。</summary>
		public FridgeLineStatus GetLineStatus(FridgeLineKind line)
		{
			if (!CanQueryLine(line)) return FridgeLineStatus.NoSlots;
			return _state.GetLineStatus(line);
		}

		/// <summary>
		/// 該產線的倒數格（與 FridgeLineStateChangedPayload 相同語意）：只在 Counting 時 ≥ 0，其餘狀態（含 NoIngredients）與未就緒時為 -1。
		/// </summary>
		public int GetCountdownSlot(FridgeLineKind line)
		{
			if (!CanQueryLine(line)) return FridgeLineStateChangedPayload.NoCountdownSlot;
			return CountdownSlotOf(line, _state.GetLineStatus(line));
		}

		/// <summary>該產線在本幀 now 的完成比例（0~1，供進度條）；沒有進行中的倒數或未就緒時回傳 0。</summary>
		public double GetProgress(FridgeLineKind line)
		{
			if (!CanQueryLine(line)) return 0d;
			return _state.GetProgress(line, GameClock.Now);
		}

		/// <summary>該產線在本幀 now 的剩餘秒數（≥ 0）；沒有進行中的倒數或未就緒時回傳 0（以 <see cref="GetLineStatus"/> 區分）。</summary>
		public double GetRemainingSeconds(FridgeLineKind line)
		{
			if (!CanQueryLine(line)) return 0d;
			return _state.GetRemainingSeconds(line, GameClock.Now);
		}

		// Private
		/// <summary>冰箱站生命週期。</summary>
		private enum StationPhase
		{
			/// <summary>尚未初始化（GameManager 非同步初始化中，Update 可能先跑）。</summary>
			Uninitialized = 0,
			/// <summary>可以使用：每幀 Tick、處理輸入與取料。</summary>
			Ready = 1,
			/// <summary>初始化失敗（設定錯誤），已記錄錯誤並停用。</summary>
			Disabled = 2,
		}

		private enum PendingEventKind
		{
			IngredientGenerated = 0,
			FridgeSlotChanged = 1,
			FridgeLineStateChanged = 2,
			IngredientTaken = 3,
		}

		/// <summary>待發布的冰箱事件。payload 在排入時建立（不合法時於操作當下拋出，而非延到發布時）。</summary>
		private readonly struct PendingEvent
		{
			// Constructor
			private PendingEvent(PendingEventKind kind, FridgeProduction production, FridgeSlotChangedPayload slotChange,
				FridgeLineStateChangedPayload lineState, IngredientTakenPayload taken)
			{
				Kind = kind;
				Production = production;
				SlotChange = slotChange;
				LineState = lineState;
				Taken = taken;
			}

			// Properties
			public PendingEventKind Kind { get; }
			public FridgeProduction Production { get; }
			public FridgeSlotChangedPayload SlotChange { get; }
			public FridgeLineStateChangedPayload LineState { get; }
			public IngredientTakenPayload Taken { get; }

			// Public
			public static PendingEvent ForGenerated(FridgeProduction production) =>
				new PendingEvent(PendingEventKind.IngredientGenerated, production, default, default, default);

			public static PendingEvent ForSlotChanged(FridgeSlotChangedPayload payload) =>
				new PendingEvent(PendingEventKind.FridgeSlotChanged, default, payload, default, default);

			public static PendingEvent ForLineStateChanged(FridgeLineStateChangedPayload payload) =>
				new PendingEvent(PendingEventKind.FridgeLineStateChanged, default, default, payload, default);

			public static PendingEvent ForTaken(IngredientTakenPayload payload) =>
				new PendingEvent(PendingEventKind.IngredientTaken, default, default, default, payload);
		}

		/// <summary>M1 固定的 fridge_speed 升級等級。M3 起改由存檔 upgrades.fridge_speed 提供（取代 <see cref="SpeedLevel"/> 的實作）。</summary>
		private const int M1FridgeSpeedLevel = 0;

		/// <summary>以 (int)FridgeLineKind 為索引的產線清單（與 FridgeState 相同慣例）。</summary>
		private static readonly FridgeLineKind[] Lines = { FridgeLineKind.Normal, FridgeLineKind.Category };

		/// <summary>本站發布的頻道（頻道實例由 EventBus 建立後不再替換，ResetAll 只清訂閱）。</summary>
		private static readonly EventChannelBase[] PublishedChannels =
		{
			EventBus.IngredientGenerated,
			EventBus.FridgeSlotChanged,
			EventBus.FridgeLineStateChanged,
			EventBus.IngredientTaken,
		};

		/// <summary>傳給 Tick / Tap / Take 的速度等級（唯一取用點；M3 接升級系統時只改這裡）。</summary>
		private int SpeedLevel => M1FridgeSpeedLevel;

		private void Update()
		{
			// GameManager 以非同步依序初始化各 manager，Update 可能早於本站初始化完成
			if (!IsReady) return;

			EnqueueProductions(_state.Tick(GameClock.Now, SpeedLevel));
			EnqueueLineStates(force: false);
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
				EnqueueProductions(_state.Tap(now, SpeedLevel));
			}
			EnqueueLineStates(force: false);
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
			// 不立即 Tap：記數到本幀 LateUpdate 再以同一個 now 處理，保證同一幀的取料（Take）先於 Tap
			if (!IsReady || !isActiveAndEnabled) return;
			_pendingTaps++;
		}

		/// <summary>建立 FridgeState。失敗時記錄錯誤並回傳 false（不拋例外，不中斷 GameManager 的初始化）。</summary>
		private bool TryCreateState(out FridgeState state)
		{
			state = null;
			if (_config == null)
			{
				Debug.LogError("[FridgeStation] GameConfig is not assigned in the Inspector. The fridge station is disabled.", this);
				return false;
			}

			int slotCount = _config.InitialSlotCount;
			int columns = _config.SlotColumns;
			if (slotCount <= 0 || columns <= 0)
			{
				Debug.LogError(
					$"[FridgeStation] GameConfig slot count ({slotCount}) and slot columns ({columns}) must be greater than 0. The fridge station is disabled.", this);
				return false;
			}
			if (slotCount % columns != 0)
			{
				Debug.LogWarning(
					$"[FridgeStation] GameConfig slot count ({slotCount}) is not divisible by slot columns ({columns}); the last row will be partial.", this);
			}

			IReadOnlyList<IngredientData> pool = GetIngredientPool();
			int seed = ChooseSeed();
			try
			{
				FridgeParams parameters = _config.ToFridgeParams();
				// M1 沒有類別格：全部為普通格（列優先索引）
				var slots = new FridgeSlotDefinition[slotCount];
				for (int i = 0; i < slots.Length; i++)
				{
					slots[i] = FridgeSlotDefinition.Normal;
				}
				var selector = new UniformIngredientSelector(pool, new SystemRandomSource(seed));
				state = new FridgeState(slots, parameters, selector, _config.RecentTapCapacity);
				LogReady(state, parameters, pool.Count, seed);
				return true;
			}
			catch (ArgumentException ex)
			{
				// 含 ArgumentOutOfRangeException：GameConfig 數值不合法（FridgeParams、最近輸入筆數），或食材池內容不合法
				Debug.LogError($"[FridgeStation] Invalid fridge settings: {ex.Message} The fridge station is disabled.", this);
			}
			catch (Exception ex)
			{
				Debug.LogError($"[FridgeStation] Unexpected error while creating the fridge: {ex.GetType().Name}: {ex.Message} The fridge station is disabled.", this);
				Debug.LogException(ex, this);
			}
			state = null;
			return false;
		}

		/// <summary>
		/// 食材池取自 DefinitionManager（必須排在本站之前初始化）。取不到、或載入流程尚未跑完（_managerList 排序錯誤）時記錄錯誤並以空池繼續：
		/// 產線會停在 NoIngredients（選擇器建構時複製食材池，之後 DefinitionManager 才載入完成也不會生效）。
		/// </summary>
		private IReadOnlyList<IngredientData> GetIngredientPool()
		{
			DefinitionManager definitions = DefinitionManager.Instance;
			if (definitions == null)
			{
				Debug.LogError(
					"[FridgeStation] DefinitionManager is not in the scene. " +
					"The fridge starts with an empty ingredient pool (NoIngredients).", this);
				return Array.Empty<IngredientData>();
			}
			if (!definitions.IsLoaded)
			{
				Debug.LogError(
					"[FridgeStation] DefinitionManager has not finished loading: GameManager._managerList order is wrong — " +
					"FridgeStation must be listed after DefinitionManager. The fridge starts with an empty ingredient pool (NoIngredients).", this);
				return Array.Empty<IngredientData>();
			}

			IReadOnlyList<IngredientData> pool = definitions.Ingredients ?? Array.Empty<IngredientData>();
			if (pool.Count == 0)
			{
				Debug.LogWarning("[FridgeStation] The ingredient pool is empty; the normal line will stay NoIngredients.", this);
			}
			return pool;
		}

		/// <summary>亂數種子由 Runtime 決定（SystemRandomSource 不提供無種子建構）。Editor / 開發版可在 Inspector 指定固定種子以重現。</summary>
		private int ChooseSeed()
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			if (_useFixedSeed) return _fixedSeed;
#endif
			return Environment.TickCount;
		}

		private void LogReady(FridgeState state, FridgeParams parameters, int poolCount, int seed)
		{
			string message = FormattableString.Invariant(
				$"[FridgeStation] Ready: {state.SlotCount} slots ({_config.SlotColumns} columns), {poolCount} ingredients in pool, {parameters}, speed level {SpeedLevel}.");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			message += FormattableString.Invariant($" Random seed {seed}{(_useFixedSeed ? " (fixed)" : string.Empty)}.");
#endif
			Debug.Log(message, this);
		}

		/// <summary>清掉狀態、訂閱與待發布事件，回到 Uninitialized。</summary>
		private void Shutdown()
		{
			EventBus.InputTapped.Unsubscribe(OnInputTapped);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			UnsubscribeDebugLog();
#endif
			_phase = StationPhase.Uninitialized;
			_state = null;
			_slotColumns = 0;
			_pendingTaps = 0;
			_pending.Clear();
		}

		private void EnqueueProductions(IReadOnlyList<FridgeProduction> produced)
		{
			for (int i = 0; i < produced.Count; i++)
			{
				FridgeProduction production = produced[i];
				_pending.Enqueue(PendingEvent.ForGenerated(production));
				_pending.Enqueue(PendingEvent.ForSlotChanged(
					new FridgeSlotChangedPayload(production.SlotIndex, production.IngredientId, FridgeSlotChangeReason.Produced)));
			}
		}

		/// <summary>比對兩條產線的（狀態、倒數格）與上次排入的值，有變化（或 force）才排入 FridgeLineStateChanged。</summary>
		private void EnqueueLineStates(bool force)
		{
			for (int i = 0; i < Lines.Length; i++)
			{
				FridgeLineKind line = Lines[i];
				FridgeLineStatus status = _state.GetLineStatus(line);
				int slot = CountdownSlotOf(line, status);
				int index = (int)line;
				if (!force && status == _publishedStatus[index] && slot == _publishedSlot[index]) continue;

				_publishedStatus[index] = status;
				_publishedSlot[index] = slot;
				_pending.Enqueue(PendingEvent.ForLineStateChanged(new FridgeLineStateChangedPayload(line, status, slot)));
			}
		}

		/// <summary>依序發布佇列中的事件。巢狀呼叫（事件回呼內再取料）時直接返回，由外層迴圈接著發布新排入的事件。</summary>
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
				case PendingEventKind.IngredientGenerated:
					EventBus.IngredientGenerated.Publish(pending.Production);
					break;
				case PendingEventKind.FridgeSlotChanged:
					EventBus.FridgeSlotChanged.Publish(pending.SlotChange);
					break;
				case PendingEventKind.FridgeLineStateChanged:
					EventBus.FridgeLineStateChanged.Publish(pending.LineState);
					break;
				case PendingEventKind.IngredientTaken:
					EventBus.IngredientTaken.Publish(pending.Taken);
					break;
				default:
					Debug.LogError($"[FridgeStation] Unknown pending event kind {pending.Kind}.");
					break;
			}
		}

		/// <summary>本站會發布的頻道中，是否有正被其他發布者派發中的（本站自己發布時 <see cref="_isFlushing"/> 為 true，不會呼叫此檢查）。</summary>
		private static bool TryGetForeignDispatch(out string channelName)
		{
			for (int i = 0; i < PublishedChannels.Length; i++)
			{
				if (PublishedChannels[i].IsDispatching)
				{
					channelName = PublishedChannels[i].Name;
					return true;
				}
			}
			channelName = null;
			return false;
		}

		/// <summary>倒數格（payload 語意）：只有 Counting 有倒數格，其餘狀態一律 -1。</summary>
		private int CountdownSlotOf(FridgeLineKind line, FridgeLineStatus status) =>
			status == FridgeLineStatus.Counting ? _state.GetCountdownSlot(line) : FridgeLineStateChangedPayload.NoCountdownSlot;

		private bool IsValidSlot(int slotIndex) => slotIndex >= 0 && slotIndex < _state.SlotCount;

		/// <summary>已就緒且產線種類合法。種類不合法時記錄錯誤（呼叫端的 bug）。</summary>
		private bool CanQueryLine(FridgeLineKind line)
		{
			if (!IsReady) return false;
			if (line != FridgeLineKind.Normal && line != FridgeLineKind.Category)
			{
				Debug.LogError($"[FridgeStation] Unknown fridge line kind {line}.", this);
				return false;
			}
			return true;
		}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
		// --- 除錯工具（Editor / 開發版；正式版不含）---
		// 冰箱 UI 已於 Step 3 完成；這些工具用於不經 UI 檢查冰箱：事件 log 與 Inspector 的 ContextMenu（元件右上角 ⋮ 選單）。
		// log 訂閱者經 EventBus 收事件（與 UI 相同路徑），因此也能驗證事件確實有發布。

		private void SubscribeDebugLog()
		{
			EventBus.IngredientGenerated.Subscribe(LogIngredientGenerated);
			EventBus.FridgeSlotChanged.Subscribe(LogFridgeSlotChanged);
			EventBus.IngredientTaken.Subscribe(LogIngredientTaken);
			EventBus.FridgeLineStateChanged.Subscribe(LogFridgeLineStateChanged);
		}

		private void UnsubscribeDebugLog()
		{
			EventBus.IngredientGenerated.Unsubscribe(LogIngredientGenerated);
			EventBus.FridgeSlotChanged.Unsubscribe(LogFridgeSlotChanged);
			EventBus.IngredientTaken.Unsubscribe(LogIngredientTaken);
			EventBus.FridgeLineStateChanged.Unsubscribe(LogFridgeLineStateChanged);
		}

		private void LogIngredientGenerated(FridgeProduction production) => LogEvent($"IngredientGenerated {production}");
		private void LogFridgeSlotChanged(FridgeSlotChangedPayload payload) => LogEvent(payload.ToString());
		private void LogIngredientTaken(IngredientTakenPayload payload) => LogEvent(payload.ToString());
		private void LogFridgeLineStateChanged(FridgeLineStateChangedPayload payload) => LogEvent(payload.ToString());

		/// <summary>事件 log（可於 Inspector 隨時開關）。t = 距 session 開始的秒數，方便確認產出間隔。</summary>
		private void LogEvent(string text)
		{
			if (!_logEvents) return;
			Debug.Log(FormattableString.Invariant($"[FridgeStation] t={GameClock.SessionElapsedSeconds:F2}s {text}"), this);
		}

		[ContextMenu("Debug/Publish InputTapped")]
		private void DebugPublishInputTapped()
		{
			if (!Application.isPlaying)
			{
				Debug.LogWarning("[FridgeStation] Debug commands only work in Play Mode.", this);
				return;
			}
			EventBus.InputTapped.Publish();
			Debug.Log("[FridgeStation] Debug: published InputTapped (the fridge applies it in the next LateUpdate).", this);
		}

		// 注意：本指令直接 TryTake，不會先確認生產鏈站（砧板佇列）還能排入（冰箱站刻意不引用生產鏈站，兩站只經 EventBus 溝通；
		// 冰箱 UI 取料前讀生產鏈站 CanEnqueue 的檢查於 Step 7e 加入，本指令不會有）。生產鏈已達統一上限（「鍋已滿」）時，
		// 食材照樣離開冰箱、但砧板拒收而遺失。生產鏈站在場景中且已就緒時，才保證以 LogError 記下被拒的食材 id
		// （在場景中但未就緒時也會盡量記錄；場景中沒有生產鏈站時食材無聲消失）。只在確定還有空間時使用。
		[ContextMenu("Debug/Take First Filled Slot")]
		private void DebugTakeFirstFilledSlot()
		{
			if (!Application.isPlaying || !IsReady)
			{
				Debug.LogWarning($"[FridgeStation] Debug commands need Play Mode and a ready fridge (current: {_phase}).", this);
				return;
			}
			for (int i = 0; i < _state.SlotCount; i++)
			{
				if (_state.GetContent(i) == null) continue;

				bool taken = TryTake(i, IngredientTaker.Manual, out string id);
				Debug.Log(taken
					? $"[FridgeStation] Debug: took '{id}' from slot {i}."
					: $"[FridgeStation] Debug: failed to take slot {i}.", this);
				return;
			}
			Debug.Log("[FridgeStation] Debug: every slot is empty; nothing to take.", this);
		}

		[ContextMenu("Debug/Log Fridge State")]
		private void DebugLogFridgeState()
		{
			if (!Application.isPlaying || !IsReady)
			{
				Debug.LogWarning($"[FridgeStation] Debug commands need Play Mode and a ready fridge (current: {_phase}).", this);
				return;
			}

			var sb = new StringBuilder();
			sb.Append(FormattableString.Invariant($"[FridgeStation] State at t={GameClock.SessionElapsedSeconds:F2}s"));
			for (int row = 0; row < SlotRows; row++)
			{
				sb.Append("\n  row ").Append(row).Append(':');
				for (int col = 0; col < _slotColumns; col++)
				{
					int slot = row * _slotColumns + col;
					if (slot >= _state.SlotCount) break;
					sb.Append(' ').Append(_state.GetContent(slot) ?? "-");
				}
			}
			for (int i = 0; i < Lines.Length; i++)
			{
				FridgeLineKind line = Lines[i];
				sb.Append(FormattableString.Invariant(
					$"\n  {line}: {GetLineStatus(line)}, countdown slot {GetCountdownSlot(line)}, remaining {GetRemainingSeconds(line):F2}s, progress {GetProgress(line):F3}"));
			}
			sb.Append(FormattableString.Invariant(
				$"\n  taps: total {_state.TotalTaps}, reduced {_state.TotalReducedSeconds:F2}s, pending {_pendingTaps}"));
			Debug.Log(sb.ToString(), this);
		}
#endif

		// Variable
		private StationPhase _phase = StationPhase.Uninitialized;
		private FridgeState _state;
		private int _slotColumns;
		/// <summary>本幀收到、尚未處理的 InputTapped 次數（於 LateUpdate 處理）。</summary>
		private int _pendingTaps;
		/// <summary>待發布事件（依排入順序發布）。</summary>
		private readonly Queue<PendingEvent> _pending = new Queue<PendingEvent>();
		/// <summary>正在發布佇列中的事件（巢狀取料只排入、不另外發布）。</summary>
		private bool _isFlushing;
		/// <summary>最後一次排入的產線狀態與倒數格（以 (int)FridgeLineKind 為索引），用來判斷是否有變化。</summary>
		private readonly FridgeLineStatus[] _publishedStatus = new FridgeLineStatus[Lines.Length];
		private readonly int[] _publishedSlot = new int[Lines.Length];

		// Serialized properties
		[Tooltip("全域遊戲常數（產線秒數、輸入減少秒數、最近輸入保存筆數、格數、欄數）。")]
		[SerializeField] private GameConfig _config;

		// 除錯設定只在 Editor / 開發版讀取。欄位本身不以 #if 包住：序列化欄位在不同建置間存在與否不一致，
		// 會造成場景序列化版面不符；正式版只是不讀取它們（故關閉「未使用」警告）。
#pragma warning disable 0169, 0414, 0649
		[Header("Debug (Editor / Development Build only)")]
		[Tooltip("在 Console 記錄冰箱事件（產出、格子變動、取用、產線狀態變化）。Play 中可隨時切換。")]
		[SerializeField] private bool _logEvents = true;

		[Tooltip("使用固定亂數種子（重現食材產出順序用）。關閉時以 Environment.TickCount 為種子，並記錄在 Ready log。")]
		[SerializeField] private bool _useFixedSeed;

		[Tooltip("固定亂數種子（僅在勾選「使用固定亂數種子」時使用）。")]
		[SerializeField] private int _fixedSeed;
#pragma warning restore 0169, 0414, 0649
	}
}
