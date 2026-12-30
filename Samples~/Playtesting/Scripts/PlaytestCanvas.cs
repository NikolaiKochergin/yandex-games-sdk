using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VervePlace.YandexGames.Samples
{
    public class PlaytestCanvas : MonoBehaviour
    {
        [SerializeField] private TMP_Text _initializationStatusText;

        private GameObject _dialog;

        private void Awake()
        {
            YandexGamesSDK.CallbackLogging = true;
            GameplayMarkup.HistoryBackEventHappened += ConfirmExit;
        }

        private void OnDestroy() => GameplayMarkup.HistoryBackEventHappened -= ConfirmExit;

        private void ConfirmExit()
        {
            if (_dialog) return;
            var previous = EventSystem.current?.currentSelectedGameObject;
            _dialog = new GameObject("Confirm exit", typeof(Image));
            var overlay = _dialog.GetComponent<Image>();
            overlay.color = new Color(0.03f, 0.05f, 0.1f, 0.96f);
            Place(overlay.rectTransform, _initializationStatusText.canvas.rootCanvas.transform, 0, 0, 1, 1);
            Label(overlay.transform, "Exit the game?", 0.53f, 0.72f);

            Button Option(string title, float left, bool exit)
            {
                var item = new GameObject(title, typeof(Image), typeof(Button));
                var button = item.GetComponent<Button>();
                button.targetGraphic = item.GetComponent<Image>();
                var colors = button.colors;
                colors.normalColor = colors.highlightedColor = new Color(0.22f, 0.27f, 0.36f);
                colors.selectedColor = new Color(0.04f, 0.5f, 0.7f);
                button.colors = colors;
                Place(item.GetComponent<RectTransform>(), overlay.transform, left, 0.35f, left + 0.25f, 0.49f);
                Label(item.transform, title, 0.15f, 0.85f);
                button.onClick.AddListener(() =>
                {
                    if (!_dialog || !_dialog.activeSelf) return;
                    _dialog.SetActive(false);
                    Destroy(_dialog);
                    EventSystem.current?.SetSelectedGameObject(previous);
                    if (exit) GameplayMarkup.DispatchExit();
                });
                return button;
            }
            var cancel = Option("Stay", 0.23f, false);
            var confirm = Option("Exit", 0.52f, true);
            cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = confirm };
            confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = cancel };
            cancel.Select();
        }

        private void Label(Transform parent, string title, float bottom, float top)
        {
            var label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.font = _initializationStatusText.font;
            label.text = title;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMax = 64;
            label.raycastTarget = false;
            Place(label.rectTransform, parent, 0.05f, bottom, 0.95f, top);
        }

        private static void Place(RectTransform rect, Transform parent, float x, float y, float right, float top)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private IEnumerator Start()
        {
            _initializationStatusText.text = "SDK Initialization Status: <color=\"red\">Not Initialized";
            
            yield return YandexGamesSDK.Initialize(null, error =>
                _initializationStatusText.text = $"SDK initialization failed: {error}");
            if (!YandexGamesSDK.IsInitialized) yield break;
            
            YandexGamesEnvironment environment = YandexGamesSDK.Environment;
            YandexGamesDeviceInfo deviceInfo = YandexGamesSDK.DeviceInfo;
            StringBuilder builder = new();
            builder.Append("SDK Initialization Status: <color=\"green\">Initialized</color>\n");
            builder.Append($"\n<color=\"green\">App Id: </color>{environment.app.id}");
            builder.Append($"\n<color=\"green\">Browser lang: </color>{environment.browser?.lang}");
            builder.Append($"\n<color=\"green\">i18n lang: </color>{environment.i18n.lang}");
            builder.Append($"\n<color=\"green\">i18n tld: </color>{environment.i18n.tld}");
            builder.Append($"\n<color=\"green\">Payload: </color>{environment.payload}\n");
            if (!string.IsNullOrEmpty(environment.referrer?.promoId))
            {
                var promo = environment.referrer;
                builder.Append($"Promo {promo.promoId} · {promo.intent} · {promo.inappId}\n");
            }
            builder.Append($"\n<color=\"green\">Device Type: </color>{deviceInfo.deviceType}");
            builder.Append($"\n<color=\"green\">Is Mobile: </color>{deviceInfo.isMobile}");
            builder.Append($"\n<color=\"green\">Is Tablet: </color>{deviceInfo.isTablet}");
            builder.Append($"\n<color=\"green\">Is Desktop: </color>{deviceInfo.isDesktop}");
            builder.Append($"\n<color=\"green\">Is TV: </color>{deviceInfo.isTV}");
            _initializationStatusText.text = builder.ToString();
            
            GameplayMarkup.GameReady();
        }
    }
}
