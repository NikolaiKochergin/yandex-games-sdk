using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

namespace VervePlace.YandexGames
{
    public enum InitializationState { NotStarted, Initializing, Ready, Failed }

    public static class YandexGamesSDK
    {
        private sealed class Attempt
        {
            internal bool Finished;
            internal Action<string> Notify;
        }

        private static Attempt s_current;
        public static InitializationState State { get; private set; }
        public static string LastInitializationError { get; private set; }

        public static bool CallbackLogging = false;

        public static bool IsInitialized => State == InitializationState.Ready;

#if UNITY_EDITOR
        public static YandexGamesEnvironment Environment => EditorSimulator.Instance.Environment;
        public static YandexGamesDeviceInfo DeviceInfo => EditorSimulator.Instance.DeviceInfo;
#else
        public static YandexGamesEnvironment Environment
        {
            get
            {
                string environmentJson = GetYandexGamesSdkEnvironment();
                return JsonUtility.FromJson<YandexGamesEnvironment>(environmentJson);
            }
        }

        public static YandexGamesDeviceInfo DeviceInfo
        {
            get
            {
                string deviceInfoJson = GetDeviceInfo();
                return JsonUtility.FromJson<YandexGamesDeviceInfo>(deviceInfoJson);
            }
        } 

#endif
        public static IEnumerator Initialize(Action onSuccessCallback = null) =>
            Initialize(onSuccessCallback, null);

        public static IEnumerator Initialize(Action onSuccessCallback, Action<string> onErrorCallback)
        {
            if (IsInitialized)
            {
                onSuccessCallback?.Invoke();
                yield break;
            }

            var first = s_current == null;
            var attempt = s_current ??= new Attempt();
            attempt.Notify += error =>
            {
                try
                {
                    if (error == null) onSuccessCallback?.Invoke();
                    else onErrorCallback?.Invoke(error);
                }
                catch (Exception ex) { Debug.LogException(ex); }
            };
            if (first)
            {
                State = InitializationState.Initializing;
                LastInitializationError = null;
                SdkRequests.Send((transport, id) => transport.Initialize(id),
                    _ => Finish(attempt, null), error => Finish(attempt, error ?? "SDK initialization failed."));
            }
            while (!attempt.Finished) yield return null;
        }

        private static void Finish(Attempt attempt, string error)
        {
            if (s_current != attempt) return;
            s_current = null;
            attempt.Finished = true;
            LastInitializationError = error;
            State = error == null ? InitializationState.Ready : InitializationState.Failed;
            if (error != null) Debug.LogWarning($"Yandex Games initialization failed: {error}");
            else if (CallbackLogging) Debug.Log("Yandex Games initialized.");
#if UNITY_WEBGL && !UNITY_EDITOR
            if (error == null) RegisterPlatformEvents(PlatformEvent);
#endif
            attempt.Notify(error);
            attempt.Notify = null;
        }

        [AOT.MonoPInvokeCallback(typeof(Action<int>))]
        internal static void PlatformEvent(int kind)
        {
            try
            {
                if (kind == 2) GameplayMarkup.HistoryBack();
                else if (kind == 0) PlayerAccount.SelectionChanged(true);
                else if (kind == 1) PlayerAccount.RefreshProgress();
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        [DllImport("__Internal")]
        private static extern void RegisterPlatformEvents(Action<int> callback);

        internal static void ResetInitialization()
        {
            if (s_current != null) s_current.Finished = true;
            s_current = null;
            State = InitializationState.NotStarted;
            LastInitializationError = null;
        }
        
        [DllImport("__Internal")]
        private static extern string GetYandexGamesSdkEnvironment();
        
        [DllImport("__Internal")]
        private static extern string GetDeviceInfo();
    }
}
