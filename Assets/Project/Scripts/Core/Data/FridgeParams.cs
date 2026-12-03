using System;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// 冰箱產線參數（企劃書 3.1「產線模型」、3.2 全局加速；技術文件 4.4 upgrades.fridge_speed）。不可變純資料，數值由設定資料提供。
	/// 產線模型：普通格產線與類別格產線各自「一次只倒數一格」，每條產線產出 1 個食材需 ProduceIntervalSeconds ÷ 速度倍率 秒；
	/// 兩條產線共用同一組參數。每次玩家輸入讓每條正在倒數的產線剩餘時間 −TapSeconds（不受速度倍率縮放）。
	/// 等級 = 付費升級等級（存檔 upgrades 的 fridge_speed，由呼叫端取出傳入），0 起算；新冰箱（0 級）速度恰為 1.0 倍。
	/// 注意：舊 Runtime 程式（IngredientClient：_level 從 1 起算、倍率 1 + _level × 0.05）有 off-by-one，
	/// 讓全新格子就有 1.05 倍；本類別刻意不重現該行為。舊的「每產出 N 個升一級」規則已依技術文件移除。
	/// 建構時保證：任何合法等級（0 ~ int.MaxValue）的倍率皆為有限值、實際間隔（<see cref="EffectiveIntervalSeconds"/>）皆 &gt; 0。
	/// </summary>
	public sealed class FridgeParams
	{
		// Constructor
		public FridgeParams(float produceIntervalSeconds, float speedBonusPerLevel, float tapSeconds)
		{
			if (!(produceIntervalSeconds > 0f) || float.IsInfinity(produceIntervalSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(produceIntervalSeconds), produceIntervalSeconds,
					"Fridge produce interval must be a finite number greater than 0.");
			}
			if (!(speedBonusPerLevel >= 0f) || float.IsInfinity(speedBonusPerLevel))
			{
				throw new ArgumentOutOfRangeException(nameof(speedBonusPerLevel), speedBonusPerLevel,
					"Fridge speed bonus per level must be a finite number greater than or equal to 0.");
			}
			if (!(tapSeconds >= 0f) || float.IsInfinity(tapSeconds))
			{
				throw new ArgumentOutOfRangeException(nameof(tapSeconds), tapSeconds,
					"Fridge tap seconds must be a finite number greater than or equal to 0.");
			}

			// 倍率隨等級單調遞增，故以最高等級檢查即涵蓋所有等級：倍率不得溢位成 Infinity，間隔不得下溢成 0。
			// ECMA-335 允許 float 中間值以較高精度計算，故以 (float) 強制捨入到 float，確保檢查與實際使用的值一致。
			float maxMultiplier = Multiplier(int.MaxValue, speedBonusPerLevel);
			if (float.IsInfinity(maxMultiplier))
			{
				throw new ArgumentOutOfRangeException(nameof(speedBonusPerLevel), speedBonusPerLevel,
					FormattableString.Invariant(
						$"Fridge speed bonus per level is too large: the speed multiplier at level {int.MaxValue} overflows."));
			}
			// 保守檢查：以 float 計算最高等級的間隔也必須 > 0（double 版不會下溢，此檢查同時保證 UI 以 float 顯示時不會變成 0）
			if (!(Interval(produceIntervalSeconds, maxMultiplier) > 0f))
			{
				// 下溢可能來自過小的間隔或過大的加速，兩者皆有責任，故不指定單一參數
				throw new ArgumentOutOfRangeException(null,
					FormattableString.Invariant(
						$"Fridge parameters are out of range: with interval {produceIntervalSeconds}s and bonus {speedBonusPerLevel}/level, the effective interval at level {int.MaxValue} underflows to 0."));
			}

			ProduceIntervalSeconds = produceIntervalSeconds;
			SpeedBonusPerLevel = speedBonusPerLevel;
			TapSeconds = tapSeconds;
		}

		// Properties
		/// <summary>每條產線產出 1 個食材的基礎秒數（&gt; 0）＝ 0 級時的實際倒數時間（起測值由設定資料提供）。名稱沿用舊版，語意已改為「每條產線」。</summary>
		public float ProduceIntervalSeconds { get; }
		/// <summary>每升級一級的加速比例（≥ 0，例：0.05 = 每級 +5%）。</summary>
		public float SpeedBonusPerLevel { get; }
		/// <summary>每次玩家輸入讓每條正在倒數的產線剩餘時間減少的秒數（≥ 0，實際秒數，不受速度倍率縮放；起測值由設定資料提供）。超過當前格剩餘時間的部分會帶到下一格（T3）。</summary>
		public float TapSeconds { get; }

		// Public
		/// <summary>升級等級 → 速度倍率（= 1 + upgradeLevel × SpeedBonusPerLevel；0 級 = 1.0）。負值拋 <see cref="ArgumentOutOfRangeException"/>。</summary>
		public float SpeedMultiplier(int upgradeLevel)
		{
			if (upgradeLevel < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(upgradeLevel), upgradeLevel, "Fridge upgrade level must not be negative.");
			}

			return Multiplier(upgradeLevel, SpeedBonusPerLevel);
		}

		/// <summary>
		/// 升級等級 → 每條產線產出 1 個的實際秒數（= ProduceIntervalSeconds / SpeedMultiplier(upgradeLevel)，以 double 計算），恆 &gt; 0。
		/// 這是產出時長的唯一來源：FridgeState 的倒數與 UI 顯示都應使用本方法，兩者才會一致。
		/// </summary>
		public double EffectiveIntervalSeconds(int upgradeLevel)
		{
			return (double)ProduceIntervalSeconds / SpeedMultiplier(upgradeLevel);
		}

		public override string ToString() =>
			FormattableString.Invariant($"FridgeParams(interval={ProduceIntervalSeconds}s, bonus={SpeedBonusPerLevel}/lv, tap={TapSeconds}s)");

		// Private
		// 明確轉型強制捨入到 float（避免 Mono 以較高精度保留中間值）
		private static float Multiplier(int level, float bonus) => (float)(1f + (float)(level * bonus));
		private static float Interval(float baseInterval, float multiplier) => (float)(baseInterval / multiplier);
	}
}
