#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static VervePlace.YandexGames.YandexProjectValidator;

namespace VervePlace.YandexGames
{
    internal sealed class YandexValidatorWindow : EditorWindow
    {
        [MenuItem("Window/Yandex Games/Project Validator")]
        public static void Open()
        {
            var window = GetWindow<YandexValidatorWindow>("Yandex Validator");
            window.minSize = new Vector2(335, 300);
            window.Show();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 10;
            root.style.paddingTop = root.style.paddingBottom = 8;
            var title = new Label("Yandex Games   /   Project Validator");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.fontSize = 15;
            root.Add(title);
            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.marginTop = actions.style.marginBottom = 8;
            var refresh = new Button(CreateGUI) { text = "Check again", name = "recheck" };
            refresh.style.flexGrow = 1;
            actions.Add(refresh);
            actions.Add(new Button(() => SettingsService.OpenProjectSettings("Project/Player")) { text = "Player settings" });
            root.Add(actions);
            var settings = Read();
            var items = Check(settings, true).ToArray();
            int errors = items.Count(i => i.Level == HelpBoxMessageType.Error);
            int warnings = items.Count(i => i.Level == HelpBoxMessageType.Warning);
            var summary = new Label($"{EditorUserBuildSettings.activeBuildTarget}    ·    {errors} errors    ·    {warnings} warnings")
                { name = "validation-summary" };
            summary.style.marginBottom = 6;
            root.Add(summary);
            var scroll = new ScrollView();
            root.Add(scroll);
            if (items.Length == 0) scroll.Add(new HelpBox("No issues found in the checked settings.", HelpBoxMessageType.Info));
            foreach (var item in items.OrderByDescending(i => i.Level))
            {
                var box = new HelpBox(item.Message, item.Level);
                box.style.marginTop = 5;
                scroll.Add(box);
                if (item.Action == Fix.None) continue;
                string label = item.Action == Fix.SelectTemplate ? "Use VerveTemplate" : "Enable decompression fallback";
                var fix = new Button(() =>
                {
                    if (EditorUtility.DisplayDialog("Yandex Games", label + " for this project?", "Apply", "Cancel"))
                    {
                        if (item.Action == Fix.SelectTemplate) PlayerSettings.WebGL.template = Template;
                        else PlayerSettings.WebGL.decompressionFallback = true;
                    }
                    CreateGUI();
                }) { text = label };
                fix.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer);
                scroll.Add(fix);
            }
        }
    }
}
#endif
