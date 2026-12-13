using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kitchen.UI
{
	/// <summary>
	/// 序列化參考與 prefab 結構檢查（prefab 組裝驗收用）：各 Unit 在 Setup 時逐欄檢查，不符合時記錯。
	/// <list type="bullet">
	/// <item>同一個「Unit 型別 + 欄位（或檢查項目）」只記一次：例如 12 格冰箱的 prefab 缺同一個欄位時只記一筆，不洗版。
	/// 記過的項目在 SubsystemRegistration 清空（關閉 Domain Reload 時，下一次 Play 仍會重新記錄）。</item>
	/// <item>以 Unity 的 == null 判斷，未指定（None）與引用遺失（Missing）都算缺。</item>
	/// <item>只有失敗時才組字串；參考正常時不配置記憶體。</item>
	/// </list>
	/// </summary>
	internal static class UIReferenceCheck
	{
		// Public
		/// <summary>參考已指定時回傳 true；未指定時記「missing reference: &lt;欄位&gt;」（同型別同欄位只記一次）並回傳 false。</summary>
		/// <param name="owner">持有該欄位的元件（log 的 context，點 log 可選取物件）。</param>
		/// <param name="reference">欄位的值。</param>
		/// <param name="fieldName">欄位名稱（請用 nameof）。</param>
		public static bool IsAssigned(Component owner, Object reference, string fieldName)
		{
			if (reference != null) return true;

			LogErrorOnce(owner, fieldName, $"missing reference: {fieldName}");
			return false;
		}

		/// <summary>
		/// <paramref name="target"/> 是否為 <paramref name="owner"/> 的嚴格後代（不是 owner 本身、不是祖先、不是外部物件）。
		/// 用於會被程式 SetActive(false) 或清空的物件：切到 Unit 本身或祖先會讓整個 Unit 停止更新、再也恢復不了。
		/// target 為 null 時回傳 false、不記錄（缺參考由 <see cref="IsAssigned"/> 記）。
		/// </summary>
		/// <param name="reason">為什麼必須是後代（附在錯誤訊息後，英文）。</param>
		public static bool IsStrictDescendant(Component owner, Component target, string fieldName, string reason)
		{
			if (target == null) return false;

			Transform root = owner.transform;
			Transform targetTransform = target.transform;
			if (targetTransform != root && targetTransform.IsChildOf(root)) return true;

			LogErrorOnce(owner, fieldName + "#descendant",
				$"{fieldName} ('{target.name}') must be a child (descendant) of this object — not this object itself, an ancestor, or an outside object. {reason}");
			return false;
		}

		/// <summary>
		/// <paramref name="target"/> 是否不在容器 <paramref name="container"/> 之下（也不是容器本身）。圖示容器在 Setup 時會被清空，
		/// 其他欄位指向的物件放在裡面會被當成雜物。任一方為 null 時視為通過（缺參考另由 <see cref="IsAssigned"/> 記）。
		/// </summary>
		public static bool IsOutsideContainer(Component owner, Component target, string fieldName, Transform container, string containerFieldName)
		{
			if (target == null || container == null) return true;
			if (!target.transform.IsChildOf(container)) return true;

			LogErrorOnce(owner, fieldName + "#inside#" + containerFieldName,
				$"{fieldName} ('{target.name}') must not be inside {containerFieldName} ('{container.name}'): that container only holds generated icons. " +
				$"{containerFieldName} is left untouched and shows no icons until this is fixed.");
			return false;
		}

		/// <summary>
		/// 兩個圖示容器是否彼此獨立（不是同一個物件，也沒有一個在另一個之下）。任一方為 null 時視為通過。
		/// </summary>
		public static bool AreSeparateContainers(Component owner, Transform first, string firstFieldName, Transform second, string secondFieldName)
		{
			if (first == null || second == null) return true;
			if (!first.IsChildOf(second) && !second.IsChildOf(first)) return true;

			LogErrorOnce(owner, firstFieldName + "#overlaps#" + secondFieldName,
				$"{firstFieldName} ('{first.name}') and {secondFieldName} ('{second.name}') must be separate objects, neither inside the other. " +
				"Both are left untouched and show no icons until this is fixed.");
			return false;
		}

		/// <summary>
		/// <paramref name="prefab"/> 是否為 Project 裡的 prefab 資產（不在任何場景中），而不是場景或 View 內的實例。
		/// 拖成實例時，它會跟著 View 一起存在、可能被清空或被複製出錯的狀態。prefab 為 null 時回傳 false、不記錄。
		/// </summary>
		public static bool IsPrefabAsset(Component owner, Component prefab, string fieldName)
		{
			if (prefab == null) return false;
			// prefab 資產的 scene 無效；場景（或執行時 View）裡的物件 scene 有效
			if (!prefab.gameObject.scene.IsValid()) return true;

			LogErrorOnce(owner, fieldName + "#asset",
				$"{fieldName} ('{prefab.name}') must reference the prefab asset in the Project window, not an instance in the scene / view.");
			return false;
		}

		/// <summary>以「Unit 型別 + key」為單位只記一次錯誤。</summary>
		public static void LogErrorOnce(Component owner, string key, string message)
		{
			Type ownerType = owner.GetType();
			if (!LoggedKeys.Add(ownerType.FullName + "." + key)) return;

			Debug.LogError($"[Kitchen.UI] {owner.name} ({ownerType.Name}): {message}", owner);
		}

		// Private
		/// <summary>已記錄過的「型別全名.key」。</summary>
		private static readonly HashSet<string> LoggedKeys = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>每次進入 Play 清空（支援關閉 Domain Reload：靜態欄位不會隨 Play 重置）。</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetLoggedKeys()
		{
			LoggedKeys.Clear();
		}
	}
}
