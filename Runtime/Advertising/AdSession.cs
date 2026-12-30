using System;
using AOT;
using UnityEngine;

namespace VervePlace.YandexGames
{
    internal enum AdEvent { Open, Reward, Close, Shown, Error, Offline }

    internal sealed class AdSession
    {
        private static int s_serial;
        private static AdSession s_active;
        private readonly int _id = unchecked(++s_serial);
        private bool _opened, _rewarded, _video;
        private Action _open, _reward, _offline;
        private Action<bool> _close;
        private Action<string> _error;

        internal static void Reset() => s_active = null;

        internal static void Show(bool video, Action open, Action reward, Action<bool> close,
            Action<string> error, Action offline)
        {
            if (s_active != null)
            {
                SdkRequests.Fail(error, "Another ad is already in progress.");
                return;
            }
            var ad = new AdSession
            {
                _open = open, _reward = reward, _close = close, _error = error,
                _offline = offline, _video = video
            };
            s_active = ad;
            try
            {
                if (SdkRequests.Transport == null) throw new InvalidOperationException("No ad transport.");
                SdkRequests.Transport.ShowAd(ad._id, video);
            }
            catch (Exception ex) { Receive(ad._id, (int)AdEvent.Error, ex.Message); }
        }

        [MonoPInvokeCallback(typeof(Action<int, int, string>))]
        internal static void Receive(int id, int kind, string message)
        {
            var ad = s_active;
            if (ad == null || ad._id != id) return;
            try { ad.Handle((AdEvent)kind, message); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        private void Handle(AdEvent kind, string message)
        {
            switch (kind)
            {
                case AdEvent.Open when !_opened:
                    _opened = true;
                    _open?.Invoke();
                    break;
                case AdEvent.Reward when _video && _opened && !_rewarded:
                    _rewarded = true;
                    _reward?.Invoke();
                    break;
                case AdEvent.Close:
                case AdEvent.Shown:
                    s_active = null;
                    _close?.Invoke(kind == AdEvent.Shown);
                    break;
                case AdEvent.Offline:
                case AdEvent.Error:
                    s_active = null;
                    try
                    {
                        if (kind == AdEvent.Offline && _offline != null) _offline();
                        else SdkRequests.Fail(_error, string.IsNullOrEmpty(message) ? "Offline" : message);
                    }
                    finally
                    {
                        // Fullscreen may also send onClose after onError. Late events are ignored by id.
                        if (!_video) _close?.Invoke(false);
                    }
                    break;
            }
        }
    }
}
