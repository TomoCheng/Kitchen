using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Kitchen.Core.Data;
using Kitchen.Core.Events;
using Kitchen.Core.Fridge;
using Kitchen.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	/// <summary>
	/// 冰箱畫面（技術文件 5.1）：依 <see cref="FridgeStation"/> 的格數 / 欄數建立格子，顯示每格食材與倒數格的計時器，並把格子的左鍵按下轉成取料。
	/// UI 只是表現層，不持有、不推算冰箱狀態：
	/// <list type="bullet">
	/// <item>格子內容與倒數格位置：建立時以查詢 API 讀一次（冰箱站初始化時發的事件 View 收不到），之後依 FridgeSlotChanged / FridgeLineStateChanged 的事件順序更新。</item>
	/// <item>倒數進度：不進 Bus，每幀以 GetProgress 輪詢，只畫在倒數格。兩條產線各自處理；倒數格 -1（全滿、停產、M1 的類別格產線 NoSlots）就不畫。</item>
	/// <item>取料：左鍵按下時以 Manual 呼叫 TryTake；空格或冰箱站未就緒時不呼叫。</item>
	/// </list>
	/// 由 <see cref="View_Kitchen"/> 驅動：Initialize 時呼叫 <see cref="Setup"/>，每幀呼叫 Tick。
	/// </summary>
	public class Unit_Fridge : Tomo.UI.Unit
	{
		// Public
		/// <summary>
		/// 建立格子並開始接收冰箱事件。View 在所有 manager Initialize 之後才建立，此時冰箱站已初始化完成。重複呼叫會重建格子。
		/// 冰箱站不存在或未就緒（例：GameConfig 未指定而停用）時不建立格子，只記錄一次警告。
		/// </summary>
		public void Setup()
		{
			Unsubscribe();
			ClearSlots();
			_isSetup = false;
			_station = null;

			if (_unit_FridgeSlot_Prefab == null || _gridLayoutGroup_Slot == null)
			{
				Debug.LogError($"[Kitchen.UI] {name} is missing references", this);
				return;
			}

			FridgeStation station = FridgeStation.Instance;
			if (station == null || !station.IsReady)
			{
				Debug.LogWarning(
					$"[Kitchen.UI] {name}: FridgeStation is not ready (missing from the scene / GameManager._managerList, " +
					"or disabled by a configuration error such as a missing GameConfig). The fridge shows no slots.", this);
				return;
			}

			_station = station;
			if (_iconCache == null)
			{
				_iconCache = new IngredientIconCache(this.GetCancellationTokenOnDestroy());
			}

			// 欄數取自冰箱站（GameConfig），不寫死。
			// 格索引必須列優先、左上為 0（技術文件 5.1：由左至右、由上而下）：排列方向由程式鎖定，不依賴 prefab 設定，
			// 否則有人改了 prefab 的 Start Corner / Start Axis，倒數格與取料就會畫在錯的位置
			_gridLayoutGroup_Slot.startCorner = GridLayoutGroup.Corner.UpperLeft;
			_gridLayoutGroup_Slot.startAxis = GridLayoutGroup.Axis.Horizontal;
			_gridLayoutGroup_Slot.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			_gridLayoutGroup_Slot.constraintCount = station.SlotColumns;
			CreateSlots(station.SlotCount);

			_isSetup = true;
			// 停用中則留到 OnEnable 再訂閱並重讀
			if (isActiveAndEnabled)
			{
				Subscribe();
			}
			Refresh();
		}

		// Protected
		/// <summary>以查詢 API 重讀全部格子內容與兩條產線的倒數格（建立時、重新啟用時）。</summary>
		protected override void OnRefresh()
		{
			if (!IsStationReady()) return;

			int count = Mathf.Min(_slots.Count, _station.SlotCount);
			for (int i = 0; i < count; i++)
			{
				_slots[i].SetIngredient(_station.GetContent(i));
			}
			for (int i = 0; i < Lines.Length; i++)
			{
				_countdownSlots[i] = _station.GetCountdownSlot(Lines[i]);
			}
			ApplyCountdownSlots();
		}

		protected override void OnTick()
		{
			if (!IsStationReady()) return;

			UpdateCountdownProgress();
		}

		// Private
		/// <summary>產線（與 FridgeStation 相同順序）；_countdownSlots 以此陣列的位置為索引。</summary>
		private static readonly FridgeLineKind[] Lines = { FridgeLineKind.Normal, FridgeLineKind.Category };

		private void OnEnable()
		{
			if (!_isSetup) return;

			// 停用期間可能錯過事件：重新訂閱後整個重讀
			Subscribe();
			Refresh();
		}

		private void OnDisable()
		{
			Unsubscribe();
		}

		private void OnDestroy()
		{
			Unsubscribe();
			_iconCache?.Dispose();
			_iconCache = null;
		}

		private void Subscribe()
		{
			// 同一 handler 重複訂閱會被 EventBus 忽略
			EventBus.FridgeSlotChanged.Subscribe(OnFridgeSlotChanged);
			EventBus.FridgeLineStateChanged.Subscribe(OnFridgeLineStateChanged);
		}

		private void Unsubscribe()
		{
			EventBus.FridgeSlotChanged.Unsubscribe(OnFridgeSlotChanged);
			EventBus.FridgeLineStateChanged.Unsubscribe(OnFridgeLineStateChanged);
		}

		private bool IsStationReady() => _isSetup && _station != null && _station.IsReady;

		private void CreateSlots(int count)
		{
			for (int i = 0; i < count; i++)
			{
				Unit_FridgeSlot unit = Instantiate(_unit_FridgeSlot_Prefab, _gridLayoutGroup_Slot.transform);
				unit.name = $"{_unit_FridgeSlot_Prefab.name}_{i}";
				unit.Setup(i, _iconCache, OnSlotPressed);
				_slots.Add(unit);
			}
		}

		private void ClearSlots()
		{
			_slots.Clear();
			for (int i = 0; i < _countdownSlots.Length; i++)
			{
				_countdownSlots[i] = FridgeLineStateChangedPayload.NoCountdownSlot;
			}
			if (_gridLayoutGroup_Slot == null) return;

			// 連同 prefab 裡可能留著的示意格子一起清掉。Destroy 延到幀尾，先停用讓本幀的排版忽略它們
			foreach (Transform child in _gridLayoutGroup_Slot.transform)
			{
				child.gameObject.SetActive(false);
				Destroy(child.gameObject);
			}
		}

		/// <summary>格子左鍵按下：以 Manual 取料。冰箱站未就緒或空格時不呼叫 TryTake（避免無效呼叫的 log）。</summary>
		private void OnSlotPressed(int slotIndex)
		{
			if (!IsStationReady()) return;
			if (slotIndex < 0 || slotIndex >= _station.SlotCount) return;
			if (_station.GetContent(slotIndex) == null) return;

			// 成功時冰箱站會同步發布 FridgeSlotChanged(Taken)，畫面由事件更新
			_station.TryTake(slotIndex, IngredientTaker.Manual, out _);
		}

		private void OnFridgeSlotChanged(FridgeSlotChangedPayload payload)
		{
			int index = payload.SlotIndex;
			if (index < 0 || index >= _slots.Count)
			{
				Debug.LogWarning($"[Kitchen.UI] {name}: FridgeSlotChanged for slot {index}, but the fridge UI has {_slots.Count} slots.", this);
				return;
			}
			// 以事件內容更新（不在回呼內查詢：查詢結果可能比正在派發的事件新）
			_slots[index].SetIngredient(payload.IngredientId);
		}

		private void OnFridgeLineStateChanged(FridgeLineStateChangedPayload payload)
		{
			int lineIndex = IndexOfLine(payload.Line);
			if (lineIndex < 0) return;
			if (_countdownSlots[lineIndex] == payload.CountdownSlotIndex) return;

			_countdownSlots[lineIndex] = payload.CountdownSlotIndex;
			ApplyCountdownSlots();
		}

		/// <summary>依兩條產線的倒數格切換每格的計時器顯示，並立即更新進度（倒數格換位置時新格子本幀就顯示正確進度）。</summary>
		private void ApplyCountdownSlots()
		{
			for (int i = 0; i < _slots.Count; i++)
			{
				_slots[i].SetCountdownVisible(IsCountdownSlot(i));
			}
			UpdateCountdownProgress();
		}

		/// <summary>倒數格輪詢進度並更新顯示；沒有倒數格（-1）的產線不畫。</summary>
		private void UpdateCountdownProgress()
		{
			if (_station == null) return;

			for (int i = 0; i < Lines.Length; i++)
			{
				int index = _countdownSlots[i];
				if (index < 0 || index >= _slots.Count) continue;

				Unit_FridgeSlot slot = _slots[index];
				slot.SetProgress((float)_station.GetProgress(Lines[i]));
				slot.Tick();
			}
		}

		private bool IsCountdownSlot(int slotIndex)
		{
			for (int i = 0; i < _countdownSlots.Length; i++)
			{
				if (_countdownSlots[i] == slotIndex) return true;
			}
			return false;
		}

		private static int IndexOfLine(FridgeLineKind line)
		{
			for (int i = 0; i < Lines.Length; i++)
			{
				if (Lines[i] == line) return i;
			}
			return -1;
		}

		private static int[] CreateNoCountdownSlots()
		{
			var slots = new int[Lines.Length];
			for (int i = 0; i < slots.Length; i++)
			{
				slots[i] = FridgeLineStateChangedPayload.NoCountdownSlot;
			}
			return slots;
		}

		// Serialized properties
		[SerializeField] private GridLayoutGroup _gridLayoutGroup_Slot;
		[SerializeField] private Unit_FridgeSlot _unit_FridgeSlot_Prefab;

		// Variable
		private readonly List<Unit_FridgeSlot> _slots = new List<Unit_FridgeSlot>();
		/// <summary>各產線的倒數格（以 <see cref="Lines"/> 的位置為索引；-1 = 無）。</summary>
		private readonly int[] _countdownSlots = CreateNoCountdownSlots();
		private FridgeStation _station;
		private IngredientIconCache _iconCache;
		private bool _isSetup;
	}
}
