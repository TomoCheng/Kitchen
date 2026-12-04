using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kitchen.Core.Data
{
	/// <summary>
	/// PrepAreaChanged 事件 payload（技術文件 3.2 v1.0，新）：碟子上目前的食材 id 清單。
	/// 不可變純資料（建構時防禦性複製）；清單可為空（碟子清空），但不可為 null。
	/// 訂閱者：備料區 UI、訂單取料檢查、SaveManager。
	/// </summary>
	public sealed class PrepAreaChangedPayload
	{
		// Constructor
		public PrepAreaChangedPayload(IEnumerable<string> plateContents)
		{
			if (plateContents == null)
			{
				throw new ArgumentNullException(nameof(plateContents), "Plate contents must not be null (use an empty list for an empty plate).");
			}

			// 防禦性複製，避免外部持有的集合被修改後影響本物件
			var list = new List<string>(plateContents);
			for (int i = 0; i < list.Count; i++)
			{
				if (string.IsNullOrWhiteSpace(list[i]))
				{
					throw new ArgumentException($"Plate contents[{i}] must not be null or empty.", nameof(plateContents));
				}
			}

			PlateContents = new ReadOnlyCollection<string>(list);
		}

		// Properties
		/// <summary>碟子上的食材 id 清單；同一 id 出現 n 次 = n 份。</summary>
		public IReadOnlyList<string> PlateContents { get; }

		// Public
		public override string ToString() => $"PrepAreaChanged({PlateContents.Count} items)";
	}
}
