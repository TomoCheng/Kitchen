# 放置廚房 — 跨 session 交接計畫 v0.6

- 日期：2026/11/12（v0.1）／2026/12/04（v0.2）／2026/12/05（v0.3）／2026/12/06（v0.4）／2026/12/07（v0.5）／2026/12/10（v0.6）
- 分支：主幹 `develop/agent/main`；里程碑分支 `develop/agent/M0`（M0 reference）、`develop/agent/M1`（M1 進行中）。里程碑完成後 `--no-ff` 合回 `main`。（原單一 `develop/agent` 已改為此結構；另有 `develop/UI`、`main`。）
- 用途：每次開新 session 時，把這份檔案交給 Claude，它就能接著目前的進度工作。內容以「現在的狀態」和「下一步」為主；詳細規格請看下方列出的文件章節，這裡不重複。
- 更新規則：每完成一批工作（通常是一次 commit）就更新這份檔案。版號在有大幅變動時遞增（v0.2、v0.3…）。

---

## 1. 先讀這些

| 文件 | 內容 | 版本 |
|---|---|---|
| `CLAUDE.md` | 架構鐵律、資料夾負責人、工作流程、commit 規則 | — |
| `design/gdd.md` | 企劃書（設計意圖） | v0.10（2026/12/07） |
| `docs/technical-spec.md` | 技術文件（實作依據） | v1.4（2026/12/10，對應企劃書 v0.10） |
| 本檔 | 進度、待決事項、下一步 | v0.6 |

兩份文件衝突、或需求不明確時，停下來問使用者，不要自行決定（CLAUDE.md）。

---

## 2. 工作慣例（重要）

### 2.1 使用者的規則
- **回覆使用者一律用繁體中文**（說明、提問選項、wrap_up 的 recap / 按鈕都是）；程式碼、commit 訊息、識別字除外。長對話後容易漂成英文，要留意。
- **commit 訊息一律簡短英文**，commit 前先把訊息給使用者確認，每次都要重新確認。不加 Co-Authored-By 等附加行。
- 使用者常要求把文件修改**併進既有的 `Add claude agent & spec` commit**（目前 hash `31d697c`），做法是改寫歷史再 `git push --force-with-lease`。每次都要先問。
- 工作流程：大型需求先交 director 出計畫 → 主 session 依計畫派給負責的 agent → 每個程式 agent 完成後交 code-reviewer → 計畫中「需要使用者決定」的項目先問。
- 各 agent 只改自己的資料夾（見 CLAUDE.md）。`docs/` 沒有指定負責人，由主 session 處理（可交給 general-purpose agent 同步）。

### 2.2 環境限制
- **Unity Editor 通常開著**，所以無法用 batchmode 編譯或跑測試。驗證流程是：請使用者切到 Unity 讓它重新編譯 → 主 session 讀 `%LOCALAPPDATA%\Unity\Editor\Editor.log` 檢查 `error CS` → 請使用者在 Test Runner 的 EditMode 按 Run All。編譯前先記下 `Editor.log` 行數、之後只讀新增部分；**Unity 重開時 `Editor.log` 會重建**（行數變少即整份重讀）。agent 讀不到 `Library/ScriptAssemblies`，無法在 repo 外編譯 Runtime 程式。
- 場景設定由使用者操作；**改完要 Ctrl+S 存場景**，commit 前以 `git status` 確認 `Kitchen.unity` 有變更（Play 正常不代表場景已存檔）。
- 新增的 `.cs`、資料夾、資產，`.meta` 要等 Unity 匯入後自動產生，**agent 不手寫 `.meta`**；commit 前確認 `.meta` 都在。
- Core 的測試可以先在 repo 外的臨時 .NET 專案跑（core-programmer 建在 scratchpad 的 `coretest/coretest.csproj`，scratchpad 可能被清掉，不存在就重建）。那不是 Unity Mono，最後一定要在 Unity 再跑一次。
  - 2026/12/07 交接時的位置：`C:\Users\Tomo\AppData\Local\Temp\claude\s\307954751420\scratchpad\coretest`（新 session 的 scratchpad 路徑不同，但可用這個絕對路徑直接 `dotnet test`；當時 680 測試全過）。結構：`coretest.csproj`（net8.0、C# 9、NUnit 3.14、Newtonsoft 13.0.3、定義 `UNITY_INCLUDE_TESTS`；編譯 `Assets/Project/Scripts/Tests/**/*.cs`，並把 `Assets/Project/Data/**/*.json` 複製到輸出目錄）＋ `core/core.csproj`（編譯 `Assets/Project/Scripts/Core/**`）。不見了就照此重建。
- `git push` 常常很慢（2 分鐘以上），一律放背景執行。
- 檔案換行：repo 內統一 LF（由 `.gitattributes` 的 `* text=auto` 正規化）；Windows 本機可設 `git config core.autocrlf true` 取得 CRLF 工作目錄。agent 的寫檔工具會把 `\uXXXX` 跳脫序列轉成原始字元，需要跳脫序列時改用 Python 寫入。
- `Assets/_Recovery/` 是 Unity 當機復原場景，**不要 commit**。
- Unity 版本 6000.3.13f1、URP 17.3、Scripting Backend = Mono、API 相容性 .NET Standard 2.1。Enter Play Mode Options 已勾選但仍會重載 Domain 與 Scene。

---

## 3. 架構現況

```
Assets/Project/
├─ Data/                         ingredients.json、dishes.json、strings/zh-Hant.json（Addressables「Data」群組，address：ingredients / dishes / zh-Hant）
└─ Scripts/
   ├─ Core/      Game.Core.asmdef（noEngineReferences，只引用 Newtonsoft.Json.dll）
   │  ├─ Chain/       ProductionChainState（砧板佇列 / 鍋 / 碟子 / 鍋子區模式，M1 Step 6）、StationProgress、ChainSnapshot、ChainResult / ChainChange
   │  ├─ Data/        FlavorVector、IngredientData、DishData、FloatRange、DishRoutes、Recipe、DishRecord、事件 payload、SaveData（含舊 ChainState 存檔 DTO）、FridgeParams、StationParams / ProductionChainParams、FlavorSum
   │  ├─ Definitions/ DefinitionParser（食材 / 菜餚 JSON 解析與驗證）
   │  ├─ Events/      EventBus（11 個頻道、重入偵測、ErrorReporter、ResetAll）
   │  ├─ Fridge/      FridgeState（產線模型）、快照、選擇器
   │  ├─ Save/        SaveSerializer（schema v1）
   │  └─ Services/    IPlayerIdentity、LocalPlayerIdentity、IRandomSource、SystemRandomSource、ClockRollbackDetector / ClockRollbackCheck
   ├─ Tests/     Game.Core.Tests.asmdef（EditMode）
   ├─ Runtime/   Game.View.asmdef（引用 Core、TomoFramework、UniTask、TMP、UGUI、Unity.InputSystem）
   │  ├─ Data/        GameConfig（SO）（舊 SO_IngredientList / Ingredient / IngredientClient / FridgeSlot 已於 Step 5 移除）
   │  ├─ Stations/    FridgeStation（新冰箱站 manager，M1 Step 2）、ProductionChainStation（生產鏈站：砧板 / 佇列 / 鍋 / 碟子，查詢 API + ContentVersion，M1 Step 7）
   │  ├─ System/      GameManager、DefinitionManager（含 IsLoaded）、CoreBootstrap、GameClock（now 時間源）、InputTapService（全局輸入，Step 4）、WindowManager（舊 IngredientManager / FridgeSlotManager 已於 Step 5 移除）
   │  └─ UI/          View_Kitchen（`[SerializeField]` 持有 Unit_Fridge / Unit_Board / Unit_PotArea 與唯一的 IngredientIconCache）、Unit_Fridge / Unit_FridgeSlot（冰箱畫面，讀 FridgeStation；「鍋已滿」閘門與變暗，Step 7）、Unit_Board / Unit_PotArea / Unit_IngredientIcon（砧板、鍋子區最簡唯讀，Step 7）、IngredientIconRow（圖示池）、UIReferenceCheck（組裝檢查）、IngredientIconCache、Unit_Bar / Unit_Timer / Unit_Progress
   └─ Editor/    Game.Editor.asmdef（Editor only，引用 Game.View / Tomo.Framework.Runtime / TMP / UGUI）、PlaceholderIngredientIconGenerator（選單 Tools/Kitchen/Generate Placeholder Ingredient Icons）、Step7UiPrefabBuilder（選單 Tools/Kitchen/Build Step 7 UI Prefabs）
Art/Sprites/Ingredients/Icon/   食材圖示：9 張佔位圖（工具產生）+ 舊 Fish/Meat/Shrimp（改名 S_Ingredient_*，尚無對應食材資料）；Addressables 群組 Ingredient_Icon，address = 檔名 S_Ingredient_<Name>
Addressables 群組：Data（ingredients / dishes / zh-Hant）、Ingredient_Icon（食材圖示）、UI（View_Kitchen、Unit_FridgeSlot，preload 標籤，預設群組；原名 Ingredient_FridgeSlot）
Packages/com.tomo.framework/   submodule（TomoFramework），自動安裝器已含 Newtonsoft
```

