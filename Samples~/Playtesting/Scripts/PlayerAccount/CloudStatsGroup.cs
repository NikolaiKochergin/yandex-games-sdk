using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace VervePlace.YandexGames.Samples
{
    public class CloudStatsGroup : MonoBehaviour
    {
        [SerializeField] private TMP_InputField _setStatsInputField;
        [SerializeField] private TMP_InputField _setKeysStatsInputField;
        [SerializeField] private TMP_Text _getStatsText;

        private void OnEnable() => PlayerAccount.ProgressChanged += ReloadStats;
        private void OnDisable() => PlayerAccount.ProgressChanged -= ReloadStats;

        private void ReloadStats()
        {
            _getStatsText.text = "";
            OnGetKeyStatsButtonClicked();
        }

        private bool TryReadStats(out Dictionary<string, int> stats)
        {
            stats = new();
            var pairs = _setStatsInputField.text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in pairs)
            {
                int split = pair.IndexOf('=');
                if (split <= 0 || !int.TryParse(pair.Substring(split + 1), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out int value) || !stats.TryAdd(pair.Substring(0, split), value))
                {
                    OnGetStatsError("Use unique keys and integers, e.g. coins=10 lives=3.");
                    return false;
                }
            }
            if (stats.Count > 0) return true;
            OnGetStatsError("Enter at least one stat, e.g. coins=10.");
            return false;
        }

        public void OnSetStatsButtonClicked()
        {
            if (TryReadStats(out var stats)) PlayerAccount.SetStats(stats, OnSetStatsSuccess, OnGetStatsError);
        }

        public void OnIncrementStatsButtonClicked()
        {
            if (TryReadStats(out var stats)) PlayerAccount.IncrementStats(stats, OnGetKeyStatsSuccess, OnGetStatsError);
        }

        public void OnGetKeyStatsButtonClicked()
        {
            var stats = _setKeysStatsInputField.text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            PlayerAccount.GetStats(stats, OnGetKeyStatsSuccess, OnGetStatsError);
        }

        private void OnGetKeyStatsSuccess(IReadOnlyDictionary<string, int> keysData)
        {
            _getStatsText.text = keysData.Count == 0 ? "No stats found" : "";
            foreach (KeyValuePair<string, int> keyData in keysData) 
                _getStatsText.text += $"<color=\"green\">{keyData.Key}</color>: {keyData.Value}\n";
        }

        private void OnSetStatsSuccess() => 
            _getStatsText.text = "<color=\"green\">Cloud stats successfully set</color>";
        
        private void OnGetStatsError(string error) => 
            _getStatsText.text = "<color=\"red\">" + error + "</color>";
    }
}