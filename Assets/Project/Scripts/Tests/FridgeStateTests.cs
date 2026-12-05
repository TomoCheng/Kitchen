using System;
using System.Collections.Generic;
using System.Linq;
using Kitchen.Core.Data;
using Kitchen.Core.Fridge;
using Kitchen.Core.Services;
using NUnit.Framework;
using static Kitchen.Core.Tests.FridgeTestUtil;

namespace Kitchen.Core.Tests
{
	public class FridgeStateTests
	{
		private const double Tol = 1e-9;
		private const FridgeLineKind N = FridgeLineKind.Normal;
		private const FridgeLineKind C = FridgeLineKind.Category;

		// 預設參數下的時長（由 FridgeParams 推算，不寫死設計值）
		private static readonly FridgeParams P = Params();
		private static readonly double D0 = Duration(P, 0);
		private static readonly double D2 = Duration(P, 2);
		private static readonly double Tap = P.TapSeconds;

		// 時鐘回調測試：Unix 秒量級的起點、往回調 1 小時後的 now、回調門檻（測試夾具值；實際門檻由 Runtime 從 GameConfig 傳入）
		private const double T0 = 1_700_000_000d;
		private const double RolledBack = T0 - 3600d;
		private const double RollbackThreshold = 60d;
		// Unix 秒量級下的比較容差（double 解析度約 2.4e-7 秒）
		private const double UnixTol = 1e-6;

		private static string[] Contents(FridgeState fridge) =>
			Enumerable.Range(0, fridge.SlotCount).Select(fridge.GetContent).ToArray();

		// ---- 建構子 / 參數驗證 ----

		[Test]
		public void Fixture_UsesDistinctLevelDurations()
		{
			// 夾具自檢：等級 2 = 2 倍速，Tap 小於一格時長（以下測試依賴這些關係）
			Assert.AreEqual(D0 / 2d, D2, Tol);
			Assert.Less(Tap * 4, D2);
		}

		[Test]
		public void Constructor_InvalidArguments_Throw()
		{
			var selector = new UniformIngredientSelector(StarterPool(), new SequenceRandom(0));

			Assert.Throws<ArgumentNullException>(() => new FridgeState(null, P, selector, 4));
			Assert.Throws<ArgumentNullException>(() => new FridgeState(Slots("N"), null, selector, 4));
			Assert.Throws<ArgumentNullException>(() => new FridgeState(Slots("N"), P, null, 4));
			Assert.Throws<ArgumentException>(() => new FridgeState(new FridgeSlotDefinition[0], P, selector, 4));
			Assert.Throws<ArgumentException>(() => new FridgeState(new[] { FridgeSlotDefinition.Normal, null }, P, selector, 4));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeState(Slots("N"), P, selector, 0));
		}

