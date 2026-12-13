using Kitchen.Stations;
using Kitchen.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	/// <summary>
	/// 鍋子區（M1 Step 7 最簡唯讀顯示，使用者 2026/12/09 定案 D2）：鍋內圖示列、份數 / 容量文字、烹調中的烹調進度、碟子（備料區）圖示列、
	/// 以及達統一上限時常駐的「鍋已滿」標籤（D4）。沒有烹調鈕、碟子操作、加總條、懸停預覽（Step 8）。
	/// UI 只是表現層，不持有、不推算生產鏈狀態，也不發任何事件、不呼叫站台的動作：
	/// <list type="bullet">
	/// <item>內容（鍋內、碟子、是否烹調中）：D1——讀 <see cref="ProductionChainStation"/> 的查詢 API，每幀比對
	/// <see cref="ProductionChainStation.ContentVersion"/>，第一次一律重建、之後變了才重建；清單（PotContents / Plate）每次重建都重新讀屬性，不保存引用。</item>
	/// <item>份數 / 容量、是否已滿：每幀讀站台（整數與布林，不配置記憶體），數值改變時才更新文字 / 標籤。
	/// 份數是計入統一上限的份數（<see cref="ProductionChainStation.CountedPortions"/>：鍋內〔烹調中那一鍋不算〕+ 碟子 + 砧板上 + 佇列中），
	/// 分母是 <see cref="ProductionChainStation.Capacity"/>；UI 不自行加總或推算（使用者 2026/12/09 確認維持此語意，與「鍋已滿」同標準）。</item>
	/// <item>「鍋已滿」= 站台已就緒且 <see cref="ProductionChainStation.CanEnqueue"/> 為 false（以 IsReady 區分未就緒與已滿：未就緒不顯示）。</item>
	/// <item>烹調進度：烹調中才顯示，每幀輪詢；數字以站台的 <see cref="ProductionChainStation.PotWorkRequired"/> 為分母。</item>
	/// <item>prefab 結構在 Setup 檢查：「鍋已滿」標籤、烹調進度條、兩個圖示容器必須是本物件的嚴格後代；其他欄位的物件不可放在圖示容器內；
	/// 鍋與碟子的容器必須是兩個獨立物件；圖示 prefab 必須是 Project 裡的資產。不符合時記錯，並且不切換 / 不清空該物件。</item>
	/// </list>
	/// 由 <see cref="View_Kitchen"/> 驅動：Initialize 時呼叫 <see cref="Setup"/>，每幀呼叫 Tick。
	/// </summary>
	public class Unit_PotArea : Tomo.UI.Unit
	{
		// Public
		/// <summary>開始顯示。重複呼叫會重建圖示列。</summary>
		/// <param name="iconCache">共用的食材圖示快取（由 View_Kitchen 持有）。</param>
		/// <param name="station">生產鏈站（View_Kitchen 取得一次後傳入；場景中沒有時為 null，畫面維持空白）。</param>
		public void Setup(IngredientIconCache iconCache, ProductionChainStation station)
		{
			// 逐欄檢查，一次列出所有缺的欄位（缺的部分不顯示，其餘照常運作）
			UIReferenceCheck.IsAssigned(this, _text_PotTitle, nameof(_text_PotTitle));
			UIReferenceCheck.IsAssigned(this, _text_PlateTitle, nameof(_text_PlateTitle));
			UIReferenceCheck.IsAssigned(this, _text_Portion, nameof(_text_Portion));
			UIReferenceCheck.IsAssigned(this, _text_PotFull, nameof(_text_PotFull));
			UIReferenceCheck.IsAssigned(this, _unit_CookBar, nameof(_unit_CookBar));
			UIReferenceCheck.IsAssigned(this, _layoutGroup_Pot, nameof(_layoutGroup_Pot));
			UIReferenceCheck.IsAssigned(this, _layoutGroup_Plate, nameof(_layoutGroup_Plate));
			UIReferenceCheck.IsAssigned(this, _unit_IngredientIcon_Prefab, nameof(_unit_IngredientIcon_Prefab));

			// 只 SetActive 嚴格後代：把本物件或祖先停用會讓整個鍋子區 UI 停止更新、再也恢復不了
			_canTogglePotFullObject = UIReferenceCheck.IsStrictDescendant(this, _text_PotFull, nameof(_text_PotFull),
				"Its text component is toggled instead of the object until this is fixed.");
			_canToggleCookBar = UIReferenceCheck.IsStrictDescendant(this, _unit_CookBar, nameof(_unit_CookBar),
				"It is hidden while not cooking; it stays visible until this is fixed.");

			_station = station;
			_isBuilt = false;
			_isStatusApplied = false;
			_areTextsApplied = false;

			// 結構不合法時傳 null：不清空容器、不生成圖示（容器內的物件可能被其他欄位引用）。逐項檢查不短路，一次列出所有問題
			bool isPrefabValid = UIReferenceCheck.IsPrefabAsset(this, _unit_IngredientIcon_Prefab, nameof(_unit_IngredientIcon_Prefab));
			bool areContainersSeparate = UIReferenceCheck.AreSeparateContainers(this,
				_layoutGroup_Pot != null ? _layoutGroup_Pot.transform : null, nameof(_layoutGroup_Pot),
				_layoutGroup_Plate != null ? _layoutGroup_Plate.transform : null, nameof(_layoutGroup_Plate));
			bool isPotValid = IsIconContainerValid(_layoutGroup_Pot, nameof(_layoutGroup_Pot)) & areContainersSeparate & isPrefabValid;
			bool isPlateValid = IsIconContainerValid(_layoutGroup_Plate, nameof(_layoutGroup_Plate)) & areContainersSeparate & isPrefabValid;
			_potRow = new IngredientIconRow(
				isPotValid ? _layoutGroup_Pot.transform : null,
				isPotValid ? _unit_IngredientIcon_Prefab : null,
				iconCache, this, nameof(_layoutGroup_Pot));
			_plateRow = new IngredientIconRow(
				isPlateValid ? _layoutGroup_Plate.transform : null,
				isPlateValid ? _unit_IngredientIcon_Prefab : null,
				iconCache, this, nameof(_layoutGroup_Plate));
			_isSetup = true;

			if (station == null)
			{
				// 框架已在 View 取得 Instance 時記錯（場景中沒有生產鏈站）；這裡只說明畫面會是空的
				Debug.LogWarning($"[Kitchen.UI] {name}: ProductionChainStation is not in the scene. The pot area shows nothing.", this);
			}

			TryApplyTexts();
			Poll();
		}

		// Protected
		protected override void OnTick()
		{
			if (!_isSetup) return;

			TryApplyTexts();
			Poll();
		}

		// Private
		private const string PotTitleKey = "ui.pot.title";
		private const string PlateTitleKey = "ui.plate.title";
		private const string PotFullKey = "ui.pot.full";
		/// <summary>份數文字格式。字型圖集沒有半形空白與 ×，只用數字與斜線（例：3/10）。</summary>
		private const string PortionFormat = "{0}/{1}";

		/// <summary>
		/// 圖示容器是否可用：必須是本物件的嚴格後代，且其他欄位的物件（文字、進度條）不在容器之下（容器在 Setup 時會被清空）。
		/// 逐項檢查不短路。容器為 null 時回傳 false（缺參考已另外記錄）。鍋 / 碟子容器彼此的關係另由 AreSeparateContainers 檢查。
		/// </summary>
		private bool IsIconContainerValid(LayoutGroup layoutGroup, string fieldName)
		{
			if (layoutGroup == null) return false;

			Transform container = layoutGroup.transform;
			bool isValid = UIReferenceCheck.IsStrictDescendant(this, layoutGroup, fieldName,
				"Its icons are cleared and regenerated at setup; it is left untouched and shows no icons until this is fixed.");
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _text_PotTitle, nameof(_text_PotTitle), container, fieldName);
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _text_PlateTitle, nameof(_text_PlateTitle), container, fieldName);
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _text_Portion, nameof(_text_Portion), container, fieldName);
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _text_PotFull, nameof(_text_PotFull), container, fieldName);
			isValid &= UIReferenceCheck.IsOutsideContainer(this, _unit_CookBar, nameof(_unit_CookBar), container, fieldName);
			return isValid;
		}

		/// <summary>每幀：內容版本變了才重建圖示列；份數 / 已滿 / 烹調中變了才更新；烹調進度條顯示中時更新烹調進度。</summary>
		private void Poll()
		{
			RebuildIfChanged();

			int counted = 0;
			int capacity = 0;
			bool isFull = false;
			bool isCooking = false;
			if (_station != null)
			{
				counted = _station.CountedPortions;
				capacity = _station.Capacity;
				// CanEnqueue 未就緒時也是 false：以 IsReady 區分「未就緒」與「已滿」
				isFull = _station.IsReady && !_station.CanEnqueue;
				isCooking = _station.IsCooking;
			}
			ApplyStatus(counted, capacity, isFull, isCooking);

			// 無法切換顯示（結構不合法而一直顯示）時也照常更新，未烹調時就是 0
			if (isCooking || !_canToggleCookBar) UpdateCookProgress();
		}

		/// <summary>內容版本變了（或尚未建立過）時，重讀鍋內與碟子並更新圖示。</summary>
		private void RebuildIfChanged()
		{
			if (_station == null) return;

			int version = _station.ContentVersion;
			if (_isBuilt && version == _builtVersion) return;

			_isBuilt = true;
			_builtVersion = version;

			// 每次重建都重新讀屬性（版本號一變，之前取得的清單引用就不可再用）
			_potRow.Show(_station.PotContents);
			_plateRow.Show(_station.Plate);
		}

		/// <summary>份數文字、「鍋已滿」標籤、烹調進度條的顯示與否：只在值改變時更新（第一次一律套用）。</summary>
		private void ApplyStatus(int counted, int capacity, bool isFull, bool isCooking)
		{
			bool force = !_isStatusApplied;
			_isStatusApplied = true;

			if (force || counted != _shownCounted || capacity != _shownCapacity)
			{
				_shownCounted = counted;
				_shownCapacity = capacity;
				// TMP 的格式化 SetText 不產生字串
				if (_text_Portion != null) _text_Portion.SetText(PortionFormat, counted, capacity);
			}
			if (force || isFull != _shownFull)
			{
				_shownFull = isFull;
				if (_text_PotFull != null)
				{
					// 不是嚴格後代時改切換文字元件本身（停用物件可能停掉本 Unit 或它的祖先）
					if (_canTogglePotFullObject) _text_PotFull.gameObject.SetActive(isFull);
					else _text_PotFull.enabled = isFull;
				}
			}
			if (force || isCooking != _shownCooking)
			{
				_shownCooking = isCooking;
				// 不是嚴格後代時不切換（Setup 已記錯，維持顯示）。進度在同一幀由 Poll 接著更新，開始烹調的這一幀就顯示正確進度
				if (_canToggleCookBar) _unit_CookBar.gameObject.SetActive(isCooking);
			}
		}

		/// <summary>烹調進度（工作量 / 總工作量），每幀輪詢。</summary>
		private void UpdateCookProgress()
		{
			if (_unit_CookBar == null || _station == null) return;

			_unit_CookBar.SetValue((float)_station.CookProgress, _station.PotWorkRequired);
			_unit_CookBar.Tick();
		}

		/// <summary>
		/// 標題與「鍋已滿」文字：定義資料（字串表）載入後取一次並套用，之後不再查表。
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
			if (_text_PotTitle != null) _text_PotTitle.text = _definitions.GetText(PotTitleKey);
			if (_text_PlateTitle != null) _text_PlateTitle.text = _definitions.GetText(PlateTitleKey);
			if (_text_PotFull != null) _text_PotFull.text = _definitions.GetText(PotFullKey);
		}

		// Serialized properties
		[Tooltip("鍋子標題文字（字串 key ui.pot.title）。")]
		[SerializeField] private TextMeshProUGUI _text_PotTitle;
		[Tooltip("碟子標題文字（字串 key ui.plate.title）。")]
		[SerializeField] private TextMeshProUGUI _text_PlateTitle;
		[Tooltip("份數 / 容量文字（例：3/10），由程式填入。")]
		[SerializeField] private TextMeshProUGUI _text_Portion;
		[Tooltip("「鍋已滿」標籤（字串 key ui.pot.full）。必須是本物件的子孫，程式依是否已滿切換這個物件的啟用狀態。")]
		[SerializeField] private TextMeshProUGUI _text_PotFull;
		[Tooltip("烹調進度條（Unit_Bar）。必須是本物件的子孫，程式只在烹調中啟用。")]
		[SerializeField] private Unit_Bar _unit_CookBar;
		[Tooltip("鍋內圖示列的容器（掛 LayoutGroup，本物件的子孫，與碟子容器分開）。容器內原有的圖示會在執行時清掉，只放圖示。")]
		[SerializeField] private LayoutGroup _layoutGroup_Pot;
		[Tooltip("碟子圖示列的容器（掛 LayoutGroup，本物件的子孫，與鍋內容器分開）。容器內原有的圖示會在執行時清掉，只放圖示。")]
		[SerializeField] private LayoutGroup _layoutGroup_Plate;
		[Tooltip("圖示的 prefab（Project 裡的 Prefabs/UI/Unit/Unit_IngredientIcon 資產，不是場景中的實例）。")]
		[SerializeField] private Unit_IngredientIcon _unit_IngredientIcon_Prefab;

		// Variable
		private ProductionChainStation _station;
		private IngredientIconRow _potRow;
		private IngredientIconRow _plateRow;
		private bool _isSetup;
		/// <summary>是否已依某個內容版本建立過畫面（第一次一律重建，不以版本號 0 當作已建立）。</summary>
		private bool _isBuilt;
		private int _builtVersion;
		/// <summary>份數 / 已滿 / 烹調中是否已套用過（第一次一律套用）。</summary>
		private bool _isStatusApplied;
		private int _shownCounted;
		private int _shownCapacity;
		private bool _shownFull;
		private bool _shownCooking;
		/// <summary>「鍋已滿」標籤是本物件的嚴格後代、可以 SetActive（否則改切換文字元件的 enabled）。</summary>
		private bool _canTogglePotFullObject;
		/// <summary>烹調進度條是本物件的嚴格後代、可以 SetActive。</summary>
		private bool _canToggleCookBar;
		private DefinitionManager _definitions;
		private bool _isDefinitionsResolved;
		private bool _areTextsApplied;
	}
}
