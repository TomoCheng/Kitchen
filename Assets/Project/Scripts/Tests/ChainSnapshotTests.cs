using System;
using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Chain;
using Kitchen.Core.Data;
using NUnit.Framework;
using static Kitchen.Core.Tests.ChainTestUtil;

namespace Kitchen.Core.Tests
{
	public class ChainSnapshotTests
	{
		private const double Tol = 1e-9;
		private const PotAreaMode Cook = PotAreaMode.Cook;
		private const PotAreaMode Prep = PotAreaMode.Prep;
		private static readonly string[] None = new string[0];

		/// <summary>以具名參數建立快照，未指定者為合法的預設值（閒置、空、未烹調）。</summary>
		private static ChainSnapshot Snap(PotAreaMode mode = Cook, string board = null, IEnumerable<string> queue = null, double boardProgress = 0d,
			IEnumerable<string> pot = null, bool cooking = false, double cookProgress = 0d, IEnumerable<string> plate = null, int bound = 0) =>
			new ChainSnapshot(mode, board, queue ?? None, boardProgress, pot ?? None, cooking, cookProgress, plate ?? None, bound);

		private static void AssertSnapshotsEqual(ChainSnapshot expected, ChainSnapshot actual, double progressTolerance = Tol)
		{
			Assert.AreEqual(expected.Mode, actual.Mode, "mode");
			Assert.AreEqual(expected.BoardItem, actual.BoardItem, "board item");
			CollectionAssert.AreEqual(expected.Queue, actual.Queue, "queue");
			Assert.AreEqual(expected.BoardProgress, actual.BoardProgress, progressTolerance, "board progress");
			CollectionAssert.AreEqual(expected.PotContents, actual.PotContents, "pot");
			Assert.AreEqual(expected.IsCooking, actual.IsCooking, "cooking");
			Assert.AreEqual(expected.CookProgress, actual.CookProgress, progressTolerance, "cook progress");
			CollectionAssert.AreEqual(expected.Plate, actual.Plate, "plate");
			Assert.AreEqual(expected.PlateBoundCount, actual.PlateBoundCount, "plate bound");
		}

		// ---- 快照建構驗證 ----

		[TestCase(PotAreaMode.Cook)]
		[TestCase(PotAreaMode.Prep)]
		public void Initial_IsEmptyIdleChain(PotAreaMode mode)
		{
			ChainSnapshot s = ChainSnapshot.Initial(mode);

			Assert.AreEqual(mode, s.Mode);
			Assert.IsNull(s.BoardItem);
			Assert.IsEmpty(s.Queue);
			Assert.AreEqual(0d, s.BoardProgress);
			Assert.IsEmpty(s.PotContents);
			Assert.IsFalse(s.IsCooking);
			Assert.AreEqual(0d, s.CookProgress);
			Assert.IsEmpty(s.Plate);
			Assert.AreEqual(0, s.PlateBoundCount);
		}

		[Test]
		public void Constructor_StoresValues_AndCopiesLists()
		{
			var queue = new List<string> { "b", "c" };
			var pot = new List<string> { "p" };
			var plate = new List<string> { "x", "x" };

			var s = new ChainSnapshot(Prep, "a", queue, 12.5d, pot, true, 40d, plate, 2);
			queue.Add("zzz");
			pot.Clear();
			plate.Add("zzz");

			Assert.AreEqual(Prep, s.Mode);
			Assert.AreEqual("a", s.BoardItem);
			CollectionAssert.AreEqual(new[] { "b", "c" }, s.Queue);
			Assert.AreEqual(12.5d, s.BoardProgress);
			CollectionAssert.AreEqual(new[] { "p" }, s.PotContents);
			Assert.IsTrue(s.IsCooking);
			Assert.AreEqual(40d, s.CookProgress);
			CollectionAssert.AreEqual(new[] { "x", "x" }, s.Plate);
			Assert.AreEqual(2, s.PlateBoundCount);
			Assert.Throws<NotSupportedException>(() => ((IList<string>)s.Plate).Add("y"));
		}

