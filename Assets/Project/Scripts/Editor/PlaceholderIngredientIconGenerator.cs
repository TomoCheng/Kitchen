using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kitchen.Core.Data;
using Kitchen.Core.Definitions;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Kitchen.EditorTools
{
	/// <summary>
	/// 食材佔位圖示產生器（技術文件 4.1 D2、6.2；交接計畫 §6.5，使用者 2026/12/06 決定）。
	/// 選單一鍵：讀 ingredients.json，替每個 <c>sprite</c> address 產生 16×16 佔位 PNG 並註冊 Addressables。
	/// <list type="bullet">
	/// <item>解析：與 Runtime 相同，交給 Core 的 <see cref="DefinitionParser.ParseIngredients"/>，不另寫一份格式定義。</item>
	/// <item>已有同 address 的 Addressables entry（任何群組）：整筆略過，不產圖、不改 entry；同 address 有多筆 entry 時另記警告。</item>
	/// <item>佔位檔路徑已有檔案：不覆蓋圖檔，只補註冊。匯入類型不是 Sprite 時警告且不註冊，修正匯入設定後重跑即可註冊。</item>
	/// <item>新產生的圖檔套用匯入設定失敗：刪除該檔、不註冊，重跑會重新產生。</item>
	/// <item>輸出到食材圖示資料夾 <c>Icon/</c>（每種食材一張圖，佔位圖與正式美術共用）。
	/// 換正式美術：直接覆寫同路徑同名的 <c>Icon/&lt;address&gt;.png</c>（GUID、entry、匯入設定保留）；
	/// 放到別處並註冊同一 address 會造成重複 address。</item>
	/// <item>可重複執行（idempotent）：已有 entry 的 address 一律略過，只處理尚未註冊成功的 address。</item>
	/// </list>
	/// PNG 的 .meta 與 Addressables 群組資產由 Unity 產生；本工具只透過 TextureImporter 與 Addressables Editor API 修改。
	/// 存檔只針對本次動到的 Addressables 資產（<c>AssetDatabase.SaveAssetIfDirty</c>），不連帶存下使用者其他未存的資產。
	/// </summary>
	internal static class PlaceholderIngredientIconGenerator
	{
		// Private
		private const string MenuPath = "Tools/Kitchen/Generate Placeholder Ingredient Icons";
		private const string LogPrefix = "[PlaceholderIcons]";
		private const string IngredientsJsonPath = "Assets/Project/Data/ingredients.json";
		/// <summary>食材圖示資料夾（佔位圖與正式美術同處，正式美術直接覆寫同名檔）。</summary>
		private const string OutputFolder = "Assets/Project/Art/Sprites/Ingredients/Icon";
		/// <summary>食材圖示專用群組；不存在時以預設群組的 schema 為範本建立。</summary>
		private const string GroupName = "Ingredient_Icon";
		private const int IconSize = 16;
		/// <summary>
		/// 比照既有舊圖 S_Ingredient_Fish / Meat / Shrimp（原 S_FridgeSlot_*）的 PPU（目前全專案 100）。
		/// 技術文件 6.5 的 PPU 16 排在 M1 Step 11 全專案一併切換，屆時同步修改此值。
		/// </summary>
		private const float PixelsPerUnit = 100f;

		/// <summary>1px 外框色（近黑藏青），讓白底格子上也看得出圖示範圍。</summary>
		private static readonly Color32 BorderColor = new Color32(0x18, 0x14, 0x25, 0xFF);
		private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);

		/// <summary>
		/// 填色色盤：彼此易分辨的中高彩度色，不含近白 / 近黑（與外框區隔）。
		/// 顏色以食材 id 的穩定雜湊選格，同一份 json 內撞色時往後找空格，色盤用完前保證不重複。
		/// </summary>
		private static readonly Color32[] Palette =
		{
			new Color32(0xE4, 0x3B, 0x44, 0xFF), // 紅
			new Color32(0xF7, 0x76, 0x22, 0xFF), // 橙
			new Color32(0xFE, 0xE7, 0x61, 0xFF), // 黃
			new Color32(0x63, 0xC7, 0x4D, 0xFF), // 綠
			new Color32(0x2C, 0xE8, 0xF5, 0xFF), // 青
			new Color32(0x00, 0x99, 0xDB, 0xFF), // 藍
			new Color32(0xB5, 0x50, 0x88, 0xFF), // 紫
			new Color32(0xF6, 0x75, 0x7A, 0xFF), // 粉
			new Color32(0xE8, 0xB7, 0x96, 0xFF), // 膚
			new Color32(0x73, 0x3E, 0x39, 0xFF), // 棕
			new Color32(0x3E, 0x89, 0x48, 0xFF), // 深綠
			new Color32(0x8B, 0x9B, 0xB4, 0xFF), // 灰藍
		};

		[MenuItem(MenuPath)]
		private static void Generate()
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				Debug.LogError($"{LogPrefix} Addressables settings not found. Open Window > Asset Management > Addressables > Groups first.");
				return;
			}

			IReadOnlyList<IngredientData> ingredients = LoadIngredients();
			if (ingredients == null) return;

			List<IconRequest> requests = BuildRequests(ingredients);
			Dictionary<string, List<AddressableAssetEntry>> entriesByAddress = CollectEntriesByAddress(settings);

			var report = new Report();
			var pending = new List<PendingEntry>(requests.Count);
			// 本次動到的 Addressables 資產（群組、schema、settings）。只存這些，不用 SaveAssets 連帶存下使用者其他未存資產
			var touchedAssets = new HashSet<UnityEngine.Object>();
			bool folderReady = false;

			try
			{
				for (int i = 0; i < requests.Count; i++)
				{
					IconRequest request = requests[i];
					try
					{
						ProcessRequest(settings, request, entriesByAddress, pending, report, ref folderReady);
					}
					catch (Exception ex)
					{
						report.Errors++;
						report.Add(request.Address, $"ERROR {ex.GetType().Name}: {ex.Message}");
						Debug.LogError($"{LogPrefix} '{request.Address}' (ingredient '{request.IngredientId}') failed: {ex.Message}");
						Debug.LogException(ex);
					}
				}

				RegisterEntries(settings, pending, report, touchedAssets);
			}
			catch (Exception ex)
			{
				report.Errors++;
				report.Add("(aborted)", $"ERROR {ex.GetType().Name}: {ex.Message}; entries registered so far are still saved");
				Debug.LogError($"{LogPrefix} Aborted: {ex.Message}");
				Debug.LogException(ex);
			}
			finally
			{
				// 中途例外時，已建立的群組 / entry 仍要存檔，摘要也一定要輸出
				try
				{
					SaveTouchedAssets(touchedAssets);
				}
				finally
				{
					LogSummary(ingredients.Count, requests.Count, report);
				}
			}
		}

		[MenuItem(MenuPath, true)]
		private static bool CanGenerate()
		{
			return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
		}

		/// <summary>讀 ingredients.json 並以 Core 的解析器解析；失敗時記錄錯誤並回傳 null。</summary>
		private static IReadOnlyList<IngredientData> LoadIngredients()
		{
			var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(IngredientsJsonPath);
			if (textAsset == null)
			{
				Debug.LogError($"{LogPrefix} Ingredient definitions not found at '{IngredientsJsonPath}'.");
				return null;
			}

			try
			{
				return DefinitionParser.ParseIngredients(textAsset.text);
			}
			catch (DefinitionException ex)
			{
				Debug.LogError($"{LogPrefix} Failed to parse '{IngredientsJsonPath}': {ex.Message}");
				return null;
			}
		}

		/// <summary>
		/// 每個不重複的 sprite address 一筆（多個食材共用同一 address 時由第一個食材決定顏色）。
		/// 顏色：id 的 FNV-1a 雜湊 mod 色盤長度；已被本 json 前面的食材占用時線性往後找，色盤用完後允許重複。
		/// </summary>
		private static List<IconRequest> BuildRequests(IReadOnlyList<IngredientData> ingredients)
		{
			var requests = new List<IconRequest>(ingredients.Count);
			var seenAddresses = new HashSet<string>(StringComparer.Ordinal);
			var usedSlots = new bool[Palette.Length];
			int usedCount = 0;

			for (int i = 0; i < ingredients.Count; i++)
			{
				IngredientData data = ingredients[i];
				if (!seenAddresses.Add(data.Sprite)) continue;

				int slot = (int)(StableHash(data.Id) % (uint)Palette.Length);
				if (usedCount < Palette.Length)
				{
					while (usedSlots[slot])
					{
						slot = (slot + 1) % Palette.Length;
					}
					usedSlots[slot] = true;
					usedCount++;
				}

				requests.Add(new IconRequest(data.Sprite, data.Id, Palette[slot]));
			}

			return requests;
		}

		/// <summary>專案中所有 Addressables entry，以 address 為 key；同 address 多筆時全部保留，由呼叫端警告重複。</summary>
		private static Dictionary<string, List<AddressableAssetEntry>> CollectEntriesByAddress(AddressableAssetSettings settings)
		{
			var map = new Dictionary<string, List<AddressableAssetEntry>>(StringComparer.Ordinal);
			foreach (AddressableAssetGroup group in settings.groups)
			{
				if (group == null) continue;
				foreach (AddressableAssetEntry entry in group.entries)
				{
					if (entry == null || string.IsNullOrEmpty(entry.address)) continue;
					if (!map.TryGetValue(entry.address, out List<AddressableAssetEntry> entries))
					{
						entries = new List<AddressableAssetEntry>(1);
						map.Add(entry.address, entries);
					}
					entries.Add(entry);
				}
			}
			return map;
		}

		private static void ProcessRequest(
			AddressableAssetSettings settings,
			IconRequest request,
			Dictionary<string, List<AddressableAssetEntry>> entriesByAddress,
			List<PendingEntry> pending,
			Report report,
			ref bool folderReady)
		{
			string address = request.Address;

			// 1. address 已註冊（任何群組、任何檔案）：不動；同 address 多筆時仍略過，但警告重複
			if (entriesByAddress.TryGetValue(address, out List<AddressableAssetEntry> existingEntries))
			{
				report.SkippedExistingEntry++;
				if (existingEntries.Count > 1)
				{
					Warn(report, address,
						$"skipped (duplicate address: used by {existingEntries.Count} entries, keep only one): {DescribeEntries(existingEntries)}");
				}
				else
				{
					report.Add(address, $"skipped (entry already exists: {DescribeEntry(existingEntries[0])})");
				}
				return;
			}

			// address 直接當檔名使用，不合法時不處理
			if (!IsValidFileName(address))
			{
				Warn(report, address, $"skipped (address is not a valid file name; ingredient '{request.IngredientId}')");
				return;
			}

			string assetPath = $"{OutputFolder}/{address}.png";
			string fullPath = ToFullPath(assetPath);

			// 2. 圖檔：已存在則不覆蓋；不存在則產生並設定匯入
			if (File.Exists(fullPath))
			{
				report.SkippedExistingFile++;
				if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(assetPath)))
				{
					AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
				}

				// 不是 Sprite 時不註冊：註冊後重跑會因 entry 已存在而略過、不再檢查，LoadAsset<Sprite> 會一直失敗
				var existingImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
				if (existingImporter == null || existingImporter.textureType != TextureImporterType.Sprite)
				{
					Warn(report, address,
						$"not registered (existing file '{assetPath}' is not imported as a Sprite; file not overwritten). " +
						"Set Texture Type = Sprite (2D and UI) and run this tool again, or delete the file and run again to regenerate it.");
					return;
				}
				report.Add(address, "file exists (not overwritten)");
			}
			else if (Directory.Exists(fullPath))
			{
				// File.Exists 對資料夾回傳 false：同路徑是資料夾時不寫檔、不註冊（避免失敗清理時刪到整個資料夾）
				Warn(report, address,
					$"not registered ('{assetPath}' is a folder, not a file; nothing written). Rename or remove the folder, then run this tool again.");
				return;
			}
			else
			{
				if (!folderReady)
				{
					EnsureFolder(OutputFolder);
					folderReady = true;
				}

				try
				{
					File.WriteAllBytes(fullPath, CreatePlaceholderPng(request.Color));
					AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
					ApplyImportSettings(assetPath);
				}
				catch (Exception)
				{
					// 例外往外丟 → 不會走到下方 pending.Add，此檔不註冊。
					// 同時刪掉本次寫出的檔案（進此分支前此路徑既非檔案也非資料夾，此時若有檔案即為本次寫出；
					// 寫檔前就失敗則沒有檔案，RemoveGeneratedFile 不做任何事）：
					// 否則重跑會走「已有檔案」分支、不再套匯入設定，只能手動修正
					RemoveGeneratedFile(report, address, assetPath, fullPath);
					throw;
				}

				report.Generated++;
				report.Add(address, $"generated '{assetPath}' (ingredient '{request.IngredientId}', color #{ToHex(request.Color)})");
			}

			// 3. 檢查此檔是否已以其他 address 註冊（不動既有 entry）
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			if (string.IsNullOrEmpty(guid))
			{
				report.Errors++;
				report.Add(address, $"ERROR no GUID for '{assetPath}' after import; not registered");
				Debug.LogError($"{LogPrefix} No GUID for '{assetPath}' after import; '{address}' was not registered.");
				return;
			}

			AddressableAssetEntry entryByGuid = settings.FindAssetEntry(guid);
			if (entryByGuid != null)
			{
				Warn(report, address, $"not registered ('{assetPath}' is already registered with address '{entryByGuid.address}'; left unchanged)");
				return;
			}

			pending.Add(new PendingEntry(address, guid));
		}

		/// <summary>TextureImporter 設定比照舊圖 S_Ingredient_Fish / Meat / Shrimp（原 S_FridgeSlot_*）：Sprite (Single)、Point、無壓縮、無 mipmap、Clamp、Full Rect。</summary>
		private static void ApplyImportSettings(string assetPath)
		{
			var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
			if (importer == null)
			{
				throw new InvalidOperationException($"TextureImporter not found for '{assetPath}'.");
			}

			importer.textureType = TextureImporterType.Sprite;
			importer.spriteImportMode = SpriteImportMode.Single;
			importer.spritePixelsPerUnit = PixelsPerUnit;
			importer.filterMode = FilterMode.Point;
			importer.wrapMode = TextureWrapMode.Clamp;
			importer.mipmapEnabled = false;
			importer.sRGBTexture = true;
			importer.alphaSource = TextureImporterAlphaSource.FromInput;
			importer.alphaIsTransparency = true;
			importer.isReadable = false;
			importer.npotScale = TextureImporterNPOTScale.None;
			importer.textureCompression = TextureImporterCompression.Uncompressed;

			// Mesh Type / Extrude / Pivot 只在 TextureImporterSettings 上
			var textureSettings = new TextureImporterSettings();
			importer.ReadTextureSettings(textureSettings);
			textureSettings.spriteMeshType = SpriteMeshType.FullRect;
			textureSettings.spriteExtrude = 1;
			textureSettings.spriteAlignment = (int)SpriteAlignment.Center;
			textureSettings.spritePivot = new Vector2(0.5f, 0.5f);
			importer.SetTextureSettings(textureSettings);

			importer.SaveAndReimport();
		}

		/// <summary>
		/// 把待註冊的 entry 一次加入 <see cref="GroupName"/> 群組（必要時建立群組）。
		/// 動到的資產一取得就加入 <paramref name="touchedAssets"/>，中途例外時呼叫端仍能存檔。
		/// </summary>
		private static void RegisterEntries(
			AddressableAssetSettings settings,
			List<PendingEntry> pending,
			Report report,
			HashSet<UnityEngine.Object> touchedAssets)
		{
			if (pending.Count == 0) return;

			AddressableAssetGroup group = GetOrCreateGroup(settings, touchedAssets);
			// entry 序列化在群組資產內：既有群組也要存
			touchedAssets.Add(group);
			var added = new List<AddressableAssetEntry>(pending.Count);

			for (int i = 0; i < pending.Count; i++)
			{
				PendingEntry item = pending[i];
				AddressableAssetEntry entry = settings.CreateOrMoveEntry(item.Guid, group, false, false);
				if (entry == null)
				{
					report.Errors++;
					report.Add(item.Address, "ERROR CreateOrMoveEntry returned null; not registered");
					Debug.LogError($"{LogPrefix} Failed to create Addressables entry for '{item.Address}' (GUID {item.Guid}).");
					continue;
				}

				entry.address = item.Address;
				added.Add(entry);
				report.Registered++;
				report.Add(item.Address, $"registered in group '{group.Name}'");
			}

			if (added.Count > 0)
			{
				settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, added, true);
			}
		}

		/// <summary>
		/// 找 <see cref="GroupName"/> 群組；不存在時建立，schema 複製自預設群組（與現有群組相同的打包 / 載入路徑設定）。
		/// 新建的群組、其 schema 與 settings 加入 <paramref name="touchedAssets"/>。
		/// </summary>
		private static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings, HashSet<UnityEngine.Object> touchedAssets)
		{
			AddressableAssetGroup group = settings.FindGroup(GroupName);
			if (group != null) return group;

			// DefaultGroup 找不到可用的預設群組時，會自行建立 "Default Local Group" 並回傳，不會回傳 null，故不另寫 null 分支。
			// 若預設群組是此處觸發建立的，也算本工具造成的變更，一併存檔。
			int groupCountBefore = settings.groups.Count;
			AddressableAssetGroup template = settings.DefaultGroup;
			if (settings.groups.Count != groupCountBefore)
			{
				AddGroupAssets(template, touchedAssets);
				touchedAssets.Add(settings);
			}

			// 先加入 settings：CreateGroup 中途丟例外時，已寫入 settings 的群組清單變更仍會存檔
			touchedAssets.Add(settings);
			group = settings.CreateGroup(GroupName, false, false, true, template.Schemas);
			AddGroupAssets(group, touchedAssets);
			Debug.Log($"{LogPrefix} Created Addressables group '{GroupName}' (schemas copied from '{template.Name}').");
			return group;
		}

		/// <summary>群組資產與其各 schema 資產（schema 是獨立的 .asset 檔）。</summary>
		private static void AddGroupAssets(AddressableAssetGroup group, HashSet<UnityEngine.Object> touchedAssets)
		{
			if (group == null) return;

			touchedAssets.Add(group);
			List<AddressableAssetGroupSchema> schemas = group.Schemas;
			for (int i = 0; i < schemas.Count; i++)
			{
				if (schemas[i] != null) touchedAssets.Add(schemas[i]);
			}
		}

		/// <summary>只存本工具動到的資產；沒有未存變更的資產，SaveAssetIfDirty 不會寫檔。</summary>
		private static void SaveTouchedAssets(HashSet<UnityEngine.Object> touchedAssets)
		{
			foreach (UnityEngine.Object asset in touchedAssets)
			{
				if (asset != null) AssetDatabase.SaveAssetIfDirty(asset);
			}
		}

		/// <summary>
		/// 刪除本次剛產生、但匯入設定失敗的佔位圖（連同 .meta）。刪除失敗只記警告，不蓋掉原本的例外。
		/// 檔案不存在（寫檔前就失敗）時不做任何事、不記錄。
		/// </summary>
		private static void RemoveGeneratedFile(Report report, string address, string assetPath, string fullPath)
		{
			if (!File.Exists(fullPath)) return;

			try
			{
				if (!AssetDatabase.DeleteAsset(assetPath) && File.Exists(fullPath))
				{
					File.Delete(fullPath);
				}
				report.Add(address, $"removed generated '{assetPath}' (import settings failed); it will be regenerated on the next run");
			}
			catch (Exception ex)
			{
				Warn(report, address,
					$"could not remove generated '{assetPath}' after import settings failed ({ex.Message}). Delete it manually, then run this tool again.");
			}
		}

		private static string DescribeEntry(AddressableAssetEntry entry)
		{
			string groupName = entry.parentGroup != null ? entry.parentGroup.Name : "?";
			return $"'{entry.AssetPath}' in group '{groupName}'";
		}

		private static string DescribeEntries(List<AddressableAssetEntry> entries)
		{
			var sb = new StringBuilder();
			for (int i = 0; i < entries.Count; i++)
			{
				if (i > 0) sb.Append(", ");
				sb.Append(DescribeEntry(entries[i]));
			}
			return sb.ToString();
		}

		/// <summary>16×16：1px 深色外框、四角透明、內部填色。</summary>
		private static byte[] CreatePlaceholderPng(Color32 fill)
		{
			var pixels = new Color32[IconSize * IconSize];
			int last = IconSize - 1;
			for (int y = 0; y < IconSize; y++)
			{
				for (int x = 0; x < IconSize; x++)
				{
					bool onEdgeX = x == 0 || x == last;
					bool onEdgeY = y == 0 || y == last;
					Color32 color;
					if (onEdgeX && onEdgeY) color = Transparent;
					else if (onEdgeX || onEdgeY) color = BorderColor;
					else color = fill;
					pixels[y * IconSize + x] = color;
				}
			}

			var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false)
			{
				hideFlags = HideFlags.HideAndDontSave,
			};
			try
			{
				texture.SetPixels32(pixels);
				texture.Apply(false);
				return texture.EncodeToPNG();
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(texture);
			}
		}

		/// <summary>逐層以 AssetDatabase 建立資料夾（.meta 由 Unity 產生）。</summary>
		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder)) return;

			int slash = folder.LastIndexOf('/');
			string parent = folder.Substring(0, slash);
			string name = folder.Substring(slash + 1);
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, name);
		}

		private static bool IsValidFileName(string name)
		{
			if (string.IsNullOrWhiteSpace(name)) return false;
			if (!string.Equals(name, name.Trim(), StringComparison.Ordinal)) return false;
			if (name.EndsWith(".", StringComparison.Ordinal)) return false;
			if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) return false;
			return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
		}

		private static string ToFullPath(string assetPath)
		{
			string projectRoot = Path.GetDirectoryName(Application.dataPath);
			return Path.Combine(projectRoot, assetPath);
		}

		/// <summary>FNV-1a 32-bit。不用 string.GetHashCode（不保證跨程序 / 版本穩定）。</summary>
		private static uint StableHash(string text)
		{
			unchecked
			{
				uint hash = 2166136261;
				for (int i = 0; i < text.Length; i++)
				{
					hash ^= text[i];
					hash *= 16777619;
				}
				return hash;
			}
		}

		private static string ToHex(Color32 c) => $"{c.r:X2}{c.g:X2}{c.b:X2}";

		private static void Warn(Report report, string address, string message)
		{
			report.Warnings++;
			report.Add(address, "WARNING " + message);
			Debug.LogWarning($"{LogPrefix} '{address}': {message}");
		}

		private static void LogSummary(int ingredientCount, int addressCount, Report report)
		{
			var sb = new StringBuilder();
			sb.Append(LogPrefix)
				.Append(" Done. ingredients=").Append(ingredientCount)
				.Append(", addresses=").Append(addressCount)
				.Append(" | generated=").Append(report.Generated)
				.Append(", skipped (file exists)=").Append(report.SkippedExistingFile)
				.Append(", skipped (entry exists)=").Append(report.SkippedExistingEntry)
				.Append(", registered=").Append(report.Registered)
				.Append(", warnings=").Append(report.Warnings)
				.Append(", errors=").Append(report.Errors);
			sb.Append(report.Details.ToString());

			if (report.Errors > 0) Debug.LogError(sb.ToString());
			else if (report.Warnings > 0) Debug.LogWarning(sb.ToString());
			else Debug.Log(sb.ToString());
		}

		// Types
		private sealed class IconRequest
		{
			public IconRequest(string address, string ingredientId, Color32 color)
			{
				Address = address;
				IngredientId = ingredientId;
				Color = color;
			}

			public string Address { get; }
			public string IngredientId { get; }
			public Color32 Color { get; }
		}

		private readonly struct PendingEntry
		{
			public PendingEntry(string address, string guid)
			{
				Address = address;
				Guid = guid;
			}

			public string Address { get; }
			public string Guid { get; }
		}

		private sealed class Report
		{
			public int Generated;
			public int SkippedExistingFile;
			public int SkippedExistingEntry;
			public int Registered;
			public int Warnings;
			public int Errors;
			public readonly StringBuilder Details = new StringBuilder();

			public void Add(string address, string message)
			{
				Details.Append("\n  ").Append(address).Append(": ").Append(message);
			}
		}
	}
}
