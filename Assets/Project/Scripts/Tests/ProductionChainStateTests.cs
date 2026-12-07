using System;
using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Chain;
using Kitchen.Core.Data;
using NUnit.Framework;
using static Kitchen.Core.Tests.ChainTestUtil;

namespace Kitchen.Core.Tests
{
	public class ProductionChainStateTests
	{
		private const double Tol = 1e-9;
		private const PotAreaMode Cook = PotAreaMode.Cook;
		private const PotAreaMode Prep = PotAreaMode.Prep;
		private const ChainChangeKind Enqueued = ChainChangeKind.Enqueued;
		private const ChainChangeKind BoardStarted = ChainChangeKind.BoardStarted;
		private const ChainChangeKind BoardCompleted = ChainChangeKind.BoardCompleted;
		private const ChainChangeKind PlateMovedToPot = ChainChangeKind.PlateMovedToPot;
		private const ChainChangeKind PlateDiscarded = ChainChangeKind.PlateDiscarded;
		private const ChainChangeKind CookStarted = ChainChangeKind.CookStarted;
		private const ChainChangeKind CookCompleted = ChainChangeKind.CookCompleted;
		private const ChainChangeKind ModeChanged = ChainChangeKind.ModeChanged;

		private static void AssertCompleted(ChainChange change, string id, ProcessedDestination destination, double time)
		{
			Assert.AreEqual(BoardCompleted, change.Kind, change.ToString());
			Assert.AreEqual(id, change.ItemId, change.ToString());
			Assert.AreEqual(destination, change.Destination, change.ToString());
			Assert.AreEqual(time, change.Time, Tol, change.ToString());
		}

		// ---- 建構 / 結果型別 ----

		[Test]
		public void Fixture_UsesExpectedDurations()
		{
			// 夾具自檢：以下測試依賴「砧板 10 秒一份、烹調 20 秒、敲擊 30」
			Assert.AreEqual(10d, Params().Board.PassiveSeconds);
			Assert.AreEqual(20d, Params().Pot.PassiveSeconds);
			Assert.AreEqual(30f, Params().Board.TapPower);
		}

		[Test]
		public void Constructor_InitialState()
		{
			ProductionChainParams p = Params();
			var chain = new ProductionChainState(p, Prep, 5d);

			Assert.AreSame(p, chain.Params);
			Assert.AreEqual(Prep, chain.Mode);
			Assert.AreEqual(5d, chain.SettledTime);
			Assert.IsNull(chain.BoardItem);
			Assert.IsFalse(chain.IsBoardWorking);
			Assert.IsEmpty(chain.Queue);
			Assert.IsEmpty(chain.PotContents);
			Assert.IsEmpty(chain.Plate);
			Assert.IsFalse(chain.IsCooking);
			Assert.AreEqual(0d, chain.BoardProgress);
			Assert.AreEqual(0d, chain.BoardRatio);
			Assert.AreEqual(0d, chain.CookProgress);
			Assert.AreEqual(0d, chain.CookRatio);
			Assert.AreEqual(0, chain.PlateBoundCount);
			Assert.AreEqual(0, chain.CountedPortions);
			Assert.AreEqual(Capacity, chain.RemainingCapacity);
			Assert.IsTrue(chain.CanEnqueue);
			Assert.IsFalse(chain.CanStartCook);
		}