- 場景 `Kitchen.unity` 的 GameManager `_managerList` 順序：AssetManager → UIManager → WindowManager → DefinitionManager → **FridgeStation** → **InputTapService** → **ProductionChainStation**（共 7 格；2026/12/06 Step 5 移除 IngredientManager、FridgeSlotManager 物件與兩格；2026/12/09 Step 7 加第 7 格，使用者同時整理場景階層，新增 `Station`、`Core` 等物件）。GameManager 遇到空元素會記錯並跳過（Step 7）。InputTapService 沒列入 `_managerList` 就不會初始化、也不會發送。2026/12/05 使用者定案：新 manager 接在最後，因此 FridgeStation 在 `Initialize` 就能讀定義資料。之後要讀定義資料的 manager 一律排在 DefinitionManager 之後，並檢查 `DefinitionManager.IsLoaded`。
- `GameConfig.asset`：產線 30 秒、每級加成 0.05、tap 1 秒、最近輸入保存 600 筆、12 格（3 欄）、預設暱稱 Chef、時鐘回調門檻 60 秒（Inspector 下限 1 秒，engine 自選，使用者未表示意見）；砧板 / 鍋子 work 100、passive 10、tap 8，鍋容量 10（M1 Step 6，`ToChainParams()`）。
- 舊 SO 冰箱流程（`IngredientManager`、`FridgeSlotManager`、`Ingredient`、`IngredientClient`、`FridgeSlot`、`SO_IngredientList`）已於 2026/12/06 Step 5 移除；冰箱只剩 `FridgeStation` + 新 UI。（舊程式有「新格子 1.05 倍速」的差一錯誤，新實作不沿用。）
- `Assets/_Recovery/` 已於 2026/12/06 移出版控（`0d857ba`，`.gitignore` 忽略），本機檔保留。

---

## 4. 進度

### 4.1 M0（11/09–11/15）

| 步驟 | 內容 | 狀態 |
|---|---|---|
| S1 | 套件（Newtonsoft 經框架自動安裝）、查證 Renderer / Backend | 完成 |
| S2 | 拆 Core / View / Tests 三個 asmdef | 完成 |
| S3 | WindowManager 補 using、命名空間改 `Kitchen.Systems` | 完成（Windows 打包尚未實測） |
| S4 | 定義資料 JSON + 字串表 + Addressables 註冊 | 完成（rarity 全填 1、sprite address 為預定值，待企劃確認） |
| S5–S7 | 食材 / 菜餚解析、實檔對拍測試 | 完成 |
| S8 | EventBus 與事件 payload | 完成（payload 仍是 v0.8 舊契約，技術文件 3.2 已有 v1.0 新契約，Runtime 接線時再對齊） |
| S9–S11a | 存檔骨架（schema v1）、IPlayerIdentity、FridgeParams | 完成 |
| S11b | GameConfig | 完成 |
| S12 | DefinitionManager 載入定義資料、CoreBootstrap（EventBus 重置 + ErrorReporter） | 完成；Play 時印得出 9 食材 + 3 菜 |
| S13a | 冰箱產線 Core（`FridgeState`，時間戳 + time_offset 模型） | **完成並 commit（`d8a58e6`）** |
| S13b / S14 | 冰箱 Runtime 接線 + UI（換掉舊冰箱流程） | 完成（M1 Step 2–4，2026/12/05–06） |
| S15 | 移除舊 SO_IngredientList 流程 | 完成（M1 Step 5，2026/12/06） |
| S16 | TMP 預設字型改 Fusion Pixel 12px（D8 已同意放 M0） | 未開始 |
| S17 | Pixel Perfect 設定（PPU 16、Upscale RT） | 延到 M1（D5） |
| S18 | 整合驗收 | 未開始 |

M0 判準「讀得到資料、印得出食材、EditMode 測試全綠」已達成；剩 S16、S18，以及跟著 M1 一起做的 S13b/S14/S15。

### 4.2 分支結構與 Commit 歷史

**分支重整（2026/12/04）**：原單一 `develop/agent` 拆為——主幹 `develop/agent/main`、里程碑 `develop/agent/M0`、`develop/agent/M1`，三者起點同為 `e97bf92`；里程碑日後 `--no-ff` 合回 `main`。

`develop/agent/M1` 歷史（新→舊）：
```
ae36a73 add production chain station and board ui   ← M1 Step 7（文件另開 commit `update docs for step 7`）
1802790 update docs for step 6
04b6791 add production chain core model   ← M1 Step 6（文件另開 commit `update docs for step 6`）
0d857ba untrack unity recovery scene
69b41d8 update folder owners and build scenes
aa2bfc3 remove old fridge flow and unify ingredient icons   ← M1 Step 5
daa0cd9 add fridge ui, input tap service and placeholder icons   ← M1 Step 3/4
189dbd7 add fridge station to kitchen scene
7e3aed3 add fridge station runtime and game clock   ← M1 Step 2
3319cc2 add meta for event payloads
b799f4d update handoff plan to v0.2 (branch restructure, M1 step 1, M1 plan)
0d336bc upgrade EventBus to v1.0 event contract (M1 subset)   ← M1 Step 1
bdfc0f4 add .gitattributes to normalize line endings to LF
d8a58e6 M1: fridge core (state, tap ledger, uniform selector, random source)   ← S13a
e97bf92 add GameConfig and definition loading
364c101 add save serializer, player identity and fridge params
506ff2a add EventBus and event payloads
13daf4a register definition data in addressables
eece66a add dish parser and definition data tests
1ac9074 add FlavorVector and ingredient parser
c15c958 add ingredient and dish definition data
aa2031a fix WindowManager namespace and missing using
6fa4c93 ignore slnx files
2c69e5d split scripts into core, view and test assemblies
34e20bd update framework
31d697c Add claude agent & spec   ← 文件修改常併進這裡
```
TomoFramework submodule：`5d8e2e5 add newtonsoft-json to auto installer`（遠端 `origin/main`）。

