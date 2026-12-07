using System;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class StationParamsTests
	{
		[Test]
		public void Constructor_StoresValues()
		{
			var p = new StationParams(100f, 10f, 8f);

			Assert.AreEqual(100f, p.WorkRequired);
			Assert.AreEqual(10f, p.PassiveRate);
			Assert.AreEqual(8f, p.TapPower);
		}

		[TestCase(0f)]
		[TestCase(-1f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidWorkRequired_Throws(float work)
		{
			var e = Assert.Throws<ArgumentOutOfRangeException>(() => new StationParams(work, 10f, 8f));
			Assert.AreEqual("workRequired", e.ParamName);
		}

		[TestCase(0f)]
		[TestCase(-1f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidPassiveRate_Throws(float rate)
		{
			var e = Assert.Throws<ArgumentOutOfRangeException>(() => new StationParams(100f, rate, 8f));
			Assert.AreEqual("passiveRate", e.ParamName);
		}

		[TestCase(-0.01f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidTapPower_Throws(float tap)
		{
			var e = Assert.Throws<ArgumentOutOfRangeException>(() => new StationParams(100f, 10f, tap));
			Assert.AreEqual("tapPower", e.ParamName);
		}

		[Test]
		public void Constructor_ZeroTapPower_IsAllowed()
		{
			Assert.DoesNotThrow(() => new StationParams(100f, 10f, 0f));
		}

		[Test]
		public void Constructor_TapPowerLargerThanWork_IsAllowed()
		{
			// 一下就完成（甚至溢出多份）是合法設定，溢出由上層處理
			Assert.DoesNotThrow(() => new StationParams(10f, 1f, 500f));
		}

		[Test]
		public void Constructor_ExtremeFiniteValues_AreAllowed()
		{
			Assert.DoesNotThrow(() => new StationParams(float.Epsilon, float.Epsilon, 0f));
			Assert.DoesNotThrow(() => new StationParams(float.MaxValue, float.MaxValue, float.MaxValue));
		}

		[Test]
		public void PassiveSeconds_IsWorkDividedByRate()
		{
			Assert.AreEqual(10d, new StationParams(100f, 10f, 8f).PassiveSeconds);
			Assert.AreEqual(100d / (double)11.2f, new StationParams(100f, 11.2f, 8f).PassiveSeconds);
		}

		[Test]
		public void PassiveSeconds_ExtremeValues_IsFiniteAndPositive()
		{
			// 以 double 計算：float 的最大值 ÷ 最小正值不會溢位成 Infinity，最小值 ÷ 最大值也不會變成 0
			double slowest = new StationParams(float.MaxValue, float.Epsilon, 0f).PassiveSeconds;
			double fastest = new StationParams(float.Epsilon, float.MaxValue, 0f).PassiveSeconds;

			Assert.IsFalse(double.IsInfinity(slowest));
			Assert.Greater(fastest, 0d);
		}
	}
}
