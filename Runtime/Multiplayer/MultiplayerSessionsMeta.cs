using System.Collections.Generic;
using System.Globalization;

namespace VervePlace.YandexGames
{
    // Null means "not supplied". Zero and negative values are valid scores.
    public class MultiplayerSessionsMeta
    {
        public int? meta1, meta2, meta3;

        internal string ToJson(out string keys)
        {
            var fields = new List<string>(3);
            keys = "";
            int?[] values = { meta1, meta2, meta3 };
            for (int i = 0; i < values.Length; i++)
            {
                if (!values[i].HasValue) continue;
                keys += i + 1;
                fields.Add("\"meta" + (i + 1) + "\":" + values[i].Value.ToString(CultureInfo.InvariantCulture));
            }
            return "{" + string.Join(",", fields) + "}";
        }
    }
}
