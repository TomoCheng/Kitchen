using System;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// 生產鏈參數（技術文件 5.2；企劃書 3.2 砧板佇列、3.3 鍋子區）。不可變純資料，數值由設定資料提供。
	/// - <see cref="Board"/>：砧板，一次處理 1 份。
	/// - <see cref="Pot"/>：鍋子，烹調工作量固定，不隨鍋內份數改變。
	/// - <see cref="PotCapacity"/>：統一上限（P7，已定案 2026/12/07）——鍋內（烹調中的那一鍋不算）+ 碟子 + 砧板上 + 佇列中 ≤ PotCapacity。
	/// </summary>
	public sealed class ProductionChainParams
	{
		// Constructor
		/// <param name="board">砧板參數。</param>
		/// <param name="pot">鍋子參數。</param>
		/// <param name="potCapacity">鍋容量 / 統一上限（≥ 1）。</param>
		public ProductionChainParams(StationParams board, StationParams pot, int potCapacity)
		{
			if (potCapacity < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(potCapacity), potCapacity, "Pot capacity must be at least 1.");
			}

			Board = board ?? throw new ArgumentNullException(nameof(board));
			Pot = pot ?? throw new ArgumentNullException(nameof(pot));
			PotCapacity = potCapacity;
		}

		// Properties
		/// <summary>砧板參數。</summary>
		public StationParams Board { get; }
		/// <summary>鍋子參數。</summary>
		public StationParams Pot { get; }
		/// <summary>統一上限（≥ 1）：鍋內（烹調中的那一鍋不算）+ 碟子 + 砧板上 + 佇列中的份數不得超過此值。</summary>
		public int PotCapacity { get; }

		// Public
		public override string ToString() => $"ProductionChainParams(board={Board}, pot={Pot}, capacity={PotCapacity})";
	}
}
