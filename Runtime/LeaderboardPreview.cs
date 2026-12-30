#if UNITY_EDITOR
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Entry = VervePlace.YandexGames.LeaderboardEntryResponse;

namespace VervePlace.YandexGames
{
    internal sealed class LeaderboardPreview : VisualElement
    {
        private const int PageSize = 5;
        private readonly Label _title = new() { name = "board-preview" };
        private readonly VisualElement _list = new();
        private readonly Label _details = new() { name = "entry-details", enableRichText = false };
        private readonly VisualElement _navigation = new();
        private readonly Button _previous, _next;
        private readonly IntegerField _page = new() { isDelayed = true, name = "board-page" };
        private readonly Label _total = new();
        private Entry[] _rows;

        internal LeaderboardPreview()
        {
            style.marginTop = 8;
            style.marginBottom = 6;
            _title.style.unityFontStyleAndWeight = FontStyle.Bold;
            _title.style.whiteSpace = _details.style.whiteSpace = WhiteSpace.Normal;
            Add(_title);
            Add(_list);
            Add(_details);
            _navigation.style.flexDirection = FlexDirection.Row;
            _navigation.style.alignItems = Align.Center;
            _previous = new Button(() => ShowPage(_page.value - 1)) { text = "Previous" };
            _next = new Button(() => ShowPage(_page.value + 1)) { text = "Next" };
            _previous.style.flexGrow = _next.style.flexGrow = 1;
            _page.style.width = 44;
            _page.tooltip = "Enter a page number to jump to it.";
            _page.RegisterValueChangedCallback(e => ShowPage(e.newValue));
            _navigation.Add(_previous);
            _navigation.Add(_page);
            _navigation.Add(_total);
            _navigation.Add(_next);
            Add(_navigation);
        }

        internal void ShowError(string message)
        {
            Show(System.Array.Empty<Entry>(), false);
            _title.text = message;
        }

        internal void Show(Entry[] rows, bool hidden)
        {
            _rows = rows;
            var local = rows.FirstOrDefault(r => r.player.uniqueID == "local");
            var title = rows.Length == 0 ? "Empty leaderboard" : $"{rows.Length} entries";
            if (local != null) title += $"   ·   Local player #{local.rank}";
            if (hidden) title += "   ·   Opponents hidden";
            _title.text = title;
            _title.tooltip = "Click a row to view the full name, player ID, score and extra data.";
            ShowPage(_page.value);
        }

        private void ShowPage(int number)
        {
            int pages = Mathf.Max(1, (_rows.Length + PageSize - 1) / PageSize);
            number = Mathf.Clamp(number, 1, pages);
            _page.SetValueWithoutNotify(number);
            _total.text = $"/ {pages}";
            _previous.SetEnabled(number > 1);
            _next.SetEnabled(number < pages);
            _navigation.style.display = pages > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            _list.Clear();
            _details.text = "";
            _details.style.display = DisplayStyle.None;
            foreach (var row in _rows.Skip((number - 1) * PageSize).Take(PageSize))
                AddEntry(row);
        }

        private void AddEntry(Entry row)
        {
            var player = row.player;
            bool hidden = player.scopePermissions.public_Name != "allow";
            string display = hidden ? "Private profile" : player.publicName;
            string info = $"#{row.rank}  {display}\nID: {player.uniqueID}    Score: {row.score}";
            if (!string.IsNullOrEmpty(row.extraData)) info += "\nExtra data: " + row.extraData;
            var button = new Button(() =>
            {
                _details.text = _details.text == info ? "" : info;
                _details.style.display = _details.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            }) { tooltip = info, name = "entry-" + row.rank };
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.height = 32;
            var rank = new Label("#" + row.rank);
            rank.style.width = 36;
            var icon = new Image { image = hidden ? null : EditorAvatars.Preview(player.uniqueID) };
            icon.style.width = icon.style.height = 24;
            icon.style.flexShrink = rank.style.flexShrink = 0;
            var nickname = new Label(display) { enableRichText = false };
            nickname.style.marginLeft = 6;
            nickname.style.flexGrow = 1;
            nickname.style.minWidth = 0;
            nickname.style.overflow = Overflow.Hidden;
            nickname.style.textOverflow = TextOverflow.Ellipsis;
            nickname.style.unityTextAlign = TextAnchor.MiddleLeft;
            if (hidden) nickname.style.unityFontStyleAndWeight = FontStyle.Italic;
            else if (player.uniqueID == "local") nickname.style.unityFontStyleAndWeight = FontStyle.Bold;
            var result = new Label(row.formattedScore);
            result.style.flexShrink = 0;
            button.Add(rank);
            button.Add(icon);
            button.Add(nickname);
            button.Add(result);
            _list.Add(button);
        }
    }
}
#endif
