using System;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class ProductionChainParamsTests
	{
		private static StationParams Board() => new StationParams(100f, 10f, 8f);
		private static StationParams Pot() => new StationParams(100f, 5f, 8f);

		[Test]
		public void Constructor_StoresValues()
		{
			StationParams board = Board();
			StationParams pot = Pot();

			var p = new ProductionChainParams(board, pot, 10);

			Assert.AreSame(board, p.Board);
			Assert.AreSame(pot, p.Pot);
			Assert.AreEqual(10, p.PotCapacity);
		}

		[Test]
		public void Constructor_CapacityOne_IsAllowed()
		{
			Assert.AreEqual(1, new ProductionChainParams(Board(), Pot(), 1).PotCapacity);
		}

		[TestCase(0)]
		[TestCase(-1)]
		[TestCase(int.MinValue)]
		public void Constructor_InvalidCapacity_Throws(int capacity)
		{
			var e = Assert.Throws<ArgumentOutOfRangeException>(() => new ProductionChainParams(Board(), Pot(), capacity));
			Assert.AreEqual("potCapacity", e.ParamName);
		}

		[Test]
		public void Constructor_NullStation_Throws()
		{
			Assert.AreEqual("board", Assert.Throws<ArgumentNullException>(() => new ProductionChainParams(null, Pot(), 10)).ParamName);
			Assert.AreEqual("pot", Assert.Throws<ArgumentNullException>(() => new ProductionChainParams(Board(), null, 10)).ParamName);
		}

		[Test]
		public void Constructor_SameStationParamsForBoth_IsAllowed()
		{
			StationParams shared = Board();

			Assert.DoesNotThrow(() => new ProductionChainParams(shared, shared, 10));
		}
	}
}
