using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VervePlace.YandexGames
{
    public static class PlayerAccount
    {
        public static event Action AuthorizationDialogOpened;
        public static event Action AuthorizationDialogClosed;
        public static event Action Authorized;
        public static event Action ProgressChanged;
        public static event Action<string> ProgressRefreshFailed;
        public static bool IsSelectingProgress { get; private set; }
        private static int s_selection;
        internal static int SelectionVersion => s_selection;
        private static bool s_authorizing;

        internal static void Reset()
        {
            s_authorizing = false;
            Authorized = null;
            IsSelectingProgress = false;
            s_selection = 0;
            ProgressChanged = null;
            ProgressRefreshFailed = null;
            AuthorizationDialogOpened = null;
            AuthorizationDialogClosed = null;
        }

        internal static void SelectionChanged(bool open)
        {
            ++s_selection;
            IsSelectingProgress = open;
            if (open)
            {
                Multiplayer.InvalidatePlayer();
                AuthorizationDialogOpened?.Invoke();
            }
            else
            {
                try { AuthorizationDialogClosed?.Invoke(); }
                finally { ProgressChanged?.Invoke(); }
            }
        }

        // Reacquire the selected player before allowing subscribers to reload their saves.
        public static void RefreshProgress()
        {
            Multiplayer.InvalidatePlayer();
            int version = ++s_selection;
            IsSelectingProgress = true;
            SdkRequests.Call(SdkOperation.RefreshPlayer, _ =>
            {
                if (version == s_selection) SelectionChanged(false);
            }, error =>
            {
                if (version == s_selection) SdkRequests.Fail(ProgressRefreshFailed, error);
            });
        }

#if UNITY_EDITOR
        public static bool IsAuthorized => YandexGamesSDK.IsInitialized && !IsSelectingProgress && EditorSimulator.Instance.SignedIn;
#else
        public static bool IsAuthorized => YandexGamesSDK.IsInitialized && GetPlayerAccountIsAuthorized();
        [DllImport("__Internal")]
        private static extern bool GetPlayerAccountIsAuthorized();
#endif

        public static void Authorize(Action onSuccessCallback = null, Action<string> onErrorCallback = null)
        {
            if (s_authorizing)
            {
                SdkRequests.Fail(onErrorCallback, "An authorization dialog is already open.");
                return;
            }
            s_authorizing = true;
            SdkRequests.Call(SdkOperation.Authorize, result =>
            {
                s_authorizing = false;
                try { onSuccessCallback?.Invoke(); }
                finally { if (result == "true") Authorized?.Invoke(); }
            }, message =>
            {
                s_authorizing = false;
                SdkRequests.Fail(onErrorCallback, message);
            });
        }

        public static void GetProfileData(Action<PlayerAccountProfileDataResponse> onSuccessCallback,
            Action<string> onErrorCallback = null, ProfilePictureSize pictureSize = ProfilePictureSize.medium) =>
            SdkRequests.Read((transport, id) => transport.Profile(id, pictureSize.ToString()), onSuccessCallback, onErrorCallback);

        public static void SetCloudSaveData(string cloudSaveDataJson, bool flush = false,
            Action onSuccessCallback = null, Action<string> onErrorCallback = null) =>
            SdkRequests.Call(SdkOperation.Save, _ => onSuccessCallback?.Invoke(), onErrorCallback, cloudSaveDataJson, flush ? "flush" : "");

        public static void GetCloudSaveData(Action<string> onSuccessCallback = null, Action<string> onErrorCallback = null) =>
            SdkRequests.Call(SdkOperation.Load, onSuccessCallback, onErrorCallback);

        public static void GetKeysCloudSaveData(IReadOnlyList<string> keys = null,
            Action<IReadOnlyDictionary<string, string>> onSuccessCallback = null, Action<string> onErrorCallback = null) =>
            SdkRequests.Query(SdkOperation.Keys, SdkMap<string>.Decode(onSuccessCallback, onErrorCallback),
                onErrorCallback, SdkMap<string>.Selection(keys));

        public static void SetStats(IReadOnlyDictionary<string, int> stats, Action onSuccessCallback = null,
            Action<string> onErrorCallback = null) =>
            SdkRequests.Call(SdkOperation.SetStats, _ => onSuccessCallback?.Invoke(), onErrorCallback, SdkMap<int>.Encode(stats));

        public static void IncrementStats(IReadOnlyDictionary<string, int> stats,
            Action<IReadOnlyDictionary<string, int>> successCallbackPtr, Action<string> errorCallbackPtr) =>
            SdkRequests.Query(SdkOperation.Increment, SdkMap<int>.Decode(successCallbackPtr, errorCallbackPtr),
                errorCallbackPtr, SdkMap<int>.Encode(stats));

        public static void GetStats(IReadOnlyList<string> statKeys = null,
            Action<IReadOnlyDictionary<string, int>> successCallbackPtr = null, Action<string> errorCallbackPtr = null) =>
            SdkRequests.Query(SdkOperation.GetStats, SdkMap<int>.Decode(successCallbackPtr, errorCallbackPtr),
                errorCallbackPtr, SdkMap<int>.Selection(statKeys));
    }
}
