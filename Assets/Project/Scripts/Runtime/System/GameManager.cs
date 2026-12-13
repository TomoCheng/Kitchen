using Cysharp.Threading.Tasks;
using Tomo.Core;
using UnityEngine;

public class GameManager : Singleton<GameManager>
{
	// Public
	public override async UniTask Initialize()
	{
		await base.Initialize();
		if (_managerList == null || _managerList.Length == 0)
		{
			Debug.LogError("No managers found in GameManager");
		}
		else
		{
			for (int i = 0; i < _managerList.Length; i++)
			{
				SingletonBase manager = _managerList[i];
				// 空格（None）或引用遺失（Missing）：記錯並跳過，讓後面的 manager 與 View 照常初始化。
				// 以 Unity 的 == null 判斷，兩種情況都涵蓋（遺失的引用不是 C# null，但 Unity 視為 null）。
				if (manager == null)
				{
					Debug.LogError($"[GameManager] _managerList[{i}] is empty (None or Missing) and was skipped; managers that depend on it may fail to initialize. Check the GameManager component in the scene.", this);
					continue;
				}
				await manager.Initialize();
			}
		}
		//Test
		Tomo.UI.UIManager.Instance.BootView<Kitchen.UI.View_Kitchen>("View_Kitchen", Tomo.UI.ViewLayer.DEFAULT);
	}

	// Private
	private void Awake()
	{
		Initialize().Forget();
	}

	// Serialized properties
	[SerializeField] private SingletonBase[] _managerList;
}
