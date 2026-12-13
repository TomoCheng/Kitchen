using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	/// <summary>
	/// 一個食材小圖示（砧板上那份、佇列、鍋內、碟子共用）。只負責顯示，不接收輸入、不持有遊戲狀態：顯示哪個食材由上層 Unit 依站台查詢結果餵入。
	/// 圖示以共用的 <see cref="IngredientIconCache"/> 非同步載入（與 <see cref="Unit_FridgeSlot"/> 相同做法）：
	/// 載入期間內容又變了時以版本號丟棄舊結果，不會顯示錯的圖；已快取的圖同步顯示，換圖不閃爍；缺圖時以 Image 本身的顏色顯示佔位色塊。
	/// </summary>
	public class Unit_IngredientIcon : Tomo.UI.Unit
	{
		// Public
		/// <summary>由上層 Unit 在生成後（或 prefab 內的固定圖示在上層 Setup 時）呼叫。初始為空（不顯示）。</summary>
		/// <param name="iconCache">共用的食材圖示快取（由 View_Kitchen 持有）。</param>
		public void Setup(IngredientIconCache iconCache)
		{
			UIReferenceCheck.IsAssigned(this, _image_Icon, nameof(_image_Icon));

			_iconCache = iconCache;
			_isContentSet = false;
			_ingredientId = null;
			_iconVersion++;
			HideIcon();
		}

		/// <summary>顯示的食材（null = 空，不顯示）。內容與目前相同時不做事（不重新載入）。</summary>
		public void SetIngredient(string ingredientId)
		{
			if (_isContentSet && string.Equals(ingredientId, _ingredientId, StringComparison.Ordinal)) return;

			_isContentSet = true;
			_ingredientId = ingredientId;
			int version = ++_iconVersion;

			// 先隱藏：載入期間不殘留上一個食材的圖（已快取的圖會在下方同步顯示，不閃爍）
			HideIcon();
			if (ingredientId == null) return;

			ShowIconAsync(ingredientId, version).Forget();
		}

		// Private
		private async UniTaskVoid ShowIconAsync(string ingredientId, int version)
		{
			if (_iconCache == null) return;

			Sprite sprite = await _iconCache.GetIconAsync(ingredientId);
			// 已銷毀，或載入期間內容又變了：丟棄這次結果
			if (this == null || version != _iconVersion) return;
			if (_image_Icon == null) return;

			// sprite 為 null（缺圖）時 Image 以本身顏色填滿，作為佔位色塊
			_image_Icon.sprite = sprite;
			_image_Icon.enabled = true;
		}

		private void HideIcon()
		{
			if (_image_Icon == null) return;

			_image_Icon.enabled = false;
			_image_Icon.sprite = null;
		}

		// Serialized properties
		[SerializeField] private Image _image_Icon;

		// Variable
		private IngredientIconCache _iconCache;
		/// <summary>目前顯示的食材 id（null = 空）；_isContentSet 為 false 時尚未設定過。</summary>
		private string _ingredientId;
		private bool _isContentSet;
		/// <summary>每次內容變動 +1；非同步載入完成時比對，不同代表內容已變、丟棄結果。</summary>
		private int _iconVersion;
	}
}
