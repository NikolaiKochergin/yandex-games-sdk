#if UNITY_LOCALIZATION
using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace VervePlace.YandexGames
{
    [Serializable]
    public class YandexGamesLocaleSelector : IStartupLocaleSelector, IInitialize
    {
        private const string LocaleKey = "selected-locale";

        [SerializeField] private LocaleIdentifier _defaultLocal = new(SystemLanguage.English);
        [SerializeField] private bool _isLocaleSaveToPrefs;

        public Locale GetStartupLocale(ILocalesProvider availableLocales)
        {
            Locale Find(string code) => string.IsNullOrWhiteSpace(code)
                ? null
                : availableLocales.GetLocale(new LocaleIdentifier(code));

            if (_isLocaleSaveToPrefs)
            {
                var saved = Find(PlayerPrefs.GetString(LocaleKey, ""));
                if (saved) return saved;
            }

            // Localization can start before the WebGL SDK has loaded.
            if (YandexGamesSDK.IsInitialized)
            {
                var platform = Find(YandexGamesSDK.Environment?.i18n?.lang);
                if (platform) return platform;
            }
            return availableLocales.GetLocale(_defaultLocal);
        }

        public void PostInitialization(LocalizationSettings settings)
        {
            if (!_isLocaleSaveToPrefs) return;
            Locale selectedLocale = settings.GetSelectedLocale();
            if (selectedLocale)
                PlayerPrefs.SetString(LocaleKey, selectedLocale.Identifier.Code);
        }
    }
}
#endif
