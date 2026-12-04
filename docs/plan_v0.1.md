# 放置廚房 — 跨 session 交接計畫 v0.1

- 日期：2026/11/12
- 分支：`develop/agent`（遠端 `origin/develop/agent`）
- 用途：每次開新 session 時，把這份檔案交給 Claude，它就能接著目前的進度工作。內容以「現在的狀態」和「下一步」為主；詳細規格請看下方列出的文件章節，這裡不重複。
- 更新規則：每完成一批工作（通常是一次 commit）就更新這份檔案。版號在有大幅變動時遞增（v0.2、v0.3…）。

---

## 1. 先讀這些

| 文件 | 內容 | 版本 |
|---|---|---|
| `CLAUDE.md` | 架構鐵律、資料夾負責人、工作流程、commit 規則 | — |
| `design/gdd.md` | 企劃書（設計意圖） | v0.8（2026/11/12） |
| `docs/technical-spec.md` | 技術文件（實作依據） | v1.0（2026/11/12，對應企劃書 v0.8） |
| 本檔 | 進度、待決事項、下一步 | v0.1 |

兩份文件衝突、或需求不明確時，停下來問使用者，不要自行決定（CLAUDE.md）。

---

## 2. 工作慣例（重要）

### 2.1 使用者的規則
- **commit 訊息一律簡短英文**，commit 前先把訊息給使用者確認，每次都要重新確認。不加 Co-Authored-By 等附加行。
- 使用者常要求把文件修改**併進既有的 `Add claude agent & spec` commit**（目前 hash `31d697c`），做法是改寫歷史再 `git push --force-with-lease`。每次都要先問。
- 工作流程：大型需求先交 director 出計畫 → 主 session 依計畫派給負責的 agent → 每個程式 agent 完成後交 code-reviewer → 計畫中「需要使用者決定」的項目先問。
- 各 agent 只改自己的資料夾（見 CLAUDE.md）。`docs/` 沒有指定負責人，由主 session 處理（可交給 general-purpose agent 同步）。

### 2.2 環境限制
- **Unity Editor 通常開著**，所以無法用 batchmode 編譯或跑測試。驗證流程是：請使用者切到 Unity 讓它重新編譯 → 主 session 讀 `%LOCALAPPDATA%\Unity\Editor\Editor.log` 檢查 `error CS` → 請使用者在 Test Runner 的 EditMode 按 Run All。
- 新增的 `.cs`、資料夾、資產，`.meta` 要等 Unity 匯入後自動產生，**agent 不手寫 `.meta`**；commit 前確認 `.meta` 都在。
- Core 的測試可以先在 repo 外的臨時 .NET 專案跑（core-programmer 建在 scratchpad 的 `coretest/coretest.csproj`，scratchpad 可能被清掉，不存在就重建）。那不是 Unity Mono，最後一定要在 Unity 再跑一次。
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
   │  ├─ Data/        FlavorVector、IngredientData、DishData、FloatRange、DishRoutes、Recipe、DishRecord、事件 payload、SaveData、FridgeParams
   │  ├─ Definitions/ DefinitionParser（食材 / 菜餚 JSON 解析與驗證）
   │  ├─ Events/      EventBus（11 個頻道、重入偵測、ErrorReporter、ResetAll）
   │  ├─ Fridge/      FridgeState（產線模型）、快照、選擇器
   │  ├─ Save/        SaveSerializer（schema v1）
   │  └─ Services/    IPlayerIdentity、LocalPlayerIdentity、IRandomSource、SystemRandomSource
   ├─ Tests/     Game.Core.Tests.asmdef（EditMode）
   └─ Runtime/   Game.View.asmdef（引用 Core、TomoFramework、UniTask、TMP、UGUI）
      ├─ Data/        GameConfig（SO）、舊 SO_IngredientList（待移除）
      ├─ System/      GameManager、DefinitionManager、CoreBootstrap、舊 IngredientManager / FridgeSlotManager、WindowManager
      └─ UI/          Unit_* / View_Kitchen（舊冰箱畫面）
Packages/com.tomo.framework/   submodule（TomoFramework），自動安裝器已含 Newtonsoft
```

- 場景 `Kitchen.unity` 的 GameManager `_managerList` 順序：AssetManager → UIManager → WindowManager → IngredientManager → FridgeSlotManager → DefinitionManager（使用者決定維持此順序；因此冰箱接線時**不能在 FridgeSlotManager 初始化時讀 DefinitionManager 的資料**，要等所有 manager 初始化完成後再讀）。
- `GameConfig.asset`：產線 30 秒、每級加成 0.05、tap 1 秒、最近輸入保存 600 筆、12 格（3 欄）、預設暱稱 Chef。
- 舊冰箱流程（`IngredientClient`、`FridgeSlot`、`SO_IngredientList`）仍在運作，尚未換成 `FridgeState`；舊程式有「新格子 1.05 倍速」的差一錯誤，新實作不沿用。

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
| S13a | 冰箱產線 Core（`FridgeState`，時間戳 + time_offset 模型） | **完成，審查通過，等 Unity 測試與 commit** |
| S13b / S14 | 冰箱 Runtime 接線 + UI（換掉舊冰箱流程） | 未開始（技術文件已把它列入 M1） |
| S15 | 移除舊 SO_IngredientList 流程 | 未開始（等 S13b/S14） |
| S16 | TMP 預設字型改 Fusion Pixel 12px（D8 已同意放 M0） | 未開始 |
| S17 | Pixel Perfect 設定（PPU 16、Upscale RT） | 延到 M1（D5） |
| S18 | 整合驗收 | 未開始 |

M0 判準「讀得到資料、印得出食材、EditMode 測試全綠」已達成；剩 S16、S18，以及跟著 M1 一起做的 S13b/S14/S15。

### 4.2 Commit 歷史（develop/agent）
```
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

