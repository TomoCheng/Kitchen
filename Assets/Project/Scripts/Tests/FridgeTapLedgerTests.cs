using System;
using Kitchen.Core.Fridge;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class FridgeTapLedgerTests
	{
		[TestCase(0)]
		[TestCase(-1)]
		public void Constructor_NonPositiveCapacity_Throws(int capacity)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeTapLedger(capacity));
		}

		[Test]
		public void NewLedger_IsEmpty()
		{
			var ledger = new FridgeTapLedger(4);

			Assert.AreEqual(4, ledger.RecentCapacity);
			Assert.AreEqual(0, ledger.TotalTaps);
			Assert.AreEqual(0d, ledger.TotalReducedSeconds);
			Assert.AreEqual(0, ledger.RecentCount);
			CollectionAssert.IsEmpty(ledger.GetRecentTapTimes());
			Assert.AreEqual(0, ledger.CountTapsInWindow(0, 60));
		}

		[Test]
		public void Record_AccumulatesTotals()
		{
			var ledger = new FridgeTapLedger(4);

			ledger.Record(1, 2);
			ledger.Record(2, 0.5);
			ledger.Record(3, 0);

			Assert.AreEqual(3, ledger.TotalTaps);
			Assert.AreEqual(2.5, ledger.TotalReducedSeconds, 1e-12);
			CollectionAssert.AreEqual(new[] { 1d, 2d, 3d }, ledger.GetRecentTapTimes());
		}

		[Test]
		public void Record_InvalidArguments_Throw()
		{
			var ledger = new FridgeTapLedger(4);

			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Record(double.NaN, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Record(double.PositiveInfinity, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Record(0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Record(0, double.NaN));
			Assert.AreEqual(0, ledger.TotalTaps, "驗證失敗不得記錄");
		}

		[Test]
		public void Ring_DropsOldestBeyondCapacity_KeepsOrder()
		{
			var ledger = new FridgeTapLedger(3);
			for (int i = 1; i <= 7; i++) ledger.Record(i, 0);

			Assert.AreEqual(7, ledger.TotalTaps);
			Assert.AreEqual(3, ledger.RecentCount);
			CollectionAssert.AreEqual(new[] { 5d, 6d, 7d }, ledger.GetRecentTapTimes());
		}

		[Test]
		public void CountTapsInWindow_StartExclusiveEndInclusive_FutureExcluded()
		{
			var ledger = new FridgeTapLedger(10);
			foreach (double t in new[] { 0d, 10d, 50d, 61d, 70d }) ledger.Record(t, 0);

			Assert.AreEqual(3, ledger.CountTapsInWindow(70, 60));
			Assert.AreEqual(2, ledger.CountTapsInWindow(70, 20), "(50, 70] → 61, 70");
			Assert.AreEqual(3, ledger.CountTapsInWindow(50, 60), "61、70 晚於 now");
			Assert.AreEqual(0, ledger.CountTapsInWindow(70, 0));
		}

		[Test]
		public void CountTapsInWindow_InvalidArguments_Throw()
		{
			var ledger = new FridgeTapLedger(2);

			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.CountTapsInWindow(double.NaN, 60));
			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.CountTapsInWindow(0, -1));
			Assert.Throws<ArgumentOutOfRangeException>(() => ledger.CountTapsInWindow(0, double.PositiveInfinity));
		}

		[Test]
		public void ExportImport_RoundTrip()
		{
			var source = new FridgeTapLedger(3);
			for (int i = 1; i <= 5; i++) source.Record(i * 1.5, 0.25);

			FridgeTapStatsSnapshot snapshot = source.Export();
			var restored = new FridgeTapLedger(3);
			restored.Import(snapshot);

			Assert.AreEqual(5, restored.TotalTaps);
			Assert.AreEqual(source.TotalReducedSeconds, restored.TotalReducedSeconds);
			CollectionAssert.AreEqual(source.GetRecentTapTimes(), restored.GetRecentTapTimes());

			restored.Record(100, 0);
			CollectionAssert.AreEqual(new[] { 6d, 7.5d, 100d }, restored.GetRecentTapTimes(), "匯入後環形緩衝照常運作");
		}

		[Test]
		public void Import_MoreThanCapacity_KeepsNewest()
		{
			var ledger = new FridgeTapLedger(2);

			ledger.Import(new FridgeTapStatsSnapshot(10, 3, new[] { 1d, 2d, 3d }));

			Assert.AreEqual(10, ledger.TotalTaps);
			CollectionAssert.AreEqual(new[] { 2d, 3d }, ledger.GetRecentTapTimes());
		}

		[Test]
		public void Import_ReplacesPreviousState()
		{
			var ledger = new FridgeTapLedger(4);
			ledger.Record(1, 1);
			ledger.Record(2, 1);

			ledger.Import(FridgeTapStatsSnapshot.Empty);

			Assert.AreEqual(0, ledger.TotalTaps);
			Assert.AreEqual(0d, ledger.TotalReducedSeconds);
			CollectionAssert.IsEmpty(ledger.GetRecentTapTimes());
			Assert.Throws<ArgumentNullException>(() => ledger.Import(null));
		}
	}
}
