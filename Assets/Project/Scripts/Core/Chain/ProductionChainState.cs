using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kitchen.Core.Data;

namespace Kitchen.Core.Chain
{
	/// <summary>
	/// 生產鏈（砧板佇列 → 砧板 → 鍋 / 碟子）的規則模型（技術文件 5.2、5.3 鍋子區；企劃書 3.2、3.3、3.4-D）。純 C#，不依賴 Unity。
	///
	/// 與 <see cref="ChainState"/> 的分工：<see cref="ChainState"/> 是舊的存檔 DTO（技術文件 4.4 chain_state），只負責序列化欄位；
	/// 本類別是執行期的規則模型，以 <see cref="Export"/> / <see cref="Import"/> 與 <see cref="ChainSnapshot"/>（不含絕對時間）互轉。
	/// <see cref="ChainSnapshot"/> 與存檔 DTO 之間的對映在 Step 9 實作。
	///
	/// 結構：
	/// - 砧板一次處理 1 份（<see cref="BoardItem"/>），其餘依先進先出在 <see cref="Queue"/> 等待；閒置時排入立即開始處理。
	/// - 鍋（<see cref="PotContents"/>）：手動開煮（<see cref="StartCook"/>，提前烹調是同一個操作，R6）；烹調工作量固定，不隨份數改變（R2）。
	/// - 碟子（<see cref="Plate"/>，備料區）：緊密清單，移除一個後面往前補（D4）；跨鍋保留，煮完不清（P2-A）。
	///
	/// 砧板完成一份的去向（依完成當下判定，P8-a-A）：
	/// 1. 開煮當下已在砧板 / 佇列上的份數（<see cref="PlateBoundCount"/>，一定是最前面的那幾份）→ 一律上碟，即使鍋子先煮完（D2）。
	/// 2. 否則，烹調中 → 上碟（P1-A，不論模式）。
	/// 3. 否則依當下模式：烹調模式 → 入鍋；備料模式 → 上碟。切換模式即時生效，包括砧板上正在處理的那份。
	///
	/// 容量（P7 統一上限，已定案 2026/12/07）：鍋內（烹調中的那一鍋不算）+ 碟子 + 砧板上 + 佇列中 ≤ PotCapacity，只用來限制 <see cref="Enqueue"/>。
	/// 正常流程下份數只在排入時增加，因此碟子上的每一份都放得進鍋。容量調小（調試面板）或匯入超過容量的快照時不丟食材，
	/// 只是暫時不能再排入；此時既有份數可能暫時超過上限，砧板完成的去向與碟子入鍋照常（不另外拒絕）。
	/// 結算（Tick、以及每個動作開頭的結算）**永遠不會改變** <see cref="CountedPortions"/>：砧板完成只是把一份從砧板移到鍋或碟子，
	/// 煮完清掉的是不計入的烹調中那一鍋，佇列遞補只是從佇列移到砧板。份數只因 Enqueue（+1）、DiscardFromPlate（−1）、
	/// StartCook（鍋內改為不計入）、Import 改變，容量只因 SetParams 改變。因此 <see cref="CanEnqueue"/> 不需要先 Tick 也是準的：
	/// Runtime 可以在 FridgeState.Take 之前讀 CanEnqueue 決定能否取料，之後的 Enqueue（不論 now 往前跳多少或倒退）結果必定相同。
	///
	/// 時間模型：
	/// - Core 不讀時鐘，所有時間由呼叫端傳入 now（秒，double，有限值）。進度以時間點計算（見 <see cref="StationProgress"/>），
	///   單純的時間經過不累加任何欄位，一次大跨度的 Tick 與多次小 Tick 結果一致（幀率無關）。
	/// - 每個動作都先結算到 now 再執行。結算時砧板與鍋子的完成依時間先後處理（鍋子煮完會改變之後完成的砧板食材去向）；
	///   同一時刻同時完成時先結算砧板（該份上碟），再結算鍋子（D2）。「同一時刻」容許 <see cref="StationProgress.CompletionEpsilon"/>（1 微秒）
	///   的捨入誤差：鍋子在這次結算完成時，完成時刻不晚於鍋子 + 1 微秒的砧板份數也視為同時、先結算——不論這次結算的 now 剛好落在哪裡，
	///   判定結果都相同（幀率無關）。代價是變化的時刻可能比 <see cref="SettledTime"/> 晚至多 2 微秒（見 <see cref="ChainChange.Time"/>）。
	/// - 時間只往前：now 小於已結算時間（<see cref="SettledTime"/>）時視為已結算時間——不推進、不產生負進度，動作發生在已結算時間點，
	///   等時間追上後才繼續推進（倒退掉的時間不會被折算為進度）。唯一的例外是 <see cref="Import"/>：讀檔時以讀檔當下的 now 重新開始。
	/// - 離線不推進（R3）：本類別不自行補算經過時間。存檔用 <see cref="Export"/>（快照不含絕對時間），讀檔用 <see cref="Import"/>
	///   從讀檔當下的 now 接著跑，離線期間的時間不折算為進度。
	///
	/// 敲擊（R5、D3）：一次 <see cref="Tap"/> 同時作用在所有 Working 的站（砧板、烹調中的鍋子各 +TapPower），閒置的站不吃、不預存。
	/// 砧板完成一份時，多出的進度（被動與敲擊溢出）帶到下一份，一次溢出足以完成多份時連續完成；佇列空了則多出的不保留。
	/// 鍋子煮完時多出的一律丟掉。
	///
	/// 呼叫順序（使用者 2026/12/07 定案，Step 7）：同一下點擊既取料又敲擊時，Runtime 在同一個 now **先 Enqueue、再 Tap**
	/// （與冰箱的「先 Take、再 Tap」一致）——砧板原本閒置時，新排入的這份立刻吃到這一下（+TapPower）。
	/// 模型本身兩種順序都接受：若先 Tap 再 Enqueue，砧板原本閒置時這一下對砧板無效（不預存），新排入的這份從 0 開始。
	///
	/// 錯誤處理：錯的 index、null / 空白 id、null 參數、未定義的模式、非有限的 now → 拋例外（狀態不變）；
	/// 狀態不允許的動作（滿了、烹調中、鍋空…）→ 回傳 <see cref="ChainResult"/> 帶拒絕原因，不拋例外。
	///
	/// 事件：本類別不發 EventBus。每個動作回傳 <see cref="ChainResult"/>，由 Runtime 依變化清單發布事件（PrepAreaChanged 等）與播放動畫。
	/// 查詢屬性（進度、清單、容量）反映最後一次結算（<see cref="SettledTime"/>）時的狀態；清單屬性是唯讀的即時檢視，需要保存時請複製。
	/// </summary>
	public sealed class ProductionChainState
	{
		// Constructor
		/// <param name="parameters">生產鏈參數。</param>
		/// <param name="initialMode">初始鍋子區模式（P3：首次為烹調模式、之後記住玩家選擇，由呼叫端決定）。</param>
		/// <param name="now">建立時刻（秒，有限值）。</param>
		public ProductionChainState(ProductionChainParams parameters, PotAreaMode initialMode, double now)
		{
			if (parameters == null) throw new ArgumentNullException(nameof(parameters));
			CheckMode(initialMode, nameof(initialMode));
			CheckTime(now);

			_params = parameters;
			_board = new StationProgress(parameters.Board);
			_cook = new StationProgress(parameters.Pot);
			Mode = initialMode;
			SettledTime = now;
			_queueView = _queue.AsReadOnly();
			_potView = _pot.AsReadOnly();
			_plateView = _plate.AsReadOnly();
		}

