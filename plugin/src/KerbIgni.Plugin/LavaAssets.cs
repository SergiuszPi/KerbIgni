using System.IO;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>Шейдеры и картинки плагина из PluginData. Набор грузится один раз: повторная загрузка - ошибка Unity.</summary>
    internal static class LavaAssets
    {
        private static AssetBundle _bundle;
        private static bool _opened;
        private static Shader[] _shaders;

        public static string Data => KSPUtil.ApplicationRootPath + "GameData/KerbIgni/PluginData/";

        public static Shader Shader(string name)
        {
            if (_shaders == null)
            {
                AssetBundle bundle = Bundle();
                _shaders = bundle == null ? new Shader[0] : bundle.LoadAllAssets<Shader>();
            }
            foreach (Shader shader in _shaders)
                if (shader != null && shader.name == name && shader.isSupported) return shader;
            Debug.LogError("[KerbIgni] Шейдер " + name + " не загрузился из " + Data);
            return null;
        }

        private static AssetBundle Bundle()
        {
            if (_opened) return _bundle;
            _opened = true;
            return _bundle = AssetBundle.LoadFromFile(Data + "igni_shaders.bundle");
        }

        /// <summary>Объёмный шум столба из того же набора или null с записью в KSP.log.</summary>
        public static Texture3D Noise()
        {
            Texture3D[] all = Bundle() == null ? new Texture3D[0] : _bundle.LoadAllAssets<Texture3D>();
            if (all.Length > 0) return all[0];
            Debug.LogError("[KerbIgni] Шум столба не загрузился из " + Data);
            return null;
        }

        /// <summary>Картинка из PluginData или null с записью в KSP.log.</summary>
        public static Texture2D Image(string file)
        {
            string path = Data + file;
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (File.Exists(path) && image.LoadImage(File.ReadAllBytes(path))) return image;
            Debug.LogError("[KerbIgni] Картинка не прочиталась: " + path);
            return null;
        }
    }
}
