using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Chain;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	/// <summary>
	/// 生產鏈測試共用工具。以下數值只是測試夾具值（好算：砧板 10 秒一份、烹調 20 秒），不是設計值；設計值由設定資料提供。
	/// </summary>
	internal static class ChainTestUtil
	{
		public const float BoardWork = 100f;
		public const float BoardRate = 10f;
		public const float BoardTap = 30f;
		public const float PotWork = 100f;
		public const float PotRate = 5f;
		public const float PotTap = 30f;
		public const int Capacity = 10;

		/// <summary>砧板不敲擊時一份的秒數（= 10）。</summary>
		public const double BoardSeconds = BoardWork / BoardRate;
		/// <summary>鍋子不敲擊時一鍋的秒數（= 20）。</summary>
		public const double CookSeconds = PotWork / PotRate;

		public static StationParams Board(float work = BoardWork, float rate = BoardRate, float tap = BoardTap) =>
			new StationParams(work, rate, tap);

		public static StationParams Pot(float work = PotWork, float rate = PotRate, float tap = PotTap) =>
			new StationParams(work, rate, tap);

		public static ProductionChainParams Params(StationParams board = null, StationParams pot = null, int capacity = Capacity) =>
			new ProductionChainParams(board ?? Board(), pot ?? Pot(), capacity);

		public static ProductionChainState NewChain(ProductionChainParams parameters = null, PotAreaMode mode = PotAreaMode.Cook, double now = 0d) =>
			new ProductionChainState(parameters ?? Params(), mode, now);

		/// <summary>依序排入多份（同一時刻），每份都必須被接受。</summary>
		public static void EnqueueAll(ProductionChainState chain, double now, params string[] ids)
		{
			foreach (string id in ids)
			{
				ChainResult result = chain.Enqueue(id, now);
				Assert.IsTrue(result.Accepted, $"Enqueue {id} at {now} should be accepted ({result.RejectReason}).");
			}
		}

		/// <summary>在烹調模式下讓 ids 依序經砧板入鍋（從 now 開始排入，結算到全部完成），回傳結算後的時刻。</summary>
		public static double FillPot(ProductionChainState chain, double now, params string[] ids)
		{
			Assert.AreEqual(PotAreaMode.Cook, chain.Mode, "FillPot requires cook mode.");
			EnqueueAll(chain, now, ids);
			double end = now + chain.Params.Board.PassiveSeconds * ids.Length;
			chain.Tick(end);
			Assert.IsNull(chain.BoardItem);
			return end;
		}

		public static ChainChangeKind[] Kinds(ChainResult result) => result.Changes.Select(c => c.Kind).ToArray();

		public static ChainChange SingleOf(ChainResult result, ChainChangeKind kind)
		{
			ChainChange[] found = result.Changes.Where(c => c.Kind == kind).ToArray();
			Assert.AreEqual(1, found.Length, $"Expected exactly one {kind}: {string.Join(", ", result.Changes)}");
			return found[0];
		}
	}

	/// <summary>
	/// 只靠變化清單重建生產鏈狀態的鏡像（View 的做法）：用來驗證 <see cref="ChainResult.Changes"/> 完整描述了每次狀態改變，
	/// 並統計煮掉與丟棄的食材（守恆檢查）。套用不一致時直接讓測試失敗。
	/// </summary>
	internal sealed class ChainMirror
	{
		public ChainMirror(PotAreaMode mode)
		{
			Mode = mode;
		}

		/// <summary>從目前狀態建立鏡像（例：匯入快照之後），之後只靠變化清單追蹤。</summary>
		public static ChainMirror FromState(ProductionChainState chain)
		{
			var mirror = new ChainMirror(chain.Mode)
			{
				BoardItem = chain.BoardItem,
				IsCooking = chain.IsCooking,
				Bound = chain.PlateBoundCount,
			};
			mirror.Waiting.AddRange(chain.Queue);
			mirror.Pot.AddRange(chain.PotContents);
			mirror.Plate.AddRange(chain.Plate);
			return mirror;
		}

		public PotAreaMode Mode { get; private set; }
		public string BoardItem { get; private set; }
		public bool IsCooking { get; private set; }
		/// <summary>獨立計算的 D2 綁定份數：開煮時 = 砧板上 + 等待中，之後每完成一份 −1。</summary>
		public int Bound { get; private set; }
		public List<string> Waiting { get; } = new List<string>();
		public List<string> Pot { get; } = new List<string>();
		public List<string> Plate { get; } = new List<string>();
		public List<string> Cooked { get; } = new List<string>();
		public List<string> Discarded { get; } = new List<string>();

		public void Apply(ChainResult result)
		{
			foreach (ChainChange c in result.Changes)
			{
				Apply(c);
			}
		}

		public void Apply(ChainChange c)
		{
			switch (c.Kind)
			{
				case ChainChangeKind.Enqueued:
					Waiting.Add(c.ItemId);
					break;
				case ChainChangeKind.BoardStarted:
					Assert.IsNull(BoardItem, $"{c}: board must be idle before starting.");
					Assert.IsNotEmpty(Waiting, $"{c}: nothing waiting.");
					Assert.AreEqual(Waiting[0], c.ItemId, $"{c}: must start the head of the queue (FIFO).");
					Waiting.RemoveAt(0);
					BoardItem = c.ItemId;
					break;
				case ChainChangeKind.BoardCompleted:
					Assert.AreEqual(BoardItem, c.ItemId, $"{c}: completed item must be the board item.");
					BoardItem = null;
					// 去向規則（D2 → P1-A → P8-a-A），與實作獨立計算
					ProcessedDestination expected = Bound > 0 ? ProcessedDestination.Plate
						: IsCooking ? ProcessedDestination.Plate
						: Mode == PotAreaMode.Cook ? ProcessedDestination.Pot : ProcessedDestination.Plate;
					Assert.AreEqual(expected, c.Destination, $"{c}: destination (bound {Bound}, cooking {IsCooking}, mode {Mode}).");
					if (Bound > 0) Bound--;
					List<string> target = c.Destination == ProcessedDestination.Pot ? Pot : Plate;
					target.Add(c.ItemId);
					Assert.AreEqual(target.Count - 1, c.Index, $"{c}: index must be the appended position.");
					if (c.Destination == ProcessedDestination.Pot) Assert.IsFalse(IsCooking, $"{c}: cannot add to a cooking pot.");
					break;
				case ChainChangeKind.PlateMovedToPot:
					Assert.IsFalse(IsCooking, $"{c}: cannot add to a cooking pot.");
					Assert.AreEqual(Plate[c.Index], c.ItemId, $"{c}: plate index mismatch.");
					Plate.RemoveAt(c.Index);
					Pot.Add(c.ItemId);
					break;
				case ChainChangeKind.PlateDiscarded:
					Assert.AreEqual(Plate[c.Index], c.ItemId, $"{c}: plate index mismatch.");
					Plate.RemoveAt(c.Index);
					Discarded.Add(c.ItemId);
					break;
				case ChainChangeKind.CookStarted:
					Assert.IsFalse(IsCooking, $"{c}: already cooking.");
					CollectionAssert.AreEqual(Pot, c.Items, $"{c}: items must equal the pot.");
					IsCooking = true;
					Bound = (BoardItem != null ? 1 : 0) + Waiting.Count;
					break;
				case ChainChangeKind.CookCompleted:
					Assert.IsTrue(IsCooking, $"{c}: not cooking.");
					CollectionAssert.AreEqual(Pot, c.Items, $"{c}: items must equal the pot.");
					Cooked.AddRange(c.Items);
					Pot.Clear();
					IsCooking = false;
					break;
				case ChainChangeKind.ModeChanged:
					Assert.AreNotEqual(Mode, c.Mode, $"{c}: mode did not change.");
					Mode = c.Mode;
					break;
				default:
					Assert.Fail($"Unknown change {c}.");
					break;
			}
		}

		/// <summary>鏡像必須與實際狀態一致。</summary>
		public void AssertMatches(ProductionChainState chain)
		{
			Assert.AreEqual(chain.Mode, Mode, "mode");
			Assert.AreEqual(chain.BoardItem, BoardItem, "board item");
			Assert.AreEqual(chain.IsCooking, IsCooking, "cooking");
			Assert.AreEqual(chain.PlateBoundCount, Bound, "plate bound count");
			CollectionAssert.AreEqual(chain.Queue, Waiting, "queue");
			CollectionAssert.AreEqual(chain.PotContents, Pot, "pot");
			CollectionAssert.AreEqual(chain.Plate, Plate, "plate");
		}
	}
}
