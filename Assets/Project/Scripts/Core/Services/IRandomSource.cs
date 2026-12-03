namespace Kitchen.Core.Services
{
	/// <summary>
	/// 亂數來源（技術文件 5.10：規則函式的亂數由外部注入）。Core 不得使用 UnityEngine.Random；
	/// 執行期用 <see cref="SystemRandomSource"/>，測試可注入固定序列以得到確定性結果。
	/// </summary>
	public interface IRandomSource
	{
		/// <summary>回傳 [0, maxExclusive) 的整數。maxExclusive 必須 &gt; 0。</summary>
		int Next(int maxExclusive);
	}
}