		[Test]
		public void SlotDefinition_Validation()
		{
			Assert.Throws<ArgumentException>(() => new FridgeSlotDefinition(FridgeLineKind.Normal, "vegetable"));
			Assert.Throws<ArgumentException>(() => new FridgeSlotDefinition(FridgeLineKind.Category, null));
			Assert.Throws<ArgumentException>(() => new FridgeSlotDefinition(FridgeLineKind.Category, " "));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeSlotDefinition((FridgeLineKind)99));
			Assert.AreEqual("vegetable", FridgeSlotDefinition.ForCategory("vegetable").Category);
		}

		[Test]
		public void Constructor_AssignsSlotsToLinesInIndexOrder()
		{
			FridgeState fridge = NewFridge("NVNNPN");

			CollectionAssert.AreEqual(new[] { 0, 2, 3, 5 }, fridge.GetLineSlots(N));
			CollectionAssert.AreEqual(new[] { 1, 4 }, fridge.GetLineSlots(C));
			Assert.AreEqual(6, fridge.SlotCount);
		}

		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void NonFiniteTime_Throws(double now)
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null));

			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Tick(now, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Tap(now, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Take(0, now, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.RestartCountdowns(now, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.GetRemainingSeconds(N, now));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.GetProgress(N, now));
			Assert.AreEqual("egg", fridge.GetContent(0), "驗證失敗不得改變狀態");
		}

		[Test]
		public void NegativeSpeedLevel_Throws()
		{
			FridgeState fridge = NewFridge("NV");

			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Tick(0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Tap(0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Take(0, 0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.RestartCountdowns(0, -1));
		}

		[Test]
		public void SlotIndexOutOfRange_Throws()
		{
			FridgeState fridge = NewFridge("NN");

			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Take(-1, 0, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Take(2, 0, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.GetContent(2));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.GetSlot(-1));
		}

		[Test]
		public void ParamsAndSelector_SetNull_Throw()
		{
			FridgeState fridge = NewFridge("N");

			Assert.Throws<ArgumentNullException>(() => fridge.Params = null);
			Assert.Throws<ArgumentNullException>(() => fridge.Selector = null);
		}

		// ---- 開始倒數、最左上空格 ----

		[Test]
		public void NewFridge_CountdownStartsAtFirstTick()
		{
			FridgeState fridge = NewFridge("NV");

			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.AreEqual(FridgeLineStatus.Counting, fridge.GetLineStatus(N));
			Assert.AreEqual(0d, fridge.GetRemainingSeconds(N, 0));

			fridge.Tick(100, 0);

			foreach (FridgeLineKind line in new[] { N, C })
			{
				FridgeLineSnapshot state = fridge.GetLine(line);
				Assert.IsTrue(state.HasCountdown);
				Assert.AreEqual(100d, state.StartTime);
				Assert.AreEqual(100d + D0, state.TargetTime, Tol);
				Assert.AreEqual(D0, fridge.GetRemainingSeconds(line, 100), Tol);
				Assert.AreEqual(0.5, fridge.GetProgress(line, 100 + D0 / 2), Tol);
			}
		}

		[Test]
		public void BothLinesCountdownAtTheirTopLeftSlot()
		{
			FridgeState fridge = NewFridge("VNNV");

			Assert.AreEqual(1, fridge.GetCountdownSlot(N));
			Assert.AreEqual(0, fridge.GetCountdownSlot(C));
		}

		[Test]
		public void Countdown_SkipsOccupiedSlots()
		{
			FridgeState fridge = NewFridge("NNNN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", "salt", null, "onion"));

			Assert.AreEqual(2, fridge.GetCountdownSlot(N));

			fridge.Tick(0, 0);
			IReadOnlyList<FridgeProduction> produced = fridge.Tick(D0, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 2, "tomato") }, produced);
		}

		[Test]
		public void Tick_ProducesAtTarget_NextCountdownStartsAtPreviousTarget()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(0, 0);

			Assert.AreEqual(0, fridge.Tick(D0 - 0.5, 0).Count);
			IReadOnlyList<FridgeProduction> produced = fridge.Tick(D0 + 0.25, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato") }, produced);
			Assert.AreEqual(1, fridge.GetCountdownSlot(N));
			Assert.AreEqual(D0, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(2 * D0, fridge.GetLine(N).TargetTime, Tol);
			Assert.AreEqual(D0 - 0.25, fridge.GetRemainingSeconds(N, D0 + 0.25), Tol, "超出的 0.25 秒帶到下一格");
		}

		[TestCase(0d)]
		[TestCase(1_700_000_000d)] // Unix 秒量級，確認 double 精度足夠
		public void ManySmallSteps_ProduceExactlyAtTheInterval(double t0)
		{
			const double step = 0.25;
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(t0, 0);
			int steps = (int)Math.Round(D0 / step);

			for (int i = 1; i < steps; i++)
			{
				Assert.AreEqual(0, fridge.Tick(t0 + i * step, 0).Count, $"step {i}: must not produce before the interval");
			}
			Assert.AreEqual(1, fridge.Tick(t0 + steps * step, 0).Count, "must produce exactly at the interval");
		}

		// ---- 倒數跟隨最左上空格 ----

		[Test]
		public void Take_EarlierSlot_MovesCountdownAndKeepsTimes()
		{
			FridgeState fridge = NewFridge("NNNN");
			fridge.Tick(0, 0);
			fridge.Tick(2 * D0, 0); // 填滿 0、1；格 2 從 2·D0 開始倒數
			double now = 2 * D0 + D0 / 2;
			fridge.Tick(now, 0);

			Assert.AreEqual(2, fridge.GetCountdownSlot(N));

			FridgeTakeResult taken = fridge.Take(0, now, 0);

			Assert.AreEqual("tomato", taken.IngredientId);
			Assert.AreEqual(0, taken.Produced.Count);
			Assert.IsNull(fridge.GetContent(0));
			Assert.AreEqual(0, fridge.GetCountdownSlot(N));
			Assert.AreEqual(2 * D0, fridge.GetLine(N).StartTime, Tol, "開始時間不變");
			Assert.AreEqual(3 * D0, fridge.GetLine(N).TargetTime, Tol);
			Assert.AreEqual(D0 / 2, fridge.GetRemainingSeconds(N, now), Tol);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(3 * D0, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato") }, produced);
			Assert.IsNull(fridge.GetContent(2));
			Assert.AreEqual(2, fridge.GetCountdownSlot(N));
		}

		[Test]
		public void Take_LaterSlot_DoesNotMoveCountdown()
		{
			FridgeState fridge = NewFridge("NNNN");
			fridge.Import(Snapshot(Counting(0, D0), Idle(), null, "egg", "salt", "onion"));

			fridge.Take(3, 5, 0);

			Assert.AreEqual(0, fridge.GetCountdownSlot(N));
			Assert.AreEqual(0d, fridge.GetLine(N).StartTime);
			Assert.AreEqual(D0, fridge.GetLine(N).TargetTime, Tol);
		}

		[Test]
		public void Take_EmptySlot_ReturnsNullId_ContentsUnchanged()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null));

			FridgeTakeResult result = fridge.Take(1, 0, 0);

			Assert.IsNull(result.IngredientId);
			Assert.AreEqual(0, result.Produced.Count);
			CollectionAssert.AreEqual(new[] { "egg", null }, Contents(fridge));
		}

		[Test]
		public void TakeResult_Default_HasEmptyProducedList()
		{
			Assert.IsNotNull(default(FridgeTakeResult).Produced);
			Assert.AreEqual(0, default(FridgeTakeResult).Produced.Count);
		}

		[Test]
		public void Take_OnStaleState_SettlesFirst_IdleTimeNotCredited()
		{
			// 格 1 從 0 開始倒數，之後一直沒有 Tick（例：視窗剛取回焦點、輸入早於本幀 Tick）
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null));
			fridge.Tick(0, 0);
			double now = 10 * D0;

			FridgeTakeResult result = fridge.Take(0, now, 0);

			// 結算：格 1 在 D0 產出、產線全滿、之後閒置；取用後從 now 重新開始
			Assert.AreEqual("egg", result.IngredientId);
			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 1, "tomato") }, result.Produced);
			Assert.AreEqual(now, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, now), Tol);
			Assert.AreEqual(0, fridge.Tick(now, 0).Count, "空出的格子不會用閒置時間立刻補上");
		}

		[Test]
		public void Take_OnStaleState_CarryStillAppliesWhenLineDidNotFill()
		{
			FridgeState fridge = NewFridge("NNNN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null, null, null));
			fridge.Tick(0, 0);
			double now = 1.5 * D0;

			FridgeTakeResult result = fridge.Take(0, now, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 1, "tomato") }, result.Produced);
			Assert.AreEqual(0, fridge.GetCountdownSlot(N), "倒數移到被取走的格子");
			Assert.AreEqual(D0, fridge.GetLine(N).StartTime, Tol, "接續上一格的完成時間");
			Assert.AreEqual(D0 / 2, fridge.GetRemainingSeconds(N, now), Tol);
		}

		[Test]
		public void Take_SlotFilledOnlyBySettlement_IsNotTaken()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);

			FridgeTakeResult result = fridge.Take(0, D0, 0);

			Assert.IsNull(result.IngredientId, "玩家還沒看到的食材不應被取走");
			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato") }, result.Produced);
			Assert.AreEqual("tomato", fridge.GetContent(0));
		}

		[Test]
		public void GetLineSlots_IsReadOnly()
		{
			FridgeState fridge = NewFridge("NVN");
			var slots = (IList<int>)fridge.GetLineSlots(N);

			Assert.IsTrue(slots.IsReadOnly);
			Assert.Throws<NotSupportedException>(() => slots[0] = 1);
			CollectionAssert.AreEqual(new[] { 0, 2 }, fridge.GetLineSlots(N));
		}

		// ---- 全滿：停產、閒置不折算 ----

		[Test]
		public void FullLine_StopsAndRestartsFreshWhenSlotFreed_IdleTimeNotCredited()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			fridge.Tick(2 * D0, 0);

			Assert.IsTrue(fridge.IsLineFull(N));
			Assert.IsTrue(fridge.IsFull);
			Assert.AreEqual(FridgeLineStatus.Full, fridge.GetLineStatus(N));
			Assert.AreEqual(-1, fridge.GetCountdownSlot(N));
			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.AreEqual(0d, fridge.GetRemainingSeconds(N, 2 * D0));

			const double later = 1000;
			Assert.AreEqual(0, fridge.Tick(later, 0).Count);

			fridge.Take(1, later, 0);

			Assert.AreEqual(later, fridge.GetLine(N).StartTime, Tol, "從取用當下重新開始");
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, later), Tol, "全滿期間的時間不折算");
			Assert.AreEqual(0, fridge.Tick(later + D0 - 0.25, 0).Count);
			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 1, "tomato") }, fridge.Tick(later + D0, 0));
		}

		[Test]
		public void LargeJump_ProducesSeveral_CappedByEmptySlots()
		{
			FridgeState fridge = NewFridge("NNNVV");
			fridge.Import(Snapshot(Idle(), Idle(), null, "egg", null, null, null));
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(100000, 0);

			Assert.AreEqual(4, produced.Count);
			CollectionAssert.AreEqual(new[] { 0, 2, 3, 4 }, produced.Select(p => p.SlotIndex).ToArray());
			Assert.IsTrue(fridge.IsFull);
			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
		}

		[Test]
		public void LargeJump_CarriesLeftoverIntoNextSlot()
		{
			FridgeState fridge = NewFridge("NNNN");
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(2.5 * D0, 0);

			Assert.AreEqual(2, produced.Count);
			Assert.AreEqual(2, fridge.GetCountdownSlot(N));
			Assert.AreEqual(2 * D0, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(D0 / 2, fridge.GetRemainingSeconds(N, 2.5 * D0), Tol);
		}

		[Test]
		public void LargeJump_ThenFull_LeftoverIsNotKeptForLater()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			fridge.Tick(10 * D0, 0); // 2 個後全滿，剩下 8·D0 不保留

			fridge.Take(0, 10 * D0, 0);

			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, 10 * D0), Tol);
		}

		// ---- 兩條產線 ----

		[Test]
		public void TwoLines_CountDownSimultaneously()
		{
			FridgeState fridge = NewFridge("NV");
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(D0, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato"), new FridgeProduction(C, 1, "tomato") }, produced);
		}

		[Test]
		public void TwoLines_FullLineDoesNotAffectOtherLine()
		{
			FridgeState fridge = NewFridge("NVV");
			fridge.Tick(0, 0);
			fridge.Tick(D0, 0);

			Assert.AreEqual(FridgeLineStatus.Full, fridge.GetLineStatus(N));
			Assert.AreEqual(FridgeLineStatus.Counting, fridge.GetLineStatus(C));

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(2 * D0, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(C, 2, "tomato") }, produced);
			Assert.IsTrue(fridge.IsFull);
		}

		[Test]
		public void TwoLines_TakeInOneLineDoesNotAffectOtherLine()
		{
			FridgeState fridge = NewFridge("NVNV");
			fridge.Import(Snapshot(Counting(0, D0), Counting(5, 5 + D0), "egg", "onion", null, null));

			fridge.Take(1, 10, 0);

			Assert.AreEqual(2, fridge.GetCountdownSlot(N));
			Assert.AreEqual(0d, fridge.GetLine(N).StartTime);
			Assert.AreEqual(1, fridge.GetCountdownSlot(C));
			Assert.AreEqual(5d, fridge.GetLine(C).StartTime);
		}

		[Test]
		public void NoCategorySlots_CategoryLineReportsNoSlots()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(0, 0);

			Assert.AreEqual(FridgeLineStatus.NoSlots, fridge.GetLineStatus(C));
			Assert.AreEqual(-1, fridge.GetCountdownSlot(C));
			Assert.IsFalse(fridge.IsLineFull(C));
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.IsTrue(fridge.Tick(1000, 0).All(p => p.Line == N));
		}

		// ---- 速度等級 / 參數變更 ----

		[Test]
		public void SpeedLevel_DividesDuration()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 2);

			Assert.AreEqual(D2, fridge.GetRemainingSeconds(N, 0), Tol);
			Assert.AreEqual(0, fridge.Tick(D2 - 0.25, 2).Count);
			Assert.AreEqual(1, fridge.Tick(D2, 2).Count);
		}

		[Test]
		public void SpeedChangeMidCountdown_KeepsCompletedFraction()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(0, 0);
			double half = D0 / 2;
			fridge.Tick(half, 0);

			fridge.Tick(half, 2); // 升級：完成一半 → 新時長的一半

			double expectedTarget = half + D2 / 2;
			Assert.AreEqual(D2 / 2, fridge.GetRemainingSeconds(N, half), Tol);
			Assert.AreEqual(expectedTarget, fridge.GetLine(N).TargetTime, Tol);
			Assert.AreEqual(expectedTarget - D2, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(0.5, fridge.GetProgress(N, half), Tol);

			Assert.AreEqual(0, fridge.Tick(expectedTarget - 0.25, 2).Count);
			Assert.AreEqual(1, fridge.Tick(expectedTarget, 2).Count);
			Assert.AreEqual(expectedTarget + D2, fridge.GetLine(N).TargetTime, Tol, "下一格直接用新時長");
		}

		[Test]
		public void SpeedChange_OverdueCountdownCompletesAtOriginalTarget()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(D0 + 1, 2);

			Assert.AreEqual(1, produced.Count);
			Assert.AreEqual(D0, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(D0 + D2, fridge.GetLine(N).TargetTime, Tol);
		}

		[Test]
		public void ParamsSwap_KeepsCompletedFraction()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			double half = D0 / 2;
			fridge.Tick(half, 0);

			fridge.Params = Params(baseSeconds: TestBaseSeconds / 3f);
			double newDuration = Duration(fridge.Params, 0);
			fridge.Tick(half, 0);

			Assert.AreEqual(newDuration / 2, fridge.GetRemainingSeconds(N, half), Tol);
		}

		// ---- Tap ----

		[TestCase(0)]
		[TestCase(2)]
		public void Tap_ReducesEveryCountingLineByTapSeconds_UnscaledBySpeed(int level)
		{
			FridgeState fridge = NewFridge("NV");
			fridge.Tick(0, level);

			IReadOnlyList<FridgeProduction> produced = fridge.Tap(0, level);

			Assert.AreEqual(0, produced.Count);
			double expected = Duration(P, level) - Tap;
			Assert.AreEqual(expected, fridge.GetRemainingSeconds(N, 0), Tol);
			Assert.AreEqual(expected, fridge.GetRemainingSeconds(C, 0), Tol);
			Assert.AreEqual(Tap, fridge.GetLine(N).TimeOffset, Tol);
			Assert.AreEqual(Tap, fridge.GetLine(C).TimeOffset, Tol);
		}

		[Test]
		public void Tap_BeforeFirstTick_StartsCountdownThenReduces()
		{
			FridgeState fridge = NewFridge("N");

			fridge.Tap(0, 0);

			Assert.AreEqual(D0 - Tap, fridge.GetRemainingSeconds(N, 0), Tol);
		}

		[Test]
		public void Tap_UsesTapSecondsParameter()
		{
			FridgeState fridge = NewFridge("N", Params(tap: 2.5f));
			fridge.Tick(0, 0);

			fridge.Tap(0, 0);

			Assert.AreEqual(D0 - 2.5, fridge.GetRemainingSeconds(N, 0), Tol);
		}

		[Test]
		public void Tap_ZeroTapSeconds_AddsNoOffsetButIsCounted()
		{
			FridgeState fridge = NewFridge("N", Params(tap: 0f));
			fridge.Tick(0, 0);

			Assert.AreEqual(0, fridge.Tap(1, 0).Count);
			Assert.AreEqual(0d, fridge.GetLine(N).TimeOffset);
			Assert.AreEqual(1, fridge.TotalTaps);
			Assert.AreEqual(0d, fridge.TotalReducedSeconds);
		}

		[Test]
		public void Tap_OverflowCarriesIntoNextSlot()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(0, 0);
			double now = D0 - 0.5;
			fridge.Tick(now, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tap(now, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato") }, produced);
			Assert.AreEqual(D0, fridge.GetLine(N).StartTime, Tol, "下一格從上一格的 target 接續");
			Assert.AreEqual(D0 - (Tap - 0.5), fridge.GetRemainingSeconds(N, now), Tol, "多出的 0.5 秒帶到下一格");
		}

		[Test]
		public void Tap_WhenRemainingEqualsTapSeconds_Produces()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			fridge.Tick(D0 - Tap, 0);

			Assert.AreEqual(1, fridge.Tap(D0 - Tap, 0).Count);
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, D0 - Tap), Tol);
		}

		[Test]
		public void Tap_LargerThanDuration_ProducesSeveral_CappedByEmptySlots()
		{
			FridgeState fridge = NewFridge("NNNVV", Params(baseSeconds: 1f, tap: 100f));
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tap(0, 0);

			CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, produced.Select(p => p.SlotIndex).ToArray());
			Assert.IsTrue(fridge.IsFull);
		}

		[Test]
		public void TapsWhileFull_DoNotBankTime()
		{
			FridgeState fridge = NewFridge("NV");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null));
			fridge.Tick(0, 0);

			for (int i = 1; i <= 10; i++) fridge.Tap(i, 0);

			Assert.AreEqual(0d, fridge.GetLine(N).TimeOffset, "全滿產線不累積 offset");
			Assert.AreEqual(10 * Tap, fridge.GetLine(C).TimeOffset, Tol, "倒數中的產線照常累積");

			fridge.Take(0, 10, 0);

			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, 10), Tol, "恢復時從完整時長開始，全滿時的輸入沒有變成存量");
		}

		[Test]
		public void TapsWhileNoIngredients_DoNotBankTime()
		{
			FridgeState fridge = NewFridge("NX");
			fridge.Tick(0, 0);

			for (int i = 1; i <= 5; i++) fridge.Tap(i, 0);

			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.AreEqual(0d, fridge.GetLine(C).TimeOffset);
			Assert.AreEqual(5 * Tap, fridge.TotalReducedSeconds, Tol, "只有普通格產線計入");
		}

		[Test]
		public void Tap_SettlesFirst_LineThatFilledSinceLastTickDoesNotBank()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);

			// 上次 Tick 之後時間已過 2 格：Tap 先結算（產出 2 個、全滿），再判斷是否倒數中
			IReadOnlyList<FridgeProduction> produced = fridge.Tap(2 * D0, 0);

			Assert.AreEqual(2, produced.Count);
			Assert.AreEqual(0d, fridge.GetLine(N).TimeOffset);
			Assert.AreEqual(0d, fridge.TotalReducedSeconds);
		}

		// ---- 輸入統計 ----

		[Test]
		public void Stats_CountTapsAndReducedSecondsPerCountingLine()
		{
			FridgeState fridge = NewFridge("NNVV");
			fridge.Tick(0, 0);

			fridge.Tap(1, 0);
			fridge.Tap(2, 0);
			fridge.Tap(3, 0);

			Assert.AreEqual(3, fridge.TotalTaps);
			Assert.AreEqual(3 * 2 * Tap, fridge.TotalReducedSeconds, Tol, "兩條產線各計一次");
		}

		[Test]
		public void Stats_ReducedExcludesOvershootWhenLineFills()
		{
			FridgeState fridge = NewFridge("N");
			fridge.Tick(0, 0);
			double now = D0 - 0.25;
			fridge.Tick(now, 0);

			Assert.AreEqual(1, fridge.Tap(now, 0).Count);
			Assert.AreEqual(0.25, fridge.TotalReducedSeconds, Tol, "只有 0.25 秒換到產出，其餘因全滿而未使用");
		}

		[Test]
		public void Stats_TapsWithNothingCounting_AreCountedWithoutReduction()
		{
			FridgeState fridge = NewFridge("N");
			fridge.Import(Snapshot(Idle(), Idle(), "egg"));

			fridge.Tap(0, 0);
			fridge.Tap(1, 0);

			Assert.AreEqual(2, fridge.TotalTaps);
			Assert.AreEqual(0d, fridge.TotalReducedSeconds);
		}

		[Test]
		public void Stats_TapsInLastSixtySeconds()
		{
			FridgeState fridge = NewFridge("N");
			foreach (double t in new[] { 0d, 10d, 50d, 61d, 70d }) fridge.Tap(t, 0);

			Assert.AreEqual(3, fridge.CountTapsInWindow(70, 60), "(10, 70] → 50, 61, 70");
			Assert.AreEqual(1, fridge.CountTapsInWindow(70, 9), "(61, 70]：起點不含、終點含");
			Assert.AreEqual(0, fridge.CountTapsInWindow(70, 0));
			Assert.AreEqual(3, fridge.CountTapsInWindow(50, 60), "(−10, 50] → 0, 10, 50；晚於 now 的 61、70 不計入");
			Assert.AreEqual(5, fridge.CountTapsInWindow(70, 1000));
			CollectionAssert.AreEqual(new[] { 0d, 10d, 50d, 61d, 70d }, fridge.GetRecentTapTimes());
		}

		[Test]
		public void Stats_RecentTapsAreBoundedByCapacity()
		{
			FridgeState fridge = NewFridge("N", tapCapacity: 3);
			for (int i = 0; i < 5; i++) fridge.Tap(i, 0);

			Assert.AreEqual(5, fridge.TotalTaps);
			CollectionAssert.AreEqual(new[] { 2d, 3d, 4d }, fridge.GetRecentTapTimes());
			Assert.AreEqual(3, fridge.CountTapsInWindow(4, 60), "超過容量時結果被容量截斷");
		}

		// ---- Organize（T16：只整理普通格） ----

		[Test]
		public void Organize_CompactsNormalSlotsOnly_CategorySlotsUntouched()
		{
			// 普通格 0,1,2,4；類別格 3,5
			FridgeState fridge = NewFridge("NNNVNV");
			fridge.Import(Snapshot(Counting(0, D0), Counting(3, 3 + D0), null, "egg", null, null, "salt", "onion"));

			IReadOnlyList<FridgeSlotMove> moves = fridge.Organize();

			CollectionAssert.AreEqual(new[] { "egg", "salt", null, null, null, "onion" }, Contents(fridge));
			CollectionAssert.AreEqual(new[] { new FridgeSlotMove(1, 0, "egg"), new FridgeSlotMove(4, 1, "salt") }, moves);
			Assert.AreEqual(2, fridge.GetCountdownSlot(N));
			Assert.AreEqual(3, fridge.GetCountdownSlot(C));
			Assert.AreEqual(0d, fridge.GetLine(N).StartTime, "整理不影響倒數時間");
			Assert.AreEqual(3d, fridge.GetLine(C).StartTime);
		}

		[Test]
		public void Organize_KeepsRelativeOrder()
		{
			FridgeState fridge = NewFridge("NNNNNN");
			fridge.Import(Snapshot(Idle(), Idle(), null, "a", null, "b", null, "c"));

			fridge.Organize();

			CollectionAssert.AreEqual(new[] { "a", "b", "c", null, null, null }, Contents(fridge));
		}

		[Test]
		public void Organize_AlreadyCompact_ReturnsNoMoves()
		{
			FridgeState fridge = NewFridge("NNV");
			fridge.Import(Snapshot(Idle(), Idle(), "a", null, "b"));

			Assert.AreEqual(0, fridge.Organize().Count);
			CollectionAssert.AreEqual(new[] { "a", null, "b" }, Contents(fridge));
		}

		[Test]
		public void Organize_CategoryOnlyFridge_DoesNothing()
		{
			FridgeState fridge = NewFridge("VVV");
			fridge.Import(Snapshot(Idle(), Idle(), null, "onion", null));

			Assert.AreEqual(0, fridge.Organize().Count);
			CollectionAssert.AreEqual(new[] { null, "onion", null }, Contents(fridge));
		}

		// ---- 類別格 ----

		[Test]
		public void CategorySlot_OnlyProducesIngredientsOfThatCategory()
		{
			var random = new SequenceRandom(0, 1, 2, 3, 1, 3);
			FridgeState fridge = NewFridge("VVVVVV", random: random);
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(6 * D0, 0);

			// vegetable 候選依池順序：tomato, onion, chili, bitter_melon
			CollectionAssert.AreEqual(new[] { "tomato", "onion", "chili", "bitter_melon", "onion", "bitter_melon" },
				produced.Select(p => p.IngredientId).ToArray());
			Assert.IsTrue(random.RequestedRanges.All(r => r == 4));
		}

		[Test]
		public void MixedCategorySlots_UseTheCountdownSlotsCategory()
		{
			FridgeState fridge = NewFridge("VP");
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(2 * D0, 0);

			Assert.AreEqual("tomato", produced[0].IngredientId);
			Assert.AreEqual("egg", produced[1].IngredientId);
		}

		[Test]
		public void CategoryWithoutIngredients_LineStopsWithReason_OtherLineUnaffected()
		{
			FridgeState fridge = NewFridge("NX");
			fridge.Tick(0, 0);

			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.AreEqual(1, fridge.GetCountdownSlot(C), "仍回報目標格，供 UI 顯示原因");
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.AreEqual(0d, fridge.GetRemainingSeconds(C, 0));

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(1000, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "tomato") }, produced);
			Assert.IsNull(fridge.GetContent(1));
		}

		[Test]
		public void CategoryWithoutIngredients_RestartsFreshWhenEarlierProducibleSlotFreed()
		{
			// 類別格產線：格 0 = vegetable（已滿）、格 1 = 無食材的類別 → 停產
			FridgeState fridge = NewFridge("VX");
			fridge.Import(Snapshot(Idle(), Idle(), "tomato", null));
			fridge.Tick(0, 0);

			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.AreEqual(0, fridge.Tick(1000, 0).Count);

			fridge.Take(0, 1000, 0);

			Assert.AreEqual(FridgeLineStatus.Counting, fridge.GetLineStatus(C));
			Assert.AreEqual(0, fridge.GetCountdownSlot(C));
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(C, 1000), Tol, "停產期間不累積");
		}

		[Test]
		public void CategoryWithoutIngredients_LargeJumpStopsAtUnproducibleSlot()
		{
			FridgeState fridge = NewFridge("VX");
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(1.5 * D0, 0);

			CollectionAssert.AreEqual(new[] { new FridgeProduction(C, 0, "tomato") }, produced);
			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
		}

		[Test]
		public void EmptyPool_BothLinesReportNoIngredients()
		{
			FridgeState fridge = NewFridge("NV", pool: new IngredientData[0]);
			fridge.Tick(0, 0);

			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(N));
			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.AreEqual(0, fridge.Tick(1000, 0).Count);
			Assert.AreEqual(0, fridge.Tap(1000, 0).Count);
		}

		// ---- 選擇器 ----

		[Test]
		public void SelectorReturningEmptyId_Throws()
		{
			var fridge = new FridgeState(Slots("N"), P, new EmptyIdSelector(), 4);
			fridge.Tick(0, 0);

			Assert.Throws<InvalidOperationException>(() => fridge.Tick(D0, 0));
		}

		private sealed class EmptyIdSelector : IFridgeIngredientSelector
		{
			public bool CanProduce(FridgeProductionRequest request) => true;
			public string Select(FridgeProductionRequest request) => "";
		}

		[Test]
		public void Selector_ReceivesLineSlotAndCategory()
		{
			var selector = new RecordingSelector();
			var fridge = new FridgeState(Slots("NV"), P, selector, 4);
			fridge.Tick(0, 0);

			fridge.Tick(D0, 0);

			Assert.AreEqual(2, selector.Requests.Count);
			Assert.AreEqual(N, selector.Requests[0].Line);
			Assert.AreEqual(0, selector.Requests[0].SlotIndex);
			Assert.IsNull(selector.Requests[0].Category);
			Assert.AreEqual(C, selector.Requests[1].Line);
			Assert.AreEqual(1, selector.Requests[1].SlotIndex);
			Assert.AreEqual("vegetable", selector.Requests[1].Category);
		}

		private sealed class RecordingSelector : IFridgeIngredientSelector
		{
			public List<FridgeProductionRequest> Requests { get; } = new List<FridgeProductionRequest>();
			public bool CanProduce(FridgeProductionRequest request) => true;
			public string Select(FridgeProductionRequest request)
			{
				Requests.Add(request);
				return "x" + Requests.Count;
			}
		}

		[Test]
		public void Selector_Swap_ResumesStoppedLineFreshAtNextTick()
		{
			FridgeState fridge = NewFridge("N", pool: new IngredientData[0]);
			fridge.Tick(0, 0);

			fridge.Selector = new UniformIngredientSelector(new[] { Ingredient("egg", "protein") }, new SequenceRandom(0));
			fridge.Tick(50, 0);

			Assert.AreEqual(50d, fridge.GetLine(N).StartTime);
			CollectionAssert.AreEqual(new[] { new FridgeProduction(N, 0, "egg") }, fridge.Tick(50 + D0, 0));
		}

		// ---- 匯出 / 匯入 ----

		[Test]
		public void ExportImport_RoundTrip_AndContinuesIdentically()
		{
			FridgeState source = NewFridge("NNVNV", random: new SequenceRandom(3, 2, 1, 0));
			source.Tick(0, 0);
			source.Tick(D0, 0);
			source.Tap(D0 + 1, 0);
			source.Tap(D0 + 2, 0);
			source.Tick(D0 + 5, 1);

			FridgeSnapshot snapshot = source.Export();
			FridgeState restored = NewFridge("NNVNV", random: new SequenceRandom(3, 2, 1, 0));
			restored.Import(snapshot);

			CollectionAssert.AreEqual(Contents(source), Contents(restored));
			foreach (FridgeLineKind line in new[] { N, C })
			{
				FridgeLineSnapshot a = source.GetLine(line), b = restored.GetLine(line);
				Assert.AreEqual(a.HasCountdown, b.HasCountdown);
				Assert.AreEqual(a.StartTime, b.StartTime);
				Assert.AreEqual(a.TargetTime, b.TargetTime);
				Assert.AreEqual(a.TimeOffset, b.TimeOffset);
			}
			Assert.AreEqual(source.TotalTaps, restored.TotalTaps);
			Assert.AreEqual(source.TotalReducedSeconds, restored.TotalReducedSeconds);
			CollectionAssert.AreEqual(source.GetRecentTapTimes(), restored.GetRecentTapTimes());
			Assert.AreEqual(2, restored.TotalTaps);
			Assert.AreEqual(2 * Tap, restored.GetLine(N).TimeOffset, Tol);

			// 之後相同輸入 → 相同產出時間點（亂數序列位置不同，只比較格與產線）
			double end = D0 + 5 + 3 * D0;
			CollectionAssert.AreEqual(
				source.Tick(end, 1).Select(p => (p.Line, p.SlotIndex)).ToArray(),
				restored.Tick(end, 1).Select(p => (p.Line, p.SlotIndex)).ToArray());
		}

		[Test]
		public void Export_IsDetachedFromLaterChanges()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			FridgeSnapshot snapshot = fridge.Export();

			fridge.Tick(D0, 0);
			fridge.Tap(D0, 0);

			Assert.IsNull(snapshot.SlotContents[0]);
			Assert.AreEqual(0d, snapshot.NormalLine.StartTime);
			Assert.AreEqual(0, snapshot.TapStats.TotalTaps);
		}

		[Test]
		public void Import_SlotCountMismatch_Throws_StateUnchanged()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Idle(), Idle(), "egg", null));

			Assert.Throws<ArgumentException>(() => fridge.Import(Snapshot(Idle(), Idle(), "a")));
			Assert.Throws<ArgumentNullException>(() => fridge.Import(null));
			Assert.AreEqual("egg", fridge.GetContent(0));
		}

		[Test]
		public void Import_PastTarget_ProducesOnNextTick_WithCarry()
		{
			// 離線結算：存檔時倒數在 [0, D0]，讀檔時已過 2.5 格
			FridgeState fridge = NewFridge("NNNN");
			fridge.Import(Snapshot(Counting(0, D0), Idle(), null, null, null, null));

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(2.5 * D0, 0);

			CollectionAssert.AreEqual(new[] { 0, 1 }, produced.Select(p => p.SlotIndex).ToArray());
			Assert.AreEqual(2 * D0, fridge.GetLine(N).StartTime, Tol);
			Assert.AreEqual(D0 / 2, fridge.GetRemainingSeconds(N, 2.5 * D0), Tol);
		}

		[Test]
		public void Import_PastTarget_FillsEmptySlotsThenStops()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Counting(0, D0), Idle(), null, "egg"));

			Assert.AreEqual(1, fridge.Tick(100 * D0, 0).Count);
			Assert.IsTrue(fridge.IsFull);
		}

		[Test]
		public void Import_PastTarget_WithOffset_UsesEffectiveTime()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Counting(10, 10 + D0, offset: 5), Idle(), null, null));

			Assert.AreEqual((10 + D0) - (20 + 5), fridge.GetRemainingSeconds(N, 20), Tol, "有效時間 = now 20 + offset 5");
			Assert.AreEqual(0, fridge.Tick(10 + D0 - 5 - 0.25, 0).Count);
			Assert.AreEqual(1, fridge.Tick(10 + D0 - 5, 0).Count);
		}

		[Test]
		public void Import_CountdownOnFullLine_IsCleared()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Counting(0, D0), Idle(), "egg", "salt"));

			Assert.IsFalse(fridge.GetLine(N).HasCountdown);

			fridge.Take(0, 100 * D0, 0);

			Assert.AreEqual(0, fridge.Tick(100 * D0, 0).Count, "不會用快照裡過期的倒數一次產出");
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, 100 * D0), Tol);
		}

		[Test]
		public void Import_CountdownOnNoIngredientsLine_IsCleared_OffsetKept()
		{
			// 類別格產線：格 0 已滿、目標格 1 的類別沒有食材 → 匯入時取消倒數
			FridgeState fridge = NewFridge("VX");
			fridge.Import(Snapshot(Idle(), Counting(0, D0, offset: 2), "tomato", null));

			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.AreEqual(2d, fridge.GetLine(C).TimeOffset);
			Assert.AreEqual(0, fridge.Tick(10 * D0, 0).Count);
		}

		[Test]
		public void Import_CountdownOnLineWithoutSlots_IsCleared()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Idle(), Counting(0, D0, offset: 3), null, null));

			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.AreEqual(FridgeLineStatus.NoSlots, fridge.GetLineStatus(C));
			fridge.Tick(0, 0);
			Assert.IsTrue(fridge.Tick(10 * D0, 0).All(p => p.Line == N));
		}

		[Test]
		public void LineSnapshot_Validation()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(false, 0, 0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(false, 0, 0, double.NaN));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(false, 0, 0, double.PositiveInfinity));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(true, 10, 10, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(true, 10, 5, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(true, double.NaN, 5, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeLineSnapshot(true, 0, double.PositiveInfinity, 0));

			var idle = new FridgeLineSnapshot(false, double.NaN, 123, 4);
			Assert.AreEqual(0d, idle.StartTime, "沒有倒數時開始 / 完成時間一律存 0");
			Assert.AreEqual(0d, idle.TargetTime);
			Assert.AreEqual(4d, idle.TimeOffset);
		}

		[Test]
		public void TapStatsSnapshot_Validation()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeTapStatsSnapshot(-1, 0, new double[0]));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeTapStatsSnapshot(0, -1, new double[0]));
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeTapStatsSnapshot(0, double.NaN, new double[0]));
			Assert.Throws<ArgumentNullException>(() => new FridgeTapStatsSnapshot(0, 0, null));
			Assert.Throws<ArgumentException>(() => new FridgeTapStatsSnapshot(1, 0, new[] { double.NaN }));
			Assert.Throws<ArgumentException>(() => new FridgeTapStatsSnapshot(1, 0, new[] { 1d, 2d }), "最近筆數不得超過總次數");
		}

		[Test]
		public void Snapshot_Validation()
		{
			Assert.Throws<ArgumentException>(() => Snapshot(Idle(), Idle(), "a", " "));
			Assert.Throws<ArgumentNullException>(() => new FridgeSnapshot(null, Idle(), Idle(), FridgeTapStatsSnapshot.Empty));
			Assert.Throws<ArgumentNullException>(() => new FridgeSnapshot(new string[0], null, Idle(), FridgeTapStatsSnapshot.Empty));
			Assert.Throws<ArgumentNullException>(() => new FridgeSnapshot(new string[0], Idle(), null, FridgeTapStatsSnapshot.Empty));
			Assert.Throws<ArgumentNullException>(() => new FridgeSnapshot(new string[0], Idle(), Idle(), null));
		}

		// ---- 確定性 ----

		[Test]
		public void FixedRandomSequence_GivesExactProductions()
		{
			// 普通格候選 9 種（池順序），序列 8, 1, 4 → bitter_melon, egg, lemon
			FridgeState fridge = NewFridge("NNN", random: new SequenceRandom(8, 1, 4));
			fridge.Tick(0, 0);

			IReadOnlyList<FridgeProduction> produced = fridge.Tick(3 * D0, 0);

			CollectionAssert.AreEqual(new[] { "bitter_melon", "egg", "lemon" }, produced.Select(p => p.IngredientId).ToArray());
		}

		[Test]
		public void SameSeedAndInputs_GiveSameResults()
		{
			List<string> RunOnce()
			{
				FridgeState fridge = NewFridge("NNNNVV", random: new SystemRandomSource(12345));
				var log = new List<string>();
				for (int step = 0; step < 200; step++)
				{
					double now = step * 7.3;
					int level = step % 3;
					foreach (FridgeProduction p in fridge.Tick(now, level)) log.Add(p.ToString());
					if (step % 4 == 0) foreach (FridgeProduction p in fridge.Tap(now, level)) log.Add("tap " + p);
					if (step % 9 == 0)
					{
						FridgeTakeResult taken = fridge.Take(step % fridge.SlotCount, now, level);
						foreach (FridgeProduction p in taken.Produced) log.Add("take-settle " + p);
						log.Add("take " + taken.IngredientId);
					}
					if (step % 25 == 0) fridge.Organize();
				}
				log.Add(fridge.TotalReducedSeconds.ToString("R"));
				return log;
			}

			CollectionAssert.AreEqual(RunOnce(), RunOnce());
		}

		// ---- 時間倒退 ----

		[Test]
		public void Rewind_TickAndTapProduceNothing_ProgressZero()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(100, 0);

			Assert.AreEqual(0, fridge.Tick(50, 0).Count);
			Assert.AreEqual(0d, fridge.GetProgress(N, 50));
			Assert.AreEqual(0, fridge.Tap(50, 0).Count);
			Assert.AreEqual(0d, fridge.GetProgress(N, 50), "有效時間 51 仍早於開始時間 100");
			Assert.AreEqual(100d, fridge.GetLine(N).StartTime, "開始時間不因倒退而移動");
		}

		[Test]
		public void Rewind_WithSpeedChange_KeepsStartTime()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(100, 0);

			fridge.Tick(40, 2); // 倒退 + 升級同時發生

			Assert.AreEqual(100d, fridge.GetLine(N).StartTime, "不把開始時間移到倒退後（否則倒退的時間會被折算）");
			Assert.AreEqual(100d + D2, fridge.GetLine(N).TargetTime, Tol);
			Assert.AreEqual(0, fridge.Tick(100 + D2 - 0.25, 2).Count);
			Assert.AreEqual(1, fridge.Tick(100 + D2, 2).Count);
		}

		// ---- 時鐘回調：從當下重新倒數（RestartCountdowns，2026/12/04 定案） ----

		[Test]
		public void RestartCountdowns_MidCountdown_StartsFreshAtNow_EarlierProgressNotCredited()
		{
			FridgeState fridge = NewFridge("NNVV");
			fridge.Tick(T0, 0);
			Assert.AreEqual(0, fridge.Tick(T0 + 0.75 * D0, 0).Count);

			fridge.RestartCountdowns(RolledBack, 0);

			foreach (FridgeLineKind line in new[] { N, C })
			{
				FridgeLineSnapshot state = fridge.GetLine(line);
				Assert.IsTrue(state.HasCountdown);
				Assert.AreEqual(RolledBack, state.StartTime);
				Assert.AreEqual(RolledBack + D0, state.TargetTime, UnixTol);
				Assert.AreEqual(D0, fridge.GetRemainingSeconds(line, RolledBack), UnixTol);
				Assert.AreEqual(0d, fridge.GetProgress(line, RolledBack));
			}
			CollectionAssert.AreEqual(new string[4], Contents(fridge), "不產出");

			Assert.AreEqual(0, fridge.Tick(RolledBack + 0.25 * D0, 0).Count, "倒退前已完成的 75% 不折算到新倒數");
			Assert.AreEqual(0, fridge.Tick(RolledBack + D0 - 0.25, 0).Count);
			CollectionAssert.AreEqual(new[] { (N, 0), (C, 2) },
				fridge.Tick(RolledBack + D0, 0).Select(p => (p.Line, p.SlotIndex)).ToArray());
		}

		[Test]
		public void RestartCountdowns_BeforeFirstTick_StartsAtNow()
		{
			FridgeState fridge = NewFridge("NV");

			fridge.RestartCountdowns(RolledBack, 0);

			Assert.AreEqual(RolledBack, fridge.GetLine(N).StartTime);
			Assert.AreEqual(RolledBack, fridge.GetLine(C).StartTime);
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, RolledBack), UnixTol);
		}

		[Test]
		public void RestartCountdowns_DoesNotSettle_OverdueCountdownIsDiscarded()
		{
			// 不結算經過時間：舊倒數即使已到期也不產出，到期的時間也不帶到新倒數
			FridgeState fridge = NewFridge("NN");
			fridge.Import(Snapshot(Counting(T0, T0 + D0), Idle(), null, null));
			double now = T0 + 3 * D0;

			fridge.RestartCountdowns(now, 0);

			CollectionAssert.AreEqual(new string[2], Contents(fridge));
			Assert.AreEqual(now, fridge.GetLine(N).StartTime);
			Assert.AreEqual(0, fridge.Tick(now, 0).Count, "舊時間軸上已到期的倒數被捨棄");
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, now), UnixTol);
		}

		[Test]
		public void RestartCountdowns_FullLine_StaysWithoutCountdown_RestartsFreshWhenSlotFreed()
		{
			FridgeState fridge = NewFridge("NNV");
			fridge.Import(Snapshot(Idle(), Counting(T0, T0 + D0), "egg", "salt", null));

			fridge.RestartCountdowns(RolledBack, 0);

			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.AreEqual(FridgeLineStatus.Full, fridge.GetLineStatus(N));
			Assert.IsTrue(fridge.GetLine(C).HasCountdown, "另一條產線照常重新倒數");
			Assert.AreEqual(RolledBack, fridge.GetLine(C).StartTime);

			fridge.Take(0, RolledBack + 10, 0);

			Assert.AreEqual(RolledBack + 10, fridge.GetLine(N).StartTime, "空出格子後從當下的有效時間開始");
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, RolledBack + 10), UnixTol);
		}

		[Test]
		public void RestartCountdowns_NoSlotsAndNoIngredients_StayWithoutCountdown_OffsetKept()
		{
			// 普通格產線沒有格子（NoSlots）；類別格產線目標格 1 的類別沒有食材（NoIngredients）
			FridgeState fridge = NewFridge("VX");
			fridge.Import(Snapshot(Idle(offset: 3), Idle(offset: 2), "tomato", null));

			fridge.RestartCountdowns(RolledBack, 0);

			Assert.AreEqual(FridgeLineStatus.NoSlots, fridge.GetLineStatus(N));
			Assert.AreEqual(FridgeLineStatus.NoIngredients, fridge.GetLineStatus(C));
			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.AreEqual(3d, fridge.GetLine(N).TimeOffset);
			Assert.AreEqual(2d, fridge.GetLine(C).TimeOffset);
			Assert.AreEqual(0, fridge.Tick(RolledBack + 10 * D0, 0).Count);
		}

		[Test]
		public void RestartCountdowns_CountingLineThatCanNoLongerProduce_IsCancelled()
		{
			// 倒數中換成無法產出的選擇器（尚未 Tick）：重新判定後不倒數
			FridgeState fridge = NewFridge("NV");
			fridge.Tick(T0, 0);
			fridge.Selector = new UniformIngredientSelector(new IngredientData[0], new SequenceRandom(0));

			fridge.RestartCountdowns(RolledBack, 0);

			Assert.IsFalse(fridge.GetLine(N).HasCountdown);
			Assert.IsFalse(fridge.GetLine(C).HasCountdown);
			Assert.AreEqual(0d, fridge.GetRemainingSeconds(N, RolledBack));
		}

		[Test]
		public void RestartCountdowns_KeepsOffset_StartsAtEffectiveTime()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Import(Snapshot(Counting(T0, T0 + D0, offset: 5), Idle(), null, null, null));

			fridge.RestartCountdowns(RolledBack, 0);

			FridgeLineSnapshot state = fridge.GetLine(N);
			Assert.AreEqual(5d, state.TimeOffset, "offset 不變");
			Assert.AreEqual(RolledBack + 5, state.StartTime, "開始 = now + offset");
			Assert.AreEqual(RolledBack + 5 + D0, state.TargetTime, UnixTol);
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, RolledBack), UnixTol);
			Assert.AreEqual(0, fridge.Tick(RolledBack + D0 - 0.25, 0).Count);
			Assert.AreEqual(1, fridge.Tick(RolledBack + D0, 0).Count);
		}

		[Test]
		public void RestartCountdowns_UsesSpeedLevelDuration()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(T0, 0);

			fridge.RestartCountdowns(RolledBack, 2);

			Assert.AreEqual(RolledBack + D2, fridge.GetLine(N).TargetTime, UnixTol);
			Assert.AreEqual(0, fridge.Tick(RolledBack + D2 - 0.25, 2).Count);
			Assert.AreEqual(1, fridge.Tick(RolledBack + D2, 2).Count);
		}

		[Test]
		public void RestartCountdowns_ThenTapAndCarryContinueNormally()
		{
			FridgeState fridge = NewFridge("NNN");
			fridge.Tick(T0, 0);
			fridge.RestartCountdowns(RolledBack, 0);

			fridge.Tap(RolledBack + 1, 0);
			Assert.AreEqual(D0 - 1 - Tap, fridge.GetRemainingSeconds(N, RolledBack + 1), UnixTol);

			double now = RolledBack + D0 - Tap + 0.25;
			Assert.AreEqual(1, fridge.Tick(now, 0).Count);
			Assert.AreEqual(RolledBack + D0, fridge.GetLine(N).StartTime, UnixTol, "下一格從上一格的完成時間接續");
			Assert.AreEqual(D0 - 0.25, fridge.GetRemainingSeconds(N, now), UnixTol, "超出的 0.25 秒帶到下一格");
		}

		[Test]
		public void RestartCountdowns_DoesNotChangeContentsOffsetsOrTapStats()
		{
			FridgeState fridge = NewFridge("NNNV");
			fridge.Tick(T0, 0);
			fridge.Tick(T0 + D0, 0); // 普通格 0、類別格 3 各產出 1 個（類別格產線因此全滿）
			fridge.Tap(T0 + D0 + 1, 0);
			fridge.Tap(T0 + D0 + 2, 0);
			string[] contents = Contents(fridge);
			long taps = fridge.TotalTaps;
			double reduced = fridge.TotalReducedSeconds;
			double[] recent = fridge.GetRecentTapTimes().ToArray();
			double offsetN = fridge.GetLine(N).TimeOffset;
			double offsetC = fridge.GetLine(C).TimeOffset;

			fridge.RestartCountdowns(RolledBack, 0);

			CollectionAssert.AreEqual(contents, Contents(fridge));
			Assert.AreEqual(taps, fridge.TotalTaps);
			Assert.AreEqual(reduced, fridge.TotalReducedSeconds);
			CollectionAssert.AreEqual(recent, fridge.GetRecentTapTimes());
			Assert.AreEqual(offsetN, fridge.GetLine(N).TimeOffset);
			Assert.AreEqual(offsetC, fridge.GetLine(C).TimeOffset);
			Assert.AreEqual(0, fridge.CountTapsInWindow(RolledBack, 60), "舊時間軸上的輸入晚於 now，不計入時間窗");
		}

		[Test]
		public void RestartCountdowns_InvalidArguments_Throw_StateUnchanged()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(T0, 0);
			FridgeLineSnapshot before = fridge.GetLine(N);

			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.RestartCountdowns(double.NaN, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.RestartCountdowns(double.NegativeInfinity, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => fridge.RestartCountdowns(RolledBack, -1));

			FridgeLineSnapshot after = fridge.GetLine(N);
			Assert.IsTrue(after.HasCountdown);
			Assert.AreEqual(before.StartTime, after.StartTime);
			Assert.AreEqual(before.TargetTime, after.TargetTime);
		}

		[Test]
		public void RestartCountdowns_ExportImport_RoundTrip_ProducesAtNewTarget()
		{
			// Step 9 讀檔後的下一次存檔寫進去的就是重新倒數後的時間軸：快照建構子須接受這組值，匯入後在新 target 照常產出
			FridgeState source = NewFridge("NNNV");
			source.Import(Snapshot(Counting(T0, T0 + D0, offset: 5), Idle(offset: 2), null, null, null, "tomato"));
			source.RestartCountdowns(RolledBack, 0);

			FridgeSnapshot snapshot = source.Export();
			FridgeState restored = NewFridge("NNNV");
			restored.Import(snapshot);

			FridgeLineSnapshot normal = restored.GetLine(N);
			Assert.IsTrue(normal.HasCountdown);
			Assert.AreEqual(RolledBack + 5, normal.StartTime);
			Assert.AreEqual(RolledBack + 5 + D0, normal.TargetTime, UnixTol);
			Assert.AreEqual(5d, normal.TimeOffset);
			FridgeLineSnapshot category = restored.GetLine(C);
			Assert.IsFalse(category.HasCountdown, "全滿的類別格產線匯出為無倒數");
			Assert.AreEqual(2d, category.TimeOffset);
			CollectionAssert.AreEqual(Contents(source), Contents(restored));

			Assert.AreEqual(0, restored.Tick(RolledBack + D0 - 0.25, 0).Count);
			CollectionAssert.AreEqual(new[] { (N, 0) },
				restored.Tick(RolledBack + D0, 0).Select(p => (p.Line, p.SlotIndex)).ToArray(), "有效時間 = now + offset 5 到達新 target");
		}

		// ---- 讀檔流程（Step 9 預計）：Import → 回調偵測 → 判定為回調時重新倒數 → 第一次 Tick ----

		private static IReadOnlyList<FridgeProduction> Load(FridgeState fridge, FridgeSnapshot snapshot, double lastActive, double now,
			out ClockRollbackCheck check)
		{
			fridge.Import(snapshot);
			check = ClockRollbackDetector.Check(lastActive, now, RollbackThreshold);
			if (check.IsRollback) fridge.RestartCountdowns(now, 0);
			return fridge.Tick(now, 0);
		}

		/// <summary>存檔時倒數已完成 75%（倒數 [T0, T0 + D0]），回傳 (快照, 存檔時間)。</summary>
		private static (FridgeSnapshot Snapshot, double SaveTime) SaveMidCountdown()
		{
			FridgeState source = NewFridge("NNNN");
			source.Tick(T0, 0);
			double saveTime = T0 + 0.75 * D0;
			source.Tick(saveTime, 0);
			return (source.Export(), saveTime);
		}

		[Test]
		public void LoadFlow_ClockRolledBack_RestartsFromNow()
		{
			(FridgeSnapshot snapshot, double saveTime) = SaveMidCountdown();
			double now = saveTime - 3600;
			FridgeState fridge = NewFridge("NNNN");

			IReadOnlyList<FridgeProduction> produced = Load(fridge, snapshot, saveTime, now, out ClockRollbackCheck check);

			Assert.IsTrue(check.IsRollback);
			Assert.AreEqual(3600d, check.RewindSeconds, UnixTol);
			Assert.AreEqual(0, produced.Count);
			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, now), UnixTol, "從當下重新倒數，存檔前的 75% 進度捨棄");
			Assert.AreEqual(0, fridge.Tick(now + D0 - 0.25, 0).Count);
			Assert.AreEqual(1, fridge.Tick(now + D0, 0).Count);
		}

		[Test]
		public void LoadFlow_RewindAtThreshold_KeepsWaitingForTimeToCatchUp()
		{
			// 倒退剛好等於門檻：不判定為回調，維持既有行為（開始時間不變，等時間追上）
			(FridgeSnapshot snapshot, double saveTime) = SaveMidCountdown();
			double now = saveTime - RollbackThreshold;
			FridgeState fridge = NewFridge("NNNN");

			IReadOnlyList<FridgeProduction> produced = Load(fridge, snapshot, saveTime, now, out ClockRollbackCheck check);

			Assert.IsFalse(check.IsRollback);
			Assert.AreEqual(RollbackThreshold, check.RewindSeconds, UnixTol);
			Assert.AreEqual(0, produced.Count);
			Assert.AreEqual(T0, fridge.GetLine(N).StartTime, "開始時間不變");
			Assert.AreEqual(T0 + D0 - now, fridge.GetRemainingSeconds(N, now), UnixTol);
			Assert.AreEqual(0, fridge.Tick(T0 + D0 - 0.25, 0).Count);
			Assert.AreEqual(1, fridge.Tick(T0 + D0, 0).Count);
		}

		// ---- 速度變更與輸入同時 ----

		[Test]
		public void Tap_WithSpeedChangeAtSameTime_RescalesThenReduces()
		{
			FridgeState fridge = NewFridge("NN");
			fridge.Tick(0, 0);
			double half = D0 / 2;
			fridge.Tick(half, 0);

			fridge.Tap(half, 2);

			Assert.AreEqual(D2 / 2 - Tap, fridge.GetRemainingSeconds(N, half), Tol);
			Assert.AreEqual(Tap, fridge.GetLine(N).TimeOffset, Tol);
		}

		// ---- 點擊順序（類別說明：建議先 Take 再 Tap） ----

		[Test]
		public void ClickOnFullLine_TakeThenTap_CountsTheClick()
		{
			FridgeState fridge = NewFridge("N");
			fridge.Import(Snapshot(Idle(), Idle(), "egg"));

			fridge.Take(0, 10, 0);
			fridge.Tap(10, 0);

			Assert.AreEqual(D0 - Tap, fridge.GetRemainingSeconds(N, 10), Tol);
		}

		[Test]
		public void ClickOnFullLine_TapThenTake_DoesNotCountTheClick()
		{
			FridgeState fridge = NewFridge("N");
			fridge.Import(Snapshot(Idle(), Idle(), "egg"));

			fridge.Tap(10, 0);
			fridge.Take(0, 10, 0);

			Assert.AreEqual(D0, fridge.GetRemainingSeconds(N, 10), Tol);
		}

		// ---- 捨入：Unix 秒量級 + 非 2 的冪次數值 ----

		[Test]
		public void UnixScale_NonPowerOfTwoValues_CarryOversStayOnSchedule()
		{
			FridgeParams p = Params(bonus: 0.05f, tap: 0.1f);
			const int level = 1;
			double duration = p.EffectiveIntervalSeconds(level);
			double tapSeconds = p.TapSeconds;
			FridgeState fridge = NewFridge(new string('N', 14), p);
			const double t0 = 1_700_000_000.123;
			const double frame = 1d / 60d;
			const int carryOvers = 12;

			fridge.Tick(t0, level);
			double start0 = fridge.GetLine(N).StartTime;
			Assert.AreEqual(t0, start0);

			int produced = 0, taps = 0;
			double previousEffective = t0;
			for (int f = 1; produced < carryOvers; f++)
			{
				Assert.Less(f, 100000, "safety stop");
				double now = t0 + f * frame;

				CheckSchedule(fridge.Tick(now, level), now + taps * tapSeconds, start0, duration, ref produced, ref previousEffective);
				if (f % 7 == 0)
				{
					taps++;
					CheckSchedule(fridge.Tap(now, level), now + taps * tapSeconds, start0, duration, ref produced, ref previousEffective);
				}
			}

			FridgeLineSnapshot line = fridge.GetLine(N);
			Assert.AreEqual(start0 + carryOvers * duration, line.StartTime, 1e-5, "連續接續沒有漂移");
			Assert.AreEqual(duration, line.TargetTime - line.StartTime, 1e-5);
			Assert.AreEqual(taps * tapSeconds, line.TimeOffset, 1e-9);
			Assert.AreEqual(taps * tapSeconds, fridge.TotalReducedSeconds, 1e-9);
		}

		/// <summary>每個產出都必須發生在「有效時間跨過第 k 個完成點」的那一次呼叫（容許 10 微秒捨入）。</summary>
		private static void CheckSchedule(IReadOnlyList<FridgeProduction> list, double effective, double start0, double duration,
			ref int produced, ref double previousEffective)
		{
			foreach (FridgeProduction unused in list)
			{
				produced++;
				double due = start0 + produced * duration;
				Assert.GreaterOrEqual(effective, due - 1e-5, $"item {produced} produced too early");
				Assert.Less(previousEffective, due + 1e-5, $"item {produced} produced too late");
			}
			previousEffective = effective;
		}

		// ---- 值型別相等 ----

		[Test]
		public void FridgeProduction_Equality()
		{
			var a = new FridgeProduction(N, 1, "egg");

			Assert.IsTrue(a.Equals(new FridgeProduction(N, 1, "egg")));
			Assert.IsTrue(a == new FridgeProduction(N, 1, "egg"));
			Assert.AreEqual(a.GetHashCode(), new FridgeProduction(N, 1, "egg").GetHashCode());
			Assert.IsTrue(a != new FridgeProduction(C, 1, "egg"));
			Assert.IsTrue(a != new FridgeProduction(N, 2, "egg"));
			Assert.IsTrue(a != new FridgeProduction(N, 1, "salt"));
			Assert.IsFalse(a.Equals((object)"egg"));
			Assert.IsTrue(default(FridgeProduction) == new FridgeProduction(N, 0, null));
		}

		[Test]
		public void FridgeSlotMove_Equality()
		{
			var a = new FridgeSlotMove(3, 1, "egg");

			Assert.IsTrue(a.Equals(new FridgeSlotMove(3, 1, "egg")));
			Assert.IsTrue(a == new FridgeSlotMove(3, 1, "egg"));
			Assert.AreEqual(a.GetHashCode(), new FridgeSlotMove(3, 1, "egg").GetHashCode());
			Assert.IsTrue(a != new FridgeSlotMove(2, 1, "egg"));
			Assert.IsTrue(a != new FridgeSlotMove(3, 0, "egg"));
			Assert.IsTrue(a != new FridgeSlotMove(3, 1, "salt"));
			Assert.IsFalse(a.Equals((object)null));
		}
	}
}
