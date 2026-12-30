#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace VervePlace.YandexGames
{
    internal sealed class EditorAdOverlay : IDisposable
    {
        private const string LayoutGuid = "a390871847844775952073850b0c1a21";
        internal static bool Available => Application.isPlaying &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        private readonly PanelSettings _settings;
        private readonly PanelRenderer _panel;
        private readonly bool _rewarded;
        private readonly double _unlockAt;
        private Action<SimAd> _finish;
        private int _version = -1;
        private bool _disposed;

        internal EditorAdOverlay(bool rewarded = false, int delay = 0, Action<SimAd> finish = null)
        {
            _rewarded = rewarded;
            _finish = finish;
            _unlockAt = EditorApplication.timeSinceStartup + Mathf.Clamp(delay, 0, 30);
            var path = AssetDatabase.GUIDToAssetPath(LayoutGuid);
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(System.IO.Path.ChangeExtension(path, ".tss"));
            if (!layout || !theme) throw new InvalidOperationException("Missing Yandex Games simulator UI assets.");

            var host = new GameObject(finish == null ? "Yandex Games Banner" : "Yandex Games Ad");
            host.SetActive(false);
            host.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(host);
            try
            {
                _settings = ScriptableObject.CreateInstance<PanelSettings>();
                _settings.hideFlags = HideFlags.HideAndDontSave;
                _settings.themeStyleSheet = theme;
                _settings.sortingOrder = finish == null ? 32766 : 32767;
                _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _settings.screenMatchMode = PanelScreenMatchMode.Expand;
                _settings.referenceResolution = new Vector2Int(420, 600);
                _panel = host.AddComponent<PanelRenderer>();
                _panel.panelSettings = _settings;
                _panel.visualTreeAsset = layout;
                _panel.RegisterUIReloadCallback(Bind);
                host.SetActive(true);
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
            catch
            {
                Object.Destroy(host);
                if (_settings) Object.Destroy(_settings);
                throw;
            }
        }

        private void Bind(PanelRenderer panel, VisualElement root, int version)
        {
            if (root == null || version == _version || _disposed) return;
            _version = version;
            root.pickingMode = PickingMode.Ignore;
            if (_finish == null)
            {
                root.Q("fullscreen").RemoveFromHierarchy();
                return;
            }

            root.Q("sticky").RemoveFromHierarchy();
            var modal = root.Q("fullscreen");
            var close = root.Q<Button>("dismiss");
            var complete = root.Q<Button>("complete");
            var skip = root.Q<Button>("skip");
            var status = root.Q<Label>("status");
            root.Q<Label>("title").text = _rewarded ? "Реклама с наградой" : "Полноэкранная реклама";
            complete.text = _rewarded ? "Получить награду" : "Закрыть";
            if (!_rewarded) skip.RemoveFromHierarchy();
            close.clicked += () => Resolve(_rewarded ? SimAd.Skip : SimAd.Complete);
            complete.clicked += () => Resolve(SimAd.Complete);
            skip.clicked += () => Resolve(SimAd.Skip);
            modal.schedule.Execute(modal.Focus);

            void UpdateTimer()
            {
                double remaining = _unlockAt - EditorApplication.timeSinceStartup;
                int left = (int)Math.Ceiling(remaining);
                close.SetEnabled(left <= 0);
                complete.SetEnabled(left <= 0);
                skip.SetEnabled(left <= 0);
                status.EnableInClassList("countdown", left > 0);
                status.text = left > 0 ? $"До закрытия: {left} с" : "Тестовый показ";
                if (left > 0)
                    modal.schedule.Execute(UpdateTimer).StartingIn((long)Math.Ceiling((remaining - left + 1) * 1000));
            }
            UpdateTimer();
        }

        private void Resolve(SimAd result)
        {
            if (_disposed || EditorApplication.timeSinceStartup < _unlockAt) return;
            _finish?.Invoke(result);
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _finish = null;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            if (_panel)
            {
                _panel.UnregisterUIReloadCallback(Bind);
                _panel.gameObject.SetActive(false);
                Object.Destroy(_panel.gameObject);
            }
            if (_settings) Object.Destroy(_settings);
        }
    }
}
#endif
