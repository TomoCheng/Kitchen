using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Kitchen.Core.Data;
using Kitchen.Systems;
using Tomo.Asset;
using UnityEngine;

namespace Kitchen.UI
{
	/// <summary>
	/// 食材圖示快取（表現層）：食材 id →（<see cref="DefinitionManager"/>）定義資料的 sprite address → Addressables 非同步載入 Sprite。
	/// <list type="bullet">
	/// <item>同一 address 只載入一次：載入中以 <see cref="UniTaskCompletionSource{T}"/> 共用，可被多個格子同時 await
	/// （不用 UniTask.Preserve：它在完成前只能登記一個 continuation，第二個同時 await 會丟例外）。
	/// 已完成的結果另存，之後的請求同步取得（換圖不閃爍）。</item>
	/// <item>查無定義或載入失敗（例：美術未到、address 未註冊）時回傳 null，由呼叫端顯示佔位。失敗結果記住（負快取）、不重試，
	/// 同一個 id / address 只警告一次，避免每次產出都洗版。</item>
	/// <item><see cref="Dispose"/> 時每個已載入的 address 釋放一次（Addressables 參考計數），載入中的等待者立即拿到 null；
	/// Dispose 之後才完成的載入當場釋放；之後的請求一律回傳 null。等待者不會收到例外或取消。</item>
	/// </list>
	/// 僅供主執行緒使用。
	/// </summary>
	public sealed class IngredientIconCache : IDisposable
	{
		// Constructor
		/// <param name="cancellationToken">取消進行中的載入（通常為擁有者的 GetCancellationTokenOnDestroy）。</param>
		public IngredientIconCache(CancellationToken cancellationToken)
		{
			_cancellationToken = cancellationToken;
		}

		// Public
		/// <summary>取得食材圖示；查無定義、載入失敗、已取消或已 Dispose 時結果為 null。已載入過的 address 同步完成。</summary>
		public UniTask<Sprite> GetIconAsync(string ingredientId)
		{
			if (_isDisposed || string.IsNullOrEmpty(ingredientId)) return UniTask.FromResult<Sprite>(null);

			string address = ResolveAddress(ingredientId);
			if (address == null) return UniTask.FromResult<Sprite>(null);

			// 已完成（含失敗 = null 的負快取）：同步取得
			if (_completedIcons.TryGetValue(address, out Sprite cached)) return UniTask.FromResult(cached);

			// 載入中：所有等待者 await 同一個完成來源
			if (!_pendingLoads.TryGetValue(address, out UniTaskCompletionSource<Sprite> source))
			{
				source = new UniTaskCompletionSource<Sprite>();
				// 先登記再開始載入：載入同步完成時（例：AssetManager 不存在），LoadAsync 會把它移到已完成
				_pendingLoads.Add(address, source);
				LoadAsync(ingredientId, address, source).Forget();
			}
			return source.Task;
		}

		/// <summary>釋放已載入的 Sprite，並讓載入中的等待者立即拿到 null。進行中的載入完成後直接釋放、不交給呼叫端。</summary>
		public void Dispose()
		{
			if (_isDisposed) return;
			_isDisposed = true;

			// 以 C# 參考判斷 AssetManager（不用 Unity 的 != null）：AssetManager 隨場景銷毀，與擁有者的銷毀順序不固定，
			// 但 Addressables 是跨場景存活的靜態系統，AssetManager 先銷毀時若略過 Release 就會永久漏掉參考計數。
			// 依賴框架實作：AssetManager.Release 只轉呼叫靜態 Addressables.Release、不存取 MonoBehaviour 成員，
			// 所以元件已銷毀仍可安全呼叫（框架若改動此實作，需一併檢查這裡與 LoadAsync 的釋放）。
			if (!ReferenceEquals(_assets, null))
			{
				foreach (Sprite sprite in _completedIcons.Values)
				{
					// 以 C# 參考判斷：負快取是真正的 null；已載入的 Sprite 即使原生物件已失效也照樣交回 Addressables 扣參考計數
					if (!ReferenceEquals(sprite, null)) _assets.Release(sprite);
				}
			}
			_completedIcons.Clear();

			// 先清空再通知：等待者的 continuation 會同步執行，避免它在列舉中途回頭存取快取
			if (_pendingLoads.Count > 0)
			{
				var pendingSources = new List<UniTaskCompletionSource<Sprite>>(_pendingLoads.Values);
				_pendingLoads.Clear();
				for (int i = 0; i < pendingSources.Count; i++)
				{
					pendingSources[i].TrySetResult(null);
				}
			}
		}

