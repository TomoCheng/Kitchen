using UnityEngine;
using UnityEngine.UI;

namespace Kitchen.UI
{
	public class Unit_Timer : Tomo.UI.Unit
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
            // maxValue 為 0 時（例：尚未 SetValue 就 Tick）避免 0/0 = NaN 寫進 fillAmount（同 Unit_Bar）
            _image_Fill.fillAmount = (_maxValue > 0f) ? Mathf.Clamp01(_progressValue / _maxValue) : 0f;
        }

        // Serialized properties
        [SerializeField] private Image _image_Fill;

        // Variable
        private float _progressValue;
        private float _maxValue;
    }
}