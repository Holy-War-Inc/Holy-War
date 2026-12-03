using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    internal sealed class LobbyHeader : IDisposable
    {
        const int XpPerLevel = 100;
        const string NicknameKey = "holywar.profile.nickname";
        const string DefaultNickname = "Игрок";
        readonly MenuRouter router;
        readonly Button profile, notices;
        readonly VisualElement avatar, xpFill, device, network, batteryFill;
        readonly Label nicknameLabel, levelLabel;
        readonly LobbyAvatar avatarPhoto = new();
        Label avatarFeedback;
        int totalXp;
        bool hasNotice = true;
        double nextDeviceUpdate;

        public LobbyHeader(VisualElement root, MenuRouter router)
        {
            this.router = router;
            profile = root.Q<Button>("lobby-profile");
            notices = root.Q<Button>("notices");
            avatar = root.Q("avatar");
            nicknameLabel = root.Q<Label>("player-name");
            nicknameLabel.enableRichText = false;
            levelLabel = root.Q<Label>("player-level");
            xpFill = root.Q("xp-fill");
            device = root.Q("device-status");
            network = root.Q("network-icon");
            batteryFill = root.Q("battery-fill");

            profile.clicked += OpenProfile;
            notices.clicked += OpenNotices;
            notices.AddToClassList("unread");
            avatarPhoto.Load();
            RefreshAvatar();
        }

        public void Refresh()
        {
            nicknameLabel.text = PlayerPrefs.GetString(NicknameKey, DefaultNickname);
            totalXp = Mathf.Max(0, PlayerPrefs.GetInt("holywar.profile.xp"));
            levelLabel.text = $"Ур. {1 + totalXp / XpPerLevel}";
            xpFill.style.width = Length.Percent(totalXp % XpPerLevel);
            nextDeviceUpdate = 0;
            UpdateDeviceStatus();
        }

        public void Update()
        {
            if (avatarPhoto.CompleteSelection(out var feedback))
            {
                RefreshAvatar();
                SetAvatarFeedback(feedback);
            }
            if (Time.unscaledTimeAsDouble >= nextDeviceUpdate) UpdateDeviceStatus();
        }

        void OpenProfile()
        {
            router.ShowModal("Профиль", panel =>
            {
                var progress = new Label($"{levelLabel.text}\nОпыт до следующего уровня: {totalXp % XpPerLevel} / {XpPerLevel} XP");
                progress.name = "profile-progress-detail";
                progress.AddToClassList("detail");
                panel.Add(progress);
                AddNicknameEditor(panel);

                var photo = new Button(ChooseAvatar) { text = "Выбрать фото", name = "choose-avatar" };
                photo.SetEnabled(LobbyAvatar.CanPick);
                panel.Add(photo);

                var reset = new Button(ResetAvatar) { text = "Вернуть стандартный аватар", name = "reset-avatar" };
                reset.SetEnabled(avatarPhoto.Texture != null);
                panel.Add(reset);

                avatarFeedback = new Label { name = "avatar-feedback" };
                avatarFeedback.AddToClassList("detail");
                avatarFeedback.style.display = DisplayStyle.None;
                panel.Add(avatarFeedback);
                if (!LobbyAvatar.CanPick) SetAvatarFeedback("Выбор фото доступен на Android и в редакторе Unity.");
            });
        }

        void AddNicknameEditor(VisualElement panel)
        {
            var edit = new TextField("Ник") { name = "edit-nickname", maxLength = 24, value = nicknameLabel.text };
            edit.AddToClassList("profile-nickname");
            var save = new Button(() =>
            {
                string nickname = edit.value.Trim();
                if (nickname.Length == 0) return;
                PlayerPrefs.SetString(NicknameKey, nickname);
                PlayerPrefs.Save();
                nicknameLabel.text = nickname;
                edit.SetValueWithoutNotify(nickname);
                panel.Q<Button>("save-nickname").SetEnabled(false);
            }) { name = "save-nickname", text = "Сохранить ник" };
            save.SetEnabled(false);
            edit.RegisterValueChangedCallback(evt =>
            {
                string nickname = evt.newValue.Trim();
                save.SetEnabled(nickname.Length > 0 && nickname != nicknameLabel.text);
            });
            panel.Add(edit);
            panel.Add(save);
        }

        void ChooseAvatar()
        {
            SetAvatarFeedback(avatarPhoto.Choose());
            RefreshAvatar();
        }

        void ResetAvatar()
        {
            SetAvatarFeedback(avatarPhoto.Reset());
            RefreshAvatar();
        }

        void RefreshAvatar()
        {
            avatar.style.backgroundImage = avatarPhoto.Texture
                ? new StyleBackground(avatarPhoto.Texture)
                : new StyleBackground(StyleKeyword.Null);
            if (avatarFeedback?.parent?.Q<Button>("reset-avatar") is Button reset)
                reset.SetEnabled(avatarPhoto.Texture != null);
        }

        void SetAvatarFeedback(string message)
        {
            if (avatarFeedback?.panel == null) return;
            avatarFeedback.text = message;
            avatarFeedback.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void OpenNotices()
        {
            if (!router.ShowModal("Уведомления", box =>
                {
                    var message = new Label(hasNotice
                        ? "Командный пункт открыт. Командный бой и тренировка доступны локально."
                        : "Новых уведомлений нет.");
                    message.AddToClassList("detail");
                    box.Add(message);
                })) return;
            hasNotice = false;
            notices.RemoveFromClassList("unread");
        }

        void UpdateDeviceStatus()
        {
            nextDeviceUpdate = Time.unscaledTimeAsDouble + 2;
            var reachability = Application.internetReachability;
            network.EnableInClassList("network-wifi", reachability == NetworkReachability.ReachableViaLocalAreaNetwork);
            network.EnableInClassList("network-cellular", reachability == NetworkReachability.ReachableViaCarrierDataNetwork);
            network.EnableInClassList("network-none", reachability == NetworkReachability.NotReachable);
            network.tooltip = reachability switch
            {
                NetworkReachability.ReachableViaLocalAreaNetwork => "Сеть · Wi-Fi или локальная сеть",
                NetworkReachability.ReachableViaCarrierDataNetwork => "Сеть · мобильные данные",
                _ => "Сеть недоступна"
            };

            float charge = SystemInfo.batteryLevel;
            bool available = charge >= 0;
            batteryFill.style.width = Length.Percent(Mathf.Clamp01(charge) * 100f);
            device.EnableInClassList("battery-low", available && charge <= .2f);
            device.EnableInClassList("battery-unavailable", !available);
            device.tooltip = available ? "Заряд батареи" : "Заряд батареи недоступен";
        }

        public void Dispose()
        {
            profile.clicked -= OpenProfile;
            notices.clicked -= OpenNotices;
            avatarPhoto.Dispose();
        }
    }
}
