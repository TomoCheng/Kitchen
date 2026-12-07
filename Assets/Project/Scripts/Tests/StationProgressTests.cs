using System;
using Kitchen.Core.Chain;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class StationProgressTests
	{
		private const double Tol = 1e-9;

		// 測試夾具值：100 工作量、每秒 10、敲擊 30 → 不敲擊 10 秒一份
		private static StationParams P(float work = 100f, float rate = 10f, float tap = 30f) => new StationParams(work, rate, tap);

		private static StationProgress Working(double start = 0d, double initialWork = 0d, StationParams p = null)
		{
			var station = new StationProgress(p ?? P());
			station.Start(start, initialWork);
			return station;
		}

		// ---- 建構 / 閒置 ----

		[Test]
		public void Constructor_NullParams_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new StationProgress(null));
		}

		[Test]
		public void New_IsIdle()
		{
			var station = new StationProgress(P());

			Assert.IsFalse(station.IsWorking);
			Assert.AreEqual(0d, station.GetProgress(5d));
			Assert.AreEqual(0d, station.GetRatio(5d));
			Assert.AreEqual(0d, station.GetSecondsToComplete(5d));
			Assert.AreEqual(double.PositiveInfinity, station.CompletionTime);
			Assert.IsFalse(station.IsDue(1e12));
			Assert.IsFalse(station.TryComplete(1e12, out _));
		}

		// ---- 被動推進 ----

		[Test]
		public void Passive_ProgressIsRateTimesElapsed()
		{
			StationProgress station = Working(start: 2d);

			Assert.AreEqual(0d, station.GetProgress(2d), Tol);
			Assert.AreEqual(35d, station.GetProgress(5.5d), Tol);
			Assert.AreEqual(0.35d, station.GetRatio(5.5d), Tol);
			Assert.AreEqual(6.5d, station.GetSecondsToComplete(5.5d), Tol);
			Assert.AreEqual(12d, station.CompletionTime, Tol);
		}

		[Test]
		public void Passive_ExactlyAtCompletionTime_IsDue()
		{
			StationProgress station = Working(start: 0d);

			Assert.IsFalse(station.IsDue(9.999d));
			Assert.IsTrue(station.IsDue(10d));
			Assert.IsTrue(station.TryComplete(10d, out StationCompletion c));
			Assert.AreEqual(new StationCompletion(10d, 0d), c);
			Assert.IsFalse(station.IsWorking);
		}

		[Test]
		public void Passive_AtUnixScaleTimes_ExactCompletionIsDue()
		{
			const double t0 = 1_700_000_000.123d;
			StationProgress station = Working(start: t0, p: P(rate: 11.2f));
			double done = t0 + station.Params.PassiveSeconds;

			Assert.IsTrue(station.IsDue(done));
			Assert.IsFalse(station.IsDue(done - 1e-3));
		}

		[Test]
		public void Passive_CompletionReportsCompletionTime_NotNow()
		{
			StationProgress station = Working(start: 0d);

			Assert.IsTrue(station.TryComplete(17d, out StationCompletion c));

			Assert.AreEqual(10d, c.Time, Tol, "完成時刻 = 進度剛好到達的時刻");
			Assert.AreEqual(0d, c.OverflowWork, "被動完成在完成時刻沒有超出的工作量");
		}

		[Test]
		public void Passive_CarryOverflow_NextStartsFromCompletionTime()
		{
			StationProgress station = Working(start: 0d);
			station.TryComplete(17d, out StationCompletion c);

			station.Start(c.Time, c.OverflowWork);

			Assert.AreEqual(70d, station.GetProgress(17d), Tol, "多出的 7 秒帶到下一份");
		}

		[Test]
		public void Progress_ClampsToWorkRequired_WhenDueButNotCompleted()
		{
			StationProgress station = Working(start: 0d);

			Assert.AreEqual(100d, station.GetProgress(50d));
			Assert.AreEqual(1d, station.GetRatio(50d));
			Assert.AreEqual(0d, station.GetSecondsToComplete(50d));
		}

		[Test]
		public void NotDue_TryCompleteReturnsFalseAndKeepsWorking()
		{
			StationProgress station = Working(start: 0d);

			Assert.IsFalse(station.TryComplete(5d, out StationCompletion c));
			Assert.AreEqual(default(StationCompletion), c);
			Assert.IsTrue(station.IsWorking);
			Assert.AreEqual(50d, station.GetProgress(5d), Tol);
		}

		// ---- 敲擊 ----

		[Test]
		public void Tap_Idle_HasNoEffectAndIsNotStored()
		{
			var station = new StationProgress(P());

			Assert.IsFalse(station.Tap(1d));
			Assert.IsFalse(station.Tap(2d));
			station.Start(3d);

			Assert.AreEqual(0d, station.GetProgress(3d), "閒置時的敲擊不預存（R5）");
		}

		[Test]
		public void Tap_Working_AddsTapPower()
		{
			StationProgress station = Working(start: 0d);

			Assert.IsTrue(station.Tap(2d));

			Assert.AreEqual(50d, station.GetProgress(2d), Tol);
			Assert.AreEqual(2d, station.AnchorTime);
			Assert.AreEqual(7d, station.CompletionTime, Tol, "剩 50 → 5 秒");
		}

		[Test]
		public void Tap_ZeroPower_IsAcceptedWithoutProgress()
		{
			StationProgress station = Working(start: 0d, p: P(tap: 0f));

			Assert.IsTrue(station.Tap(2d));
			Assert.AreEqual(20d, station.GetProgress(2d), Tol);
		}

		[Test]
		public void Tap_Overflow_CompletesAtTapTimeWithOverflow()
		{
			StationProgress station = Working(start: 0d);
			station.Tap(9d); // 90 + 30 = 120

			Assert.IsTrue(station.IsDue(9d));
			Assert.IsTrue(station.TryComplete(9d, out StationCompletion c));
			Assert.AreEqual(9d, c.Time, Tol);
			Assert.AreEqual(20d, c.OverflowWork, Tol);

			station.Start(c.Time, c.OverflowWork);
			Assert.AreEqual(20d, station.GetProgress(9d), Tol, "敲擊溢出帶到下一份");
		}

		[Test]
		public void Tap_TapsAloneReachExactlyWorkRequired_Completes()
		{
			// 0.1f 以 double 加總 3 次略小於 0.3f：在容差內視為剛好完成
			StationProgress station = Working(start: 0d, p: P(work: 0.3f, rate: 1e-6f, tap: 0.1f));
			station.Tap(0d);
			station.Tap(0d);
			Assert.IsFalse(station.IsDue(0d));
			station.Tap(0d);

			Assert.IsTrue(station.IsDue(0d));
			Assert.IsTrue(station.TryComplete(0d, out StationCompletion c));
			Assert.AreEqual(0d, c.OverflowWork);
		}

		[Test]
		public void Overflow_LargeEnoughForSeveralPortions_CompletesRepeatedly()
		{
			StationProgress station = Working(start: 0d, p: P(tap: 250f));
			station.Tap(0d);

			int completed = 0;
			double carried = 0d;
			while (station.TryComplete(0d, out StationCompletion c))
			{
				completed++;
				carried = c.OverflowWork;
				if (carried > 0d) station.Start(c.Time, carried);
			}

			Assert.AreEqual(2, completed, "250 = 兩份 + 50");
			Assert.IsTrue(station.IsWorking);
			Assert.AreEqual(50d, station.GetProgress(0d), Tol);
		}

		[Test]
		public void ManyZeroPowerTaps_DoNotDriftFromPassiveOnly()
		{
			// 敲擊會移動錨點；大量移動錨點不應累積誤差（與不敲擊的結果一致）
			StationProgress tapped = Working(start: 0d, p: P(work: 1e6f, rate: 7.3f, tap: 0f));
			StationProgress plain = Working(start: 0d, p: P(work: 1e6f, rate: 7.3f, tap: 0f));
			for (int i = 1; i <= 10000; i++) tapped.Tap(i / 60d);

			double end = 10000 / 60d;
			Assert.AreEqual(plain.GetProgress(end), tapped.GetProgress(end), 1e-7);
			Assert.AreEqual(plain.CompletionTime, tapped.CompletionTime, 1e-7);
		}

		// ---- Start ----

		[Test]
		public void Start_WhileWorking_Throws()
		{
			StationProgress station = Working(start: 0d);

			Assert.Throws<InvalidOperationException>(() => station.Start(1d));
			Assert.AreEqual(0d, station.AnchorTime, "狀態不變");
		}

		[TestCase(-0.01d)]
		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		public void Start_InvalidInitialWork_Throws(double initialWork)
		{
			var station = new StationProgress(P());

			Assert.Throws<ArgumentOutOfRangeException>(() => station.Start(0d, initialWork));
			Assert.IsFalse(station.IsWorking);
		}

		[Test]
		public void Start_InitialWorkAtLeastRequired_IsDueImmediately()
		{
			StationProgress station = Working(start: 4d, initialWork: 100d);

			Assert.AreEqual(4d, station.CompletionTime);
			Assert.IsTrue(station.TryComplete(4d, out StationCompletion c));
			Assert.AreEqual(new StationCompletion(4d, 0d), c);
		}

		// ---- Reset ----

		[Test]
		public void Reset_DiscardsProgress_AndAllowsStartAgain()
		{
			StationProgress station = Working(start: 0d, initialWork: 40d);
			StationParams p = station.Params;

			station.Reset();

			Assert.IsFalse(station.IsWorking);
			Assert.AreEqual(0d, station.GetProgress(5d));
			Assert.AreEqual(double.PositiveInfinity, station.CompletionTime);
			Assert.AreSame(p, station.Params, "參數不變");
			station.Start(100d, 25d);
			Assert.AreEqual(25d, station.GetProgress(100d), Tol);
		}

		[Test]
		public void Reset_Idle_IsNoOp()
		{
			var station = new StationProgress(P());

			station.Reset();

			Assert.IsFalse(station.IsWorking);
		}

		// ---- 時間倒退 ----

		[Test]
		public void TimeBackwards_NoNegativeProgress()
		{
			StationProgress station = Working(start: 10d, initialWork: 20d);

			Assert.AreEqual(20d, station.GetProgress(5d), "早於錨點：停在錨點工作量");
			Assert.AreEqual(18d, station.CompletionTime, Tol);
			Assert.AreEqual(13d, station.GetSecondsToComplete(5d), Tol, "含等時間追上錨點的 5 秒（5 + 剩 80 ÷ 10）");
		}

		[Test]
		public void TimeBackwards_TapDoesNotMoveAnchorBack()
		{
			StationProgress station = Working(start: 10d);
			station.Tap(5d);

			Assert.AreEqual(10d, station.AnchorTime, "錨點不往回移");
			Assert.AreEqual(30d, station.GetProgress(5d), Tol);
			Assert.AreEqual(80d, station.GetProgress(15d), Tol, "倒退掉的時間不折算為進度：30 + 5 秒 × 10");
		}

		// ---- 參數 ----

		[Test]
		public void SetParams_RateChange_KeepsWorkAndUsesNewRateAfter()
		{
			StationProgress station = Working(start: 0d);

			station.SetParams(P(rate: 20f), 4d); // 40 完成

			Assert.AreEqual(40d, station.GetProgress(4d), Tol);
			Assert.AreEqual(80d, station.GetProgress(6d), Tol);
			Assert.AreEqual(7d, station.CompletionTime, Tol);
		}

		[Test]
		public void SetParams_WorkRequiredChange_KeepsRatio()
		{
			StationProgress station = Working(start: 0d);

			station.SetParams(P(work: 50f), 4d); // 40% → 20 / 50

			Assert.AreEqual(0.4d, station.GetRatio(4d), Tol);
			Assert.AreEqual(20d, station.GetProgress(4d), Tol);
			Assert.IsFalse(station.IsDue(4d), "換參數本身不會讓這一份瞬間完成");
		}

		[Test]
		public void SetParams_Idle_ReplacesParams()
		{
			var station = new StationProgress(P());
			StationParams faster = P(rate: 50f);

			station.SetParams(faster, 3d);
			station.Start(3d);

			Assert.AreSame(faster, station.Params);
			Assert.AreEqual(5d, station.CompletionTime, Tol);
		}

		[Test]
		public void SetParams_TimeBackwards_DoesNotMoveAnchorBack()
		{
			StationProgress station = Working(start: 10d);

			station.SetParams(P(rate: 20f), 5d);

			Assert.AreEqual(10d, station.AnchorTime);
			Assert.AreEqual(15d, station.CompletionTime, Tol);
		}

		[Test]
		public void SetParams_Null_Throws()
		{
			StationProgress station = Working(start: 0d);

			Assert.Throws<ArgumentNullException>(() => station.SetParams(null, 1d));
		}

		// ---- 時間參數驗證 ----

		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void NonFiniteTime_Throws(double now)
		{
			StationProgress station = Working(start: 0d);
			var idle = new StationProgress(P());

			Assert.Throws<ArgumentOutOfRangeException>(() => station.GetProgress(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.GetRatio(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.GetSecondsToComplete(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.IsDue(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.Tap(now));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.TryComplete(now, out _));
			Assert.Throws<ArgumentOutOfRangeException>(() => station.SetParams(P(), now));
			Assert.Throws<ArgumentOutOfRangeException>(() => idle.Start(now));
			Assert.IsTrue(station.IsWorking, "驗證失敗不得改變狀態");
			Assert.AreEqual(0d, station.AnchorWork);
			Assert.IsFalse(idle.IsWorking);
		}
	}
}
