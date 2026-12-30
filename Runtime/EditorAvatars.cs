#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VervePlace.YandexGames
{
    // Local file URLs also work in games that use UnityWebRequestTexture directly.
    internal static class EditorAvatars
    {
        private static readonly Color32[] Palette =
        {
            new(255, 170, 52, 255), new(119, 222, 204, 255), new(242, 123, 150, 255),
            new(155, 146, 255, 255), new(85, 191, 251, 255), new(176, 222, 92, 255)
        };
        private static readonly Dictionary<(int, int), Texture2D> Textures = new();
        private static readonly Dictionary<(int, int), string> Files = new();
        private static readonly string Folder = Path.GetFullPath("Library/VervePlace.YandexGames/Avatars-v1");

        static EditorAvatars()
        {
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                foreach (var texture in Textures.Values)
                    if (texture) UnityEngine.Object.DestroyImmediate(texture);
            };
        }

        private static int Index(string id)
        {
            int value = 0;
            foreach (char c in id) value = (value * 31 + c) % 12;
            return value;
        }

        internal static Texture2D Preview(string id) => Texture(Index(id), 32);

        internal static string Url(string id, string size) =>
            Url(Index(id), size == "small" ? 32 : size == "large" ? 128 : 64);

        internal static void Assign(LeaderboardEntryResponse.Player player, string size)
        {
            if (player.scopePermissions.avatar != "allow")
            {
                player.profilePicture = player.profilePictureSrcSet = "";
                return;
            }
            int index = Index(player.uniqueID);
            player.profilePicture = Url(player.uniqueID, size);
            player.profilePictureSrcSet = $"{Url(index, 32)} 32w, {Url(index, 64)} 64w, {Url(index, 128)} 128w";
        }

        private static string Url(int index, int size)
        {
            var key = (index, size);
            if (Files.TryGetValue(key, out string url)) return url;
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, $"avatar-{index}-{size}.png");
            if (!File.Exists(path)) File.WriteAllBytes(path, Texture(index, size).EncodeToPNG());
            return Files[key] = new Uri(path).AbsoluteUri;
        }

        // Draw at a fixed pixel grid so all three sizes depict the same character.
        private static Texture2D Texture(int index, int size)
        {
            var key = (index, size);
            if (Textures.TryGetValue(key, out var cached) && cached) return cached;
            var accent = Palette[index % Palette.Length];
            Color32 body = index < 6 ? new Color32(255, 246, 222, 255) : new Color32(47, 51, 84, 255);
            Color32 ink = new(25, 27, 49, 255);
            Color32 light = new(255, 251, 225, 255);
            var pixels = new Color32[size * size];
            int unit = size / 16;
            void Box(int x, int y, int w, int h, Color32 color)
            {
                for (int j = y * unit; j < (y + h) * unit; j++)
                    for (int i = x * unit; i < (x + w) * unit; i++)
                        pixels[(size - j - 1) * size + i] = color;
            }

            Box(0, 0, 16, 16, accent);
            Box(4, 14, 8, 2, ink);
            Box(6, 14, 4, 2, body);
            switch (index % 3)
            {
                case 0: // Ears
                    Box(3, 2, 2, 4, body);
                    Box(11, 2, 2, 4, body);
                    Box(5, 3, 1, 2, body);
                    Box(10, 3, 1, 2, body);
                    break;
                case 1: // Headphones
                    Box(4, 3, 8, 1, ink);
                    Box(2, 4, 2, 5, ink);
                    Box(12, 4, 2, 5, ink);
                    Box(1, 7, 2, 4, ink);
                    Box(13, 7, 2, 4, ink);
                    break;
                default: // Antenna
                    Box(8, 2, 1, 3, ink);
                    Box(7, 1, 3, 2, light);
                    break;
            }
            Box(3, 6, 10, 7, body);
            Box(4, 5, 8, 9, body);
            Box(4, 7, 8, 4, ink);
            Box(5, 8, 2, 2, light);
            Box(9, 8, 2, index % 4 == 0 ? 1 : 2, light);
            Box(7, 12, 2, 1, index < 6 ? ink : accent);
            var result = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Mock avatar {index}", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point
            };
            result.SetPixels32(pixels);
            result.Apply();
            return Textures[key] = result;
        }
    }
}
#endif
