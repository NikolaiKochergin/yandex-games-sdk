using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace VervePlace.YandexGames.Samples
{
    public class RemoteConfigGroup : MonoBehaviour
    {
        [SerializeField] private TMP_Text _remoteFlagsInfoText;
        [SerializeField] private TMP_InputField _defaultFlagsInputField;
        [SerializeField] private TMP_InputField _clientFeaturesInputField;
        
        public void OnGetRemoteConfigurationFlagsButtonClicked()
        {
            Dictionary<string, string> defaultFlags = new();
            Dictionary<string, string> clientFeatures = new();

            if (!ReadPairs(_defaultFlagsInputField.text, defaultFlags) ||
                !ReadPairs(_clientFeaturesInputField.text, clientFeatures))
            {
                OnGetRemoteConfigurationFlagsErrorCallback("Use one unique key=value per line.");
                return;
            }

            RemoteConfig.GetFlags(OnGetRemoteConfigurationFlagsSuccessCallback, defaultFlags, clientFeatures, error =>
            {
                OnGetRemoteConfigurationFlagsSuccessCallback(defaultFlags);
                _remoteFlagsInfoText.text = $"Using local defaults ({error})\n" + _remoteFlagsInfoText.text;
            });
        }

        private static bool ReadPairs(string text, Dictionary<string,string> values)
        {
            foreach (var line in text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                int index = line.IndexOf('=');
                if (index < 1) return false;
                string key = line.Substring(0, index).Trim();
                if (key.Length == 0 || values.ContainsKey(key)) return false;
                values.Add(key, line.Substring(index + 1).Trim());
            }
            return true;
        }

        private void OnGetRemoteConfigurationFlagsSuccessCallback(IReadOnlyDictionary<string, string> response)
        {
            StringBuilder builder = new();
            foreach (KeyValuePair<string, string> pair in response)
                builder.Append("<color=\"green\">Key: </color>" + pair.Key + "; <color=\"green\">Value: </color>" + pair.Value + "\n");
            
            _remoteFlagsInfoText.text = builder.ToString();
        }

        private void OnGetRemoteConfigurationFlagsErrorCallback(string error) => 
            _remoteFlagsInfoText.text = "<color=\"red\">" + error + "</color>";
    }
}
