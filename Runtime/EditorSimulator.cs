#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VervePlace.YandexGames
{
    internal enum SimAd { Complete, Skip, Error, Offline, DuplicateReward, Manual, Visual }
    internal enum SimLogin { Account, KeepGuestProgress, Cancel }
    internal enum SimDevice { Desktop, Mobile, Tablet, TV }

    [Serializable]
    internal sealed class SimulationSettings
    {
        public int delayMs = 100;
        public bool offline, failStartup, startPaused, signedIn, privateProfile, restrictMethods;
        public bool bannerAvailable = true, sampleOpponents = true;
        public bool timericAscending, hideLeaderboardBots;
        public string missingLeaderboard = "";
        [NonSerialized] public SimBoardCatalog boards = new();
        public string language = "ru", appId = "442695", payload = "", promoId = "", name = "Player";
        public SimDevice device;
        public SimAd interstitial = SimAd.Visual, rewarded = SimAd.Visual;
        public int closeDelaySeconds;
        public bool visualBanner = true;
        public SimLogin login;
        public SimPayment payment;
        public long timeOffsetMs;
        public string intent = "", inappId = "", remoteFlags = "";
        public bool gameAvailable = true, reviewAvailable = true, sendReview = true;
        public bool shortcutAvailable = true, acceptShortcut = true;
    }

    // The visual ad panels exist only for the duration of a simulated impression.
    internal sealed partial class EditorSimulator : ISdkTransport
    {
        internal static readonly EditorSimulator Instance = new();
        private const string SettingsKey = "VervePlace.YandexGames.Simulator.";
        internal SimulationSettings Settings = new() { boards = SimBoardCatalog.Load() };
        internal readonly Queue<string> History = new();
        internal bool SignedIn { get; private set; }
        internal bool Fullscreen { get; private set; }
        internal bool FailNext;
        internal bool ManualAd => _manual != null;
        private Action<SimAd> _manual;
        private EditorAdOverlay _fullscreenAd, _stickyAd;
        internal bool AdPaused { get; private set; }
        private bool _banner, _keepGuest;
        private readonly Dictionary<string,string> _saves = new();
        private string ProfileId => !SignedIn || _keepGuest ? "guest" : "local";
        private readonly List<(double due, Action callback)> _queue = new();
        internal Func<double> Clock = () => EditorApplication.timeSinceStartup;

        internal void SaveSettings()
        {
            SessionState.SetString(SettingsKey + Application.dataPath, JsonUtility.ToJson(Settings));
            BoardVersion++;
        }

        internal void ResetSession()
        {
            ClearAds();
            EditorApplication.update -= Tick;
            _queue.Clear();
            _manual = null;
            History.Clear();
            _saves.Clear();
            ResetServices();
            ResetMultiplayer();
            _boards.Clear();
            BoardVersion++;
            _requests.Clear();
            _keepGuest = _banner = Fullscreen = FailNext = false;
            var saved = SessionState.GetString(SettingsKey + Application.dataPath, "");
            JsonUtility.FromJsonOverwrite(string.IsNullOrEmpty(saved) ? JsonUtility.ToJson(new SimulationSettings()) : saved, Settings);
            // Older editor sessions stored Complete even if the user never configured ads.
            if (saved.Length != 0 && !saved.Contains("\"visualBanner\""))
            {
                if (Settings.interstitial == SimAd.Complete) Settings.interstitial = SimAd.Visual;
                if (Settings.rewarded == SimAd.Complete) Settings.rewarded = SimAd.Visual;
                Settings.visualBanner = true;
                SaveSettings();
            }
            SignedIn = Settings.signedIn;
        }

        internal void Log(string text)
        {
            if (History.Count >= 30) History.Dequeue();
            History.Enqueue($"{Clock():F2}   {text}");
        }

        private void Later(Action callback)
        {
            _queue.Add((Clock() + Math.Max(0, Settings.delayMs) / 1000d, callback));
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        internal void Tick()
        {
            double now = Clock();
            foreach (var item in _queue.Where(item => item.due <= now).ToArray())
            {
                if (!_queue.Remove(item)) continue;
                try { item.callback(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
            TickPlayback();
            if (_queue.Count == 0 && _replays.Count == 0) EditorApplication.update -= Tick;
        }

        private bool TakeFailure()
        {
            bool fail = FailNext;
            FailNext = false;
            return fail;
        }

        private void Request(int id, string name, Func<string> run)
        {
            bool fail = TakeFailure();
            string profile = ProfileId;
            int version = PlayerAccount.SelectionVersion;
            bool selecting = PlayerAccount.IsSelectingProgress;
            bool scoped = name is not ("Initialize" or "RefreshPlayer" or "Flags" or "Clipboard" or "Fullscreen"
                or "Game" or "Games" or "StickyShow" or "StickyHide" or "StickyStatus" or "Warmup" or "Catalog");
            Later(() =>
            {
                try
                {
                    if (fail || Settings.offline) throw new InvalidOperationException("Simulated network failure.");
                    if (name != "Initialize" && !YandexGamesSDK.IsInitialized) throw new InvalidOperationException("SDK not initialized.");
                    if (scoped &&
                        (selecting || PlayerAccount.IsSelectingProgress || version != PlayerAccount.SelectionVersion || profile != ProfileId)) throw new InvalidOperationException("Player changed.");
                    var result = run();
                    Log($"{name} #{id}  OK");
                    SdkRequests.Complete(id, 0, result ?? "null");
                }
                catch (Exception ex)
                {
                    Log($"{name} #{id}  {ex.Message}");
                    SdkRequests.Complete(id, 1, ex.Message);
                }
            });
        }

        internal YandexGamesEnvironment Environment => new()
        {
            app = new() { id = Settings.appId },
            i18n = new() { lang = Settings.language, tld = "ru" },
            browser = new() { lang = Settings.language },
            payload = Settings.payload,
            referrer = string.IsNullOrEmpty(Settings.promoId) ? null : new() { type = "promo", promoId = Settings.promoId, intent = Settings.intent, inappId = Settings.inappId }
        };

        internal YandexGamesDeviceInfo DeviceInfo => new()
        {
            deviceType = Settings.device.ToString().ToLowerInvariant(),
            isDesktop = Settings.device == SimDevice.Desktop, isTablet = Settings.device == SimDevice.Tablet,
            isTV = Settings.device == SimDevice.TV, isMobile = Settings.device == SimDevice.Mobile
        };

        public void Initialize(int id) => Request(id, "Initialize", () =>
        {
            if (Settings.failStartup) throw new InvalidOperationException("Simulated initialization failure.");
            if (Settings.startPaused) GameplayMarkup.SetPaused(true);
            return null;
        });

        public void Profile(int id, string size) => Request(id, "Profile", () =>
        {
            bool visible = SignedIn && !Settings.privateProfile;
            return JsonUtility.ToJson(new PlayerAccountProfileDataResponse
            {
                uniqueID = ProfileId, name = visible ? Settings.name : "",
                profilePicture = visible ? EditorAvatars.Url(ProfileId, size) : "",
                payingStatus = "unknown", signature = "",
                userIDsPerGame = visible && !Settings.restrictMethods && int.TryParse(Settings.appId, out var appId)
                    ? new[] { new PlayerAccountProfileDataResponse.UserIDsPreGame { appID = appId, userID = ProfileId } }
                    : Array.Empty<PlayerAccountProfileDataResponse.UserIDsPreGame>()
            });
        });

        internal void ClearPlayer()
        {
            _saves.Remove(ProfileId);
            _stats.Remove(ProfileId);
            SessionState.EraseString(PurchaseKey);
            _sessions.RemoveAll(row => row.owner == ProfileId);
            foreach (var table in _boards.Values) table.RemoveAll(entry => entry.player.uniqueID == ProfileId);
            BoardVersion++;
            _requests.Clear();
            Log("Cleared local profile data");
        }

        internal void SignOut()
        {
            bool notify = SignedIn && YandexGamesSDK.IsInitialized;
            if (notify) PlayerAccount.SelectionChanged(true);
            SignedIn = false;
            _keepGuest = false;
            if (notify) PlayerAccount.SelectionChanged(false);
            Log("Guest");
        }

        public void Call(int id, SdkOperation operation, string value, string option)
        {
            int time = SessionTime;
            Request(id, operation.ToString(), () =>
            {
                switch (operation)
                {
                    case SdkOperation.SessionInit: return BeginSession(value, option);
                    case SdkOperation.SessionCommit: return RecordMove(value, option, time);
                    case SdkOperation.SessionPush: return StoreSession(value, option);
                    case SdkOperation.Authorize:
                        if (SignedIn) return "false";
                        PlayerAccount.SelectionChanged(true);
                        try
                        {
                            if (Settings.login == SimLogin.Cancel) throw new OperationCanceledException("Authorization cancelled.");
                            _keepGuest = Settings.login == SimLogin.KeepGuestProgress;
                            SignedIn = true;
                            return "true";
                        }
                        finally { PlayerAccount.SelectionChanged(false); }
                    case SdkOperation.Fullscreen:
                        Fullscreen = value == "on";
                        return Fullscreen ? "true" : "false";
                    case SdkOperation.StickyStatus:
                    case SdkOperation.StickyHide:
                    case SdkOperation.StickyShow:
                        if (!Settings.bannerAvailable)
                        {
                            _banner = false;
                            RefreshBanner();
                            return "{\"stickyAdvIsShowing\":false,\"reason\":\"ADV_IS_NOT_CONNECTED\"}";
                        }
                        if (operation != SdkOperation.StickyStatus) _banner = operation == SdkOperation.StickyShow;
                        RefreshBanner();
                        return _banner ? "{\"stickyAdvIsShowing\":true}" : "{\"stickyAdvIsShowing\":false}";
                    default: return SimulateService(operation, value, option);
                }
            });
        }

        internal void RefreshBanner()
        {
            if (!Settings.bannerAvailable) _banner = false;
            if (_banner && Settings.visualBanner && EditorAdOverlay.Available)
                _stickyAd ??= new EditorAdOverlay();
            else
            {
                _stickyAd?.Dispose();
                _stickyAd = null;
            }
        }

        private void ClearAds()
        {
            _fullscreenAd?.Dispose();
            _stickyAd?.Dispose();
            _fullscreenAd = _stickyAd = null;
            AdPaused = false;
        }

        public void ShowAd(int id, bool rewarded)
        {
            var outcome = rewarded ? Settings.rewarded : Settings.interstitial;
            bool fail = TakeFailure();
            bool resume = false;
            void Emit(AdEvent kind, string message = "")
            {
                Log($"{(rewarded ? "Video" : "Fullscreen")} #{id}  {kind}");
                AdSession.Receive(id, (int)kind, message);
            }
            void Finish(SimAd result)
            {
                _fullscreenAd?.Dispose();
                _fullscreenAd = null;
                try { NotifyResult(result); }
                finally
                {
                    AdPaused = false;
                    if (resume) GameplayMarkup.SetPaused(false);
                }
            }
            void NotifyResult(SimAd result)
            {
                if (result == SimAd.Error || result == SimAd.Offline)
                {
                    Emit(result == SimAd.Offline && !rewarded ? AdEvent.Offline : AdEvent.Error, result.ToString());
                    return;
                }
                if (rewarded && result != SimAd.Skip) Emit(AdEvent.Reward);
                if (rewarded && result == SimAd.DuplicateReward) Emit(AdEvent.Reward);
                Emit(rewarded || result == SimAd.Skip ? AdEvent.Close : AdEvent.Shown);
            }
            Later(() =>
            {
                if (!YandexGamesSDK.IsInitialized || fail) { Finish(SimAd.Error); return; }
                if (Settings.offline) { Finish(SimAd.Offline); return; }
                if (outcome == SimAd.Offline || outcome == SimAd.Error || (!rewarded && outcome == SimAd.Skip))
                {
                    Finish(outcome);
                    return;
                }
                if (outcome == SimAd.Visual && EditorAdOverlay.Available)
                {
                    try { _fullscreenAd = new EditorAdOverlay(rewarded, Settings.closeDelaySeconds, Finish); }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                        Finish(SimAd.Error);
                        return;
                    }
                }
                else if (outcome == SimAd.Manual) _manual = Finish;
                else Later(() => Finish(outcome));

                resume = !GameplayMarkup.IsPaused;
                AdPaused = true;
                try { GameplayMarkup.SetPaused(true); }
                catch (Exception ex) { Debug.LogException(ex); }
                Emit(AdEvent.Open);
            });
        }

        internal void ResolveAd(SimAd outcome)
        {
            var finish = _manual;
            _manual = null;
            finish?.Invoke(outcome);
        }
    }
}
#endif
