using UnityEngine;

namespace Kitchen.UI
{
	/// <summary>
	/// 廚房主畫面。GameManager 在所有 manager Initialize 完成後以 UIManager.BootView 建立，建立時呼叫 <see cref="Initialize"/>。
	/// 子 Unit 由本 View 驅動：Initialize 時 Setup、每幀 Tick。
	/// </summary>
	public class View_Kitchen : Tomo.UI.View
	{
		// Public
		public override void Initialize()
		{
			// prefab 沒有另外拉欄位，執行期從子物件取得（含停用中的）
			_unit_Fridge = GetComponentInChildren<Unit_Fridge>(true);
			if (_unit_Fridge == null)
			{
				Debug.LogError($"[Kitchen.UI] {name} has no Unit_Fridge child", this);
				return;
			}
			_unit_Fridge.Setup();
		}

		// Private
		private void Update()
		{
			if (_unit_Fridge != null && _unit_Fridge.isActiveAndEnabled)
			{
				_unit_Fridge.Tick();
			}
		}

		// Variable
		private Unit_Fridge _unit_Fridge;
	}
}
