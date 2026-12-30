using TMPro;
using UnityEngine;

namespace VervePlace.YandexGames.Samples.Advertising
{
    public class AdvertisingGroup : MonoBehaviour
    {
        [SerializeField] private TMP_Text _advertisingInfoText;
        
        public void OnInterstitialAdButtonClicked()
        {
            string failure = null;
            InterstitialAd.Show(wasShownOnCloseCallback: shown =>
            {
                if (failure == null) _advertisingInfoText.text = $"Interstitial wasShown: {shown}";
            }, onErrorCallback: message => OnErrorCallback(failure = message));
        }

        public void OnRewardedAdButtonClicked()
        {
            bool rewarded = false;
            RewardedAd.Show(onRewardedCallback: () => { rewarded = true; OnRewardedCallback(); },
                onCloseCallback: () => { if (!rewarded) _advertisingInfoText.text = "Closed without reward"; },
                onErrorCallback: OnErrorCallback);
        }

        public void OnGetStickyAdStatusButtonClicked() => StickyAd.GetStatus(OnGetStickyAdStatusCallback, OnErrorCallback);
        public void OnStickyAdShowButtonClicked() => StickyAd.Show(OnGetStickyAdStatusCallback, OnErrorCallback);
        public void OnStickyAdHideButtonClicked() => StickyAd.Hide(OnGetStickyAdStatusCallback, OnErrorCallback);

        private void OnRewardedCallback() => 
            _advertisingInfoText.text = "Reward has been received";

        private void OnGetStickyAdStatusCallback(bool isStickyAdShowing, string reason) => 
            _advertisingInfoText.text = $"Sticky ad showing: {isStickyAdShowing}, reason: {reason}";

        private void OnErrorCallback(string errorMessage) => 
            _advertisingInfoText.text = $"<color=\"red\">{errorMessage}</color>";
    }
}
