#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.UIElements;

namespace VervePlace.YandexGames
{
    internal static class YandexProjectValidator
    {
        internal const string Template = "PROJECT:VerveTemplate";
        internal const string TemplatePath = "Assets/WebGLTemplates/VerveTemplate/";
        internal enum Fix { None, SelectTemplate, EnableFallback }
        internal readonly struct Finding
        {
            internal readonly string Message;
            internal readonly HelpBoxMessageType Level;
            internal readonly Fix Action;

            internal Finding(string message, HelpBoxMessageType level, Fix action = Fix.None)
            {
                Message = message;
                Level = level;
                Action = action;
            }
        }

        internal sealed class Settings
        {
            internal bool web, development, compressed, fallback, sdk, metrica, templateInstalled;
            internal bool hasScenes, brokenScene, demo, tmp, legacyInput;
            internal string template, counter, desktopScale, mobileScale;
        }

        private static bool PluginEnabled(string guid)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return !string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is PluginImporter plugin &&
                (plugin.GetCompatibleWithAnyPlatform() ? !plugin.GetExcludeFromAnyPlatform(BuildTarget.WebGL)
                    : plugin.GetCompatibleWithPlatform(BuildTarget.WebGL));
        }

        internal static Settings Read(bool manual = true)
        {
            var scenes = manual ? EditorBuildSettings.scenes.Where(s => s.enabled).ToArray() : Array.Empty<EditorBuildSettingsScene>();
            return new Settings
            {
                web = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL,
                development = EditorUserBuildSettings.development,
                compressed = PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Disabled,
                fallback = PlayerSettings.WebGL.decompressionFallback,
                sdk = PluginEnabled("a2792787cb2b3ed4da445a7aebc464f5"),
                metrica = PluginEnabled("ec8167dfcfea66048b16bd0833dd515f"),
                template = PlayerSettings.WebGL.template,
                templateInstalled = new[] { "index.html", "logo.png", "style.css" }
                    .All(file => File.Exists(TemplatePath + file)),
                counter = PlayerSettings.GetTemplateCustomValue("METRICA_COUNTER_ID"),
                desktopScale = PlayerSettings.GetTemplateCustomValue("RENDER_SCALE"),
                mobileScale = PlayerSettings.GetTemplateCustomValue("MOBILE_RENDER_SCALE"),
                hasScenes = scenes.Length > 0,
                brokenScene = scenes.Any(s => string.IsNullOrEmpty(s.path) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path)),
                demo = scenes.Any(s => Path.GetFileName(s.path) == "PlaytestingScene.unity"),
                tmp = manual && AssetDatabase.FindAssets("t:TMP_Settings", new[] { "Assets" }).Length > 0,
#if ENABLE_LEGACY_INPUT_MANAGER
                legacyInput = true
#endif
            };
        }

        private static bool ScaleValid(string value) => string.IsNullOrWhiteSpace(value) ||
            (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var scale) &&
             scale > 0 && !float.IsInfinity(scale));

        internal static IEnumerable<Finding> Check(Settings s, bool manual)
        {
            const HelpBoxMessageType error = HelpBoxMessageType.Error;
            const HelpBoxMessageType warning = HelpBoxMessageType.Warning;
            const HelpBoxMessageType info = HelpBoxMessageType.Info;
            // Build scripts may supply a different scene list than the active profile.
            if (manual)
            {
                if (!s.web) yield return new Finding("Switch to Web in Build Profiles to check the target settings.", warning);
                if (!s.hasScenes) yield return new Finding("Enable a scene in Build Profiles, or supply scenes from a build script.", warning);
                if (s.brokenScene) yield return new Finding("An enabled scene is missing. Update the scene list in Build Profiles.", error);
                if (s.demo && !s.tmp) yield return new Finding("PlaytestingScene needs TextMesh Pro. Import TMP Essential Resources.", error);
                if (s.demo && !s.legacyInput) yield return new Finding("PlaytestingScene uses Input Manager. Select Old or Both in Player settings.", warning);
            }
            if (!s.sdk) yield return new Finding("YandexGamesPlugin.jslib is missing or disabled for Web. Check its import settings.", error);
            if (!s.metrica) yield return new Finding("Check the Web import settings of YandexMetricaPlugin.jslib before using Metrica.", warning);
            if (s.development) yield return new Finding("Development Build is enabled. Disable it for release testing.", info);
            if (s.compressed && !s.fallback)
                yield return new Finding("Compressed files need matching server headers. Enable fallback if the host does not supply them.", warning, Fix.EnableFallback);

            if (s.template != Template)
            {
                if (manual) yield return new Finding("Using another Web template. The SDK supports custom templates. VerveTemplate adds Metrica and duplicate 404 handling.",
                    info, s.templateInstalled ? Fix.SelectTemplate : Fix.None);
                yield break;
            }
            if (!s.templateInstalled)
                yield return new Finding("Restore index.html, logo.png and style.css in " + TemplatePath + " from WebGLTemplates.", error);
            if (!string.IsNullOrWhiteSpace(s.counter) && (!long.TryParse(s.counter, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var id) || id < 0 || id > 9007199254740991L))
                yield return new Finding("Use a positive integer Metrica ID or leave it empty to disable analytics.", warning);
            if (!ScaleValid(s.desktopScale) || !ScaleValid(s.mobileScale))
                yield return new Finding("Render scales must be positive numbers with a decimal point, or blank for defaults.", warning);
        }
    }

    internal sealed class YandexBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL) return;
            foreach (var item in YandexProjectValidator.Check(YandexProjectValidator.Read(false), false))
                if (item.Level != HelpBoxMessageType.Info)
                    Debug.LogWarning("[Yandex Games] " + item.Message);
        }
    }
}
#endif