		// Properties
		/// <summary>目前參數。以 <see cref="SetParams"/> 替換。</summary>
		public ProductionChainParams Params => _params;

		/// <summary>鍋子區模式。以 <see cref="SetMode"/> 切換。</summary>
		public PotAreaMode Mode { get; private set; }

		/// <summary>已結算到的時刻（所有傳入過的 now 的最大值；建構時為建構的 now）。查詢屬性皆以此時刻計算。</summary>
		public double SettledTime { get; private set; }

		// ---- 砧板 ----
		/// <summary>砧板上正在處理的食材 id；null = 砧板閒置（此時佇列必為空）。</summary>
		public string BoardItem => _boardItem;
		/// <summary>砧板正在處理一份（= <see cref="BoardItem"/> 不為 null）。</summary>
		public bool IsBoardWorking => _boardItem != null;
		/// <summary>佇列中等待的食材 id（只含等待中的，不含砧板上那份；先進先出，[0] 為下一份）。</summary>
		public IReadOnlyList<string> Queue => _queueView;
		/// <summary>砧板這一份的進度（工作量，0 ~ Board.WorkRequired；閒置時 0）。</summary>
		public double BoardProgress => _board.GetProgress(SettledTime);
		/// <summary>砧板這一份的完成比例（0 ~ 1；閒置時 0）。</summary>
		public double BoardRatio => _board.GetRatio(SettledTime);
		/// <summary>不敲擊時砧板這一份還需的秒數（閒置時 0）。</summary>
		public double BoardSecondsRemaining => _board.GetSecondsToComplete(SettledTime);

