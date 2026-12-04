using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kitchen.Core.Data;
using Kitchen.Core.Fridge;

namespace Kitchen.Core.Events
{
	/// <summary>
	/// 全域事件集線器（技術文件 3、3.2）。跨系統溝通一律經此，不互相抓引用。
	/// 每個事件一個強型別頻道：<c>EventBus.GoldChanged.Subscribe(h)</c> / <c>Unsubscribe(h)</c> / <c>Publish(payload)</c>。
	/// 鐵律：payload 只帶可序列化資料、不帶物件引用；訂閱回呼內禁止再發布同名事件（偵測到即略過並回報）。
	/// 非執行緒安全：僅供主執行緒使用。
	/// </summary>
	public static class EventBus
	{
		// Fields
		// 注意：不可給初始值。靜態欄位初始化依宣告順序執行，頻道欄位在 Register 中延遲建立此清單，
		// 若此處有初始值且宣告在頻道之後，會把已註冊的頻道覆蓋掉。
		private static List<EventChannelBase> s_channels;

		// Channels（技術文件 3.2 事件契約 v1.0；新增頻道一律經 Register 建立）
		// M1 子集已接線；其餘標 [待 M2/M3] 者維持舊契約現狀，待對應里程碑再依 v1.0 對齊，不在 M1 刪除以免斷參考。

		// --- M1 已接線（技術文件 3.2 v1.0）---
		/// <summary>一次有效玩家輸入（新）。發布者：輸入服務（View）。訂閱者：冰箱 / 砧板 / 鍋子 / Fx。無 payload。</summary>
		public static readonly EventChannel InputTapped = Register(new EventChannel(nameof(InputTapped)));
		/// <summary>冰箱格子變動（取代舊 InventoryChanged）。發布者：冰箱（Runtime，依 FridgeState 回傳結果）。</summary>
		public static readonly EventChannel<FridgeSlotChangedPayload> FridgeSlotChanged = Register(new EventChannel<FridgeSlotChangedPayload>(nameof(FridgeSlotChanged)));
		/// <summary>冰箱生成食材，payload = FridgeProduction（產線 / slotIndex / ingredientId）。發布者：冰箱（Runtime，依 Tick/Tap 回傳）。</summary>
		public static readonly EventChannel<FridgeProduction> IngredientGenerated = Register(new EventChannel<FridgeProduction>(nameof(IngredientGenerated)));
		/// <summary>冰箱產線狀態變動（新）。發布者：冰箱（Runtime）。訂閱者：冰箱 UI（計時圖示只畫在倒數格）。</summary>
		public static readonly EventChannel<FridgeLineStateChangedPayload> FridgeLineStateChanged = Register(new EventChannel<FridgeLineStateChangedPayload>(nameof(FridgeLineStateChanged)));
		/// <summary>食材被取用（新，冰箱格或碟子）。發布者：冰箱 / 備料區。訂閱者：砧板佇列、冰箱 UI、需求加權統計。</summary>
		public static readonly EventChannel<IngredientTakenPayload> IngredientTaken = Register(new EventChannel<IngredientTakenPayload>(nameof(IngredientTaken)));
		/// <summary>鍋子區模式變動（新，cook/prep）。發布者：鍋子區 UI。訂閱者：生產鏈控制器、SaveManager。</summary>
		public static readonly EventChannel<PotAreaMode> PotAreaModeChanged = Register(new EventChannel<PotAreaMode>(nameof(PotAreaModeChanged)));
		/// <summary>備料區碟子內容變動（新）。發布者：生產鏈控制器。訂閱者：備料區 UI、訂單取料檢查、SaveManager。</summary>
		public static readonly EventChannel<PrepAreaChangedPayload> PrepAreaChanged = Register(new EventChannel<PrepAreaChangedPayload>(nameof(PrepAreaChanged)));
		/// <summary>食材被丟棄（新，碟子 / 鍋中 / 開啟訂單提示）。發布者：生產鏈控制器。訂閱者：提示 UI、Economy。</summary>
		public static readonly EventChannel<IngredientDiscardedPayload> IngredientDiscarded = Register(new EventChannel<IngredientDiscardedPayload>(nameof(IngredientDiscarded)));
		/// <summary>提前烹調請求。發布者：烹調鈕。訂閱者：生產鏈控制器。無 payload。</summary>
		public static readonly EventChannel EarlyCookRequested = Register(new EventChannel(nameof(EarlyCookRequested)));

