using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kitchen.UI
{
	/// <summary>
	/// 冰箱的一格（技術文件 5.1）：顯示食材圖示；只有產線的倒數格才顯示計時器（Unit_Timer / Unit_Bar）。
	/// 只負責顯示與轉發輸入：內容、是否為倒數格、進度一律由 <see cref="Unit_Fridge"/> 依冰箱事件與查詢 API 餵入，本類別不持有遊戲狀態。
	/// 取料在滑鼠左鍵「按下」時轉發（技術文件 3.2，2026/12/06 定案：不用放開才觸發的 Button.onClick），
	/// 讓同一下點擊在同一幀先取料、再由冰箱站於 LateUpdate 套用敲擊。右鍵 / 中鍵按下不取料（敲擊由輸入服務處理）。
	/// 計時器顯示尊重 prefab：prefab 裡停用的元件（目前 Unit_Bar）在倒數格也不顯示。
	/// 「不可取料」外觀（M1 Step 7，使用者 2026/12/09 定案 D4）：生產鏈達統一上限時，有食材的格子整片蓋上一層暗色（_image_Dim）。
	/// 這只是顯示；是否真的取料由 <see cref="Unit_Fridge"/> 在按下當下即時判斷，本類別照常轉發按下。
	/// </summary>
	public class Unit_FridgeSlot : Tomo.UI.Unit, IPointerDownHandler
	{
		// Public
		/// <summary>由 <see cref="Unit_Fridge"/> 在生成後呼叫一次。初始為空格、非倒數格、未變暗。</summary>
		/// <param name="slotIndex">格索引（列優先）。</param>
		/// <param name="iconCache">共用的食材圖示快取（由 View_Kitchen 持有）。</param>
		/// <param name="onPressed">左鍵按下時以格索引回呼。</param>
		public void Setup(int slotIndex, IngredientIconCache iconCache, Action<int> onPressed)
		{
			// 逐欄檢查，一次列出所有缺的欄位
			UIReferenceCheck.IsAssigned(this, _image_Ingredient, nameof(_image_Ingredient));
			UIReferenceCheck.IsAssigned(this, _unit_Timer, nameof(_unit_Timer));
			UIReferenceCheck.IsAssigned(this, _unit_Bar, nameof(_unit_Bar));
			UIReferenceCheck.IsAssigned(this, _image_Dim, nameof(_image_Dim));
			CapturePrefabVisibility();

			_slotIndex = slotIndex;
			_iconCache = iconCache;
			_onPressed = onPressed;

			_isContentSet = false;
			_ingredientId = null;
			_iconVersion++;
			HideIcon();

			_progress = 0f;
			_isCountdownApplied = false;
			SetCountdownVisible(false);

			_isTakeBlocked = false;
			_isDimApplied = false;
			ApplyDim();
		}

		/// <summary>顯示該格食材（null = 空格）。圖示非同步載入；載入期間內容又變了時丟棄舊結果，不會顯示錯的圖。</summary>
		public void SetIngredient(string ingredientId)
		{
			if (_isContentSet && string.Equals(ingredientId, _ingredientId, StringComparison.Ordinal)) return;

			_isContentSet = true;
			_ingredientId = ingredientId;
			int version = ++_iconVersion;
			// 變暗只套在有食材的格子：內容變了就重新判斷
			ApplyDim();

			// 先隱藏：載入期間不殘留上一個食材的圖（已快取的圖會在下方同步顯示，不閃爍）
			HideIcon();
			if (ingredientId == null) return;

			ShowIconAsync(ingredientId, version).Forget();
		}

		/// <summary>
		/// 生產鏈是否已滿（「鍋已滿」，不可取料）。為 true 時有食材的格子變暗，空格不變。
		/// 只影響外觀：由 <see cref="Unit_Fridge"/> 依每幀輪詢的值餵入，取料閘門另在按下當下即時判斷。
		/// </summary>
		public void SetTakeBlocked(bool blocked)
		{
			if (blocked == _isTakeBlocked) return;

			_isTakeBlocked = blocked;
			ApplyDim();
		}

		/// <summary>是否為產線的倒數格（只有倒數格顯示計時器）。</summary>
		public void SetCountdownVisible(bool visible)
		{
			if (_isCountdownApplied && visible == _isCountdown) return;

			_isCountdownApplied = true;
			_isCountdown = visible;
			if (_unit_Bar != null) _unit_Bar.gameObject.SetActive(visible && _isBarShownInPrefab);
			if (_unit_Timer != null) _unit_Timer.gameObject.SetActive(visible && _isTimerShownInPrefab);
		}

		/// <summary>倒數完成比例（0~1，由冰箱站的 GetProgress 提供）。於下一次 Tick 反映到畫面。</summary>
		public void SetProgress(float progress)
		{
			_progress = Mathf.Clamp01(progress);
		}

		/// <summary>IPointerDownHandler：只有左鍵按下才轉發取料。</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			if (eventData.button != PointerEventData.InputButton.Left) return;
			_onPressed?.Invoke(_slotIndex);
		}

		// Protected
		protected override void OnTick()
		{
			if (!_isCountdown) return;

			// 進度以比例（0~1）餵入，max 固定為 1：冰箱站只提供比例與剩餘秒數，不提供總時長
			if (_unit_Bar != null && _isBarShownInPrefab)
			{
				_unit_Bar.SetValue(_progress, ProgressMax);
				_unit_Bar.Tick();
			}
			if (_unit_Timer != null && _isTimerShownInPrefab)
			{
				_unit_Timer.SetValue(_progress, ProgressMax);
				_unit_Timer.Tick();
			}
		}

		// Private
		private const float ProgressMax = 1f;

		/// <summary>記下 prefab 中計時元件原本是否啟用（設計者在此 prefab 停用的元件，倒數格也不顯示）。必須在第一次 SetActive 之前呼叫。</summary>
		private void CapturePrefabVisibility()
		{
			if (_isPrefabVisibilityCaptured) return;

			_isPrefabVisibilityCaptured = true;
			_isBarShownInPrefab = _unit_Bar != null && _unit_Bar.gameObject.activeSelf;
			_isTimerShownInPrefab = _unit_Timer != null && _unit_Timer.gameObject.activeSelf;
		}

		private async UniTaskVoid ShowIconAsync(string ingredientId, int version)
		{
			if (_iconCache == null) return;

			Sprite sprite = await _iconCache.GetIconAsync(ingredientId);
			// 本格已銷毀，或載入期間內容又變了：丟棄這次結果
			if (this == null || version != _iconVersion) return;
			if (_image_Ingredient == null) return;

			// sprite 為 null（缺圖）時 Image 以本身顏色填滿，作為佔位色塊
			_image_Ingredient.sprite = sprite;
			_image_Ingredient.enabled = true;
		}

		private void HideIcon()
		{
			if (_image_Ingredient == null) return;

			_image_Ingredient.enabled = false;
			_image_Ingredient.sprite = null;
		}

		/// <summary>暗色覆蓋層：不可取料且有食材時顯示。只在狀態改變時切換（第一次一律套用）。</summary>
		private void ApplyDim()
		{
			bool isDimmed = _isTakeBlocked && _ingredientId != null;
			if (_isDimApplied && isDimmed == _isDimmed) return;

			_isDimApplied = true;
			_isDimmed = isDimmed;
			if (_image_Dim != null) _image_Dim.enabled = isDimmed;
		}

		// Serialized properties
		[SerializeField] private Unit_Bar _unit_Bar;
		[SerializeField] private Unit_Timer _unit_Timer;
		[SerializeField] private Image _image_Ingredient;
		[Tooltip("不可取料（鍋已滿）時蓋在整格上的暗色 Image（最後一個子物件、全格拉伸、Raycast Target 關閉）。程式切換 Image 元件的 enabled。")]
		[SerializeField] private Image _image_Dim;

		// Variable
		private int _slotIndex;
		private IngredientIconCache _iconCache;
		private Action<int> _onPressed;
		/// <summary>目前顯示的食材 id（null = 空格）；_isContentSet 為 false 時尚未設定過。</summary>
		private string _ingredientId;
		private bool _isContentSet;
		/// <summary>每次內容變動 +1；非同步載入完成時比對，不同代表內容已變、丟棄結果。</summary>
		private int _iconVersion;
		private float _progress;
		private bool _isCountdown;
		private bool _isCountdownApplied;
		private bool _isPrefabVisibilityCaptured;
		private bool _isBarShownInPrefab;
		private bool _isTimerShownInPrefab;
		/// <summary>生產鏈已滿（由 Unit_Fridge 餵入，只影響外觀）。</summary>
		private bool _isTakeBlocked;
		private bool _isDimmed;
		private bool _isDimApplied;
	}
}
