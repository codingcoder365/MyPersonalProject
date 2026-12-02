using System.Collections.Generic;
using LiarsDen.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Room-owned identities move between ranks; hidden views retain their pre-result positions.</summary>
    public sealed class RoomLeaderboard : MonoBehaviour
    {
        public const float MoveSeconds = .62f;
        const float RowHeight = 56f, Pitch = 62f, HeaderHeight = 32f;
        sealed class Row
        {
            public RectTransform Root;
            public Image Background, Accent, Face;
            public Text Rank, Name, Wins, Gain, Kind, Unit, Detail;
            public ScoreEntry Score;
            public Vector2 From, To;
            public float Elapsed = 1f;
            public bool Moving, Award;
            public int DetailIndex;
            public float DetailElapsed;
        }
        readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
        readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
        readonly List<Sprite> ownedPortraits = new List<Sprite>();
        static readonly Color Rest = new Color(.09f, .13f, .13f, .92f);
        static readonly Color Winner = new Color(.28f, .23f, .12f, .98f);
        RectTransform rect;
        LayoutElement layout;
        Text caption;
        int maximum;
        bool primed;

        public RectTransform Rect => rect;
        public int Count => rows.Count;
        public int Matches { get; private set; }
        public int AnimationRevision { get; private set; }
        public bool IsAnimating
        { get { foreach (var row in rows.Values) if (row.Moving) return true; return false; } }

        public static RoomLeaderboard Create(RectTransform parent, string name, float width, int maximum = 8)
        {
            var root = Ui.Rect(name, parent);
            root.sizeDelta = new Vector2(Mathf.Max(280f, width), HeaderHeight);
            var board = root.gameObject.AddComponent<RoomLeaderboard>();
            board.rect = root; board.maximum = Mathf.Clamp(maximum, 1, 8);
            board.layout = root.gameObject.AddComponent<LayoutElement>();
            board.layout.preferredWidth = root.sizeDelta.x;
            board.layout.minHeight = board.layout.preferredHeight = HeaderHeight;
            var heading = Ui.Label(root, "Heading", "STANDINGS", 19, PlaceholderArt.Brass, TextAnchor.MiddleLeft, FontStyle.Bold);
            heading.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(4, 0), new Vector2(170, 28));
            board.caption = Ui.Label(root, "Matches", "", 17, new Color(.68f, .70f, .64f), TextAnchor.MiddleRight);
            board.caption.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-4, 0), new Vector2(180, 28));
            return board;
        }

        public void SetScores(IReadOnlyList<ScoreEntry> scores, int matches, bool animate = true)
        {
            if (scores == null || scores.Count == 0) { Clear(); return; }
            matches = Mathf.Max(0, matches);
            if (primed && matches < Matches) Clear();
            var sorted = new List<ScoreEntry>();
            var ids = new HashSet<int>();
            foreach (var score in scores)
                if (score != null && score.Id > 0 && ids.Add(score.Id)) sorted.Add(score);
            // Placement points rank first, then wins (older hosts send wins only, so points are all zero).
            sorted.Sort((a, b) =>
            {
                int points = b.Points.CompareTo(a.Points);
                if (points != 0) return points;
                int wins = b.Wins.CompareTo(a.Wins);
                return wins != 0 ? wins : a.Id.CompareTo(b.Id);
            });
            bool usePoints = sorted.Exists(s => s.Points > 0);
            if (sorted.Count > maximum) sorted.RemoveRange(maximum, sorted.Count - maximum);
            ids.Clear(); foreach (var score in sorted) ids.Add(score.Id);
            var removed = new List<int>();
            foreach (var pair in rows) if (!ids.Contains(pair.Key)) removed.Add(pair.Key);
            foreach (int id in removed) { rows[id].Root.gameObject.SetActive(false); Destroy(rows[id].Root.gameObject); rows.Remove(id); }

            bool began = false;
            for (int rank = 0; rank < sorted.Count; rank++)
            {
                var score = sorted[rank];
                bool existed = rows.TryGetValue(score.Id, out var row);
                if (!existed) { row = MakeRow(score.Id); rows.Add(score.Id, row); }
                var target = new Vector2(0, -HeaderHeight - rank * Pitch);
                int gained = existed ? score.Points - row.Score.Points : 0;
                if (existed && gained == 0) gained = score.Wins - row.Score.Wins;
                bool moved = existed && row.To != target;
                bool award = primed && matches > Matches && gained > 0;
                bool changed = !existed || moved || gained != 0;
                if (changed)
                {
                    row.From = existed ? row.Root.anchoredPosition : target;
                    row.To = target; row.Award = animate && award;
                    row.Moving = animate && primed && existed && (moved || award);
                    row.Elapsed = row.Moving ? 0f : MoveSeconds;
                    row.Gain.text = row.Award ? "+" + gained : "";
                    if (row.Award) row.Root.SetAsLastSibling();
                    began |= row.Moving;
                    if (!row.Moving) Paint(row, 1f);
                }
                if (!animate)
                {
                    row.From = row.To = target; row.Moving = row.Award = false;
                    row.Elapsed = MoveSeconds; row.Gain.text = ""; Paint(row, 1f);
                }
                row.Score = score;
                row.Rank.text = (rank + 1).ToString();
                row.Rank.color = rank == 0 ? PlaceholderArt.Brass : new Color(.65f, .70f, .67f);
                row.Name.text = score.Name ?? ""; // Rich text is disabled: names remain literal.
                int shown = usePoints ? score.Points : score.Wins;
                row.Wins.text = Mathf.Max(0, shown).ToString();
                row.Unit.text = usePoints ? (shown == 1 ? "pt" : "pts") : "wins";
                SetDetail(row, usePoints);
                row.Kind.text = score.Human ? "" : score.Emoji == "😈" ? "HOUSE" : "BOT";
                row.Kind.enabled = !row.Award;
                row.Face.sprite = Portrait(score.Emoji);
                row.Face.enabled = row.Face.sprite != null;
                row.Accent.color = DirectionalCharacterArt.ForEmoji(score.Emoji).Accent;
            }
            if (began) AnimationRevision++;
            Matches = matches; primed = true;
            caption.text = matches == 0 ? "New table" : matches + (matches == 1 ? " game played" : " games played");
            float height = HeaderHeight + sorted.Count * Pitch;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            layout.minHeight = layout.preferredHeight = height;
        }

        static void SetDetail(Row row, bool usePoints)
        {
            var score = row.Score;
            var detail = new List<string>();
            if (usePoints && score.Wins > 0) detail.Add(score.Wins + (score.Wins == 1 ? " win" : " wins"));
            int count = score.Awards == null ? 0 : score.Awards.Count;
            if (count > 0)
            {
                row.DetailIndex %= count;
                string title = score.Awards[row.DetailIndex];
                if (!string.IsNullOrEmpty(title)) detail.Add(title + (count > 1 ? " (" + (row.DetailIndex + 1) + "/" + count + ")" : ""));
            }
            else row.DetailIndex = 0;
            row.Detail.text = string.Join("  ·  ", detail);
            bool twoLines = row.Detail.text.Length > 0;
            row.Name.rectTransform.offsetMin = new Vector2(108, twoLines ? -4 : -22);
            row.Name.rectTransform.offsetMax = new Vector2(-120, twoLines ? 26 : 22);
            row.Detail.enabled = twoLines;
        }

        Row MakeRow(int id)
        {
            var bg = Ui.Panel(rect, "Row " + id, Rest);
            var root = bg.rectTransform;
            root.anchorMin = new Vector2(0, 1); root.anchorMax = Vector2.one; root.pivot = new Vector2(.5f, 1);
            root.sizeDelta = new Vector2(0, RowHeight);
            var row = new Row { Root = root, Background = bg };
            row.Accent = Ui.Panel(root, "Accent", PlaceholderArt.Brass, false);
            row.Accent.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(0, -7), new Vector2(3, 42));
            row.Rank = Label(root, "Rank", "", 24, PlaceholderArt.Brass, 8, 34);
            row.Face = Ui.Panel(root, "Avatar", Color.white, false);
            row.Face.preserveAspect = true;
            row.Face.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(44, -2), new Vector2(52, 52));
            row.Name = Ui.Label(root, "Name", "", 24, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
            row.Name.supportRichText = false;
            row.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.Name.verticalOverflow = VerticalWrapMode.Truncate;
            row.Name.resizeTextForBestFit = true; row.Name.resizeTextMinSize = 17; row.Name.resizeTextMaxSize = 24;
            row.Name.rectTransform.anchorMin = new Vector2(0, .5f); row.Name.rectTransform.anchorMax = new Vector2(1, .5f);
            row.Name.rectTransform.offsetMin = new Vector2(108, -22); row.Name.rectTransform.offsetMax = new Vector2(-120, 22);
            row.Kind = Ui.Label(root, "Kind", "", 12, new Color(.62f, .68f, .64f), TextAnchor.MiddleRight);
            row.Kind.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-78, -16), new Vector2(38, 24));
            row.Wins = Ui.Label(root, "Wins", "", 30, PlaceholderArt.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            row.Wins.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-22, -1), new Vector2(46, 36));
            row.Unit = Ui.Label(root, "Wins label", "wins", 13, new Color(.70f, .72f, .65f));
            row.Unit.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-22, -33), new Vector2(46, 18));
            row.Detail = Ui.Label(root, "Detail", "", 14, PlaceholderArt.Brass, TextAnchor.MiddleLeft);
            row.Detail.supportRichText = false;
            row.Detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.Detail.verticalOverflow = VerticalWrapMode.Truncate;
            row.Detail.resizeTextForBestFit = true; row.Detail.resizeTextMinSize = 11; row.Detail.resizeTextMaxSize = 14;
            row.Detail.rectTransform.anchorMin = new Vector2(0, .5f); row.Detail.rectTransform.anchorMax = new Vector2(1, .5f);
            row.Detail.rectTransform.offsetMin = new Vector2(108, -26); row.Detail.rectTransform.offsetMax = new Vector2(-82, -4);
            row.Detail.enabled = false;
            row.Gain = Ui.Label(root, "Gain", "", 21, PlaceholderArt.Good, TextAnchor.MiddleCenter, FontStyle.Bold);
            row.Gain.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-67, -10), new Vector2(40, 30));
            return row;
        }

        static Text Label(RectTransform parent, string name, string value, int size, Color color, float x, float width)
        {
            var text = Ui.Label(parent, name, value, size, color);
            text.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(x, -2), new Vector2(width, 52));
            return text;
        }

        Sprite Portrait(string emoji)
        {
            string id = DirectionalCharacterArt.ForEmoji(emoji).Id;
            if (portraits.TryGetValue(id, out var cached)) return cached;
            var source = DirectionalCharacterArt.Frame(id, 0, "smug");
            if (!source) return null;
            var r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x + r.width * .16f, r.y + r.height * .33f, r.width * .68f, r.height * .65f),
                new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = "Standings portrait / " + id;
            portraits.Add(id, sprite); ownedPortraits.Add(sprite);
            return sprite;
        }

        void Update()
        {
            foreach (var row in rows.Values)
            {
                // One legible award at a time on the shared screen; metadata keepalives do not reset it.
                if (row.Score != null && row.Score.Awards != null && row.Score.Awards.Count > 1)
                {
                    row.DetailElapsed += Time.unscaledDeltaTime;
                    if (row.DetailElapsed >= 3f)
                    {
                        row.DetailElapsed %= 3f; row.DetailIndex++;
                        SetDetail(row, row.Unit.text != "wins");
                    }
                }
                if (!row.Moving) continue;
                row.Elapsed = Mathf.Min(MoveSeconds, row.Elapsed + Time.unscaledDeltaTime);
                float t = row.Elapsed / MoveSeconds;
                Paint(row, t);
                if (t >= 1) row.Moving = row.Award = false;
            }
        }

        static void Paint(Row row, float t)
        {
            float eased = t * t * (3f - 2f * t);
            row.Root.anchoredPosition = Vector2.LerpUnclamped(row.From, row.To, eased);
            float accent = row.Award ? Mathf.Sin(t * Mathf.PI) : 0f;
            row.Background.color = Color.Lerp(Rest, Winner, accent);
            row.Root.localScale = Vector3.one * (1f + accent * .025f);
            row.Gain.color = new Color(PlaceholderArt.Good.r, PlaceholderArt.Good.g, PlaceholderArt.Good.b, row.Award ? 1f - eased : 0f);
            row.Gain.rectTransform.anchoredPosition = new Vector2(-67, -10 + eased * 9f);
            row.Kind.enabled = !row.Award || t >= 1f;
        }

        public void Clear()
        {
            foreach (var row in rows.Values) { row.Root.gameObject.SetActive(false); Destroy(row.Root.gameObject); }
            rows.Clear(); primed = false; Matches = 0; AnimationRevision = 0;
            if (caption) caption.text = "";
            if (rect) rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, HeaderHeight);
            if (layout) layout.minHeight = layout.preferredHeight = HeaderHeight;
        }

        void OnDestroy()
        {
            foreach (var sprite in ownedPortraits) if (sprite) Destroy(sprite);
            ownedPortraits.Clear(); portraits.Clear(); rows.Clear();
        }
    }
}
