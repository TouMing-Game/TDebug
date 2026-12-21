using System;
using UnityEngine.UIElements;

namespace TDebug.Editor
{
    /// <summary>用按钮和两套样式表示开关状态的自定义元素，替代 Toggle。</summary>
    [UxmlElement]
    public partial class TDebugSwitch : Button
    {
        /// <summary>状态指示圆点。</summary>
        private readonly VisualElement _dot = new VisualElement();
        /// <summary>开关文字。</summary>
        private readonly Label _label = new Label();
        /// <summary>当前开关值。</summary>
        private bool _value;

        /// <summary>开关文字。</summary>
        [UxmlAttribute]
        public string label
        {
            get => _label.text;
            set => _label.text = value ?? string.Empty;
        }

        /// <summary>当前开关值。</summary>
        [UxmlAttribute]
        public bool value
        {
            get => _value;
            set => SetValue(value);
        }

        /// <summary>开关值变化事件。</summary>
        public event Action<bool> valueChanged;

        /// <summary>创建开关按钮并挂接点击事件。</summary>
        public TDebugSwitch()
        {
            text = string.Empty;
            AddToClassList("tdebug-switch");
            _dot.AddToClassList("tdebug-switch__dot");
            _label.AddToClassList("tdebug-switch__label");
            Add(_dot);
            Add(_label);
            clicked += OnClicked;
            ApplyStateClasses();
        }

        /// <summary>设置开关值并触发变化事件。</summary>
        public void SetValue(bool newValue)
        {
            if (_value == newValue)
            {
                ApplyStateClasses();
                return;
            }

            _value = newValue;
            ApplyStateClasses();
            valueChanged?.Invoke(_value);
        }

        /// <summary>设置开关值但不触发变化事件。</summary>
        public void SetValueWithoutNotify(bool newValue)
        {
            _value = newValue;
            ApplyStateClasses();
        }

        /// <summary>处理点击并翻转开关值。</summary>
        private void OnClicked()
        {
            SetValue(!_value);
        }

        /// <summary>按当前值套用开或关的样式类。</summary>
        private void ApplyStateClasses()
        {
            EnableInClassList("tdebug-switch--on", _value);
            EnableInClassList("tdebug-switch--off", !_value);
        }
    }
}
