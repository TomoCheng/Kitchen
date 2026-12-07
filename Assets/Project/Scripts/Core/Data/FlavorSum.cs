using System;
using System.Collections.Generic;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// 風味加總（技術文件 5.3；企劃書 3.4-A 集料、4.9 資訊揭露）：一組食材 id 的風味向量總和。純函式。
	/// 供鍋內加總條與懸停預覽使用；要加總哪些食材 id（例：鍋內、砧板 / 佇列、懸停的那一份）由呼叫端決定，本函式不定義預覽的組成。
	/// 同一 id 出現 n 次 = 加 n 次。
	/// </summary>
	public static class FlavorSum
	{
		/// <summary>
		/// 回傳 ids 中每一份食材風味的總和；空清單回傳 <see cref="FlavorVector.Zero"/>。
		/// ids 或 defs 為 null 拋 <see cref="ArgumentNullException"/>；id 為 null / 空白、定義資料中找不到、或定義為 null 時拋 <see cref="ArgumentException"/>
		/// （不默默略過：缺定義代表存檔或定義資料有誤，加總條不應顯示錯的數字）。
		/// </summary>
		/// <param name="ids">食材 id（可重複）。</param>
		/// <param name="defs">食材定義（id → 定義）。</param>
		public static FlavorVector Of(IEnumerable<string> ids, IReadOnlyDictionary<string, IngredientData> defs)
		{
			if (ids == null) throw new ArgumentNullException(nameof(ids));
			if (defs == null) throw new ArgumentNullException(nameof(defs));

			FlavorVector sum = FlavorVector.Zero;
			int index = 0;
			foreach (string id in ids)
			{
				if (string.IsNullOrWhiteSpace(id))
				{
					throw new ArgumentException($"ids[{index}] must be a non-empty ingredient id.", nameof(ids));
				}
				if (!defs.TryGetValue(id, out IngredientData data) || data == null)
				{
					throw new ArgumentException($"Unknown ingredient id '{id}' at ids[{index}].", nameof(ids));
				}

				sum += data.Flavor;
				index++;
			}
			return sum;
		}
	}
}
