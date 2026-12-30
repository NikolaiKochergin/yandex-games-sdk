#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VervePlace.YandexGames
{
    internal sealed partial class YandexSimulatorWindow : EditorWindow
    {
        private static EditorSimulator Sim => EditorSimulator.Instance;

        [MenuItem("Window/Yandex Games/Simulator")]
        public static void Open()
        {
            var window = GetWindow<YandexSimulatorWindow>("Yandex Games");
            window.minSize = new Vector2(335, 360);
            window.Show();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            var scroll = new ScrollView();
            scroll.style.paddingLeft = scroll.style.paddingRight = 10;
            rootVisualElement.Add(scroll);
            var heading = new Label("Yandex Games   /   Simulator");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.fontSize = 16;
            heading.style.marginTop = 10;
            scroll.Add(heading);
            var status = new Label { name = "sdk-status" };
            scroll.Add(status);
            var config = Sim.Settings;
            var startup = Section(scroll, "Startup & network");
            ToggleField(startup, "Offline", config.offline, v => config.offline = v);
            ToggleField(startup, "Fail initialization", config.failStartup, v => config.failStartup = v);
            ToggleField(startup, "Start paused", config.startPaused, v => config.startPaused = v);
            var delay = new SliderInt("Delay (ms)", 0, 3000) { showInputField = true, value = config.delayMs };
            delay.RegisterValueChangedCallback(e => { config.delayMs = e.newValue; Sim.SaveSettings(); });
            startup.Add(delay);
            var actions = Row(startup);
            actions.Add(ActionButton("Fail next", () => Sim.FailNext = true));
            var pause = ActionButton("Pause / resume", () => GameplayMarkup.SetPaused(!GameplayMarkup.IsPaused));
            actions.Add(pause);

            var account = Section(scroll, "Player");
            ToggleField(account, "Start signed in", config.signedIn, v => config.signedIn = v);
            EditText(account, "Player name", config.name, v => config.name = v);
            Choose(account, "On sign-in", config.login, v => config.login = v);
            ToggleField(account, "Private profile", config.privateProfile, v => config.privateProfile = v);
            ToggleField(account, "Restrict ranking & IDs", config.restrictMethods, v => config.restrictMethods = v);
            var auth = Row(account);
            auth.Add(ActionButton("Sign in", () => PlayerAccount.Authorize(null, Sim.Log)));
            auth.Add(ActionButton("Sign out", Sim.SignOut));
            auth.Add(ActionButton("Clear player data", Sim.ClearPlayer));

            var boards = Section(scroll, "Leaderboards");
            DrawLeaderboards(boards, config);

            var ads = Section(scroll, "Advertising");
            Choose(ads, "Interstitial", config.interstitial, v => config.interstitial = v);
            Choose(ads, "Rewarded", config.rewarded, v => config.rewarded = v);
            var timer = new SliderInt("Close delay (s)", 0, 30) { showInputField = true, value = config.closeDelaySeconds };
            timer.RegisterValueChangedCallback(e => { config.closeDelaySeconds = e.newValue; Sim.SaveSettings(); });
            ads.Add(timer);
            ToggleField(ads, "Banner available", config.bannerAvailable, v => { config.bannerAvailable = v; Sim.RefreshBanner(); });
            ToggleField(ads, "Visual banner", config.visualBanner, v => { config.visualBanner = v; Sim.RefreshBanner(); });
            var adButtons = Row(ads);
            adButtons.Add(ActionButton("Complete", () => Sim.ResolveAd(SimAd.Complete)));
            adButtons.Add(ActionButton("Skip", () => Sim.ResolveAd(SimAd.Skip)));
            adButtons.Add(ActionButton("Error", () => Sim.ResolveAd(SimAd.Error)));
            var hint = new Label("Visual: use Game view. Manual: start an ad, then use the buttons above.");
            hint.style.whiteSpace = WhiteSpace.Normal;
            ads.Add(hint);

            var sessions = Section(scroll, "Multiplayer");
            ToggleField(sessions, "Add two sample rivals", config.sampleOpponents, v => config.sampleOpponents = v);
            var gameplay = Row(sessions);
            gameplay.Add(ActionButton("Start / resume", GameplayMarkup.GameStart));
            gameplay.Add(ActionButton("Stop", GameplayMarkup.GameStop));
            gameplay.Add(ActionButton("Clear sessions", Sim.ClearSessions));

            var environment = Section(scroll, "Environment");
            environment.value = false;
            EditText(environment, "App ID", config.appId, v => config.appId = v);
            Choose(environment, "Device", config.device, v => config.device = v);
            EditText(environment, "Language", config.language, v => config.language = v);
            EditText(environment, "Payload", config.payload, v => config.payload = v);
            EditText(environment, "Promo ID", config.promoId, v => config.promoId = v);

            EditText(environment, "Promo intent", config.intent, v => config.intent = v);
            EditText(environment, "Promo in-app ID", config.inappId, v => config.inappId = v);
            var offset = new LongField("Time offset (ms)") { value = config.timeOffsetMs };
            offset.RegisterValueChangedCallback(e => { config.timeOffsetMs = e.newValue; Sim.SaveSettings(); });
            environment.Add(offset);
            var back = ActionButton("TV Back", Sim.Back);
            environment.Add(back);

            var services = Section(scroll, "Services");
            services.value = false;
            EditText(services, "Flags (a=1;b=2)", config.remoteFlags, v => config.remoteFlags = v);
            Choose(services, "Purchase (coins)", config.payment, v => config.payment = v);
            services.Add(new Label("Pending purchases persist until consumed or cleared."));
            ToggleField(services, "Game 100001 available", config.gameAvailable, v => config.gameAvailable = v);
            ToggleField(services, "Review available", config.reviewAvailable, v => config.reviewAvailable = v);
            ToggleField(services, "Send review", config.sendReview, v => config.sendReview = v);
            ToggleField(services, "Shortcut available", config.shortcutAvailable, v => config.shortcutAvailable = v);
            ToggleField(services, "Accept shortcut", config.acceptShortcut, v => config.acceptShortcut = v);

            var log = Section(scroll, "Recent events");
            log.Add(ActionButton("Clear log", Sim.History.Clear));
            var history = new Label { name = "event-log" };
            history.style.whiteSpace = WhiteSpace.Normal;
            log.Add(history);

            void Refresh()
            {
                bool playing = EditorApplication.isPlaying;
                status.text = playing ? $"{YandexGamesSDK.State}  ·  {(Sim.SignedIn ? "Account" : "Guest")}  ·  {(GameplayMarkup.IsPaused ? "Paused" : "Active")}"
                    : "Press Play to start a local session.";
                actions.SetEnabled(playing);
                pause.SetEnabled(!Sim.AdPaused);
                back.SetEnabled(playing && YandexGamesSDK.IsInitialized && config.device == SimDevice.TV);
                gameplay.SetEnabled(playing && YandexGamesSDK.IsInitialized);
                auth.SetEnabled(playing && YandexGamesSDK.IsInitialized);
                adButtons.SetEnabled(playing && Sim.ManualAd);
                history.text = string.Join("\n", Sim.History.Reverse());
            }
            Refresh();
            scroll.schedule.Execute(Refresh).Every(200);
        }

        private static Foldout Section(VisualElement parent, string title)
        {
            var group = new Foldout { text = title, value = true };
            group.style.marginTop = 10;
            parent.Add(group);
            return group;
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            parent.Add(row);
            return row;
        }

        private static Button ActionButton(string title, Action run)
        {
            var button = new Button(run) { text = title };
            button.style.flexGrow = 1;
            return button;
        }

        private static void ToggleField(VisualElement parent, string label, bool initial, Action<bool> set)
        {
            var field = new Toggle(label) { value = initial };
            field.RegisterValueChangedCallback(e => { set(e.newValue); Sim.SaveSettings(); });
            parent.Add(field);
        }

        private static void EditText(VisualElement parent, string label, string initial, Action<string> set)
        {
            var field = new TextField(label) { value = initial };
            field.RegisterValueChangedCallback(e => { set(e.newValue); Sim.SaveSettings(); });
            parent.Add(field);
        }

        private static void Choose<T>(VisualElement parent, string label, T initial, Action<T> set) where T : Enum
        {
            var field = new EnumField(label, initial);
            field.RegisterValueChangedCallback(e => { set((T)e.newValue); Sim.SaveSettings(); });
            parent.Add(field);
        }
    }
}
#endif