### 4.3 M1 進度
- **Step 1（EventBus v1.0 契約，M1 子集）**：完成並 commit `0d336bc`。建立 9 條 M1 頻道（InputTapped / FridgeSlotChanged / IngredientGenerated〔帶 `FridgeProduction`〕/ FridgeLineStateChanged / IngredientTaken / PotAreaModeChanged / PrepAreaChanged / IngredientDiscarded / EarlyCookRequested）；訂單系、DishCompleted、Economy 等 8 條保留並標「待 M2/M3」；移除舊 `InventoryChanged`。code-reviewer 已過。6 個新 payload 的 `.meta` 已於 2026/12/05 由 Unity 產生，Unity Run All 全綠。
- **Step 2（冰箱 Runtime 接線 + now 時間源，2026/12/05）**：程式完成；Unity 編譯無 error / warning、EditMode Run All 全綠。code-reviewer 兩輪皆通過（建議修已處理）。2026/12/06 使用者把 `FridgeStation` 放進 `Kitchen.unity`（`_config` 指向 GameConfig、`_managerList` 第 7 格）並 Play：`Editor.log` 有 `Ready: 12 slots (3 columns), 9 ingredients in pool`、普通產線 Counting（倒數格 0）、類別產線 NoSlots，無 error（初始化順序確認正確）。該次 Play 未滿 30 秒，產出與取料尚未在 Play 中看到（Core 單元測試已涵蓋）；Step 3 有畫面後一併目視。
  - **Core（core-programmer）**：`FridgeState.RestartCountdowns(now, speedLevel)`（時鐘回調時從當下重新倒數；不結算、不產出、不改格子 / offset / 輸入統計）；`ClockRollbackDetector.Check(lastRecordedTime, now, threshold)` → `ClockRollbackCheck { IsRollback, RewindSeconds }`（上次時間 ≤ 0 = 無紀錄；倒退**嚴格大於**門檻才判定；未達門檻也回報倒退秒數）。新增 40 個測試（含 Export → Import 來回）。讀檔時才呼叫（Step 9）。
  - **Config（engine-programmer）**：`GameConfig.ClockRollbackThresholdSeconds`（預設 60，`[Header("Clock")]`）。
  - **Runtime（gameflow-programmer）**：
    - `GameClock`（static，`Kitchen.Systems`）：`Now` = session 開始 Unix 秒 + `Stopwatch`，以 `Time.frameCount` 快取（同一幀同一個 now）；`SessionStartUnixSeconds`；SubsystemRegistration 重置。`last_active` 要在存檔當下寫 `Now`（不是 session 起點）。
    - `FridgeStation`（`Singleton<FridgeStation>`，`Kitchen.Stations`，`[DefaultExecutionOrder(1000)]`）：Initialize 建 `FridgeState`（全普通格、`UniformIngredientSelector` + 帶種子 `SystemRandomSource`），結尾先做第一次 Tick 並發布產線狀態（**Step 9 在這次 Tick 前插入 Import → Check → RestartCountdowns**）；Update 呼叫 Tick；`InputTapped` 記數到 LateUpdate 才 Tap（同一幀先 Take 再 Tap）；事件先排入佇列再依序發布，回呼內呼叫 `TryTake` 安全。`speedLevel` 經 `M1FridgeSpeedLevel = 0` / `SpeedLevel` 屬性取得（M3 只改這裡）。
    - 公開 API（Step 3 照接）：`IsReady`、`SlotCount` / `SlotColumns` / `SlotRows`、`TryTake(slot, IngredientTaker, out id)`、`GetContent`、`GetLineStatus`、`GetCountdownSlot`（非 Counting 為 -1）、`GetProgress`、`GetRemainingSeconds`。UI 建立時自己拉初始狀態（初始化時發的產線事件 UI 收不到）；進度值每幀輪詢、不進 Bus；UI 不可自己發 `InputTapped`。
    - Editor / 開發版除錯：Log Events 開關、固定種子、ContextMenu（Log Fridge State / Publish InputTapped / Take First Filled Slot）。
  - **文件**：企劃書 v0.9（T18 改寫、時鐘回調定案、待確認 R1「視覺上限」）；技術文件 v1.1（T18 結案、5.1 / 5.7 時鐘回調與讀檔流程、`Take` API 說明更正、新增 9.1.3）。
- **Step 3（冰箱 UI，2026/12/06）+ Step 4（全局輸入服務，2026/12/06）**：完成；Unity 編譯 0 error / 0 warning；使用者 Play 驗收通過（敲擊加速、左鍵按下即取料、左上優先、佔位圖顯示）。code-reviewer：Step 4 一輪通過（註解 / pragma 小修）；Step 3 兩輪（必修：UniTask `Preserve()` 多等待者例外，已改 `UniTaskCompletionSource`）；佔位圖工具兩輪通過。
  - 使用者定案（2026/12/06）：點擊按下就算；滑鼠左 / 右 / 中鍵算敲擊（側鍵、手把暫定不算）；取料只認左鍵；改寫既有 `Unit_Fridge` / `Unit_FridgeSlot` 沿用 prefab；缺圖以 Editor 工具產生佔位圖。技術文件 v1.2 3.2。
  - **UI（ui-programmer）**：`View_Kitchen.Initialize` 建冰箱、`Update` 驅動 Tick；`Unit_Fridge` 依 `SlotCount` / `SlotColumns` 生成格子（程式設定 FixedColumnCount、UpperLeft、Horizontal），訂閱 `FridgeSlotChanged` / `FridgeLineStateChanged`，建立時以查詢 API 拉全部狀態，進度每幀輪詢只畫在倒數格；`Unit_FridgeSlot` 實作 `IPointerDownHandler`（只認左鍵、空格不呼叫 `TryTake`）；`IngredientIconCache`（食材 id → `IngredientData.Sprite` → `AssetManager.LoadAsset<Sprite>`，同 address 只載一次、多格可同時等待、失敗負快取只警告一次、Dispose 釋放）；`Unit_Timer` 修 0/0。
  - **輸入（gameflow-programmer）**：`InputTapService`（`Singleton<T>`，`[DefaultExecutionOrder(-1000)]`）每幀輪詢 `Keyboard.allKeys` 與滑鼠左 / 右 / 中鍵的 `wasPressedThisFrame`，每個按下發一次 `InputTapped`；文字輸入欄有焦點時鍵盤不算；不訂閱委派，連續 Play 無殘留；Inspector `_logTaps` 除錯開關。
  - **engine-programmer**：`Game.View.asmdef` 加 `Unity.InputSystem`；Editor 工具 `PlaceholderIngredientIconGenerator`（見 §6.5）。
