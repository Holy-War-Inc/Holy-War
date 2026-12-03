using System;
using HolyWar.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    sealed class SettingsView
    {
        readonly VisualElement view;
        readonly SliderInt horizontal;
        readonly SliderInt vertical;
        bool changed;

        public SettingsView(VisualElement view)
        {
            this.view = view;
            horizontal = BindAxis("sensitivity-x", value => FighterCamera.HorizontalSensitivity = value);
            vertical = BindAxis("sensitivity-y", value => FighterCamera.VerticalSensitivity = value);
            view.Q<Button>("reset-sensitivity").clicked += Reset;
            view.RegisterCallback<DetachFromPanelEvent>(_ => Save());
        }

        SliderInt BindAxis(string name, Action<float> setSensitivity)
        {
            var slider = view.Q<SliderInt>(name);
            var value = view.Q<Label>(name + "-value");
            slider.lowValue = Percent(FighterCamera.MinSensitivity);
            slider.highValue = Percent(FighterCamera.MaxSensitivity);
            slider.RegisterValueChangedCallback(evt =>
            {
                setSensitivity(evt.newValue / 100f);
                value.text = evt.newValue + "%";
                changed = true;
            });
            return slider;
        }

        public void Show(VisualElement target)
        {
            Refresh();
            target.Add(view);
        }

        void Refresh()
        {
            horizontal.SetValueWithoutNotify(Percent(FighterCamera.HorizontalSensitivity));
            vertical.SetValueWithoutNotify(Percent(FighterCamera.VerticalSensitivity));
            view.Q<Label>("sensitivity-x-value").text = horizontal.value + "%";
            view.Q<Label>("sensitivity-y-value").text = vertical.value + "%";
        }

        void Reset()
        {
            FighterCamera.HorizontalSensitivity = FighterCamera.DefaultSensitivity;
            FighterCamera.VerticalSensitivity = FighterCamera.DefaultSensitivity;
            Refresh();
            changed = true;
        }

        void Save()
        {
            if (!changed) return;
            PlayerPrefs.Save();
            changed = false;
        }

        static int Percent(float value) => Mathf.RoundToInt(value * 100);
    }
}
