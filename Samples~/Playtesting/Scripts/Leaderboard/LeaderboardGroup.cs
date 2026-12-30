using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VervePlace.YandexGames.Samples
{
    public class LeaderboardGroup : MonoBehaviour
    {
        [SerializeField] private TMP_Dropdown _leaderboardDropdown;
        [SerializeField] private TMP_Text _leaderboardDescriptionText;
        [SerializeField] private Toggle _includeSelfToggle;
        [SerializeField] private TMP_InputField _leaderboardNameInputField;
        [SerializeField] private TMP_InputField _topPlayersCountInputField;
        [SerializeField] private TMP_InputField _competingPlayersCountInputField;

#if UNITY_EDITOR
        private SimBoardCatalog _mocks;
        private System.Collections.Generic.List<string> _originalNames;

        private void OnEnable()
        {
            if (!_leaderboardDropdown) return;
            _originalNames ??= _leaderboardDropdown.options.ConvertAll(option => option.text);
            _mocks = EditorSimulator.Instance.Settings.boards;
            _mocks.NamesChanged += RefreshNames;
            RefreshNames();
        }

        private void OnDisable()
        {
            if (_mocks != null) _mocks.NamesChanged -= RefreshNames;
        }

        private void RefreshNames()
        {
            var dropdown = _leaderboardDropdown;
            int previous = dropdown.value;
            var current = previous >= 0 && previous < dropdown.options.Count ? dropdown.options[previous].text : null;
            var names = new System.Collections.Generic.List<string>();
            if (!_mocks.configuredOnly || _mocks.items.Count == 0) names.AddRange(_originalNames);
            foreach (var board in _mocks.items)
                if (!names.Contains(board.name)) names.Add(board.name);
            dropdown.Hide();
            dropdown.ClearOptions();
            dropdown.AddOptions(names);
            int selected = names.IndexOf(current);
            dropdown.SetValueWithoutNotify(selected >= 0 ? selected : Mathf.Clamp(previous, 0, names.Count - 1));
            dropdown.RefreshShownValue();
        }
#endif
        
        private string SelectedName => string.IsNullOrWhiteSpace(_leaderboardNameInputField.text)
            ? _leaderboardDropdown.options[_leaderboardDropdown.value].text
            : _leaderboardNameInputField.text.Trim();

        public void OnGetLeaderboardDescriptionButtonClicked() =>
            Leaderboard.GetDescription(SelectedName, OnGetLeaderboardDescriptionSuccessCallback,
                OnGetLeaderboardErrorCallback);

        public void OnSetLeaderboardScoreButtonClicked()
        {
            string board = SelectedName;
            Leaderboard.SetScore(board, Random.Range(0, 100),
                () => GetPlayerEntry(board), OnGetLeaderboardErrorCallback);
        }

        public void OnGetLeaderboardPlayerEntryButtonClicked() => GetPlayerEntry(SelectedName);

        private void GetPlayerEntry(string board) =>
            Leaderboard.GetPlayerEntry(board, OnGetLeaderboardPlayerEntrySuccessCallback,
                OnGetLeaderboardErrorCallback);

        public void OnGetLeaderboardEntriesButtonClicked() =>
            Leaderboard.GetEntries(
                leaderboardName: SelectedName,
                OnGetLeaderboardEntriesSuccessCallback,
                OnGetLeaderboardErrorCallback,
                topPlayersCount: int.TryParse(_topPlayersCountInputField.text, out int topCount)
                    ? topCount
                    : 5,
                competingPlayersCount: int.TryParse(_competingPlayersCountInputField.text, out int competingCount)
                    ? competingCount
                    : 5,
                includeSelf: _includeSelfToggle.isOn);
        
        private void OnGetLeaderboardDescriptionSuccessCallback(LeaderboardDescriptionResponse response) => 
            _leaderboardDescriptionText.text = response == null ? "No description" : JsonUtility.ToJson(response, true);

        private void OnGetLeaderboardPlayerEntrySuccessCallback(LeaderboardEntryResponse response) =>
            _leaderboardDescriptionText.text = response == null ? "No score yet" : JsonUtility.ToJson(response, true);
        
        private void OnGetLeaderboardEntriesSuccessCallback(LeaderboardGetEntriesResponse response) => 
            _leaderboardDescriptionText.text = JsonUtility.ToJson(response, true);

        private void OnGetLeaderboardErrorCallback(string error) => 
            _leaderboardDescriptionText.text = "<color=\"red\">" + error + "</color>";
    }
}