- Step 3/4 commit `daa0cd9`。
- **Step 5（移除舊 SO 冰箱流程 + 食材圖示統一，2026/12/06）**：使用者決定一起做，並把原本的圖示設計改成新規範（技術文件 4.1）。
  - 場景（主 session 直接改 YAML，使用者授權）：刪 `IngredientManager`、`FridgeSlotManager` 物件，`_managerList` 剩 6 格。
  - gameflow：刪 `Runtime/System/IngredientManager.cs`、`FridgeSlotManager.cs`。engine：刪 `Runtime/Data/Ingredient.cs`、`IngredientClient.cs`、`FridgeSlot.cs`、`ScriptableObject/SO_IngredientList.*`（`Runtime/Data/` 只剩 GameConfig）。
  - 美術 / Addressables（engine，`git mv` 保留 GUID）：`Ingredients/Placeholder/` → `Ingredients/Icon/`；舊 `S_FridgeSlot_{Fish,Meat,Shrimp}` → `Icon/S_Ingredient_{Fish,Meat,Shrimp}` 並移入群組 `Ingredient_Icon`（12 筆）；群組 `Ingredient_FridgeSlot` → `UI`（2 筆 preload prefab，仍為預設群組）；刪空資料夾 `FridgeSlot/`、`ChoppingBoard/`、`Chopped/`；佔位圖工具輸出改到 `Icon/`。
  - 留下的小事（未處理）：~~`Core/Data/FridgeParams.cs:10` 註解仍提到已刪的 `IngredientClient`~~（Step 6 已清）；~~`FridgeStation.cs` 約 543 行「Step 2 沒有 UI」註解已過時~~；~~`GameManager` 迴圈未檢查 `_managerList` 空元素~~（兩者 Step 7 已處理）；`Assets/_Recovery/0.unity` 引用已刪腳本與 SO（是否移出版控待使用者決定；若移除，另開 commit `git rm -r Assets/_Recovery Assets/_Recovery.meta` 並在 `.gitignore` 加 `/[Aa]ssets/_Recovery/`）；Addressables 預設群組現為 `UI`，之後勾選 Addressable 卻未指定群組的資產會進 UI，新增資產時留意；`Prefabs/UI/Unit/Unit_Fridge .prefab` 檔名副檔名前多一個空格。
  - 使用者 2026/12/06 決定：`Assets/_Recovery/` 移出版控（`git rm --cached`，本機檔保留）並加入 `.gitignore`；建置場景清單改為只有 `Assets/Project/Scenes/Kitchen.unity`（原本指向已不存在的 `Assets/Scenes/SampleScene.unity`；engine-programmer）；CLAUDE.md 資料夾對照表補上 `Scripts/Editor/`、`Art/Sprites/`（engine）、`Scenes/`（使用者，授權時主 session）、`Assets/AddressableAssetsData/`、`ProjectSettings/`（engine）。
- Step 5 與文件、建置場景、`_Recovery` 移出版控 commit `aa2bfc3`、`69b41d8`、`0d857ba`（2026/12/06，已 push）。
- **Step 6（生產鏈 Core 模型，2026/12/07）**：director 出細部計畫（6a 參數 + 共用工作站進度、6b 狀態模型、6c 快照 / 風味加總、6d GameConfig）。程式完成；scratchpad `coretest` 680 測試全過（.NET，2026/12/08 再跑一次確認）；**Unity 驗收通過（2026/12/08）**：編譯 0 error / 0 warning（Game.Core / Game.Core.Tests / Game.View / Game.Editor 皆重編）、EditMode Run All 全綠、`GameConfig.asset` Inspector 顯示 Board 100 / 10 / 8、Pot 100 / 10 / 8 / 10 且無 `[GameConfig]` 警告；新檔與 `Core/Chain/` 資料夾的 `.meta` 已由 Unity 產生。`GameConfig.asset` 未 Force Reserialize（YAML 仍無 Board / Pot 欄位，Unity 以欄位初始值補）。程式 commit `04b6791`，文件另開 commit `update docs for step 6`（2026/12/08）。code-reviewer 三輪：第一輪無邏輯錯誤（S1–S5、N1–N4 已修）；第二輪無必修（nit：`Single` 改名 `SingleOf`、同刻容差改為砧板在鍋完成 +1µs 內到期就一併拉入，已修）；第三輪只審 `Settle` 一行修正（`boardDue` 加 `|| boardTime <= _board.AnchorTime`，處理敲擊剛好落在容差窗內的邊界）——**通過，無必修、無建議修**。留下的選做 nit（不處理）：時間排序測試情境沒有同刻完成；TieWindow 測試只跑時間基準 0。
  - 使用者定案（2026/12/07）：P1、P2、P7、P8-a 照建議定案；提前烹調後鍋先煮完，開煮當下已排的仍一律上碟（`PlateBoundCount`），同刻先結算砧板；砧板溢出進度（被動與敲擊）帶到下一份；碟子緊密清單；`chain_state` 欄位改版（`board_item`、`cooking`、`board_plate_bound`，進度用工作量單位）；調試面板調小容量不丟食材只擋排入、改 `work_required` 保留比例；烹調中碟子不能入鍋；Step 7 同一下點擊先 Enqueue 再 Tap。企劃書 v0.10、技術文件 v1.3 已寫入。
  - **Core（core-programmer）**：`StationParams`、`ProductionChainParams`（`Core/Data/`）；`Core/Chain/`：`StationProgress`（錨點時間點模型：進度 = 錨點進度 + rate ×（now − 錨點），只有開始 / 敲擊 / 換參數移動錨點，幀率無關）、`ProductionChainState`（`Tick` / `Tap` / `Enqueue` / `SetMode` / `StartCook` / `MovePlateToPot` / `MoveAllPlateToPot` / `DiscardFromPlate` / `SetParams` / `Export` / `Import`，回傳 `ChainResult`：依時間排序的 `Changes`、`Accepted`、`RejectReason`）、`ChainSnapshot`（不含絕對時間）；`FlavorSum.Of(ids, defs)`。一次結算內砧板與鍋子的完成依時間先後；同刻容差 1µs（變化時間可晚 `SettledTime` 至多 2µs）；now 倒退時視為 `SettledTime`（不推進）；結算不改變 `CountedPortions`，Runtime 可先讀 `CanEnqueue` 再 `FridgeState.Take`。舊 `Core/Data/ChainState` 仍是 v1 存檔 DTO（Step 9 改版並對映）。不發 EventBus。
  - **Config（engine-programmer）**：`GameConfig` 新增 Board / Pot 七個欄位與 `ToBoardParams` / `ToPotParams` / `ToChainParams`；`GameConfig.asset` 未改（Unity 以欄位初始值補，Inspector 改值或 Force Reserialize 後才會寫進 YAML）。
