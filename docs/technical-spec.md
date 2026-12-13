# 放置廚房 Prototype 技術文件

- 版本:v1.4(對應企劃書 v0.10)
- 日期:2026/12/10
- 定位:本文件把企劃書轉換成「可以動手做」的工程規格,包含資料模型、演算法、實作方式與 13 週里程碑。標示 **[Q?]** 的項目為待決策設計問題,彙整於第九章(含已定案紀錄)。
- **標示方式(v1.0)**:
  - 取代舊定案者註記「(2026/11/11 改版取代 …)」或「(2026/11/12 改版取代 …)」。
  - 「**暫依建議(P#)**」:沿用企劃書 v0.8 的標示——使用者尚未決定、正文先依企劃書建議撰寫的細節(P1~P11),**不是定案**;使用者回答後改寫(P1、P2、P7、P8-a 已於 2026/12/07 定案,見 9.1.3)。
  - 「**提案**」:企劃書中尚未採用的方案(6.5 輸入加速天賦、3.1 保底設計方向),本文件只列於 9.2,不寫規格。
  - 「**待確認**」:企劃書未定、本文件實作需要的細節,彙整於 9.2(T#)。
- **實作現況**:冰箱產線 Core(`Core/Fridge/`、`FridgeParams`、時鐘回調偵測 `ClockRollbackDetector`)已實作,5.1 / 3.3 描述的是實作;事件契約(3.2)M1 子集已建頻道(M1 Step 1),**冰箱事件的 Runtime 發布端已實作**(`Runtime/Stations/FridgeStation`、`now` 時間源 `Runtime/System/GameClock`,M1 Step 2);**冰箱 UI 與全局輸入服務已實作**(`Runtime/UI/Unit/Unit_Fridge`、`Runtime/System/InputTapService`,M1 Step 3/4),舊 SO 冰箱流程已移除(M1 Step 5);**生產鏈 Core 模型已實作**(`Core/Chain/`:`ProductionChainState`、`StationProgress`、`ChainSnapshot`,`StationParams` / `ProductionChainParams`、`FlavorSum`;參數由 `GameConfig.ToChainParams()` 提供,M1 Step 6),5.2 的數值規則與 4.4 `chain_state` 欄位描述的是實作;砧板 / 鍋子的 Runtime 與 UI、其餘發布端與存檔 schema v2(4.3/4.4)**尚未實作**。

## 版本紀錄

| 版本 | 日期 | 主要變更 |
|---|---|---|
| v0.1 | 2026/07/03 | 初版:全系統規格、里程碑、待決策清單 |
| v0.2 | 2026/07/03 | 三項核心決策定案:引擎 Unity + C#(第二章改寫)、配方組成分段方案(5.3:手動配方盤 M1 + 自動重複 M4)、Steam 改為四個預留接口(新增 5.11);里程碑工時重排;新增 Q9 |
| v0.3 | 2026/07/03 | 核心流程定案為「冰箱訂單制」(5.3 全面改寫):提前烹調採甲界線(鍋內為準)、手動等按/自動重複自動開煮;倉庫與冰箱庫存合併為同一實體;新增訂單加權(5.1);Q7/Q8/Q9 全數結案;M1 +2h、M5 -2h |
| v0.4 | 2026/07/03 | 字型定案:單一 Fusion Pixel 12px(OFL-1.1 可商用),新增 6.4 TMP 設定指南;新增 7.1 現況對齊與 M0 缺項補課排程;字型風險解除 |
| v0.5 | 2026/07/05 | 計分系統全參數定案回寫(對應企劃書 v0.5):主導門檻 1.35 / cap 10 / 幫襯 0.45 / 衰減 0.6 / 超標懲罰入 M2 / 均衡開根號+2.5~6.5;鍋容量 10 成為訂單上限;起始食材 9 種(企劃書附錄 A);Q3/Q5/Q6 結案、新增 Q10/Q11;5.10 模擬工具已到位並註記移植口徑 |
| v0.6 | 2026/07/05 | 補齊實作層缺口:新增 2.3 專案結構與版控、3.2 EventBus 事件契約、3.3 核心介面草圖、6.5 解析度與像素完美(480×270)、5.10 首發測試清單與黃金對拍、附錄 B 起始資料表(9 食材定案 + 3 菜餚含 2 草案);補兩條邊角規則:錨定多重命中 tiebreak(5.4.1)、均衡系需 ≥2 active 軸(5.4.4) |
| v0.8 | 2026/11/08 | 冰箱定案(11/10):初始容量 12(3×4)、速度等級改用付費升級 fridge_speed 且 0 級 = 1.0 倍(5.1)、讀檔補值規則(5.7)、4.4 範例容量改 12;M0 決策回寫(11/09):渲染改記 URP 內建 PixelPerfectCamera(2.1)、EventBus 重入=bug 不派發並回報(3.2)、3.3 定義型別改 sealed class + FloatRange、4.1/4.2 `name`→`name_key` 在地化 key 與字串表、`sprite`=Addressables address、6.5 設定延至 M1、M0 列改 JSON;定義資料格式定案:食材 / 菜餚改為外部 JSON(2.1、2.3、3.3、第四章、5.4.4),GameConfig 維持 SO;2.3 專案結構改為沿用既有 `Assets/Project/`(Core/Tests 置於 Scripts/ 下、Runtime 為 View);commit 規則改為簡短英文並先確認;時程重排:第 1 週改為 11/09 起算,第七章里程碑表加註日期、新增 7.2(假期風險、M0 搬遷 +4h、Enter Play Mode 下 static 重置規則);範圍與工時不變 |
| v0.7 | 2026/07/05 | Q10(均衡系詞綴 = 速度/金幣二擇一)、Q11(圖鑑顯示鎖定圖示)定案;**設計待決策清單歸零**,9.2 收斂為數值起測值追蹤原則 |
| v0.9 | 2026/11/11 | 同步企劃書 v0.7(冰箱與訂單改版,N1~N13):冰箱改為 12 格庫存 + 普通格/類別格兩條產線(5.1,每個 60 秒、輸入 −1 秒、左上優先、倒數帶進度跟隨、整理格子);**全局加速取代 Q7**(5.2);核心流程改為手動 + 訂單並存(5.3 全面改寫:砧板佇列、懸停預覽、菜餚解鎖、固定口味/指定風味、即時取料、互斥與暫停、自動出售設定、開啟訂單提示、溢出盤);EventBus 契約改版(3.2,新增輸入/取料/解鎖/暫停/自動出售/整理等事件);3.3 新增產線狀態機與指定風味組合生成;食材新增 `type` 欄位(4.1、B.1);DishRecord 加食材組合與來源、存檔 schema 升 v2 並需寫 v1 migration(4.3/4.4);讀檔補值改為格子陣列(5.7);離線改為依產線填滿空格(5.7);經濟改寫(5.8:容量 12、擴格只增容量、類別格以 +100% 產能定價、C 級售價檢查);調試面板新增項(5.10);MoSCoW 與里程碑依企劃書第十章重排(M1 工時待重估);第九章新增 v0.7 決策對照與待確認清單(含 N14) |
| v1.0 | 2026/11/12 | 同步企劃書 v0.8 並對齊冰箱 Core 實作:產線基礎秒數 60 → **30 秒**;倒數改為時間戳 + `time_offset` 模型、超出時間帶到下一格(T3 結案),5.1 / 3.3 改寫為已實作的 `FridgeState`(`Tick` / `Tap` / `Take` 回傳結果、Core 不讀時鐘、`FridgeTapLedger` 輸入統計、`FridgeSnapshot` 匯出入、`IFridgeIngredientSelector`);保底兩條產線分開(T5 結案,數值於 M4 前以模擬設計);整理只作用於普通格(T16 整理部分結案);T17 結案(自然平衡 + P11 暫依建議);**取消溢出盤與「退回冰箱」**,改為鍋子區烹調/備料模式與碟子(5.3,P1~P8 暫依建議);N14 定案:「達成 / 訂單解鎖」用語、每次訂單解鎖給獎、累積獎勵(P9、P10 暫依建議),圖鑑標記改「手動最佳 / 訂單最佳」;3.2 事件契約改版(備料區、訂單解鎖;移除溢出盤 / 退回);存檔 schema v2 改為快照欄位(每條產線 has_countdown / start / target / offset、依來源的輸入統計)、碟子、鍋子區模式、訂單解鎖紀錄;離線改由快照自然結算(T14 結案);5.8 擴格定價錨點更新;MoSCoW / 里程碑依企劃書 v0.8 第十章;9.2 新增 T18、T19(企劃書與實作的兩處差異)並整理待確認清單 |
| v1.1 | 2026/12/05 | 同步企劃書 v0.9 與 M1 Step 1–2:**T18 結案**(以實作為準:每條產線各一個 `time_offset`,企劃書 3.1 已改寫);**系統時鐘被往回調定案**(2026/12/04):倒退超過門檻(`GameConfig.ClockRollbackThresholdSeconds`,起測 60 秒)時產線從當下重新倒數並記防作弊旗標,小幅倒退照舊等時間追上,權威判定留給未來伺服器——Core 新增 `FridgeState.RestartCountdowns` 與 `ClockRollbackDetector`(5.1、5.7),讀檔時呼叫(M1 Step 9);第三章「時間來源」補同一幀同一個 `now`;`FridgeTapLedger` 的「生涯累積減少時間」口徑延後到類別格上線時再定(Q4);新增 9.1.3 |
| v1.2 | 2026/12/06 | 4.1 食材圖示規範(每種食材一張圖、`S_Ingredient_<Name>`、`Art/Sprites/Ingredients/Icon/`、群組 `Ingredient_Icon`、佔位圖工具;舊群組改名 `UI`);3.2 `InputTapped`:滑鼠點擊以「按下瞬間」計(左、右、中鍵皆算,滾輪不算),會改狀態的 UI 點擊(冰箱格取料)也在按下時生效,確保同一幀先 Take 再 Tap(M1 Step 3/4 前定案);9.1.3 補一列 |
| v1.3 | 2026/12/07 | M1 Step 6 前定案(9.1.3):**P1、P2、P7、P8-a 結案**(照建議);提前烹調時開煮當下已在砧板 / 佇列的食材即使鍋先煮完也一律上碟(同刻同時完成時砧板先結算);砧板完成時多出的進度(被動與敲擊)帶到下一份,佇列空則不保留、鍋煮完多出的丟棄;碟子為緊密清單;4.4 `chain_state` 欄位改版(`board_item`、`cooking`、`board_plate_bound`,進度改用工作量單位);同日追加:烹調中碟子不能入鍋、調試面板調小容量 / 改工作量的處理、Step 7 同一下點擊先排入砧板再套用敲擊;5.2 改寫為時間點模型(對齊 Core 實作) |
| v1.4 | 2026/12/10 | M1 Step 7:字型以 **monospaced** 為準(6.2 表格,原寫 proportional);4.1 新增 UI 字串 key 命名 `ui.<區塊>.<元素>`,並註明 Fusion Pixel 靜態圖集缺半形空白與 `×` |

---

## 一、開發資源與範圍決策

### 1.1 時間預算

| 項目 | 數值 |
|---|---|
| 平日 | 5 天 × 1.5 小時 = 7.5 小時/週 |
| 假日 | 2 天 × 4 小時 = 8 小時/週 |
| 每週合計 | 15.5 小時 |
| 3 個月(13 週)理論值 | 約 200 小時 |
| 扣除請假/卡關/雜務(15%) | **實際可用約 170 小時** |

### 1.2 Prototype 的驗證目標(做什麼、為什麼做)

Prototype 不是縮小版正式產品,而是回答三個問題的最小可玩版本:

1. **敲擊手感**:Bongo Cat 式按鍵加速(全局加速:每一下同時推動冰箱產線+砧板+鍋子),玩起來爽不爽?「點擊取料」與「敲擊加速」混在一起時手感是否仍然清楚?鍋子區兩張桌子(烹調/備料模式)的切換是否干擾敲擊節奏?
2. **風味路線系統**:「實驗 → 發現錨定食材 → 挑路線衝 SS」這條樂趣鏈成不成立?
3. **經濟循環**:賣菜 → 升級 → 產得更快更好,循環有沒有推進感?

**明確不驗證**:Steam 線上功能、內容量(菜色數)、美術完成度、長線留存。

### 1.3 範圍劃分(MoSCoW)

| 等級 | 內容 | 工時估計 |
|---|---|---|
| **Must(必做)** | 核心生產鏈(冰箱 12 格 + 普通格產線含 `time_offset` 倒數 + 手動點擊取料與砧板佇列 + 鍋子區烹調/備料模式 + 提前烹調 + 飛行演出)、全局按鍵加速、評分系統全套(錨定+路線+Rank,含鍋內加總與懸停預覽)、完成彈窗、菜餚紀錄+Tier/詞綴浮動值(含食材組合與來源)、貨幣+出售+基礎升級、本地存檔 | ~110h(待重估) |
| **Should(盡量做)** | 圖鑑(含手動最佳/訂單最佳標記)、展示欄被動加成、食材商店(含缺料直購)、擴格、整理普通格、生成修飾層(保底依 M4 前的數值設計)、數值調試面板、**訂單(菜餚解鎖 + 固定口味 + 自動連續製作 + 自動出售設定 + 開啟訂單提示)** | ~40h(待重估) |
| **Could(有餘裕才做)** | 冰箱類別格(= 類別格產線,最簡版)、食材轉換、離線產出(依產線把空格填滿)、**訂單指定風味**(含訂單解鎖獎勵與累積獎勵)、輸入天賦「爆擊」(企劃書 6.5 提案,**僅在使用者採用後**才列入) | ~20h(待重估) |
| **Won't(prototype 不做)** | Steamworks runtime 整合(改做 5.11 預留接口)、路線專精稀有食材解鎖、賽季重洗、多條訂單並行與離線代煮、訂單模式的跨批次流水線、輸入天賦 B~E(企劃書 6.5 提案)、吉祥物與正式美術、音效配樂(最多放 2~3 個免費音效) | — |
| **暫不採用(非延後)** | 冰箱「指定格」(企劃書 3.1:破壞成本階梯、消滅隨機樂趣;僅在實測證明中後期掌控力不足時重新評估) | — |

> **分級依企劃書 v0.8 第十章**(N12,2026/11/11 定案;v0.8 增補項依 2026/11/12 定案與提案填寫)。M1 範圍比 v0.8 技術文件增加(產線、`time_offset` 倒數、佇列、烹調/備料模式、飛行演出、懸停預覽、全局加速),Should 新增訂單整套,各級工時為舊值,**待開發端重估**(見第七章)。

> **Steam 處理方式(已定案)**:Steamworks runtime 整合(含測試 App ID 申請、雲端同步除錯)保守估 25~40 小時,且驗證不了 1.2 的任何一個問題,全數移出;改以四個零相依的預留接口(見 5.11,合計約 4 小時)保住正式版的接線路徑。製作者名稱由 IPlayerIdentity 提供本地暱稱。

---

## 二、技術選型(已定案:Unity + C#)

### 2.1 環境與套件

| 項目 | 決策 |
|---|---|
| 引擎版本 | Unity 2022.3 LTS 或 Unity 6 LTS(擇一後鎖版,prototype 期間不升版) |
| 渲染 | **URP 17.3**(專案現況);使用 URP 內建 `PixelPerfectCamera` 處理整數縮放與格線對齊,**不安裝** `com.unity.2d.pixel-perfect`(該套件屬內建管線) |
| 定義資料 | 食材 / 菜餚表:**外部 JSON**(`Assets/Project/Data/`,2026/11/09 定案);全域常數:ScriptableObject `GameConfig`(集中一份,供調試面板即時調整) |
| 存檔序列化 | **Newtonsoft.Json**(官方套件 `com.unity.nuget.newtonsoft-json`)——內建 JsonUtility 不支援 Dictionary,而存檔的圖鑑/製作次數/固定口味/stats 都是字典 |
| 補間動畫 | DOTween 免費版(食材飛行軌跡、UI 彈跳 juice) |
| 測試 | Unity Test Framework(NUnit),核心規則層以 EditMode 測試覆蓋 |
| Steam(正式版) | Steamworks.NET 或 Facepunch.Steamworks;prototype 完全不引入(見 5.11) |

### 2.2 架構原則:核心規則層與引擎脫鉤

評分、生成、經濟計算全部寫成**不繼承 MonoBehaviour 的純 C# 類別**,以 asmdef 拆成 `Game.Core`(規則)與 `Game.View`(場景/UI),View 單向依賴 Core:

- Core 可直接以 NUnit 寫單元測試與蒙地卡羅模擬(見 5.10),平衡數值不用開遊戲手玩幾百次。
- 5.11 的 Steam 預留接口天然落在 Core 邊界上,正式版接線不觸碰玩法程式碼。

### 2.3 專案結構與版本控制

```
Assets/Project/                 # 沿用既有結構(2026/11/08 定案,不另建 _Project)
├─ Art/                         # Animations、Fonts(Fusion Pixel 12px + TMP Asset + LICENSE)、Materials、Sprites
├─ Data/                        # 定義資料 JSON:ingredients.json / dishes.json(Addressables 載入)
├─ Prefabs/UI/                  # Unit/、View/
├─ Scenes/
└─ Scripts/
   ├─ Core/                     # Game.Core.asmdef(noEngineReferences)—— 純 C# 規則層
   │  ├─ Data/                  #   FlavorVector、IngredientData、DishData、DishRecord、SaveData
   │  ├─ Scoring/               #   評分純函式(5.4)
   │  ├─ Fridge/                #   【已實作】FridgeState(格子 + 兩條產線 + time_offset)、FridgeTapLedger、快照、
   │  │                         #   IFridgeIngredientSelector / UniformIngredientSelector(5.1)
   │  ├─ Generation/            #   保底 / 需求 / 訂單加權選擇器(M4,包裝 IFridgeIngredientSelector)、指定風味組合生成(5.3)
   │  ├─ Orders/                #   訂單:解鎖、固定口味取料、自動出售判定、開啟訂單判定、訂單解鎖(5.3、5.6)
   │  ├─ Economy/               #   售價 / 成本曲線 / 階梯檢查(5.8)
   │  └─ Services/              #   IPlayerIdentity、IRandomSource、StatsService、KitchenScore(5.11)
   ├─ Tests/                    # Game.Core.Tests.asmdef —— EditMode 測試(5.10)
   └─ Runtime/                  # Game.View.asmdef —— 引用 Core
      ├─ Data/                  #   GameConfig(ScriptableObject)
      ├─ System/                #   GameManager、DefinitionManager(定義資料載入)等 manager(TomoFramework Singleton)、CoreBootstrap
      ├─ Stations/              #   冰箱 / 砧板 / 鍋 MonoBehaviour 與生產鏈控制器
      ├─ UI/                    #   Unit/、View/:訂單、彈窗、圖鑑、商店、層架、HUD、調試面板
      └─ Fx/                    #   飛行 Tween、按鍵 juice
```

- 依賴方向:`Tests → Core`、`View → Core`;**Core 不引用 View,也不依賴 ScriptableObject**。食材 / 菜餚 JSON 由 View 以 Addressables 載入為字串,交給 Core 以 Newtonsoft.Json 解析成純資料(`IngredientData` 等);`GameConfig` 為 View 側 SO,依用途各以一個轉換方法產出 Core 參數(如 `ToFridgeParams()`、`CreateIdentity()`)——同一份 JSON 可直接供 Python 模擬讀取,5.10 的黃金對拍測試因此可行。
- 版本控制:git + Unity 官方 `.gitignore`;Project Settings 設 Visible Meta Files、Asset Serialization = Force Text。commit 訊息使用簡短英文,commit 前先經使用者確認(見 CLAUDE.md)。

---

## 三、系統架構總覽

```mermaid
flowchart TB
    subgraph DATA["資料層"]
        DB[("DataDB<br/>食材/菜餚定義 JSON")]
        SAVE[("SaveManager<br/>本地存檔 JSON")]
    end
    subgraph CORE["核心規則層(純函式,可單元測試)"]
        GEN["食材選擇器<br/>均勻抽選+類別過濾(+M4 保底/加權)"]
        LINE["FridgeState<br/>格子/兩條產線/time_offset/輸入統計"]
        ORDER["Orders<br/>解鎖/固定口味/指定風味組合"]
        SCORE["Scoring<br/>錨定/分類/計分/Rank"]
        AFFIX["AffixGen<br/>Tier+浮動詞綴"]
        ECON["Economy<br/>售價/升級成本/階梯檢查"]
    end
    subgraph VIEW["表現層(引擎場景)"]
        KITCHEN["廚房主場景"]
        ST["工作站節點<br/>冰箱/砧板/鍋子"]
        UI["UI 層<br/>彈窗/圖鑑/商店/層架/調試面板"]
    end
    BUS{{"EventBus<br/>全域訊號(輸入加速/食材產出/取料/備料/成菜/解鎖/金幣變動)"}}

    DB --> GEN
    GEN --> LINE
    DB --> SCORE
    CORE <--> BUS
    VIEW <--> BUS
    SAVE <--> BUS
```

- **EventBus**(static C# event 集線器,或單例 SignalHub):所有跨系統溝通走事件,避免節點互相抓引用。例:`dish_completed(record)` 同時被「彈窗 UI」「圖鑑」「經濟」「存檔」訂閱。
- **邏輯與動畫分離**:食材「飛行」只是表現層 Tween,動畫壞了不影響數值正確。邏輯轉移點的定義:冰箱 → 砧板於**點擊取料(手動)或訂單取料的瞬間**即邏輯離開冰箱、進入砧板佇列,格子立刻空出並由產線依左上優先補位(企劃書 3.2:佇列中的食材視同「已離開冰箱」;2026/11/11 改版取代「動畫抵達瞬間轉移」);砧板 → 鍋子區於**砧板處理完成瞬間**即邏輯入鍋或上碟(依當下鍋子區模式;烹調中與提前烹調的例外一律上碟,見 5.2;落鍋/落碟飛行僅為表現)——確保提前烹調「鍋內為準」(5.3)視覺與邏輯一致,不會出現「快進鍋卻折返」的怪象。食材「冰箱 → 砧板 → 鍋子(或碟子)」的飛行演出在任何模式下都保留(企劃書 3.3,已定案 2026/11/12)。
- **時間來源**:Core 不讀時鐘。所有與時間有關的 Core 呼叫(冰箱 `Tick` / `Tap` / `Take`)都由 Runtime 傳入 `now` = **Unix 秒**(double);建議實作為「session 開始時的 Unix 秒 + 單調計時器經過秒數」,同時兼顧單調與跨 session 一致,離線時間因此自然生效(5.1、5.7)。**同一幀內回傳同一個 `now`**(M1 Step 2),因此不論腳本執行順序,同一幀的 `Take` 與 `Tap` 都落在同一個時間點(5.1「先 Take、再 Tap」)。同一個 session 內 `now` 不會倒退,使用者中途改系統時鐘不影響;**系統時鐘被往回調只會在讀檔時、以存檔記錄的時間與當下比對發現**(5.7,2026/12/04 定案)。

### 3.1 核心迴圈資料流

```mermaid
flowchart LR
    IN(["任意鍵/點擊<br/>全局加速"]) -. −1 秒 .-> FR
    IN -. tap_power .-> BD
    IN -. tap_power .-> PT
    FR["冰箱 12 格(=庫存)<br/>普通格/類別格兩條產線"] --> MAN["手動:點擊取料<br/>(砧板佇列)"]
    FR --> ORD["訂單:即時取料<br/>(固定口味/指定風味,5.3)"]
    MAN --> BD["砧板<br/>逐份處理"]
    ORD --> BD
    BD -- 烹調模式 --> PT["鍋子<br/>集料 → 烹調"]
    BD -- "備料模式 / 烹調中(P1)" --> PL["備料區(碟子)<br/>加入鍋中 / 丟棄"]
    PL --> PT
    PL -. 丟棄:售價補償(P6) .-> SELL2
    PT --> SC["評分/Rank"]
    SC --> REC["菜餚紀錄(含組合/來源)<br/>圖鑑 / 菜餚解鎖"]
    REC -. 解鎖訂單 .-> ORD
    REC --> SHELF["展示欄<br/>被動加成"]
    REC --> SELL["出售 → 金幣"]
    FR --> SELL2["賣食材 → 金幣"]
    SELL --> UP["升級/商店/格子擴充"]
    SELL2 --> UP
    UP --> FR
    SHELF -. 加成 .-> FR
    SHELF -. 加成 .-> BD
    SHELF -. 加成 .-> PT
```

### 3.2 EventBus 事件契約

跨系統事件全數列於此;工作站內部狀態(進度值等)不進 Bus。兩條鐵律:payload 只帶可序列化資料、不帶物件引用;訂閱回呼內禁止再發布同名事件(防環)。

**重入處理(2026/11/09 定案)**:同名事件在派發中再次發布視為 bug——所有建置版本皆偵測,**不派發**該次巢狀發布(防無限迴圈),並經 `EventBus` 的錯誤回報掛點回報(事件名稱 + 呼叫堆疊)。Core 不呼叫 `Debug`,由 View 啟動時把掛點接到 `Debug.LogError`;EditMode 測試須驗證「未派發 + 有回報」。

> **v1.0 契約(2026/11/12),Runtime 發布端尚未實作**:下表依企劃書 v0.8 改版(v0.9 契約的溢出盤 / 退回事件已移除)。M0 已實作的 v0.8 payload(`InventoryChangedPayload`、以 `Recipe` 為內容的 `OrderConfirmed`、`OrderState` 列舉等)屬舊契約,於 M1 依下表替換;標「新」者為 v0.9 起新增。冰箱 Core(`FridgeState`)**不直接發 EventBus**:`Tick` / `Tap` / `Take` / `Organize` 回傳結果,由 Runtime 依回傳內容發布下表的冰箱事件(5.1)。

| 事件 | payload | 發布者 | 主要訂閱者 |
|---|---|---|---|
| `InputTapped`(新) | —(一次有效玩家輸入) | 輸入服務(View) | 冰箱(Runtime 以 `now` 呼叫 `FridgeState.Tap`:每條倒數中產線 −1 秒,並記入輸入統計)、砧板、鍋子(各 +`tap_power`)、Fx(按鍵 juice) |
| `GoldChanged` | 新值、增減量 | Economy | HUD、商店按鈕狀態 |
| `FridgeSlotChanged`(取代 `InventoryChanged`) | slotIndex、ingredientId(null = 空格)、原因(產出/取用/出售/轉換/購買/整理/自動出售) | 冰箱(Runtime) | 冰箱 UI、訂單取料檢查、SaveManager |
| `IngredientGenerated` | 產線(normal/category)、slotIndex、ingredientId(= `FridgeProduction`) | 冰箱(Runtime,依 `Tick` / `Tap` 回傳) | 冰箱 UI、訂單取料檢查 |
| `FridgeLineStateChanged`(新) | 產線、狀態(`FridgeLineStatus`:Counting / NoSlots / Full / NoIngredients)、倒數格 slotIndex(-1 = 無) | 冰箱(Runtime) | 冰箱 UI(計時圖示只畫在倒數格) |
| `SlotsOrganized`(新) | 移動清單(`FridgeSlotMove`) | 冰箱(整理鈕,只整理普通格) | 冰箱 UI(播放動畫)、SaveManager |
| `IngredientTaken`(新) | 來源(slotIndex 或碟子)、ingredientId、取用者(手動/訂單) | 冰箱 / 備料區 | 砧板佇列、冰箱 UI、需求加權統計 |
| `PotAreaModeChanged`(新) | 模式(cook/prep) | 鍋子區 UI | 生產鏈控制器(決定處理完成的去向)、SaveManager |
| `PrepAreaChanged`(新) | 碟子上的 ingredientId 清單 | 生產鏈控制器 | 備料區 UI、訂單取料檢查、SaveManager |
| `IngredientDiscarded`(新) | ingredientId、來源(碟子/鍋中/開啟訂單提示)、補償金額 | 生產鏈控制器 | 提示 UI、Economy(售價補償,暫依建議 P6) |
| `OrderConfirmed` | dishId、口味模式(fixed/designated)、route(指定風味時) | 訂單 UI | 生產鏈控制器 |
| `OrderStateChanged` | 狀態列舉(取料中/缺料待機/烹調中/暫停待生效/已暫停/閒置)+ 等待中的食材 | 生產鏈控制器 | HUD、烹調鈕、缺料圖示、「訂單正在等:…」提示 |
| `OrderPauseRequested` / `OrderPaused` / `OrderResumed`(新) | — | 訂單 UI / 生產鏈控制器 | 生產鏈控制器 / 冰箱 UI(恢復可點擊)、HUD |
| `OpenOrderPromptRequested`(新) | 鍋中將保留 / 將丟棄的食材清單、砧板與佇列將上碟的食材清單 | 生產鏈控制器 | 提示 UI |
| `OpenOrderPromptAnswered`(新) | 選擇(先煮掉/丟棄並開始/取消) | 提示 UI | 生產鏈控制器 |
| `AutoSellPromptRequested`(新,首次觸發) | 產線 | 生產鏈控制器 | 提示 UI(兼新手教學) |
| `AutoSellSettingChanged`(新) | 新值(auto/manual) | 提示 UI、選項頁 | 生產鏈控制器、SaveManager |
| `IngredientAutoSold`(新) | slotIndex、ingredientId、售價 | 生產鏈控制器 | 冰箱 UI 提示、Economy |
| `EarlyCookRequested` | — | 烹調鈕 | 生產鏈控制器(執行「鍋內為準」結算) |
| `DishCompleted` | DishRecord(含 `ingredients`、`source`) | 評分管線 | 完成彈窗、圖鑑、Economy、Stats、進度服務(解鎖/製作次數)、SaveManager |
| `DishUnlocked`(新) | dishId | 進度服務 | 訂單 UI(解除鎖定)、HUD 提示 |
| `DesignatedFlavorUnlocked`(新) | dishId | 進度服務 | 訂單 UI、HUD 提示 |
| `OrderUnlocked`(新) | dishId、route、累積訂單解鎖次數 | 進度服務 | Economy(每次訂單解鎖獎勵)、圖鑑、HUD 提示、Stats、SaveManager |
| `RecordShelved` | record 索引、slot | 層架 UI | ModifierTable |
| `ModifiersChanged` | — | ModifierTable | 冰箱、工作站(下次取參數時生效) |
| `UpgradePurchased` | upgradeId、新等級 | 升級商店 | 對應系統、SaveManager |
| `SaveRequested` | 原因字串 | 任一系統 | SaveManager |

- `InputTapped` 的判定規則(企劃書 3.2,已定案 2026/11/11):任意鍵按下瞬間或滑鼠點擊皆發一次,**點在 UI 上的點擊也算**;例外:①按住不放的自動重複不算(只算按下瞬間);②文字輸入欄取得焦點時的按鍵不算。**滑鼠以「按下瞬間」計(已定案 2026/12/06)**:輸入服務在滑鼠按下時發 `InputTapped`(與鍵盤一致),不等放開;滑鼠左、右、中鍵按下皆算,滾輪不算;滑鼠側鍵(back / forward)與手把不算(暫定,PC 專案;使用者可改);會改變狀態的 UI 點擊(例:冰箱格取料)也在按下時生效(`IPointerDownHandler`,不用放開才觸發的 `Button.onClick`),確保同一下點擊在同一幀「先 Take、再 Tap」(`FridgeStation` 於 LateUpdate 套用 Tap)。掛機自動加速(`auto_tap_rate`)是各站自己的升級、只作用於該站,**不發** `InputTapped`。冰箱的 −1 秒**不受速度倍率縮放,也不直接被任何數值修飾**(企劃書 3.1,已定案 2026/11/12);輸入強化(天賦)為企劃書 6.5 提案,未採用前不設事件。
- 哪一筆紀錄解鎖菜餚/指定風味/訂單解鎖由「進度服務」(Core,訂閱 `DishCompleted`)判定後發布;解鎖狀態寫入存檔(4.4)。

### 3.3 核心介面草圖(Game.Core)

```csharp
public readonly struct FlavorVector {            // 五軸整數,支援相加與索引
    public readonly int Sour, Sweet, Bitter, Salty, Spicy;
}

// 定義資料:由 JSON 解析而來的不可變純資料(Core 不碰 Unity 資產)
// 2026/11/09 定案:不用 record(需 IsExternalInit polyfill、tuple 需自訂 converter、陣列/字典相等語意易誤導),
// 改為 sealed class(唯讀屬性 + 建構子);JSON 先進內部 DTO 再轉換
public readonly struct FloatRange { public readonly float Lo, Hi; }
public sealed class IngredientData {
    public string Id { get; }  public string NameKey { get; }  public FlavorVector Flavor { get; }
    public IReadOnlyList<string> Categories { get; }  public bool HasCategory(string c);  /* rarity, prices, sprite ... */
    // 規劃中(4.1):public string Type { get; }  // 食材類型(大類),資料尚未加入;目前類別格以 HasCategory 過濾
}
public sealed class DishData {
    public string Id { get; }  public string NameKey { get; }
    public IReadOnlyList<IReadOnlyList<string>> Anchors { get; }  public IReadOnlyList<string> AllowedRoutes { get; }
    public IReadOnlyDictionary<string, int> RouteCaps { get; }  public FloatRange BalancedBand { get; }
    public int BasePrice { get; }  public int Specificity { get; } }

public static class Scoring {
    // 一次呼叫完成 5.4 全管線;結果含 dishId(或失敗料理)、route、score、rank、未授權旗標
    public static ScoreResult Evaluate(IReadOnlyList<IngredientData> pot,
                                       IReadOnlyList<DishData> dishes, ScoringParams p);
}

// 冰箱產線(已實作,Kitchen.Core.Fridge;規格見 5.1)——實例物件,Core 不讀時鐘:now = Runtime 傳入的 Unix 秒
public enum FridgeLineKind { Normal, Category }                        // 普通格產線 / 類別格產線
public enum FridgeLineStatus { Counting, NoSlots, Full, NoIngredients }
public sealed class FridgeSlotDefinition { FridgeLineKind Kind; string Category; }   // 普通格 Category = null
public sealed class FridgeState {
    public FridgeState(IReadOnlyList<FridgeSlotDefinition> slots, FridgeParams p,
                       IFridgeIngredientSelector selector, int recentTapCapacity);
    public FridgeParams Params { get; set; }                     // 調試面板可替換
    public IFridgeIngredientSelector Selector { get; set; }      // 食材池擴充 / 換修飾層時替換
    public IReadOnlyList<FridgeProduction> Tick(double now, int speedLevel);   // 推進到 now,回傳本次產出
    public IReadOnlyList<FridgeProduction> Tap(double now, int speedLevel);    // 一次玩家輸入,回傳因此產出者
    public string Take(int slotIndex, double now, int speedLevel);             // 取走食材(空格回傳 null),不產出
    public IReadOnlyList<FridgeSlotMove> Organize();                            // 只整理普通格
    public FridgeSnapshot Export();  public void Import(FridgeSnapshot s);     // 存讀檔(4.4)
    // 查詢:GetContent / GetLineStatus / GetCountdownSlot / GetLine / GetRemainingSeconds(now) / GetProgress(now)
    //       IsLineFull / TotalTaps / TotalReducedSeconds / CountTapsInWindow(now, window) / GetRecentTapTimes
}
public readonly struct FridgeProduction { FridgeLineKind Line; int SlotIndex; string IngredientId; }
public sealed class FridgeSnapshot { IReadOnlyList<string> SlotContents; FridgeLineSnapshot NormalLine, CategoryLine;
                                     FridgeTapStatsSnapshot TapStats; }
public sealed class FridgeLineSnapshot { bool HasCountdown; double StartTime, TargetTime, TimeOffset; }
public sealed class FridgeTapStatsSnapshot { long TotalTaps; double TotalReducedSeconds; IReadOnlyList<double> RecentTapTimes; }

// 產出內容由外部注入(已實作);M4 的保底 / 需求 / 訂單加權以包裝此介面的選擇器實作,不改 FridgeState
public readonly struct FridgeProductionRequest { FridgeLineKind Line; int SlotIndex; string Category; }
public interface IFridgeIngredientSelector {
    bool CanProduce(FridgeProductionRequest r);   // 不得消耗亂數或改變狀態(可能重複呼叫)
    string Select(FridgeProductionRequest r);     // 僅在 CanProduce 為 true 時呼叫,每次產出恰好一次
}
public sealed class UniformIngredientSelector : IFridgeIngredientSelector {   // M0:均勻抽選,類別格以 HasCategory 過濾
    public UniformIngredientSelector(IEnumerable<IngredientData> pool, IRandomSource random);
}
public interface IRandomSource { int Next(int maxExclusive); }   // Core 不用 UnityEngine.Random

// 指定風味組合生成(v0.9 新增,Could,5.3):每一鍋開始時呼叫
public static class DesignatedComboGenerator {
    // 隨機生成候選組合 → Scoring.Evaluate → 只保留「判定為 dish 且路線 = route」者;回傳 null = 組不出
    // startContents:開啟訂單時保留的已處理食材(視為已放入);available:冰箱 + 碟子上現有食材(優先使用)
    public static IReadOnlyList<string> Generate(DishData dish, string route,
        IReadOnlyList<IngredientData> startContents, IReadOnlyList<IngredientData> available,
        IReadOnlyList<IngredientData> pool, IReadOnlyList<DishData> dishes,
        ScoringParams sp, ComboParams cp, IRandomSource rng);
}

public interface IPlayerIdentity { string DisplayName { get; } }   // Local 實作 → Steam 實作
public static class KitchenScore { public static long Compute(SaveData save); }
```

- `ScoringParams` / `FridgeParams` / `ComboParams` 由 `GameConfig`(SO)在 View 層組裝後傳入,調試面板改的就是同一份 config——Core 的規則函式維持無資產依賴;有狀態的 `FridgeState` 只持有純資料,時間與亂數皆由外部注入。
- 冰箱區塊為**已實作 API 的摘要**(完整行為見 5.1);其餘為介面草圖,型別與成員名稱以實作為準。`FridgeParams(produceIntervalSeconds, speedBonusPerLevel, tapSeconds)` 已實作,`GameConfig.ToFridgeParams()` 起測值 30 秒 / 每級 +5% / 1 秒。`ComboParams` 含每鍋候選嘗試上限等工程參數(待確認項見 5.3)。

---

## 四、資料模型(資料驅動,全部外部 JSON)

食材、菜餚的定義資料以**外部 JSON** 落地(`Assets/Project/Data/`),4.1、4.2 即實際檔案格式;升級曲線與全域常數以 ScriptableObject `GameConfig` 承載,供 Inspector 與調試面板即時調整。存檔(4.3、4.4)同為 JSON(Newtonsoft.Json 序列化)。

### 4.1 食材 Ingredient

```json
{
  "id": "tomato",
  "name_key": "ingredient.tomato.name",
  "type": "vegetable",
  "categories": ["vegetable", "tomato_family", "sour_family"],
  "flavor": { "sour": 2, "sweet": 1, "bitter": 0, "salty": 0, "spicy": 0 },
  "rarity": 1,
  "buy_price": 12,
  "sell_price": 3,
  "sprite": "S_Ingredient_Tomato"
}
```

- `categories` 一物多標籤:同時服務錨定判定(`tomato_family`)、轉換家族(`sour_family`),並含大類(`vegetable`)。
- **`type` 食材類型(v0.9 新增,企劃書 N10)**:必填、單值,冰箱類別格**只依此欄位過濾**(類別格只開放食材類型,不開放風味家族)。值一律取自附錄 B.1 既有大類(`vegetable` / `protein` / `seasoning` / `fruit`),不另立新值;Core 的資料驗證檢查 `type` 為上述大類之一且出現在該食材的 `categories` 中。
  - **待確認**:`categories` 中的大類標籤是否移除、改由 `type` 單一承載(避免雙寫)。確認前兩處並存,由上述驗證保證一致。
  - **現況(2026/11/12)**:`type` 欄位**尚未加入**資料檔與 `IngredientData`;已實作的 `UniformIngredientSelector` 以 `IngredientData.HasCategory(格子類別)` 過濾——因大類目前就在 `categories` 中,行為與規格一致。加入 `type` 後改為比對 `type`(T1 定案後一併處理)。
  - 類別格的可選類型門檻(**暫依建議 P11**,企劃書 3.1):該類型在**已解鎖食材池中至少 3 種**才可選;起始池中 vegetable(4 種)、seasoning(3 種)可選,protein / fruit 要等擴充。由解鎖類別格的系統檢查,選擇器只負責過濾。
- **風味值採整數**(理由見 5.4.5,這是刻意的設計決策,不只是實作偷懶)。
- **起始食材池 9 種已定案**(企劃書附錄 A):含「純身分/單軸/複合軸」三種角色——**純身分食材**(如蛋,風味全 0)只帶類別供錨定、完全不干擾調味,是 SS 解謎能成立的關鍵零件;此表即 M0 要填進 `Assets/Project/Data/ingredients.json` 的資料。
- **`name_key` 為在地化 key**(2026/11/09 定案,D3):JSON 不存顯示文字;文字放在字串表 `Assets/Project/Data/strings/zh-Hant.json`(key → 字串),由 View 查表顯示,Core 只處理 key。key 命名:`ingredient.<id>.name`、`dish.<id>.name`;UI 文字為 `ui.<區塊>.<元素>`(2026/12/09 M1 Step 7 起,例:`ui.pot.full`「鍋已滿」)。Fusion Pixel 靜態圖集目前沒有半形空白 U+0020 與 `×`,UI 字串與數字格式避免使用(例:份數寫 `3/10`);重烤圖集時是否補 ASCII 32–126 待定。
- **`sprite` 為 Addressables address**(D2):缺圖時 View 顯示佔位色塊、不得報錯;舊的 Fish/Meat/Shrimp 圖示保留作美術參考。
  - **食材圖示規範(2026/12/06 定案)**:每種食材**一張圖**(不分冰箱 / 砧板 / 切好等狀態;若日後需要分狀態圖,先改本節資料欄位);檔名與 address 一律 `S_Ingredient_<Name>`,放 `Assets/Project/Art/Sprites/Ingredients/Icon/`,Addressables 群組 `Ingredient_Icon`。缺圖時以 Editor 選單 `Tools/Kitchen/Generate Placeholder Ingredient Icons` 依 `ingredients.json` 產生 16×16 佔位圖並註冊;正式美術**直接覆寫同路徑同名檔**(GUID、entry、匯入設定保留)。舊的 Fish/Meat/Shrimp 已改名 `S_Ingredient_Fish/Meat/Shrimp` 併入同一處(尚無對應食材資料)。舊群組 `Ingredient_FridgeSlot` 改名 `UI`,只放 preload 的 UI prefab。
  - 已知缺口:目前 View 載入未註冊的 address 時,Addressables 仍會記錄 `InvalidKeyException`(之後若要做到「不得報錯」,需在載入前檢查 address 是否存在)。
- 辣(spicy)為第五風味軸(Q8 已定案);苦(bitter)為純干擾軸,不屬於任何路線(企劃書 4.2 定案)。

### 4.2 菜餚 Dish

```json
{
  "id": "tomato_egg_stirfry",
  "name_key": "dish.tomato_egg_stirfry.name",
  "anchors": [["egg_family"], ["tomato_family"]],
  "allowed_routes": ["sour", "salty", "balanced"],
  "route_caps": { "sour": 10, "salty": 10 },
  "balanced_band": [2.5, 6.5],
  "base_price": 50,
  "specificity": 2
}
```

- `anchors` 語意:外層陣列 = 「每一組都要滿足」;內層陣列 = 「該組內任一類別命中即可」。上例 = 至少一個蛋類食材 **且** 至少一個番茄類食材。
- `allowed_routes` 對應企劃書 4.7 路線授權。
- `specificity` 用於多菜餚同時匹配時的優先序(見 5.4.1)。
- 錨定內容不在 UI 顯示,僅存在資料層 → 天然滿足「不對玩家公開」。

### 4.3 菜餚紀錄 DishRecord(一次製作結果)

```json
{
  "dish_id": "tomato_egg_stirfry",
  "route": "sour",
  "rank": "S",
  "tier": 4,
  "affix": { "type": "sour_ingredient_bonus", "value": 0.124 },
  "maker": "Chef_Lin",
  "timestamp": 1782541920,
  "score": 0.93,
  "ingredients": ["tomato", "tomato", "egg", "egg", "lemon", "lemon"],
  "source": "order",
  "order_flavor": "designated"
}
```

- `maker` prototype 用本地暱稱(設定頁輸入一次),正式版換 Steam 名稱,欄位不變。
- 對應參考圖①完成彈窗的所有顯示欄位。
- **v0.9 新增欄位(企劃書第五章、3.4)**:
  - `ingredients`:實際入鍋評分的食材 id 清單(提前烹調時 = 當時鍋內內容)。手動紀錄是固定口味的候選來源;指定風味的組合可被玩家查看(企劃書 4.9)。
  - `source`:`manual` / `order`。訂單模式下提前烹調的成菜仍記 `order`(企劃書 3.4-D)。
  - `order_flavor`:`fixed` / `designated`,`source = manual` 時為 null。**判定「訂單解鎖」用**(N14 已定案 2026/11/12:只有指定風味訂單開出的 SS 才算,固定口味不算,見 5.6)。
- 失敗料理紀錄同樣記 `ingredients` 與 `source`(dish_id 為失敗料理)。

### 4.4 存檔 PlayerSave

**schema v2(v1.0 契約,2026/11/12;`SaveData` / `SaveSerializer` 尚未實作 v2)**:

```json
{
  "version": 2,
  "last_active": 1782541920,
  "nickname": "Chef_Lin",
  "gold": 500,
  "upgrades": { "fridge_speed": 3, "board_speed": 2, "pot_speed": 1 },
  "fridge_slots": [
    { "type": "random", "item": "tomato", "seq": 40 },
    { "type": "random", "item": null },
    { "type": "category", "value": "vegetable", "item": "onion", "seq": 41 }
  ],
  "fridge_lines": {
    "normal":   { "has_countdown": true,  "start_time": 1782541890.0, "target_time": 1782541920.0, "time_offset": 37.0 },
    "category": { "has_countdown": false, "start_time": 0, "target_time": 0, "time_offset": 4.0 }
  },
  "input_stats": {
    "player": { "total_taps": 5321, "total_reduced_seconds": 4870.0, "recent_tap_times": [1782541918.2, 1782541918.5] }
  },
  "produce_seq": 41,
  "pot_area_mode": "cook",
  "prep_plates": ["egg", "lemon"],
  "records": ["...DishRecord 陣列(4.3)..."],
  "unlocked_dishes": ["tomato_egg_stirfry"],
  "dish_cook_counts": { "tomato_egg_stirfry": 7 },
  "fixed_flavors": { "tomato_egg_stirfry": ["tomato", "tomato", "egg", "egg", "lemon", "lemon"] },
  "auto_sell": "unset",
  "compendium": { "tomato_egg_stirfry": { "sour": { "manual": "S", "order": "SS" }, "balanced": { "manual": "A" } } },
  "order_unlocks": { "tomato_egg_stirfry": { "sour": 1782541920 } },
  "shelf": [0, 3, null],
  "active_order": { "dish_id": "tomato_egg_stirfry", "flavor": "fixed", "route": null, "pause_pending": false },
  "chain_state": {
    "board_item": "salt",
    "board_queue": ["egg"],
    "board_progress": 35.0,
    "board_plate_bound": 0,
    "pot_contents": ["tomato", "tomato", "egg"],
    "cooking": true,
    "cook_progress": 62.0,
    "order_remaining": ["salt"]
  },
  "stats": {
    "total_dishes": 42,
    "manual": { "ss_count": 1 }, "order": { "ss_count": 0 },
    "order_unlock_count": 1
  }
}
```

- `version` 欄位從第一天就放,之後 schema 變動寫 migration,避免測試存檔全滅。
- **v1 → v2 migration(必要)**:M0 已實作的 `SaveData` / `SaveSerializer` 為 **version 1**(`CurrentVersion = 1`,欄位為 v0.8 版:`fridge_inventory`、`fridge_capacity`、`recipes`…)。改版後 `CurrentVersion` 升為 **2**,`SaveSerializer` 須補 v1 → v2 轉換並有 EditMode 往返測試。轉換規則:
  - `fridge_capacity` + v1 `fridge_slots` → v2 `fridge_slots`(格數 = 兩者較大者,不足補 `random` 空格);`fridge_inventory` 依左上優先逐一放入對應產線的空格;兩條產線 = 無倒數、`time_offset` 0(`FridgeLineSnapshot.Initial`);`input_stats` 為空(`FridgeTapStatsSnapshot.Empty`)。
  - `recipes` → `fixed_flavors`(企劃書 3.4-E:舊配方轉為該菜的固定口味候選):以 `Scoring.Evaluate` 判定每條配方的菜餚,每道菜取第一條。
  - v1 `compendium`(菜 × 路線 → Rank)→ 視為 `manual` 紀錄;v1 `stats.ss_count` → `stats.manual.ss_count`;`order_unlocks` 為空。
  - `active_recipe` / `auto_cook_enabled` 廢止(配方自動重複已併入訂單)。
  - **待確認(T2)**:①`fridge_inventory` 總數超過格數時多出的食材如何處理(溢出盤已取消;建議:以售價折現);②v1 records 沒有 `ingredients` / `source`,建議補 `source = manual`、`ingredients = []`(不可作為固定口味候選);③v1 已有紀錄的菜是否視為已解鎖、製作次數是否以既有紀錄數回填;④判定為失敗料理的舊配方是否直接捨棄。
- **冰箱格子**:`fridge_slots` 即庫存(企劃書 3.1:每格 1 個、**容量 = 格數**),取代 v1 的 `fridge_inventory` 字典與 `fridge_capacity`(2026/11/11 改版取代「庫存字典 + 容量欄位」;擴充 = 在陣列追加格子)。每格:`type`(`random` = 普通格、`category` = 類別格;Runtime 轉成 `FridgeSlotDefinition`)、`value`(類別格的食材類型)、`item`(null = 空格,即 `FridgeSnapshot.SlotContents[i]`)、`seq`(產出序號,供自動出售找「最後產出的那一個」,5.3)。陣列 index 即左上優先順序(由左至右、由上而下)。`seq` 由 Runtime 依 `Tick` / `Tap` 回傳的產出順序指派(`FridgeState` 不追蹤),`produce_seq` 為全冰箱遞增計數。
- **`fridge_lines`(2026/11/12 改版取代 v0.9 的 `progress` 0~1)**:即 `FridgeLineSnapshot` 的欄位——`has_countdown`、`start_time` / `target_time`(該產線的有效時間,Unix 秒軸)、`time_offset`(該產線累積減少的秒數,≥ 0;每條產線一份,見 5.1 與 T18)。`has_countdown = false` 時 start / target 存 0。讀檔後第一次 `Tick(now)` 自然結算離線期間的產出(5.7)。
- **`input_stats`(依來源分計,企劃書 3.1 / 第八章)**:鍵為來源。現行只有 `player`(玩家輸入)一種來源,內容即 `FridgeTapStatsSnapshot`(`total_taps`、`total_reduced_seconds`、`recent_tap_times` 最近輸入時間,筆數上限由設定資料提供)。企劃書規劃的「天賦額外效果 / 被動點擊」來源屬 6.5 提案,採用後再新增對應的鍵;判讀(防作弊)只看 `player`。
- **鍋子區(2026/11/12 改版取代 v0.9 的 `overflow_tray`)**:`pot_area_mode` = `cook` / `prep`(記住玩家上次的選擇,首次為 `cook`——暫依建議 P3);`prep_plates` = 備料區碟子上的已處理食材(跨鍋保留並寫入存檔——P2,已定案 2026/12/07),緊密陣列:移除一個後後面往前補(9.1.3)。
- `unlocked_dishes`:已以手動成功做出過的菜(訂單可選);`dish_cook_counts`:每道菜製作次數(手動 + 訂單皆計),達門檻解鎖指定風味;`fixed_flavors`:每道菜目前選定的固定口味組合(prototype 每道菜 1 份,預設為第一次手動成菜的組合,可從該菜手動紀錄改選)。
- `auto_sell`:三態 `unset`(從未設定,首次觸發跳提示)/ `auto` / `manual`(5.3)。
- `compendium` 依「菜 × 路線 × 來源(`manual` / `order`)」記最佳 Rank(對應參考圖②右側五個路線圖示;「手動最佳 / 訂單最佳」雙標記,企劃書 5.3)。「達成」(該菜該路線有 SS,不論來源)由此推得,不另存。`shelf` 存 records 的索引。
- **`order_unlocks`**:每道菜 × 每條路線的「訂單解鎖」紀錄(值 = 解鎖時間);與手動達成**各自獨立**、每道菜每條路線至多一次(暫依建議 P9,5.6)。累積次數存於 `stats.order_unlock_count`,供累積獎勵門檻(暫依建議 P10)與未來稱號 / Steam 成就使用;門檻獎勵是否已發放由次數推得。
- `active_order`:進行中訂單(null = 無);`flavor` = `fixed` / `designated`,`route` 僅指定風味時有值;`pause_pending` = 已按暫停、當前這鍋做完後生效。
- `chain_state` 完整記錄生產鏈進行中狀態,關閉遊戲重開可無縫續煮(2026/12/07 改版,對應 Core `ChainSnapshot`;M1 Step 6):
  - `board_item`:砧板上正在處理的食材 id,null = 砧板閒置;`board_queue`:**只含等待中**的食材 id(不含砧板上那份;v0.9 的「所屬產線」欄位隨退回冰箱取消而移除)。`board_item` 為 null 時 `board_queue` 必為空、`board_progress` 為 0。
  - `board_progress` / `cook_progress`:**工作量單位**(0..`work_required`,5.2),不是比例。
  - `board_plate_bound`:提前烹調當下已在砧板 / 佇列上的份數(砧板那份 + 佇列前段),處理完一律上碟(9.1.3);≤ 砧板 + 佇列份數。
  - `pot_contents`:鍋內容物;`cooking`:是否正在烹調(`true` 時 `pot_contents` 不可為空)——用來區分「剛開煮、進度 0」與「還在收集食材」。
  - `order_remaining`(M4):訂單這一鍋尚未取的需求;指定風味時為已生成組合的剩餘部分,重開不重新生成。
  - 離線期間砧板與鍋子不推進(5.7),讀檔後從當下接著跑。
- `stats` 供 5.11 的 StatsService 使用;首次 SS 等統計依來源分開計(企劃書 5.3),並含訂單解鎖累積次數。

---

## 五、功能規格與實作方式

### 5.1 冰箱(食材產出)

**規格**(對應企劃書 3.1,格子 + 產線模型;2026/11/11 改版取代 v0.8「單一產出源 + 庫存字典」;**Core 已實作**:`Core/Fridge/`、`Core/Data/FridgeParams.cs`;類別格為 Could 級,見 5.8):

- **格子 = 庫存**(已定案 2026/11/10):冰箱 **12 格(3×4)**,每格存放 1 個食材,**容量 = 格數**;不另設倉庫(單一冰箱 + 多格)。食材產出後**佔住該格**,直到被取走(手動點擊、訂單取用、出售、轉換)。擴充 = 付費解鎖格子(對應參考圖⑤的上鎖格)。
- **兩條獨立產線**(已定案 2026/11/11,取代 2026/11/10 草稿的「每格各自計時」):**普通格產線**負責所有 `random` 格,**類別格產線**負責所有 `category` 格,分開計算;尚未解鎖類別格時類別格產線為 `NoSlots`。
- **一次只倒數一格**:每條產線同一時間只倒數一格,一律落在該產線**最左上的空格**(由左至右、由上而下,即格索引最小者;索引必須為列優先)。
- **倒數跟隨最左上空格**:出現更左上的空格時(取用、出售、轉換、整理、自動出售)倒數移過去,**進度一併帶過去、不歸零**。
- **全滿 = 該產線停產**,一有空格即恢復——不做溢出丟棄,符合「無懲罰」調性。**開局**:冰箱全空時兩條產線同時開始倒數。
- **整理格子(Should;已定案 2026/11/12,取代 11/11「各產線各自整理」;T16 整理部分結案)**:只把**普通格**的食材往左上靠攏(保持原相對順序);**類別格不提供整理**。整理不影響產能。
- **產出時間(已定案 2026/11/12,由 60 秒改為 30 秒)**:每產出 1 個食材基礎 **30 秒**(`GameConfig`);實際倒數 = `30 ÷ 倍率`。速度等級 = 付費升級 `upgrades.fridge_speed`,**從 0 級起算**;倍率 = `1 + 等級 × 每級加成`(起測 +5%/級),0 級 = **1.0 倍**。舊原型的「每產出 10 個自動升 1 級」已移除;該程式另有差一錯誤(等級從 1 起算卻套用 0 起算的倍率公式,新格子即為 1.05 倍),`FridgeParams` 不沿用。
- **輸入 −1 秒(已定案 2026/11/11;11/12 補充)**:每次 `InputTapped`(3.2),**每一條正在倒數的產線** −1 秒(`GameConfig`),**不受速度倍率縮放,也不直接被任何數值修飾**;輸入強化屬企劃書 6.5 天賦提案,未採用前不實作。
- 上述 30 秒、−1 秒、每級加成全部外部化至 `GameConfig`,可由調試面板調整(5.10)。
- **不再有「訂單鎖定」**(2026/11/11 改版取代 v0.8「被進行中訂單鎖定的食材不可出售/轉換」):訂單採即時取用(5.3),冰箱食材不預先鎖定。
- 升級線:縮短產出時間(`fridge_speed`)、池擴充、解鎖更多格子、(Could)解鎖類別格。v0.8 的「單次產量」在格子模型下不成立(一格只能放 1 個),移除。
- **類別格的配置**:類別只開放**食材類型**(4.1),不開放風味家族(企劃書 N10);可選類型需在已解鎖池中至少 3 種(**暫依建議 P11**,4.1)。
  - **待確認(T4)**:類別格如何出現在 3×4 網格中(解鎖時新增一格,或把既有普通格改為類別格;玩家能否指定位置)、類別設定後能否更改——企劃書僅定「逐步解鎖類別格」與參考圖⑤側欄的類型標籤。

**實作:`FridgeState`(2026/11/12,Kitchen.Core.Fridge)**

- **實例物件**:建構時傳入格子定義(`FridgeSlotDefinition`:`Kind` = Normal/Category + 類別格的 `Category`;Runtime 由存檔 `fridge_slots` 轉換,字串 → 種類的對應不寫死在 Core)、`FridgeParams`、食材選擇器、最近輸入保存筆數。`Params`(調試面板改設定)與 `Selector`(食材池擴充、換修飾層)可於執行期替換。
- **Core 不讀時鐘**:所有推進由 Runtime 傳入 `now`(Unix 秒,double;見第三章「時間來源」)。時間倒退(`now` 變小)時不產出、也不給負進度,等時間追上。
- **系統時鐘被往回調(已定案 2026/12/04,企劃書 v0.9 3.1)**:視為作弊,local 只做最基本偵測,權威判定留給未來伺服器。倒退幅度 ≤ 門檻(`GameConfig.ClockRollbackThresholdSeconds`,起測 60 秒):照上一條等時間追上。倒退幅度 > 門檻:呼叫 `RestartCountdowns(now, speedLevel)`,每條可以倒數的產線 `start = now + offset`、`target = start + 間隔`(倒退前的進度捨棄;已產出的食材不收回),並記防作弊旗標。偵測由純函式 `ClockRollbackDetector.Check(上次記錄時間, now, 門檻)`(`Kitchen.Core.Services`)判定,回傳 `ClockRollbackCheck { IsRollback, RewindSeconds }`;上次記錄時間 ≤ 0 視為沒有紀錄,倒退秒數**嚴格大於**門檻才判定。呼叫時機見 5.7。
- **時間模型(T3 結案,已定案 2026/11/12,企劃書 3.1「倒數計算方式」)**:
  - 每條產線各有倒數的 `start` / `target` 與時間偏移 `offset`;**有效時間 `E = now + offset`**。
  - 開始倒數:`start = E`,`target = start + 30 ÷ 倍率`;`E ≥ target`(容差 1 微秒,吸收 Unix 秒量級的 double 捨入)即完成,在該產線最左上空格產出 1 個。
  - **超出時間帶到下一格**:完成後若該產線還有空格,下一格 `start = 上一格 target`(不從完成當下重算);一次呼叫可依序產出多個,上限為該產線空格數。
  - **停產時不存時間**:全滿或目標格無可產出食材時**取消倒數**;恢復時(`Take` 空出格子,或下一次 `Tick` 發現可倒數)從**當下的有效時間**重新起算。
  - **輸入**:`Tap` 先把各產線結算到 `now`,再對**此刻正在倒數**的每條產線 `offset += TapSeconds`,超出當前格的部分照上一條帶到下一格。停產中的產線**不累加 offset**(仍記一次輸入統計,減少秒數記 0),全滿時狂點不會預存成產能。與企劃書 v0.9 3.1 一致(**T18 結案 2026/12/05**,以實作為準:每條產線各一個 `time_offset`)。
  - **倒數跟隨最左上空格**:倒數格由格子內容即時推得,時間屬於產線而不屬於格子;更左上的格子空出時倒數移過去,`start` / `target` 不變。
  - **速度等級或參數中途變更**:實作為「保留已完成比例、以新時長重算 `target`」(例:30 秒的倒數已過一半,換成 15 秒 → 剩 7.5 秒);已到期者照原 `target` 產出。與企劃書「速度升級從下一格開始倒數時生效」的差異見 **T19**。
- **API 與事件**(`FridgeState` 不直接發 EventBus;Runtime 依回傳結果發布 3.2 的事件):

| 呼叫 | 時機 | 回傳 | Runtime 發布 |
|---|---|---|---|
| `Tick(now, speedLevel)` | 每幀;讀檔後第一次呼叫即結算離線 | 本次產出的 `FridgeProduction`(產線、格索引、食材 id)清單:先普通格、再類別格,各依完成先後 | `IngredientGenerated`、`FridgeSlotChanged`、`FridgeLineStateChanged` |
| `Tap(now, speedLevel)` | 每次 `InputTapped` | 結算與輸入造成的產出(立即回傳,不延到下一次 Tick) | 同上 |
| `Take(slot, now, speedLevel)` | 手動點擊取料、訂單取料、出售、轉換消耗、自動出售 | `FridgeTakeResult { IngredientId, Produced }`:先把各產線結算到 `now`(漏掉的 `Tick` 或輸入早於本幀 `Tick` 時,到期的倒數在這裡產出到當時的最左上空格,放在 `Produced`),再取用;結算前就是空格時 `IngredientId = null`(不取走剛結算出的食材) | 先發 `Produced` 的產出事件(同 `Tick`),再發 `FridgeSlotChanged`(Taken)、`IngredientTaken`(取料時)、有變化的 `FridgeLineStateChanged` |
| `Organize()` | 整理鈕 | `FridgeSlotMove`(來源格、目的格、食材 id)清單,只含普通格 | `SlotsOrganized`、`FridgeSlotChanged` |
| `RestartCountdowns(now, speedLevel)` | 讀檔時偵測到系統時鐘被往回調(5.7) | 無;不結算、不產出,不改格子內容 / offset / 輸入統計;可倒數的產線從 `now + offset` 重新倒數,其餘維持無倒數 | 無(產線狀態與倒數格由格子內容推得,呼叫前後不變) |
| `Export()` / `Import(snapshot)` | 存檔 / 讀檔(4.4) | `FridgeSnapshot`:每格內容 + 兩條產線的 `FridgeLineSnapshot`(has_countdown / start / target / offset)+ `FridgeTapStatsSnapshot` | — |

  - 查詢:`GetLineStatus`(`Counting` / `NoSlots` / `Full` / `NoIngredients`,供 UI 顯示停產原因)、`GetCountdownSlot`(無則 -1)、`GetRemainingSeconds(now)`、`GetProgress(now)`(0~1,進度條)、`IsLineFull`、`GetContent`。
  - `Import`:格數必須與冰箱相同,否則拋例外(狀態不變);快照標示倒數、但依格子內容已無法倒數者取消倒數;已過 `target` 的倒數於下一次 `Tick` 產出並把超出時間帶到下一格。食材 id 是否存在於定義資料由讀檔流程檢查。
  - **尚未實作**:把食材**放入**指定格的操作(商店購買放入普通格最左上空格、轉換產物放入被消耗格中最左上一格,5.8)——於 M3 / Could 實作時補上,放入後同樣須讓該產線依格子內容重新判定倒數。
- **輸入統計 `FridgeTapLedger`**(企劃書 3.1「`time_offset` 也是數據來源」;只記錄、不判定,prototype 不處罰):
  - `TotalTaps`:生涯輸入次數,每次 `Tap` +1(不論當下是否有產線在倒數)。
  - `TotalReducedSeconds`:生涯實際減少的產線秒數,各產線分別計算後加總(兩條同時倒數時一次輸入計 2 × 1 秒);輸入讓產線填滿或停產時超出的部分不計(那部分沒有換到產出)。**口徑(各產線加總 vs 每次輸入 1 秒)延後到類別格上線時再定**(使用者 2026/12/05;M1 只有普通格產線,兩種口徑數字相同),定案前維持現行實作。
  - 最近輸入時間:固定容量的環形緩衝(容量由設定資料提供,需大於時間窗內可能的最大輸入次數),`CountTapsInWindow(now, 60)` = 最近一分鐘點擊數。系統時鐘被往回調後,舊紀錄晚於 `now`、不會算進時間窗,「最近 60 秒點擊數」會暫時偏低直到時間追上;紀錄本身照原樣保留作為防作弊資料(`RestartCountdowns` 不改輸入統計)。
  - 存檔對應 4.4 `input_stats.player`;企劃書的「依來源分計」(玩家輸入 / 天賦 / 被動點擊)目前只有玩家輸入一種來源。
- **`FridgeParams`**(已實作):`ProduceIntervalSeconds`(起測 30)、`SpeedBonusPerLevel`(起測 0.05)、`TapSeconds`(起測 1);`SpeedMultiplier(level)`、`EffectiveInterval(level)`;建構時保證任何合法等級的倍率有限、實際間隔 > 0。由 `GameConfig.ToFridgeParams()` 產出;`GameConfig` 另含初始格數 12、欄數 3。

**數值推導(企劃書 3.1,30 秒起測值,待實測)**:放置時普通格產線 1 個/30 秒,砧板不敲鍵每份 10 秒(5.2),冰箱慢約 3 倍、刻意為瓶頸;主動敲擊以每秒 5 下估,產線每秒倒 6 秒 → 約 5 秒/個,整體快約 6 倍(倍數只取決於敲擊頻率)。0 級速度下 12 格約 6 分鐘填滿後停產——擴格 = 延長無人看管時間與離線收益上限;類別格 = 第二條產線,產能翻倍(定價見 5.8)。

**食材選擇器與生成中修飾層**:

- 產出內容由 `IFridgeIngredientSelector` 注入(`CanProduce` 不得消耗亂數或改變狀態;`Select` 只在 `CanProduce` 為 true 時呼叫、每次產出恰好一次,可在其中更新保底計數)。請求 `FridgeProductionRequest` 帶產線、格索引、類別(普通格為 null)。
- **M0 已實作 `UniformIngredientSelector`**:普通格從整個池均勻抽選;類別格只從 `HasCategory(類別)` 的食材中抽選(`type` 欄位加入後改比對 `type`,4.1);亂數由 `IRandomSource` 注入(Core 不用 `UnityEngine.Random`);池為空或類別無食材時該產線為 `NoIngredients`(停產規則同全滿)。
- **修飾層(Should,M4)**:保底 / 需求加權 / 訂單加權以**包裝 `IFridgeIngredientSelector` 的選擇器**實作(例:裝飾 Uniform),所需情境(近期使用、訂單缺料)由該實作自行持有,不改 `FridgeState`。作用點:每條產線倒數結束、抽選產出內容時套用一次;類別格產線先過濾再套用。
- **保底(已定案 2026/11/12,T5 結案)**:**兩條產線各自一份保底計數**;類別格產線只計算其過濾池內的食材,池外食材不累計。保底需要專門的數值設計(過於簡單的「連續 X 次沒出就強制出」本身也會破壞體驗),**於 M4 前以模擬完成**;企劃書 3.1 的設計方向(漸進權重 / 連發抑制 / 高硬門檻 / 洗牌袋)為**提案,待使用者確認**,列於 9.2,本文件不寫規格。下方虛擬碼的硬門檻保底(2 × 池大小)僅為設計完成前的**佔位**。

```
function select(request, states):
    pool  = full_pool if request.category is null else [i for i in full_pool if has_category(i, request.category)]
    state = states[request.line]                       # 每條產線各自一份(保底計數只含該產線的過濾池)
    # 1. 保底(佔位,M4 前以模擬設計取代):連續未出現次數 >= 門檻者,直接強制產出
    for item in pool:
        if state.miss_count[item] >= PITY_THRESHOLD:   # 佔位:2 × pool 大小
            return force(item)

    # 2. 權重 = 基礎 × 需求加權 × 訂單加權
    for item in pool:
        usage = recent_usage[item] / total_recent_usage   # 最近 N 道菜的用量占比
        need  = 1 if item in order_weighted else 0         # 訂單加權對象(僅訂單模式,見下)
        weight[item] = base_weight[item] * (1 + ALPHA * usage) * (1 + BETA * need)
        # ALPHA 建議 0.5、BETA 建議 2.0 起測

    result = weighted_random(pool, weight)

    # 3. 更新該產線的保底計數(池外食材不累計)
    for item in pool:
        state.miss_count[item] = 0 if item == result else state.miss_count[item] + 1
    return result
```

- `PITY_THRESHOLD`(佔位)、`ALPHA`、`BETA` 放進調試面板即時調(見 5.10)。
- 訂單加權(`BETA` 項)為缺料等待的三個洩壓閥之一,另兩個是提前烹調(5.3)與商店直購缺料(5.8)。**v0.7 起僅在訂單模式生效**(已定案 2026/11/11):固定口味訂單加權「這一鍋還缺的食材」;指定風味訂單只加權「這一鍋還缺的錨定食材」;手動模式不加權。

### 5.2 砧板與鍋子(工作站)

兩站共用同一個 `Station` 類別,只差參數與動畫——完全符合企劃書「共用按鍵加速邏輯」。

**狀態機**:

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Working : 物件抵達(食材/半成品)
    Working --> Working : progress = 起點進度 + passive_rate × 經過秒數
    Working --> Working : InputTapped progress += tap_power
    Working --> Done : progress ≥ work_required
    Done --> Idle : 產物送往下一站(砧板:鍋或碟子;飛行動畫)
```

**數值模型**:

| 參數 | 意義 | 初始建議 | 升級方向 |
|---|---|---|---|
| `work_required` | 總工作量 | 100 | 固定 |
| `passive_rate` | 每秒自動進度 | 10(=不按 10 秒完成) | 每級 ×1.12 |
| `tap_power` | 每次按鍵加的進度 | 8 | 每級 +2 |
| `auto_tap_rate` | 掛機自動按鍵/秒 | 0(需解鎖) | 解鎖後 0.5 → 1 → 2 |

**進度計算(實作,M1 Step 6)**:以時間點計算而非每幀累加——進度 = 錨點進度 + `passive_rate` ×(now − 錨點時刻),只有開始、敲擊、換參數會移動錨點,因此一次大 Tick 與多次小 Tick 結果相同(幀率無關);Core 類別為 `StationProgress`(名稱以實作為準,本節的「`Station` 類別」即此),砧板 / 鍋子 / 碟子的整體狀態為 `ProductionChainState`。Core 只認單調時間(Runtime 的 `GameClock` 在同一 session 內單調);讀檔以 `Import(snapshot, now)` 從當下重新錨定,快照不帶絕對時間,跨 session 的系統時鐘倒退不影響生產鏈。

**完成時多出的進度(已定案 2026/12/07)**:砧板一份完成時,多出的進度(被動經過時間與敲擊溢出皆算)帶到佇列的下一份,足夠時可連續完成多份;佇列空了則多出的不保留。鍋子煮完時多出的一律丟棄。閒置的站不吃敲擊、不預存。一次結算跨越多個完成點時,砧板與鍋子的完成依時間先後處理(鍋子煮完會改變之後砧板食材的去向)。起測值砧板與鍋子相同(100 / 10 / 8),由 `GameConfig` 提供;鍋子的工作量固定、不隨份數改變。

**同一下點擊的順序(已定案 2026/12/07,M1 Step 7 實作)**:點冰箱食材讓閒置的砧板開始工作時,這一下點擊也算進砧板進度——Runtime 先排入砧板(`Enqueue`)、再套用該幀的敲擊(`Tap`),與冰箱「先 Take 再 Tap」一致(3.2、9.1.3)。

**調試面板改參數(已定案 2026/12/07)**:改 `work_required` 時正在處理的那一份**保留完成比例**(與冰箱換速度一致,換參數本身不會讓這一份瞬間完成);改速率或敲擊量時已完成的工作量不變。把鍋容量調小到低於鏈上現有份數時**不丟食材**,只擋新的排入(鍋內可暫時超過新上限,降到上限以下後才能再點冰箱食材)。

**輸入處理:全局加速(已定案 2026/11/11,企劃書 N13/N8;2026/11/11 改版取代 Q7「加速當前活動階段」)**:輸入服務(View)全域監聽任意鍵與滑鼠點擊,每次有效輸入發一次 `InputTapped`(判定規則見 3.2:UI 上的點擊也算;按住自動重複、文字輸入焦點中不算)。**每一次輸入同時推動**:冰箱每條倒數中產線 −1 秒(Runtime 以 `now` 呼叫 `FridgeState.Tap`,5.1)、砧板 Working 中 `+tap_power`、鍋子烹調中 `+tap_power`;閒置的站不受影響,但只要任一產線在倒數,敲擊就有效,不會出現「敲了沒反應」的空窗。`auto_tap_rate` 為各站獨立升級,只作用於該站、不碰冰箱,不經 `InputTapped`。輸入本身的強化(爆擊、Fever 等)屬企劃書 6.5 提案,不屬於各站升級,未採用前不實作。

**批次與烹調中的砧板(P1,已定案 2026/12/07;2026/11/12 改版取代「嚴格一批接一批,烹調中不預切下一批」)**:烹調進行中砧板**照常處理**,這段時間處理完成的食材**一律放上碟子**(不論當下鍋子區模式);提前烹調時,開煮當下已在砧板與佇列上的食材**即使鍋子先煮完**也一律上碟(`board_plate_bound`,9.1.3),烹調中才排入的則依完成時點(烹調中 → 碟子;煮完後 → 依當下模式);同一刻砧板與鍋子同時完成時先結算砧板。手動玩家可藉此在烹調中預切下一鍋;**訂單模式不在烹調中預先取料**,維持一鍋接一鍋(訂單模式的跨批次流水線列為正式版)。砧板一次處理 1 份,完成瞬間依模式邏輯入鍋或上碟(見 3.0 轉移點定義、5.3 鍋子區)。

**砧板佇列(已定案 2026/11/11,企劃書 3.2;11/12 更新)**:手動模式下玩家連續點擊多個食材時依序排入砧板佇列;上限 = `10 −(鍋內 + 備料區碟子 + 砧板上 + 佇列中的份數)`(備料區納入上限:P7,已定案 2026/12/07;烹調進行中,鍋內正在烹調的份數不計入),達上限時冰箱食材不可點擊(提示「鍋已滿」)。佇列中的食材視同已離開冰箱;**食材不會退回冰箱**(2026/11/12 改版取代「提前烹調時退回」),去向見 5.3。訂單模式由生產鏈控制器即時取料,同樣經砧板逐份處理。

### 5.3 手動製作與訂單(已定案:核心流程,手動 + 訂單並存)

**決議(企劃書 v0.7~v0.8,2026/11/10 首輪、2026/11/11 細節定案、2026/11/12 鍋子區改版;2026/11/11 改版取代 v0.3「冰箱訂單制(在冰箱 UI 選食材與數量下單)」與「配方自動重複」)**:**手動**是實驗與解謎的主場(點冰箱格子的食材,一份一份放上砧板);**訂單**是放置的主場(先手動解鎖菜餚,再委託生產鏈自動取料、自動連續製作)。原則精確化為「**系統不得在玩家未授權時改變玩家的調味**」(企劃書 3.4-C)。純自動的「鍋滿成菜」維持出局。仍適用的舊規則保留:鍋容量 10 份、提前烹調「鍋內為準」、不自動替代食材、自動化不接管敲鍵。

**鍋子區:烹調模式 / 備料模式(Must,M1;已定案 2026/11/12,企劃書 3.3;2026/11/12 改版取代 v0.9 的溢出盤與「退回冰箱」)**:

- 鍋子區有**兩張桌子**——**鍋子**與**備料區**(一排碟子),玩家可切換(`PotAreaModeChanged`),切換時有兩張桌子交替的動態效果。
- **烹調模式**:砧板處理完的食材直接飛入鍋中,**入鍋後無法退回**。
- **備料模式**:砧板處理完的食材放到碟子上;碟子上的食材可逐個**丟棄**或**加入鍋中**,另有「**全部加入鍋中**」按鈕(食材可依序飛入鍋中)。
- **上限**:備料區上限 = 鍋內剩餘可放入的數量(10 − 鍋內份數),以統一上限「鍋內 + 碟子 + 砧板上 + 佇列中 ≤ 10」落實(P7,已定案 2026/12/07;烹調中鍋內正在烹調的份數不計入),碟子上的每一份因此永遠放得進鍋。
- **目的**:①切到一半不想用的食材有地方放,不需要「退回冰箱」;②防呆——切錯食材不會直接毀掉一鍋。
- 細節(P8-a、P1、P2 已定案 2026/12/07;其餘**暫依建議,非定案**):
  - 流向依食材**處理完成當下**的模式決定;切到一半改主意,切換模式即可(P8-a,已定案)。
  - 懸停碟子上的食材時,鍋內加總條同樣顯示「加入後」的預覽(P8-b)。
  - 預設模式:首次為烹調模式,之後記住玩家上次的選擇(P3,`pot_area_mode`)。
  - 碟子上的食材**跨鍋保留**並寫入存檔(P2,已定案;`prep_plates`)。碟子為緊密清單,移除一個後後面往前補。烹調進行中碟子上的食材不能加入鍋中(單個與全部皆不可)。
  - 丟棄以食材售價補償,實質上等於出售(P6,`IngredientDiscarded`)。
  - 訂單模式固定為烹調模式,備料桌收起、不能切換;碟子上既有的食材保留,訂單用得到時**優先取用**,直接入鍋、不必再上砧板(P4-a、P4-b)。
  - 烹調進行中砧板照常處理,處理完一律上碟(P1,已定案;見 5.2)。

**A. 手動製作(Must,M1)**:

1. **取用**:玩家點擊冰箱格子裡的食材 → Runtime 呼叫 `FridgeState.Take`,食材邏輯上立即離開冰箱、排入砧板佇列(5.2),飛行為表現;空出的格子由產線依左上優先補上(5.1)。
2. **處理**:砧板逐份處理,按鍵/點擊全局加速;處理完成瞬間依鍋子區模式**入鍋**(烹調模式)或**上碟**(備料模式)(3.0 轉移點)。
3. **集料**:鍋內即時顯示風味加總;**滑鼠懸停冰箱食材(或碟子上的食材,暫依建議 P8-b)時,加總條顯示「加入後」的預覽**(企劃書 4.9/N11,純 UI 計算:鍋內 + 砧板/佇列 + 懸停食材的 `FlavorVector` 加總)。入鍋即不可撤回;想保留反悔空間就用備料模式。
4. **開煮**:玩家按烹調鈕才開煮(停頓設計:按下烹調 = 提交風味謎題的答案)→ 評分 → 完成彈窗;紀錄 `source = manual`。
- 手動模式沒有「缺料」狀態,也不套用訂單加權;想要的食材不在冰箱,玩家自行等待、商店購買或轉換(5.8)。

**B. 訂單(固定口味 Should/M4;指定風味 Could)**:

- **菜餚解鎖**:以手動方式**成功做出該菜一次**即解鎖該菜的訂單——任何路線、任何 Rank 皆可(含未授權判 C 的成菜),失敗料理不算(由進度服務訂閱 `DishCompleted` 判定,發 `DishUnlocked`)。尚未解鎖任何菜時訂單按鈕鎖定,提示「先親手做出一道菜」。
- **下單內容**:玩家選「哪道菜 + 什麼口味」,發 `OrderConfirmed`(dishId、口味模式、route);之後生產鏈自動取料、料齊自動開煮、自動連續製作。Prototype 限 1 條進行中訂單。
- **口味兩階段**:

| 階段 | 解鎖時機 | 訂單行為 |
|---|---|---|
| 固定口味 | 解鎖菜餚時即可用 | 每一鍋都用 `fixed_flavors[dishId]`——玩家自己手動做過的一份組合,預設為該菜第一次手動成菜的 `ingredients`,可從該菜的手動紀錄改選(prototype 每道菜 1 份)。評分確定性,Rank 必與原紀錄相同,只有詞綴浮動 |
| 指定風味 | 該菜製作次數(手動 + 訂單皆計,`dish_cook_counts`)達 **10 次**(`GameConfig`,起測)→ 發 `DesignatedFlavorUnlocked` | 玩家指定一條路線,每一鍋隨機組出不同組合、且保證落在該路線的該菜(規則見下) |

  - 門檻推導(企劃書 3.4,依 30 秒重算):10 次 ≈ 放置 30~60 分鐘或主動遊玩 10~15 分鐘,能在「30 分鐘完整遊玩」驗收內體驗到。
  - **待確認(T6)**:「製作次數」是否包含失敗料理、以及提前烹調後判定為另一道菜的成菜(建議:以 `DishCompleted` 的 `dish_id` 計入該菜,失敗料理不計)。
- **指定風味規則(Could)**:
  - **可選路線**:該菜 `allowed_routes` 中、`compendium[dish][route]` 有 `manual` 紀錄者;未授權或尚未手動做過的路線不可選。
  - **組合方式**:每一鍋開始時呼叫 `DesignatedComboGenerator.Generate`(3.3):隨機生成候選組合 → `Scoring.Evaluate` → **只保留判定為該菜、且路線 = 指定路線者**(路線有保證,Rank 隨機);候選優先用冰箱 + 碟子上現有食材組出;取料等待時訂單加權只加在「這一鍋還缺的錨定食材」。生成結果寫入 `chain_state.order_remaining`,重開不重新生成。若開出該路線的 SS → 「訂單解鎖」(5.6)。
  - **工時過渡方案**(企劃書 N3):工時吃緊時可先以「從玩家自己做過、落在該路線的組合中輪播」過渡;過渡版只重播已知組合,不會產生「訂單解鎖」,只能暫時使用。
  - **待確認(T7)**:①候選組合的份數範圍(1~10 份如何取)與每鍋嘗試上限;②嘗試上限內仍組不出落在路線的組合時的行為(重試下一輪/訂單待機/提示玩家)。嘗試上限本身為 `ComboParams` 工程參數,外部化。企劃書另註明訂單解鎖的實際頻率取決於此生成方式,實作後以模擬確認。
- **手動與訂單互斥**:砧板與鍋子只有一套。訂單進行中,冰箱食材不可點擊上砧板(仍可出售/轉換/整理);玩家要手動實驗須按「暫停訂單」(`OrderPauseRequested`),**當前這鍋做完後**暫停(`pause_pending` → `OrderPaused`),訂單的鍋不會被手動食材污染。
  - **待確認(T8)**:恢復訂單(`OrderResumed`)時若砧板/佇列/鍋中/碟子上已有手動食材,是否比照「開啟訂單提示」處理(建議:比照)。
- **敲鍵加速照常生效**:自動化只接管「取料與開煮」,不接管加速——主動遊玩與放置掛機並存。

**訂單單批次流程**:

1. **下單**:選菜餚 + 口味(固定口味 / 已解鎖的指定風味路線)。若砧板、佇列或鍋中已有手動模式的食材,先跳「開啟訂單提示」(見下)。
2. **取料(即時取用,企劃書 N1)**:砧板要下一份時,才取用符合需求的食材:碟子上已處理好的食材**優先**(直接入鍋、不必再上砧板,暫依建議 P4-b),其次冰箱(`FridgeState.Take`,發 `IngredientTaken`,取用者 = 訂單);沒有就等產線產出,並套用訂單加權。**不預先鎖定**冰箱食材,改以 UI 提示「訂單正在等:番茄 ×1」(`OrderStateChanged` 的等待清單)。
   - **待確認(T9)**:同一食材在冰箱多格時取哪一格(建議:左上優先)。
3. **缺料待機**:需求未滿且冰箱與碟子上都沒有可用食材 → 生產鏈待機。玩家可等待、缺料直購(5.8)、或提前烹調。冰箱滿且全是用不到的食材時,依「自動出售」設定處理(見下)。
4. **開煮**:料齊自動開煮,跳過手動模式的停頓。訂單模式不在烹調中預先取料(5.2)。
5. **烹調 → 評分 → 完成**(紀錄 `source = order`、`order_flavor` 依口味),自動進入下一鍋;`pause_pending` 時於此處暫停。
   - **待確認(T10)**:訂單模式每一鍋成菜是否跳出阻塞式完成彈窗(或改為不打斷的提示),企劃書未定。

**訂單模式的自動出售(Should,已定案 2026/11/11,企劃書 N7-①)**:

- **觸發條件**:訂單模式下,某條產線的格子全滿(`FridgeLineStatus.Full`),冰箱與碟子上都沒有任何這一鍋用得到的食材,而且該產線**可能**產出所需食材(類別格產線的類別中根本沒有所需食材時不觸發,避免反覆出售空轉)。
- **行為**:賣掉該產線中**最後產出的那一個**食材(`seq` 最大者;`FridgeState.Take` 後拿到售價,發 `IngredientAutoSold`),空出的格子由產線從當下重新倒數(5.1)。
- **玩家設定**:`auto_sell = unset` 時第一次觸發發 `AutoSellPromptRequested`(兼新手教學,說明「冰箱滿了而且沒有訂單要的食材」),玩家選「自動出售」或「不要,我自己處理」並記住(`AutoSellSettingChanged`);之後照設定執行,可在選項中隨時更改。選 `manual` 時訂單待機,冰箱顯示「已滿」提示。
- 只處理冰箱庫存,不改變任何一鍋的組合,與「不自動替代」不衝突。
- **待確認(T11)**:①指定風味訂單的「用得到的食材 / 所需食材」如何判定(固定口味 = `order_remaining` 內的食材;指定風味的組合在每鍋開始時已生成,建議同樣以 `order_remaining` 判定,但企劃書未明說);②「最後產出」是否包含商店購買、轉換產物(建議:放入格子時也取新 `seq`,視同最新)。

**開啟訂單提示(Should,已定案 2026/11/11;v0.8 依備料模式調整,調整部分暫依建議 P5、P6;企劃書 N7-②)**:

- 開啟訂單模式時,**鍋中**訂單用不到的食材一律丟棄(入鍋不可退回,與烹調模式規則一致),丟棄以售價補償(**暫依建議 P6**);開啟前發 `OpenOrderPromptRequested`。
- **砧板上與佇列中**的食材:先處理完、**放上碟子**,再開始訂單取料(**暫依建議 P5**;2026/11/12 改版取代 v0.9「砧板上丟棄、佇列中退回冰箱」)——訂單開始前要先等砧板清空(敲擊可加速)。
- **碟子上既有的食材**不受影響,保留;訂單用得到時可取用(暫依建議 P4-b)。
- 三個選擇(`OpenOrderPromptAnswered`):「先把鍋裡的煮掉」(= 提前烹調,鍋內變成一道菜,紀錄 `source = manual`)/「丟棄並開始訂單」/「取消」。
- **「用得到」的判定**:固定口味——食材在組合清單內且數量未超出即保留,計入這一鍋;指定風味——生成這一鍋的組合時,把這些食材當作已放入的起始內容(`startContents`),組不出落在指定路線的組合則丟棄。
- **待確認(T12)**:選「先把鍋裡的煮掉」後,訂單是否在該鍋完成後自動開始(建議:是,否則玩家需再按一次下單)。

**提前烹調(Must,已定案;v0.8 取消退回冰箱,砧板與佇列的去向 P1 已定案 2026/12/07;手動與訂單皆適用)**:

- 烹調鈕隨時可按(鍋內 ≥ 1 份才啟用),立即以**當前鍋內內容**開煮;鍋內風味加總 = 最終評分向量,所見即所煮。規則對玩家一句話:「**只有鍋裡的會被煮**」。
- **不再退回冰箱(已定案 2026/11/12;改版取代 v0.9 的「無損退回所屬產線 + 溢出盤」)**:冰箱只透過產線與購買/轉換放入食材,沒有「放回」的流程。
- **砧板上與佇列中的食材(P1,已定案 2026/12/07)**:砧板在烹調中照常處理,開煮當下已在砧板與佇列上的食材處理完後**一律放上碟子**(不論當下模式,**即使鍋子先煮完**),由玩家之後決定加入鍋中或丟棄。訂單未取用的需求取消。
- 訂單模式下提前烹調的成菜,來源仍記為 `order`;之後下一鍋重新照口味執行(固定口味 = 完整組合;指定風味 = 重新生成)。
- 風險與趣味:截斷後向量不完整,可能落到另一條路線、甚至錨定失敗(搭配 Q3 失敗料理可低價出售,是「賭一把」而非懲罰)。

**邊界情況(企劃書 3.4-E)**:

| 情況 | 處理 | 狀態 |
|---|---|---|
| 鍋內 + 碟子 + 砧板 + 佇列已達 10 份 | 冰箱食材不可再點擊放入,提示「鍋已滿」 | 已定案(納入碟子 P7,2026/12/07) |
| 訂單進行中玩家點擊冰箱食材 | 不可上砧板(可出售/轉換/整理);需先暫停訂單,當前這鍋做完後暫停 | 已定案 |
| 訂單模式下冰箱滿且無可用食材 | 依 `auto_sell` 設定;`unset` 時首次觸發跳通知讓玩家選擇 | 已定案 |
| 開啟訂單時砧板/佇列/鍋中有手動食材 | 跳提示:先煮掉/丟棄並開始/取消;訂單用得到的保留;鍋中用不到的丟棄(售價補償);砧板與佇列處理完上碟 | 提示已定案;砧板/佇列去向暫依建議 P5,補償暫依建議 P6 |
| 提前烹調時砧板與佇列中有食材 | 處理完後放上碟子(鍋先煮完也一樣) | 已定案(P1,2026/12/07) |
| 碟子上的食材不想用 | 丟棄,以售價補償 | 丟棄已定案;補償暫依建議 P6 |
| 一鍋煮完時碟子上還有食材 | 保留到下一鍋 | 已定案(P2,2026/12/07) |
| 尚未解鎖任何菜餚 | 訂單按鈕鎖定,提示「先親手做出一道菜」 | 已定案 |
| 指定風味路線為未授權或尚未手動做過 | 不可選 | 已定案 |
| 存檔中的 v1 配方(`recipes`) | 轉為該菜的固定口味候選(4.4 migration) | 已定案 |

**驗收**:M1 結束能以手動點擊做出一道菜(佇列、懸停預覽、烹調/備料模式與碟子、提前烹調的上碟行為正確),切錯食材能靠備料模式救回;M4 結束能以固定口味訂單掛著自己連續煮同一道菜,人回來敲鍵能明顯提速,自動出售設定與開啟訂單提示行為正確。

### 5.4 評分系統(核心規則層,純函式)

**整體管線**:

```mermaid
flowchart TD
    A["本鍋食材清單"] --> B["加總風味向量 F = (酸,甜,苦,鹹,辣)"]
    A --> C{"錨定檢查:<br/>符合任一菜餚的 anchors?"}
    C -- 否 --> F1["失敗料理(已定案)<br/>可低價出售,不進圖鑑"]
    C -- "是(取 specificity 最高者)" --> D{"主導軸判定<br/>max(F) ≥ 1.35 × 第二高?"}
    D -- 是 --> E1["特化路線(主導軸對應)<br/>分數 = 純度 × 強度"]
    D -- 否 --> E2["均衡系<br/>分數 = 均勻度 × 適中度"]
    E1 --> AR{"該路線在<br/>allowed_routes?"}
    E2 --> AR
    AR -- 否 --> F2["判 C 級成菜<br/>(未授權路線,已定案)"]
    AR -- 是 --> G["Rank 對照表"]
    G --> H["Tier + 路線詞綴 + 浮動值<br/>→ DishRecord"]
```

#### 5.4.1 錨定判定(菜餚識別)

- 對所有菜餚定義跑 `anchors` 檢查,收集全部命中者。
- 多重命中 → 取 `specificity` 最高者(定義越嚴格的菜優先);**平手時(v0.6 補充)**依序比較:錨定命中食材的總份數較多者 →(仍平手)資料表定義順序。範例:鍋內蛋×2 + 番茄×3 + 辣椒×1 同時命中「番茄炒蛋」與「香辣炒蛋」(specificity 皆 2),前者錨料 5 份 > 後者 3 份 → 判番茄炒蛋。附錄 B 的菜餚草案即為此情境的測試素材。
- 零命中 → **失敗料理(Q3 已定案,企劃書 4.1)**:失敗料理仍生成一個灰色紀錄,只能低價出售(base 5 金)、不進圖鑑、無詞綴——玩家實驗的成本是「賺得少」而不是「全損」,符合企劃書 3.5「每個產出都有價值」的原則。

#### 5.4.2 路線分類

- `D = max(F)`,`M2 = 第二高軸值`。
- `D ≥ 1.35 × M2` → 該軸的特化路線;否則進入均衡系判定(**已定案**,企劃書 4.3)。
- 兩軸完全同值 → 必然不過 1.35 門檻 → 自動落入均衡系,無需特例。
- 門檻已定案為 1.35,仍保留在調試面板供實測微調。

#### 5.4.3 特化路線計分

```
# 強度(含超標懲罰,已定案納入 M2)
intensity = D / route_cap                             if D ≤ route_cap   # cap 基準 10,來自菜餚定義
          = max(0, 1 - (D - route_cap) / route_cap)   if D > route_cap   # 過猶不及:堆料防禦

# 純度
for 每個非主導軸 i:
    r = F[i] / D
    p[i] = 1                              if r ≤ 0.45   # 幫襯門檻(定案 0.45)
         = max(0, 1 - (r - 0.45) / 0.6)   if r > 0.45   # 衰減寬 0.6
purity = min(p[i])                                      # 最搶戲的軸決定純度

score = purity × intensity            # 0 ~ 1
```

- **超標懲罰(v0.5 定案:prototype 即啟用)**:一行公式、工時可忽略。沒有它,「堆到爆」與「剛好命中 cap」同分,SS 解謎的精準感會被堆料稀釋。
- 衰減寬 0.6 讓純度出現連續中間值(如次軸比 0.5 → 純度約 0.917),S 區間因此有實際落點——v0.1 標記的「S 區間空洞」問題正式解除,分布快照見企劃書 4.6。

#### 5.4.4 均衡系計分

```
active = 該菜餚授權特化路線涉及的風味軸(已定案,企劃書 4.4;非全部 5 軸,理由見下)
uniformity = sqrt( min(F[active]) / max(F[active]) )   # 開根號軟化懲罰(定案);全 0 → 0 分
mean_v     = average(F[active])
moderation = 1                              if band_lo ≤ mean_v ≤ band_hi   # 基準 2.5 ~ 6.5
           = max(0, 1 - 距離 / 1.5)          超出 band 時(衰減寬定案 1.5)

score = uniformity × moderation
```

- **為什麼不用全部 5 軸(Q6 已定案)**:若均勻度算全 5 軸,任何一軸為 0 就 uniformity = 0,等於強迫每道均衡菜都要摻苦味食材——番茄炒蛋要加苦瓜才能走均衡系,顯然不合理。「該菜授權路線涉及的軸」既合理又是資料驅動(設計師在菜餚定義決定)。苦味因此定位為**純干擾軸**(企劃書 4.2):不屬於任何路線,只會拉低純度,是「加錯料」的懲罰載體。
- **均衡系開放條件(v0.6 補充)**:active 軸數 ≥ 2 的菜才可授權 balanced——單一 active 軸時均勻度恆為 1,均衡淪為只看適中度,失去意義。此規則由 Core 的資料驗證(載入 dishes.json 時檢查,並有 EditMode 測試覆蓋)擋下,填錯資料時直接報警。

#### 5.4.5 數值定案與驗證(v0.5,Q5 已結案)

v0.1 在此標記的三個結構問題(範例與公式矛盾、SS=100% 不可達、S 區間空洞)已透過窮舉模擬定案解決,定案參數彙整:

| 參數 | 定案值 | 所在 |
|---|---|---|
| 主導軸門檻 | 1.35 | 5.4.2 |
| route_cap 基準 | 10 | 5.4.3 |
| 幫襯門檻 / 純度衰減寬 | 0.45 / 0.6 | 5.4.3 |
| 超標懲罰 | 開啟(M2 實作) | 5.4.3 |
| 均衡:均勻度開根號 / 區間 / 衰減 | √ / 2.5~6.5 / 1.5 | 5.4.4 |
| 鍋容量(手動與訂單皆同) | 10 份 | 5.3 |
| SS 判定 | score ≥ 0.995 | 5.4.6 |

- 驗證工具:`風味計分模擬_v1.py`(窮舉全組合,對應 5.10),分布快照收錄於企劃書 4.6;食材池變動時改表重跑即可。
- SS 解範例:蛋 + 番茄×2 + 檸檬×2 → 酸 = 10 恰中 cap、次軸甜 2/10 = 0.2 在幫襯線內 → 純度 1 × 強度 1。僅 5 份料、留 5 格堆料誘惑空間,配合超標懲罰構成「精準命中」的解謎手感。
- **C# 移植口徑注意**:模擬腳本將「未授權路線」獨立統計後 `continue` 跳過(僅為快照口徑);遊戲內定案為**判 C 級成菜**(企劃書 4.7),移植 `Game.Core.Scoring` 時不可照抄跳過邏輯,否則玩家會看到菜憑空消失。

#### 5.4.6 Rank 對照(沿用企劃書 4.6,微調)

| Rank | 分數 | 備註 |
|---|---|---|
| SS | ≥ 99.5% | 「= 100%」的浮點安全版(已定案) |
| S | 90% ~ 99.5% | |
| A | 75% ~ 90% | |
| B | 60% ~ 75% | |
| C | < 60% | **已定案**:C 仍算成菜(可賣、進圖鑑),與「失敗料理」(錨定不符)區隔;**未授權路線也判 C 級成菜**(企劃書 4.7) |

### 5.5 完成彈窗與 Tier/詞綴生成

對應參考圖①,顯示欄位:菜名(含路線前綴)、路線標籤、Rank 徽章、Tier 徽章、詞綴數值、製作者、時間、COLLECT 鈕。

**生成邏輯**:

| Rank | Tier | 詞綴數值範圍(示意) |
|---|---|---|
| SS | 5 | +10% ~ +14% |
| S | 4 | +7% ~ +10% |
| A | 3 | +5% ~ +7% |
| B | 2 | +3% ~ +5% |
| C | 1 | +1% ~ +3% |

- 詞綴**種類**由路線決定(Q10 已定案):酸香→酸味食材出現率加成、鮮鹹→鹹味加成、嗜辣→辣味加成、微甜→甜味加成、**均衡系→通用型詞綴(生產速度或金幣加成,二擇一隨機)**——讓均衡系握有人人想要的泛用加成,確保它「與其他路線平起平坐」不是口號。參考圖③層架下方的閃電/金幣/辣椒圖示正好對應這三類。
- 數值在 Tier 範圍內 `uniform` 隨機,生成即寫入 DishRecord,永久鎖定 → 重製賭值的動機成立。

### 5.6 圖鑑(Compendium)

對應參考圖②:網格 + 未發現剪影 + 右側詳情面板(五路線各自最佳 Rank)。

- 資料就是 4.4 的 `compendium` 字典,UI 純讀取。
- **手動最佳 / 訂單最佳(已定案 2026/11/11;11/12 更名,企劃書 5.3/N5)**:訂單做出的菜同樣計入圖鑑,每條路線的最佳 Rank 依 DishRecord `source` 分成「**手動最佳**」與「**訂單最佳**」兩個標記分開呈現(2026/11/12 由「手動達成 / 訂單達成」更名,避免與下方「達成」衝突);首次 SS 等統計也分開計(`stats.manual` / `stats.order`)。
- **用語(N14 已定案 2026/11/12)**:
  - **達成**:解鎖某道菜某條路線的 **SS 評價**,不論手動或訂單(由 `compendium` 推得)。
  - **訂單解鎖**:某道菜某條路線的 SS 由**指定風味訂單**(`source = order` 且 `order_flavor = designated`)隨機產出而解鎖。**固定口味訂單不算**(重播已知組合,評分確定,若也算則任何手動紀錄都能零成本複製)。
  - 邊界(**暫依建議 P9**):該路線已手動達成後,指定風味再開出 SS **也算**訂單解鎖——每道菜每條路線另有一個獨立的 `order_unlocks` 紀錄,至多一次。
- **獎勵(已定案 2026/11/12;Could,隨指定風味)**:
  - **每次訂單解鎖直接給獎**(進度服務發 `OrderUnlocked`,Economy 發放):起測金幣 = 該菜 SS 售價 × 5(番茄炒蛋 ≈ 188 × 5 ≈ 940 金),或等值的類別格/擴格折價券;倍數外部化至 `GameConfig`。
  - **累積訂單解鎖次數達門檻給更特殊的獎勵**:門檻與內容**暫依建議 P10**(prototype 門檻 3 / 6 / 9 次;內容 = 解鎖輸入加速天賦,而天賦本身為 6.5 提案、尚未採用)——本文件只實作計數(`stats.order_unlock_count`)與門檻判定的資料,獎勵內容待 P10 與 6.5 決定後補規格。
  - **未來**:以累積次數設計稱號或 Steam 成就,經 5.11 `StatsService` 對接(成就 = 統計門檻 → API 呼叫)。
- 資料欄位(`source`、`order_flavor`、圖鑑雙標記、`order_unlocks`、分開的 stats)屬 M2/M4;判定與發放隨指定風味為 Could。
- 圖鑑登錄與菜餚解鎖同一時刻(手動首次成菜,5.3)。
- 過濾頁籤 prototype 只做「全部」,分類頁籤留占位。
- 未授權的路線在詳情面板顯示為鎖定圖示(Q11 已定案:顯示)——暗示玩家「這道菜沒有這條路」,降低無效嘗試挫折。

### 5.7 存檔與離線進度

- **存檔**:JSON 寫入 `Application.persistentDataPath/save.json`,時機 = 每次成菜/購買/升級後 + 每 60 秒 + 關閉遊戲時。含 `version` 欄位。
- **讀檔補值(2026/11/10 定案;2026/11/11 依 schema v2 改寫;2026/11/12 依冰箱快照更新)**:`SaveSerializer` 只負責格式(含 v1 → v2 migration,見 4.4),頂層缺欄位一律讀成空白值(0 / 空集合 / null);例外:集合內的單筆資料(records 每筆的必要欄位——v1 的 8 個欄位加 v2 的 `ingredients`、`source`;fridge_slots 每格的 `type`)缺漏視為存檔損毀,拋 `SaveException`,避免損毀紀錄被默默當成失敗料理;讀檔後由 Runtime 的 SaveSystem 依 `GameConfig` 補值:
  - `fridge_slots` 為空 → 建立「初始格數(`GameConfig`,12)」個 `random` 空格(2026/11/11 改版取代「`fridge_capacity <= 0` → 12」:容量 = 格數,不再有獨立容量欄位);
  - `fridge_lines` 缺漏(或單一產線缺漏)→ `FridgeLineSnapshot.Initial`(無倒數、`time_offset` 0;2026/11/12 改版取代「進度 = 0」),第一次 `Tick` 即從當下開始倒數;`input_stats` 缺漏 → `FridgeTapStatsSnapshot.Empty`;
  - `pot_area_mode` 缺漏 → `cook`(暫依建議 P3);`prep_plates` 缺漏 → 空;`auto_sell` 缺漏 → `unset`;`order_unlocks` 缺漏 → 空;
  - 快照欄位不合法(`target_time ≤ start_time`、`time_offset` 為負或非有限值、最近輸入筆數超過總輸入次數)由快照建構子拒絕 → 視為存檔損毀;
  - `last_active == 0` → 不結算離線進度。
- **讀檔時的時鐘回調偵測(已定案 2026/12/04;Core 零件 M1 Step 2 已實作,接線於 M1 Step 9)**:讀檔流程固定為 `FridgeState.Import(快照)` → `ClockRollbackDetector.Check(last_active, now, GameConfig.ClockRollbackThresholdSeconds)` → 若 `IsRollback`,呼叫 `RestartCountdowns(now, speedLevel)` 並記防作弊旗標 → 第一次 `Tick(now, speedLevel)`(離線結算)。倒退未達門檻時不重新倒數,第一次 `Tick` 照常(產線等時間追上)。防作弊旗標的存檔欄位(建議至少含次數、最近一次的時間與倒退秒數)於 Step 9 隨 schema v2 設計(4.4)。
- **離線進度(Could 級,已定案 2026/11/11;2026/11/12 依 30 秒與 `time_offset` 模型更新,企劃書第八章/N12;T14 結案)**:離線**不自動做菜**(訂單自動製作僅在遊戲開啟時運作,離線代煮列為正式版再議),只結算冰箱產出——**依產線把空格填滿**。實作上**不需要另寫離線公式**:讀檔時 `FridgeState.Import(快照)`,接著以當下 Unix 秒呼叫第一次 `Tick(now, speedLevel)`;離線期間實際時間照常前進,每條產線以「有效時間 ≥ `target`」逐格完成並把超出時間帶到下一格,填滿即止——**離線前的既有進度與餘數自然包含在內**(2026/11/12 改版取代 v0.9 的「`floor(elapsed / interval)`」公式)。產出內容沿用 5.1 選擇器(類別格先過濾;無訂單加權)。

  回到遊戲彈一個「離線期間冰箱補了 N 樣食材」的小結算窗(N = 第一次 `Tick` 回傳的產出數)。**v0.8 的「60% 效率 / 10 小時上限」移除**(2026/11/11 改版取代):12 格在 0 級速度約 6 分鐘就會填滿,兩參數已無作用;離線收益上限由格數決定。修改系統時間的收益上限同樣只是「把空格填滿」(企劃書 3.1)。這比模擬整條生產鏈簡單一個數量級,且和「玩家調味不可代勞」的設計自洽。

### 5.8 經濟系統

**升級成本曲線**(通用公式,參數進 JSON):

```
cost(lv)   = base_cost × growth ^ lv        # growth 建議 1.15 ~ 1.25 起測
effect(lv) = 見 5.2 表格(乘法或加法成長)
```

**菜餚售價**(企劃書 6.4 已採納,數值待實測):

```
price = base_price × rank_mult × (1 + tier × 0.05)
rank_mult:SS 3.0 / S 2.2 / A 1.6 / B 1.2 / C 1.0(失敗料理固定 5 金)
```

**成本階梯自動檢查**(把企劃書 3.5 的「經濟鐵律」寫成測試):

```
對每種食材 i:
    cost_fridge  = 產線時間:30 秒 ÷ 速度倍率(2026/11/11 改版取代「可先簡化為 0」;以時間計,不換算金幣)
    cost_convert = 3 × 同家族食材平均 sell_price 的機會成本
    cost_shop    = buy_price
    assert cost_fridge < cost_convert < cost_shop
    assert |convert 實質匯率 − 賣掉再買匯率| 在容許區間

對每道菜 d(v0.9 新增,企劃書 3.5 售價規則):
    assert d.base_price × 1.0 (C 級)> d 的典型組合食材 sell_price 總和
```

  每次改 JSON 數值跑一次,倒掛立即被抓出來——用 30 分鐘的測試碼守住一條設計鐵律,划算。
  - 冰箱一級的成本是「時間」而非金幣,與轉換/商店無法直接比大小;測試以「冰箱成本不含金幣支出」視為恆成立,實際斷言集中在 `cost_convert < cost_shop` 與售價規則。
  - 售價規則的意義:否則「什麼都不煮、全部賣掉」會成為嚴格優勢路徑。
  - **待確認(T15)**:售價規則中「典型組合」的機器可檢定義(企劃書範例:番茄炒蛋 C 級 50 金 vs 10 份食材約 30 金)。建議起測:鍋容量 10 份 × 起始池平均 `sell_price`。
  - 碟子上的食材丟棄時以同樣的售價補償(暫依建議 P6):處理過的食材不會因此變得更值錢,沒有套利空間,不需另加斷言。

**格子 + 產線模型下的補救經濟(已定案 2026/11/11,企劃書 3.5/N9)**:

| 操作 | 行為 |
|---|---|
| 出售 | 換取售價(`FridgeState.Take` 後結帳);空出的格子由產線補位(倒數跟隨最左上空格,5.1)。出售**不會加快產出**,冰箱這一級的成本就是產線時間 |
| 轉換(Could) | 選 3 個同家族食材 → 產出 1 個指定食材,放入**被消耗格子中最左上的一格**;其餘空格由產線補位。UI 做一個最簡下拉選單即可 |
| 一般商店購買 | 需有空格,放入**普通格**中最左上的空格(與冰箱產出的食材無異);普通格全滿時不可購買,提示先出售或使用食材 |
| 缺料直購(Should) | 訂單缺料待機時,缺料圖示一鍵跳轉商店購買該食材;直接送進進行中訂單的取料序列,**不佔格**——「等待換金錢」最直接,也是冰箱全滿時訂單脫困的出口之一 |
| 碟子上的食材丟棄 | 以售價補償(暫依建議 P6),實質上等於出售 |

- **不再有訂單鎖定**:出售/轉換不受訂單限制(v0.8 的鎖定規則廢止,5.1)。
- 「放入格子」(購買、轉換產物)的 `FridgeState` API 尚未實作,見 5.1。
- **待確認(T16,剩餘部分)**:轉換產物落在**類別不符**的類別格時是否允許(例:消耗格為 `vegetable` 類別格,產物為檸檬 `fruit`)——依企劃書字面,格子類別只限制「產出內容」,建議允許。(整理部分已於 2026/11/12 結案:只整理普通格,不再有整理造成的類別不符;溢出盤部分隨溢出盤取消而作廢。)

**冰箱格子(原倉庫,已合併)**:容量 = 格數,**初始 12**(3×4,企劃書 v0.6 定案;2026/11/11 改正舊文「上限初始 50」)。無腐壞(遵企劃書)。

- **擴格只增加容量,不增加產能**(產線一次只倒數一格)。容量的價值:無人看管的時間(0 級速度下普通格 N 格約 N/2 分鐘填滿)、手動解謎的候選數、訂單死結機率下降。
- **擴格定價錨點(企劃書 3.1,2026/11/12 依 30 秒重算)**:以「延長 1 個產出週期的無人看管時間」為單位;以「短暫離開約 10 分鐘」為目標,所需格數 = `10 × 60 × 速度倍率 ÷ 30` = **20 × 速度倍率**——0 級時約 20 格,因此前幾格(12 → 約 20 格)應便宜。擴格需求隨 `fridge_speed` 等比上升,**擴格成本曲線應與速度升級曲線一起設計**,形成「買速度 → 需要更多格 → 再買速度」的交替節奏;同一階段單格價格應明顯低於 `fridge_speed` 升級。實際係數交實測與調試面板。
- **備料區的影響**:碟子最多可放 10 份已處理食材(P2、P7,已定案 2026/12/07),實質上是玩家手動維持、上限 10 份的額外庫存(0 級速度下約 +5 分鐘無人看管時間);擴格定價時要算進去(主要削弱前 10 格的價值)。
- **冰箱類別格(Could 級)**:類別格 = 類別格產線,抽選池依格子的類別過濾(5.1;現行以 `HasCategory`,`type` 加入後改比對 `type`)。解鎖第一個類別格等於多一條獨立產線,冰箱總產能**直接翻倍**,解鎖價格須以「**+100% 產能**」定價,不可當成一般擴格;之後追加的類別格只增加類別格產線的容量。
- **冰箱指定格:暫不採用**(企劃書 3.1,2026/11/10;非延後到正式版)——「免費 + 全指定」直接凌駕成本階梯,轉換與商店會被永久棄用。

### 5.9 展示欄(廚房層架)

對應參考圖③:3 格起步(資料結構支援 5 格,後 2 格顯示鎖定)。

- 玩家從紀錄清單挑 DishRecord 放入;同類詞綴**加法疊加**(prototype 從簡)。
- 加成掛在 EventBus 的全域 modifier 表,冰箱/工作站每次取參數時查表套用——加成來源(層架)與消費端(各系統)解耦,之後加新詞綴種類不用動工作站程式碼。

### 5.10 調試面板與數值模擬(強烈建議列 Should)

每天只有 1.5 小時,**平衡效率就是開發效率**:

- **遊戲內調試面板**(F1 呼出):所有 5.x 提到的常數即時滑桿調整、金幣作弊鈕、時間加速鈕。以 uGUI(或 IMGUI)實作約 3~4 小時。
  - **冰箱與訂單項目(企劃書 3.1/3.4/5.3;v1.0 更新)**:冰箱每個產出秒數(起測 30)、每次輸入扣減秒數(起測 1)、`fridge_speed` 每級加成(起測 0.05)、初始格數(12)、最近輸入保存筆數;指定風味解鎖門檻(製作次數,起測 10)、訂單解鎖獎勵倍數(起測 SS 售價 × 5)、累積獎勵門檻(暫依建議 P10:3/6/9);保底參數(M4 前設計完成前為佔位值);**重置自動出售設定**按鈕(`auto_sell` → `unset`,用於重測首次提示);產線狀態顯示(兩條產線的 `start` / `target` / `time_offset`、最近一分鐘輸入數)。(v0.9 的「溢出盤上限」隨溢出盤取消而移除。)
- **蒙地卡羅/窮舉模擬**:**已完成**——`風味計分模擬_v1.py`(Python 窮舉全組合)已產出定案參數的分布快照(收錄於企劃書 4.6),Q5 據此結案。M2 時將此邏輯移植為 `Game.Core.Scoring` 純函式 + EditMode 測試(注意 5.4.5 的未授權口徑差異);之後食材池擴充,改表重跑即得新快照。原估 4~6 小時中約半數已在企劃側完成,剩餘為 C# 移植工。

**首發測試清單(M2 移植時逐條落地)**:

- Scoring:SS 解範例(蛋+番茄×2+檸檬×2 → SS);Rank 邊界 0.90 / 0.995;幫襯邊界 r=0.45(無罰)與 r=0.46(進衰減);超標 D=11、cap=10 → 強度 0.9;主導平手 → 落均衡;未授權路線 → C 級成菜(**非跳過**);錨定零命中 → 失敗料理;多重命中的 specificity 與份數 tiebreak;均衡 sqrt、band 邊界 2.5 / 6.5、衰減 1.5、active 全 0 → 0 分。
- 冰箱(**已有 EditMode 測試**:`FridgeParamsTests`、`FridgeStateTests`、`FridgeTapLedgerTests`、`UniformIngredientSelectorTests`):倒數落在該產線最左上空格;取用更左上的格子後倒數移過去且 start / target 不變;超出時間帶到下一格、一次可產出多個但不超過空格數;全滿 / 無可產出時取消倒數、恢復時從當下有效時間起算;停產中的輸入不累加 offset;`Tap` 不受倍率縮放;速度變更保留完成比例;`Organize` 只動普通格;快照匯出入往返、格數不符拒絕;輸入統計的總數 / 減少秒數 / 時間窗計數;類別格只產出帶該類別的食材。
- 修飾層選擇器(M4):保底計數兩條產線分開、類別格只計過濾池內食材;訂單加權下缺料項的命中期望顯著上升;保底的體驗指標(乾旱長度 P95/P99、連出 ≥ 3 次頻率等)以模擬量測(企劃書 3.1 提案的驗收方式,方案確定後落地)。
- Orders(M4/Could):手動成功成菜解鎖、失敗料理不解鎖;製作次數達門檻解鎖指定風味;自動出售賣 `seq` 最大者、類別不含所需食材時不觸發;開啟訂單時「用得到」的保留判定與砧板/佇列上碟;提前烹調時砧板與佇列食材上碟;備料區統一上限 ≤ 10;`DesignatedComboGenerator` 產出的組合經 `Scoring.Evaluate` 必為指定菜 + 指定路線;訂單解鎖只認指定風味、每道菜每條路線至多一次。
- Save:v1 → v2 migration 往返測試(4.4)。
- Economy:附錄 B 九種食材的成本階梯不倒掛(自動化斷言,對應 5.8);各菜 C 級售價 > 典型組合食材售價總和。
- **黃金對拍**:以 C# 重跑 `風味計分模擬_v1.py` 的同池窮舉,各 Rank 分布計數與 Python 快照**逐格相等**——移植正確性的終極驗證,一條測試抓完所有搬運錯誤。

### 5.11 Steam 預留接口(已定案:runtime 零整合)

不引入任何 Steamworks 相依;以下四個純本地接口保住正式版的接線路徑,正式版整合(Steamworks.NET 或 Facepunch.Steamworks)估 3~5 個工作天,屬「接線」而非「重構」:

| 接口 | 內容 | 正式版接線方式 | 排程 | 工時 |
|---|---|---|---|---|
| 雲端存檔就緒 | 固定路徑單一 JSON 存檔 + `version` 欄位(既有設計) | Steam 後台設定 Auto-Cloud 同步路徑,零程式碼 | 既有 | 0h |
| `IPlayerIdentity` | 介面回傳玩家名稱;prototype 實作 = 本地暱稱 | 換成回傳 Steam persona,呼叫端不動 | M0 | 0.5h |
| `ComputeKitchenScore` | 廚房評分集中式純函式,結果寫入存檔並於 UI 顯示本地分數 | 同一數字上傳排行榜 API(客戶端算分的防作弊為正式版獨立議題) | M3 | 2h |
| `StatsService` | 累計統計寫入 `save.stats`(首次達成、累計成菜數、圖鑑完成率等;v0.9 起依來源 `manual` / `order` 分開計;v1.0 加入**訂單解鎖累積次數**與**玩家輸入統計**——生涯輸入次數、累積減少時間,來自 `input_stats.player`) | 成就 = stats 門檻 → API 呼叫的映射表(含「訂單解鎖累積 N 次」);排行榜上傳前以玩家輸入統計作為防作弊判讀依據(prototype 只記錄、不處罰) | M3 | 1.5h |

> 事後真正救不回來的坑只有兩個:「存檔格式亂長」與「分數計算散落各處」——前者由 `version` + migration 紀律守住,後者由集中式純函式守住,皆已內建於架構原則。

---

## 六、美術資源管線

### 6.1 現況認知:Gemini 參考圖是 mockup,不是素材

五張參考圖確立了風格語言(9.2 的規則歸納得很好),但**不能直接當遊戲素材**:1024 插畫的像素格線不齊、無法乾淨切片、文字烘死在圖裡(無法改字/本地化)、多張圖之間元件不完全一致。

### 6.2 Prototype 素材策略

| 資產類型 | 做法 |
|---|---|
| UI 面板/按鈕 | 引擎內以 9-patch 重繪:奶油底、深藏青描邊、膠囊造型——遵企劃書 9.2 規則,一套 panel 全遊戲共用 |
| 食材/菜餚圖示 | 免費像素素材包佔位(如 Kenney、itch.io CC0 包),或 16×16 自繪色塊;prototype 階段醜沒關係,尺寸與掛點先定 |
| 中文像素字型 | **已定案:單一字型 Fusion Pixel 12px(monospaced,zh_hant;2026/12/10 由 proportional 改為 monospaced,與既有 UI 一致、數字等寬)**,OFL-1.1 個人/企業皆可免費商用、可隨遊戲販售;`LICENSE-OFL` 檔隨專案保存。zpix 商用需另購授權,不採用。TMP 設定見 6.4 |
| 動畫 | 飛行 = Tween 曲線;切菜/烹調回饋 = 2~3 幀輪播 + 按鍵時的縮放抖動(juice),不畫精緻幀動畫 |

### 6.3 正式版備忘(不在 prototype 範圍)

- 若正式素材採 AI 生成或 AI 輔助,Steam 上架時需在內容問卷中揭露 AI 生成內容——先記著,影響之後的美術路線決策(全自繪/外包/AI 輔助+人工重繪)。
- 參考圖①~⑤ 屆時作為外包/重繪的視覺規格書使用,價值不變。

### 6.4 字型與 TMP 設定(已定案)

**單一字型策略**:全遊戲僅用 Fusion Pixel 12px,設為 TMP Settings 的 Default Font Asset(集中引用,日後想換是一處改)。若後期實測小字說明閱讀性不足,才為「長說明文字」這個角色引入第二字型——按角色分配、絕不同一文字塊混用。

**授權義務(OFL-1.1)**:出貨時附上 `LICENSE-OFL`(遊戲目錄或 credits);字型檔不可被單獨販售(隨遊戲捆綁販售允許);若修改字體,衍生版須同樣以 OFL 釋出且不得沿用保留名稱「Fusion Pixel / 縫合像素」。

**匯入路線**:一律走 TTF,不走 BMFont/.fnt(TMP 無官方匯入管道,轉換工具相容性差,為已知棄坑路線)。

- **方案一:Dynamic 動態圖集(先用這個解卡)**——TTF 右鍵 → Create > TextMeshPro > Font Asset;Atlas Population Mode = Dynamic、勾 Multi Atlas Textures。中文字執行期動態進圖集,免烤全字集;代價是 SDF 邊緣稍柔。
- **方案二:Raster 靜態圖集(打磨期銳利化)**——Font Asset Creator:Sampling Point Size = 原生整數倍(24 或 48)、Padding 1~2、Render Mode = RASTER_HINTED、Character Set 只烤所需字集;UI 字級一律用 12 的整數倍、Canvas 整數縮放、文字座標對齊整數。
- **組合技(最終形態)**:方案二為主字型 + 方案一設為 TMP Fallback,銳利且缺字自動兜底,不出方框。

### 6.5 解析度與像素完美(起手設定)

> **時程(2026/11/09 定案,D5)**:本節設定於 **M1** 套用。M0 現況為 Assets PPU 100、Upscale RT 關閉,與下表不符;改 PPU 會影響 sprite 匯入尺寸與畫面配置,故不納入 M0 驗收。

| 項目 | 設定 |
|---|---|
| 參考解析度 | **480 × 270**(1080p 的整數 1/4;×2 / ×3 / ×4 對應 960×540 / 1440×810 / 1920×1080,×8 到 4K)|
| 字型座標 | Fusion Pixel 12px 在此座標系即原生尺寸,1080p 實際顯示高 48 螢幕像素,閱讀性充足;標題層級用 24 |
| Pixel Perfect Camera | Reference Resolution 480×270;**Upscale Render Texture 開啟**(先渲染至 480×270 再整數放大,杜絕縫線與抖動)|
| Canvas | Screen Space - Camera 綁定同一相機;Canvas Scaler = Constant Pixel Size(渲染目標已固定,不再二次縮放)|
| Texture | Filter Mode = Point、Compression = None;Sprite PPU 全專案統一(建議 16)|
| 視窗 | 預設全螢幕;視窗模式僅提供整數倍選項 |

此節為起手式;M1 實測若見模糊或抖動,優先排查「非整數座標」與「非整數縮放」兩個嫌疑犯。

---

## 七、里程碑計畫(13 週 / 約 170 小時)

```mermaid
gantt
    title Prototype 13 週開發計畫
    dateFormat  YYYY-MM-DD
    axisFormat  %m/%d
    section M0 基礎
    引擎建置+資料層+EventBus       :m0, 2026-11-09, 7d
    section M1 生產鏈
    冰箱產線/手動取料/工作站/烹調備料模式/提前烹調/全局加速 :m1, after m0, 21d
    section M2 評分
    錨定/分類/計分/Rank/彈窗/詞綴    :m2, after m1, 14d
    section M3 經濟
    出售/升級/商店/擴格/整理普通格/階梯測試/保底設計 :m3, after m2, 14d
    section M4 系統
    圖鑑/展示欄/固定口味訂單/修飾層(含保底)/調試面板 :m4, after m3, 14d
    section M5 收尾
    存檔/離線/模擬平衡/打磨/緩衝     :m5, after m4, 21d
```

| 里程碑 | 週次 / 日期 | 內容 | 完成判準(可玩驗收) | 工時 |
|---|---|---|---|---|
| M0 | 1<br>11/09–11/15 | Unity 專案建置(套件 + 拆 asmdef)、JSON 定義資料層(9 食材 + 3 菜餚,照本文件附錄 B 填)、EventBus、存檔骨架、IPlayerIdentity | 讀得到資料、印得出食材 | 14h |
| M1 | 2~4<br>11/16–12/06 | 冰箱 12 格 + 普通格產線(左上優先、30 秒、輸入 −1 秒、`time_offset` 倒數;**Core `FridgeState` 已完成**,剩 Runtime 接線與 UI)→ 手動點擊取料(砧板佇列)→ 砧板 → 鍋子區(烹調/備料模式、碟子)全流程、飛行演出、鍋內加總與懸停預覽、提前烹調、全局按鍵加速;存檔 schema v2 與 v1 migration | 能以手動點擊做出一道菜,敲擊有感,切錯食材能靠備料模式救回 | 44h(**待重估**) |
| M2 | 5~6<br>12/07–12/20 | 評分全管線、完成彈窗、DishRecord(含食材組合與來源)、Tier/詞綴 | 同一道菜能做出不同路線不同 Rank,彈窗正確 | 26h |
| M3 | 7~8<br>12/21–01/03 | 出售(空格由產線補位)、升級商店(參考圖④,含 `fridge_speed`)、食材商店(含缺料直購)、擴格、整理普通格、成本階梯測試、ComputeKitchenScore + StatsService;**保底數值設計(模擬,M4 前完成,5.1)** | 金幣循環轉得起來,升級有推進感 | 28h |
| M4 | 9~10<br>01/04–01/17 | 圖鑑(參考圖②,手動最佳/訂單最佳標記)、展示欄(參考圖③)、**菜餚解鎖 + 固定口味訂單 + 自動連續製作 + 自動出售設定 + 開啟訂單提示**、修飾層(含保底)、調試面板 | 加成生效;圖鑑正確累積;掛著會自己煮(以固定口味訂單驗收) | 36h(**待重估**) |
| M5 | 11~13<br>01/18–02/07 | 存檔完善、離線產出(依產線把空格填滿)、蒙地卡羅平衡、手感打磨、**緩衝**;(Could)指定風味與訂單解鎖獎勵、爆擊天賦(企劃書 6.5 提案,採用後才列入) | 30 分鐘完整遊玩不壞檔、Rank 分布合理 | 22h |
| 合計 | | | | **170h** |

> **v1.0 註記(2026/11/12)**:里程碑內容依企劃書 v0.8 第十章重排,日期沿用 7.2。M1 範圍比 v0.8 技術文件增加(產線、`time_offset` 倒數、佇列、烹調/備料模式與碟子、飛行演出、懸停預覽、全局加速、存檔 v2 migration;v0.9 的溢出盤已由烹調/備料模式取代),其中冰箱產線 Core 已提前完成;M3 新增保底數值設計(需模擬工具支援,M4 前完成);M4 由「配方自動重複」改為訂單整套。**M1 / M4 工時需由開發端重估**,各里程碑工時暫沿用 v0.8 數字,重估後若超出 170h,先砍 Could 項、再動用 M5 緩衝。Could 項(類別格、轉換、離線、指定風味與訂單解鎖獎勵)只在緩衝有剩時做。

**進度原則**:

- 每個里程碑結尾都是「可玩狀態」,任何時候喊停手上都有東西。
- M1 是手感驗證點:如果敲擊不好玩,問題要在第 4 週暴露,而不是第 12 週。
- Could 級項目(離線/轉換/類別格/指定風味)只在 M5 緩衝有剩時做,砍掉不影響驗證目標。
- 平日 1.5h 適合做小顆粒任務(UI 接線、JSON 填數值、修 bug);假日 4h 留給需要連續思考的系統(評分、狀態機)。建議把任務先按此粒度拆進待辦清單。

### 7.1 現況對齊(2026/07/05)

專案已先行開工(Gemini 協作),M0 完成約七成,已有 2 種食材資料。缺項補課排程如下——**既有可運作的程式不重寫,缺項只在新接縫引入**:

| 缺項 | 補課時點 | 工時 |
|---|---|---|
| EventBus(static C# event 集線器,新功能一律走它) | 進 M1 前 | 1 個平日時段 |
| 存檔骨架(`SaveData` + `version` + JSON 往返測試) | M1 期間 | 1 個平日時段 |
| IPlayerIdentity | M2 前 | 0.5h |
| 其餘 7 種食材 + 3 菜餚資料(照本文件附錄 B) | M2 評分測試前 | 1~2 個平日時段 |
| 字型:Fusion Pixel 12px + TMP Dynamic(6.4 方案一) | 立即(解卡項) | 1 個平日時段 |

跨 AI 協作原則:本文件與企劃書為兩個 session 間的單一事實來源,任一側定案後回寫另一側(版本紀錄互相對齊)。

### 7.2 時程重排(2026/11/08)

原排程(07/06 起算)已過期,以 **2026/11/09(一)為第 1 週**重排;每週 15.5h、總 170h 維持不變,里程碑內容與工時不變。7.1 的缺項表仍有效,補課時點相對於新週次。(2026/11/11、11/12:日期不變;里程碑內容已依企劃書 v0.7 / v0.8 改版,**M1 / M4 工時待重估**,見第七章表下註記。)

| 日期風險 | 落點 | 對策 |
|---|---|---|
| 聖誕 / 跨年 | M3(12/21–01/03) | 假期工時變多則把 M4 部分項目前移;變少則先吃 M5 緩衝,不壓縮 M4(見第八章風險「M4 固定口味訂單被擠掉」) |
| 農曆年(除夕 2027/02/05) | M5 最後一週 | M5 實際可用約 2.5 週;必要時結案日延至 02/14 |
| M0 範圍增加 | 第 1 週 | 現有程式依 2.3 拆分 Core / Runtime 兩個 asmdef(資料夾沿用、不搬遷),估 +2~4h,可能溢出至第 2 週,由 M5 緩衝吸收 |

另:專案的 Enter Play Mode Options 雖已勾選啟用,但 `m_EnterPlayModeOptions: 0`(未停用任何重載)= **目前每次 Play 仍會重載 Domain 與 Scene**,static 狀態不會跨 Play 殘留(2026/11/09 更正)。為了日後改成「不重載 Domain」以加速進入 Play 時不出錯,EventBus 等 static 集線器仍須提供重置入口,由 View 側在 `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` 呼叫,並在重置後重新接上錯誤回報掛點(Core 不引用 UnityEngine)。

---

## 八、風險清單

| 風險 | 影響 | 對策 |
|---|---|---|
| 評分系統調不好玩 | 核心賣點失效 | 5.10 模擬工具先行;數值全外部化;M2 結束即找 1~2 人試玩 |
| 範圍蔓延(想做正式版功能) | 3 個月做不完 | 1.3 的 Won't 清單具約束力;新想法一律記進「正式版備忘」不動工 |
| 碎片時間開發的重啟成本 | 有效工時低於帳面 | 任務顆粒 ≤ 1.5h;進度與下一步記錄於待辦清單 |
| M4 固定口味訂單被時程擠掉 | 放置感未經驗證,prototype 結論失真 | M5 緩衝優先讓給 M4;必要時砍 Could 項(轉換/類別格/離線/指定風味) |
| M1 範圍增加(v1.0:產線與 `time_offset`、佇列、烹調/備料模式與碟子、飛行演出、懸停預覽、全局加速、存檔 v2 migration) | 手感驗證點延後,壓縮後續里程碑 | M1 工時重估(冰箱產線 Core 已完成,可抵銷一部分);懸停預覽與備料區可在 M1 尾端以最簡版落地,打磨移到 M5 |
| 保底數值設計未於 M4 前完成 | 小樣本隨機的乾旱/連發體驗未處理,M4 修飾層只能用佔位值 | 排入 M3、以模擬工具量測;設計方向(企劃書 3.1 提案)需先由使用者確認 |
| 中文像素字型授權/覆蓋問題 | UI 全面重工 | **已解除**:定案 Fusion Pixel 12px(OFL-1.1 可商用,見 6.4),餘下僅需實測繁中顯示 |

---

## 九、決策狀態

### 9.1 已定案(2026/07/03 討論)

| 編號 | 問題 | 決議 |
|---|---|---|
| Q1 | 引擎 | **Unity + C#**(2022.3 LTS 或 Unity 6 LTS,鎖版開發);細節見第二章 |
| Q2 | 配方組成 | **手動 + 訂單並存**(手動 M1;固定口味訂單 M4;指定風味 Could);鍋滿自動成菜出局;見 5.3(2026/11/11 改版取代「冰箱訂單制 + 配方自動重複」) |
| Q4 | Steam | **runtime 零整合 + 四個預留接口**(約 4h,排入 M0/M3);見 5.11 |
| Q7 | 按鍵加速範圍 | **全局加速**:每一次按鍵/點擊同時加速冰箱產線(−1 秒,不受倍率縮放、不被數值修飾)、砧板與鍋子;訂單模式的跨批次流水線不做(2026/11/11 改版取代「加速當前活動階段」;見 5.2) |
| Q8 | 辣味 | **正式列為第五風味軸** |
| Q9 | 風味加總顯示 | **顯示**:鍋內即時顯示,手動懸停冰箱食材時預覽放入後的加總;正式版再議揭露程度(2026/11/11 改版:冰箱訂單 UI 已廢,改為懸停預覽) |
| — | 倉庫 × 冰箱庫存 | **合併為同一實體**:冰箱格子即庫存,容量 = 格數(初始 12),擴充 = 解鎖格子 |
| — | 開煮時機 | **手動模式等玩家按烹調鈕;訂單模式料齊自動開煮** |
| — | 提前烹調界線 | **甲:鍋內為準**——只有鍋裡的會被煮;**不再退回冰箱**(2026/11/12 改版取代「無損退回 + 溢出盤」),砧板與佇列中的食材處理完上碟(P1,已定案 2026/12/07);訂單未取用的需求取消 |
| — | UI 字型 | **單一字型 Fusion Pixel 12px**(OFL-1.1 可商用);TMP 設定見 6.4 |
| Q3 | 錨定失敗處理 | **失敗料理低價出售**(base 5 金),不進圖鑑、無詞綴(企劃書 4.1) |
| Q5 | 計分數值結構 | **全參數定案**(見 5.4.5 彙整表),窮舉模擬驗證,分布快照存企劃書 4.6 |
| Q6 | 均衡系計算軸 | **該菜授權特化路線涉及的軸**;苦味為純干擾軸(企劃書 4.2/4.4) |
| — | 鍋容量 | **10 份**(手動與訂單皆同,企劃書 3.3),與 route_cap 基準對齊 |
| — | C 級與未授權 | **C 算成菜(可賣、進圖鑑);未授權路線判 C**(企劃書 4.6/4.7) |
| — | 超標懲罰 | **prototype 即啟用**,納入 M2(5.4.3) |
| Q10 | 均衡系詞綴 | **泛用型:生產速度或金幣加成,二擇一隨機**(5.5) |
| Q11 | 圖鑑未授權路線 | **顯示鎖定圖示**(5.6) |

### 9.1.1 已定案(2026/11/11,企劃書 v0.7 冰箱與訂單改版)

| 編號 | 問題 | 決議 | 本文件 |
|---|---|---|---|
| — | 冰箱模型(11/10) | **12 格(3×4)= 庫存**,每格 1 個,容量 = 格數;擴充 = 解鎖格子;單一冰箱 + 多格 | 5.1、4.4 |
| — | 掌控力終點(11/10) | **止於類別格**;指定格**暫不採用**(非延後) | 1.3、5.8 |
| N1 | 訂單食材來源 | 先取冰箱現有,不足以訂單加權等待;**即時取用、不預先鎖定**(v0.8:碟子上的食材也可取用,暫依建議 P4-b) | 5.3 |
| N2 | 固定口味 | 玩家自己手動做過的一份組合,預設第一次手動成菜,可改選 | 5.3、4.4 |
| N3 | 指定風味 | 限「授權且已手動做過」的路線;每鍋隨機生成、只保留落在該路線者;優先用冰箱現有、只加權錨定;可暫以輪播過渡 | 5.3、3.3 |
| N4 | 解鎖 | 手動成功一次 → 解鎖訂單;製作次數(手動 + 訂單)達 10 → 解鎖指定風味 | 5.3 |
| N5 | 訂單成菜計入 | 計入圖鑑,依來源分開標記(v0.8 更名「手動最佳/訂單最佳」;獎勵改依「訂單解鎖」,見 9.1.2) | 4.3、5.6 |
| N6 | 調味自主權 | 「系統不得在玩家未授權時改變玩家的調味」,附四項保證(不自動替代等) | 5.3 |
| N7 | 冰箱沒有空格 | ①訂單模式自動出售最後產出者(玩家設定,首次跳提示);②開啟訂單提示(丟棄訂單用不到的已處理食材;v0.8 丟棄範圍與補償見 P5、P6);~~③提前烹調退回無空格 → 溢出盤~~(2026/11/12 取消,改為烹調/備料模式) | 5.3 |
| N8 | 手動與訂單 | 互斥,暫停於當前這鍋做完後生效;手動連續點擊排入砧板佇列;所有點擊皆算加速,例外為按住自動重複與文字輸入 | 5.2、5.3、3.2 |
| N9 | 補救經濟 | 出售後產線補位;一般購買需普通格空格;缺料直購不佔格;轉換產物放被消耗格最左上;C 級售價 > 典型組合食材售價總和 | 5.8 |
| N10 | 類別格範圍 | 只開放食材類型,不開放風味家族 | 5.1、4.1 |
| N11 | 預覽 | 懸停冰箱食材時預覽放入後的加總(v0.8 延伸到碟子上的食材,暫依建議 P8-b) | 5.3 |
| N12 | 範圍 | 固定口味訂單 Should(M4)、指定風味 Could;離線 = 依產線填滿空格,移除 60% / 10 小時 | 1.3、第七章、5.7 |
| N13 | 產出模型 | 普通格/類別格兩條產線,各一次倒數一格、落在最左上空格並帶進度跟隨;可整理;輸入 −1 秒、`fridge_speed` 作用於基礎秒數;**全局加速**;擴格只增容量(v0.8:基礎秒數 60 → 30、整理只作用於普通格,見 9.1.2) | 5.1、5.2 |

### 9.1.2 已定案(2026/11/12,企劃書 v0.8)

| 項目 | 決議 | 本文件 |
|---|---|---|
| N14 訂單解鎖與獎勵 | 「達成」= 解鎖某菜某路線的 SS(不論來源);「訂單解鎖」= 該 SS 由指定風味訂單開出(固定口味不算);每次訂單解鎖直接給獎(起測 SS 售價 × 5);累積次數給更特殊的獎勵;未來對接稱號 / Steam 成就;圖鑑標記更名「手動最佳/訂單最佳」 | 5.6、4.3、4.4 |
| 產線秒數 | 60 → **30 秒**,可調 | 5.1 |
| 倒數計算(T3) | `time_offset` 有效時間模型;`E ≥ target` 判定完成;**超出時間帶到下一格**;停產不存時間;資料兼作輸入統計與防作弊(prototype 只記錄) | 5.1、4.4 |
| 保底(T5) | 兩條產線分開計算;需專門設計,M4 前以模擬完成數值 | 5.1 |
| 整理格子(T16 整理部分) | 只作用於普通格,類別格不提供整理 | 5.1 |
| 隨機的自然平衡(T17) | 初期重複是常態;食材池擴充後新食材報酬較高,隨機自然平衡,不另設壓抑重複的系統 | 附錄 B.1 |
| 取消溢出盤與「退回冰箱」 | 改為鍋子區烹調模式/備料模式兩張桌子;飛行演出持續存在;烹調模式入鍋不可退回;備料模式上碟,可丟棄或加入鍋中(含全部加入);備料區上限 = 鍋內剩餘可放入數量 | 5.3、3.0 |
| −1 秒不受修飾 | 不受速度倍率影響、不直接被數值修飾;輸入強化改由天賦/能力提供(天賦本身為提案) | 5.1、5.2 |

### 9.1.3 已定案(2026/12/04–12/07,企劃書 v0.9–v0.10)

| 項目 | 決議 | 本文件 |
|---|---|---|
| 系統時鐘被往回調(2026/12/04) | 視為作弊;local 只做最基本偵測:倒退超過門檻(起測 60 秒,`GameConfig`)時產線從當下重新倒數並記防作弊旗標,小幅倒退照舊等時間追上;權威判定留給未來伺服器(Source of Truth)。Core 零件於 M1 Step 2 實作,讀檔時接線於 Step 9。防作弊「視覺上限」(刀/鍋燒熱)為待細化方向(企劃書 R1),不在 M1 範圍 | 第三章「時間來源」、5.1、5.7 |
| T18 `time_offset` 範圍(2026/12/05) | 以實作為準:每條產線各一個 `time_offset`,只在該產線正在倒數時累加;停產期間的輸入只記入輸入統計。企劃書 3.1 已改寫 | 5.1、4.4 |
| 生涯累積減少時間的口徑(Q4,2026/12/05) | 延後到類別格上線時再定,定案前維持現行實作(各產線加總) | 5.1 |
| 滑鼠點擊時機(2026/12/06) | 按下瞬間就算:`InputTapped` 與會改狀態的 UI 點擊(冰箱格取料等)都在按下時生效,同一下點擊同一幀先 Take 再 Tap;滑鼠左、右、中鍵皆算一次輸入,滾輪不算;側鍵與手把暫定不算 | 3.2 |
| P1、P2、P7、P8-a(2026/12/07) | 照建議定案:烹調中砧板照常處理、處理完一律上碟;碟子跨鍋保留;統一上限鍋內 + 碟子 + 砧板 + 佇列 ≤ 10(烹調中鍋內不計);去向依處理完成當下的模式 | 5.2、5.3、4.4 |
| 提前烹調後鍋先煮完(2026/12/07) | 開煮當下已在砧板 / 佇列的份數處理完後一律上碟,即使鍋已煮完(`board_plate_bound`);烹調中才排入的,烹調中完成 → 碟子、煮完後完成 → 依當下模式;同刻同時完成時先結算砧板 | 5.2、5.3、4.4 |
| 工作站溢出進度(2026/12/07) | 砧板完成時多出的進度(被動與敲擊)帶到下一份,佇列空則不保留;鍋子煮完多出的丟棄 | 5.2 |
| 碟子排列(2026/12/07) | 緊密清單,移除後後面往前補 | 4.4、5.3 |
| `chain_state` 欄位(2026/12/07) | 新增 `board_item`(`board_queue` 只含等待中)、`cooking`、`board_plate_bound`;進度改用工作量單位 | 4.4 |
| 烹調中碟子入鍋(2026/12/07) | 不行:烹調進行中碟子上的食材不能加入鍋中(單個與全部皆不可),煮完後才能放入下一鍋;烹調中仍可丟棄 | 5.3 |
| 調試面板改參數(2026/12/07) | 改 `work_required` 保留完成比例;調小鍋容量不丟食材、只擋新的排入 | 5.2 |
| 同一下點擊開始砧板工作(2026/12/07) | 算進砧板進度:Runtime 先排入砧板再套用敲擊(Step 7) | 5.2、3.2 |

**暫依建議(企劃書 v0.8 P1~P11;本文件正文依建議撰寫,回答後改寫。P1、P2、P7、P8-a 已於 2026/12/07 定案,見上表)**:

| # | 題目 | 建議(正文採用) | 本文件 |
|---|---|---|---|
| P1 | 烹調中/提前烹調時砧板與佇列中的食材去向 | **已定案 2026/12/07**:烹調中砧板照常處理,處理完一律上碟;訂單模式不在烹調中預先取料 | 5.2、5.3 |
| P2 | 備料區是否跨鍋保留 | **已定案 2026/12/07**:保留並寫入存檔 | 4.4、5.3 |
| P3 | 鍋子區預設模式 | 記住上次選擇,首次為烹調模式 | 4.4、5.3 |
| P4 | 訂單模式與備料區 | a:訂單模式固定烹調模式;b:碟子上的食材保留,訂單用得到時優先取用 | 5.3 |
| P5 | 開啟訂單時砧板與佇列的食材 | 鍋中用不到的丟棄;砧板與佇列先處理完上碟,再開始取料 | 5.3 |
| P6 | 丟棄是否補償 | 以食材售價補償(= 出售) | 5.3、5.8 |
| P7 | 備料區超出上限 | **已定案 2026/12/07**:統一上限:鍋內 + 碟子 + 砧板 + 佇列 ≤ 10(烹調中鍋內不計) | 5.2、5.3 |
| P8 | 備料模式的流向與預覽 | a:依處理完成當下的模式(**已定案 2026/12/07**);b:懸停碟子食材也顯示預覽 | 5.3 |
| P9 | 已手動達成後指定風味再開出 SS 算不算訂單解鎖 | 算;每道菜每條路線獨立紀錄,至多一次 | 5.6、4.4 |
| P10 | 累積訂單解鎖的特殊獎勵 | 門檻 3/6/9;內容 = 解鎖輸入加速天賦(天賦本身為提案) | 5.6 |
| P11 | 類別格可選類型門檻 | 該類型在已解鎖池中至少 3 種 | 4.1、5.1 |

### 9.2 待決策

**設計待決策(2026/11/12)**:N14 已定案(9.1.2)。目前未決的設計項目:

- **P1~P11**(9.1.2 表,暫依建議撰寫):使用者回答後依結果改寫對應段落。
- **提案(待使用者確認,本文件不寫規格)**:
  - **輸入加速天賦**(企劃書 6.5,5 個方案:A 爆擊、B Fever 計量條、C 連擊、D 回歸蓄能、E 節拍;企劃書建議 prototype 只做 A 為 Could)。採用後需補:天賦效果的事件 / 來源記錄(`input_stats` 新增來源鍵)、與 `auto_tap_rate` 的分工、速度比守則(主動 / 放置約 8~10 倍以內)的調試面板監看。
  - **保底設計方向**(企劃書 3.1:漸進權重為主體、連發抑制、極高硬門檻作安全網、洗牌袋為替代)。數值於 M4 前以模擬定案(排入 M3),目前程式只有佔位。

**待確認(實作細節,企劃書未定)**——各項於本文對應段落標示並附建議;確認前不實作相關分支:

| # | 項目 | 狀態 | 所在 |
|---|---|---|---|
| T1 | `categories` 的大類標籤是否移除、改由 `type` 單一承載 | 待確認 | 4.1 |
| T2 | v1 → v2 migration:庫存超出格數(溢出盤取消後建議以售價折現)、舊 records 補值、既有紀錄是否視為已解鎖與回填製作次數、失敗料理舊配方 | 待確認 | 4.4 |
| T3 | 輸入 −1 秒超過當前格剩餘時間時,多出秒數是否帶到下一格 | **已結案 2026/11/12**:帶到下一格(`time_offset` 模型,企劃書 3.1),已實作 | 5.1 |
| T4 | 類別格在網格中的出現方式(新增格/改既有格、位置)與類別能否更改 | 待確認 | 5.1 |
| T5 | 保底計數兩條產線共用或分開 | **已結案 2026/11/12**:分開;類別格產線只計過濾池內食材 | 5.1 |
| T6 | 製作次數是否計入失敗料理、提前烹調後判為他菜的成菜 | 待確認 | 5.3 |
| T7 | 指定風味候選組合的份數範圍、嘗試上限內組不出時的行為 | 待確認 | 5.3 |
| T8 | 恢復訂單時砧板/佇列/鍋中/碟子上有手動食材,是否比照開啟訂單提示 | 待確認 | 5.3 |
| T9 | 訂單取料時同一食材在冰箱多格,取哪一格(碟子優先已由 P4-b 暫定;溢出盤部分隨溢出盤取消而作廢) | 待確認 | 5.3 |
| T10 | 訂單模式每鍋成菜是否跳阻塞式完成彈窗 | 待確認 | 5.3 |
| T11 | 指定風味訂單的「用得到/所需食材」判定;「最後產出」是否含購買/轉換者(「退回者」隨退回冰箱取消而作廢) | 待確認 | 5.3 |
| T12 | 選「先把鍋裡的煮掉」後訂單是否自動開始 | 待確認 | 5.3 |
| T14 | 離線結算是否計入既有產線進度與餘數 | **已結案 2026/11/12**:計入(由 `time_offset` 模型自然包含,企劃書第八章) | 5.7 |
| T15 | 售價規則「典型組合」的機器可檢定義 | 待確認 | 5.8 |
| T16 | 轉換產物落在類別不符的類別格是否允許 | **部分結案 2026/11/12**:整理只作用於普通格(整理部分結案);溢出盤部分作廢;**轉換產物部分仍待確認** | 5.8 |
| T17 | 起始池中 `protein` / `fruit` 各只有 1 種食材,該類別格實質等於指定格 | **已結案 2026/11/12**:重複是常態、隨食材池擴充自然平衡(企劃書 3.1);可選類型門檻另見 P11(暫依建議) | 附錄 B.1 |
| T18 | **企劃書與實作差異 ①:`time_offset` 的範圍**。企劃書 3.1:全冰箱共用**一個** `time_offset`,停產期間的點擊「仍計入 `time_offset`(統計照記)」但不轉成產能。實作:**每條產線各一個** offset,只在該產線正在倒數時累加;停產期間的輸入只記入 `FridgeTapLedger`(輸入次數 +1、減少秒數 0)。由於停產的產線恢復時一律「以當下有效時間重新起算」,**兩種做法對產出的可觀察行為相同**,差異只在統計怎麼算(全冰箱 offset 會包含停產期間的點擊秒數;實作的 offset 只含實際推進倒數的秒數,總輸入次數另由帳本計)。需決定以哪一邊為準(改程式或改企劃書文字) | **已結案 2026/12/05**:以實作為準,企劃書 v0.9 3.1 已改寫(9.1.3) | 5.1、4.4 |
| T19 | **企劃書與實作差異 ②:倒數中途升級速度**。企劃書 3.1:「速度升級從下一格開始倒數時生效」(當前格照舊 `target`)。實作:**保留已完成比例、以新時長重算當前格的 `target`**(例:30 秒過半換成 15 秒 → 剩 7.5 秒;已到期者照原 `target`),調試面板替換參數時同規則。需決定以哪一邊為準 | 待確認 | 5.1 |

- T13(缺料直購 / 溢出盤食材退回時的所屬產線)已於 2026/11/12 刪除:不再退回冰箱、溢出盤取消,問題不存在;編號保留不重用。
- T18、T19 為 v1.0 新增(企劃書 v0.8 與冰箱 Core 實作的差異),兩邊擇一前程式維持現狀。T18 已於 2026/12/05 結案;T19 仍待確認(M1 速度等級固定 0,M3 速度升級上線前定案)。

數值類起測值(升級曲線、售價係數、轉換匯率、詞綴數值範圍、附錄 B 草案價格、產線 30 秒 / −1 秒、指定風味門檻 10、訂單解鎖獎勵倍數 5、累積門檻 3/6/9 等)已全部外部化至 `GameConfig` 與資料表、可經調試面板即時調整,屬內容製作期隨里程碑實測收斂的事項,不再逐項追蹤;新的設計問題出現時,依「提出見解 → 討論 → 定案入 9.1」的既有流程處理。

---

## 附錄 A:企劃書對照表(章節映射)

| 企劃書章節 | 本文件對應 | Prototype 範圍 |
|---|---|---|
| 二、核心玩法迴圈(v0.7 手動 + 訂單並存;v0.8 鍋子區兩張桌子) | 3.1、5.1~5.3 | Must |
| 3.1 冰箱(格子 = 庫存、產線模型、`time_offset` 倒數、類別格) | 5.1(格子/產線,Core 已實作)、5.8(擴格/類別格定價) | 格子 + 普通格產線 Must;整理普通格/擴格 Should;類別格 Could;指定格暫不採用 |
| 3.1 生成修飾層、保底設計方向(提案) | 5.1 選擇器與修飾層;提案列 9.2 | Should(保底數值 M4 前設計) |
| 3.2 砧板(全局加速、砧板佇列) | 5.2、3.2 `InputTapped` | Must |
| 3.3 鍋子區(烹調/備料模式、碟子、飛行演出) | 5.3、5.2、3.0 | Must |
| 3.4-A 手動製作 | 5.3-A | Must |
| 3.4-B 訂單(解鎖、固定口味、自動出售、開啟訂單提示) | 5.3-B | Should(M4) |
| 3.4-B 指定風味 | 5.3-B、3.3 | Could |
| 3.4-D 提前烹調(不再退回冰箱) | 5.3 | Must |
| 3.5 補救經濟 | 5.8 | 出售 Must;倉庫併入冰箱格子(5.1);商店/缺料直購 Should;轉換 Could |
| 四、風味路線評分 | 5.4 | Must |
| 4.9 資訊揭露(鍋內加總、懸停預覽,含碟子) | 5.3-A | Must |
| 五、紀錄系統(含食材組合與來源) | 4.3、5.5、5.6 | Must / Should |
| 5.3 圖鑑(手動最佳/訂單最佳、達成、訂單解鎖與獎勵) | 5.6、4.4 | 標記 Should;訂單解鎖獎勵 Could |
| 6.1 展示欄 | 5.9 | Should |
| 6.2 路線專精 | — | Won't(正式版) |
| 6.3 排行榜 | — | Won't(正式版) |
| 6.4 貨幣經濟 | 5.8 | Must |
| 6.5 輸入加速天賦(提案) | 9.2(僅列出,不寫規格) | 未採用;企劃書建議爆擊為 Could |
| 八、Steam 功能 | 5.11 預留接口 | 接口列 M0/M3;runtime 整合 Won't |
| 八、離線進度(依產線填滿空格,`time_offset` 自然結算) | 5.7 | Could |
| 九、美術 | 六 | 佔位素材 |
| 十、Prototype 開發規劃 | 1.3、第七章 | — |
| 十一、決策紀錄 N1~N14 與 2026/11/12 定案 / 暫依建議 P1~P11 | 9.1.1、9.1.2、9.2 | — |

---

## 附錄 B:起始資料表(M0 照填)

與企劃書附錄 A 及 `風味計分模擬_v1.py` 的 `INGREDIENTS` 表同源。**風味五軸與角色為定案**;categories 與價格為**草案起測值**(價格待 M3 成本階梯測試後定)。

### B.1 食材(9 種)

| id | 名稱 | 酸 | 甜 | 苦 | 鹹 | 辣 | 角色 | type(草案) | categories(草案) | 買/賣(草案) |
|---|---|--|--|--|--|--|---|---|---|---|
| tomato | 番茄 | 2 | 1 | 0 | 0 | 0 | 複合軸 | vegetable | vegetable, tomato_family, sour_family | 12 / 3 |
| egg | 蛋 | 0 | 0 | 0 | 0 | 0 | 純身分 | protein | protein, egg_family | 10 / 3 |
| sugar | 糖 | 0 | 2 | 0 | 0 | 0 | 單軸 | seasoning | seasoning, sugar_family, sweet_family | 8 / 2 |
| salt | 鹽 | 0 | 0 | 0 | 2 | 0 | 單軸 | seasoning | seasoning, salt_family, salty_family | 8 / 2 |
| lemon | 檸檬 | 3 | 0 | 0 | 0 | 0 | 單軸(高值) | fruit | fruit, lemon_family, sour_family | 16 / 4 |
| soy_sauce | 醬油 | 0 | 1 | 0 | 2 | 0 | 複合軸 | seasoning | seasoning, soy_family, salty_family | 14 / 4 |
| onion | 洋蔥 | 0 | 1 | 0 | 0 | 1 | 複合軸 | vegetable | vegetable, onion_family | 12 / 3 |
| chili | 辣椒 | 0 | 0 | 0 | 0 | 2 | 單軸 | vegetable | vegetable, chili_family, spicy_family | 14 / 4 |
| bitter_melon | 苦瓜 | 0 | 0 | 2 | 0 | 0 | 干擾軸 | vegetable | vegetable, bittermelon_family | 10 / 3 |

- categories 三層語意:**大類**(vegetable / protein / seasoning / fruit);**身分家族**(`*_family` 之身分類,如 `tomato_family`)供錨定;**風味家族**(`sour_family` 等)供 3:1 轉換。
- **`type`(v0.9 新增,企劃書 N10)**:冰箱類別格只依此欄位過濾;值直接取自各食材既有的大類,不新增類型(企劃書 3.1 的「蔬菜/蛋肉/調味料」即 vegetable / protein / seasoning)。企劃書附錄 A 尚未收錄類型標籤(企劃書 3.1 註明為資料端工作),此欄為草案,待企劃書收錄;**`ingredients.json` 與 `IngredientData` 尚未加入此欄**(現行選擇器以 `categories` 的大類過濾,4.1);大類是否從 `categories` 移除見 4.1 待確認(T1)。
- 起測分布:vegetable 4 種、seasoning 3 種、protein 1 種、fruit 1 種。單一食材類型的重複在初期是常態,隨食材池擴充自然平衡(企劃書 3.1,已定案 2026/11/12,T17 結案);類別格可選類型要求已解鎖池中至少 3 種(暫依建議 P11),起始池中 vegetable / seasoning 可選,protein / fruit 待擴充後開放。
- 目前可轉換對:番茄 ↔ 檸檬(sour_family)、鹽 ↔ 醬油(salty_family);其餘暫無同家族夥伴,轉換 UI 自然不顯示該選項。

### B.2 菜餚(1 定案 + 2 草案)

| id | 名稱 | anchors | allowed_routes | route_caps | band | base_price | spec |
|---|---|---|---|---|---|---|---|
| tomato_egg_stirfry | 番茄炒蛋(**定案**) | [egg_family] + [tomato_family] | sour, salty, balanced | 酸10, 鹹10 | 2.5~6.5 | 50 | 2 |
| spicy_egg_stirfry | 香辣炒蛋(草案) | [egg_family] + [chili_family] | spicy, salty, balanced | 辣10, 鹹10 | 2.5~6.5 | 55 | 2 |
| sweet_onion_egg | 洋蔥甜炒蛋(草案) | [egg_family] + [onion_family] | sweet, spicy, balanced | 甜10, 辣10 | 2.5~6.5 | 55 | 2 |

- 草案設計意圖:三道菜共享蛋錨、第二錨各不同 → 覆蓋全部四條特化路線(酸/鹹/辣/甜;苦為純干擾軸,不屬於路線),並天然構成 5.4.1 多重命中 tiebreak 的測試素材(鍋內蛋+番茄+辣椒同時命中前兩道)。
- SS 可解性驗算(草案):香辣炒蛋 = 蛋×1 + 辣椒×5(辣 10,次軸 0);洋蔥甜炒蛋 = 蛋×1 + 洋蔥×2 + 糖×4(甜 10、辣 2/10 = 0.2 幫襯內)。
- **回寫需求(企劃側)**:(1) 菜餚 2/3 的命名與數值請企劃書收錄定案;(2) `風味計分模擬_v1.py` 目前僅硬編碼番茄炒蛋,請擴充為多菜餚(含錨定 tiebreak)後重跑分布快照;(3) 5.4.1 tiebreak 與 5.4.4 「均衡需 ≥2 active 軸」兩條 v0.6 補充規則,請同步進企劃書對應章節。
