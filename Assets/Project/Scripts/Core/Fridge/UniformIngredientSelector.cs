using System;
using System.Collections.Generic;
using Kitchen.Core.Data;
using Kitchen.Core.Services;

namespace Kitchen.Core.Fridge
{
	/// <summary>
	/// M0 食材選擇器：普通格從整個食材池均勻隨機；類別格只從 <see cref="IngredientData.HasCategory"/> 為 true 的食材中均勻隨機。
	/// 抽選順序依傳入池的順序（相同池 + 相同亂數序列 → 相同結果）。
	/// 類別值的合法範圍（企劃書 3.1：只開放食材類型 vegetable/protein/seasoning/fruit，不開放風味家族）
	/// 由解鎖類別格的系統依設定檢查，本類別只負責過濾。
	/// 保底 / 需求加權 / 訂單加權（M4 Should）不在此實作，見 <see cref="IFridgeIngredientSelector"/> 的擴充說明。
	/// </summary>
	public sealed class UniformIngredientSelector : IFridgeIngredientSelector
	{
		// Constructor
		/// <param name="pool">目前可產出的食材池（例：起始池 9 種）。會防禦性複製；空池合法（產線會停在 NoIngredients）。</param>
		/// <param name="random">亂數來源。</param>
		public UniformIngredientSelector(IEnumerable<IngredientData> pool, IRandomSource random)
		{
			if (pool == null) throw new ArgumentNullException(nameof(pool));

			_random = random ?? throw new ArgumentNullException(nameof(random));
			var seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (IngredientData ingredient in pool)
			{
				if (ingredient == null)
				{
					throw new ArgumentException("Ingredient pool must not contain null.", nameof(pool));
				}
				if (!seen.Add(ingredient.Id))
				{
					throw new ArgumentException($"Ingredient pool contains duplicate id '{ingredient.Id}'.", nameof(pool));
				}
				_pool.Add(ingredient);
			}
		}

		// Public
		public bool CanProduce(FridgeProductionRequest request) => GetCandidates(request.Category).Count > 0;

		public string Select(FridgeProductionRequest request)
		{
			List<string> candidates = GetCandidates(request.Category);
			if (candidates.Count == 0)
			{
				throw new InvalidOperationException(
					request.Category == null
						? "Cannot select an ingredient: the ingredient pool is empty."
						: $"Cannot select an ingredient: no ingredient has category '{request.Category}'.");
			}

			int index = _random.Next(candidates.Count);
			if (index < 0 || index >= candidates.Count)
			{
				throw new InvalidOperationException(
					$"Random source returned {index}, outside the requested range [0, {candidates.Count}).");
			}
			return candidates[index];
		}

		// Private
		private readonly List<IngredientData> _pool = new List<IngredientData>();
		private readonly IRandomSource _random;
		private List<string> _allIds;
		// 類別 → 候選 id（延遲建立並快取；池不可變，故快取永遠有效）
		private readonly Dictionary<string, List<string>> _byCategory = new Dictionary<string, List<string>>(StringComparer.Ordinal);

		private List<string> GetCandidates(string category)
		{
			if (category == null)
			{
				if (_allIds == null)
				{
					_allIds = new List<string>(_pool.Count);
					for (int i = 0; i < _pool.Count; i++) _allIds.Add(_pool[i].Id);
				}
				return _allIds;
			}

			if (!_byCategory.TryGetValue(category, out List<string> ids))
			{
				ids = new List<string>();
				for (int i = 0; i < _pool.Count; i++)
				{
					if (_pool[i].HasCategory(category)) ids.Add(_pool[i].Id);
				}
				_byCategory.Add(category, ids);
			}
			return ids;
		}
	}
}
