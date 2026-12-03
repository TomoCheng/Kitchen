using System;

namespace Kitchen.Core.Services
{
	/// <summary>以 <see cref="System.Random"/> 實作的 <see cref="IRandomSource"/>。同一 seed 得到同一序列（同一執行環境內；不同 .NET 實作間不保證相同）。</summary>
	public sealed class SystemRandomSource : IRandomSource
	{
		// Constructor
		/// <summary>
		/// 以指定種子建立。刻意不提供無參數建構子（那會在 Core 內隱含讀取時鐘當種子）；
		/// 種子由呼叫端決定（Runtime 可自行取時間或存檔中的值），模擬與重現時傳固定值。
		/// </summary>
		public SystemRandomSource(int seed)
		{
			_random = new Random(seed);
		}

		// Public
		public int Next(int maxExclusive)
		{
			if (maxExclusive <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "Random range must be greater than 0.");
			}

			return _random.Next(maxExclusive);
		}

		// Private
		private readonly Random _random;
	}
}
