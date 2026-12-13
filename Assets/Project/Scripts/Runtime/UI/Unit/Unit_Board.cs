using Kitchen.Stations;
using Kitchen.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	/// <summary>
	/// 砧板區（技術文件 5.2「砧板佇列」；M1 Step 7 最簡唯讀顯示）：砧板上正在處理的食材圖示、處理進度條、佇列圖示列（[0] = 下一份，依序排列）。
	/// UI 只是表現層，不持有、不推算生產鏈狀態，也不發任何事件、不呼叫站台的動作（排入 / 敲擊由站台處理）：
	/// <list type="bullet">
	/// <item>內容（砧板上那份、佇列）：使用者 2026/12/09 定案 D1——不經 EventBus，讀 <see cref="ProductionChainStation"/> 的查詢 API。
	/// Setup 時讀一次；之後每幀比對 <see cref="ProductionChainStation.ContentVersion"/>，第一次一律重建、之後變了才重建。
	/// 清單（BoardQueue）每次重建都重新讀屬性，不保存引用。</item>
	/// <item>進度條：砧板上有食材時才顯示（使用者 2026/12/09 決定：閒置時隱藏，比照鍋只在烹調中顯示烹調進度）。
	/// 顯示中每幀輪詢（進度變化不改內容版本），數字以站台的工作量（<see cref="ProductionChainStation.BoardWorkRequired"/>）為分母。
	/// 讀到的是站台上一次結算的值（站台在本 UI 之後才 Tick / Tap），晚一幀屬可接受範圍；不自行外插。</item>
	/// <item>站台未就緒時查詢回傳空值，畫面顯示為空；就緒狀態改變時內容版本會變，自動重建。</item>
	/// <item>prefab 結構在 Setup 檢查：進度條與佇列容器必須是本物件的嚴格後代；其他欄位的物件不可放在佇列容器內；
	/// 圖示 prefab 必須是 Project 裡的資產。不符合時記錯，並且不切換 / 不清空該物件。</item>
	/// </list>
	/// 由 <see cref="View_Kitchen"/> 驅動：Initialize 時呼叫 <see cref="Setup"/>，每幀呼叫 Tick。
	/// </summary>
	public class Unit_Board : Tomo.UI.Unit
	{
		// Public
		/// <summary>
		/// 開始顯示。重複呼叫會重建圖示列。
		/// </summary>
		/// <param name="iconCache">共用的食材圖示快取（由 View_Kitchen 持有）。</param>
		/// <param name="station">生產鏈站（View_Kitchen 取得一次後傳入；場景中沒有時為 null，畫面維持空白）。</param>
		public void Setup(IngredientIconCache iconCache, ProductionChainStation station)
		{
			// 逐欄檢查，一次列出所有缺的欄位（缺的部分不顯示，其餘照常運作）
			UIReferenceCheck.IsAssigned(this, _text_Title, nameof(_text_Title));
			UIReferenceCheck.IsAssigned(this, _unit_BoardItem, nameof(_unit_BoardItem));
			UIReferenceCheck.IsAssigned(this, _unit_Bar, nameof(_unit_Bar));
			UIReferenceCheck.IsAssigned(this, _layoutGroup_Queue, nameof(_layoutGroup_Queue));
			UIReferenceCheck.IsAssigned(this, _unit_IngredientIcon_Prefab, nameof(_unit_IngredientIcon_Prefab));

			// 只切換嚴格後代：把本物件或祖先 SetActive(false) 會讓整個砧板 UI 停止更新、再也恢復不了
			_canToggleBar = UIReferenceCheck.IsStrictDescendant(this, _unit_Bar, nameof(_unit_Bar),
				"It is hidden while the board is idle; it stays visible until this is fixed.");

			_station = station;
			_isBuilt = false;
			_isBarVisibilityApplied = false;
			_areTextsApplied = false;

			if (_unit_BoardItem != null) _unit_BoardItem.Setup(iconCache);
			// 結構不合法時傳 null：不清空容器、不生成圖示（容器內的物件可能被其他欄位引用）
			bool isQueueValid = IsQueueContainerValid() & UIReferenceCheck.IsPrefabAsset(this, _unit_IngredientIcon_Prefab, nameof(_unit_IngredientIcon_Prefab));
			_queueRow = new IngredientIconRow(
				isQueueValid ? _layoutGroup_Queue.transform : null,
				isQueueValid ? _unit_IngredientIcon_Prefab : null,
				iconCache, this, nameof(_layoutGroup_Queue));
			_isSetup = true;

			if (station == null)
			{
				// 框架已在 View 取得 Instance 時記錯（場景中沒有生產鏈站）；這裡只說明畫面會是空的
				Debug.LogWarning($"[Kitchen.UI] {name}: ProductionChainStation is not in the scene. The chopping board shows nothing.", this);
			}

			TryApplyTexts();
			RebuildIfChanged();
			// 沒有站台時不會重建：進度條照閒置處理（隱藏）
			if (!_isBarVisibilityApplied) ApplyBarVisible(false);
			UpdateProgressIfShown();
		}

		// Protected
		protected override void OnTick()
		{
			if (!_isSetup) return;

			TryApplyTexts();
			RebuildIfChanged();
			UpdateProgressIfShown();
		}

		// Private
		private const string TitleKey = "ui.board.title";

		/// <summary>
		/// 佇列容器是否可用：必須是本物件的嚴格後代，且其他欄位的物件不在容器之下（容器在 Setup 時會被清空）。
		/// 逐項檢查不短路，一次列出所有問題。容器為 null 時回傳 false（缺參考已另外記錄）。
		/// </summary>
		private bool IsQueueContainerValid()
		{
			if (_layoutGroup_Queue == null) return false;

			Transform container = _layoutGroup_Queue.transform;
			bool isValid = UIReferenceCheck.IsStrictDescendant(this, _layoutGroup_Queue, nameof(_layoutGroup_Queue),
				"Its icons are cleared and regenerated at setup; it is left untouched and shows no icons until this is fixed.");
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _text_Title, nameof(_text_Title), container, nameof(_layoutGroup_Queue));
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _unit_BoardItem, nameof(_unit_BoardItem), container, nameof(_layoutGroup_Queue));
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _unit_Bar, nameof(_unit_Bar), container, nameof(_layoutGroup_Queue));
			return isValid;
		}

		/// <summary>內容版本變了（或尚未建立過）時，重讀砧板上那份與佇列並更新圖示與進度條的顯示與否。</summary>
		private void RebuildIfChanged()
		{
			if (_station == null) return;

			int version = _station.ContentVersion;
			if (_isBuilt && version == _builtVersion) return;

			_isBuilt = true;
			_builtVersion = version;

			string boardItem = _station.BoardItem;
			if (_unit_BoardItem != null) _unit_BoardItem.SetIngredient(boardItem);
			// 每次重建都重新讀屬性（版本號一變，之前取得的清單引用就不可再用）
			_queueRow.Show(_station.BoardQueue);
			// 砧板上有食材才顯示進度條（同一個 Tick 接著更新進度，開始處理的這一幀就顯示正確值）
			ApplyBarVisible(boardItem != null);
		}

		/// <summary>切換進度條的顯示與否，只在改變時套用（第一次一律套用）。不是嚴格後代時不切換（Setup 已記錯，維持顯示）。</summary>
		private void ApplyBarVisible(bool isVisible)
		{
			if (_isBarVisibilityApplied && isVisible == _isBarVisible) return;

			_isBarVisibilityApplied = true;
			_isBarVisible = isVisible;
			if (_canToggleBar) _unit_Bar.gameObject.SetActive(isVisible);
		}

		/// <summary>
		/// 進度條顯示中時，每幀輪詢砧板進度（工作量 / 總工作量）。
		/// 無法切換顯示（結構不合法而一直顯示）時也照常更新，閒置時就是 0。
		/// </summary>
		private void UpdateProgressIfShown()
		{
			if (_unit_Bar == null) return;
			if (_canToggleBar && !_isBarVisible) return;

			float progress = 0f;
			float workRequired = 0f;
			if (_station != null)
			{
				progress = (float)_station.BoardProgress;
				workRequired = _station.BoardWorkRequired;
			}
			_unit_Bar.SetValue(progress, workRequired);
			_unit_Bar.Tick();
		}

		/// <summary>
		/// 標題文字：定義資料（字串表）載入後取一次並套用，之後不再查表。
		/// 正常流程中 View 建立時定義資料已載入；尚未載入時之後每幀只檢查一次 IsLoaded，直到載入完成。
		/// </summary>
		private void TryApplyTexts()
		{
			if (_areTextsApplied) return;

			if (!_isDefinitionsResolved)
			{
				// Instance 找不到時框架會記錯：只取一次
				_definitions = DefinitionManager.Instance;
				_isDefinitionsResolved = true;
			}
			if (_definitions == null || !_definitions.IsLoaded) return;

			_areTextsApplied = true;
			if (_text_Title != null) _text_Title.text = _definitions.GetText(TitleKey);
		}

		// Serialized properties
		[Tooltip("標題文字（字串 key ui.board.title）。")]
		[SerializeField] private TextMeshProUGUI _text_Title;
		[Tooltip("砧板上正在處理的那份食材的圖示（prefab 內的 Unit_IngredientIcon；不可放在佇列容器內）。")]
		[SerializeField] private Unit_IngredientIcon _unit_BoardItem;
		[Tooltip("砧板處理進度條（Unit_Bar；內含 Unit_Progress 時顯示 工作量/總工作量）。必須是本物件的子孫，砧板閒置時由程式隱藏。")]
		[SerializeField] private Unit_Bar _unit_Bar;
		[Tooltip("佇列圖示列的容器（掛 LayoutGroup，本物件的子孫）。容器內原有的圖示會在執行時清掉，只放圖示。")]
		[SerializeField] private LayoutGroup _layoutGroup_Queue;
		[Tooltip("佇列圖示的 prefab（Project 裡的 Prefabs/UI/Unit/Unit_IngredientIcon 資產，不是場景中的實例）。")]
		[SerializeField] private Unit_IngredientIcon _unit_IngredientIcon_Prefab;

		// Variable
		private ProductionChainStation _station;
		private IngredientIconRow _queueRow;
		private bool _isSetup;
		/// <summary>是否已依某個內容版本建立過畫面（第一次一律重建，不以版本號 0 當作已建立）。</summary>
		private bool _isBuilt;
		private int _builtVersion;
		/// <summary>進度條是本物件的嚴格後代、可以 SetActive（Setup 時檢查）。</summary>
		private bool _canToggleBar;
		private bool _isBarVisible;
		private bool _isBarVisibilityApplied;
		private DefinitionManager _definitions;
		private bool _isDefinitionsResolved;
		private bool _areTextsApplied;
	}
}