		[Test]
		public void Constructor_InvalidMode_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Snap(mode: (PotAreaMode)5));
		}

		[TestCase("")]
		[TestCase("  ")]
		public void Constructor_EmptyBoardItem_Throws(string board)
		{
			Assert.Throws<ArgumentException>(() => Snap(board: board));
		}

		[Test]
		public void Constructor_NullLists_Throw()
		{
			Assert.AreEqual("queue", Assert.Throws<ArgumentNullException>(() => new ChainSnapshot(Cook, null, null, 0d, None, false, 0d, None, 0)).ParamName);
			Assert.AreEqual("potContents", Assert.Throws<ArgumentNullException>(() => new ChainSnapshot(Cook, null, None, 0d, null, false, 0d, None, 0)).ParamName);
			Assert.AreEqual("plate", Assert.Throws<ArgumentNullException>(() => new ChainSnapshot(Cook, null, None, 0d, None, false, 0d, null, 0)).ParamName);
		}

		[TestCase(null)]
		[TestCase("")]
		[TestCase(" ")]
		public void Constructor_InvalidIdInLists_Throws(string bad)
		{
			Assert.Throws<ArgumentException>(() => Snap(board: "a", queue: new[] { "b", bad }));
			Assert.Throws<ArgumentException>(() => Snap(pot: new[] { bad }));
			Assert.Throws<ArgumentException>(() => Snap(plate: new[] { "x", bad }));
		}

		[TestCase(-0.01d)]
		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void Constructor_InvalidProgress_Throws(double progress)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Snap(board: "a", boardProgress: progress));
			Assert.Throws<ArgumentOutOfRangeException>(() => Snap(pot: new[] { "p" }, cooking: true, cookProgress: progress));
		}

		[Test]
		public void Constructor_ProgressAboveAnyWorkRequired_IsAllowed()
		{
			// 上限由匯入時的參數決定（超過的在下一次 Tick 照溢出規則完成）
			Assert.DoesNotThrow(() => Snap(board: "a", boardProgress: 1e6d, pot: new[] { "p" }, cooking: true, cookProgress: 1e6d));
		}

		[Test]
		public void Constructor_BoardIdle_RequiresEmptyQueueAndZeroProgress()
		{
			Assert.Throws<ArgumentException>(() => Snap(queue: new[] { "b" }));
			Assert.Throws<ArgumentException>(() => Snap(boardProgress: 1d));
		}

		[Test]
		public void Constructor_CookingRequiresPotContents()
		{
			Assert.Throws<ArgumentException>(() => Snap(cooking: true));
			Assert.DoesNotThrow(() => Snap(pot: new[] { "p" }, cooking: true));
		}

		[Test]
		public void Constructor_NotCooking_RequiresZeroCookProgress()
		{
			Assert.Throws<ArgumentException>(() => Snap(pot: new[] { "p" }, cookProgress: 5d));
		}

		[TestCase(-1)]
		[TestCase(3)]
		public void Constructor_PlateBoundOutOfRange_Throws(int bound)
		{
			// 砧板 1 + 佇列 1 → 合法範圍 0..2
			Assert.Throws<ArgumentOutOfRangeException>(() => Snap(board: "a", queue: new[] { "b" }, bound: bound));
		}

		[Test]
		public void Constructor_PlateBoundAtUpperLimit_IsAllowed()
		{
			Assert.DoesNotThrow(() => Snap(board: "a", queue: new[] { "b" }, bound: 2));
			Assert.Throws<ArgumentOutOfRangeException>(() => Snap(bound: 1), "砧板閒置時只能為 0");
		}

		// ---- Export ----

		[Test]
		public void Export_NewChain_EqualsInitial()
		{
			AssertSnapshotsEqual(ChainSnapshot.Initial(Prep), NewChain(mode: Prep).Export());
		}

		[Test]
		public void Export_CapturesStateAtSettledTime_InWorkUnits()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a", "b");          // t = 20
			chain.StartCook(t);
			EnqueueAll(chain, t, "c", "d");
			chain.SetMode(Prep, t);
			chain.Tick(t + 13d);                              // c 在 30 上碟；d 已 30 工作量；烹調 65

			ChainSnapshot s = chain.Export();

			AssertSnapshotsEqual(Snap(Prep, "d", None, 30d, new[] { "a", "b" }, true, 65d, new[] { "c" }, 0), s);
		}

		[Test]
		public void Export_CapturesPlateBoundCount()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			EnqueueAll(chain, t, "b", "c");
			chain.StartCook(t);

			Assert.AreEqual(2, chain.Export().PlateBoundCount);
		}

		// ---- Import ----

		[Test]
		public void Import_ReplacesWholeState_KeepsParams()
		{
			ProductionChainParams p = Params();
			ProductionChainState chain = NewChain(p);
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			EnqueueAll(chain, t, "b", "c");

			chain.Import(ChainSnapshot.Initial(Prep), 500d);

			AssertSnapshotsEqual(ChainSnapshot.Initial(Prep), chain.Export());
			Assert.AreEqual(500d, chain.SettledTime);
			Assert.AreSame(p, chain.Params);
			Assert.IsEmpty(chain.Tick(600d).Changes);
		}

		[Test]
		public void Import_InvalidArguments_Throw_StateUnchanged()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			Assert.Throws<ArgumentNullException>(() => chain.Import(null, 1d));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.Import(ChainSnapshot.Initial(Cook), double.NaN));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.Import(ChainSnapshot.Initial(Cook), double.PositiveInfinity));
			Assert.AreEqual("a", chain.BoardItem);
			Assert.AreEqual(0d, chain.SettledTime);
		}

		[Test]
		public void RoundTrip_ExportImportExport_IsEqual()
		{
			ProductionChainState source = NewChain(Params(pot: Pot(rate: 2f)));
			double t = FillPot(source, 0d, "a", "b");
			EnqueueAll(source, t, "c", "d", "e");
			source.StartCook(t);                              // 綁定 3
			source.Tick(t + 14d);                             // c 上碟；d 40；烹調 28
			source.Tap(t + 14d);
			ChainSnapshot exported = source.Export();

			ProductionChainState target = NewChain(Params(pot: Pot(rate: 2f)), Cook, 12345d);
			target.Import(exported, 99999d);

			AssertSnapshotsEqual(exported, target.Export());
			Assert.AreEqual(source.CountedPortions, target.CountedPortions);
		}

		[Test]
		public void RoundTrip_ContinuesIdentically()
		{
			ProductionChainParams p = Params(pot: Pot(rate: 2f));
			ProductionChainState source = NewChain(p);
			double t = FillPot(source, 0d, "a", "b");
			EnqueueAll(source, t, "c", "d", "e");
			source.StartCook(t);
			source.Tick(t + 14d);
			double exportedAt = source.SettledTime;

			const double importedAt = 5000d;
			ProductionChainState target = NewChain(p, now: 0d);
			target.Import(source.Export(), importedAt);

			// 兩邊做相同的（相對時間）動作，變化與最終狀態一致
			var actions = new (double Dt, Func<ProductionChainState, double, ChainResult> Act)[]
			{
				(1d, (c, now) => c.Tap(now)),
				(3d, (c, now) => c.SetMode(Prep, now)),
				(20d, (c, now) => c.Enqueue("f", now)),
				(80d, (c, now) => c.Tick(now)),
				(80d, (c, now) => c.MoveAllPlateToPot(now)),
				(81d, (c, now) => c.StartCook(now)),
				(200d, (c, now) => c.Tick(now)),
			};
			foreach ((double dt, Func<ProductionChainState, double, ChainResult> act) in actions)
			{
				ChainResult x = act(source, exportedAt + dt);
				ChainResult y = act(target, importedAt + dt);
				Assert.AreEqual(x.RejectReason, y.RejectReason, $"dt {dt}");
				Assert.AreEqual(x.Changes.Count, y.Changes.Count, $"dt {dt}: {string.Join(", ", x.Changes)} vs {string.Join(", ", y.Changes)}");
				for (int i = 0; i < x.Changes.Count; i++)
				{
					Assert.AreEqual(x.Changes[i].Kind, y.Changes[i].Kind, $"dt {dt} change {i}");
					Assert.AreEqual(x.Changes[i].ItemId, y.Changes[i].ItemId, $"dt {dt} change {i}");
					Assert.AreEqual(x.Changes[i].Destination, y.Changes[i].Destination, $"dt {dt} change {i}");
					CollectionAssert.AreEqual(x.Changes[i].Items, y.Changes[i].Items, $"dt {dt} change {i}");
					Assert.AreEqual(x.Changes[i].Time - exportedAt, y.Changes[i].Time - importedAt, 1e-6, $"dt {dt} change {i}");
				}
			}
			AssertSnapshotsEqual(source.Export(), target.Export(), 1e-6);
		}

		[Test]
		public void Import_NowFarEarlierThanExport_ProgressesNormally()
		{
			// 跨 session 的系統時鐘回調：快照不含絕對時間，讀檔後從新的 now 正常推進，不會卡住等時間追上
			const double exportedAt = 1_700_000_000d;
			ProductionChainState chain = NewChain(now: exportedAt);
			chain.Enqueue("a", exportedAt);
			chain.Tick(exportedAt + 3d);                       // 30
			ChainSnapshot saved = chain.Export();

			chain.Import(saved, 100d);

			Assert.AreEqual(100d, chain.SettledTime);
			Assert.AreEqual(30d, chain.BoardProgress, Tol);
			chain.Tick(105d);
			Assert.AreEqual(80d, chain.BoardProgress, Tol);
			ChainResult r = chain.Tick(107d);
			ChainChange done = SingleOf(r, ChainChangeKind.BoardCompleted);
			Assert.AreEqual("a", done.ItemId);
			Assert.AreEqual(ProcessedDestination.Pot, done.Destination);
			Assert.AreEqual(107d, done.Time, Tol);
		}

		[Test]
		public void Import_DoesNotCatchUpOfflineTime()
		{
			ProductionChainState source = NewChain();
			double t = FillPot(source, 0d, "a");               // t = 10
			source.StartCook(t);
			source.Enqueue("b", t);
			source.Tick(t + 5d);                               // 砧板 50、烹調 25
			ChainSnapshot saved = source.Export();

			ProductionChainState loaded = NewChain();
			loaded.Import(saved, 100000d);                     // 離線很久

			Assert.AreEqual(50d, loaded.BoardProgress, Tol);
			Assert.AreEqual(25d, loaded.CookProgress, Tol);
			Assert.IsEmpty(loaded.Tick(100000d).Changes, "離線期間不推進");
			Assert.IsEmpty(loaded.Tick(100004.9d).Changes);
			ChainResult r = loaded.Tick(100015d);
			CollectionAssert.AreEqual(new[] { ChainChangeKind.BoardCompleted, ChainChangeKind.CookCompleted }, Kinds(r));
			Assert.AreEqual(100005d, r.Changes[0].Time, Tol);
			Assert.AreEqual(100015d, r.Changes[1].Time, Tol);
		}

		[Test]
		public void Import_ProgressAtLeastWorkRequired_CompletesOnNextTick_WithOverflowRules()
		{
			// 存檔時 WorkRequired = 100、進度 80；讀檔時 WorkRequired 變成 50 → 下一次 Tick 立即完成，多出的 30 帶到下一份
			ProductionChainState source = NewChain();
			EnqueueAll(source, 0d, "a", "b");
			source.Tick(8d);
			ChainSnapshot saved = source.Export();
			Assert.AreEqual(80d, saved.BoardProgress, Tol);

			ProductionChainState loaded = NewChain(Params(board: Board(work: 50f)));
			loaded.Import(saved, 1000d);
			ChainResult r = loaded.Tick(1000d);

			CollectionAssert.AreEqual(new[] { ChainChangeKind.BoardCompleted, ChainChangeKind.BoardStarted }, Kinds(r));
			Assert.AreEqual("a", r.Changes[0].ItemId);
			Assert.AreEqual(1000d, r.Changes[0].Time, Tol);
			Assert.AreEqual("b", loaded.BoardItem);
			Assert.AreEqual(30d, loaded.BoardProgress, Tol);
		}

		[Test]
		public void Import_CookProgressAtLeastWorkRequired_CompletesOnNextTick_BoardFirst()
		{
			// 砧板與鍋子都已達標：同時完成，先結算砧板（烹調中 → 上碟），再煮完；鍋子多出的丟掉
			ChainSnapshot saved = Snap(Cook, "a", new[] { "b" }, 150d, new[] { "p" }, true, 130d, None, 0);
			ProductionChainState loaded = NewChain();

			loaded.Import(saved, 0d);
			ChainResult r = loaded.Tick(0d);

			CollectionAssert.AreEqual(
				new[] { ChainChangeKind.BoardCompleted, ChainChangeKind.BoardStarted, ChainChangeKind.CookCompleted }, Kinds(r));
			Assert.AreEqual(ProcessedDestination.Plate, r.Changes[0].Destination);
			Assert.AreEqual(50d, loaded.BoardProgress, Tol, "砧板溢出帶到下一份");
			Assert.IsFalse(loaded.IsCooking);
			Assert.AreEqual(0d, loaded.CookProgress);
		}

		[Test]
		public void Import_OverCapacity_KeepsEverything_BlocksEnqueueUntilUnderLimit()
		{
			ChainSnapshot saved = Snap(Prep, "a", new[] { "b" }, 0d, new[] { "p" }, false, 0d, new[] { "x", "y", "z" }, 0);
			ProductionChainState loaded = NewChain(Params(capacity: 3));

			loaded.Import(saved, 0d);

			Assert.AreEqual(6, loaded.CountedPortions);
			Assert.IsFalse(loaded.CanEnqueue);
			Assert.AreEqual(ChainRejectReason.CapacityFull, loaded.Enqueue("n", 0d).RejectReason);
			AssertSnapshotsEqual(saved, loaded.Export());

			loaded.StartCook(0d);                              // 鍋內不再計入：5
			loaded.DiscardFromPlate(0, 0d);                    // 4
			loaded.DiscardFromPlate(0, 0d);                    // 3
			Assert.IsFalse(loaded.CanEnqueue);
			loaded.DiscardFromPlate(0, 0d);                    // 2
			Assert.IsTrue(loaded.CanEnqueue);
		}

		[Test]
		public void Import_PlateBound_StillAppliesAfterLoad()
		{
			// 存檔時鍋子已煮完、還有 2 份綁定：讀檔後這 2 份仍上碟，之後的依模式入鍋
			ChainSnapshot saved = Snap(Cook, "a", new[] { "b", "c" }, 0d, None, false, 0d, None, 2);
			ProductionChainState loaded = NewChain();
			loaded.Import(saved, 50d);
			ChainMirror mirror = ChainMirror.FromState(loaded);

			ChainResult r = loaded.Tick(80d);
			mirror.Apply(r);

			mirror.AssertMatches(loaded);
			CollectionAssert.AreEqual(new[] { "a", "b" }, loaded.Plate);
			CollectionAssert.AreEqual(new[] { "c" }, loaded.PotContents);
			Assert.AreEqual(0, loaded.PlateBoundCount);
		}
	}
}