- **Step 7（砧板站 + 佇列，2026/12/09 開工）**：director 細部計畫——Runtime 只建一個 `ProductionChainStation`（技術文件 3.2「生產鏈控制器」，砧板 / 佇列 / 鍋 / 碟子共用一個 `ProductionChainState`，Step 8 在同一類別擴充）。子步驟：7a gameflow 站台（查詢 API + `ContentVersion`、`IngredientTaken` 當下 Enqueue、LateUpdate Tap、除錯 Start Cook；順手補 `GameManager` 空元素檢查）∥ 7b engine 字串表 `ui.*` key 與字型圖集缺字檢查 → 7c reviewer → 7d 使用者掛場景（`Kitchen` 物件掛站台、`_managerList` 第 7 格）+ 中間 Play → 7e ui（`Unit_Board`、`Unit_PotArea` 最簡唯讀、共用小圖示單元、冰箱「鍋已滿」閘門、`View_Kitchen` 持有圖示快取並改 `[SerializeField]`）→ 7f reviewer → 7g 使用者照清單組 prefab → 7h 整體驗收、文件、commit。
  - 使用者定案（2026/12/09）：**D1** 不新增 EventBus 頻道，UI 讀站台查詢 API + `ContentVersion`（冰箱 UI 直接讀站台 `CanEnqueue`；Step 10 飛行演出需要逐筆變化流時再決定）；**D2** 鍋 / 碟子只做唯讀最簡顯示，加 Editor / 開發版限定 ContextMenu「Start Cook」清鍋（Step 8 以正式烹調鈕取代並移除）；**D3** 新增 `Unit_Board`、`Unit_PotArea` 兩個 prefab 巢狀放進 `View_Kitchen`，由使用者依 ui-programmer 的組裝清單在 Unity 建立，場景也由使用者操作；**D4** 滿 10 份時有食材的冰箱格變暗、鍋子區附近常駐「鍋已滿」標籤（點了不取料但仍算敲擊），沿用「鍋已滿」字面，字串走字串表。
  - 7a / 7b 完成（2026/12/09）：新增 `Runtime/Stations/ProductionChainStation.cs`（`Kitchen.Stations`，ExecutionOrder 1000；查詢 API：IsReady、ContentVersion、Capacity、CountedPortions、RemainingCapacity、CanEnqueue、BoardItem、IsBoardWorking、BoardQueue、BoardRatio / BoardProgress / BoardWorkRequired / BoardSecondsRemaining、PotContents、IsCooking、CanStartCook、CookRatio / CookProgress / PotWorkRequired / CookSecondsRemaining、Plate、PlateBoundCount、Mode；只發布 `PrepAreaChanged`）；`GameManager` 改索引迴圈、空元素記錯跳過；字串表新增 `ui.board.title` / `ui.pot.title` / `ui.plate.title` / `ui.pot.full`（技術文件 4.1 補 `ui.*` 命名）。7c code-reviewer 通過無必修，建議修（說明文字、重新初始化丟棄時警告、Start Cook 份數）交 gameflow 處理。
  - 7e 完成（2026/12/09，ui）：新增 `Runtime/UI/Unit/Unit_IngredientIcon`、`Unit_Board`、`Unit_PotArea`、`Runtime/UI/IngredientIconRow`（圖示池，依需要增長）、`UIReferenceCheck`（Setup 時記 `missing reference: <欄位>`）；`Unit_Fridge.Setup(iconCache, chainStation)`，按下當下即時讀 `CanEnqueue` 才 `TryTake`，每幀輪詢只用來切換變暗；`Unit_FridgeSlot` 加 `_image_Dim`；`View_Kitchen` 改 `[SerializeField]` 取三個 Unit、單一持有 `IngredientIconCache` 並在 OnDestroy Dispose（解掉 §6.5 冰箱 UI 小意見中的 `GetComponentInChildren` 與「停用中銷毀不 Dispose」兩條）。prefab 由使用者依組裝清單建立；**組好之前 Play 冰箱不會顯示**（`View_Kitchen` 缺 `_unit_Fridge`）。7f code-reviewer 通過無必修；建議修（`IngredientIconRow` 清空容器前檢查容器 / 參考 / prefab 是否為 asset，避免組錯時無聲刪物件）交 ui 處理。
  - 使用者定案（2026/12/09）：份數文字顯示 `CountedPortions/Capacity`（上限計數，與「鍋已滿」同標準；烹調中那一鍋不計入，開煮後可能顯示 `0/10`。若日後要含烹調中那一鍋，由站台新增查詢屬性，UI 不自行相加）；砧板閒置時隱藏進度條。
  - 7d / 7g 進度（2026/12/10）：使用者已在 Unity 編譯（新腳本 `.meta` 已產生）、場景掛好 `ProductionChainStation`（使用者另整理場景階層：新增 `Station`、`Core` 物件）並放進 `_managerList` 第 7 格，Play 時站台 Ready；`View_Kitchen.prefab` 的 `_unit_Fridge` 已拉。**使用者改決定（D3 修正）**：其餘 prefab 由 engine-programmer 寫 Editor 工具一鍵產生（`Unit_IngredientIcon`、`Unit_Board`、`Unit_PotArea`、`Unit_FridgeSlot` 加 `Image_Dim`、巢狀放進 `View_Kitchen` 並接好欄位），使用者執行選單後 Play 驗收。工具 `Scripts/Editor/Step7UiPrefabBuilder.cs`（選單 `Tools/Kitchen/Build Step 7 UI Prefabs`；`Game.Editor.asmdef` 加 `Game.View`、`Tomo.Framework.Runtime`、`Unity.TextMeshPro`、`UnityEngine.UI`；不呼叫 `SaveAssets` / `Refresh`）。使用者定案（2026/12/10）：字型以 **monospaced** 為準（技術文件 955 行原寫 proportional，已改）。
  - **Unity 驗收（2026/12/10）**：工具執行結果 `created=3, modified=2, errors=0`，場景未被標成已修改（`Kitchen.unity` 檔案未變）；新 prefab `Unit_IngredientIcon` / `Unit_Board` / `Unit_PotArea` 與 `.meta` 已產生，`View_Kitchen`（`_unit_Fridge` / `_unit_Board` / `_unit_PotArea`）、`Unit_FridgeSlot`（`_image_Dim`）欄位皆已接上。Play：左鍵取料 → 砧板（Enqueue 與敲擊）→ 入鍋、佇列依點擊順序，累計 10 份，Console 無 error / `missing reference` / TMP 缺字警告；使用者回報正常。除錯 Start Cook 補測（2026/12/13）：開煮 1 份與 3 份各一次，`CookStarted` → 烹調中敲擊加速 → `CookCompleted`，鍋清空、Console 無錯誤；使用者確認烹調進度條出現並推進、煮完鍋子圖示列清空與進度條收起。**碟子列未實測**（兩次烹調中砧板都沒有完成的份數），使用者定案留到 Step 8 碟子操作時一起驗。補註：ContextMenu 在元件標題列按右鍵 →「Debug ▸」子選單；Inspector 太窄時 ⋮ 鈕會被擠出畫面。程式 commit `ae36a73`，文件另開 commit `update docs for step 7`（2026/12/13）。
  - 延到 Step 8：懸停預覽組成、`FlavorSum` 定義字典（DefinitionManager 開放）、烹調中懸停 / 加入鍋中表現、加總條、M1 開煮結果、P3 / P8-b。鍋子區模式 Step 7 固定為烹調模式。
- 註：v0.1 列的「尚未 commit」項目（冰箱產線 Core、GameConfig、文件）皆已入庫（`d8a58e6` 等）。

---

## 5. 冰箱產線（已實作，重點）

- 兩條獨立產線（普通格、類別格），各自只倒數該類型最左上的空格；出現更左上的空格時倒數移過去，進度保留。
- 時間模型（使用者 T3 設計）：每條產線 `start`、`target`、`offset`（T18 結案：每條產線各一個 offset）；有效時間 `E = now + offset`；`E ≥ target` 即產出；多的時間帶到下一格（下一格 start = 上一格 target）。
- 時鐘回調（2026/12/04 定案）：小幅倒退等時間追上；讀檔時倒退 > 門檻 → `RestartCountdowns` + 防作弊旗標（Step 9 接線）。
- 產線全滿或停產時取消倒數、Tap 不累積；之後有空格時從當下的有效時間重新起算（閒置時間不折算）。
- 每次輸入讓每條正在倒數的產線 −TapSeconds（不受速度倍率影響）。
- Core 不讀時鐘：`Tick(now, level)` / `Tap(now, level)` / `Take(slot, now, level)` 由 Runtime 傳入 Unix 秒。三者都會先結算到 now。
- 點擊格子 = 一次輸入，Runtime 一律「先 Take、再 Tap」（同一個 now）。
- `Take` 回傳 `FridgeTakeResult { IngredientId, Produced }`，`Produced` 不為空時要先發布產出事件。
- 統計：`FridgeTapLedger`（總輸入次數、生涯實際減少秒數、最近輸入時間的環形緩衝）。
- 時長唯一來源：`FridgeParams.EffectiveIntervalSeconds(level)`（double）。
- `SystemRandomSource` 必須給種子。
- 整理（Organize）只作用於普通格。
- 選擇器 `IFridgeIngredientSelector` / `UniformIngredientSelector` 是 M4 保底與加權的擴充點；類別過濾目前用 `IngredientData.Categories`（資料還沒有 `type` 欄位）。
- 還沒有的 API：把食材放進格子（商店購買、轉換要用，M3）、記錄產出順序（自動出售要用，M4）。

---

## 6. 待決事項

