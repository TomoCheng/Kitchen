using System;
using Kitchen.Core.Services;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class ClockRollbackDetectorTests
	{
		// 回調門檻：測試夾具值（實際門檻由 Runtime 從 GameConfig 傳入）
		private const double Threshold = 60d;
		// 上次記錄的時間（Unix 秒量級）
		private const double Last = 1_700_000_000d;
		private const double Tol = 1e-6;

		// ---- 判定 ----

		[Test]
		public void Forward_IsNotRollback()
		{
			Assert.AreEqual(ClockRollbackCheck.None, ClockRollbackDetector.Check(Last, Last + 3600, Threshold));
		}

		[Test]
		public void SameTime_IsNotRollback()
		{
			Assert.AreEqual(ClockRollbackCheck.None, ClockRollbackDetector.Check(Last, Last, Threshold));
		}

		[TestCase(0d)]
		[TestCase(-1d)]
		[TestCase(-1_700_000_000d)]
		public void NoRecord_IsNotDetected(double lastRecorded)
		{
			// 0 或以下 = 沒有紀錄（新存檔）：不論 now 為何都不偵測
			Assert.AreEqual(ClockRollbackCheck.None, ClockRollbackDetector.Check(lastRecorded, Last, Threshold));
			Assert.AreEqual(ClockRollbackCheck.None, ClockRollbackDetector.Check(lastRecorded, -1e12, Threshold));
		}

		[Test]
		public void RewindExactlyAtThreshold_IsNotRollback_ReportsSeconds()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last, Last - Threshold, Threshold);

			Assert.IsFalse(check.IsRollback, "門檻為嚴格大於：剛好等於不算回調");
			Assert.AreEqual(Threshold, check.RewindSeconds);
		}

		[Test]
		public void RewindJustOverThreshold_IsRollback()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last, Last - Threshold - 0.001, Threshold);

			Assert.IsTrue(check.IsRollback);
			Assert.AreEqual(Threshold + 0.001, check.RewindSeconds, Tol);
		}

		[Test]
		public void SmallRewind_BelowThreshold_ReportsSecondsWithoutFlag()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last, Last - 30, Threshold);

			Assert.IsFalse(check.IsRollback);
			Assert.AreEqual(30d, check.RewindSeconds);
		}

		[Test]
		public void LargeRewind_IsRollback_ReportsSeconds()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last, Last - 86400, Threshold);

			Assert.AreEqual(new ClockRollbackCheck(true, 86400d), check);
		}

		[Test]
		public void RewindBelowZeroTime_IsStillDetected()
		{
			// now 本身 ≤ 0 不代表「沒有紀錄」（只看上次記錄的時間）
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last, -5, Threshold);

			Assert.IsTrue(check.IsRollback);
			Assert.AreEqual(Last + 5, check.RewindSeconds);
		}

		[Test]
		public void FractionalUnixTimes()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(Last + 0.5, Last - 59.75, Threshold);

			Assert.IsTrue(check.IsRollback);
			Assert.AreEqual(60.25, check.RewindSeconds, Tol);
		}

		[Test]
		public void ThresholdComesFromCaller()
		{
			const double rewind = 100d;

			Assert.IsTrue(ClockRollbackDetector.Check(Last, Last - rewind, 60).IsRollback);
			Assert.IsFalse(ClockRollbackDetector.Check(Last, Last - rewind, rewind).IsRollback);
			Assert.IsFalse(ClockRollbackDetector.Check(Last, Last - rewind, 120).IsRollback);
		}

		[Test]
		public void AcceptsLongLastActive()
		{
			// SaveData.LastActive 為 long（Unix 秒），可直接傳入
			long lastActive = 1_700_000_000L;

			Assert.IsTrue(ClockRollbackDetector.Check(lastActive, lastActive - 3600d, Threshold).IsRollback);
		}

		[Test]
		public void HugeRewind_OverflowIsClampedToMaxValue()
		{
			ClockRollbackCheck check = ClockRollbackDetector.Check(double.MaxValue, -double.MaxValue, Threshold);

			Assert.IsTrue(check.IsRollback);
			Assert.AreEqual(double.MaxValue, check.RewindSeconds);
		}

		[Test]
		public void SameInputs_SameResult()
		{
			Assert.AreEqual(ClockRollbackDetector.Check(Last, Last - 90.5, Threshold), ClockRollbackDetector.Check(Last, Last - 90.5, Threshold));
		}

		// ---- 參數驗證 ----

		[TestCase(0d)]
		[TestCase(-1d)]
		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void InvalidThreshold_Throws(double threshold)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => ClockRollbackDetector.Check(Last, Last - 100, threshold));
			Assert.Throws<ArgumentOutOfRangeException>(() => ClockRollbackDetector.Check(0, Last, threshold), "沒有紀錄時也要檢查門檻");
		}

		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		[TestCase(double.NegativeInfinity)]
		public void NonFiniteTimes_Throw(double time)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => ClockRollbackDetector.Check(time, Last, Threshold));
			Assert.Throws<ArgumentOutOfRangeException>(() => ClockRollbackDetector.Check(Last, time, Threshold));
			Assert.Throws<ArgumentOutOfRangeException>(() => ClockRollbackDetector.Check(0, time, Threshold), "沒有紀錄時也要檢查 now");
		}

		// ---- 結果值 ----

		[Test]
		public void Result_Validation()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new ClockRollbackCheck(false, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ClockRollbackCheck(false, double.NaN));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ClockRollbackCheck(false, double.PositiveInfinity));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ClockRollbackCheck(true, 0), "判定為回調時倒退秒數必須 > 0");

			Assert.AreEqual(5d, new ClockRollbackCheck(false, 5).RewindSeconds, "未達門檻的倒退可記錄秒數");
		}

		[Test]
		public void Result_None_IsDefault()
		{
			Assert.IsTrue(ClockRollbackCheck.None == default(ClockRollbackCheck));
			Assert.IsFalse(ClockRollbackCheck.None.IsRollback);
			Assert.AreEqual(0d, ClockRollbackCheck.None.RewindSeconds);
		}

		[Test]
		public void Result_Equality()
		{
			var a = new ClockRollbackCheck(true, 120);

			Assert.IsTrue(a.Equals(new ClockRollbackCheck(true, 120)));
			Assert.IsTrue(a == new ClockRollbackCheck(true, 120));
			Assert.AreEqual(a.GetHashCode(), new ClockRollbackCheck(true, 120).GetHashCode());
			Assert.IsTrue(a != new ClockRollbackCheck(false, 120));
			Assert.IsTrue(a != new ClockRollbackCheck(true, 121));
			Assert.IsFalse(a.Equals((object)120d));
			Assert.AreEqual("ClockRollbackCheck(rollback, rewind=120s)", a.ToString());
		}
	}
}
