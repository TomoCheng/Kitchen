using Cysharp.Threading.Tasks;
using Kitchen.Stations;
using UnityEngine;

namespace Kitchen.UI
{
	/// <summary>
	/// 廚房主畫面。GameManager 在所有 manager Initialize 完成後以 UIManager.BootView 建立，建立時呼叫 <see cref="Initialize"/>。
	/// <list type="bullet">
	/// <item>子 Unit（冰箱、砧板、鍋子區）以 [SerializeField] 指定，由本 View 驅動：Initialize 時 Setup、每幀 Tick。</item>
	/// <item>持有唯一一個 <see cref="IngredientIconCache"/> 分給各 Unit 共用（同一食材圖示只載入一次），在 OnDestroy 時 Dispose。</item>
	/// <item>生產鏈站（<see cref="ProductionChainStation"/>）只在這裡取得一次再分給各 Unit：場景中沒有時框架每讀一次 Instance 就記一次錯，
	/// 因此只讀一次、null 只處理一次。</item>
	/// </list>
	/// </summary>
	public class View_Kitchen : Tomo.UI.View
	{
		// Public
		public override void Initialize()
		{
			// 逐欄檢查，一次列出所有缺的欄位（缺的 Unit 不顯示，其餘照常運作）
			UIReferenceCheck.IsAssigned(this, _unit_Fridge, nameof(_unit_Fridge));
			UIReferenceCheck.IsAssigned(this, _unit_Board, nameof(_unit_Board));
			UIReferenceCheck.IsAssigned(this, _unit_PotArea, nameof(_unit_PotArea));

			if (_iconCache == null)
			{
				_iconCache = new IngredientIconCache(this.GetCancellationTokenOnDestroy());
			}

			// 只讀一次（見類別說明）；未就緒（null 或 IsReady 為 false）由各 Unit 自行處理
			ProductionChainStation chainStation = ProductionChainStation.Instance;

			if (_unit_Fridge != null) _unit_Fridge.Setup(_iconCache, chainStation);
			if (_unit_Board != null) _unit_Board.Setup(_iconCache, chainStation);
			if (_unit_PotArea != null) _unit_PotArea.Setup(_iconCache, chainStation);
		}

		// Private
		private void Update()
		{
			if (_unit_Fridge != null && _unit_Fridge.isActiveAndEnabled) _unit_Fridge.Tick();
			if (_unit_Board != null && _unit_Board.isActiveAndEnabled) _unit_Board.Tick();
			if (_unit_PotArea != null && _unit_PotArea.isActiveAndEnabled) _unit_PotArea.Tick();
		}

		private void OnDestroy()
		{
			// 子 Unit 不 Dispose 快取；載入中的圖示等待者會拿到 null，已銷毀的 Unit 會丟棄結果
			_iconCache?.Dispose();
			_iconCache = null;
		}

		// Serialized properties
		[Tooltip("冰箱（View_Kitchen 內巢狀的 Unit_Fridge）。")]
		[SerializeField] private Unit_Fridge _unit_Fridge;
		[Tooltip("砧板區（View_Kitchen 內巢狀的 Unit_Board）。")]
		[SerializeField] private Unit_Board _unit_Board;
		[Tooltip("鍋子區（View_Kitchen 內巢狀的 Unit_PotArea）。")]
		[SerializeField] private Unit_PotArea _unit_PotArea;

		// Variable
		/// <summary>各 Unit 共用的食材圖示快取（本 View 持有，OnDestroy 時 Dispose）。</summary>
		private IngredientIconCache _iconCache;
	}
}