		// --- 待 M2/M3 對齊 v1.0（M1 不接線，保留舊契約現狀）---
		/// <summary>[待 M3 Economy] 金幣變動。發布者：Economy。</summary>
		public static readonly EventChannel<GoldChangedPayload> GoldChanged = Register(new EventChannel<GoldChangedPayload>(nameof(GoldChanged)));
		/// <summary>[待 M2] 訂單確認。v1.0 payload 應為 dishId / 口味模式 / route；目前仍為舊 Recipe，訂單系實作時對齊。</summary>
		public static readonly EventChannel<Recipe> OrderConfirmed = Register(new EventChannel<Recipe>(nameof(OrderConfirmed)));
		/// <summary>[待 M2] 訂單狀態變動。v1.0 狀態列舉更豐富（含等待食材）；目前仍為舊 OrderState，待對齊。</summary>
		public static readonly EventChannel<OrderState> OrderStateChanged = Register(new EventChannel<OrderState>(nameof(OrderStateChanged)));
		/// <summary>[待 M2] 成菜，payload = DishRecord。發布者：評分管線。</summary>
		public static readonly EventChannel<DishRecord> DishCompleted = Register(new EventChannel<DishRecord>(nameof(DishCompleted)));
		/// <summary>[待 M3] 紀錄上架。發布者：層架 UI。</summary>
		public static readonly EventChannel<RecordShelvedPayload> RecordShelved = Register(new EventChannel<RecordShelvedPayload>(nameof(RecordShelved)));
		/// <summary>[待 M3] 全域 modifier 表變動。發布者：ModifierTable。無 payload。</summary>
		public static readonly EventChannel ModifiersChanged = Register(new EventChannel(nameof(ModifiersChanged)));
		/// <summary>[待 M3] 升級購買。發布者：升級商店。</summary>
		public static readonly EventChannel<UpgradePurchasedPayload> UpgradePurchased = Register(new EventChannel<UpgradePurchasedPayload>(nameof(UpgradePurchased)));
		/// <summary>請求存檔。發布者：任一系統。</summary>
		public static readonly EventChannel<SaveRequestedPayload> SaveRequested = Register(new EventChannel<SaveRequestedPayload>(nameof(SaveRequested)));

		// Properties
		/// <summary>
		/// 錯誤回報掛點（重入、訂閱者例外）。Core 不呼叫 Debug，由 View 啟動時接到 Debug.LogError。
		/// 為 null 時靜默略過；掛點本身拋出的例外會被吞掉，以免破壞派發。
		/// </summary>
		public static Action<string> ErrorReporter { get; set; }

		/// <summary>所有已註冊頻道（唯讀）。</summary>
		public static IReadOnlyList<EventChannelBase> Channels => new ReadOnlyCollection<EventChannelBase>(s_channels);

		// Public
		/// <summary>清空所有頻道的訂閱與派發中狀態，並清掉 <see cref="ErrorReporter"/>。供測試與重新開局使用。</summary>
		public static void ResetAll()
		{
			for (int i = 0; i < s_channels.Count; i++)
			{
				s_channels[i].Reset();
			}
			ErrorReporter = null;
		}

		// Internal
		internal static void ReportError(string message)
		{
			Action<string> reporter = ErrorReporter;
			if (reporter == null) return;

			try
			{
				reporter(message);
			}
			catch (Exception)
			{
				// 掛點本身失敗時無處可報；吞掉以維持派發狀態一致
			}
		}

		private static TChannel Register<TChannel>(TChannel channel) where TChannel : EventChannelBase
		{
			if (s_channels == null)
			{
				s_channels = new List<EventChannelBase>();
			}
			s_channels.Add(channel);
			return channel;
		}
	}
}