		[Test]
		public void Constructor_InvalidArguments_Throw()
		{
			Assert.Throws<ArgumentNullException>(() => new ProductionChainState(null, Cook, 0d));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ProductionChainState(Params(), (PotAreaMode)99, 0d));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ProductionChainState(Params(), Cook, double.NaN));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ProductionChainState(Params(), Cook, double.PositiveInfinity));
		}

		[Test]
		public void DefaultResultAndChange_AreSafe()
		{
			ChainResult result = default;
			ChainChange change = default;

			Assert.IsTrue(result.Accepted);
			Assert.AreEqual(ChainRejectReason.None, result.RejectReason);
			Assert.IsEmpty(result.Changes);
			Assert.IsFalse(result.HasChanges);
			Assert.IsFalse(result.PlateChanged);
			Assert.IsEmpty(change.Items);
		}

		[Test]
		public void ListProperties_AreReadOnly()
		{
			ProductionChainState chain = NewChain();

			Assert.Throws<NotSupportedException>(() => ((IList<string>)chain.Queue).Add("x"));
			Assert.Throws<NotSupportedException>(() => ((IList<string>)chain.PotContents).Add("x"));
			Assert.Throws<NotSupportedException>(() => ((IList<string>)chain.Plate).Add("x"));
		}

		// ---- 排入 ----

		[Test]
		public void Enqueue_Idle_StartsProcessingImmediately()
		{
			ProductionChainState chain = NewChain();

			ChainResult r = chain.Enqueue("tomato", 3d);

			Assert.IsTrue(r.Accepted);
			CollectionAssert.AreEqual(new[] { Enqueued, BoardStarted }, Kinds(r));
			Assert.IsTrue(r.Changes.All(c => c.ItemId == "tomato" && c.Time == 3d));
			Assert.AreEqual("tomato", chain.BoardItem);
			Assert.IsEmpty(chain.Queue);
			Assert.AreEqual(1, chain.CountedPortions);
			Assert.AreEqual(0d, chain.BoardProgress);
			Assert.AreEqual(BoardSeconds, chain.BoardSecondsRemaining, Tol);
		}

		[Test]
		public void Enqueue_Busy_WaitsInQueue_ProcessedFifo()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			ChainResult r = chain.Enqueue("b", 0d);
			chain.Enqueue("c", 0d);

			CollectionAssert.AreEqual(new[] { Enqueued }, Kinds(r));
			Assert.AreEqual("a", chain.BoardItem);
			CollectionAssert.AreEqual(new[] { "b", "c" }, chain.Queue);

			ChainResult done = chain.Tick(30d);
			CollectionAssert.AreEqual(new[] { "a", "b", "c" },
				done.Changes.Where(c => c.Kind == BoardCompleted).Select(c => c.ItemId));
			CollectionAssert.AreEqual(new[] { "a", "b", "c" }, chain.PotContents);
		}

		[Test]
		public void Enqueue_SameIngredientSeveralTimes_IsAllowed()
		{
			ProductionChainState chain = NewChain();

			EnqueueAll(chain, 0d, "egg", "egg", "egg");
			chain.Tick(30d);

			CollectionAssert.AreEqual(new[] { "egg", "egg", "egg" }, chain.PotContents);
		}

		[Test]
		public void Enqueue_AtCapacity_IsRejected()
		{
			ProductionChainState chain = NewChain(Params(capacity: 3));
			EnqueueAll(chain, 0d, "a", "b", "c");

			ChainResult r = chain.Enqueue("d", 0d);

			Assert.IsFalse(r.Accepted);
			Assert.AreEqual(ChainRejectReason.CapacityFull, r.RejectReason);
			Assert.IsEmpty(r.Changes);
			CollectionAssert.AreEqual(new[] { "b", "c" }, chain.Queue);
			Assert.IsFalse(chain.CanEnqueue);
			Assert.AreEqual(0, chain.RemainingCapacity);
			Assert.AreEqual(3, chain.CountedPortions);
		}

		[Test]
		public void Enqueue_Rejected_StillReportsSettlementChanges()
		{
			ProductionChainState chain = NewChain(Params(capacity: 1));
			chain.Enqueue("a", 0d);

			ChainResult r = chain.Enqueue("b", 10d);

			Assert.AreEqual(ChainRejectReason.CapacityFull, r.RejectReason);
			AssertCompleted(SingleOf(r, BoardCompleted), "a", ProcessedDestination.Pot, 10d);
			CollectionAssert.AreEqual(new[] { "a" }, chain.PotContents);
		}

		[Test]
		public void Capacity_CountsPotPlateBoardAndQueue()
		{
			ProductionChainState chain = NewChain(Params(capacity: 4));
			FillPot(chain, 0d, "a");                      // 鍋 1
			chain.SetMode(Prep, 10d);
			EnqueueAll(chain, 10d, "b");
			chain.Tick(20d);                              // 碟 1
			EnqueueAll(chain, 20d, "c", "d");             // 砧板 1 + 佇列 1

			Assert.AreEqual(4, chain.CountedPortions);
			Assert.IsFalse(chain.CanEnqueue);
			Assert.AreEqual(ChainRejectReason.CapacityFull, chain.Enqueue("e", 20d).RejectReason);
		}

		[Test]
		public void Capacity_CookingPotIsNotCounted()
		{
			ProductionChainState chain = NewChain(Params(capacity: 3));
			double t = FillPot(chain, 0d, "a", "b", "c");
			Assert.IsFalse(chain.CanEnqueue);

			chain.StartCook(t);

			Assert.AreEqual(0, chain.CountedPortions);
			Assert.AreEqual(3, chain.RemainingCapacity);
			EnqueueAll(chain, t, "d", "e", "f");
			Assert.AreEqual(ChainRejectReason.CapacityFull, chain.Enqueue("g", t).RejectReason);

			// 煮完（t + 20）後鍋子清空，份數仍在上限內：
			// d 在 t+10 上碟（烹調中）；e 在 t+20 與鍋子同時完成 → 先結算砧板 → 上碟；f 從 t+20 開始處理
			chain.Tick(t + CookSeconds);
			Assert.IsFalse(chain.IsCooking);
			Assert.IsEmpty(chain.PotContents);
			CollectionAssert.AreEqual(new[] { "d", "e" }, chain.Plate);
			Assert.AreEqual("f", chain.BoardItem);
			Assert.AreEqual(3, chain.CountedPortions);
		}

		[Test]
		public void Capacity_PlateIsCounted_DiscardFreesRoom()
		{
			ProductionChainState chain = NewChain(Params(capacity: 2), Prep);
			EnqueueAll(chain, 0d, "a", "b");
			chain.Tick(20d);
			Assert.AreEqual(2, chain.Plate.Count);
			Assert.IsFalse(chain.CanEnqueue);

			chain.DiscardFromPlate(0, 20d);

			Assert.IsTrue(chain.CanEnqueue);
			Assert.IsTrue(chain.Enqueue("c", 20d).Accepted);
		}

		[Test]
		public void Enqueue_InvalidId_Throws()
		{
			ProductionChainState chain = NewChain();

			Assert.Throws<ArgumentNullException>(() => chain.Enqueue(null, 0d));
			Assert.Throws<ArgumentException>(() => chain.Enqueue("", 0d));
			Assert.Throws<ArgumentException>(() => chain.Enqueue("  ", 0d));
			Assert.IsNull(chain.BoardItem);
			Assert.AreEqual(0, chain.CountedPortions);
		}

		// ---- 被動推進 ----

		[Test]
		public void Passive_CompletesExactlyAtWorkRequired()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			Assert.IsEmpty(chain.Tick(9.999d).Changes);
			Assert.AreEqual(0.9999d, chain.BoardRatio, 1e-9);

			ChainResult r = chain.Tick(10d);

			AssertCompleted(SingleOf(r, BoardCompleted), "a", ProcessedDestination.Pot, 10d);
			Assert.AreEqual(0, r.Changes[0].Index);
			Assert.IsNull(chain.BoardItem);
			Assert.AreEqual(0d, chain.BoardProgress);
		}

		[Test]
		public void Passive_OverflowCarriesToNextPortion()
		{
			ProductionChainState chain = NewChain();
			EnqueueAll(chain, 0d, "a", "b");

			ChainResult r = chain.Tick(15d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted }, Kinds(r));
			Assert.AreEqual(10d, r.Changes[1].Time, Tol, "下一份從上一份的完成時刻開始");
			Assert.AreEqual("b", chain.BoardItem);
			Assert.AreEqual(50d, chain.BoardProgress, Tol);
		}

		[Test]
		public void Passive_LargeTick_CompletesSeveralInTimeOrder()
		{
			ProductionChainState chain = NewChain();
			EnqueueAll(chain, 0d, "a", "b", "c");

			ChainResult r = chain.Tick(35d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted, BoardCompleted, BoardStarted, BoardCompleted }, Kinds(r));
			CollectionAssert.AreEqual(new[] { 10d, 10d, 20d, 20d, 30d }, r.Changes.Select(c => c.Time));
			CollectionAssert.AreEqual(new[] { "a", "b", "c" }, chain.PotContents);
			Assert.IsNull(chain.BoardItem);
		}

		[Test]
		public void Passive_QueueEmpty_OverflowIsNotKept()
		{
			ProductionChainState chain = NewChain();
			EnqueueAll(chain, 0d, "a");
			chain.Tick(35d); // a 在 10 完成，多出的 25 秒不保留

			chain.Enqueue("b", 35d);

			Assert.AreEqual(0d, chain.BoardProgress);
			Assert.IsEmpty(chain.Tick(44.9d).Changes);
			AssertCompleted(SingleOf(chain.Tick(45d), BoardCompleted), "b", ProcessedDestination.Pot, 45d);
		}

		// ---- 敲擊 ----

		[Test]
		public void Tap_IdleChain_HasNoEffectAndIsNotStored()
		{
			ProductionChainState chain = NewChain();

			Assert.IsEmpty(chain.Tap(1d).Changes);
			chain.Enqueue("a", 1d);

			Assert.AreEqual(0d, chain.BoardProgress, "閒置時的敲擊不預存（R5）");
		}

		[Test]
		public void Tap_EnqueueThenTap_NewPortionReceivesTheTap()
		{
			ProductionChainState chain = NewChain();

			chain.Enqueue("a", 2d);
			chain.Tap(2d);

			Assert.AreEqual(BoardTap, chain.BoardProgress, Tol);
			AssertCompleted(SingleOf(chain.Tick(9d), BoardCompleted), "a", ProcessedDestination.Pot, 9d);
		}

		[Test]
		public void Tap_TapThenEnqueue_NewPortionStartsFromZero()
		{
			ProductionChainState chain = NewChain();

			chain.Tap(2d);
			chain.Enqueue("a", 2d);

			Assert.AreEqual(0d, chain.BoardProgress);
			Assert.IsEmpty(chain.Tick(11.9d).Changes);
			AssertCompleted(SingleOf(chain.Tick(12d), BoardCompleted), "a", ProcessedDestination.Pot, 12d);
		}

		[Test]
		public void Tap_BothOrders_WhenBoardAlreadyWorking_AreEquivalent()
		{
			// 砧板原本就在處理時，新排入的只進佇列，兩種順序結果相同
			ProductionChainState enqueueFirst = NewChain();
			ProductionChainState tapFirst = NewChain();
			enqueueFirst.Enqueue("a", 0d);
			tapFirst.Enqueue("a", 0d);

			enqueueFirst.Enqueue("b", 3d);
			enqueueFirst.Tap(3d);
			tapFirst.Tap(3d);
			tapFirst.Enqueue("b", 3d);

			Assert.AreEqual(enqueueFirst.BoardProgress, tapFirst.BoardProgress, Tol);
			CollectionAssert.AreEqual(enqueueFirst.Queue, tapFirst.Queue);
		}

		[Test]
		public void Tap_AppliesToBoardAndCookingPotAtOnce()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			chain.Enqueue("b", t);
			chain.Tick(t + 2d);
			Assert.AreEqual(20d, chain.BoardProgress, Tol);
			Assert.AreEqual(10d, chain.CookProgress, Tol);

			chain.Tap(t + 2d);

			Assert.AreEqual(20d + BoardTap, chain.BoardProgress, Tol);
			Assert.AreEqual(10d + PotTap, chain.CookProgress, Tol);
		}

		[Test]
		public void Tap_OnlyCookingPot_WhenBoardIdle()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);

			chain.Tap(t);
			chain.Enqueue("b", t);

			Assert.AreEqual(PotTap, chain.CookProgress, Tol);
			Assert.AreEqual(0d, chain.BoardProgress, "閒置的砧板不吃敲擊");
		}

		[Test]
		public void Tap_OnlyBoard_WhenPotNotCooking()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.Enqueue("b", t);

			chain.Tap(t);
			chain.StartCook(t);

			Assert.AreEqual(BoardTap, chain.BoardProgress, Tol);
			Assert.AreEqual(0d, chain.CookProgress, "未烹調的鍋子不吃敲擊、不預存");
		}

		[Test]
		public void Tap_OverflowCarriesToNextPortion()
		{
			ProductionChainState chain = NewChain();
			EnqueueAll(chain, 0d, "a", "b");
			chain.Tick(9d); // 90

			ChainResult r = chain.Tap(9d); // 120 → 完成，溢出 20

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted }, Kinds(r));
			Assert.AreEqual(9d, r.Changes[0].Time, Tol);
			Assert.AreEqual("b", chain.BoardItem);
			Assert.AreEqual(20d, chain.BoardProgress, Tol);
		}

		[Test]
		public void Tap_OverflowWithEmptyQueue_IsDiscarded()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);
			chain.Tick(9d);
			chain.Tap(9d);
			Assert.IsNull(chain.BoardItem);

			chain.Enqueue("b", 9d);

			Assert.AreEqual(0d, chain.BoardProgress);
		}

		[Test]
		public void Tap_OverflowLargeEnough_CompletesSeveralPortions()
		{
			ProductionChainState chain = NewChain(Params(board: Board(tap: 250f)));
			EnqueueAll(chain, 0d, "a", "b", "c");

			ChainResult r = chain.Tap(0d); // 250 = 兩份 + 50

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted, BoardCompleted, BoardStarted }, Kinds(r));
			CollectionAssert.AreEqual(new[] { "a", "b" }, chain.PotContents);
			Assert.AreEqual("c", chain.BoardItem);
			Assert.AreEqual(50d, chain.BoardProgress, Tol);
		}

		[Test]
		public void Tap_CookOverflow_IsDiscarded()
		{
			ProductionChainState chain = NewChain(Params(pot: Pot(tap: 150f)));
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);

			ChainResult r = chain.Tap(t);

			CollectionAssert.AreEqual(new[] { CookCompleted }, Kinds(r));
			t = FillPot(chain, t, "b");
			chain.StartCook(t);
			Assert.AreEqual(0d, chain.CookProgress, "鍋子煮完時多出的一律丟掉");
			Assert.AreEqual(CookSeconds, chain.CookSecondsRemaining, Tol);
		}

		// ---- 去向 ----

		[TestCase(PotAreaMode.Cook, ProcessedDestination.Pot)]
		[TestCase(PotAreaMode.Prep, ProcessedDestination.Plate)]
		public void Destination_FollowsMode(PotAreaMode mode, ProcessedDestination expected)
		{
			ProductionChainState chain = NewChain(mode: mode);
			chain.Enqueue("a", 0d);

			ChainResult r = chain.Tick(10d);

			AssertCompleted(SingleOf(r, BoardCompleted), "a", expected, 10d);
			Assert.AreEqual(expected == ProcessedDestination.Pot ? 1 : 0, chain.PotContents.Count);
			Assert.AreEqual(expected == ProcessedDestination.Plate ? 1 : 0, chain.Plate.Count);
			Assert.AreEqual(expected == ProcessedDestination.Plate, r.PlateChanged);
		}

		[Test]
		public void Destination_WhileCooking_IsPlateEvenInCookMode()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			chain.Enqueue("b", t); // 開煮後才排入：不屬於 D2 綁定

			ChainResult r = chain.Tick(t + BoardSeconds);

			Assert.AreEqual(0, chain.PlateBoundCount);
			AssertCompleted(SingleOf(r, BoardCompleted), "b", ProcessedDestination.Plate, t + BoardSeconds);
			CollectionAssert.AreEqual(new[] { "a" }, chain.PotContents, "烹調中的鍋不會再增加");
		}

		[TestCase(PotAreaMode.Cook, PotAreaMode.Prep, ProcessedDestination.Plate)]
		[TestCase(PotAreaMode.Prep, PotAreaMode.Cook, ProcessedDestination.Pot)]
		public void Destination_SwitchModeMidProcessing_UsesModeAtCompletion(PotAreaMode from, PotAreaMode to, ProcessedDestination expected)
		{
			ProductionChainState chain = NewChain(mode: from);
			chain.Enqueue("a", 0d);
			chain.Tick(5d);

			ChainResult switched = chain.SetMode(to, 5d);
			ChainResult r = chain.Tick(10d);

			CollectionAssert.AreEqual(new[] { ModeChanged }, Kinds(switched));
			Assert.AreEqual(to, switched.Changes[0].Mode);
			AssertCompleted(SingleOf(r, BoardCompleted), "a", expected, 10d);
		}

		[Test]
		public void SetMode_SettlesWithOldModeBeforeSwitching()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			ChainResult r = chain.SetMode(Prep, 12d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, ModeChanged }, Kinds(r));
			AssertCompleted(r.Changes[0], "a", ProcessedDestination.Pot, 10d);
			Assert.AreEqual(12d, r.Changes[1].Time);
			CollectionAssert.AreEqual(new[] { "a" }, chain.PotContents);
			Assert.AreEqual(Prep, chain.Mode);
		}

		[Test]
		public void SetMode_SameMode_IsAcceptedWithoutChange()
		{
			ProductionChainState chain = NewChain();

			ChainResult r = chain.SetMode(Cook, 1d);

			Assert.IsTrue(r.Accepted);
			Assert.IsEmpty(r.Changes);
		}

		[Test]
		public void SetMode_InvalidMode_Throws()
		{
			ProductionChainState chain = NewChain();

			Assert.Throws<ArgumentOutOfRangeException>(() => chain.SetMode((PotAreaMode)7, 1d));
			Assert.AreEqual(Cook, chain.Mode);
		}

		// ---- D2：開煮當下已在砧板 / 佇列上的份數 ----

		[Test]
		public void D2_PortionsPresentAtCookStart_GoToPlateEvenIfPotFinishesFirst()
		{
			// 烹調 2 秒，比砧板快：鍋子先煮完，開煮前已排的仍上碟
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: 50f)));
			double t = FillPot(chain, 0d, "a");               // t = 10
			EnqueueAll(chain, t, "b", "c");

			chain.StartCook(t);
			Assert.AreEqual(2, chain.PlateBoundCount);

			ChainResult r = chain.Tick(30d);

			CollectionAssert.AreEqual(new[] { CookCompleted, BoardCompleted, BoardStarted, BoardCompleted }, Kinds(r));
			Assert.AreEqual(12d, r.Changes[0].Time, Tol);
			AssertCompleted(r.Changes[1], "b", ProcessedDestination.Plate, 20d);
			AssertCompleted(r.Changes[3], "c", ProcessedDestination.Plate, 30d);
			CollectionAssert.AreEqual(new[] { "b", "c" }, chain.Plate);
			Assert.IsEmpty(chain.PotContents);
			Assert.AreEqual(0, chain.PlateBoundCount);

			// 綁定的份數處理完後，回到依模式
			chain.Enqueue("d", 30d);
			AssertCompleted(SingleOf(chain.Tick(40d), BoardCompleted), "d", ProcessedDestination.Pot, 40d);
		}

		[Test]
		public void D2_PlateBoundCount_DecrementsPerCompletion()
		{
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: 50f)));
			double t = FillPot(chain, 0d, "a");
			EnqueueAll(chain, t, "b", "c", "d");
			chain.StartCook(t);
			Assert.AreEqual(3, chain.PlateBoundCount);

			chain.Enqueue("e", t);   // 開煮後才排入，不綁定
			Assert.AreEqual(3, chain.PlateBoundCount);

			chain.Tick(t + BoardSeconds);
			Assert.AreEqual(2, chain.PlateBoundCount);
			chain.Tick(t + BoardSeconds * 3);
			Assert.AreEqual(0, chain.PlateBoundCount);

			ChainResult r = chain.Tick(t + BoardSeconds * 4);
			AssertCompleted(SingleOf(r, BoardCompleted), "e", ProcessedDestination.Pot, t + BoardSeconds * 4);
		}

		[TestCase(PotAreaMode.Cook, ProcessedDestination.Pot)]
		[TestCase(PotAreaMode.Prep, ProcessedDestination.Plate)]
		public void D2_EnqueuedDuringCooking_CompletingAfterCookEnds_FollowsMode(PotAreaMode mode, ProcessedDestination expected)
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");               // t = 10，烹調到 30
			chain.StartCook(t);
			chain.SetMode(mode, t);
			EnqueueAll(chain, 15d, "b", "c");                 // b：15 → 25（烹調中）；c：25 → 35（煮完後）

			ChainResult r = chain.Tick(40d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted, CookCompleted, BoardCompleted }, Kinds(r));
			AssertCompleted(r.Changes[0], "b", ProcessedDestination.Plate, 25d);
			Assert.AreEqual(30d, r.Changes[2].Time, Tol);
			AssertCompleted(r.Changes[3], "c", expected, 35d);
		}

		[Test]
		public void D2_SimultaneousPassiveCompletion_SettlesBoardFirst()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");               // 烹調 10 → 30
			chain.StartCook(t);
			chain.Enqueue("b", 20d);                          // 20 → 30

			ChainResult r = chain.Tick(30d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, CookCompleted }, Kinds(r));
			AssertCompleted(r.Changes[0], "b", ProcessedDestination.Plate, 30d);
			CollectionAssert.AreEqual(new[] { "b" }, chain.Plate);
			Assert.IsEmpty(chain.PotContents);
		}

		[Test]
		public void D2_SimultaneousCompletionByTap_SettlesBoardFirst()
		{
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: BoardRate)));
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			chain.Enqueue("b", t);
			chain.Tick(t + 8d);                                // 兩站都是 80

			ChainResult r = chain.Tap(t + 8d);                 // 兩站都到 110

			CollectionAssert.AreEqual(new[] { BoardCompleted, CookCompleted }, Kinds(r));
			AssertCompleted(r.Changes[0], "b", ProcessedDestination.Plate, t + 8d);
			CollectionAssert.AreEqual(new[] { "b" }, chain.Plate);
		}

		[Test]
		public void D2_RecookRecomputesBoundCount()
		{
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: 50f)));
			double t = FillPot(chain, 0d, "a");               // t = 10
			EnqueueAll(chain, t, "b", "c", "d");
			chain.StartCook(t);                               // 綁定 b c d
			chain.Tick(20d);                                  // 12 煮完；b 20 上碟；c 開始
			Assert.AreEqual(2, chain.PlateBoundCount);
			chain.MovePlateToPot(0, 20d);                     // 鍋 [b]
			chain.Enqueue("e", 20d);                          // 佇列 [d, e]，e 尚未綁定
			Assert.AreEqual(2, chain.PlateBoundCount);

			chain.StartCook(20d);

			Assert.AreEqual(3, chain.PlateBoundCount, "再次開煮時重新計算為當下砧板 + 佇列的份數");
			chain.Tick(50d);                                  // 22 煮完；c 30、d 40、e 50
			CollectionAssert.AreEqual(new[] { "c", "d", "e" }, chain.Plate);
			Assert.IsEmpty(chain.PotContents);
		}

		// ---- 開煮 / 煮完 ----

		[Test]
		public void StartCook_EmptyPot_IsRejected()
		{
			ProductionChainState chain = NewChain();

			ChainResult r = chain.StartCook(1d);

			Assert.IsFalse(r.Accepted);
			Assert.AreEqual(ChainRejectReason.PotEmpty, r.RejectReason);
			Assert.IsFalse(chain.IsCooking);
			Assert.IsFalse(chain.CanStartCook);
		}

		[Test]
		public void StartCook_WhileCooking_IsRejected()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			Assert.IsFalse(chain.CanStartCook);

			ChainResult r = chain.StartCook(t + 1d);

			Assert.AreEqual(ChainRejectReason.PotCooking, r.RejectReason);
			Assert.AreEqual(t + CookSeconds, t + 1d + chain.CookSecondsRemaining, Tol, "原本的烹調不受影響");
		}

		[Test]
		public void StartCook_SettlesFirst_PortionArrivingBeforeNowCounts()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			ChainResult r = chain.StartCook(10d); // 結算時 a 剛好入鍋

			Assert.IsTrue(r.Accepted);
			CollectionAssert.AreEqual(new[] { BoardCompleted, CookStarted }, Kinds(r));
			CollectionAssert.AreEqual(new[] { "a" }, r.Changes[1].Items);
			Assert.IsTrue(r.Contains(CookStarted));
			Assert.IsFalse(r.Contains(CookCompleted));
			Assert.IsFalse(r.PlateChanged);
		}

		[Test]
		public void StartCook_StartsWithCurrentPotContents()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a", "b");
			Assert.IsTrue(chain.CanStartCook);

			ChainResult r = chain.StartCook(t);

			ChainChange started = SingleOf(r, CookStarted);
			CollectionAssert.AreEqual(new[] { "a", "b" }, started.Items);
			Assert.AreEqual(t, started.Time);
			Assert.IsTrue(chain.IsCooking);
			CollectionAssert.AreEqual(new[] { "a", "b" }, chain.PotContents);
			Assert.AreEqual(CookSeconds, chain.CookSecondsRemaining, Tol);
		}

		[Test]
		public void Cook_Completes_ReturnsCookedItemsAndEmptiesPot_KeepsPlate()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a", "b");
			chain.SetMode(Prep, t);
			chain.Enqueue("p", t);
			t = t + BoardSeconds;
			chain.Tick(t);                                    // 碟 [p]
			chain.StartCook(t);
			ChainResult started = chain.StartCook(t);
			Assert.AreEqual(ChainRejectReason.PotCooking, started.RejectReason);

			ChainResult r = chain.Tick(t + CookSeconds);

			ChainChange done = SingleOf(r, CookCompleted);
			CollectionAssert.AreEqual(new[] { "a", "b" }, done.Items);
			Assert.AreEqual(t + CookSeconds, done.Time, Tol);
			Assert.IsEmpty(chain.PotContents);
			Assert.IsFalse(chain.IsCooking);
			Assert.AreEqual(0d, chain.CookProgress);
			CollectionAssert.AreEqual(new[] { "p" }, chain.Plate, "碟子跨鍋保留（P2-A）");
		}

		[TestCase(1)]
		[TestCase(5)]
		[TestCase(10)]
		public void Cook_DurationIndependentOfPortionCount(int portions)
		{
			ProductionChainState chain = NewChain(Params(board: Board(rate: 1000f)));
			string[] ids = Enumerable.Range(0, portions).Select(i => "i" + i).ToArray();
			double t = FillPot(chain, 0d, ids);

			chain.StartCook(t);

			Assert.AreEqual(CookSeconds, chain.CookSecondsRemaining, Tol, "烹調工作量固定（R2）");
			Assert.IsEmpty(chain.Tick(t + CookSeconds - 0.01d).Changes);
			Assert.AreEqual(portions, SingleOf(chain.Tick(t + CookSeconds), CookCompleted).Items.Count);
		}

		[Test]
		public void CookEvents_ItemsAreSnapshots()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			ChainChange started = SingleOf(chain.StartCook(t), CookStarted);
			chain.Tick(t + CookSeconds);

			FillPot(chain, t + CookSeconds, "b");

			CollectionAssert.AreEqual(new[] { "a" }, started.Items, "事件中的清單不會隨鍋子改變");
		}

		// ---- 碟子 ----

		private static ProductionChainState ChainWithPlate(params string[] ids)
		{
			ProductionChainState chain = NewChain(mode: Prep);
			EnqueueAll(chain, 0d, ids);
			chain.Tick(BoardSeconds * ids.Length);
			CollectionAssert.AreEqual(ids, chain.Plate);
			return chain;
		}

		[Test]
		public void MovePlateToPot_MovesOne_PlateCompacts()
		{
			ProductionChainState chain = ChainWithPlate("a", "b", "c");

			ChainResult r = chain.MovePlateToPot(1, 30d);

			ChainChange moved = SingleOf(r, PlateMovedToPot);
			Assert.AreEqual("b", moved.ItemId);
			Assert.AreEqual(1, moved.Index);
			Assert.IsTrue(r.PlateChanged);
			CollectionAssert.AreEqual(new[] { "a", "c" }, chain.Plate);
			CollectionAssert.AreEqual(new[] { "b" }, chain.PotContents);
			Assert.AreEqual(3, chain.CountedPortions, "移動不改變份數");
		}

		[Test]
		public void MoveAllPlateToPot_MovesInPlateOrder_AfterExistingPotContents()
		{
			ProductionChainState chain = ChainWithPlate("a", "b", "c");
			chain.SetMode(Cook, 30d);
			chain.Enqueue("x", 30d);
			chain.Tick(40d);                                  // 鍋 [x]

			ChainResult r = chain.MoveAllPlateToPot(40d);

			CollectionAssert.AreEqual(new[] { PlateMovedToPot, PlateMovedToPot, PlateMovedToPot }, Kinds(r));
			CollectionAssert.AreEqual(new[] { "a", "b", "c" }, r.Changes.Select(c => c.ItemId));
			Assert.IsTrue(r.Changes.All(c => c.Index == 0), "緊密清單：每次都從最前面移走");
			CollectionAssert.AreEqual(new[] { "x", "a", "b", "c" }, chain.PotContents);
			Assert.IsEmpty(chain.Plate);
		}

		[Test]
		public void MovePlateToPot_WhileCooking_IsRejected()
		{
			ProductionChainState chain = ChainWithPlate("a", "b");
			chain.MovePlateToPot(0, 20d);
			chain.StartCook(20d);

			ChainResult one = chain.MovePlateToPot(0, 21d);
			ChainResult all = chain.MoveAllPlateToPot(21d);

			Assert.AreEqual(ChainRejectReason.PotCooking, one.RejectReason);
			Assert.AreEqual(ChainRejectReason.PotCooking, all.RejectReason);
			CollectionAssert.AreEqual(new[] { "b" }, chain.Plate);
			CollectionAssert.AreEqual(new[] { "a" }, chain.PotContents);
		}

		[Test]
		public void MovePlateToPot_AfterCookCompletesDuringSettlement_IsAccepted()
		{
			ProductionChainState chain = ChainWithPlate("a", "b");
			chain.MovePlateToPot(0, 20d);
			chain.StartCook(20d);                             // 煮到 40

			ChainResult r = chain.MovePlateToPot(0, 40d);

			Assert.IsTrue(r.Accepted);
			CollectionAssert.AreEqual(new[] { CookCompleted, PlateMovedToPot }, Kinds(r));
			CollectionAssert.AreEqual(new[] { "b" }, chain.PotContents);
		}

		[Test]
		public void MoveAllPlateToPot_EmptyPlate_IsRejected()
		{
			ProductionChainState chain = NewChain();

			ChainResult r = chain.MoveAllPlateToPot(1d);

			Assert.AreEqual(ChainRejectReason.PlateEmpty, r.RejectReason);
			Assert.IsEmpty(r.Changes);
		}

		[Test]
		public void DiscardFromPlate_ReturnsIdAndCompacts()
		{
			ProductionChainState chain = ChainWithPlate("a", "b", "c");

			ChainResult r = chain.DiscardFromPlate(0, 30d);

			Assert.IsTrue(r.Accepted);
			ChainChange discarded = SingleOf(r, PlateDiscarded);
			Assert.AreEqual("a", discarded.ItemId);
			Assert.AreEqual(0, discarded.Index);
			Assert.IsTrue(r.PlateChanged);
			CollectionAssert.AreEqual(new[] { "b", "c" }, chain.Plate);
			Assert.AreEqual(2, chain.CountedPortions);
		}

		[Test]
		public void DiscardFromPlate_WhileCooking_IsAllowed()
		{
			ProductionChainState chain = ChainWithPlate("a", "b");
			chain.MovePlateToPot(0, 20d);
			chain.StartCook(20d);

			ChainResult r = chain.DiscardFromPlate(0, 21d);

			Assert.IsTrue(r.Accepted);
			Assert.IsEmpty(chain.Plate);
		}

		[TestCase(-1)]
		[TestCase(2)]
		public void PlateIndexOutOfRange_Throws_StateUnchanged(int index)
		{
			ProductionChainState chain = ChainWithPlate("a", "b");

			Assert.Throws<ArgumentOutOfRangeException>(() => chain.MovePlateToPot(index, 25d));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.DiscardFromPlate(index, 25d));
			CollectionAssert.AreEqual(new[] { "a", "b" }, chain.Plate);
			Assert.AreEqual(20d, chain.SettledTime, "驗證失敗時不結算");
		}

		[Test]
		public void PlateIndex_RefersToPlateBeforeSettlement()
		{
			ProductionChainState chain = ChainWithPlate("a");   // t = 10
			chain.Enqueue("b", 10d);                           // 20 上碟

			// 結算後才會出現的索引不算
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.MovePlateToPot(1, 25d));

			ChainResult r = chain.MovePlateToPot(0, 25d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, PlateMovedToPot }, Kinds(r));
			AssertCompleted(r.Changes[0], "b", ProcessedDestination.Plate, 20d);
			Assert.AreEqual(1, r.Changes[0].Index);
			Assert.AreEqual("a", r.Changes[1].ItemId);
			CollectionAssert.AreEqual(new[] { "b" }, chain.Plate);
			CollectionAssert.AreEqual(new[] { "a" }, chain.PotContents);
		}

		// ---- 參數變動 ----

		[Test]
		public void SetParams_SettlesWithOldParamsFirst()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);

			ChainResult r = chain.SetParams(Params(board: Board(rate: 1f)), 12d);

			AssertCompleted(SingleOf(r, BoardCompleted), "a", ProcessedDestination.Pot, 10d);
		}

		[Test]
		public void SetParams_RateChange_KeepsBoardProgress()
		{
			ProductionChainState chain = NewChain();
			EnqueueAll(chain, 0d, "a", "b");
			chain.Tick(4d);                                   // 40

			chain.SetParams(Params(board: Board(rate: 20f)), 4d);

			Assert.AreEqual(40d, chain.BoardProgress, Tol);
			Assert.AreEqual(3d, chain.BoardSecondsRemaining, Tol);
			AssertCompleted(SingleOf(chain.Tick(7d), BoardCompleted), "a", ProcessedDestination.Pot, 7d);
		}

		[Test]
		public void SetParams_WorkChange_KeepsRatio()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);
			chain.Tick(4d);

			chain.SetParams(Params(board: Board(work: 50f)), 4d);

			Assert.AreEqual(0.4d, chain.BoardRatio, Tol);
			Assert.AreEqual(20d, chain.BoardProgress, Tol);
		}

		[Test]
		public void SetParams_KeepsCookProgress()
		{
			ProductionChainState chain = NewChain();
			double t = FillPot(chain, 0d, "a");
			chain.StartCook(t);
			chain.Tick(t + 4d);                               // 20

			chain.SetParams(Params(pot: Pot(rate: 10f)), t + 4d);

			Assert.AreEqual(20d, chain.CookProgress, Tol);
			Assert.AreEqual(8d, chain.CookSecondsRemaining, Tol);
		}

		[Test]
		public void SetParams_CapacityReduced_KeepsAllPortions_BlocksEnqueueOnly()
		{
			ProductionChainState chain = ChainWithPlate("a", "b", "c");   // t = 30
			EnqueueAll(chain, 30d, "d", "e");
			Assert.AreEqual(5, chain.CountedPortions);

			ChainResult r = chain.SetParams(Params(capacity: 2), 30d);

			Assert.IsTrue(r.Accepted);
			Assert.IsEmpty(r.Changes, "不丟食材");
			Assert.AreEqual(5, chain.CountedPortions);
			Assert.AreEqual(0, chain.RemainingCapacity);
			Assert.IsFalse(chain.CanEnqueue);
			Assert.AreEqual(ChainRejectReason.CapacityFull, chain.Enqueue("f", 30d).RejectReason);

			// 已在鏈上的照常流動（碟子入鍋也不另外拒絕）
			chain.Tick(50d);
			CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, chain.Plate);
			chain.SetMode(Cook, 50d);
			Assert.IsTrue(chain.MoveAllPlateToPot(50d).Accepted);
			Assert.AreEqual(5, chain.PotContents.Count);

			// 份數降到上限以下才能再排入
			chain.StartCook(50d);
			Assert.IsTrue(chain.CanEnqueue);
		}

		[Test]
		public void SetParams_Null_Throws()
		{
			ProductionChainState chain = NewChain();

			Assert.Throws<ArgumentNullException>(() => chain.SetParams(null, 1d));
		}

		// ---- 時間 ----

		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void NonFiniteTime_Throws_StateUnchanged(double now)
		{
			ProductionChainState chain = ChainWithPlate("a");   // t = 10
			chain.Enqueue("b", 10d);

			Assert.Throws<ArgumentOutOfRangeException>(() => chain.Tick(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.Tap(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.Enqueue("c", now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.SetMode(Cook, now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.StartCook(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.MovePlateToPot(0, now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.MoveAllPlateToPot(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.DiscardFromPlate(0, now));
			Assert.Throws<ArgumentOutOfRangeException>(() => chain.SetParams(Params(), now));

			Assert.AreEqual(10d, chain.SettledTime);
			Assert.AreEqual(Prep, chain.Mode);
			Assert.AreEqual("b", chain.BoardItem);
			CollectionAssert.AreEqual(new[] { "a" }, chain.Plate);
		}

		[Test]
		public void TimeBackwards_DoesNotAdvanceOrGoNegative()
		{
			ProductionChainState chain = NewChain();
			chain.Enqueue("a", 0d);
			chain.Tick(5d);

			ChainResult r = chain.Tick(3d);

			Assert.IsEmpty(r.Changes);
			Assert.AreEqual(5d, chain.SettledTime);
			Assert.AreEqual(50d, chain.BoardProgress, Tol);
			Assert.IsEmpty(chain.Tick(9.9d).Changes, "倒退掉的時間不折算為進度");
			AssertCompleted(SingleOf(chain.Tick(10d), BoardCompleted), "a", ProcessedDestination.Pot, 10d);
		}

		[Test]
		public void TimeBackwards_ActionsHappenAtSettledTime()
		{
			ProductionChainState chain = NewChain();
			chain.Tick(20d);

			ChainResult r = chain.Enqueue("a", 15d);

			Assert.AreEqual(20d, SingleOf(r, BoardStarted).Time, "動作發生在已結算時刻，不會往回開始");
			chain.Tick(25d);
			Assert.AreEqual(50d, chain.BoardProgress, Tol);
		}

		[Test]
		public void Changes_AreInTimeOrder_WithinTolerance()
		{
			// 文件化的容差（ChainChange.Time）：相鄰變化倒序至多 1 微秒、不晚於已結算時刻 2 微秒
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: 50f)));
			double t = FillPot(chain, 0d, "a");
			EnqueueAll(chain, t, "b", "c", "d");
			chain.StartCook(t);

			ChainResult r = chain.Tick(100d);

			Assert.AreEqual(6, r.Changes.Count);
			for (int i = 1; i < r.Changes.Count; i++)
			{
				Assert.GreaterOrEqual(r.Changes[i].Time, r.Changes[i - 1].Time - 1e-6, r.Changes[i].ToString());
			}
			Assert.LessOrEqual(r.Changes.Max(c => c.Time), chain.SettledTime + 2e-6);
		}

		// ---- 幀率無關 ----

		private delegate ChainResult ChainAction(ProductionChainState chain, double now);

		private static readonly (double Time, ChainAction Act)[] Script =
		{
			(0d, (c, t) => c.Enqueue("a", t)),
			(0d, (c, t) => c.Enqueue("b", t)),
			(0d, (c, t) => c.Enqueue("c", t)),
			(0.5d, (c, t) => c.Tap(t)),
			(21.7d, (c, t) => c.StartCook(t)),
			(22d, (c, t) => c.Enqueue("d", t)),
			(22d, (c, t) => c.Enqueue("e", t)),
			(23.1d, (c, t) => c.Tap(t)),
			(31.3d, (c, t) => c.SetMode(PotAreaMode.Prep, t)),
			(47.9d, (c, t) => c.MoveAllPlateToPot(t)),
			(48.2d, (c, t) => c.SetMode(PotAreaMode.Cook, t)),
			(48.5d, (c, t) => c.Enqueue("f", t)),
			(49d, (c, t) => c.StartCook(t)),
			(52.25d, (c, t) => c.Tap(t)),
			(90d, (c, t) => c.Tick(t)),
		};

		private sealed class ScriptRun
		{
			public ProductionChainState Chain;
			public List<ChainChange> Changes;
			public int Ticks;
			public double TimeBase;
		}

		/// <summary>
		/// 依腳本執行（腳本時間 + timeBase）；frameSeconds &gt; 0 時在動作之間每幀 Tick
		/// （幀時間以 timeBase + 索引 × 幀長計算，避免測試驅動本身累加誤差）。
		/// </summary>
		private static ScriptRun RunScript(double frameSeconds, double timeBase = 0d)
		{
			ProductionChainState chain = NewChain(now: timeBase);
			var changes = new List<ChainChange>();
			int ticks = 0;
			long frame = 1;
			foreach ((double time, ChainAction act) in Script)
			{
				if (frameSeconds > 0d)
				{
					for (; frame * frameSeconds < time; frame++)
					{
						changes.AddRange(chain.Tick(timeBase + frame * frameSeconds).Changes);
						ticks++;
					}
				}
				changes.AddRange(act(chain, timeBase + time).Changes);
			}
			return new ScriptRun { Chain = chain, Changes = changes, Ticks = ticks, TimeBase = timeBase };
		}

		/// <summary>兩次執行的變化清單（時刻扣掉各自的 timeBase）與最終狀態一致。</summary>
		private static void AssertSameRun(ScriptRun expected, ScriptRun actual, double timeTolerance, double progressTolerance)
		{
			Assert.AreEqual(expected.Changes.Count, actual.Changes.Count, "變化筆數");
			for (int i = 0; i < expected.Changes.Count; i++)
			{
				ChainChange x = expected.Changes[i];
				ChainChange y = actual.Changes[i];
				string at = $"change {i}: {x} vs {y}";
				Assert.AreEqual(x.Kind, y.Kind, at);
				Assert.AreEqual(x.ItemId, y.ItemId, at);
				Assert.AreEqual(x.Destination, y.Destination, at);
				Assert.AreEqual(x.Index, y.Index, at);
				Assert.AreEqual(x.Mode, y.Mode, at);
				CollectionAssert.AreEqual(x.Items, y.Items, at);
				Assert.AreEqual(x.Time - expected.TimeBase, y.Time - actual.TimeBase, timeTolerance, at);
			}
			ProductionChainState a = expected.Chain;
			ProductionChainState b = actual.Chain;
			Assert.AreEqual(a.BoardItem, b.BoardItem);
			CollectionAssert.AreEqual(a.Queue, b.Queue);
			CollectionAssert.AreEqual(a.PotContents, b.PotContents);
			CollectionAssert.AreEqual(a.Plate, b.Plate);
			Assert.AreEqual(a.IsCooking, b.IsCooking);
			Assert.AreEqual(a.PlateBoundCount, b.PlateBoundCount);
			Assert.AreEqual(a.BoardProgress, b.BoardProgress, progressTolerance);
			Assert.AreEqual(a.CookProgress, b.CookProgress, progressTolerance);
		}

		[TestCase(1d / 60d)]
		[TestCase(1d / 144d)]
		[TestCase(0.37d)]
		public void FrameRateIndependent_OneBigStepEqualsManySmallTicks(double frameSeconds)
		{
			ScriptRun coarse = RunScript(0d);
			ScriptRun fine = RunScript(frameSeconds);

			Assert.Greater(fine.Ticks, 100);
			AssertSameRun(coarse, fine, Tol, Tol);
		}

		/// <summary>Unix 秒量級的時間軸（約 1.7e9，double 解析度約 2.4e-7 秒）。</summary>
		private const double UnixBase = 1_700_000_000d;
		private const double UnixTimeTol = 1e-6;

		[TestCase(0d)]
		[TestCase(1d / 60d)]
		[TestCase(0.37d)]
		public void FrameRateIndependent_AtUnixScaleTimes(double frameSeconds)
		{
			// 基準：時間從 0 起算、一次大步；對照：Unix 秒量級、（可選）每幀 Tick——時刻誤差在 1 微秒內，結果相同
			ScriptRun reference = RunScript(0d);
			ScriptRun unix = RunScript(frameSeconds, UnixBase);

			AssertSameRun(reference, unix, UnixTimeTol, BoardRate * UnixTimeTol * 10d);
		}

		[Test]
		public void FrameRateScript_CoversInterestingPaths()
		{
			// 腳本自檢：確保上面的比較涵蓋了敲擊溢出、D2 綁定上碟、烹調中上碟、煮完、全部入鍋
			List<ChainChange> changes = RunScript(0d).Changes;

			Assert.AreEqual(2, changes.Count(c => c.Kind == CookStarted));
			Assert.AreEqual(2, changes.Count(c => c.Kind == CookCompleted));
			Assert.IsTrue(changes.Any(c => c.Kind == BoardCompleted && c.Destination == ProcessedDestination.Plate));
			Assert.IsTrue(changes.Any(c => c.Kind == BoardCompleted && c.Destination == ProcessedDestination.Pot));
			Assert.IsTrue(changes.Any(c => c.Kind == PlateMovedToPot));
		}

		[TestCase(0d)]
		[TestCase(UnixBase + 0.123d)]
		public void SimultaneousCompletion_NonIntegerRate_BoardFirst(double timeBase)
		{
			// 砧板一份 50 / 11.2 秒、烹調 100 / 11.2 秒：開煮後排入的 x、y 兩份接續完成，y 的完成時刻（兩段相加）
			// 與煮完時刻（一段）理論上相同，只差捨入誤差 → 視為同時，先結算砧板，y 上碟（若鍋子先結算，y 會依烹調模式入鍋）
			ProductionChainParams p = Params(board: Board(work: 50f, rate: 11.2f), pot: Pot(work: 100f, rate: 11.2f));
			ProductionChainState chain = NewChain(p, now: timeBase);
			double t = FillPot(chain, timeBase, "a");
			chain.StartCook(t);
			EnqueueAll(chain, t, "x", "y");
			Assert.AreEqual(0, chain.PlateBoundCount);

			ChainResult r = chain.Tick(t + 20d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted, BoardCompleted, CookCompleted }, Kinds(r));
			Assert.AreEqual("y", r.Changes[2].ItemId);
			Assert.AreEqual(ProcessedDestination.Plate, r.Changes[2].Destination);
			Assert.AreEqual(r.Changes[3].Time, r.Changes[2].Time, UnixTimeTol);
			CollectionAssert.AreEqual(new[] { "x", "y" }, chain.Plate);
			Assert.IsEmpty(chain.PotContents);
		}

		[Test]
		public void SimultaneousCompletion_WithinTolerance_IndependentOfTickTiming()
		{
			// 砧板這份比鍋子晚 0.5 微秒完成（在 1 微秒容差內，視為同時）。不論中間是否有一次 Tick 剛好落在
			// 「鍋子已在容差內到期、砧板還差一點」的那段時間，結果都相同：先結算砧板，上碟
			ProductionChainState Setup()
			{
				ProductionChainState chain = NewChain(Params(pot: Pot(rate: BoardRate)));
				double t = FillPot(chain, 0d, "a");           // t = 10，煮到 20
				chain.StartCook(t);
				chain.Enqueue("b", t + 5e-7);                 // 20 + 5e-7 完成
				return chain;
			}

			ProductionChainState direct = Setup();
			ProductionChainState stepped = Setup();

			ChainResult once = direct.Tick(30d);
			ChainResult between = stepped.Tick(20d - 7.5e-7);
			ChainResult rest = stepped.Tick(30d);

			CollectionAssert.AreEqual(new[] { BoardCompleted, CookCompleted }, Kinds(once));
			CollectionAssert.AreEqual(Kinds(once), Kinds(between).Concat(Kinds(rest)).ToArray());
			Assert.AreEqual(ProcessedDestination.Plate, once.Changes[0].Destination);
			Assert.AreEqual(ProcessedDestination.Plate, between.Changes[0].Destination);
			CollectionAssert.AreEqual(direct.Plate, stepped.Plate);
			Assert.LessOrEqual(between.Changes[0].Time, stepped.SettledTime + 2e-6, "完成時刻至多比已結算時刻晚 2 微秒");
		}

		[TestCase(0d, double.NaN)]
		[TestCase(0d, -0.75e-6)]
		[TestCase(0d, 0d)]
		[TestCase(0d, 0.75e-6)]
		[TestCase(0d, 1.5e-6)]
		[TestCase(UnixBase, double.NaN)]
		[TestCase(UnixBase, -0.75e-6)]
		[TestCase(UnixBase, 0.75e-6)]
		public void NotSimultaneous_BoardJustOutsideTolerance_CookFirstRegardlessOfTickTiming(double timeBase, double middleOffset)
		{
			// 反向邊界：砧板這份比鍋子晚 1.5 微秒完成（超出 1 微秒容差，不算同時）。不論中間那次 Tick 落在哪裡
			// （NaN = 沒有中間那次），都先煮完，b 之後依模式完成（烹調模式 → 入鍋）
			ProductionChainState chain = NewChain(Params(pot: Pot(rate: BoardRate)), now: timeBase);
			double t = FillPot(chain, timeBase, "a");
			chain.StartCook(t);
			chain.Enqueue("b", t + 1.5e-6);
			double cookDone = t + chain.Params.Pot.PassiveSeconds;

			var changes = new List<ChainChange>();
			if (!double.IsNaN(middleOffset)) changes.AddRange(chain.Tick(cookDone + middleOffset).Changes);
			changes.AddRange(chain.Tick(cookDone + 10d).Changes);

			CollectionAssert.AreEqual(new[] { CookCompleted, BoardCompleted }, changes.Select(c => c.Kind));
			Assert.AreEqual("b", changes[1].ItemId);
			Assert.AreEqual(ProcessedDestination.Pot, changes[1].Destination);
			CollectionAssert.AreEqual(new[] { "b" }, chain.PotContents);
			Assert.IsEmpty(chain.Plate);
		}

		[Test]
		public void TieWindow_NextPortionAnchoredJustAfterNow_TapCompletesItInTheSameResult()
		{
			// b 被拉進同刻視窗（完成時刻 = 20 + 0.5 微秒，晚於這次結算的 t），c 從那個稍晚的時刻開始。
			// 同一個 t 的敲擊讓 c 一開始就達標：c 在這次 Tap 的結果中完成（完成時刻 = 它的開始時刻），不必等下一次 Tick
			ProductionChainState chain = NewChain(Params(board: Board(tap: 150f), pot: Pot(rate: BoardRate)));
			double t = FillPot(chain, 0d, "a");                // t = 10，煮到 20
			chain.StartCook(t);
			EnqueueAll(chain, t + 5e-7, "b", "c");             // b：20 + 5e-7 完成
			double middle = 20d - 7.5e-7;
			ChainResult settled = chain.Tick(middle);
			CollectionAssert.AreEqual(new[] { BoardCompleted, BoardStarted, CookCompleted }, Kinds(settled));
			double cStart = settled.Changes[1].Time;
			Assert.Greater(cStart, middle + 1e-6, "c 的錨點晚於 t 超過 1 微秒（測試前提）");

			ChainResult tapped = chain.Tap(middle);

			ChainChange done = SingleOf(tapped, BoardCompleted);
			Assert.AreEqual("c", done.ItemId);
			Assert.AreEqual(ProcessedDestination.Pot, done.Destination, "鍋子已煮完、烹調模式 → 入鍋");
			Assert.AreEqual(cStart, done.Time);
			Assert.LessOrEqual(done.Time, chain.SettledTime + 2e-6);
			Assert.IsNull(chain.BoardItem);
			Assert.IsEmpty(chain.Tick(middle + 1d).Changes, "多出的不保留，之後沒有別的完成");
		}

		[Test]
		public void ExtremeTapPower_CompletesEverything_OverflowAtQueueEndDiscarded()
		{
			ProductionChainState chain = NewChain(Params(board: Board(tap: 1e30f), pot: Pot(tap: 1e30f), capacity: 10));
			string[] ids = Enumerable.Range(0, 10).Select(i => "i" + i).ToArray();
			EnqueueAll(chain, 0d, ids);                       // 砧板 1 + 佇列 9

			ChainResult r = chain.Tap(0d);

			Assert.AreEqual(10, r.Changes.Count(c => c.Kind == BoardCompleted));
			Assert.AreEqual(9, r.Changes.Count(c => c.Kind == BoardStarted));
			CollectionAssert.AreEqual(ids, chain.PotContents);
			Assert.IsNull(chain.BoardItem);
			Assert.IsEmpty(chain.Queue);

			chain.StartCook(0d);
			ChainResult cooked = chain.Tap(0d);
			Assert.AreEqual(10, SingleOf(cooked, CookCompleted).Items.Count);
			Assert.IsFalse(chain.IsCooking);

			chain.Enqueue("z", 0d);
			Assert.AreEqual(0d, chain.BoardProgress, "佇列尾端的溢出不保留");
			Assert.AreEqual(0d, chain.CookProgress);
		}

		// ---- 不變量（固定種子的隨機動作序列）----

		[TestCase(1)]
		[TestCase(7)]
		[TestCase(42)]
		[TestCase(2026)]
		[TestCase(65535)]
		public void RandomActions_KeepInvariants(int seed)
		{
			const int capacity = 4;
			var rng = new Random(seed);
			ProductionChainState chain = NewChain(Params(capacity: capacity));
			var mirror = new ChainMirror(chain.Mode);
			var enqueued = new List<string>();
			double now = 0d;
			int nextId = 0;
			int imports = 0;

			for (int step = 0; step < 3000; step++)
			{
				string at = $"seed {seed} step {step}";
				// 時間：多半往前，偶爾同一刻或倒退
				int timeRoll = rng.Next(10);
				if (timeRoll < 7) now += rng.NextDouble() * 4d;
				else if (timeRoll == 9) now -= rng.NextDouble() * 2d;

				double settledBefore = chain.SettledTime;
				ChainResult r;
				switch (rng.Next(10))
				{
					case 0:
						r = chain.Tick(now);
						break;
					case 1:
					case 2:
						r = chain.Tap(now);
						break;
					case 3:
					case 4:
					{
						// 結算不改變份數：排入前（未結算）讀到的 CanEnqueue 就是結果（不論 now 跳多遠或倒退）
						bool could = chain.CanEnqueue;
						string id = "i" + nextId;
						r = chain.Enqueue(id, now);
						Assert.AreEqual(could, r.Accepted, at);
						if (r.Accepted)
						{
							enqueued.Add(id);
							nextId++;
						}
						else
						{
							Assert.AreEqual(ChainRejectReason.CapacityFull, r.RejectReason, at);
							Assert.GreaterOrEqual(chain.CountedPortions, capacity, at);
						}
						break;
					}
					case 5:
						r = chain.SetMode(rng.Next(2) == 0 ? Cook : Prep, now);
						break;
					case 6:
						r = chain.StartCook(now);
						if (r.RejectReason == ChainRejectReason.PotCooking) Assert.IsTrue(chain.IsCooking, at);
						else if (r.RejectReason == ChainRejectReason.PotEmpty) Assert.IsEmpty(chain.PotContents, at);
						else Assert.IsTrue(chain.IsCooking, at);
						break;
					case 7:
						r = chain.Plate.Count > 0 ? chain.MovePlateToPot(rng.Next(chain.Plate.Count), now) : chain.MoveAllPlateToPot(now);
						if (r.RejectReason == ChainRejectReason.PotCooking) Assert.IsTrue(chain.IsCooking, at);
						break;
					case 8:
						r = chain.Plate.Count > 0 ? chain.DiscardFromPlate(rng.Next(chain.Plate.Count), now) : chain.Tick(now);
						Assert.IsTrue(r.Accepted, at);
						break;
					default:
						switch (rng.Next(3))
						{
							case 0:
							{
								// 換速度 / 敲擊量 / 工作量（容量不變，才能檢查上限）
								var p = new ProductionChainParams(
									Board((float)(20d + rng.NextDouble() * 180d), (float)(1d + rng.NextDouble() * 30d), (float)(rng.NextDouble() * 80d)),
									Pot((float)(20d + rng.NextDouble() * 180d), (float)(1d + rng.NextDouble() * 20d), (float)(rng.NextDouble() * 80d)),
									capacity);
								r = chain.SetParams(p, now);
								break;
							}
							case 1:
								// 存讀檔往返：狀態（清單、模式、綁定份數）不變，從 max(now, 已結算時刻) 接著跑（中間的時間不補算）
								chain.Import(chain.Export(), Math.Max(now, chain.SettledTime));
								r = default;
								imports++;
								break;
							default:
								r = chain.MoveAllPlateToPot(now);
								break;
						}
						break;
				}

				// 變化清單完整描述了狀態改變（含獨立計算的去向與 D2 綁定份數）
				mirror.Apply(r);
				mirror.AssertMatches(chain);

				// 時間只往前；變化依時間排列（容差 1 微秒）且不晚於已結算時刻 2 微秒
				Assert.GreaterOrEqual(chain.SettledTime, settledBefore, at);
				double previous = double.NegativeInfinity;
				foreach (ChainChange c in r.Changes)
				{
					Assert.GreaterOrEqual(c.Time, previous - 1e-6, at);
					Assert.LessOrEqual(c.Time, chain.SettledTime + 2e-6, at);
					previous = c.Time;
				}

				// 份數永遠 ≤ 容量
				Assert.LessOrEqual(chain.CountedPortions, capacity, at);
				if (!chain.IsCooking) Assert.LessOrEqual(chain.PotContents.Count, capacity, at);
				Assert.AreEqual(chain.CountedPortions < capacity, chain.CanEnqueue, at);
				Assert.AreEqual(capacity - chain.CountedPortions, chain.RemainingCapacity, at);

				// 砧板閒置時佇列必為空；D2 綁定份數不超過砧板 + 佇列；烹調中鍋內不為空
				if (chain.BoardItem == null) Assert.IsEmpty(chain.Queue, at);
				Assert.That(chain.PlateBoundCount, Is.InRange(0, (chain.BoardItem != null ? 1 : 0) + chain.Queue.Count), at);
				if (chain.IsCooking) Assert.IsNotEmpty(chain.PotContents, at);
				Assert.That(chain.BoardRatio, Is.InRange(0d, 1d), at);
				Assert.That(chain.CookRatio, Is.InRange(0d, 1d), at);

				// 食材守恆：排入的 = 鏈上的 + 煮掉的 + 丟棄的
				var accounted = new List<string>();
				if (chain.BoardItem != null) accounted.Add(chain.BoardItem);
				accounted.AddRange(chain.Queue);
				accounted.AddRange(chain.PotContents);
				accounted.AddRange(chain.Plate);
				accounted.AddRange(mirror.Cooked);
				accounted.AddRange(mirror.Discarded);
				CollectionAssert.AreEquivalent(enqueued, accounted, at);
			}

			// 序列確實走過各種路徑
			Assert.Greater(mirror.Cooked.Count, 0);
			Assert.Greater(mirror.Discarded.Count, 0);
			Assert.Greater(enqueued.Count, 100);
			Assert.Greater(imports, 10);
		}
	}
}
