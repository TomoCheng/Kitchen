using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Kitchen.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Kitchen.EditorTools
{
	/// <summary>
	/// M1 Step 7 UI prefab 一鍵產生（使用者 2026/12/10 決定：改由 Editor 工具產生，取代手動組裝清單）。
	/// 依相依順序執行（後者引用前者的資產）：
	/// <list type="number">
	/// <item><c>Unit_IngredientIcon.prefab</c>：新建。</item>
	/// <item><c>Unit_FridgeSlot.prefab</c>：補最後一個子物件 <c>Image_Dim</c> 並接 <c>_image_Dim</c>。</item>
	/// <item><c>Unit_Board.prefab</c>：新建（巢狀 Unit_IngredientIcon / Unit_Bar）。</item>
	/// <item><c>Unit_PotArea.prefab</c>：新建（巢狀 Unit_Bar）。</item>
	/// <item><c>View_Kitchen.prefab</c>：BG 底下、<c>Unit_Fridge </c> 之後巢狀放入 Unit_Board / Unit_PotArea 並接欄位。</item>
	/// </list>
	/// <list type="bullet">
	/// <item>事前檢查（唯讀；不通過時不動任何資產）：不在 Play / 編譯中、沒有開著 Prefab Mode、字型與既有 prefab 存在、
	/// 腳本欄位名稱與型別（反射）和本工具一致、既有 prefab 的結構（Unit_FridgeSlot 的 Image_Dim 有 Image、View_Kitchen 有 BG、
	/// BG 底下同名的 Unit_Board / Unit_PotArea 掛有對應元件）；問完覆寫 / 跳過後，再依選擇檢查（覆寫目標不可是 Variant、
	/// 圖示根物件不可已有其他 Graphic、跳過的 prefab 根物件須有對應元件）。全部通過才開始寫入。</item>
	/// <item>新 prefab 已存在時逐一詢問「覆寫 / 跳過 / 取消」；取消時不改任何資產。覆寫 = 載入既有 prefab 原地重建：
	/// 保留根物件與根物件上的元件（GUID 與 fileID 不變，View_Kitchen 的巢狀實例、Unit_Board / Unit_PotArea 對圖示 prefab 的參考都不會斷），
	/// 子物件全部刪除後依規格重建（換新 fileID，別處對這些子物件的 override 會失效）；根物件上規格以外的元件保留不動。
	/// 不用「新物件直接 SaveAsPrefabAsset 蓋掉同路徑」：那樣 GUID 雖保留，物件的 fileID 會換掉，外部對元件的參考會變 Missing。</item>
	/// <item>修改既有 prefab 只補缺的部分（冪等）：已有的 Image_Dim（階層內任何位置）、BG 底下已有的同名實例不重複建立；沒有變更時不存檔。</item>
	/// <item>private [SerializeField] 欄位以 SerializedObject 依欄位名設定，找不到就記錯並中止該 prefab（不存檔）。</item>
	/// <item>新 prefab 在預覽場景（NewPreviewScene）組裝，不放進使用者開著的場景；巢狀 prefab 直接實例化到組裝所在的場景。
	/// 暫存物件一律 DestroyImmediate、預覽場景一律 ClosePreviewScene；LoadPrefabContents 一律配對 UnloadPrefabContents。
	/// 結束時若有開著的場景在執行期間被標成已修改，記警告。不登記 Addressables（巢狀 prefab 不需要）。</item>
	/// </list>
	/// </summary>
	internal static class Step7UiPrefabBuilder
	{
		// Private
		private const string MenuPath = "Tools/Kitchen/Build Step 7 UI Prefabs";
		private const string LogPrefix = "[Step7UiPrefabs]";
		private const string DialogTitle = "Build Step 7 UI Prefabs";
		private const string PreflightLabel = "(preflight)";

		private const string UnitPrefabFolder = "Assets/Project/Prefabs/UI/Unit";
		private const string IconPrefabPath = UnitPrefabFolder + "/Unit_IngredientIcon.prefab";
		private const string FridgeSlotPrefabPath = UnitPrefabFolder + "/Unit_FridgeSlot.prefab";
		private const string BarPrefabPath = UnitPrefabFolder + "/Unit_Bar.prefab";
		private const string BoardPrefabPath = UnitPrefabFolder + "/Unit_Board.prefab";
		private const string PotAreaPrefabPath = UnitPrefabFolder + "/Unit_PotArea.prefab";
		private const string ViewKitchenPrefabPath = "Assets/Project/Prefabs/UI/View/View_Kitchen.prefab";
		private const string FontAssetPath = "Assets/Project/Art/Fonts/fusion-pixel-12px-monospaced-zh_hant.asset";

		/// <summary>Unity 內建的 UI layer（既有 UI prefab 皆為 5）。</summary>
		private const int UiLayer = 5;
		/// <summary>Fusion Pixel 12px 原生字級（技術文件 6.4 / 6.5）。</summary>
		private const float FontSize = 12f;

		// 物件名稱
		private const string IconRootName = "Unit_IngredientIcon";
		private const string BoardRootName = "Unit_Board";
		private const string PotAreaRootName = "Unit_PotArea";
		private const string BgName = "BG";
		private const string DimName = "Image_Dim";
		/// <summary>View_Kitchen 的 BG 底下的冰箱實例（實際名稱尾端有空格，比對時忽略前後空白）。</summary>
		private const string FridgeInstanceName = "Unit_Fridge";

		// 欄位名稱：必須與 Kitchen.UI 腳本的 [SerializeField] 欄位名一致（事前以反射檢查，見 RequiredFields）
		private const string FieldIconImage = "_image_Icon";
		private const string FieldSlotDim = "_image_Dim";
		private const string FieldIconPrefab = "_unit_IngredientIcon_Prefab";
		private const string FieldBoardTitle = "_text_Title";
		private const string FieldBoardItem = "_unit_BoardItem";
		private const string FieldBoardBar = "_unit_Bar";
		private const string FieldBoardQueue = "_layoutGroup_Queue";
		private const string FieldPotTitle = "_text_PotTitle";
		private const string FieldPlateTitle = "_text_PlateTitle";
		private const string FieldPortion = "_text_Portion";
		private const string FieldPotFull = "_text_PotFull";
		private const string FieldCookBar = "_unit_CookBar";
		private const string FieldPot = "_layoutGroup_Pot";
		private const string FieldPlate = "_layoutGroup_Plate";
		private const string FieldViewFridge = "_unit_Fridge";
		private const string FieldViewBoard = "_unit_Board";
		private const string FieldViewPotArea = "_unit_PotArea";

		private static readonly FieldSpec[] RequiredFields =
		{
			new FieldSpec(typeof(Unit_IngredientIcon), FieldIconImage, typeof(Image)),
			new FieldSpec(typeof(Unit_FridgeSlot), FieldSlotDim, typeof(Image)),
			new FieldSpec(typeof(Unit_Board), FieldBoardTitle, typeof(TextMeshProUGUI)),
			new FieldSpec(typeof(Unit_Board), FieldBoardItem, typeof(Unit_IngredientIcon)),
			new FieldSpec(typeof(Unit_Board), FieldBoardBar, typeof(Unit_Bar)),
			new FieldSpec(typeof(Unit_Board), FieldBoardQueue, typeof(GridLayoutGroup)),
			new FieldSpec(typeof(Unit_Board), FieldIconPrefab, typeof(Unit_IngredientIcon)),
			new FieldSpec(typeof(Unit_PotArea), FieldPotTitle, typeof(TextMeshProUGUI)),
			new FieldSpec(typeof(Unit_PotArea), FieldPlateTitle, typeof(TextMeshProUGUI)),
			new FieldSpec(typeof(Unit_PotArea), FieldPortion, typeof(TextMeshProUGUI)),
			new FieldSpec(typeof(Unit_PotArea), FieldPotFull, typeof(TextMeshProUGUI)),
			new FieldSpec(typeof(Unit_PotArea), FieldCookBar, typeof(Unit_Bar)),
			new FieldSpec(typeof(Unit_PotArea), FieldPot, typeof(GridLayoutGroup)),
			new FieldSpec(typeof(Unit_PotArea), FieldPlate, typeof(GridLayoutGroup)),
			new FieldSpec(typeof(Unit_PotArea), FieldIconPrefab, typeof(Unit_IngredientIcon)),
			new FieldSpec(typeof(View_Kitchen), FieldViewFridge, typeof(Unit_Fridge)),
			new FieldSpec(typeof(View_Kitchen), FieldViewBoard, typeof(Unit_Board)),
			new FieldSpec(typeof(View_Kitchen), FieldViewPotArea, typeof(Unit_PotArea)),
		};

		// 錨點：左上 / 左下 / 置中（anchorMin = anchorMax = pivot）
		private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
		private static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
		private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

		private static readonly Vector2 IconSize = new Vector2(16f, 16f);
		private static readonly Vector2 BarSize = new Vector2(52f, 15f);
		private static readonly Vector2 GridCellSize = new Vector2(16f, 16f);
		private static readonly Vector2 GridSpacing = new Vector2(2f, 2f);
		private const int GridColumnCount = 5;

		private static readonly Color TextColor = Color.white;
		/// <summary>「鍋已滿」標籤色 #FF6A3D。</summary>
		private static readonly Color32 PotFullColor = new Color32(0xFF, 0x6A, 0x3D, 0xFF);
		/// <summary>冰箱格「不可取料」暗色覆蓋：黑、alpha 140/255。</summary>
		private static readonly Color32 DimColor = new Color32(0, 0, 0, 140);

		[MenuItem(MenuPath)]
		private static void Build()
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
			{
				Debug.LogError($"{LogPrefix} Cannot run in Play Mode or while scripts are compiling. Exit Play Mode, wait for compilation to finish, then run again.");
				return;
			}

			var report = new Report();
			List<Scene> cleanScenes = GetCleanScenes();
			try
			{
				Run(report);
			}
			catch (Exception ex)
			{
				report.Error("(aborted)", $"{ex.GetType().Name}: {ex.Message}");
				Debug.LogException(ex);
			}
			finally
			{
				WarnIfScenesDirtied(cleanScenes, report);
				// 不呼叫 AssetDatabase.SaveAssets()：prefab 已由 SaveAsPrefabAsset 直接寫入磁碟，
				// SaveAssets 只會連帶存下使用者其他未存的資產（與 PlaceholderIngredientIconGenerator 一致）。
				// 也不呼叫 AssetDatabase.Refresh()：本工具只透過 SaveAsPrefabAsset 寫檔，它會同步匯入該 prefab
				// （後續步驟能立即載入 / 巢狀引用剛存的資產即依賴這點），沒有繞過 AssetDatabase 寫入的檔案需要重新掃描。
				report.LogSummary();
			}
		}

		[MenuItem(MenuPath, true)]
		private static bool CanBuild()
		{
			return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
		}

		private static void Run(Report report)
		{
			// 1. 事前檢查：任一項不通過就不動任何資產（逐項檢查，一次列出所有問題）
			bool isReady = CheckNoPrefabStage(report);
			isReady &= CheckSerializedFields(report);
			TMP_FontAsset font = LoadFont(report);
			GameObject barAsset = LoadRequiredPrefab<Unit_Bar>(BarPrefabPath, report);
			GameObject slotAsset = LoadRequiredPrefab<Unit_FridgeSlot>(FridgeSlotPrefabPath, report);
			GameObject viewAsset = LoadRequiredPrefab<View_Kitchen>(ViewKitchenPrefabPath, report);
			if (!AssetDatabase.IsValidFolder(UnitPrefabFolder))
			{
				report.Error(PreflightLabel, $"Folder '{UnitPrefabFolder}' not found.");
				isReady = false;
			}
			isReady &= CheckTargetPath(IconPrefabPath, report);
			isReady &= CheckTargetPath(BoardPrefabPath, report);
			isReady &= CheckTargetPath(PotAreaPrefabPath, report);
			if (slotAsset != null) isReady &= CheckFridgeSlotStructure(slotAsset, report);
			if (viewAsset != null) isReady &= CheckViewStructure(viewAsset, report);
			if (!isReady || font == null || barAsset == null || slotAsset == null || viewAsset == null)
			{
				report.Error(PreflightLabel, "Preflight failed; nothing was changed.");
				return;
			}

			// 2. 已存在的新 prefab：開始寫入前一次問完；取消時不改任何資產
			if (!TryAskMode(IconPrefabPath, report, out Mode iconMode)) return;
			if (!TryAskMode(BoardPrefabPath, report, out Mode boardMode)) return;
			if (!TryAskMode(PotAreaPrefabPath, report, out Mode potAreaMode)) return;

			// 3. 依選擇的事前檢查（唯讀）
			bool isModeReady = CheckModeTarget<Unit_IngredientIcon>(IconPrefabPath, iconMode, true, report);
			isModeReady &= CheckModeTarget<Unit_Board>(BoardPrefabPath, boardMode, false, report);
			isModeReady &= CheckModeTarget<Unit_PotArea>(PotAreaPrefabPath, potAreaMode, false, report);
			if (!isModeReady)
			{
				report.Error(PreflightLabel, "Preflight failed; nothing was changed.");
				return;
			}

			// 4. 依相依順序產生；某步失敗時，依賴它的步驟不執行，不依賴的照常執行
			Unit_IngredientIcon iconPrefab = null;
			Guard(IconPrefabPath, report, () => iconPrefab = ProduceIcon(iconMode, report));
			Guard(FridgeSlotPrefabPath, report, () => ModifyFridgeSlot(report));

			Unit_Board boardPrefab = null;
			Unit_PotArea potAreaPrefab = null;
			if (iconPrefab == null)
			{
				report.NotRun(BoardPrefabPath, "Unit_IngredientIcon.prefab is not available");
				report.NotRun(PotAreaPrefabPath, "Unit_IngredientIcon.prefab is not available");
			}
			else
			{
				Guard(BoardPrefabPath, report, () => boardPrefab = ProduceBoard(boardMode, iconPrefab, barAsset, font, report));
				Guard(PotAreaPrefabPath, report, () => potAreaPrefab = ProducePotArea(potAreaMode, iconPrefab, barAsset, font, report));
			}

			if (boardPrefab == null || potAreaPrefab == null)
			{
				report.NotRun(ViewKitchenPrefabPath, "Unit_Board.prefab and/or Unit_PotArea.prefab is not available");
			}
			else
			{
				Guard(ViewKitchenPrefabPath, report, () => ModifyViewKitchen(boardPrefab, potAreaPrefab, report));
			}
		}

		/// <summary>執行一個步驟；例外時記錯（該步驟不存檔），不中斷其他步驟。</summary>
		private static void Guard(string assetPath, Report report, Action step)
		{
			try
			{
				step();
			}
			catch (Exception ex)
			{
				report.Error(assetPath, $"failed ({ex.GetType().Name}: {ex.Message}); this prefab was not saved.");
				Debug.LogException(ex);
			}
		}

		// ---------- 事前檢查 ----------

		/// <summary>Prefab Mode 開著時中止：在那裡未存的編輯會與本工具的寫入衝突。</summary>
		private static bool CheckNoPrefabStage(Report report)
		{
			PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
			if (stage == null) return true;

			report.Error(PreflightLabel, $"Prefab Mode is open ('{stage.assetPath}'). Exit Prefab Mode (save or discard the edits there), then run again.");
			return false;
		}

		/// <summary>以反射確認每個要設定的欄位存在、會被序列化、型別相容（代表腳本欄位名與本工具一致）。</summary>
		private static bool CheckSerializedFields(Report report)
		{
			bool isValid = true;
			for (int i = 0; i < RequiredFields.Length; i++)
			{
				FieldSpec spec = RequiredFields[i];
				string label = $"{spec.OwnerType.Name}.{spec.FieldName}";
				FieldInfo field = spec.OwnerType.GetField(spec.FieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field == null)
				{
					report.Error(PreflightLabel, $"Field {label} not found: the script's field name no longer matches this tool.");
					isValid = false;
					continue;
				}

				bool isSerialized = !field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField), false));
				if (!isSerialized)
				{
					report.Error(PreflightLabel, $"Field {label} is not serialized ([SerializeField] missing).");
					isValid = false;
				}
				if (!field.FieldType.IsAssignableFrom(spec.ValueType))
				{
					report.Error(PreflightLabel, $"Field {label} is {field.FieldType.Name}; this tool assigns a {spec.ValueType.Name}.");
					isValid = false;
				}
			}
			return isValid;
		}

		private static TMP_FontAsset LoadFont(Report report)
		{
			var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
			if (font == null)
			{
				report.Error(PreflightLabel, $"TMP font asset not found at '{FontAssetPath}'.");
				return null;
			}
			if (font.material == null)
			{
				report.Error(PreflightLabel, $"TMP font asset '{FontAssetPath}' has no default material.");
				return null;
			}
			return font;
		}

		/// <summary>既有 prefab（必須存在、根物件掛有 <typeparamref name="T"/>）。</summary>
		private static GameObject LoadRequiredPrefab<T>(string path, Report report) where T : Component
		{
			var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			if (asset == null)
			{
				report.Error(PreflightLabel, $"Prefab not found at '{path}'.");
				return null;
			}
			if (asset.GetComponent<T>() == null)
			{
				report.Error(PreflightLabel, $"Root of '{path}' has no {typeof(T).Name} component.");
				return null;
			}
			return asset;
		}

		/// <summary>新 prefab 的路徑：不存在，或是 prefab（之後詢問覆寫 / 跳過）才可用。</summary>
		private static bool CheckTargetPath(string path, Report report)
		{
			Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
			if (type == null || type == typeof(GameObject)) return true;

			report.Error(PreflightLabel, $"'{path}' already exists and is a {type.Name}, not a prefab. Move or delete it, then run again.");
			return false;
		}

		/// <summary>
		/// Unit_FridgeSlot：階層內已有 Image_Dim 時必須有 Image（工具只補參考，不修它）。唯讀檢查。
		/// </summary>
		private static bool CheckFridgeSlotStructure(GameObject slotAsset, Report report)
		{
			Transform dim = FindDescendant(slotAsset.transform, DimName);
			if (dim == null || dim.GetComponent<Image>() != null) return true;

			report.Error(PreflightLabel, $"'{FridgeSlotPrefabPath}': '{GetHierarchyPath(dim, slotAsset.transform)}' exists but has no Image component. Fix or delete it, then run again.");
			return false;
		}

		/// <summary>View_Kitchen：根物件底下要有 BG；BG 底下已有同名的 Unit_Board / Unit_PotArea 時必須掛有對應元件。唯讀檢查。</summary>
		private static bool CheckViewStructure(GameObject viewAsset, Report report)
		{
			Transform bg = viewAsset.transform.Find(BgName);
			if (bg == null)
			{
				report.Error(PreflightLabel, $"'{ViewKitchenPrefabPath}' has no '{BgName}' child under its root.");
				return false;
			}

			bool isValid = CheckPlacedComponent<Unit_Board>(bg, BoardRootName, report);
			isValid &= CheckPlacedComponent<Unit_PotArea>(bg, PotAreaRootName, report);
			return isValid;
		}

		private static bool CheckPlacedComponent<T>(Transform bg, string childName, Report report) where T : Component
		{
			Transform placed = bg.Find(childName);
			if (placed == null || placed.GetComponent<T>() != null) return true;

			report.Error(PreflightLabel, $"'{ViewKitchenPrefabPath}': {BgName}/{childName} exists but has no {typeof(T).Name}. Rename or remove it, then run again.");
			return false;
		}

		/// <summary>
		/// 依選擇檢查新 prefab 的既有資產（唯讀）：覆寫目標必須是一般 prefab（不是 Variant / 模型）；
		/// <paramref name="requiresImageRoot"/> 時根物件不可已有 Image 以外的 Graphic；跳過時根物件必須有 <typeparamref name="T"/>（後續步驟要引用）。
		/// </summary>
		private static bool CheckModeTarget<T>(string path, Mode mode, bool requiresImageRoot, Report report) where T : Component
		{
			if (mode == Mode.Create) return true;

			var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			if (asset == null)
			{
				report.Error(PreflightLabel, $"'{path}' could not be loaded.");
				return false;
			}

			if (mode == Mode.Skip)
			{
				if (asset.GetComponent<T>() != null) return true;

				report.Error(PreflightLabel, $"'{path}' (Skip) has no {typeof(T).Name} on its root, so the later steps cannot use it. Run again and choose Overwrite, or fix the prefab.");
				return false;
			}

			bool isValid = true;
			PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(asset);
			if (assetType != PrefabAssetType.Regular)
			{
				report.Error(PreflightLabel, $"'{path}' is a {assetType} prefab; this tool only overwrites regular prefabs. Choose Skip, or delete it and run again.");
				isValid = false;
			}
			if (requiresImageRoot)
			{
				var graphic = asset.GetComponent<Graphic>();
				if (graphic != null && !(graphic is Image))
				{
					report.Error(PreflightLabel, $"Root of '{path}' already has a {graphic.GetType().Name}; an Image cannot be added (one Graphic per GameObject). Remove it, then run again.");
					isValid = false;
				}
			}
			return isValid;
		}

		/// <summary>
		/// 不存在 → 新建；已存在 → 詢問覆寫 / 跳過 / 取消。取消（或按 Esc / 關閉視窗）時記入摘要並回傳 false，呼叫端在任何寫入前結束。
		/// </summary>
		private static bool TryAskMode(string path, Report report, out Mode mode)
		{
			mode = Mode.Create;
			if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return true;

			// DisplayDialogComplex：0 = ok、1 = cancel（Esc / 關閉視窗也是 1）、2 = alt
			int choice = EditorUtility.DisplayDialogComplex(DialogTitle,
				$"{path} 已存在。\n\n" +
				"覆寫：依本工具規格重建。保留根物件與根物件上的元件（GUID、fileID 不變，其他 prefab 對它的參考不會斷）；" +
				"子物件全部刪除後重建、換新 fileID，View_Kitchen 等處對這些子物件的 override 會失效。\n\n" +
				"跳過：保留現有內容，後續步驟直接使用它。\n\n" +
				"取消：結束本工具，不改任何資產（關閉此視窗同取消）。",
				"覆寫", "取消", "跳過");
			switch (choice)
			{
				case 0:
					mode = Mode.Overwrite;
					return true;
				case 2:
					mode = Mode.Skip;
					return true;
				default:
					report.Cancel(path);
					return false;
			}
		}

		/// <summary>目前開著、尚未標成已修改的場景（結束時比對，確認本工具沒有弄髒使用者的場景）。</summary>
		private static List<Scene> GetCleanScenes()
		{
			var cleanScenes = new List<Scene>(SceneManager.sceneCount);
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				Scene scene = SceneManager.GetSceneAt(i);
				if (scene.isLoaded && !scene.isDirty) cleanScenes.Add(scene);
			}
			return cleanScenes;
		}

		private static void WarnIfScenesDirtied(List<Scene> cleanScenes, Report report)
		{
			for (int i = 0; i < cleanScenes.Count; i++)
			{
				Scene scene = cleanScenes[i];
				if (!scene.IsValid() || !scene.isLoaded || !scene.isDirty) continue;

				string sceneName = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
				report.Warn("(scene)", $"Scene '{sceneName}' became marked as modified while this tool ran. The tool does not edit scenes; you do not need to save it. Please report this so the tool can be fixed.");
			}
		}

		// ---------- 新 prefab ----------

		private static Unit_IngredientIcon ProduceIcon(Mode mode, Report report)
		{
			GameObject asset = ProducePrefab(IconPrefabPath, IconRootName, mode, report,
				(root, r) => BuildIcon(root, r));
			return GetRootComponent<Unit_IngredientIcon>(asset, IconPrefabPath, report);
		}

		private static Unit_Board ProduceBoard(Mode mode, Unit_IngredientIcon iconPrefab, GameObject barAsset, TMP_FontAsset font, Report report)
		{
			GameObject asset = ProducePrefab(BoardPrefabPath, BoardRootName, mode, report,
				(root, r) => BuildBoard(root, iconPrefab, barAsset, font, r));
			return GetRootComponent<Unit_Board>(asset, BoardPrefabPath, report);
		}

		private static Unit_PotArea ProducePotArea(Mode mode, Unit_IngredientIcon iconPrefab, GameObject barAsset, TMP_FontAsset font, Report report)
		{
			GameObject asset = ProducePrefab(PotAreaPrefabPath, PotAreaRootName, mode, report,
				(root, r) => BuildPotArea(root, iconPrefab, barAsset, font, r));
			return GetRootComponent<Unit_PotArea>(asset, PotAreaPrefabPath, report);
		}

		/// <summary>依模式新建 / 覆寫 / 跳過，回傳 prefab 資產的根物件（失敗時 null，已記錯）。</summary>
		private static GameObject ProducePrefab(string path, string rootName, Mode mode, Report report, Func<GameObject, Report, bool> build)
		{
			switch (mode)
			{
				case Mode.Skip:
					report.AddSkipped(path, "kept as is (user chose Skip)");
					return AssetDatabase.LoadAssetAtPath<GameObject>(path);
				case Mode.Overwrite:
					return OverwritePrefab(path, report, build);
				default:
					return CreatePrefab(path, rootName, report, build);
			}
		}

		/// <summary>
		/// 在預覽場景的暫存物件上組好後存成新 prefab；暫存物件一定銷毀、預覽場景一定關閉。
		/// Unity 沒有「直接在指定場景建立空物件」的無副作用公開 API（ObjectFactory 會套 Preset 並可能掛到使用者設定的 Default Parent），
		/// 因此照 PreviewRenderUtility 的做法：new GameObject 後立即移到預覽場景（不經 Undo、不 SetDirty）；子物件與巢狀實例都直接建在預覽場景。
		/// </summary>
		private static GameObject CreatePrefab(string path, string rootName, Report report, Func<GameObject, Report, bool> build)
		{
			Scene previewScene = EditorSceneManager.NewPreviewScene();
			GameObject temp = null;
			try
			{
				temp = new GameObject(rootName, typeof(RectTransform)) { layer = UiLayer };
				SceneManager.MoveGameObjectToScene(temp, previewScene);

				if (!build(temp, report))
				{
					report.Error(path, "not created (see the errors above).");
					return null;
				}

				GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path, out bool success);
				if (!success || saved == null)
				{
					report.Error(path, "SaveAsPrefabAsset failed; not created.");
					return null;
				}

				report.AddCreated(path, null);
				return saved;
			}
			finally
			{
				if (temp != null) Object.DestroyImmediate(temp);
				EditorSceneManager.ClosePreviewScene(previewScene);
			}
		}

		/// <summary>
		/// 載入既有 prefab 原地重建：保留根物件與其元件（fileID 不變），子物件全部刪除後重建。
		/// 組裝失敗時不存檔（資產維持原樣）。LoadPrefabContents 一定配對 UnloadPrefabContents。
		/// </summary>
		private static GameObject OverwritePrefab(string path, Report report, Func<GameObject, Report, bool> build)
		{
			GameObject root = PrefabUtility.LoadPrefabContents(path);
			try
			{
				// 事前檢查（CheckModeTarget）已擋下；保留作防呆
				if (PrefabUtility.IsPartOfPrefabInstance(root))
				{
					report.Error(path, "is a Prefab Variant; this tool only overwrites plain prefabs. Asset left unchanged.");
					return null;
				}

				int removedCount = DestroyChildren(root.transform);
				root.layer = UiLayer;
				if (!build(root, report))
				{
					report.Error(path, "not overwritten (see the errors above); asset left unchanged.");
					return null;
				}

				GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
				if (!success || saved == null)
				{
					report.Error(path, "SaveAsPrefabAsset failed; asset left unchanged.");
					return null;
				}

				report.AddOverwritten(path, $"root and its components kept; {removedCount} old child object(s) removed and rebuilt");
				return saved;
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}

		/// <summary>根物件 Unit_IngredientIcon：置中 16×16、Image、_image_Icon 指向自己的 Image。</summary>
		private static bool BuildIcon(GameObject root, Report report)
		{
			SetRect(GetRectTransform(root), Center, Center, Vector2.zero, IconSize);

			Image image = GetOrAddGraphic<Image>(root, IconPrefabPath, report);
			if (image == null) return false;
			image.sprite = null;
			image.color = Color.white;
			image.type = Image.Type.Simple;
			image.preserveAspect = true;
			image.raycastTarget = false;
			image.enabled = true;

			Unit_IngredientIcon icon = GetOrAdd<Unit_IngredientIcon>(root);
			return AssignReferences(icon, IconPrefabPath, report,
				new FieldValue(FieldIconImage, image));
		}

		/// <summary>根物件 Unit_Board：左下 (124,0) 150×120；子物件全部左上錨點。</summary>
		private static bool BuildBoard(GameObject root, Unit_IngredientIcon iconPrefab, GameObject barAsset, TMP_FontAsset font, Report report)
		{
			Transform parent = root.transform;
			SetRect(GetRectTransform(root), BottomLeft, BottomLeft, new Vector2(124f, 0f), new Vector2(150f, 120f));
			Unit_Board board = GetOrAdd<Unit_Board>(root);

			TextMeshProUGUI title = CreateText(parent, "Text_Title", new Vector2(4f, -4f), new Vector2(48f, 12f), font, TextColor);
			Unit_IngredientIcon boardItem = InstantiateNested<Unit_IngredientIcon>(iconPrefab.gameObject, parent, "Unit_BoardItem", new Vector2(4f, -20f), IconSize);
			Unit_Bar bar = InstantiateNested<Unit_Bar>(barAsset, parent, "Unit_Bar", new Vector2(24f, -20f), BarSize);
			GridLayoutGroup queue = CreateGrid(parent, "Queue", new Vector2(4f, -40f), new Vector2(88f, 52f));

			return AssignReferences(board, BoardPrefabPath, report,
				new FieldValue(FieldBoardTitle, title),
				new FieldValue(FieldBoardItem, boardItem),
				new FieldValue(FieldBoardBar, bar),
				new FieldValue(FieldBoardQueue, queue),
				new FieldValue(FieldIconPrefab, iconPrefab));
		}

		/// <summary>根物件 Unit_PotArea：左下 (284,0) 176×120；子物件全部是根物件的直屬子物件、左上錨點、彼此平行。</summary>
		private static bool BuildPotArea(GameObject root, Unit_IngredientIcon iconPrefab, GameObject barAsset, TMP_FontAsset font, Report report)
		{
			Transform parent = root.transform;
			SetRect(GetRectTransform(root), BottomLeft, BottomLeft, new Vector2(284f, 0f), new Vector2(176f, 120f));
			Unit_PotArea potArea = GetOrAdd<Unit_PotArea>(root);

			TextMeshProUGUI potTitle = CreateText(parent, "Text_PotTitle", new Vector2(4f, -4f), new Vector2(36f, 12f), font, TextColor);
			TextMeshProUGUI portion = CreateText(parent, "Text_Portion", new Vector2(44f, -4f), new Vector2(36f, 12f), font, TextColor);
			TextMeshProUGUI potFull = CreateText(parent, "Text_PotFull", new Vector2(84f, -4f), new Vector2(48f, 12f), font, PotFullColor);
			GridLayoutGroup pot = CreateGrid(parent, "Pot", new Vector2(4f, -20f), new Vector2(88f, 34f));
			Unit_Bar cookBar = InstantiateNested<Unit_Bar>(barAsset, parent, "Unit_CookBar", new Vector2(96f, -20f), BarSize);
			TextMeshProUGUI plateTitle = CreateText(parent, "Text_PlateTitle", new Vector2(4f, -60f), new Vector2(36f, 12f), font, TextColor);
			GridLayoutGroup plate = CreateGrid(parent, "Plate", new Vector2(4f, -76f), new Vector2(88f, 34f));

			return AssignReferences(potArea, PotAreaPrefabPath, report,
				new FieldValue(FieldPotTitle, potTitle),
				new FieldValue(FieldPlateTitle, plateTitle),
				new FieldValue(FieldPortion, portion),
				new FieldValue(FieldPotFull, potFull),
				new FieldValue(FieldCookBar, cookBar),
				new FieldValue(FieldPot, pot),
				new FieldValue(FieldPlate, plate),
				new FieldValue(FieldIconPrefab, iconPrefab));
		}

		// ---------- 修改既有 prefab ----------

		/// <summary>
		/// Unit_FridgeSlot：根物件最後一個子物件 Image_Dim（全格拉伸、沿用 BG 的 sprite 與 type、黑 alpha 140、不接收射線、Image 停用），
		/// _image_Dim 指向它。已有 Image_Dim 時只補參考；沒有變更時不存檔。
		/// </summary>
		private static void ModifyFridgeSlot(Report report)
		{
			const string path = FridgeSlotPrefabPath;
			GameObject root = PrefabUtility.LoadPrefabContents(path);
			try
			{
				var slot = root.GetComponent<Unit_FridgeSlot>();
				if (slot == null)
				{
					report.Error(path, "root has no Unit_FridgeSlot; nothing changed.");
					return;
				}

				var notes = new List<string>(2);
				bool isChanged = false;
				Image dim;
				// 整個階層都找：已有 Image_Dim（不論在哪一層）就不另建
				Transform dimTransform = FindDescendant(root.transform, DimName);
				if (dimTransform == null)
				{
					dim = CreateDim(root.transform, path, report, notes);
					isChanged = true;
				}
				else
				{
					string dimPath = GetHierarchyPath(dimTransform, root.transform);
					dim = dimTransform.GetComponent<Image>();
					if (dim == null)
					{
						// 事前檢查（CheckFridgeSlotStructure）已擋下；保留作防呆
						report.Error(path, $"'{dimPath}' exists but has no Image component. Fix or delete it, then run again; nothing changed.");
						return;
					}
					if (dimTransform.parent != root.transform)
					{
						report.Warn(path, $"'{DimName}' found at '{dimPath}', not as a direct child of the root, so it may not cover the whole slot; not created again, linked as is.");
					}
					else if (dimTransform.GetSiblingIndex() != root.transform.childCount - 1)
					{
						report.Warn(path, $"'{DimName}' already exists but is not the last child, so it may be drawn under other children; left as is.");
					}
					notes.Add($"'{dimPath}' already exists (not recreated)");
				}

				var serializedSlot = new SerializedObject(slot);
				SerializedProperty dimProperty = FindReferenceProperty(serializedSlot, FieldSlotDim, path, report);
				if (dimProperty == null) return;
				if (dimProperty.objectReferenceValue != dim)
				{
					if (dimProperty.objectReferenceValue != null)
					{
						report.Warn(path, $"{FieldSlotDim} pointed to '{dimProperty.objectReferenceValue.name}'; re-linked to {DimName}.");
					}
					dimProperty.objectReferenceValue = dim;
					serializedSlot.ApplyModifiedPropertiesWithoutUndo();
					isChanged = true;
					notes.Add($"{FieldSlotDim} linked");
				}

				if (!isChanged)
				{
					report.AddUnchanged(path, string.Join("; ", notes));
					return;
				}
				if (!SaveContents(root, path, report)) return;
				report.AddModified(path, string.Join("; ", notes));
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}

		private static Image CreateDim(Transform root, string path, Report report, List<string> notes)
		{
			Image bgImage = null;
			Transform bg = FindChild(root, BgName);
			if (bg != null) bgImage = bg.GetComponent<Image>();
			if (bgImage == null)
			{
				report.Warn(path, $"No '{BgName}' child with an Image found; {DimName} uses no sprite (Simple).");
			}

			GameObject dimObject = CreateChild(root, DimName);
			dimObject.transform.SetAsLastSibling();
			var rect = dimObject.GetComponent<RectTransform>();
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.pivot = Center;
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;

			var image = dimObject.AddComponent<Image>();
			if (image == null) throw new InvalidOperationException($"Could not add Image to '{DimName}'.");
			image.sprite = bgImage != null ? bgImage.sprite : null;
			image.type = bgImage != null ? bgImage.type : Image.Type.Simple;
			if (bgImage != null) image.pixelsPerUnitMultiplier = bgImage.pixelsPerUnitMultiplier;
			image.color = DimColor;
			image.raycastTarget = false;
			// 程式切換 enabled：預設不變暗
			image.enabled = false;

			string spriteName = image.sprite != null ? image.sprite.name : "none";
			notes.Add($"added {DimName} as the last child (sprite '{spriteName}', {image.type})");
			return image;
		}

		/// <summary>
		/// View_Kitchen：BG 底下、Unit_Fridge 之後巢狀放入 Unit_Board / Unit_PotArea（已有就不重複放），
		/// _unit_Board / _unit_PotArea 指向它們；_unit_Fridge 為空時才指向 BG 底下的冰箱實例。沒有變更時不存檔。
		/// </summary>
		private static void ModifyViewKitchen(Unit_Board boardPrefab, Unit_PotArea potAreaPrefab, Report report)
		{
			const string path = ViewKitchenPrefabPath;
			GameObject root = PrefabUtility.LoadPrefabContents(path);
			try
			{
				var view = root.GetComponent<View_Kitchen>();
				if (view == null)
				{
					report.Error(path, "root has no View_Kitchen; nothing changed.");
					return;
				}
				Transform bg = FindChild(root.transform, BgName);
				if (bg == null)
				{
					// 事前檢查（CheckViewStructure）已擋下；保留作防呆
					report.Error(path, $"No '{BgName}' child under the root; nothing changed.");
					return;
				}

				var notes = new List<string>(4);
				bool isChanged = false;
				Transform fridge = FindChildIgnoringSpaces(bg, FridgeInstanceName);
				if (fridge == null)
				{
					report.Warn(path, $"No '{FridgeInstanceName}' under {BgName}; new instances are placed at the end of {BgName}.");
				}

				Unit_Board board = FindOrPlace(root.transform, bg, BoardRootName, boardPrefab, BoardPrefabPath, fridge, path, report, notes, ref isChanged);
				Transform potAnchor = (board != null && board.transform.parent == bg) ? board.transform : fridge;
				Unit_PotArea potArea = FindOrPlace(root.transform, bg, PotAreaRootName, potAreaPrefab, PotAreaPrefabPath, potAnchor, path, report, notes, ref isChanged);
				if (board == null || potArea == null) return;

				var serializedView = new SerializedObject(view);
				SerializedProperty boardProperty = FindReferenceProperty(serializedView, FieldViewBoard, path, report);
				SerializedProperty potAreaProperty = FindReferenceProperty(serializedView, FieldViewPotArea, path, report);
				SerializedProperty fridgeProperty = FindReferenceProperty(serializedView, FieldViewFridge, path, report);
				if (boardProperty == null || potAreaProperty == null || fridgeProperty == null) return;

				bool isFieldChanged = false;
				if (boardProperty.objectReferenceValue != board)
				{
					boardProperty.objectReferenceValue = board;
					isFieldChanged = true;
					notes.Add($"{FieldViewBoard} linked");
				}
				if (potAreaProperty.objectReferenceValue != potArea)
				{
					potAreaProperty.objectReferenceValue = potArea;
					isFieldChanged = true;
					notes.Add($"{FieldViewPotArea} linked");
				}
				if (fridgeProperty.objectReferenceValue == null)
				{
					Unit_Fridge fridgeUnit = fridge != null ? fridge.GetComponent<Unit_Fridge>() : null;
					if (fridgeUnit != null)
					{
						fridgeProperty.objectReferenceValue = fridgeUnit;
						isFieldChanged = true;
						notes.Add($"{FieldViewFridge} was empty; linked to {BgName}/{fridge.name}");
					}
					else
					{
						report.Warn(path, $"{FieldViewFridge} is empty and no Unit_Fridge was found at {BgName}/{FridgeInstanceName}; left empty.");
					}
				}

				if (isFieldChanged)
				{
					serializedView.ApplyModifiedPropertiesWithoutUndo();
					isChanged = true;
				}

				if (!isChanged)
				{
					report.AddUnchanged(path, string.Join("; ", notes));
					return;
				}
				if (!SaveContents(root, path, report)) return;
				report.AddModified(path, string.Join("; ", notes));
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}

		/// <summary>
		/// BG 底下已有同名物件就沿用（不重複放；版面與 prefab 規格不同時只警告、不改，可能是使用者刻意調整）；
		/// View 內其他位置已有同型別元件時也沿用並警告；都沒有時放入巢狀實例，排在 <paramref name="insertAfter"/> 之後。
		/// 失敗時回傳 null（已記錯）。
		/// </summary>
		private static T FindOrPlace<T>(Transform viewRoot, Transform bg, string childName, T prefab, string prefabPath,
			Transform insertAfter, string path, Report report, List<string> notes, ref bool isChanged) where T : Component
		{
			Transform existing = FindChild(bg, childName);
			if (existing != null)
			{
				var component = existing.GetComponent<T>();
				if (component == null)
				{
					// 事前檢查（CheckViewStructure）已擋下；保留作防呆
					report.Error(path, $"{BgName}/{childName} exists but has no {typeof(T).Name}. Rename or remove it, then run again; nothing changed.");
					return null;
				}
				if (!IsInstanceOf(existing.gameObject, prefabPath))
				{
					report.Warn(path, $"{BgName}/{childName} is not an instance of '{prefabPath}'; linked to it as is.");
				}
				WarnIfLayoutDiffers(existing as RectTransform, prefab.transform as RectTransform, $"{BgName}/{childName}", prefabPath, path, report);
				notes.Add($"{BgName}/{childName} already placed (not duplicated)");
				return component;
			}

			T[] others = viewRoot.GetComponentsInChildren<T>(true);
			if (others.Length > 0)
			{
				report.Warn(path, $"A {typeof(T).Name} already exists at '{GetHierarchyPath(others[0].transform, viewRoot)}' (not {BgName}/{childName}); linked to it instead of placing another one.");
				return others[0];
			}

			// 直接實例化到 BG 所在的場景（Transform 參數的多載以作用中場景為目標場景）再掛到 BG 底下
			var instance = PrefabUtility.InstantiatePrefab(prefab.gameObject, bg.gameObject.scene) as GameObject;
			if (instance == null) throw new InvalidOperationException($"Could not instantiate '{prefabPath}'.");
			instance.transform.SetParent(bg, false);
			instance.name = childName;
			int index = (insertAfter != null && insertAfter.parent == bg) ? insertAfter.GetSiblingIndex() + 1 : bg.childCount - 1;
			instance.transform.SetSiblingIndex(index);
			PrefabUtility.RecordPrefabInstancePropertyModifications(instance);

			var placed = instance.GetComponent<T>();
			if (placed == null) throw new InvalidOperationException($"Instance of '{prefabPath}' has no {typeof(T).Name} on its root.");
			isChanged = true;
			notes.Add($"placed {childName} under {BgName} (sibling index {index})");
			return placed;
		}

		// ---------- 組裝輔助 ----------

		/// <summary>
		/// 新的 UI 子物件（RectTransform、UI layer），接在 <paramref name="parent"/> 最後。
		/// new GameObject 由 Unity 先放進作用中場景，SetParent 立即移到 parent 所在的預覽場景 / prefab 內容場景（不經 Undo、不 SetDirty）。
		/// </summary>
		private static GameObject CreateChild(Transform parent, string name)
		{
			var child = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
			child.transform.SetParent(parent, false);
			return child;
		}

		/// <summary>TMP 文字（共同設定：Fusion Pixel 12px 與其預設材質、12、不自動縮放、左 + 垂直置中、不換行、Overflow、不接收射線、文字留空）。</summary>
		private static TextMeshProUGUI CreateText(Transform parent, string name, Vector2 position, Vector2 size, TMP_FontAsset font, Color color)
		{
			GameObject textObject = CreateChild(parent, name);
			SetRect(textObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

			var text = textObject.AddComponent<TextMeshProUGUI>();
			if (text == null) throw new InvalidOperationException($"Could not add TextMeshProUGUI to '{name}'.");
			text.font = font;
			text.fontSharedMaterial = font.material;
			text.fontSize = FontSize;
			text.enableAutoSizing = false;
			text.horizontalAlignment = HorizontalAlignmentOptions.Left;
			text.verticalAlignment = VerticalAlignmentOptions.Middle;
			text.textWrappingMode = TextWrappingModes.NoWrap;
			text.overflowMode = TextOverflowModes.Overflow;
			text.raycastTarget = false;
			text.color = color;
			text.text = string.Empty;
			return text;
		}

		/// <summary>圖示容器：GridLayoutGroup（padding 0、16×16、間距 2、左上起橫向排、固定 5 欄）。</summary>
		private static GridLayoutGroup CreateGrid(Transform parent, string name, Vector2 position, Vector2 size)
		{
			GameObject gridObject = CreateChild(parent, name);
			SetRect(gridObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

			var grid = gridObject.AddComponent<GridLayoutGroup>();
			if (grid == null) throw new InvalidOperationException($"Could not add GridLayoutGroup to '{name}'.");
			grid.padding = new RectOffset(0, 0, 0, 0);
			grid.cellSize = GridCellSize;
			grid.spacing = GridSpacing;
			grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
			grid.startAxis = GridLayoutGroup.Axis.Horizontal;
			grid.childAlignment = TextAnchor.UpperLeft;
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = GridColumnCount;
			return grid;
		}

		/// <summary>巢狀 prefab 實例（左上錨點、保持啟用）；以腳本改動實例後記錄為 override，存檔時才不會遺失。</summary>
		private static T InstantiateNested<T>(GameObject prefabAsset, Transform parent, string name, Vector2 position, Vector2 size) where T : Component
		{
			// 直接實例化到 parent 所在的場景（預覽場景 / prefab 內容場景）；Transform 參數的多載以作用中場景為目標場景
			var instance = PrefabUtility.InstantiatePrefab(prefabAsset, parent.gameObject.scene) as GameObject;
			if (instance == null) throw new InvalidOperationException($"Could not instantiate '{AssetDatabase.GetAssetPath(prefabAsset)}' as '{name}'.");

			instance.transform.SetParent(parent, false);
			instance.name = name;
			if (!instance.activeSelf) instance.SetActive(true);
			var rect = instance.GetComponent<RectTransform>();
			if (rect == null) throw new InvalidOperationException($"'{name}' ({AssetDatabase.GetAssetPath(prefabAsset)}) has no RectTransform.");
			SetRect(rect, TopLeft, TopLeft, position, size);
			PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
			PrefabUtility.RecordPrefabInstancePropertyModifications(rect);

			var component = instance.GetComponent<T>();
			if (component == null) throw new InvalidOperationException($"'{name}' ({AssetDatabase.GetAssetPath(prefabAsset)}) has no {typeof(T).Name} on its root.");
			return component;
		}

		/// <summary>anchorMin = anchorMax = <paramref name="anchor"/>；Pos = anchoredPosition；尺寸 = sizeDelta。</summary>
		private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
		{
			rect.anchorMin = anchor;
			rect.anchorMax = anchor;
			rect.pivot = pivot;
			rect.sizeDelta = size;
			rect.anchoredPosition3D = new Vector3(position.x, position.y, 0f);
			rect.localRotation = Quaternion.identity;
			rect.localScale = Vector3.one;
		}

		private static RectTransform GetRectTransform(GameObject target)
		{
			var rect = target.GetComponent<RectTransform>();
			// 沒有 RectTransform（非 UI 物件）時 AddComponent 會把 Transform 換成 RectTransform
			if (rect == null) rect = target.AddComponent<RectTransform>();
			if (rect == null) throw new InvalidOperationException($"'{target.name}' has no RectTransform.");
			return rect;
		}

		/// <summary>GetComponent 在 Editor 可能回傳假 null，不用 ?? 判斷。</summary>
		private static T GetOrAdd<T>(GameObject target) where T : Component
		{
			var component = target.GetComponent<T>();
			if (component == null) component = target.AddComponent<T>();
			if (component == null) throw new InvalidOperationException($"Could not add {typeof(T).Name} to '{target.name}'.");
			return component;
		}

		/// <summary>一個物件只能有一個 Graphic：已有其他種類的 Graphic 時記錯並回傳 null。</summary>
		private static T GetOrAddGraphic<T>(GameObject target, string path, Report report) where T : Graphic
		{
			var existing = target.GetComponent<Graphic>();
			if (existing != null)
			{
				if (existing is T typed) return typed;

				// 事前檢查（CheckModeTarget）已擋下；保留作防呆
				report.Error(path,$"'{target.name}' already has a {existing.GetType().Name}; {typeof(T).Name} cannot be added (one Graphic per GameObject). Remove it, then run again.");
				return null;
			}
			return GetOrAdd<T>(target);
		}

		private static int DestroyChildren(Transform parent)
		{
			int count = parent.childCount;
			for (int i = count - 1; i >= 0; i--)
			{
				Object.DestroyImmediate(parent.GetChild(i).gameObject);
			}
			return count;
		}

		/// <summary>以 SerializedObject 依欄位名設定物件參考；找不到欄位或寫入後值不符時記錯並回傳 false（呼叫端不存檔）。</summary>
		private static bool AssignReferences(Component owner, string path, Report report, params FieldValue[] values)
		{
			var serializedOwner = new SerializedObject(owner);
			bool isValid = true;
			for (int i = 0; i < values.Length; i++)
			{
				SerializedProperty property = FindReferenceProperty(serializedOwner, values[i].FieldName, path, report);
				if (property == null)
				{
					isValid = false;
					continue;
				}
				property.objectReferenceValue = values[i].Value;
			}
			if (!isValid) return false;

			serializedOwner.ApplyModifiedPropertiesWithoutUndo();
			serializedOwner.Update();
			for (int i = 0; i < values.Length; i++)
			{
				SerializedProperty property = serializedOwner.FindProperty(values[i].FieldName);
				if (property.objectReferenceValue != values[i].Value)
				{
					report.Error(path, $"{owner.GetType().Name}.{values[i].FieldName} did not accept '{values[i].Value.name}' ({values[i].Value.GetType().Name}).");
					isValid = false;
				}
			}
			return isValid;
		}

		private static SerializedProperty FindReferenceProperty(SerializedObject serializedObject, string fieldName, string path, Report report)
		{
			SerializedProperty property = serializedObject.FindProperty(fieldName);
			if (property != null && property.propertyType == SerializedPropertyType.ObjectReference) return property;

			report.Error(path, $"{serializedObject.targetObject.GetType().Name}.{fieldName} is not a serialized object reference: the script's field name no longer matches this tool.");
			return null;
		}

		private static bool SaveContents(GameObject root, string path, Report report)
		{
			PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
			if (success) return true;

			report.Error(path, "SaveAsPrefabAsset failed; asset left unchanged.");
			return false;
		}

		private static T GetRootComponent<T>(GameObject asset, string path, Report report) where T : Component
		{
			if (asset == null) return null;

			var component = asset.GetComponent<T>();
			if (component == null)
			{
				// 跳過時事前檢查（CheckModeTarget）已擋下；保留作防呆
				report.Error(path, $"root has no {typeof(T).Name}; run again and choose Overwrite, or fix the prefab.");
			}
			return component;
		}

		/// <summary>直屬子物件中第一個名稱完全相同者。</summary>
		private static Transform FindChild(Transform parent, string name)
		{
			for (int i = 0; i < parent.childCount; i++)
			{
				Transform child = parent.GetChild(i);
				if (string.Equals(child.name, name, StringComparison.Ordinal)) return child;
			}
			return null;
		}

		/// <summary><paramref name="root"/> 的子孫中（不含 root 本身）依階層順序第一個名稱完全相同者。</summary>
		private static Transform FindDescendant(Transform root, string name)
		{
			Transform[] all = root.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < all.Length; i++)
			{
				if (all[i] != root && string.Equals(all[i].name, name, StringComparison.Ordinal)) return all[i];
			}
			return null;
		}

		/// <summary>已放置的實例版面（錨點 / 中心點 / 位置 / 尺寸）與 prefab 根物件不同時記警告（不修改）。</summary>
		private static void WarnIfLayoutDiffers(RectTransform placed, RectTransform spec, string placedLabel, string prefabPath, string path, Report report)
		{
			if (placed == null || spec == null) return;
			if (placed.anchorMin == spec.anchorMin && placed.anchorMax == spec.anchorMax && placed.pivot == spec.pivot
				&& placed.anchoredPosition == spec.anchoredPosition && placed.sizeDelta == spec.sizeDelta) return;

			report.Warn(path, $"{placedLabel} layout differs from '{prefabPath}' (pos {placed.anchoredPosition}, size {placed.sizeDelta}; prefab pos {spec.anchoredPosition}, size {spec.sizeDelta}); left as is. " +
				"If unintended, revert its RectTransform overrides in View_Kitchen.");
		}

		/// <summary>直屬子物件中第一個去掉前後空白後名稱相同者（冰箱實例名稱尾端有空格）。</summary>
		private static Transform FindChildIgnoringSpaces(Transform parent, string name)
		{
			for (int i = 0; i < parent.childCount; i++)
			{
				Transform child = parent.GetChild(i);
				if (string.Equals(child.name.Trim(), name, StringComparison.Ordinal)) return child;
			}
			return null;
		}

		private static bool IsInstanceOf(GameObject target, string prefabPath)
		{
			return PrefabUtility.IsAnyPrefabInstanceRoot(target)
				&& string.Equals(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target), prefabPath, StringComparison.Ordinal);
		}

		private static string GetHierarchyPath(Transform target, Transform root)
		{
			string result = target.name;
			Transform current = target.parent;
			while (current != null && current != root)
			{
				result = current.name + "/" + result;
				current = current.parent;
			}
			return result;
		}

		// Types
		private enum Mode
		{
			Create,
			Overwrite,
			Skip,
		}

		private readonly struct FieldSpec
		{
			public FieldSpec(Type ownerType, string fieldName, Type valueType)
			{
				OwnerType = ownerType;
				FieldName = fieldName;
				ValueType = valueType;
			}

			public Type OwnerType { get; }
			public string FieldName { get; }
			public Type ValueType { get; }
		}

		private readonly struct FieldValue
		{
			public FieldValue(string fieldName, Object value)
			{
				FieldName = fieldName;
				Value = value;
			}

			public string FieldName { get; }
			public Object Value { get; }
		}

		private sealed class Report
		{
			public void AddCreated(string path, string note) { _created++; Add(path, "created", note); }
			public void AddOverwritten(string path, string note) { _overwritten++; Add(path, "overwritten", note); }
			public void AddSkipped(string path, string note) { _skipped++; Add(path, "skipped", note); }
			public void AddModified(string path, string note) { _modified++; Add(path, "modified", note); }
			public void AddUnchanged(string path, string note) { _unchanged++; Add(path, "unchanged", note); }
			public void NotRun(string path, string reason) { Add(path, "NOT RUN", reason); }

			public void Cancel(string path)
			{
				_isCancelled = true;
				Add(path, "CANCELLED", "user chose Cancel at the overwrite prompt; nothing was changed");
			}

			public void Warn(string path, string message)
			{
				_warnings++;
				Add(path, "WARNING", message);
				Debug.LogWarning($"{LogPrefix} {path}: {message}");
			}

			public void Error(string path, string message)
			{
				_errors++;
				Add(path, "ERROR", message);
				Debug.LogError($"{LogPrefix} {path}: {message}");
			}

			public void LogSummary()
			{
				var sb = new StringBuilder();
				sb.Append(LogPrefix)
					.Append(_isCancelled ? " Cancelled by user; nothing was changed." : " Done.")
					.Append(" created=").Append(_created)
					.Append(", overwritten=").Append(_overwritten)
					.Append(", skipped=").Append(_skipped)
					.Append(", modified=").Append(_modified)
					.Append(", unchanged=").Append(_unchanged)
					.Append(", warnings=").Append(_warnings)
					.Append(", errors=").Append(_errors);
				sb.Append(_details);

				if (_errors > 0) Debug.LogError(sb.ToString());
				else if (_warnings > 0) Debug.LogWarning(sb.ToString());
				else Debug.Log(sb.ToString());
			}

			private void Add(string path, string outcome, string note)
			{
				_details.Append("\n  ").Append(Path.GetFileName(path)).Append(": ").Append(outcome);
				if (!string.IsNullOrEmpty(note)) _details.Append(" — ").Append(note);
			}

			private readonly StringBuilder _details = new StringBuilder();
			private int _created;
			private int _overwritten;
			private int _skipped;
			private int _modified;
			private int _unchanged;
			private int _warnings;
			private int _errors;
			private bool _isCancelled;
		}
	}
}
