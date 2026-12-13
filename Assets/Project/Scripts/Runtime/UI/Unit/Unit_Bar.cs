using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	public class Unit_Bar : Tomo.UI.Unit
	{
		// Public
		public void SetValue(float progressValue, float maxValue)
		{
			_progressValue = progressValue;
			_maxValue = maxValue;
		}

		// Protected
		protected override void OnTick()
		{
			// 第一次 Tick 時檢查一次（本 Unit 沒有 Setup）；缺 Fill 時只記錯、不更新填色，不每幀丟例外
			if (!_areReferencesChecked)
			{
				_areReferencesChecked = true;
				UIReferenceCheck.IsAssigned(this, _image_Fill, nameof(_image_Fill));
			}
			if (_image_Fill != null)
			{
				_image_Fill.fillAmount = (_maxValue > 0f) ? Mathf.Clamp01(_progressValue / _maxValue) : 0f;
			}

			if (_unit_Progress != null)
			{
				_unit_Progress.SetValue(_progressValue, _maxValue);
				_unit_Progress.Tick();
			}
		}

		// Serialized properties
		[SerializeField] private Image _image_Fill;
		[SerializeField] private Unit_Progress _unit_Progress;

		// Variable
		private float _progressValue;
		private float _maxValue;
		/// <summary>序列化參考是否已檢查過（只在第一次 Tick 檢查）。</summary>
		private bool _areReferencesChecked;
	}
}