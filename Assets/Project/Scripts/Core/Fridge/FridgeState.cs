using System;
using System.Collections.Generic;
using Kitchen.Core.Data;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// 冰箱產線模型（企劃書 3.1「格子 = 庫存」「產線模型」、3.2 全局加速；T3 時間戳模型、T16 只整理普通格）。純 C#，不依賴 Unity。
	///
	/// 格子與產線：
	/// - 每格最多 1 個食材 id。格子分屬兩條獨立產線（普通格 / 類別格），各自計算。
	/// - 每條產線一次只倒數一格：該產線格子中「最左上的空格」。格索引必須為列優先（index = row × 欄數 + col），
	///   因此「由左至右、由上而下」= 索引由小到大，本類別不需要知道欄數。
	/// - 倒數目標由當下格子內容即時推得，倒數時間屬於產線而非格子：前方格子被取走時倒數自動移過去，開始 / 完成時間不變（進度帶過去）。
	///
	/// 時間模型（T3，時間戳 + 時間偏移）：
	/// - Core 不讀時鐘，所有推進都由呼叫端傳入 now（秒，double）。模型假設：所有呼叫（含讀檔前後）使用同一條時間軸且大致單調遞增；
	///   為了讓離線時間生效，now 應為 Unix 秒（Runtime 可用「session 開始時的 Unix 秒 + 單調計時器經過秒數」，同時兼顧單調與跨 session 一致）。
	/// - 每條產線有自己的時間偏移 offset（輸入等效果累積減少的秒數），有效時間 E = now + offset。
	/// - 開始倒數時：start = E，target = start + duration（duration = 基礎秒數 ÷ 速度倍率）。E ≥ target 時完成產出。
	/// - 完成後若產線還有空格，下一格從上一格的 target 接續（start = 舊 target）：輸入或 now 大跳躍造成的超出時間會帶到下一格，
	///   一次可產出多個，但每條產線最多填滿自己的空格。
	/// - 產線全滿 / 停產時取消倒數；之後恢復時從「當下的有效時間」重新開始，停產期間不累積（閒置時間不折算為產能）。
	/// - 時間倒退（now 變小）時：E 小於 target，不產出也不給負進度，等時間追上；倒退掉的時間不會被折算為進度。
	/// - 明顯倒退（系統時鐘被往回調，2026/12/04 定案視為作弊）：由讀檔流程以 <see cref="Services.ClockRollbackDetector"/> 判定，
	///   判定成立時呼叫 <see cref="RestartCountdowns"/>，捨棄舊時間軸上的倒數進度、從當下重新倒數；未達門檻的小幅倒退維持上一條的行為。
	/// - Tick / Tap / Take 都會先把產線結算到 now 再動作，因此漏掉幾幀 Tick、或輸入早於本幀 Tick，都不會讓閒置時間變成產能。
	///
	/// 輸入順序：點擊格子也是一次輸入（企劃書 3.2：點在 UI 上也算加速）。同一次點擊既取料又加速時，Runtime 必須固定呼叫順序，
	/// 建議「先 Take、再 Tap」（同一個 now）：
	/// - 兩種順序只在「被取用的產線原本全滿 / 停產」時不同：先 Take 會讓產線從當下開始倒數，接著這一下 Tap 算在新倒數上（−TapSeconds）；
	///   先 Tap 時產線仍全滿，這一下對它不累積（停產不累積），取用後從完整時長開始。
	/// - 建議先 Take：玩家的每一下點擊都會推動冰箱，不會因為剛好點在全滿的冰箱上而這一下對冰箱無效
	///   （同一個動作在滿 / 不滿時效果不同，玩家難以理解）；這一下作用在取用之後確實正在倒數的產線上，不構成預存（最多 TapSeconds）。
	///
	/// 事件：本類別不直接發 EventBus。Tick / Tap / Take 回傳本次產出清單，由 View（Runtime）依回傳結果發布
	/// IngredientGenerated、FridgeSlotChanged、FridgeLineStateChanged 等事件（技術文件 3.2）；Take / Organize 另由呼叫端發布
	/// FridgeSlotChanged / SlotsOrganized。
	/// </summary>
	public sealed class FridgeState
	{
		// Constructor
		/// <param name="slots">格子定義（列優先索引）。至少 1 格，不可含 null。</param>
		/// <param name="parameters">產線參數。</param>
		/// <param name="selector">食材選擇器（產出內容由外部注入）。</param>
		/// <param name="recentTapCapacity">輸入統計保存的最近輸入筆數（&gt; 0，由設定資料提供，見 <see cref="FridgeTapLedger"/>）。</param>
		public FridgeState(IReadOnlyList<FridgeSlotDefinition> slots, FridgeParams parameters, IFridgeIngredientSelector selector, int recentTapCapacity)
		{
			if (slots == null) throw new ArgumentNullException(nameof(slots));
			if (slots.Count == 0) throw new ArgumentException("Fridge must have at least one slot.", nameof(slots));

			_slots = new FridgeSlotDefinition[slots.Count];
			_contents = new string[slots.Count];
			var normal = new List<int>();
			var category = new List<int>();
			for (int i = 0; i < slots.Count; i++)
			{
				FridgeSlotDefinition slot = slots[i] ?? throw new ArgumentException($"Fridge slot {i} must not be null.", nameof(slots));
				_slots[i] = slot;
				(slot.Kind == FridgeLineKind.Normal ? normal : category).Add(i);
			}
			_lineSlots = new[] { normal.ToArray(), category.ToArray() };
			_lineSlotViews = new IReadOnlyList<int>[] { Array.AsReadOnly(_lineSlots[0]), Array.AsReadOnly(_lineSlots[1]) };
			_lines = new[] { new Line(), new Line() };

			Params = parameters;
			Selector = selector;
			_ledger = new FridgeTapLedger(recentTapCapacity);
		}

		// Properties
		/// <summary>
		/// 產線參數。調試面板改設定後可直接替換；進行中的倒數在下一次 Tick / Tap 依「保留已完成比例」規則換算（同速度等級變更）。
		/// </summary>
		public FridgeParams Params
		{
			get => _params;
			set => _params = value ?? throw new ArgumentNullException(nameof(value));
		}

		/// <summary>
		/// 食材選擇器。食材池擴充（解鎖新食材）或切換修飾層時替換；不影響格子內容與進行中的倒數。
		/// 原本因 NoIngredients 停產的產線，在下一次 Tick / Tap 從當下重新開始倒數。
		/// </summary>
		public IFridgeIngredientSelector Selector
		{
			get => _selector;
			set => _selector = value ?? throw new ArgumentNullException(nameof(value));
		}

		public int SlotCount => _slots.Length;

		/// <summary>所有格子都已佔滿。</summary>
		public bool IsFull
		{
			get
			{
				for (int i = 0; i < _contents.Length; i++)
				{
					if (_contents[i] == null) return false;
				}
				return true;
			}
		}

		/// <summary>生涯總輸入次數（見 <see cref="FridgeTapLedger.TotalTaps"/>）。</summary>
		public long TotalTaps => _ledger.TotalTaps;
		/// <summary>生涯實際減少的產線秒數（見 <see cref="FridgeTapLedger.TotalReducedSeconds"/>）。</summary>
		public double TotalReducedSeconds => _ledger.TotalReducedSeconds;

		// Public
		public FridgeSlotDefinition GetSlot(int slotIndex)
		{
			CheckIndex(slotIndex);
			return _slots[slotIndex];
		}

		/// <summary>該格內容（食材 id），空格回傳 null。</summary>
		public string GetContent(int slotIndex)
		{
			CheckIndex(slotIndex);
			return _contents[slotIndex];
		}

		/// <summary>該產線所屬格子的索引（遞增）。</summary>
		public IReadOnlyList<int> GetLineSlots(FridgeLineKind line)
		{
			LineSlots(line);
			return _lineSlotViews[(int)line];
		}

		/// <summary>該產線的格子是否全滿（沒有格子的產線視為不滿，但其狀態為 <see cref="FridgeLineStatus.NoSlots"/>）。</summary>
		public bool IsLineFull(FridgeLineKind line)
		{
			int[] indices = LineSlots(line);
			return indices.Length > 0 && FindTarget(indices) < 0;
		}

		/// <summary>產線狀態（由格子內容與選擇器即時推得）。</summary>
		public FridgeLineStatus GetLineStatus(FridgeLineKind line)
		{
			int[] indices = LineSlots(line);
			if (indices.Length == 0) return FridgeLineStatus.NoSlots;

			int target = FindTarget(indices);
			if (target < 0) return FridgeLineStatus.Full;
			return _selector.CanProduce(Request(line, target)) ? FridgeLineStatus.Counting : FridgeLineStatus.NoIngredients;
		}

		/// <summary>
		/// 該產線的倒數目標格（最左上空格）；沒有空格或沒有格子時回傳 -1。
		/// 狀態為 NoIngredients 時仍回傳目標格（供 UI 在該格顯示「無法產出」），搭配 <see cref="GetLineStatus"/> 判斷。
		/// </summary>
		public int GetCountdownSlot(FridgeLineKind line) => FindTarget(LineSlots(line));

		/// <summary>
		/// 該產線目前的倒數時間狀態（開始 / 完成時間、時間偏移）。
		/// 反映最後一次改變產線狀態的呼叫之後的狀態：Tick / Tap / Take 結算、Import 匯入、RestartCountdowns 重新倒數。
		/// </summary>
		public FridgeLineSnapshot GetLine(FridgeLineKind line)
		{
			LineSlots(line);
			Line state = _lines[(int)line];
			return new FridgeLineSnapshot(state.Active, state.Start, state.Target, state.Offset);
		}

		/// <summary>
		/// 該產線在 now 時的剩餘秒數（max(0, target − (now + offset))）。
		/// 沒有進行中的倒數（全滿、停產、或尚未第一次 Tick）回傳 0；請以 <see cref="GetLineStatus"/> 區分。
		/// 速度等級在上次 Tick 後變更時，換算要到下一次 Tick 才生效。
		/// </summary>
		public double GetRemainingSeconds(FridgeLineKind line, double now)
		{
			CheckTime(now);
			LineSlots(line);
			Line state = _lines[(int)line];
			if (!state.Active) return 0d;
			return Math.Max(0d, state.Target - (now + state.Offset));
		}

		/// <summary>該產線在 now 時的完成比例（0~1，供進度條）；沒有進行中的倒數回傳 0。</summary>
		public double GetProgress(FridgeLineKind line, double now)
		{
			CheckTime(now);
			LineSlots(line);
			Line state = _lines[(int)line];
			if (!state.Active) return 0d;
			double fraction = (now + state.Offset - state.Start) / (state.Target - state.Start);
			return fraction < 0d ? 0d : fraction > 1d ? 1d : fraction;
		}

		/// <summary>時間窗 (now − windowSeconds, now] 內的輸入次數（例：最近 60 秒）。見 <see cref="FridgeTapLedger.CountTapsInWindow"/>。</summary>
		public int CountTapsInWindow(double now, double windowSeconds) => _ledger.CountTapsInWindow(now, windowSeconds);

		/// <summary>最近輸入時間（由舊到新，複本）。</summary>
		public IReadOnlyList<double> GetRecentTapTimes() => _ledger.GetRecentTapTimes();

		/// <summary>
		/// 把所有產線推進到 now。尚未開始倒數且可以倒數的產線從當下開始；到期的倒數依序產出並把超出時間帶到下一格。
		/// 回傳本次產出清單（先普通格產線、再類別格產線，各自依完成先後）；無產出時回傳空清單。
		/// </summary>
		/// <param name="now">目前時間（秒，有限值；見類別說明的時間軸假設）。</param>
		/// <param name="speedLevel">fridge_speed 升級等級（≥ 0）。</param>
		public IReadOnlyList<FridgeProduction> Tick(double now, int speedLevel)
		{
			CheckTime(now);
			double duration = Duration(speedLevel);

			List<FridgeProduction> produced = null;
			Advance(FridgeLineKind.Normal, now, duration, ref produced);
			Advance(FridgeLineKind.Category, now, duration, ref produced);
			return produced ?? (IReadOnlyList<FridgeProduction>)Array.Empty<FridgeProduction>();
		}

		/// <summary>
		/// 一次玩家輸入（點擊或按鍵按下瞬間；按住的自動重複與文字輸入不算，由輸入層過濾）。
		/// 先把各產線結算到 now，再對「此刻正在倒數」的每條產線的 offset 加上 TapSeconds（實際秒數，不受倍率縮放）；
		/// 超過當前格剩餘時間的部分帶到下一格（T3），因此一次輸入可能產出多個（TapSeconds 大於一格的時間時）。
		/// 無論是否有產線在倒數，都會記入輸入統計。結算與輸入造成的產出在本方法立即回傳（不延到下一次 Tick）。
		/// </summary>
		/// <param name="now">輸入時間（秒，有限值）。</param>
		/// <param name="speedLevel">fridge_speed 升級等級（≥ 0）。</param>
		public IReadOnlyList<FridgeProduction> Tap(double now, int speedLevel)
		{
			CheckTime(now);
			double duration = Duration(speedLevel);
			double tap = _params.TapSeconds;

			List<FridgeProduction> produced = null;
			double reduced = 0d;
			for (int li = 0; li < _lines.Length; li++)
			{
				var kind = (FridgeLineKind)li;
				// 先結算到 now：確定「此刻」這條產線是否仍在倒數（可能剛好在上次 Tick 之後填滿）
				Advance(kind, now, duration, ref produced);

				// 只有正在倒數的產線累積 offset。全滿 / 停產的產線若也累積，這些秒數沒有推進任何倒數，
				// 卻會被當成「已預存的減少時間」：只要恢復倒數時的起點不是以有效時間計（例：改以 now 開始、或把 offset 當存量兌換），
				// 全滿時狂敲鍵就會變成之後一次兌現的免費產能；即使目前以有效時間起算而不會兌現，也會讓 offset 與輸入統計失真（防作弊分析用）。
				Line line = _lines[li];
				if (!line.Active || !(tap > 0f)) continue;

				line.Offset += tap;
				double unused = Advance(kind, now, duration, ref produced);
				reduced += tap - Math.Min(tap, unused);
			}

			_ledger.Record(now, reduced);
			return produced ?? (IReadOnlyList<FridgeProduction>)Array.Empty<FridgeProduction>();
		}

		/// <summary>
		/// 取走某格食材，該格變空。
		/// 先把所有產線結算到 now（同 Tick：漏掉的 Tick 或輸入早於本幀 Tick 時，到期的倒數在這裡產出到它們當時的最左上空格；
		/// 產線因此填滿的話，之後的閒置時間不會被折算），再取用：
		/// - 若取用格比目前倒數格更左上，倒數移到該格（開始 / 完成時間不變）；
		/// - 若該產線原本全滿 / 停產而因此可以倒數，從 now 的有效時間重新開始（閒置時間不折算）。
		/// 結算前就是空格時不取用（IngredientId = null）：即使結算剛好在該格產出，那個食材玩家還沒看到，不應被取走。
		/// 結算產生的產出放在 <see cref="FridgeTakeResult.Produced"/>，View 應照常發布。
		/// 參數不合法時拋 <see cref="ArgumentOutOfRangeException"/>（狀態不變）。
		/// </summary>
		/// <param name="slotIndex">格索引。</param>
		/// <param name="now">取用時間（秒，有限值）。</param>
		/// <param name="speedLevel">fridge_speed 升級等級（≥ 0）。</param>
		public FridgeTakeResult Take(int slotIndex, double now, int speedLevel)
		{
			CheckIndex(slotIndex);
			CheckTime(now);
			double duration = Duration(speedLevel);

			bool wasEmpty = _contents[slotIndex] == null;
			List<FridgeProduction> produced = null;
			Advance(FridgeLineKind.Normal, now, duration, ref produced);
			Advance(FridgeLineKind.Category, now, duration, ref produced);

			string id = null;
			if (!wasEmpty)
			{
				id = _contents[slotIndex];
				_contents[slotIndex] = null;
				TryStart(_slots[slotIndex].Kind, now, duration);
			}
			return new FridgeTakeResult(id, produced);
		}

		/// <summary>
		/// 整理格子（T16）：只整理普通格產線——把普通格的食材往左上靠攏（保持原相對順序）。類別格不整理。
		/// 普通格的每一格產出條件相同，整理只會讓倒數目標移到新的最左上空格，倒數時間不變（不影響產能）。
		/// 回傳實際移動的清單（依目的格排序），供 View 播放動畫。
		/// </summary>
		public IReadOnlyList<FridgeSlotMove> Organize()
		{
			List<FridgeSlotMove> moves = null;
			int[] indices = _lineSlots[(int)FridgeLineKind.Normal];
			int write = 0;
			for (int read = 0; read < indices.Length; read++)
			{
				int from = indices[read];
				string id = _contents[from];
				if (id == null) continue;

				int to = indices[write++];
				if (to == from) continue;

				_contents[to] = id;
				_contents[from] = null;
				(moves ??= new List<FridgeSlotMove>()).Add(new FridgeSlotMove(from, to, id));
			}
			return moves ?? (IReadOnlyList<FridgeSlotMove>)Array.Empty<FridgeSlotMove>();
		}

		/// <summary>匯出目前狀態（格子內容 + 每條產線的倒數時間與偏移 + 輸入統計）。</summary>
		public FridgeSnapshot Export() =>
			new FridgeSnapshot(_contents, GetLine(FridgeLineKind.Normal), GetLine(FridgeLineKind.Category), _ledger.Export());

		/// <summary>
		/// 匯入狀態。格數必須與本冰箱相同，否則拋 <see cref="ArgumentException"/>（狀態不變）。
		/// 食材 id 是否存在於定義資料由呼叫端（讀檔流程）檢查，本方法不驗證。
		/// 快照中標示倒數、但依格子內容已無法倒數（全滿 / 無食材）的產線，匯入時取消倒數。
		/// 已過完成時間的倒數在下一次 Tick 產出（並把超出時間帶到下一格），用來結算離線期間。
		/// </summary>
		public void Import(FridgeSnapshot snapshot)
		{
			if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
			if (snapshot.SlotContents.Count != _contents.Length)
			{
				throw new ArgumentException(
					$"Snapshot has {snapshot.SlotContents.Count} slots but the fridge has {_contents.Length}.", nameof(snapshot));
			}

			for (int i = 0; i < _contents.Length; i++) _contents[i] = snapshot.SlotContents[i];
			for (int li = 0; li < _lines.Length; li++)
			{
				var kind = (FridgeLineKind)li;
				FridgeLineSnapshot source = snapshot.GetLine(kind);
				Line line = _lines[li];
				line.Active = source.HasCountdown && GetLineStatus(kind) == FridgeLineStatus.Counting;
				line.Start = line.Active ? source.StartTime : 0d;
				line.Target = line.Active ? source.TargetTime : 0d;
				line.Duration = line.Active ? source.TargetTime - source.StartTime : 0d;
				line.Offset = source.TimeOffset;
			}
			_ledger.Import(snapshot.TapStats);
		}

		/// <summary>
		/// 從當下重新倒數（時鐘回調處理，2026/12/04 定案）：系統時鐘被明顯往回調時，捨棄舊時間軸上的倒數進度。
		/// 讀檔流程：<see cref="Import"/> → <see cref="Services.ClockRollbackDetector.Check"/> 判定為回調 → 本方法 → 第一次 <see cref="Tick"/>。
		/// - 不結算經過時間、不產出：舊時間軸上的時間正是要捨棄的，已到期但尚未產出的倒數也一併捨棄。
		/// - 依格子內容可以倒數的產線：以 now 的有效時間（now + offset）為開始、開始 + 目前等級的時長為完成時間，重新開始；
		///   倒退前已完成的進度不折算到新倒數。
		/// - 無法倒數的產線（全滿 / NoSlots / NoIngredients）：原本在倒數者取消倒數（例：倒數中換成無法產出的選擇器後尚未 Tick），
		///   原本就沒有倒數者維持無倒數；之後恢復時照常從當下的有效時間開始。
		/// - 不改格子內容、時間偏移與輸入統計（防作弊分析的資料保留原樣；最近輸入時間仍在舊時間軸上，
		///   晚於 now 的紀錄不計入 <see cref="CountTapsInWindow"/>）。產線狀態與倒數格不變，呼叫端不需另發事件。
		/// 參數不合法時拋 <see cref="ArgumentOutOfRangeException"/>（狀態不變）。
		/// </summary>
		/// <param name="now">目前時間（秒，有限值；回調後時鐘的時間）。</param>
		/// <param name="speedLevel">fridge_speed 升級等級（≥ 0）。</param>
		public void RestartCountdowns(double now, int speedLevel)
		{
			CheckTime(now);
			double duration = Duration(speedLevel);

			for (int li = 0; li < _lines.Length; li++)
			{
				// 先取消再依格子內容重新判定：可以倒數者從 now 的有效時間開始，否則保持取消（無倒數）
				_lines[li].Active = false;
				TryStart((FridgeLineKind)li, now, duration);
			}
		}

		// Private
		private sealed class Line
		{
			/// <summary>是否有進行中的倒數。</summary>
			public bool Active;
			/// <summary>倒數開始 / 完成時間（有效時間）。</summary>
			public double Start;
			public double Target;
			/// <summary>目前倒數使用的時長（用來偵測速度等級 / 參數變更；以計算值比對，不受 Target − Start 的捨入影響）。</summary>
			public double Duration;
			/// <summary>累積時間偏移（≥ 0）：倒數中加到這條產線的輸入秒數總和（含填滿 / 停產時未用到的超出部分）。</summary>
			public double Offset;
		}

		// 完成判定的容差（秒）：Unix 秒量級（約 1.7e9）下 double 的解析度約 2.4e-7 秒，取 1 微秒吸收捨入誤差
		private const double CompletionEpsilon = 1e-6;

		private readonly FridgeSlotDefinition[] _slots;
		private readonly string[] _contents;
		// 以 (int)FridgeLineKind 為索引
		private readonly int[][] _lineSlots;
		private readonly IReadOnlyList<int>[] _lineSlotViews;
		private readonly Line[] _lines;
		private readonly FridgeTapLedger _ledger;
		private IFridgeIngredientSelector _selector;
		private FridgeParams _params;

		/// <summary>目前等級下產出 1 個的實際秒數（&gt; 0）。唯一來源為 <see cref="FridgeParams.EffectiveIntervalSeconds"/>，與 UI 一致。</summary>
		private double Duration(int speedLevel) => _params.EffectiveIntervalSeconds(speedLevel);

		/// <summary>
		/// 把一條產線推進到 now。
		/// 回傳值：若本次因填滿或目標格無法產出而停產，回傳停產當下有效時間超出倒數起點的秒數（沒有換到產出的時間）；否則回傳 0。
		/// </summary>
		private double Advance(FridgeLineKind kind, double now, double duration, ref List<FridgeProduction> produced)
		{
			Line line = _lines[(int)kind];
			int[] indices = _lineSlots[(int)kind];
			double effective = now + line.Offset;
			bool first = true;
			// 每次產出都會填滿一格，迴圈次數以空格數為上限
			while (true)
			{
				int target = FindTarget(indices);
				FridgeProductionRequest request = target >= 0 ? Request(kind, target) : default;
				if (target < 0 || !_selector.CanProduce(request))
				{
					double unused = line.Active ? Math.Max(0d, effective - line.Start) : 0d;
					line.Active = false;
					return unused;
				}

				if (!line.Active)
				{
					StartAt(line, effective, duration);
				}
				else if (first && line.Duration != duration)
				{
					Rescale(line, effective, duration);
				}
				first = false;

				if (effective < line.Target - CompletionEpsilon) return 0d;

				Produce(kind, target, request, ref produced);
				// 接續：下一格從上一格的完成時間開始，超出的時間帶過去
				line.Start = line.Target;
				line.Duration = duration;
				line.Target = line.Start + duration;
			}
		}

		/// <summary>產線沒有倒數且可以倒數時，從 now 的有效時間開始（不產出）。</summary>
		private void TryStart(FridgeLineKind kind, double now, double duration)
		{
			Line line = _lines[(int)kind];
			if (line.Active) return;

			int target = FindTarget(_lineSlots[(int)kind]);
			if (target < 0 || !_selector.CanProduce(Request(kind, target))) return;

			StartAt(line, now + line.Offset, duration);
		}

		private static void StartAt(Line line, double effective, double duration)
		{
			line.Active = true;
			line.Start = effective;
			line.Duration = duration;
			line.Target = effective + duration;
		}

		/// <summary>
		/// 速度等級或參數變更時的換算規則：保留已完成的比例，以新時長重新計算完成時間
		/// （例：30 秒的倒數已過一半，換成 15 秒 → 剩 7.5 秒）。已到期的倒數不換算（照原完成時間產出）。
		/// 時間倒退（有效時間不晚於開始時間，比例 ≤ 0）時保留開始時間、只以新時長重算完成時間——
		/// 若把開始時間移到倒退後的有效時間，倒退掉的那段時間之後會再被算一次（等於折算成進度）。
		/// </summary>
		private static void Rescale(Line line, double effective, double duration)
		{
			if (effective < line.Target)
			{
				double fraction = (effective - line.Start) / line.Duration;
				if (fraction > 0d)
				{
					line.Start = effective - fraction * duration;
				}
				line.Target = line.Start + duration;
			}
			line.Duration = duration;
		}

		private void Produce(FridgeLineKind line, int target, FridgeProductionRequest request, ref List<FridgeProduction> produced)
		{
			string id = _selector.Select(request);
			if (string.IsNullOrWhiteSpace(id))
			{
				throw new InvalidOperationException($"Fridge ingredient selector returned an empty id for slot {target}.");
			}

			_contents[target] = id;
			(produced ??= new List<FridgeProduction>()).Add(new FridgeProduction(line, target, id));
		}

		private FridgeProductionRequest Request(FridgeLineKind line, int slotIndex) =>
			new FridgeProductionRequest(line, slotIndex, _slots[slotIndex].Category);

		private int FindTarget(int[] indices)
		{
			for (int i = 0; i < indices.Length; i++)
			{
				if (_contents[indices[i]] == null) return indices[i];
			}
			return -1;
		}

		private int[] LineSlots(FridgeLineKind line)
		{
			if (line != FridgeLineKind.Normal && line != FridgeLineKind.Category)
			{
				throw new ArgumentOutOfRangeException(nameof(line), line, "Unknown fridge line kind.");
			}
			return _lineSlots[(int)line];
		}

		private void CheckIndex(int slotIndex)
		{
			if (slotIndex < 0 || slotIndex >= _contents.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, $"Fridge slot index must be in [0, {_contents.Length}).");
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
