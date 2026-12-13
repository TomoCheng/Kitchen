using Cysharp.Threading.Tasks;
using Kitchen.Core.Events;
using TMPro;
using Tomo.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace Kitchen.Systems
{
	/// <summary>
	/// 全域輸入服務（技術文件 3.2「InputTapped 判定規則」、5.2「輸入處理：全局加速」）：每一次有效玩家輸入發一次 <see cref="EventBus.InputTapped"/>。
	///
	/// 有效輸入（按下瞬間就算，不等放開；已定案 2026/12/06）：
	/// - 鍵盤任意鍵按下（<see cref="Keyboard.allKeys"/> 的每一個鍵）。
	/// - 滑鼠左、右、中鍵按下。滾輪、側鍵（back / forward）不算。
	/// - 點在 UI 上也算：本服務直接讀裝置狀態，不經 EventSystem，UI 不會吞掉輸入（UI 冰箱格的取料由 UI 在 pointer down 自行處理）。
	/// - 同一幀有多個鍵 / 鈕按下時各發一次（FridgeStation 於 LateUpdate 一起套用）。
	/// 例外：
	/// - 按住不放的自動重複不算：只看「本幀由未按變為按下」的轉變（wasPressedThisFrame）；OS 的重複按鍵不改變按鍵狀態，不會產生新的轉變。
	/// - 文字輸入欄（<see cref="TMP_InputField"/> / <see cref="InputField"/>）取得焦點時的「鍵盤」按鍵不算；滑鼠仍算。
	/// 只讀 <see cref="Keyboard.current"/> 與 <see cref="Mouse.current"/>：手把、搖桿、觸控、筆一律不讀（PC 專案），不需另外過濾。
	///
	/// 時序（同一下點擊在同一幀「先 Take、再 Tap」）：Input System 於本幀 Update 之前（dynamic update）更新裝置狀態；
	/// 本服務在 Update（<see cref="ExecutionOrder"/> −1000）輪詢並發 InputTapped（FridgeStation 只記數）→ EventSystem 的 Update 處理 pointer down（冰箱格 Take）
	/// → FridgeStation 的 LateUpdate 才 Tap。
	/// 前提是 Input System 以 dynamic update 處理事件（預設）；初始化時若偵測到其他模式會記錄警告（不自動改設定）。
	/// 適用範圍：訂閱者是在本服務的 Update 中「同步」收到 InputTapped，早於 UI 處理同一下點擊的 pointer down。
	/// FridgeStation 不受這個先後影響，是因為它收到時只記數、Tap 延到 LateUpdate（一定在 Take 之後），不是本服務保證了順序。
	/// 需要「同一下點擊的 UI 動作先生效」的訂閱者（例如 ProductionChainStation 的砧板 / 鍋子）要比照 FridgeStation 延到 LateUpdate 處理；
	/// 在收到事件當下處理，看到的是 UI 動作之前的狀態。
	/// 已定案（2026/12/07）：同一下點擊開始的砧板工作要吃到這一下的輸入（先 Enqueue、再 Tap），ProductionChainStation 於 LateUpdate 套用。
	/// 本服務排在預設執行順序之前（<see cref="ExecutionOrder"/>），讓文字輸入焦點以「EventSystem 處理本幀輸入之前」的狀態判定：
	/// 例如在輸入欄按 Enter 送出時，該鍵按下當時輸入欄仍有焦點，因此不算。
	///
	/// 生命週期：Uninitialized →（GameManager 呼叫 <see cref="Initialize"/>）Listening。只在 Listening 且元件啟用時於 Update 輪詢。
	/// 採輪詢、不訂閱任何 Input System 或 static 委派：沒有需要退訂的東西，連續 Play（含日後關閉 Domain 重載）不會殘留訂閱、不會重複發送；
	/// 場景卸載時隨 GameObject 一起消失，不影響其他場景。
	/// 場景設定：在 GameManager._managerList 中排在 FridgeStation 之後（M1 Step 7 起 ProductionChainStation 接在本服務之後）；未列入 _managerList 時不會初始化、也就不會發送。
	/// </summary>
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(InputTapService.ExecutionOrder)]
	public class InputTapService : Singleton<InputTapService>
	{
		// Constants
		/// <summary>腳本執行順序：早於預設順序（0）的 EventSystem，文字輸入焦點以本幀 UI 處理輸入之前的狀態判定。</summary>
		public const int ExecutionOrder = -1000;

		// Properties
		/// <summary>已初始化、正在監聽輸入。</summary>
		public bool IsListening => _phase == ServicePhase.Listening;

		// Public
		public override async UniTask Initialize()
		{
			await base.Initialize();
			WarnIfNotDynamicUpdate();
			_phase = ServicePhase.Listening;
		}

		// Private
		/// <summary>輸入服務生命週期。</summary>
		private enum ServicePhase
		{
			/// <summary>尚未初始化（GameManager 非同步初始化中）：不發送。</summary>
			Uninitialized = 0,
			/// <summary>每幀輪詢鍵盤與滑鼠並發送 InputTapped。</summary>
			Listening = 1,
		}

		private void Update()
		{
			if (_phase != ServicePhase.Listening) return;

			PollKeyboard();
			PollMouse();
		}

		/// <summary>每個本幀按下的鍵各發一次。文字輸入欄有焦點時全部略過（只在有鍵按下時才查焦點）。</summary>
		private void PollKeyboard()
		{
			Keyboard keyboard = Keyboard.current;
			if (keyboard == null) return;

			ReadOnlyArray<KeyControl> keys = keyboard.allKeys;
			bool focusChecked = false;
			bool textInputFocused = false;
			for (int i = 0; i < keys.Count; i++)
			{
				KeyControl key = keys[i];
				if (key == null || !key.wasPressedThisFrame) continue;

				if (!focusChecked)
				{
					focusChecked = true;
					textInputFocused = IsTextInputFocused();
				}
				if (textInputFocused)
				{
					LogIgnoredKey(key);
					continue;
				}
				PublishTap(key);
			}
		}

		/// <summary>滑鼠左、右、中鍵各自判定（滾輪與側鍵不讀）。</summary>
		private void PollMouse()
		{
			Mouse mouse = Mouse.current;
			if (mouse == null) return;

			if (mouse.leftButton.wasPressedThisFrame) PublishTap(mouse.leftButton);
			if (mouse.rightButton.wasPressedThisFrame) PublishTap(mouse.rightButton);
			if (mouse.middleButton.wasPressedThisFrame) PublishTap(mouse.middleButton);
		}

		private void PublishTap(ButtonControl source)
		{
			EventBus.InputTapped.Publish();
			LogTap(source);
		}

		/// <summary>EventSystem 目前選取的物件是否為取得焦點的文字輸入欄（TMP 或舊版 uGUI）。</summary>
		private static bool IsTextInputFocused()
		{
			EventSystem eventSystem = EventSystem.current;
			if (eventSystem == null) return false;

			GameObject selected = eventSystem.currentSelectedGameObject;
			if (selected == null) return false;

			if (selected.TryGetComponent(out TMP_InputField tmpField) && tmpField.isFocused) return true;
			if (selected.TryGetComponent(out InputField legacyField) && legacyField.isFocused) return true;
			return false;
		}

		/// <summary>
		/// 「同一幀先 Take、再 Tap」依賴 Input System 在 Update 之前處理事件（dynamic update，預設）。
		/// 其他模式下 wasPressedThisFrame 於 Update 不可靠（fixed update 可能漏掉或跨幀），記錄警告；設定屬專案設定，不在此修改。
		/// </summary>
		private void WarnIfNotDynamicUpdate()
		{
			InputSettings settings = InputSystem.settings;
			if (settings == null || settings.updateMode == InputSettings.UpdateMode.ProcessEventsInDynamicUpdate) return;

			Debug.LogWarning(
				$"[InputTapService] Input System update mode is {settings.updateMode}, not ProcessEventsInDynamicUpdate. " +
				"Presses polled in Update may be missed or delayed, and the same-frame Take-then-Tap order is not guaranteed.", this);
		}

		// --- 除錯 log（Editor / 開發版；正式版不含）---
		private void LogTap(ButtonControl source)
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			if (!_logTaps) return;
			Debug.Log($"[InputTapService] frame {Time.frameCount} InputTapped <- {Describe(source)}", this);
#endif
		}

		private void LogIgnoredKey(KeyControl key)
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			if (!_logTaps) return;
			Debug.Log($"[InputTapService] frame {Time.frameCount} ignored {Describe(key)} (text input focused)", this);
#endif
		}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
		private static string Describe(ButtonControl source) =>
			source is KeyControl key ? $"Key {key.keyCode}" : $"Mouse {source.name}";
#endif

		// Variable
		private ServicePhase _phase = ServicePhase.Uninitialized;

		// Serialized properties
		// 欄位本身不以 #if 包住（理由同 FridgeStation：避免不同建置間序列化版面不一致），正式版只是不讀取。
#pragma warning disable 0169, 0414, 0649
		[Header("Debug (Editor / Development Build only)")]
		[Tooltip("在 Console 記錄每次發送 InputTapped 的來源（哪個鍵 / 哪個滑鼠鍵），以及因文字輸入焦點而略過的鍵。只在按下時記錄。Play 中可隨時切換。")]
		[SerializeField] private bool _logTaps;
#pragma warning restore 0169, 0414, 0649
	}
}