		// Private
		/// <summary>食材 id → sprite address；查無定義時記錄一次警告並回傳 null。</summary>
		private string ResolveAddress(string ingredientId)
		{
			if (!_isDefinitionsResolved)
			{
				_definitions = DefinitionManager.Instance;
				_isDefinitionsResolved = true;
			}

			if (_definitions != null
				&& _definitions.TryGetIngredient(ingredientId, out IngredientData data)
				&& !string.IsNullOrWhiteSpace(data.Sprite))
			{
				return data.Sprite;
			}

			if (_warnedIngredientIds.Add(ingredientId))
			{
				Debug.LogWarning($"[IngredientIconCache] No ingredient definition (or sprite address) for '{ingredientId}'; showing a placeholder.");
			}
			return null;
		}

		/// <summary>
		/// 載入一個 address 並完成對應的 <paramref name="source"/>。一律以 TrySetResult 結束（成功 = Sprite、失敗 = null），
		/// 不設例外或取消，等待者不會因載入問題收到例外。
		/// </summary>
		private async UniTaskVoid LoadAsync(string ingredientId, string address, UniTaskCompletionSource<Sprite> source)
		{
			AssetManager assets = null;
			Sprite sprite = null;
			bool shouldWarnOnFailure = false;
			// 整段包在 try 裡：任何例外都不可讓 source 停在未完成（等待的格子會永遠空白）
			try
			{
				if (!_isAssetsResolved)
				{
					_assets = AssetManager.Instance;
					_isAssetsResolved = true;
				}
				assets = _assets;

				// 找不到 AssetManager 時 Singleton 已記錄錯誤，這裡不再警告
				if (assets != null)
				{
					shouldWarnOnFailure = true;
					// AssetManager 內部已處理取消（回傳 null）與載入錯誤的記錄
					sprite = await assets.LoadAsset<Sprite>(address, _cancellationToken);
				}
			}
			catch (OperationCanceledException)
			{
				shouldWarnOnFailure = false;
			}
			catch (Exception e)
			{
				Debug.LogException(e);
			}

			if (_isDisposed)
			{
				// 載入期間已 Dispose：不交給等待者，當場釋放（等待者已在 Dispose 時拿到 null，這裡的 TrySetResult 只是保險）。
				// 兩者皆以 C# 參考判斷（理由與框架依賴見 Dispose）：AssetManager 可能已在載入期間隨場景銷毀，仍須交回 Addressables；
				// LoadAsset 失敗時回傳真正的 null，非 null 的 sprite 即持有一份參考計數
				if (!ReferenceEquals(sprite, null) && !ReferenceEquals(assets, null)) assets.Release(sprite);
				source.TrySetResult(null);
				return;
			}

			_pendingLoads.Remove(address);
			// 失敗也記住（null），之後同步回傳、不重試
			_completedIcons[address] = sprite;

			// 失敗結果會被快取，所以這裡每個 address 只會記一次
			if (sprite == null && shouldWarnOnFailure && !_cancellationToken.IsCancellationRequested)
			{
				Debug.LogWarning($"[IngredientIconCache] Icon '{address}' of ingredient '{ingredientId}' could not be loaded; showing a placeholder.");
			}

			source.TrySetResult(sprite);
		}

		// Variable
		private readonly CancellationToken _cancellationToken;
		/// <summary>載入中的 address → 完成來源（可被多個等待者同時 await）。完成後移到 <see cref="_completedIcons"/>。</summary>
		private readonly Dictionary<string, UniTaskCompletionSource<Sprite>> _pendingLoads = new Dictionary<string, UniTaskCompletionSource<Sprite>>(StringComparer.Ordinal);
		/// <summary>已完成的 address → Sprite（失敗為 null 的負快取）。非 null 者即尚未釋放的已載入 Sprite，每個 address 一筆。</summary>
		private readonly Dictionary<string, Sprite> _completedIcons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
		private readonly HashSet<string> _warnedIngredientIds = new HashSet<string>(StringComparer.Ordinal);
		private DefinitionManager _definitions;
		private bool _isDefinitionsResolved;
		private AssetManager _assets;
		private bool _isAssetsResolved;
		private bool _isDisposed;
	}
}