### 4.3 尚未 commit 的變更（截至本檔撰寫時）
- 冰箱產線 Core：`Core/Fridge/*`、`Core/Data/FridgeParams.cs`、`Core/Services/IRandomSource.cs`、`SystemRandomSource.cs`，以及 4 個測試檔。
- `GameConfig.cs` / `.asset`（30 秒、tapSeconds、recentTapCapacity）。
- `design/gdd.md` v0.8、`docs/technical-spec.md` v1.0、本檔。

---

## 5. 冰箱產線（已實作，重點）

- 兩條獨立產線（普通格、類別格），各自只倒數該類型最左上的空格；出現更左上的空格時倒數移過去，進度保留。
- 時間模型（使用者 T3 設計）：每條產線 `start`、`target`、`offset`；有效時間 `E = now + offset`；`E ≥ target` 即產出；多的時間帶到下一格（下一格 start = 上一格 target）。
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
4. **生涯累積減少時間的定義**：目前兩條產線同時倒數時敲 1 下算 2 秒。建議改成以「每次輸入」計算（1 下 = 1 秒）。
5. **系統時鐘被往回調**：目前倒數暫停到時間追上。建議偵測到明顯倒退（例如 > 1 分鐘）時，這一格從當下重新倒數，並記入防作弊資料。

### 6.2 暫依建議（使用者若無異議即定案）
- 企劃書 v0.8 第十一章 P1–P4、P6–P8、P10、P11（烹調中處理完的食材上碟、碟子跨鍋保留、預設模式記住上次、訂單模式固定烹調模式且優先取碟子、丟棄依售價補償、四處合計 ≤ 10 份、依處理完成當下的模式決定去向、累積 3/6/9 次訂單解鎖給天賦、類別格需該類型 ≥ 3 種食材）。

### 6.3 提案（待使用者挑選，不急）
- 企劃書 6.5 輸入加速天賦：A 爆擊（建議 prototype 只做這個，Could）、B Fever（建議當累積訂單解鎖獎勵，正式版）、C 連擊、D 回歸蓄能、E 節拍。
- 企劃書 3.1 保底方向：軟保底為主 + 連發抑制 + 極高硬門檻安全網，數值 M4 前用模擬決定。

### 6.4 技術文件 9.2 的待確認 T 系列
- 仍開放：T1、T2、T4、T6–T12、T15、T16（轉換產物放進類別不符的類別格）、T18（offset 每條產線 vs 全冰箱共用；行為等價，預設維持每條產線）、T19（同 6.1 第 3 題）。
- 原則：到各里程碑開工前，只挑出相關的幾題問使用者。

### 6.5 其他記錄
- 企劃確認項：食材 `rarity` 全填 1、食材圖示 address `S_Ingredient_<Name>` 都是假設值；9 種新食材都還沒有圖（缺圖顯示佔位色塊）。
- reviewer 留下的低優先建議：類別格產線最左上空格無食材時整條停住（M0 無類別格，不影響）；`DishRecord` 驗證可收緊（Rank 限 SS–C、Tier 上限）；`ParseStringTable` 可移到 Core；`ResetAll` 後需重接 ErrorReporter（已包在 CoreBootstrap，重新開局也要走同一入口）。

---

## 7. 下一步（依序）

1. 使用者在 Unity 產生新檔案的 `.meta` 並跑 EditMode Run All → commit 冰箱產線、GameConfig、文件、本檔（訊息先確認）→ push。
2. 收集 6.1 的 5 題答案，回寫企劃書（game-designer）與技術文件，並依答案調整 `FridgeState`（T19、統計定義、時鐘倒退）。
3. S16：TMP 預設字型（engine-programmer）。
4. 進入 M1（11/16 起）：先請 director 依技術文件 v1.0 重排 M1 執行計畫並重估工時，再依序做：冰箱 Runtime 接線 + UI（S13b/S14，接上 `FridgeState`、產線事件、`now` 時間來源）→ 移除舊 SO 流程（S15）→ 全局輸入 → 砧板與佇列 → 鍋子區烹調/備料模式 → 存檔 schema v2 與 v1 遷移 → 飛行演出 → Pixel Perfect（S17）。
5. M1 結束前做 S18 等級的整合驗收（連續 Play 三次無重複 log、測試全綠、30 分鐘不壞檔的前置檢查）。

---

## 8. 版本紀錄

| 版本 | 日期 | 內容 |
|---|---|---|
| v0.1 | 2026/11/12 | 初版：M0 進度、冰箱產線實作摘要、待決事項、下一步 |