		// ---- 鍋 ----
		/// <summary>鍋內食材 id（依入鍋順序）。烹調中為正在烹調的那一鍋（烹調中不會再增加）。</summary>
		public IReadOnlyList<string> PotContents => _potView;
		/// <summary>是否烹調中。</summary>
		public bool IsCooking => _cook.IsWorking;
		/// <summary>烹調進度（工作量，0 ~ Pot.WorkRequired；未烹調時 0）。</summary>
		public double CookProgress => _cook.GetProgress(SettledTime);
		/// <summary>烹調完成比例（0 ~ 1；未烹調時 0）。</summary>
		public double CookRatio => _cook.GetRatio(SettledTime);
		/// <summary>不敲擊時烹調還需的秒數（未烹調時 0）。</summary>
		public double CookSecondsRemaining => _cook.GetSecondsToComplete(SettledTime);

		// ---- 碟子 ----
		/// <summary>碟子上的食材 id（緊密清單，依上碟順序）。</summary>
		public IReadOnlyList<string> Plate => _plateView;
		/// <summary>
		/// 處理完成後必定上碟的份數（D2）：開煮當下砧板上 + 佇列中的份數，之後每完成其中一份 −1。這些份一定在最前面（砧板上那份 + 佇列前段）。
		/// 再次開煮時重新計算。
		/// </summary>
		public int PlateBoundCount { get; private set; }

		// ---- 容量 ----
		/// <summary>計入統一上限的份數 = 鍋內（烹調中不算）+ 碟子 + 砧板上 + 佇列中。</summary>
		public int CountedPortions => (IsCooking ? 0 : _pot.Count) + _plate.Count + (_boardItem != null ? 1 : 0) + _queue.Count;
		/// <summary>還能排入的份數（≥ 0）。</summary>
		public int RemainingCapacity => Math.Max(0, _params.PotCapacity - CountedPortions);
		/// <summary>是否還能排入（冰箱食材可點擊）。</summary>
		public bool CanEnqueue => CountedPortions < _params.PotCapacity;
		/// <summary>是否可開煮（鍋內 ≥ 1 份且不在烹調中，R6）。</summary>
		public bool CanStartCook => !IsCooking && _pot.Count > 0;

