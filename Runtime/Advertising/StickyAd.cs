using System;

namespace VervePlace.YandexGames
{
    public static class StickyAd
    {
        [Serializable]
        private class Status
        {
            public bool stickyAdvIsShowing = false;
            public string reason = "";
        }

        private static void Request(SdkOperation op, Action<bool, string> result, Action<string> error) =>
            SdkRequests.Query<Status>(op, s =>
            {
                if (result != null) result(s.stickyAdvIsShowing, s.reason ?? "");
                else if (!string.IsNullOrEmpty(s.reason)) SdkRequests.Fail(error, s.reason);
            }, error);

        public static void Show() => Show(null);
        public static void Show(Action<bool, string> result, Action<string> error = null) =>
            Request(SdkOperation.StickyShow, result, error);
        public static void Hide() => Hide(null);
        public static void Hide(Action<bool, string> result, Action<string> error = null) =>
            Request(SdkOperation.StickyHide, result, error);

        public static void GetStatus(Action<bool, string> statusCallback) => GetStatus(statusCallback, null);
        public static void GetStatus(Action<bool, string> statusCallback, Action<string> error) =>
            Request(SdkOperation.StickyStatus, statusCallback, error);
    }
}
