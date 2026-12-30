using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;

[assembly: InternalsVisibleTo("VervePlace.YandexGames.Tests")]

namespace VervePlace.YandexGames
{
    internal enum SdkOperation
    {
        Authorize, Save, Load, Keys, SetStats, Increment, GetStats, Flags,
        Warmup, Purchase, Consume, Purchases, Catalog, StickyStatus, StickyShow, StickyHide,
        CanReview, Review, CanShortcut, Shortcut, Fullscreen, Clipboard, Games, Game,
        SessionInit, SessionCommit, SessionPush, RefreshPlayer, PurchaseSigned, PurchasesSigned
    }

    // One id per invocation, even when the same method is used twice in one frame.
    // Editor implementations complete on the Unity thread via SdkRequests.Complete.
    internal interface ISdkTransport
    {
        void Call(int id, SdkOperation operation, string value, string option);
        void ShowAd(int id, bool rewarded);
        void Initialize(int id);
        void Profile(int id, string size);
        void Description(int id, string name);
        void SetScore(int id, string name, int score, string extra);
        void PlayerEntry(int id, string name, string size);
        void Entries(int id, string name, int top, int around, bool self, string size);
    }

    internal static class SdkRequests
    {
        private static readonly Dictionary<int, Action<int, string>> Pending = new();
        private static int s_nextId;
#if UNITY_WEBGL && !UNITY_EDITOR
        internal static readonly ISdkTransport Transport = new WebGLTransport();
#elif UNITY_EDITOR
        internal static ISdkTransport Transport = EditorSimulator.Instance;
#else
        internal static ISdkTransport Transport;
#endif

        internal static void Call(SdkOperation operation, Action<string> success, Action<string> error,
            string value = "", string option = "") =>
            Send((t, id) => t.Call(id, operation, value ?? "", option ?? ""), success, error);

        internal static void Query<T>(SdkOperation operation, Action<T> success, Action<string> error,
            string value = "", string option = "") where T : class =>
            Read((t, id) => t.Call(id, operation, value ?? "", option ?? ""), success, error);

        internal static void Fail(Action<string> error, string message)
        {
            if (error != null) error(message);
            else Debug.LogError(message);
        }

        internal static void Send(Action<ISdkTransport, int> start, Action<string> success, Action<string> error)
        {
            int id = unchecked(++s_nextId);
            Pending.Add(id, (failed, data) =>
            {
                if (failed == 0) success?.Invoke(data);
                else if (error != null) error(data);
                else Debug.LogError(data);
            });
            try
            {
                if (Transport == null)
                    Complete(id, 1, "Yandex Games requires a WebGL build or an Editor transport.");
                else
                    start(Transport, id);
            }
            catch (Exception ex)
            {
                Complete(id, 1, ex.Message);
            }
        }

        internal static void Read<T>(Action<ISdkTransport, int> start, Action<T> success, Action<string> error)
            where T : class
        {
            Send(start, json =>
            {
                T value;
                try { value = json == "null" ? null : JsonUtility.FromJson<T>(json); }
                catch (Exception ex)
                {
                    if (error != null) error(ex.Message);
                    else Debug.LogException(ex);
                    return;
                }
                success?.Invoke(value);
            }, error);
        }

        [MonoPInvokeCallback(typeof(Action<int, int, string>))]
        internal static void Complete(int id, int failed, string data)
        {
            if (!Pending.TryGetValue(id, out var callback)) return;
            Pending.Remove(id);
            try { callback(failed, data); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Pending.Clear();
            YandexGamesSDK.ResetInitialization();
            PlayerAccount.Reset();
            GameplayMarkup.Reset();
            AdSession.Reset();
            Multiplayer.Reset();
#if UNITY_EDITOR
            Transport = EditorSimulator.Instance;
            EditorSimulator.Instance.ResetSession();
#endif
        }
    }

    internal sealed class WebGLTransport : ISdkTransport
    {
        private static readonly Action<int, int, string> Reply = SdkRequests.Complete;

        public void Call(int id, SdkOperation operation, string value, string option) =>
            SdkCall(id, Reply, operation.ToString(), value, option);
        public void ShowAd(int id, bool rewarded) => ShowSdkAd(id, AdSession.Receive, rewarded);
        [DllImport("__Internal")]
        private static extern void SdkCall(int id, Action<int, int, string> reply, string operation, string value, string option);
        [DllImport("__Internal")]
        private static extern void ShowSdkAd(int id, Action<int, int, string> reply, bool rewarded);

        public void Initialize(int id) => YandexGamesSdkInitialize(id, Reply);
        public void Profile(int id, string size) => PlayerAccountGetProfileData(id, Reply, size);
        public void Description(int id, string name) => LeaderboardGetDescription(id, Reply, name);
        public void SetScore(int id, string name, int score, string extra) => LeaderboardSetScore(id, Reply, name, score, extra);
        public void PlayerEntry(int id, string name, string size) => LeaderboardGetPlayerEntry(id, Reply, name, size);
        public void Entries(int id, string name, int top, int around, bool self, string size) =>
            LeaderboardGetEntries(id, Reply, name, top, around, self, size);

        [DllImport("__Internal")]
        private static extern void YandexGamesSdkInitialize(int id, Action<int, int, string> reply);
        [DllImport("__Internal")]
        private static extern void PlayerAccountGetProfileData(int id, Action<int, int, string> reply, string size);
        [DllImport("__Internal")]
        private static extern void LeaderboardGetDescription(int id, Action<int, int, string> reply, string name);
        [DllImport("__Internal")]
        private static extern void LeaderboardSetScore(int id, Action<int, int, string> reply, string name, int score, string extra);
        [DllImport("__Internal")]
        private static extern void LeaderboardGetPlayerEntry(int id, Action<int, int, string> reply, string name, string size);
        [DllImport("__Internal")]
        private static extern void LeaderboardGetEntries(int id, Action<int, int, string> reply, string name, int top, int around, bool self, string size);
    }
}