### 6.1 等使用者回覆（已提問，尚未回答）
1. **P5**：開啟訂單時，砧板上與佇列中訂單用不到的食材改為「處理完放上碟子」（原 N7-② 是丟棄）。鍋中的照舊丟棄。建議採用。
2. **P9**：「訂單解鎖」每道菜每條路線另有獨立紀錄，不論是否已手動達成；指定風味第一次開出 SS 就算，至多一次。建議採用（嚴格照字面會讓親手解謎的人永遠拿不到獎勵）。
3. **T19 速度升級生效時機**：企劃書寫「從下一格開始」，程式是「倒數中途立即生效，保留已完成比例」。建議採程式做法。
4. **生涯累積減少時間的定義**：目前兩條產線同時倒數時敲 1 下算 2 秒。建議改成以「每次輸入」計算（1 下 = 1 秒）。**使用者 2026/12/05：維持現狀，類別格上線時再定**（M1 只有普通格，兩種口徑數字相同）。
5. **系統時鐘被往回調** — **已定案（2026/12/04）並完成 Core 零件（2026/12/05）**：視為作弊；local 做最基本偵測（倒退 > 門檻 60 秒時產線從當下重新倒數，記防作弊旗標），真正權威留給未來 server。企劃書 v0.9 已回寫。防作弊「視覺上限」（刀／鍋燒熱）記為企劃書待確認 **R1**（不在 M1）。讀檔接線、旗標存檔欄位於 Step 9 完成。

### 6.2 暫依建議（使用者若無異議即定案）
- **P1、P2、P7、P8-a 已於 2026/12/07 定案**（照建議；企劃書 v0.10、技術文件 v1.3 9.1.3）。其餘仍暫依建議：
- 企劃書 v0.8 第十一章 P1–P4、P6–P8、P10、P11（烹調中處理完的食材上碟、碟子跨鍋保留、預設模式記住上次、訂單模式固定烹調模式且優先取碟子、丟棄依售價補償、四處合計 ≤ 10 份、依處理完成當下的模式決定去向、累積 3/6/9 次訂單解鎖給天賦、類別格需該類型 ≥ 3 種食材）。

### 6.3 提案（待使用者挑選，不急）
- 企劃書 6.5 輸入加速天賦：A 爆擊（建議 prototype 只做這個，Could）、B Fever（建議當累積訂單解鎖獎勵，正式版）、C 連擊、D 回歸蓄能、E 節拍。
- 企劃書 3.1 保底方向：軟保底為主 + 連發抑制 + 極高硬門檻安全網，數值 M4 前用模擬決定。

### 6.4 技術文件 9.2 的待確認 T 系列
- 仍開放：T1、T2、T4、T6–T12、T15、T16（轉換產物放進類別不符的類別格）、T19（同 6.1 第 3 題；M3 速度升級上線前定）。
- **T18 已結案（2026/12/05）**：以實作為準（每條產線各一個 offset），企劃書 v0.9 已改寫。
- 原則：到各里程碑開工前，只挑出相關的幾題問使用者。

### 6.5 其他記錄
- 企劃確認項：食材 `rarity` 全填 1 是假設值。食材圖示規範已定案（2026/12/06，技術文件 4.1）：每種食材一張圖、`S_Ingredient_<Name>`、`Art/Sprites/Ingredients/Icon/`、群組 `Ingredient_Icon`；9 種新食材目前是工具產生的佔位圖。
- reviewer 留下的低優先建議：類別格產線最左上空格無食材時整條停住（M0 無類別格，不影響）；`DishRecord` 驗證可收緊（Rank 限 SS–C、Tier 上限）；`ParseStringTable` 可移到 Core；`ResetAll` 後需重接 ErrorReporter（已包在 CoreBootstrap，重新開局也要走同一入口）。
- Step 2 reviewer 留給後續步驟的事項：
  - **Step 3/4（使用者 2026/12/06 定案：按下就算，技術文件 v1.2 3.2）**：輸入服務在滑鼠按下時發 `InputTapped`（左、右、中鍵皆算，滾輪不算），冰箱格用 `IPointerDownHandler` 在按下時取料。Step 3 改寫既有 `Unit_Fridge` / `Unit_FridgeSlot` 改讀 `FridgeStation`、沿用現有 prefab（使用者 2026/12/06 決定），舊冰箱流程在 Step 5 前於背景照跑但不再顯示。背景：「先 Take、再 Tap」只在同一幀成立。UGUI `Button.onClick` 在放開時觸發；若輸入服務在按下時就發 `InputTapped`，會變成先 Tap、幾幀後才 Take（點在全滿冰箱上時這一下對冰箱無效）。方向：格子用 `IPointerDownHandler` 在按下時取料，或輸入服務在放開時才發。技術文件 3.2 只寫「滑鼠點擊」，未定按下或放開。
  - **Step 3**：`GetCountdownSlot` 在 NoIngredients 時回 -1；若 UI 要在目標格顯示「無法產出」，需另開查詢（Core 的 `GetCountdownSlot` 仍回傳目標格）。
  - **Step 9**：`last_active` 寫 `GameClock.Now`；防作弊旗標保留 `RewindSeconds` 與發生時間（大幅回調讓「先往後調拿離線產出再調回」幾乎沒有停產代價，需留資料供分析）；回調後時間追上時，輸入環形緩衝的舊紀錄會重新落入 60 秒時間窗、短暫偏高；`SaveData.LastActive` 是 long，門檻邊界有 < 1 秒誤差；接上 JSON 後補一個經過序列化的回調讀檔測試。
  - **可忽略 / 記錄**：開著遊戲讓系統睡眠時 `Stopwatch` 可能不走（下次啟動以離線結算補回）；元件停用不等於暫停；除錯 log 關閉時仍會組字串（僅 Editor / 開發版）；Runtime 事件順序尚無 PlayMode 自動化測試。
- Step 3/4 reviewer 留給後續步驟的事項（2026/12/06）：
  - **Step 7/8（2026/12/07 已定案：要吃到，先 Enqueue 再 Tap）**：`InputTapService` 在 Update（ExecutionOrder −1000）同步發 `InputTapped`，早於 EventSystem 處理 pointer down。冰箱延到 LateUpdate 才 Tap 所以不受影響；砧板 / 鍋子若在回呼裡直接 `+tap_power`，「同一下點擊在 UI 上開始的工作」（例：點食材讓砧板從 Idle 變 Working）吃不到這一下。要不要吃到、怎麼實作，Step 7 開工前問使用者。
  - **輸入邊界情況（記錄，暫不處理）**：Esc、Alt+Tab 的 Alt、Win 鍵、Steam overlay 的 Shift+Tab 都算一次輸入（日後有暫停選單時再定 Esc）；視窗重新取得焦點時按住的鍵可能多算一次；Editor 點 Game View 取得焦點那一下可能算；JIS 特有鍵（変換等）若不在 Input System `Key` 列舉內則不算；文字焦點只認 `TMP_InputField` / `InputField`；文字焦點判定假設 EventSystem 執行順序為 0（M1 無文字欄，暫不影響）。判定規則可用 `InputTestFixture` 補 PlayMode 測試（選做）。
  - **冰箱 UI 小意見（暫不改）**：`Unit_Bar` 預設停用，若啟用其數字會顯示 0/1（要顯示秒數需 FridgeStation 提供總時長 API，不在 UI 反推）；敲擊造成的進度在畫面上晚一幀（UI 在 Update 讀、冰箱在 LateUpdate Tap）；格子容器 104×140 寫死在 `View_Kitchen.prefab`，M3 擴格前改為隨欄列數調整；~~`View_Kitchen` 以 `GetComponentInChildren` 取 `Unit_Fridge`~~（Step 7 改 `[SerializeField]`）；~~`Unit_Fridge` 停用中銷毀時圖示快取不 Dispose~~（Step 7 改由 View 持有並在 OnDestroy Dispose）。
  - **TomoFramework（框架，非本專案資料夾）**：`UIManager.LoadUI` 以 UniTask `Preserve()` 共用載入中的 task，兩個呼叫者在載入完成前同時 await 會丟 `InvalidOperationException`（與 Step 3 圖示快取修掉的問題同類），需由框架維護者處理。
  - **食材佔位圖**：使用者 2026/12/06 決定由 engine-programmer 做 Editor 選單工具，一鍵替 `ingredients.json` 的每個 `sprite` address 產生 16×16 佔位圖並註冊 Addressables（正式美術直接覆寫同路徑的 `Icon/<address>.png`，GUID 與 entry 保留；若放到別處並註冊同一 address 會造成重複 address）；Editor 工具與 Editor asmdef 歸 engine-programmer（`Assets/Project/Scripts/Editor/`：`Game.Editor.asmdef`、`PlaceholderIngredientIconGenerator.cs`；選單 `Tools/Kitchen/Generate Placeholder Ingredient Icons`；圖放 `Art/Sprites/Ingredients/Icon/`（12/06 由 `Placeholder/` 改名，與舊三張圖統一）、註冊到群組 `Ingredient_Icon`；顏色依 id 雜湊取 12 色色盤，與食材本身無語意關係）。佔位圖 PPU 比照舊圖用 100（工具常數 `PixelsPerUnit`），**Step 11 切 PPU 16 時要一起改工具常數與已產生圖的匯入設定**。CLAUDE.md 的資料夾對照表尚未列 `Scripts/Editor/`（待使用者決定是否補）。

