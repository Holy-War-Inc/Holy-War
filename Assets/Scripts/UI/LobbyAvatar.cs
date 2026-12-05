using System;
using System.IO;
using UnityEngine;

namespace HolyWar.UI
{
    internal sealed class LobbyAvatar : IDisposable
    {
        const string InvalidPhoto = "Не удалось открыть фото. Выберите другое изображение.";
        const string SaveError = "Не удалось сохранить фото.";
        const int Size = 256;
        const long MaxFileSize = 24 * 1024 * 1024;
        static string PhotoPath => Path.Combine(Application.persistentDataPath, "lobby-avatar.jpg");
        static string StagingPath => PhotoPath + ".pending";
#if UNITY_ANDROID && !UNITY_EDITOR
        const string PickerClass = "com.holywar.profile.AvatarPicker";
        bool selecting;
        double nextPoll;
#endif
        public Texture2D Texture { get; private set; }
        public static bool CanPick => Application.isEditor || Application.platform == RuntimePlatform.Android;

        public void Load()
        {
            if (File.Exists(PhotoPath)) SetTexture(ReadTexture(PhotoPath));
        }

        public string Choose()
        {
#if UNITY_EDITOR
            var path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Фото профиля", "",
                new[] { "Изображения", "jpg,jpeg,png" });
            return string.IsNullOrEmpty(path) ? null : SaveFromEditor(path);
#elif UNITY_ANDROID
            if (selecting) return null;
            try
            {
                using var picker = new AndroidJavaClass(PickerClass);
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                picker.CallStatic("choose", activity, StagingPath);
                selecting = true;
                nextPoll = 0;
                return null;
            }
            catch (AndroidJavaException)
            {
                return "Не удалось открыть выбор фото.";
            }
#else
            return null;
#endif
        }

        public bool CompleteSelection(out string feedback)
        {
            feedback = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!selecting || Time.unscaledTimeAsDouble < nextPoll) return false;
            nextPoll = Time.unscaledTimeAsDouble + .2;
            using var picker = new AndroidJavaClass(PickerClass);
            string result = picker.CallStatic<string>("takeResult");
            if (result == null) return false;
            selecting = false;
            if (result == "cancelled") return false;
            feedback = result == "saved" ? PublishPhoto() : InvalidPhoto;
            return true;
#else
            return false;
#endif
        }

        public string Reset()
        {
            try
            {
                File.Delete(PhotoPath);
                SetTexture(null);
                return null;
            }
            catch (IOException) { return SaveError; }
            catch (UnauthorizedAccessException) { return SaveError; }
        }

#if UNITY_EDITOR
        string SaveFromEditor(string path)
        {
            var photo = ReadTexture(path);
            if (!photo) return InvalidPhoto;
            RenderTexture previous = RenderTexture.active;
            RenderTexture square = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            var result = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            try
            {
                float shortEdge = Mathf.Min(photo.width, photo.height);
                var scale = new Vector2(shortEdge / photo.width, shortEdge / photo.height);
                Graphics.Blit(photo, square, scale, (Vector2.one - scale) * .5f);
                RenderTexture.active = square;
                result.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                File.WriteAllBytes(StagingPath, result.EncodeToJPG(89));
                return PublishPhoto();
            }
            catch (IOException) { return SaveError; }
            catch (UnauthorizedAccessException) { return SaveError; }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(square);
                UnityEngine.Object.Destroy(photo);
                UnityEngine.Object.Destroy(result);
            }
        }
#endif

        string PublishPhoto()
        {
            var photo = ReadTexture(StagingPath);
            if (!photo) return InvalidPhoto;
            try
            {
                if (File.Exists(PhotoPath)) File.Replace(StagingPath, PhotoPath, null);
                else File.Move(StagingPath, PhotoPath);
                SetTexture(photo);
                return "Фото сохранено.";
            }
            catch (IOException) { return Discard(); }
            catch (UnauthorizedAccessException) { return Discard(); }

            string Discard()
            {
                UnityEngine.Object.Destroy(photo);
                return SaveError;
            }
        }

        static Texture2D ReadTexture(string path)
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length <= 0 || file.Length > MaxFileSize) return null;
                var bytes = File.ReadAllBytes(path);
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                if (image.LoadImage(bytes, markNonReadable: true)) return image;
                UnityEngine.Object.Destroy(image);
                return null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        void SetTexture(Texture2D value)
        {
            if (Texture) UnityEngine.Object.Destroy(Texture);
            Texture = value;
        }

        public void Dispose() => SetTexture(null);
    }
}
