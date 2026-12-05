using System;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Kitchen.Systems
{
	/// <summary>
	/// 遊戲的 now 時間源（技術文件第三章「時間來源」、5.1、5.7）。Core 不讀時鐘，所有與時間有關的 Core 呼叫都以本類別的 <see cref="Now"/> 為 now。
	/// - now = session 開始時的 Unix 秒（UTC）+ 單調計時器（<see cref="Stopwatch"/>）經過秒數：
	///   同一個 session 內單調不倒退，不受玩家中途改系統時鐘影響；跨 session 以 Unix 秒銜接，離線時間因此自然生效。
	/// - 同一幀內回傳同一個值（以 <see cref="Time.frameCount"/> 快取）：不論腳本執行順序，同一幀的 Take 與 Tap 都用同一個 now，
	///   符合 FridgeState「先 Take、再 Tap，同一個 now」的輸入順序約定。
	/// - Editor 暫停時計時器仍在走（真實時間），恢復後 now 一次跳到當下；冰箱模型會依序補產出（與離線同理）。
	/// - 存檔（Step 9）的 last_active 一律在存檔當下寫入 <see cref="Now"/>（與冰箱同一條時間軸）。
	/// - 系統時鐘被往回調的偵測不在此處：讀檔時（Step 9）以存檔的 last_active 與 <see cref="Now"/> 交給 Core 的 ClockRollbackDetector 判定。
	///
	/// 採 static 而非由某個 manager 持有：冰箱、存檔（last_active）與之後的其他系統必須共用同一條時間軸，
	/// 做成 static 服務可避免各系統為了取得時間而互相抓引用（架構鐵律：跨系統不互相抓引用）。
	/// static 狀態於 <see cref="RuntimeInitializeLoadType.SubsystemRegistration"/> 重置（理由同 CoreBootstrap：日後若關閉 Domain 重載，
	/// 上一輪 Play 的 session 起點與幀快取不會殘留）。
	/// 非執行緒安全：僅供主執行緒使用（<see cref="Time.frameCount"/> 只能在主執行緒讀取）。只保證 Play 中的行為：
	/// Edit Mode 下 <see cref="Time.frameCount"/> 不一定前進，<see cref="Now"/> 可能停在同一個值。
	/// </summary>
	public static class GameClock
	{
		// Properties
		/// <summary>
		/// 本 session 開始時的 Unix 秒（UTC，含小數）＝ 本 session 時間軸的起點。只在需要時用於比對或 log；
		/// 不可當作 last_active 寫入存檔（last_active 應在存檔當下寫 <see cref="Now"/>，否則會少算本 session 經過的時間）。
		/// </summary>
		public static double SessionStartUnixSeconds => s_sessionStartUnixSeconds;

		/// <summary>
		/// 本幀的 now（Unix 秒，double）。同一幀內多次讀取回傳同一個值；session 內單調不倒退。
		/// 某一幀第一次被讀取時才計算，因此該幀最早讀取的時點即為該幀的 now。
		/// </summary>
		public static double Now
		{
			get
			{
				int frame = Time.frameCount;
				if (frame != s_cachedFrame)
				{
					s_cachedFrame = frame;
					s_cachedNow = s_sessionStartUnixSeconds + s_stopwatch.Elapsed.TotalSeconds;
				}
				return s_cachedNow;
			}
		}

		/// <summary>本幀 now 距離 session 開始的秒數（≥ 0，供 log 與除錯顯示）。</summary>
		public static double SessionElapsedSeconds => Now - s_sessionStartUnixSeconds;

		// Private
		// 幀快取尚未建立的哨兵值（Time.frameCount 從 0 起算，不會等於此值）
		private const int NoCachedFrame = int.MinValue;

		static GameClock()
		{
			// 尚未進入 Play 時讀取也有合法的時間軸；進入 Play 時由 ResetSession 重新起算
			StartSession();
		}

		/// <summary>
		/// SubsystemRegistration 是進入 Play 時最早的時點（早於任何場景物件的 Awake），不論是否重載 Domain 都會執行一次。
		/// 以此作為 session 起點，並清掉上一輪 Play 的幀快取。
		/// </summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSession()
		{
			StartSession();
		}

		private static void StartSession()
		{
			s_sessionStartUnixSeconds = (DateTime.UtcNow - UnixEpoch).TotalSeconds;
			s_stopwatch.Restart();
			s_cachedFrame = NoCachedFrame;
			s_cachedNow = s_sessionStartUnixSeconds;
		}

		// Variable
		private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		private static readonly Stopwatch s_stopwatch = new Stopwatch();
		private static double s_sessionStartUnixSeconds;
		private static int s_cachedFrame = NoCachedFrame;
		private static double s_cachedNow;
	}
}