- Step 6 reviewer 與 agent 留給後續步驟的事項（2026/12/07）：
  - **Step 7（gameflow→ui）**：砧板站 Runtime 在同一下點擊**先 `Enqueue` 再 `Tap`**（LateUpdate 套用敲擊，同冰箱）；冰箱取料前先讀 `CanEnqueue`，否則 Take 成功、Enqueue 被拒會讓食材消失；每幀先看 `result.HasChanges` 再處理，迭代 `Changes` / `Queue` / `Plate` 用索引迴圈（Mono 上 foreach `IReadOnlyList` 會裝箱）；動畫以 `ChainChange.Time − now` 排程時夾到 ≤ 0；參數用 `GameConfig.ToChainParams()`；UI 顯示容量讀 `chain.Params`。`FlavorSum` 需要 `IReadOnlyDictionary<string, IngredientData>`，`DefinitionManager` 目前只公開 `TryGetIngredient`（要開放，gameflow）；加總只在鍋內 / 碟子 / 懸停目標改變時重算，不要每幀。EventBus 3.2 缺砧板佇列 / 鍋內容 / 剩餘上限的事件，冰箱格「鍋已滿」需知道上限：Step 7 前決定新增頻道（契約變更，core）或讓 UI 讀站台查詢 API。
  - **Step 7/8 待使用者決定**：①懸停預覽的組成——技術文件 5.3 A-3 寫「鍋內 + 砧板 / 佇列 + 懸停」，但備料模式、烹調中、D2 綁定時砧板 / 佇列上的會上碟不入鍋；②烹調中懸停冰箱食材或碟子時預覽以哪一鍋為準（game-designer 建議 A 停用預覽或 B 以下一鍋為基準；C 疊在煮中那鍋會誤導）；③烹調中「加入鍋中」按鈕的表現（建議比照「鍋已滿」給提示）；④加總條是否含砧板 / 佇列（Step 8）；⑤M1 開煮結果怎麼收（Step 8）。
  - **Step 9 待使用者決定**：①跨版本 `work_required` 改變時，存檔進度保留工作量（現行 Core：進度 ≥ WorkRequired 時下一次 Tick 完成並帶溢出）還是比例；②`chain_state` 缺漏或不合法（`ChainSnapshot` 拋 `ArgumentException`；v1 `ChainState` 沒有 `cooking`）視為存檔損毀還是重置為 `ChainSnapshot.Initial`。順序：讀檔 `Import(snapshot, now)` → `Tick(now)` → 發布；存檔 `Tick(now)` → 發布 → `Export()`；`order_remaining`（M4）不在快照內。`FlavorSum` 遇未知 id 會拋例外，讀檔流程要先剔除定義中不存在的 id。技術文件 4.4 補「!cooking 時 cook_progress 必為 0」。
  - **Step 7 審查與 agent 留給後續的事項（2026/12/09）**：
    - **M2 訂單取料**：在冰箱事件回呼裡巢狀 `TryTake` 時，`IngredientTaken` 排到該批事件之後才發，`CanEnqueue` 連讀兩次都會是 true——巢狀連取要用 `RemainingCapacity` 扣掉同批已取份數；`PrepAreaChanged` 可能在造成它的 `IngredientTaken` 之前送達後面的訂閱者（訂單取料檢查同時訂閱兩者時留意）。任何不經冰箱 UI 的取料路徑（除錯指令、訂單）都要自己先讀 `CanEnqueue`，否則食材遺失只留 LogError；可考慮 M4 改 Runtime 單一入口。
    - **Step 8**：碟子（備料區）取料由誰發布 `IngredientTaken`（技術文件 3.2 寫「冰箱 / 備料區」）；移除除錯 Start Cook；`DefinitionManager` 開放定義字典給 `FlavorSum`（gameflow）；碟子列顯示實測（Step 7 未測到）。
    - **Step 9**：`Import` / `SetParams` 不產生變化清單，要手動 +1 `ContentVersion`，`Import` 後補發 `PrepAreaChanged`；讀檔時剔除未知食材 id。
    - **記錄**：站台與 FridgeStation 都在 Awake 訂閱，若 GameObject 載入時為停用，Uninitialized 階段取料會無聲遺失、從未啟用就銷毀時訂閱殘留；`GameManager` 某個 manager 的 `Initialize` 拋例外時後續仍不會初始化；除錯 Start Cook 後上碟的份數會一直佔上限（Step 7 沒有碟子操作，重新 Play 才清）。
    - **字型 / TMP**：Fusion Pixel 兩份靜態圖集（monospaced / proportional）沒有半形空白 U+0020、`×`、缺字方框 `□`，無 fallback；`TMP Settings.asset` 的預設字型仍是 LiberationSans SDF（S16 未做），新建 TMP 物件要手動指定 `fusion-pixel-12px-monospaced-zh_hant`。重烤圖集補 ASCII 32–126、S16 改預設字型，待使用者決定時機。
  - **記錄（暫不處理）**：`StationProgress` / `StationCompletion` 為 public（可改 internal + InternalsVisibleTo）；舊 DTO `ChainState` 名稱易與模型混淆，Step 9 改名（如 `ChainStateData`）；GameConfig 的 Board / Pot 沒有公開唯讀屬性（調試面板需要時再補）；M3 升級方向（5.2：被動 ×1.12、敲擊 +2、自動敲擊）與存檔鍵 `board_speed` / `pot_speed` 的對應未定。

---

## 7. 下一步（依序）

**M1 已啟動；director 的完整執行計畫見 §9。** 目前進度與下一步：

