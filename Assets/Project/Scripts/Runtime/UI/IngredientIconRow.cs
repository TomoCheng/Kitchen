using System.Collections.Generic;
using UnityEngine;

namespace Kitchen.UI
{
	/// <summary>
	/// 食材圖示列（表現層輔助類別，非元件）：在一個容器（通常掛 LayoutGroup）下，依清單內容依序顯示 <see cref="Unit_IngredientIcon"/>。
	/// <list type="bullet">
	/// <item>圖示池依需要增長（不固定格數，容量由站台決定）；多出的圖示停用、不銷毀。每幀不配置；池增長與首次載入圖示時配置。</item>
	/// <item>顯示順序 = 清單順序 = 子物件順序（[0] 在最前面）。</item>
	/// <item>建立時清掉容器裡原有的圖示（prefab 裡可能留著的示意圖示）：只刪帶 <see cref="Unit_IngredientIcon"/> 的直屬子物件，
	/// 其他子物件保留並記錯（容器內只該放圖示）。</item>
	/// <item>容器或 prefab 為 null 時不清空、不生成（呼叫端在 Setup 檢查結構不合法時就傳 null）；需要增長時只記一次錯。</item>
	/// </list>
	/// 只負責顯示：清單由呼叫端每次重新向站台讀取後傳入，本類別不保存清單引用。
	/// </summary>
	internal sealed class IngredientIconRow
	{
		// Constructor
		/// <param name="container">圖示的父物件（LayoutGroup 所在物件）；null = 不使用（不清空、不生成）。</param>
		/// <param name="prefab">圖示 prefab（Project 裡的資產）；null = 不生成。</param>
		/// <param name="iconCache">共用的食材圖示快取。</param>
		/// <param name="owner">持有本列的 Unit（log 的 context）。</param>
		/// <param name="rowName">本列在 Unit 上的欄位名稱（log 用，請傳 nameof）。</param>
		public IngredientIconRow(Transform container, Unit_IngredientIcon prefab, IngredientIconCache iconCache, Component owner, string rowName)
		{
			_container = container;
			_prefab = prefab;
			_iconCache = iconCache;
			_owner = owner;
			_rowName = rowName;
			ClearContainer();
		}

		// Public
		/// <summary>依序顯示清單中的食材（null 或空清單 = 全部隱藏）。請在讀取站台清單後立即呼叫，不要保存清單。</summary>
		public void Show(IReadOnlyList<string> ingredientIds)
		{
			int count = ingredientIds != null ? ingredientIds.Count : 0;
			Grow(count);

			// 索引迴圈：foreach IReadOnlyList 在 Mono 上會裝箱
			for (int i = 0; i < _icons.Count; i++)
			{
				Unit_IngredientIcon icon = _icons[i];
				bool isUsed = i < count;
				icon.SetIngredient(isUsed ? ingredientIds[i] : null);

				GameObject iconObject = icon.gameObject;
				if (iconObject.activeSelf != isUsed) iconObject.SetActive(isUsed);
			}
		}

		// Private
		/// <summary>池不足時補足到 <paramref name="count"/> 個（新圖示接在最後，子物件順序即顯示順序）。容器或 prefab 不可用時只記一次錯。</summary>
		private void Grow(int count)
		{
			if (_icons.Count >= count) return;

			if (_container == null || _prefab == null)
			{
				if (!_hasLoggedCannotGrow)
				{
					_hasLoggedCannotGrow = true;
					UIReferenceCheck.LogErrorOnce(_owner, _rowName + "#cannotGrow",
						$"{_rowName} cannot show {count} icon(s): its container or the icon prefab is missing or invalid (see the earlier errors).");
				}
				return;
			}

			while (_icons.Count < count)
			{
				Unit_IngredientIcon icon = Object.Instantiate(_prefab, _container);
				icon.name = $"{_prefab.name}_{_icons.Count}";
				icon.Setup(_iconCache);
				_icons.Add(icon);
			}
		}

		/// <summary>
		/// 清掉容器裡原有的圖示（直屬子物件中帶 Unit_IngredientIcon 者）。Destroy 延到幀尾，先停用讓本幀的排版忽略它們。
		/// 其他子物件不刪（可能被別的欄位引用），記一次錯。
		/// </summary>
		private void ClearContainer()
		{
			if (_container == null) return;

			for (int i = _container.childCount - 1; i >= 0; i--)
			{
				Transform child = _container.GetChild(i);
				if (!child.TryGetComponent(out Unit_IngredientIcon _))
				{
					UIReferenceCheck.LogErrorOnce(_owner, _rowName + "#foreignChild",
						$"{_rowName} ('{_container.name}') contains '{child.name}', which is not a Unit_IngredientIcon. It is kept, " +
						"but the container should only hold generated icons: move it out of the container.");
					continue;
				}

				GameObject childObject = child.gameObject;
				childObject.SetActive(false);
				Object.Destroy(childObject);
			}
		}

		// Variable
		private readonly Transform _container;
		private readonly Unit_IngredientIcon _prefab;
		private readonly IngredientIconCache _iconCache;
		private readonly Component _owner;
		private readonly string _rowName;
		private readonly List<Unit_IngredientIcon> _icons = new List<Unit_IngredientIcon>();
		private bool _hasLoggedCannotGrow;
	}
}