		// Public
		/// <summary>推進到 now：依時間先後結算砧板與鍋子的完成。恆為已接受。</summary>
		public ChainResult Tick(double now)
		{
			CheckTime(now);

			List<ChainChange> changes = null;
			Begin(now, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 一次玩家輸入：先結算到 now，再對此刻 Working 的每一站（砧板、烹調中的鍋子）各加 TapPower，然後再結算一次
		/// （敲擊造成的完成在本方法立即回傳；同時完成時先砧板後鍋子）。閒置的站不受影響、不預存。恆為已接受。
		/// </summary>
		public ChainResult Tap(double now)
		{
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			_board.Tap(t);
			_cook.Tap(t);
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 排入一份食材（手動點擊冰箱食材）。先結算到 now；已達統一上限時拒絕（<see cref="ChainRejectReason.CapacityFull"/>）。
		/// 砧板閒置時立即開始處理，否則排在佇列尾端。烹調中也可以排入（P1-A，完成後上碟）。
		/// </summary>
		/// <param name="ingredientId">食材 id（不可為 null / 空白；是否存在於定義資料由呼叫端檢查）。</param>
		/// <param name="now">排入時刻。</param>
		public ChainResult Enqueue(string ingredientId, double now)
		{
			if (ingredientId == null) throw new ArgumentNullException(nameof(ingredientId));
			if (string.IsNullOrWhiteSpace(ingredientId))
			{
				throw new ArgumentException("Ingredient id must not be empty.", nameof(ingredientId));
			}
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			if (!CanEnqueue) return Result(changes, ChainRejectReason.CapacityFull);

			Add(ref changes, ChainChange.Enqueued(ingredientId, t));
			if (_boardItem == null)
			{
				StartBoard(ingredientId, t, 0d, ref changes);
			}
			else
			{
				_queue.Add(ingredientId);
			}
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 切換鍋子區模式。先以舊模式結算到 now 再切換；切換即時生效（含砧板上正在處理的那份，P8-a-A）。
		/// 與目前模式相同時為已接受、沒有變化。烹調中也可切換（只影響烹調結束後、非 D2 綁定的份數）。
		/// </summary>
		public ChainResult SetMode(PotAreaMode mode, double now)
		{
			CheckMode(mode, nameof(mode));
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			if (Mode != mode)
			{
				Mode = mode;
				Add(ref changes, ChainChange.ModeChanged(mode, t));
				Settle(t, ref changes);
			}
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 開煮（手動開煮與提前烹調是同一個操作，R6）：以當下鍋內內容開煮。先結算到 now；
		/// 烹調中拒絕（<see cref="ChainRejectReason.PotCooking"/>），鍋空拒絕（<see cref="ChainRejectReason.PotEmpty"/>）。
		/// 開煮時 <see cref="PlateBoundCount"/> 重新計算為當下砧板上 + 佇列中的份數（D2）。
		/// </summary>
		public ChainResult StartCook(double now)
		{
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			if (IsCooking) return Result(changes, ChainRejectReason.PotCooking);
			if (_pot.Count == 0) return Result(changes, ChainRejectReason.PotEmpty);

			_cook.Start(t);
			PlateBoundCount = (_boardItem != null ? 1 : 0) + _queue.Count;
			Add(ref changes, ChainChange.CookStarted(_pot, t));
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 把碟子上的一份加入鍋中（加在鍋內尾端；碟子後面的往前補）。烹調中拒絕（R1，<see cref="ChainRejectReason.PotCooking"/>）。
		/// plateIndex 以呼叫當下（結算前）的碟子為準；結算只會在碟子尾端追加，不影響既有索引。索引超出範圍時拋例外。
		/// </summary>
		public ChainResult MovePlateToPot(int plateIndex, double now)
		{
			CheckTime(now);
			CheckPlateIndex(plateIndex);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			if (IsCooking) return Result(changes, ChainRejectReason.PotCooking);

			MovePlateItemToPot(plateIndex, t, ref changes);
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 碟子上的食材全部加入鍋中（依碟子順序，每筆變化的 Index 皆為 0）。
		/// 烹調中拒絕（R1，<see cref="ChainRejectReason.PotCooking"/>）；碟子是空的拒絕（<see cref="ChainRejectReason.PlateEmpty"/>）。
		/// </summary>
		public ChainResult MoveAllPlateToPot(double now)
		{
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			if (IsCooking) return Result(changes, ChainRejectReason.PotCooking);
			if (_plate.Count == 0) return Result(changes, ChainRejectReason.PlateEmpty);

			while (_plate.Count > 0)
			{
				MovePlateItemToPot(0, t, ref changes);
			}
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 丟棄碟子上的一份（碟子後面的往前補）；丟掉的 id 在 <see cref="ChainChangeKind.PlateDiscarded"/> 變化中。烹調中也可以丟棄。
		/// 售價補償不在本類別處理（Runtime / Economy 依變化發布 IngredientDiscarded）。
		/// plateIndex 以呼叫當下（結算前）的碟子為準；索引超出範圍時拋例外。
		/// </summary>
		public ChainResult DiscardFromPlate(int plateIndex, double now)
		{
			CheckTime(now);
			CheckPlateIndex(plateIndex);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			string id = _plate[plateIndex];
			_plate.RemoveAt(plateIndex);
			Add(ref changes, ChainChange.PlateDiscarded(id, plateIndex, t));
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 替換參數（升級或調試面板）。先以舊參數結算到 now 再換：進行中的砧板 / 烹調保留進度
		/// （只換速率 / 敲擊量時工作量不變；WorkRequired 改變時保留比例，見 <see cref="StationProgress.SetParams"/>）。
		/// 容量調小時不丟食材，只是暫時不能再排入。恆為已接受。
		/// </summary>
		public ChainResult SetParams(ProductionChainParams parameters, double now)
		{
			if (parameters == null) throw new ArgumentNullException(nameof(parameters));
			CheckTime(now);

			List<ChainChange> changes = null;
			double t = Begin(now, ref changes);
			_board.SetParams(parameters.Board, t);
			_cook.SetParams(parameters.Pot, t);
			_params = parameters;
			Settle(t, ref changes);
			return Result(changes, ChainRejectReason.None);
		}

		/// <summary>
		/// 匯出目前狀態（<see cref="SettledTime"/> 時的進度，工作量單位；不含絕對時間）。
		/// 本方法不結算：Runtime 存檔前應在同一幀先 <see cref="Tick"/>(now) 並照常處理回傳的變化（發布事件），再呼叫本方法，
		/// 否則存下的是上一次結算時的狀態。
		/// </summary>
		public ChainSnapshot Export() =>
			new ChainSnapshot(Mode, _boardItem, _queue, BoardProgress, _pot, IsCooking, CookProgress, _plate, PlateBoundCount);

		/// <summary>
		/// 以快照取代目前狀態（讀檔），從 now 開始接著跑；參數（<see cref="Params"/>）不變。
		/// - <see cref="SettledTime"/> 直接設為 now（即使早於目前的已結算時刻：快照不含絕對時間，跨 session 的時鐘回調不會讓生產鏈卡住）。
		/// - 砧板與鍋子以快照的進度（工作量）從 now 重新開始（錨點 = (now, 進度)）；離線期間不推進、不補算（R3）。
		/// - 快照的進度 ≥ 目前的 WorkRequired（例：兩次遊玩之間 WorkRequired 變小）時，在下一次 Tick(now) 照常完成並套用溢出規則。
		/// - 超過容量的快照照收：不丟食材，份數降到上限以下前不能再排入。
		/// 本方法不產生變化清單；Runtime 匯入後應立即 Tick(now)、處理回傳的變化，並依匯入後的狀態重建畫面。
		/// </summary>
		/// <param name="snapshot">快照（建構時已驗證）。</param>
		/// <param name="now">讀檔當下的時刻（秒，有限值）。</param>
		public void Import(ChainSnapshot snapshot, double now)
		{
			if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
			CheckTime(now);

			Mode = snapshot.Mode;
			_queue.Clear();
			_queue.AddRange(snapshot.Queue);
			_pot.Clear();
			_pot.AddRange(snapshot.PotContents);
			_plate.Clear();
			_plate.AddRange(snapshot.Plate);
			PlateBoundCount = snapshot.PlateBoundCount;
			SettledTime = now;

			_boardItem = snapshot.BoardItem;
			_board.Reset();
			if (_boardItem != null) _board.Start(now, snapshot.BoardProgress);

			_cook.Reset();
			if (snapshot.IsCooking) _cook.Start(now, snapshot.CookProgress);
		}

		// Private
		private readonly StationProgress _board;
		private readonly StationProgress _cook;
		private readonly List<string> _queue = new List<string>();
		private readonly List<string> _pot = new List<string>();
		private readonly List<string> _plate = new List<string>();
		private readonly ReadOnlyCollection<string> _queueView;
		private readonly ReadOnlyCollection<string> _potView;
		private readonly ReadOnlyCollection<string> _plateView;
		private ProductionChainParams _params;
		private string _boardItem;

		/// <summary>動作的共同開頭：把 now 夾成不早於已結算時刻，結算到該時刻，回傳動作的時刻。</summary>
		private double Begin(double now, ref List<ChainChange> changes)
		{
			double t = now > SettledTime ? now : SettledTime;
			Settle(t, ref changes);
			return t;
		}

		/// <summary>
		/// 結算到 t：依完成時刻先後處理砧板與鍋子的完成（同時完成時先砧板）。
		/// 每次砧板完成都消耗一份、每次煮完都結束烹調，因此迴圈必定結束。
		/// </summary>
		private void Settle(double t, ref List<ChainChange> changes)
		{
			const double eps = StationProgress.CompletionEpsilon;
			SettledTime = t;
			while (true)
			{
				// 閒置的站完成時刻為 +∞
				double boardTime = _board.CompletionTime;
				double cookTime = _cook.CompletionTime;
				bool cookDue = cookTime <= t + eps;
				// 鍋子在這次結算完成時，與它在容差內同時完成的砧板份數也視為到期（先結算砧板）：
				// 否則 t 剛好落在兩者之間的那 1 微秒內時，鍋子會先結算，同刻判定就會隨幀時間而變。
				// 被拉進來的那一份完成時刻可能比 t 晚（≤ 2 微秒），下一份就從那個稍晚的時刻開始（錨點晚於 t）；
				// 之後同一個 t 的敲擊若讓那一份在錨點時就已達標（完成時刻 = 錨點），也算到期——否則要等下一次 Tick 才完成
				// （完成時刻相同，但不會出現在這次敲擊的結果裡）。只認「完成時刻 = 錨點」，不放寬到錨點之後，
				// 所以完成時刻仍不超過 t + 2 微秒，也不會一份接一份往後漂移。
				bool boardDue = boardTime <= t + eps
					|| boardTime <= _board.AnchorTime
					|| (cookDue && boardTime <= cookTime + eps);
				if (!boardDue && !cookDue) return;

				if (boardDue && (!cookDue || boardTime <= cookTime + eps))
				{
					CompleteBoard(t, ref changes);
				}
				else
				{
					CompleteCook(t, ref changes);
				}
			}
		}

		private void CompleteBoard(double t, ref List<ChainChange> changes)
		{
			// 以 max(t, 完成時刻) 結算：同刻視同的那一份完成時刻可能比 t 晚（≤ 2 微秒），完成時刻仍取其本身
			if (!_board.TryComplete(Math.Max(t, _board.CompletionTime), out StationCompletion completion))
			{
				throw new InvalidOperationException("Board portion was expected to be due but could not be completed.");
			}
			string id = _boardItem;
			_boardItem = null;

			ProcessedDestination destination;
			if (PlateBoundCount > 0)
			{
				// D2：開煮當下已在砧板 / 佇列上的份數一律上碟（即使鍋子先煮完）
				PlateBoundCount--;
				destination = ProcessedDestination.Plate;
			}
			else if (IsCooking)
			{
				// P1-A：烹調中處理完成的一律上碟
				destination = ProcessedDestination.Plate;
			}
			else
			{
				// P8-a-A：依完成當下的模式
				destination = Mode == PotAreaMode.Cook ? ProcessedDestination.Pot : ProcessedDestination.Plate;
			}

			List<string> target = destination == ProcessedDestination.Pot ? _pot : _plate;
			target.Add(id);
			Add(ref changes, ChainChange.BoardCompleted(id, destination, target.Count - 1, completion.Time));

			if (_queue.Count > 0)
			{
				// D3：多出的進度帶到下一份（被動多出的時間由「從完成時刻開始」帶過去，敲擊溢出由 OverflowWork 帶過去）
				string next = _queue[0];
				_queue.RemoveAt(0);
				StartBoard(next, completion.Time, completion.OverflowWork, ref changes);
			}
			// 佇列空了：多出的不保留（砧板閒置）
		}

		private void CompleteCook(double t, ref List<ChainChange> changes)
		{
			// 煮完時多出的一律丟掉（不呼叫 Start）
			if (!_cook.TryComplete(t, out StationCompletion completion))
			{
				throw new InvalidOperationException("Cooking was expected to be due but could not be completed.");
			}
			Add(ref changes, ChainChange.CookCompleted(_pot, completion.Time));
			_pot.Clear();
		}

		private void StartBoard(string id, double time, double initialWork, ref List<ChainChange> changes)
		{
			_boardItem = id;
			_board.Start(time, initialWork);
			Add(ref changes, ChainChange.BoardStarted(id, time));
		}

		private void MovePlateItemToPot(int plateIndex, double t, ref List<ChainChange> changes)
		{
			string id = _plate[plateIndex];
			_plate.RemoveAt(plateIndex);
			_pot.Add(id);
			Add(ref changes, ChainChange.PlateMovedToPot(id, plateIndex, t));
		}

		private static void Add(ref List<ChainChange> changes, ChainChange change) =>
			(changes ??= new List<ChainChange>()).Add(change);

		private static ChainResult Result(List<ChainChange> changes, ChainRejectReason reason) =>
			new ChainResult(changes == null ? null : changes.AsReadOnly(), reason);

		private void CheckPlateIndex(int plateIndex)
		{
			if (plateIndex < 0 || plateIndex >= _plate.Count)
			{
				throw new ArgumentOutOfRangeException(nameof(plateIndex), plateIndex, $"Plate index must be in [0, {_plate.Count}).");
			}
		}

		private static void CheckMode(PotAreaMode mode, string paramName)
		{
			if (mode != PotAreaMode.Cook && mode != PotAreaMode.Prep)
			{
				throw new ArgumentOutOfRangeException(paramName, mode, "Unknown pot area mode.");
			}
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