1. ✅ Step 1–6 完成（見 §4.3）；Step 6 於 2026/12/08 Unity 驗收通過並 commit（`04b6791`）。
2. **Step 7 完成（2026/12/10，Unity 驗收通過；12/13 補測除錯 Start Cook 通過，碟子列留到 Step 8 驗；commit `ae36a73`）**：計畫、定案與驗收見 §4.3 Step 7。之後依 §9：Step 8（開工前先問 §9「Step 8」的待決項與 §6.5 Step 7/8 事項） 鍋子區（烹調/備料/提前烹調/預覽）→ Step 9 存檔 v2+遷移（含時鐘回調接線，見 §6.5）→ Step 10 飛行演出 → Step 11 Pixel Perfect。
3. 其他待辦：S16 TMP 字型（engine）；M1 尾端 S18 整合驗收（連續 Play 三次無重複 log、測試全綠、不壞檔前置檢查）。

---

## 8. 版本紀錄

| 版本 | 日期 | 內容 |
|---|---|---|
| v0.1 | 2026/11/12 | 初版：M0 進度、冰箱產線實作摘要、待決事項、下一步 |
| v0.2 | 2026/12/04 | 分支結構重整（main + M0/M1）；M1 Step 1（EventBus v1.0）commit `0d336bc`；換行定 LF（`.gitattributes`）；時鐘回調定案；新增 §9（director 的 M1 執行計畫） |
| v0.3 | 2026/12/05 | M1 Step 2 完成（`GameClock`、`FridgeStation`、時鐘回調 Core 零件、GameConfig 門檻）；Step 1 `.meta` 補齊；T18 結案、Q4 延後到類別格；`_managerList` 新增 FridgeStation（排最後，12/06 放進場景並 Play 確認初始化）；企劃書 v0.9、技術文件 v1.1；§6.5 記錄 Step 3/4/9 注意事項 |
| v0.4 | 2026/12/06 | M1 Step 3（冰箱 UI，改寫既有元件讀 `FridgeStation`）、Step 4（`InputTapService`）完成並經使用者 Play 驗收；點擊按下就算、滑鼠左右中鍵定案（技術文件 v1.2）；`Game.View` 加 Input System 參照；食材佔位圖 Editor 工具與 9 張佔位圖（群組 `Ingredient_Icon`）；`_managerList` 加 InputTapService；§6.5 記錄 Step 3/4 審查留給後續的事項。Step 5 移除舊 SO 冰箱流程（場景 `_managerList` 剩 6 格）；食材圖示統一（`S_Ingredient_<Name>`、`Icon/`、舊群組改名 `UI`，技術文件 4.1） |
| v0.6 | 2026/12/10 | M1 Step 7 砧板站 + 佇列：`ProductionChainStation`（查詢 API + `ContentVersion`，不新增事件頻道）、砧板 / 鍋子區最簡唯讀 UI、冰箱「鍋已滿」閘門與變暗、字串表 `ui.*`、`GameManager` 空元素檢查；prefab 改由 Editor 工具 `Step7UiPrefabBuilder` 產生；D1–D4、份數文字、砧板閒置隱藏進度條、字型以 monospaced 為準（技術文件 6.2 表格同步，v1.4）定案；§6.5 記錄 M2 / Step 8 / Step 9 事項與字型缺字 |
| v0.5 | 2026/12/07 | M1 Step 6 生產鏈 Core 模型（`Core/Chain/`、`StationParams` / `ProductionChainParams`、`FlavorSum`、GameConfig 砧板 / 鍋子參數）；P1/P2/P7/P8-a 與提前烹調剩餘食材、溢出進度、碟子排列、`chain_state` 欄位、調試面板改參數、烹調中碟子不可入鍋、先 Enqueue 再 Tap 定案（企劃書 v0.10、技術文件 v1.3）；§6.5 記錄 Step 7/8/9 事項；Step 5 commit 與 `_Recovery` 移出版控；交接補記（§2.1 回覆用繁中、§2.2 coretest 位置、§7 Step 6 驗收與 commit 的接手步驟）；12/08 Step 6 Unity 驗收通過 |

---

## 9. M1 執行計畫（director，2026/12/04）

**範圍**：把已完成的冰箱 Core（`FridgeState`）接上 Runtime/UI，鋪出整條手動生產鏈，最後存檔升 schema v2。評分屬 M2；M1 的「開煮/提前烹調」先收到佔位結果（見下方決策）。預算約 44h（冰箱 Core 已扣）。

| # | 步驟 | 負責 agent | 估時 | 依賴 |
|---|---|---|---|---|
| 1 | EventBus v1.0 契約（M1 子集）| core | 3h | — ✅ 已完成 `0d336bc` |
| 2 | 冰箱 Runtime 接線 + now 時間源 | gameflow | 4h | 1 ✅ 已完成（2026/12/05）|
| 3 | 冰箱 UI（3×4、進度條、點格取料）| ui | 5h | 2 ✅ 已完成（2026/12/06）|
| 4 | 全局輸入服務 `InputTapped` | gameflow | 2h | 1（可與 3 平行）✅ 已完成（2026/12/06）|
| 5 | 移除舊 SO 冰箱流程 | eng+gameflow+ui＋使用者（場景）| 2h | 2/3/4 ✅ 已完成（2026/12/06，含食材圖示統一，`aa2bfc3`）|
| 6 | 生產鏈 Core 模型（砧板佇列/鍋/備料，純 C#）| core（+eng 補 config）| 5h | 1（可與 2–5 平行）✅ 已完成（2026/12/07 審查三輪通過，12/08 Unity 驗收，`04b6791`）|
| 7 | 砧板站 + 佇列（Runtime+UI）| gameflow→ui | 5h | 4/6/3 ✅ 已完成（2026/12/10 驗收，12/13 補測，`ae36a73`）|
| 8 | 鍋子區：烹調/備料模式、碟子、提前烹調、鍋內加總+懸停預覽 | gameflow→ui | 7h | 7 |
| 9 | 存檔 schema v2 + v1→v2 遷移 | core→gameflow | 5h | 8 |
| 10 | 飛行演出（DOTween，純表現）| engine | 3h | 7/8（可與 9 平行）|
| 11 | Pixel Perfect（480×270、Upscale RT、PPU 16）| engine＋使用者（場景）| 3h | 全程可平行，UI 打磨前定 PPU |

**串行主幹**：1→2→3→7→8→9。**可平行**：4∥3、6∥2–5、10∥9、11 全程。Step 5 須在 2/3/4 後、7 前插入。M1 尾端做 S18 整合驗收。

**各步需使用者決定（到該步前問）**：
- **Step 2**（已全部定案 2026/12/05）：時鐘回調只做 Core 零件、讀檔接線留到 Step 9；Q4 延後到類別格；T18 以實作為準；FridgeStation 接在 `_managerList` 最後。
- **Step 3/4**（已定案 2026/12/06）：點擊時機 = 按下就算（取料與 `InputTapped` 都在按下時，§6.5）。
- **Step 6**（已定案 2026/12/07）：見 §4.3 Step 6。
- **Step 8**：P3、P8-b（§6.2 暫依建議，開工前向使用者確認；P1/P2/P7/P8-a 已於 12/07 定案）；**M1「開煮結果」如何收**（評分在 M2）——先「清鍋 + log 鍋內加總向量」當佔位，或 M1 尾端接最簡評分？影響 Step 8 烹調鈕/提前烹調與 Step 9 的 records 欄位。
- **Step 9**：T2（v1→v2 遷移細節：庫存超格折現、舊 records 補值等）。

**環境驗收通則（併入每步）**：無 batchmode → 請使用者切 Unity 重編、主 session 讀 `Editor.log` 抓 `error CS`；Core/測試步驟請使用者 Run All；互動步驟（3/7/8/10/11）請使用者 Play 目視；新檔 `.meta` 由 Unity 產生、不手寫，commit 前確認齊全；場景與刪檔由使用者在 Unity 操作；`Assets/_Recovery/` 不 commit；`git push` 放背景；每個程式步驟完成後交 code-reviewer。
