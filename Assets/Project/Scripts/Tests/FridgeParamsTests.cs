using System;
using Kitchen.Core.Data;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	public class FridgeParamsTests
	{
		private const float Tolerance = 1e-5f;

		private static FridgeParams Default() => new FridgeParams(10f, 0.05f, 1f);

		// ---- 建構子 ----

		[Test]
		public void Constructor_StoresValues()
		{
			var p = new FridgeParams(8f, 0.1f, 1.5f);

			Assert.AreEqual(8f, p.ProduceIntervalSeconds);
			Assert.AreEqual(0.1f, p.SpeedBonusPerLevel);
			Assert.AreEqual(1.5f, p.TapSeconds);
		}

		[TestCase(-0.01f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidTapSeconds_Throws(float tap)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeParams(10f, 0.05f, tap));
		}

		[Test]
		public void Constructor_ZeroTapSeconds_IsAllowed()
		{
			Assert.DoesNotThrow(() => new FridgeParams(10f, 0.05f, 0f));
		}

		[Test]
		public void Constructor_TapSecondsLargerThanInterval_IsAllowed()
		{
			// Tap 一下就完成產出是合法設定（剩餘時間不會變負，由產線模型處理）
			Assert.DoesNotThrow(() => new FridgeParams(1f, 0f, 5f));
		}

		[TestCase(0f)]
		[TestCase(-1f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidInterval_Throws(float interval)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeParams(interval, 0.05f, 1f));
		}

		[TestCase(-0.01f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		[TestCase(float.NegativeInfinity)]
		public void Constructor_InvalidSpeedBonus_Throws(float bonus)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeParams(10f, bonus, 1f));
		}

		[Test]
		public void Constructor_ZeroSpeedBonus_IsAllowed()
		{
			Assert.DoesNotThrow(() => new FridgeParams(10f, 0f, 1f));
		}

		[Test]
		public void Constructor_SmallestValidInterval_IsAllowedWithZeroBonus()
		{
			Assert.DoesNotThrow(() => new FridgeParams(float.Epsilon, 0f, 1f));
		}

		[Test]
		public void Constructor_HugeFiniteBonus_ThatOverflowsMultiplier_Throws()
		{
			// int.MaxValue × 1e30 溢位成 Infinity → 間隔會變 0
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeParams(10f, 1e30f, 1f));
		}

		[Test]
		public void Constructor_TinyIntervalWithBonus_ThatUnderflowsInterval_Throws()
		{
			// float.Epsilon / (1 + int.MaxValue × 1) 下溢成 0
			Assert.Throws<ArgumentOutOfRangeException>(() => new FridgeParams(float.Epsilon, 1f, 1f));
		}

		// ---- SpeedMultiplier ----

		[Test]
		public void SpeedMultiplier_LevelZero_IsExactlyOne()
		{
			// 新冰箱 = 1.0 倍（不重現舊 Runtime 的 off-by-one 1.05 倍）
			Assert.AreEqual(1f, Default().SpeedMultiplier(0));
		}

		[TestCase(1, 1.05f)]
		[TestCase(4, 1.2f)]
		[TestCase(20, 2f)]
		public void SpeedMultiplier_IsOnePlusLevelTimesBonus(int level, float expected)
		{
			Assert.AreEqual(expected, Default().SpeedMultiplier(level), Tolerance);
		}

		[Test]
		public void SpeedMultiplier_UsesBonusParameter()
		{
			var p = new FridgeParams(10f, 0.25f, 1f);

			Assert.AreEqual(1.5f, p.SpeedMultiplier(2), Tolerance);
		}

		[Test]
		public void SpeedMultiplier_ZeroBonus_IsAlwaysOne()
		{
			var p = new FridgeParams(10f, 0f, 1f);

			Assert.AreEqual(1f, p.SpeedMultiplier(0));
			Assert.AreEqual(1f, p.SpeedMultiplier(100));
		}

		[Test]
		public void SpeedMultiplier_MaxLevel_IsFinite()
		{
			float m = Default().SpeedMultiplier(int.MaxValue);

			Assert.IsFalse(float.IsInfinity(m));
			Assert.Greater(m, 1f);
		}

		[Test]
		public void SpeedMultiplier_NegativeLevel_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Default().SpeedMultiplier(-1));
		}

		// ---- EffectiveIntervalSeconds ----

		[Test]
		public void EffectiveIntervalSeconds_LevelZero_EqualsBaseInterval()
		{
			Assert.AreEqual(10d, Default().EffectiveIntervalSeconds(0));
		}

		[TestCase(1, 10d / 1.05d)]
		[TestCase(20, 5d)]
		public void EffectiveIntervalSeconds_IsIntervalDividedByMultiplier(int level, double expected)
		{
			Assert.AreEqual(expected, Default().EffectiveIntervalSeconds(level), Tolerance);
		}

		[Test]
		public void EffectiveIntervalSeconds_DecreasesAsLevelRises()
		{
			FridgeParams p = Default();

			Assert.Less(p.EffectiveIntervalSeconds(2), p.EffectiveIntervalSeconds(1));
			Assert.Less(p.EffectiveIntervalSeconds(1), p.EffectiveIntervalSeconds(0));
		}

		[Test]
		public void EffectiveIntervalSeconds_ZeroBonus_EqualsBaseInterval()
		{
			var p = new FridgeParams(7.5f, 0f, 1f);

			Assert.AreEqual(7.5d, p.EffectiveIntervalSeconds(30));
		}

		[Test]
		public void EffectiveIntervalSeconds_MaxLevel_IsPositive()
		{
			Assert.Greater(Default().EffectiveIntervalSeconds(int.MaxValue), 0d);
			Assert.Greater((float)Default().EffectiveIntervalSeconds(int.MaxValue), 0f, "轉成 float 顯示也 > 0");
		}

		[Test]
		public void EffectiveIntervalSeconds_UsesDoublePrecision()
		{
			var p = new FridgeParams(30f, 0.05f, 1f);

			Assert.AreEqual(30d / (double)p.SpeedMultiplier(1), p.EffectiveIntervalSeconds(1));
		}

		[Test]
		public void EffectiveIntervalSeconds_NegativeLevel_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Default().EffectiveIntervalSeconds(-1));
		}
	}
}
