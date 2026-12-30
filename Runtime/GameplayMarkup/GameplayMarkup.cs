using System;
using System.Runtime.InteropServices;
using AOT;

namespace VervePlace.YandexGames
{
    public static class GameplayMarkup
    {
        private static event Action<bool> Paused;
        private static bool s_listening;
        public static bool IsPaused { get; private set; }

        public static event Action<bool> GamePaused
        {
            add
            {
                Paused += value;
                if (s_listening)
                {
                    if (IsPaused) value?.Invoke(true);
                    return;
                }
                s_listening = true;
#if UNITY_WEBGL && !UNITY_EDITOR
                AddGamePauseListener(SetPaused);
#else
                if (IsPaused) value?.Invoke(true);
#endif
            }
            remove => Paused -= value;
        }

        internal static void Reset()
        {
            IsPaused = false;
            s_listening = false;
            Paused = null;
            HistoryBackEventHappened = null;
        }

        [MonoPInvokeCallback(typeof(Action<bool>))]
        internal static void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
#if UNITY_EDITOR
            EditorSimulator.Instance.SetPlaybackPaused(paused);
#endif
            IsPaused = paused;
            Paused?.Invoke(paused);
        }

        public static event Action HistoryBackEventHappened;
        internal static void HistoryBack() => HistoryBackEventHappened?.Invoke();

#if UNITY_EDITOR
        public static void GameReady() => EditorSimulator.Instance.Log("Ready");
        public static void GameStart() => EditorSimulator.Instance.SetGameplay(true);
        public static void GameStop() => EditorSimulator.Instance.SetGameplay(false);
        public static void DispatchExit()
        {
            if (YandexGamesSDK.IsInitialized && YandexGamesSDK.DeviceInfo.isTV)
                EditorSimulator.Instance.Log("Exit");
        }
#else
        public static void GameReady() => YandexGamesSdkGameReady();
        public static void GameStart() => YandexGamesSdkGameStart();
        public static void GameStop() => YandexGamesSdkGameStop();
        public static void DispatchExit() => DispatchExitEvent();
        [DllImport("__Internal")] private static extern void YandexGamesSdkGameReady();
        [DllImport("__Internal")] private static extern void YandexGamesSdkGameStart();
        [DllImport("__Internal")] private static extern void YandexGamesSdkGameStop();
        [DllImport("__Internal")] private static extern void DispatchExitEvent();
        [DllImport("__Internal")] private static extern void AddGamePauseListener(Action<bool> callback);
#endif
    }
}
