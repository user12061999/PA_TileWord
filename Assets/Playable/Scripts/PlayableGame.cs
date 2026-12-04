using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PA.TileWord
{
    /// <summary>
    /// Playable Tile Word Explorer v4 (tháp chữ).
    /// - Tháp 6 tầng (ngắn trên, dài dưới), tiêu đề chủ đề ở đỉnh. Mỗi tầng là một từ cần ghép.
    /// - Bảng chữ 3x4: chữ dùng nhiều lần có số lần còn lại ở góc dưới phải.
    /// - Chạm chữ theo thứ tự của từ: chữ bay (vệt sáng) lên ô kế tiếp của tầng. Đủ từ -> tầng chuyển đỏ, sao xanh chạy viền màn hình.
    /// - Chọn sai: dấu X đỏ, chữ rơi vào khay 7 ô (chạm lại để dùng). Khay đầy -> màn kết.
    /// - Ghép từ theo thứ tự bất kỳ (nhiều từ dở cùng lúc). Chữ trong khay tự bay lên khi là chữ kế tiếp của từ đang ghép.
    /// - Hoàn thành liên tiếp trong 3 giây -> "N Combo". Bàn tay gợi ý chỉ có ở từ đầu tiên (tutorial).
    /// - Xong 6 tầng: pháo hoa, tối màn hình, end card (logo + Play Now, chạm đâu cũng mở store).
    /// Toàn bộ UI dựng bằng code (uGUI + TextMeshPro), chỉ dùng API Unity mà Luna Playworks hỗ trợ.
    /// </summary>
    public class PlayableGame : MonoBehaviour
    {
        [Header("Sprites (asset game gốc)")]
        public Sprite backgroundSprite;
        public Sprite tileSprite;
        public Sprite slotSprite;
        public Sprite logoSprite;
        public Sprite buttonSprite;
        public Sprite handSprite;
        public Sprite sparkleSprite;
        public Sprite crossSprite;       // cross.png (trắng, tô đỏ trong code)
        public Sprite pillCapSprite;     // mép trái 48x128 (ô bo góc trắng) để ghép nền bo góc
        public Sprite flashEdgesSprite;  // TrayWarningEdges: viền màn hình (đỏ khi sai, xanh khi xong từ)
        public Sprite trayWarningSprite;

        [Header("Font")]
        public TMP_FontAsset font;

        [Header("Audio")]
        public AudioClip music;          // music_main: nhạc nền lặp
        public AudioClip sfxTap;         // tile click: chọn đúng chữ
        public AudioClip sfxWrong;       // tile click blocked: chọn sai
        public AudioClip sfxWoodLand;    // crate crack: chữ rơi vào khay
        public AudioClip sfxHeaderDrop;  // rubber quick: tháp hiện ra
        public AudioClip sfxStreak;      // power up: sao xanh chạy viền / combo
        public AudioClip sfxSlotFill;    // coin pickup: chữ vào ô của tầng
        public AudioClip sfxWord;        // coins reward: xong 1 tầng
        public AudioClip sfxWin;         // level complete: pháo hoa
        public AudioClip sfxButton;      // ui_button_1: bấm CTA

        [Range(0f, 1f)] public float musicVolume = 0.45f;

        [Header("Luna Playground")]
        [LunaPlaygroundField("Tower title", 0, "Words")]
        public string towerTitle = "FRUITS";

        [LunaPlaygroundField("Target words (short to long)", 1, "Words")]
        [LunaPlaygroundFieldArrayLength(1, MaxWords)]
        [Tooltip("Mỗi từ một tầng (tối đa 6, 2–7 chữ A–Z), tự xếp ngắn ở trên, dài ở dưới. Từ đầu tiên dùng cho tutorial.")]
        public string[] targetWords = { "FIG", "PEAR", "LIME", "MELON", "MANGO", "GRAPE" };

        [LunaPlaygroundField("Board letters (12, row by row)", 2, "Words")]
        [Tooltip("12 chữ của bảng 3x4, đọc theo hàng từ trên xuống. Thiếu chữ cho các từ thì bảng tự sinh lại.")]
        public string boardLetters = "EAGMILNOPRFE";

        [LunaPlaygroundField("Board letter uses (12 digits)", 3, "Words")]
        [Tooltip("Số lần dùng của từng ô (1–9), cùng thứ tự với Board letters.")]
        public string boardUses = "333322222211";

        [LunaPlaygroundField("Combo window (s)", 1, "Gameplay")]
        [Range(1f, 10f)]
        public float comboWindow = 3f;

        [LunaPlaygroundField("Tray slots", 2, "Gameplay")]
        [LunaPlaygroundFieldStep(1)]
        [Range(MinTray, MaxTray)]
        public int traySlots = 7;

        // ---------------------------------------------------------------- layout constants
        private const float RefWidth = 1080f;
        private const float RefHeight = 1920f;

        private const int MaxWords = 6;
        private const int MinWordLength = 2;
        private const int MaxWordLength = 7;
        private const int MinTray = 3;
        private const int MaxTray = 8;
        private const int BoardCols = 4;
        private const int BoardRows = 3;
        private static readonly string[] DefaultWords = { "FIG", "PEAR", "LIME", "MELON", "MANGO", "GRAPE" };

        private const float TitleY = 895f;
        private const float BannerY = 800f;

        // Tháp: ô cùng tỉ lệ LetterTile.png (145x158).
        private const float TierTileW = 112f;
        private const float TierTileH = 122f;
        private const float TierStepX = 120f;
        private const float TierStepY = 128f;
        private const float TowerTopY = 690f;
        private const float TierFont = 74f;

        private const float TrayY = -95f;
        private const float TraySlot = 100f;
        private const float TrayGap = 12f;
        private const float TrayTileW = 86f;
        private const float TrayTileH = 94f;

        private const float BoardTileW = 168f;
        private const float BoardTileH = 183f;
        private const float BoardStepX = 192f;
        private const float BoardStepY = 192f;
        private const float BoardTopRowY = -255f;
        private const float BoardFont = 108f;

        private const float BottomBarHeight = 190f;

        private static readonly Color Brown = new Color32(107, 58, 30, 255);
        private static readonly Color Purple = new Color32(92, 24, 140, 255);
        private static readonly Color TierRed = new Color(0.88f, 0.2f, 0.25f, 1f);
        private static readonly Color TierEmpty = new Color(1f, 1f, 1f, 0.82f);
        private static readonly Color TrailColor = new Color(1f, 0.97f, 0.75f, 0.85f);
        private static readonly Color SparkleColor = new Color(1f, 0.93f, 0.55f, 0.95f);
        private static readonly Color BlueSparkle = new Color(0.45f, 0.8f, 1f, 1f);
        private static readonly Color BlueTrail = new Color(0.35f, 0.7f, 1f, 0.7f);

        private enum Phase { Intro, Tutorial, Free, End }

        /// <summary>Chữ đang bay: đích có thể đổi giữa chừng (đổi tầng khi tiền tố trùng nhiều từ).</summary>
        private class Flyer
        {
            public RectTransform Rect;
            public Image Background;
            public char Letter;
            public RectTransform Target;
            public int Word;
            public int Index;
            public LetterTile TrayTile;
        }

        // ---------------------------------------------------------------- runtime
        private string[] _words;
        private bool[] _done;
        private int[] _landed;
        private int[] _comboOf;
        private char[][] _slotChar;
        private Flyer[][] _slotFlyer;
        private Image[][] _tierTiles;
        private TextMeshProUGUI[][] _tierLabels;
        private float[] _tierY;

        private int[] _progress;
        private int _lastActive = -1;
        private bool _autoTrayQueued;
        private int _doneCount;
        private int _clearedVisual;
        private int _combo;
        private float _lastClearTime = -100f;

        private RectTransform _canvasRect;
        private CanvasScaler _scaler;
        private RectTransform _background;
        private RectTransform _root;
        private RectTransform _rootTop;
        private RectTransform _tower;
        private RectTransform _boardRect;
        private RectTransform _trayLayer;
        private RectTransform _fxLayer;
        private RectTransform _edgeLayer;
        private RectTransform _hand;
        private RectTransform _bottomBar;
        private RectTransform _ctaButton;
        private RectTransform _title;
        private RectTransform _comboBadge;
        private Image _flashEdges;
        private Image _blueEdges;
        private CanvasGroup _messageGroup;
        private TextMeshProUGUI _message;

        private List<LetterTile> _boardTiles = new List<LetterTile>();
        private List<LetterTile> _trayTiles = new List<LetterTile>();
        private int _traySize;
        private Image[] _traySlots;
        private Image[] _trayWarnings;

        private const int SfxVoices = 8;
        private AudioSource[] _sfxSources;
        private int _nextSfx;
        private AudioSource _music;

        private Phase _phase = Phase.Intro;
        private bool _lost;
        private int _flying;
        private RectTransform _handTarget;
        private Coroutine _handLoop;
        private int _flashVersion;
        private int _blueVersion;
        private int _comboVersion;
        private bool _storeOpened;

        // ================================================================ lifecycle
        private void Start()
        {
            Application.targetFrameRate = 60;
            _traySize = Mathf.Clamp(traySlots, MinTray, MaxTray);
            PrepareWords();
            SetupAudio();

            EnsureEventSystem();
            BuildCanvas();
            BuildTitle();
            BuildTower();
            BuildTray();
            BuildBoard();
            BuildTopLayers();
            BuildBottomBar();
            UpdateLayout();

            StartCoroutine(Flow());
        }

        private void Update()
        {
            UpdateLayout();

            float now = Time.time;
            if (_trayWarnings != null)
            {
                bool warn = _phase != Phase.End && _trayTiles.Count >= Mathf.Max(1, _traySize - 2);
                float a = 0.55f + Mathf.Sin(now * 8f) * 0.45f;
                for (int i = 0; i < _trayWarnings.Length; i++)
                {
                    if (_trayWarnings[i].enabled != warn) _trayWarnings[i].enabled = warn;
                    if (warn) _trayWarnings[i].color = new Color(1f, 1f, 1f, a);
                }
            }

            if (_ctaButton != null)
            {
                float s = 1f + Mathf.Sin(now * 5f) * 0.05f;
                _ctaButton.localScale = new Vector3(s, s, 1f);
            }
        }

        // ================================================================ words / board config
        /// <summary>Chuẩn hoá từ (in hoa, A–Z), bỏ từ không hợp lệ, xếp ngắn -> dài (giữ thứ tự khi bằng nhau).</summary>
        private void PrepareWords()
        {
            List<string> list = new List<string>();
            if (targetWords != null)
            {
                for (int i = 0; i < targetWords.Length && list.Count < MaxWords; i++)
                {
                    string clean = CleanWord(targetWords[i]);
                    if (clean.Length < MinWordLength || clean.Length > MaxWordLength) continue;
                    if (list.Contains(clean)) continue;
                    list.Add(clean);
                }
            }
            if (list.Count == 0)
            {
                Debug.LogWarning("[Playable] Danh sách từ trống/không hợp lệ, dùng mặc định.");
                list.AddRange(DefaultWords);
            }
            // Sắp xếp chèn ổn định theo độ dài.
            for (int a = 1; a < list.Count; a++)
            {
                string key = list[a];
                int b = a - 1;
                while (b >= 0 && list[b].Length > key.Length)
                {
                    list[b + 1] = list[b];
                    b--;
                }
                list[b + 1] = key;
            }

            _words = list.ToArray();
            int n = _words.Length;
            _done = new bool[n];
            _landed = new int[n];
            _progress = new int[n];
            _comboOf = new int[n];
            _slotChar = new char[n][];
            _slotFlyer = new Flyer[n][];
            for (int w = 0; w < n; w++)
            {
                _slotChar[w] = new char[_words[w].Length];
                _slotFlyer[w] = new Flyer[_words[w].Length];
            }
        }

        private static string CleanWord(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string upper = raw.ToUpper();
            string clean = "";
            for (int i = 0; i < upper.Length; i++)
            {
                char ch = upper[i];
                if (ch >= 'A' && ch <= 'Z') clean += ch;
            }
            return clean;
        }

        /// <summary>
        /// 12 ô của bảng: lấy từ Playground nếu đủ chữ cho mọi từ, không thì tự sinh (mỗi chữ cần một ô, ô có số lần dùng).
        /// </summary>
        private void BoardConfig(out char[] letters, out int[] uses)
        {
            int total = BoardCols * BoardRows;
            int[] need = new int[26];
            for (int w = 0; w < _words.Length; w++)
            {
                for (int i = 0; i < _words[w].Length; i++) need[_words[w][i] - 'A']++;
            }

            string cleanLetters = CleanWord(boardLetters);
            letters = new char[total];
            uses = new int[total];
            if (cleanLetters.Length == total && boardUses != null && boardUses.Length >= total)
            {
                int[] have = new int[26];
                bool ok = true;
                for (int k = 0; k < total && ok; k++)
                {
                    int u = boardUses[k] - '0';
                    if (u < 1 || u > 9) ok = false;
                    letters[k] = cleanLetters[k];
                    uses[k] = u;
                    if (ok) have[letters[k] - 'A'] += u;
                }
                for (int c = 0; c < 26 && ok; c++)
                {
                    if (have[c] < need[c]) ok = false;
                }
                if (ok) return;
                Debug.LogWarning("[Playable] Board letters/uses không đủ cho các từ, tự sinh bảng.");
            }

            // Tự sinh: các chữ cần, nhiều lần dùng nhất trước; dư ô thì tách ô có nhiều lần dùng.
            List<char> ls = new List<char>();
            List<int> us = new List<int>();
            for (int c = 0; c < 26; c++)
            {
                if (need[c] > 0)
                {
                    ls.Add((char)('A' + c));
                    us.Add(need[c]);
                }
            }
            while (ls.Count < total)
            {
                int best = -1;
                for (int k = 0; k < us.Count; k++)
                {
                    if (us[k] > 1 && (best < 0 || us[k] > us[best])) best = k;
                }
                if (best < 0) break;
                us[best]--;
                ls.Add(ls[best]);
                us.Add(1);
            }
            for (int k = 0; k < total; k++)
            {
                letters[k] = k < ls.Count ? ls[k] : ' ';
                uses[k] = k < us.Count ? us[k] : 0;
            }
        }

        // ================================================================ word logic
        private static bool StartsWith(string word, string prefix)
        {
            if (prefix.Length > word.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
            {
                if (word[i] != prefix[i]) return false;
            }
            return true;
        }

        /// <summary>Từ w chưa xong và chữ kế tiếp của nó là ch.</summary>
        private bool Continues(int w, char ch)
        {
            return w >= 0 && !_done[w] && _progress[w] < _words[w].Length && _words[w][_progress[w]] == ch;
        }

        /// <summary>Có từ đang ghép dở (đã có ít nhất 1 chữ) cần chữ ch tiếp theo.</summary>
        private bool InProgressWants(char ch)
        {
            for (int w = 0; w < _words.Length; w++)
            {
                if (_progress[w] > 0 && Continues(w, ch)) return true;
            }
            return false;
        }

        private string Prefix(int w)
        {
            string s = "";
            for (int i = 0; i < _progress[w]; i++) s += _slotChar[w][i];
            return s;
        }

        /// <summary>
        /// Đặt chữ vào tầng, không cần theo thứ tự trên xuống; nhiều từ có thể ghép dở cùng lúc.
        /// Ưu tiên: nối tiếp từ vừa ghép -> nối tiếp từ ghép dở khác -> chuyển tiền tố sang từ khác cùng tiền tố
        /// (vd. M đang ở MELON, chạm A -> M bay sang MANGO) -> bắt đầu từ mới (tầng trên trước).
        /// <paramref name="allowNew"/> = false: chỉ nối tiếp từ ghép dở (dùng cho ô khay tự bay lên).
        /// </summary>
        private bool TryPlace(char ch, bool allowNew, out int word, out int index)
        {
            word = -1;
            index = -1;
            if (Continues(_lastActive, ch) && _progress[_lastActive] > 0) word = _lastActive;
            for (int w = 0; w < _words.Length && word < 0; w++)
            {
                if (_progress[w] > 0 && Continues(w, ch)) word = w;
            }
            if (word < 0 && allowNew)
            {
                for (int pass = 0; pass < 2 && word < 0; pass++)
                {
                    for (int a = 0; a < _words.Length && word < 0; a++)
                    {
                        // Lượt 0: từ vừa ghép; lượt 1: các từ ghép dở khác.
                        if ((pass == 0) != (a == _lastActive)) continue;
                        if (_done[a] || _progress[a] == 0) continue;
                        string p = Prefix(a) + ch;
                        for (int b = 0; b < _words.Length && word < 0; b++)
                        {
                            if (b == a || _done[b] || _progress[b] > 0 || !StartsWith(_words[b], p)) continue;
                            int k = _progress[a];
                            MoveProgress(a, b, k);
                            _progress[b] = k;
                            _progress[a] = 0;
                            word = b;
                        }
                    }
                }
                for (int w = 0; w < _words.Length && word < 0; w++)
                {
                    if (_progress[w] == 0 && Continues(w, ch)) word = w;
                }
            }
            if (word < 0) return false;

            index = _progress[word];
            _progress[word]++;
            _slotChar[word][index] = ch;
            _lastActive = word;

            if (_progress[word] >= _words[word].Length)
            {
                _done[word] = true;
                _doneCount++;
                _lastActive = -1;
                float now = Time.time;
                _combo = now - _lastClearTime <= comboWindow ? _combo + 1 : 1;
                _lastClearTime = now;
                _comboOf[word] = _combo;

                if (_doneCount >= _words.Length) _phase = Phase.End;
                else if (_phase == Phase.Tutorial)
                {
                    _phase = Phase.Free;
                    HideMessage();
                }
            }
            return true;
        }

        /// <summary>Chuyển k chữ đầu đang ghép từ tầng a sang tầng b (cùng tiền tố).</summary>
        private void MoveProgress(int a, int b, int k)
        {
            for (int i = 0; i < k; i++)
            {
                char c = _slotChar[a][i];
                _slotChar[a][i] = '\0';
                _slotChar[b][i] = c;
                Flyer f = _slotFlyer[a][i];
                _slotFlyer[a][i] = null;
                if (f != null)
                {
                    f.Word = b;
                    f.Target = _tierTiles[b][i].rectTransform;
                    _slotFlyer[b][i] = f;
                }
                else
                {
                    _tierLabels[a][i].text = "";
                    _tierTiles[a][i].color = TierEmpty;
                    _landed[a]--;
                    RectTransform from = _tierTiles[a][i].rectTransform;
                    Flyer nf = CreateFlyer(c, ToFx(from), new Vector2(TierTileW, TierTileH));
                    nf.Word = b;
                    nf.Index = i;
                    nf.Target = _tierTiles[b][i].rectTransform;
                    _slotFlyer[b][i] = nf;
                    _flying++;
                    StartCoroutine(FlyRoutine(nf, 0.4f));
                }
            }
        }

        /// <summary>Ô gợi ý (chỉ dùng trong tutorial, từ đầu tiên): ô bảng còn lượt có chữ kế tiếp, không có thì ô trong khay.</summary>
        private LetterTile NextHintTile()
        {
            if (_phase != Phase.Tutorial || _done[0]) return null;
            char need = _words[0][_progress[0]];
            for (int k = 0; k < _boardTiles.Count; k++)
            {
                LetterTile t = _boardTiles[k];
                if (t != null && !t.Used && t.Letter == need) return t;
            }
            for (int k = 0; k < _trayTiles.Count; k++)
            {
                LetterTile t = _trayTiles[k];
                if (!t.Used && t.Letter == need) return t;
            }
            return null;
        }

        // ================================================================ flow
        private IEnumerator Flow()
        {
            yield return StartCoroutine(Intro());

            _phase = Phase.Tutorial;
            ShowMessage("Tap the letters of \"" + _words[0] + "\"");
            RefreshTutorialHand();

            while (_phase != Phase.End) yield return null;
            HideHand();
            HideMessage();

            if (_lost)
            {
                while (_flying > 0) yield return null;
                yield return new WaitForSeconds(0.5f);
            }
            else
            {
                while (_clearedVisual < _words.Length) yield return null;
                yield return new WaitForSeconds(0.35f);
                yield return StartCoroutine(Fireworks());
            }
            yield return StartCoroutine(EndCard());
        }

        private IEnumerator Intro()
        {
            _phase = Phase.Intro;
            _messageGroup.alpha = 0f;
            Play(sfxHeaderDrop, 0.8f, 1f);

            // Các ô tháp bật lên từ trên xuống, rồi bảng chữ, rồi khay.
            float delay = 0f;
            for (int w = 0; w < _words.Length; w++)
            {
                for (int i = 0; i < _tierTiles[w].Length; i++)
                {
                    StartCoroutine(PopIn(_tierTiles[w][i].rectTransform, delay + i * 0.03f));
                }
                delay += 0.09f;
            }
            for (int k = 0; k < _boardTiles.Count; k++)
            {
                if (_boardTiles[k] != null) StartCoroutine(PopIn(_boardTiles[k].Rect, 0.35f + k * 0.04f));
            }
            StartCoroutine(PopIn(_trayLayer, 0.6f));
            StartCoroutine(PopIn(_title, 0f));
            yield return new WaitForSeconds(1.15f);
        }

        private IEnumerator PopIn(Transform target, float delay)
        {
            target.localScale = Vector3.zero;
            float time = -delay;
            const float duration = 0.3f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float s = time <= 0f ? 0f : PATween.OutBack(Mathf.Clamp01(time / duration));
                if (target == null) yield break;
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }

        // ================================================================ input
        private void OnTileTapped(LetterTile tile)
        {
            if (_phase != Phase.Tutorial && _phase != Phase.Free) return;
            if (tile == null || tile.Used) return;

            if (_phase == Phase.Tutorial)
            {
                // Tutorial: chỉ nhận đúng chữ bàn tay đang chỉ.
                LetterTile hint = NextHintTile();
                if (hint == null || hint.Letter != tile.Letter)
                {
                    tile.Nudge();
                    Play(sfxWrong, 0.35f, 1.3f);
                    return;
                }
            }

            HideHand();
            PlaceTile(tile, true);
            RefreshTutorialHand();
        }

        /// <summary>Lấy chữ từ ô (bảng hoặc khay): đúng thì bay lên tầng, sai thì rơi vào khay.</summary>
        private void PlaceTile(LetterTile tile, bool allowNew)
        {
            Vector2 from = ToFx(tile.Rect);
            Vector2 size = tile.Rect.sizeDelta * FxScale(tile.Rect);
            Vector2 crossPos = from;
            char letter = tile.Letter;
            ConsumeTile(tile);

            int w;
            int i;
            if (TryPlace(letter, allowNew, out w, out i))
            {
                Play(sfxTap, 1f, 1f + 0.07f * i);
                Flyer f = CreateFlyer(letter, from, size);
                f.Word = w;
                f.Index = i;
                f.Target = _tierTiles[w][i].rectTransform;
                _slotFlyer[w][i] = f;
                _flying++;
                StartCoroutine(FlyRoutine(f, 0.55f));
                QueueAutoTray();
            }
            else
            {
                OnWrong(letter, from, size, crossPos);
            }
        }

        /// <summary>Hẹn kiểm tra khay: ô khay nào là chữ kế tiếp của một từ đang ghép dở thì tự bay lên tầng.</summary>
        private void QueueAutoTray()
        {
            if (_autoTrayQueued) return;
            _autoTrayQueued = true;
            StartCoroutine(AutoTrayRoutine());
        }

        private IEnumerator AutoTrayRoutine()
        {
            yield return new WaitForSeconds(0.25f);
            _autoTrayQueued = false;
            if (_phase != Phase.Tutorial && _phase != Phase.Free) yield break;
            for (int k = 0; k < _trayTiles.Count; k++)
            {
                LetterTile t = _trayTiles[k];
                if (t.Used || !InProgressWants(t.Letter)) continue;
                // PlaceTile thành công sẽ hẹn lượt kiểm tra tiếp (chuỗi nhiều chữ khay liên tiếp).
                PlaceTile(t, false);
                yield break;
            }
        }

        /// <summary>Trừ một lượt của ô bảng (hết lượt thì ô biến mất), hoặc lấy ô ra khỏi khay.</summary>
        private void ConsumeTile(LetterTile tile)
        {
            if (tile.InTray)
            {
                tile.Used = true;
                _trayTiles.Remove(tile);
                Destroy(tile.gameObject);
                LayoutTray();
                return;
            }

            tile.Uses--;
            if (tile.Uses <= 0)
            {
                tile.Used = true;
                tile.StopMove();
                StartCoroutine(VanishTile(tile));
            }
            else
            {
                if (tile.CountLabel != null) tile.CountLabel.text = tile.Uses.ToString();
                StartCoroutine(PATween.Punch(tile.Rect, 0.12f, 0.18f));
            }
        }

        private IEnumerator VanishTile(LetterTile tile)
        {
            RectTransform rt = tile.Rect;
            tile.Background.raycastTarget = false;
            float time = 0f;
            const float duration = 0.2f;
            while (time < duration && rt != null)
            {
                time += Time.deltaTime;
                float s = 1f - PATween.InCubic(Mathf.Clamp01(time / duration));
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) rt.gameObject.SetActive(false);
        }

        private void OnWrong(char letter, Vector2 from, Vector2 size, Vector2 crossPos)
        {
            Play(sfxWrong, 1f, 1f);
            StartCoroutine(FlashRed(++_flashVersion));
            StartCoroutine(CrossRoutine(crossPos));

            // Ô khay tạo ngay (ẩn, chưa chạm được) để giữ chỗ; chữ bay tới rồi mới hiện.
            LetterTile trayTile = CreateTrayTile(letter);
            trayTile.Used = true;
            trayTile.Background.enabled = false;
            trayTile.Label.enabled = false;
            _trayTiles.Add(trayTile);
            LayoutTray();

            Flyer f = CreateFlyer(letter, from, size);
            f.Background.color = LetterTile.WrongColor;
            f.Target = trayTile.Rect;
            f.TrayTile = trayTile;
            f.Word = -1;
            _flying++;
            StartCoroutine(FlyRoutine(f, 0.5f));

            if (_trayTiles.Count >= _traySize)
            {
                _lost = true;
                _phase = Phase.End;
            }
        }

        private void RefreshTutorialHand()
        {
            if (_phase != Phase.Tutorial) return;
            LetterTile next = NextHintTile();
            if (next != null) ShowHand(next.Rect);
        }

        // ================================================================ flying letters
        private Vector2 ToFx(RectTransform rt)
        {
            return _fxLayer.InverseTransformPoint(rt.position);
        }

        private float FxScale(RectTransform rt)
        {
            float fx = _fxLayer.lossyScale.x;
            return fx > 0f ? rt.lossyScale.x / fx : 1f;
        }

        private Flyer CreateFlyer(char letter, Vector2 pos, Vector2 size)
        {
            Image bg = NewImage("Flyer_" + letter, _fxLayer, tileSprite, size, pos);
            NewText("Letter", bg.transform, letter.ToString(), size.y * 0.6f, LetterTile.LetterColor, size, new Vector2(0f, size.y * 0.04f));
            Flyer f = new Flyer();
            f.Rect = bg.rectTransform;
            f.Background = bg;
            f.Letter = letter;
            return f;
        }

        private IEnumerator FlyRoutine(Flyer f, float duration)
        {
            Vector2 p0 = f.Rect.anchoredPosition;
            float startW = f.Rect.sizeDelta.x;
            Color startColor = f.Background.color;
            SpawnSparkle(_fxLayer, p0, 120f, 0.4f, SparkleColor);

            float time = 0f;
            Vector2 prev = p0;
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = PATween.InOutSine(Mathf.Clamp01(time / duration));
                float u = 1f - t;
                Vector2 p2 = f.Target != null ? ToFx(f.Target) : prev;
                Vector2 p1 = (p0 + p2) * 0.5f + new Vector2(p0.x < p2.x ? -140f : 140f, 90f);
                Vector2 pos = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                f.Rect.anchoredPosition = pos;

                float endW = f.Target != null ? f.Target.sizeDelta.x * FxScale(f.Target) : startW;
                float s = Mathf.Lerp(1f, endW / startW, t);
                f.Rect.localScale = new Vector3(s, s, 1f);
                if (f.TrayTile != null) f.Background.color = Color.Lerp(startColor, LetterTile.NormalColor, t);

                // Vệt sáng liền mạch dọc đường bay + lấp lánh.
                SpawnTrail(_fxLayer, prev, pos, Mathf.Lerp(48f, 28f, t), 0.35f, TrailColor);
                if (Random.value < 0.45f) SpawnSparkle(_fxLayer, pos + Random.insideUnitCircle * 20f, Random.Range(50f, 80f), 0.4f, SparkleColor);
                prev = pos;
                yield return null;
            }

            Destroy(f.Rect.gameObject);
            _flying--;

            if (f.TrayTile != null)
            {
                LetterTile tile = f.TrayTile;
                if (tile != null)
                {
                    tile.Background.enabled = true;
                    tile.Label.enabled = true;
                    tile.Used = _phase == Phase.End;
                    Play(sfxWoodLand, 0.8f, 1f);
                    StartCoroutine(PATween.Punch(tile.Rect, 0.2f, 0.2f));
                    QueueAutoTray();
                }
                yield break;
            }

            int w = f.Word;
            int i = f.Index;
            if (w < 0 || _slotFlyer[w][i] != f) yield break;
            _slotFlyer[w][i] = null;
            TextMeshProUGUI label = _tierLabels[w][i];
            label.text = f.Letter.ToString();
            label.color = LetterTile.LetterColor;
            _tierTiles[w][i].color = Color.white;
            Play(sfxSlotFill, 0.7f, 1f + 0.08f * i);
            Vector2 at = ToFx(_tierTiles[w][i].rectTransform);
            SpawnSparkle(_fxLayer, at, 110f, 0.4f, SparkleColor);
            StartCoroutine(PATween.Punch(_tierTiles[w][i].rectTransform, 0.3f, 0.22f));

            _landed[w]++;
            if (_done[w] && _landed[w] >= _words[w].Length) StartCoroutine(TierClear(w));
        }

        // ================================================================ tier clear / combo / edge sparkles
        private IEnumerator TierClear(int w)
        {
            Play(sfxWord);
            int combo = _comboOf[w];
            if (combo >= 2) ShowCombo(combo, _tierY[w]);
            StartCoroutine(BlueEdgeSparkles(++_blueVersion));

            for (int i = 0; i < _tierTiles[w].Length; i++)
            {
                Image tile = _tierTiles[w][i];
                tile.color = TierRed;
                _tierLabels[w][i].color = Color.white;
                StartCoroutine(PATween.Punch(tile.rectTransform, 0.3f, 0.28f));
                Vector2 p = ToFx(tile.rectTransform);
                for (int k = 0; k < 2; k++) SpawnSparkle(_fxLayer, p + Random.insideUnitCircle * 40f, Random.Range(60f, 100f), Random.Range(0.4f, 0.7f), SparkleColor);
                yield return new WaitForSeconds(0.06f);
            }
            _clearedVisual++;
        }

        private void ShowCombo(int combo, float tierY)
        {
            if (_comboBadge != null) Destroy(_comboBadge.gameObject);
            RectTransform badge = NewRounded("Combo", _root, new Vector2(200f, 70f), new Vector2(410f, tierY), new Color32(150, 30, 210, 255));
            NewText("Text", badge, combo + " Combo", 42f, Color.white, new Vector2(190f, 64f), new Vector2(0f, 2f)).fontStyle = FontStyles.Italic;
            _comboBadge = badge;
            Play(sfxStreak, 0.6f, 1f + 0.1f * Mathf.Min(combo, 6));
            StartCoroutine(ComboRoutine(badge, ++_comboVersion));
        }

        private IEnumerator ComboRoutine(RectTransform badge, int version)
        {
            CanvasGroup group = badge.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            float time = 0f;
            const float total = 1.6f;
            while (time < total && badge != null)
            {
                time += Time.deltaTime;
                float s = time < 0.25f ? PATween.OutBack(time / 0.25f) : 1f;
                badge.localScale = new Vector3(s, s, 1f);
                group.alpha = time < 1.3f ? 1f : 1f - (time - 1.3f) / 0.3f;
                yield return null;
            }
            if (badge != null && version == _comboVersion)
            {
                Destroy(badge.gameObject);
                _comboBadge = null;
            }
        }

        /// <summary>Viền xanh sáng lên, các sao xanh chạy dọc hai mép màn hình từ dưới lên.</summary>
        private IEnumerator BlueEdgeSparkles(int version)
        {
            Vector2 size = _canvasRect.rect.size;
            for (int k = 0; k < 6; k++)
            {
                bool left = (k % 2) == 0;
                StartCoroutine(EdgeRunner(size, left, k * 0.12f));
            }
            float time = 0f;
            const float duration = 1.2f;
            while (time < duration)
            {
                if (version != _blueVersion) yield break;
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                float a = t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f;
                _blueEdges.color = new Color(0.3f, 0.65f, 1f, a * 0.9f);
                yield return null;
            }
            _blueEdges.color = new Color(0.3f, 0.65f, 1f, 0f);
        }

        private IEnumerator EdgeRunner(Vector2 size, bool left, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float x = (left ? -1f : 1f) * (size.x * 0.5f - 24f);
            float y0 = -size.y * 0.5f;
            float y1 = size.y * 0.5f;
            float time = 0f;
            const float duration = 0.9f;
            Vector2 prev = new Vector2(x, y0);
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = PATween.OutCubic(Mathf.Clamp01(time / duration));
                Vector2 pos = new Vector2(x + Mathf.Sin(t * 18f) * 10f, Mathf.Lerp(y0, y1, t));
                SpawnTrail(_edgeLayer, prev, pos, 22f, 0.35f, BlueTrail);
                if (Random.value < 0.6f) SpawnSparkle(_edgeLayer, pos + Random.insideUnitCircle * 18f, Random.Range(40f, 80f), 0.5f, BlueSparkle);
                prev = pos;
                yield return null;
            }
        }

        // ================================================================ wrong fx
        private IEnumerator FlashRed(int version)
        {
            const float duration = 0.5f;
            float time = 0f;
            while (time < duration)
            {
                if (version != _flashVersion) yield break;
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                float k = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (1f - t * 0.5f);
                _flashEdges.color = new Color(1f, 0.08f, 0.05f, k);
                yield return null;
            }
            if (version == _flashVersion) _flashEdges.color = new Color(1f, 0.08f, 0.05f, 0f);
        }

        private IEnumerator CrossRoutine(Vector2 pos)
        {
            // cross.png gốc màu trắng: bản trắng to hơn làm viền, bản đỏ đè lên.
            RectTransform rt = NewRect("WrongX", _fxLayer);
            rt.anchoredPosition = pos;
            CanvasGroup group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            NewImage("Rim", rt, crossSprite, new Vector2(172f, 172f), Vector2.zero);
            Image red = NewImage("Red", rt, crossSprite, new Vector2(140f, 140f), Vector2.zero);
            red.color = new Color32(226, 30, 36, 255);
            float time = 0f;
            const float total = 0.85f;
            while (time < total)
            {
                time += Time.deltaTime;
                float s = time < 0.2f ? PATween.OutBack(time / 0.2f) : 1f;
                rt.localScale = new Vector3(s, s, 1f);
                float a = time < 0.6f ? 1f : 1f - (time - 0.6f) / 0.25f;
                group.alpha = Mathf.Clamp01(a);
                yield return null;
            }
            Destroy(rt.gameObject);
        }

        // ================================================================ fx primitives
        private void SpawnTrail(RectTransform parent, Vector2 from, Vector2 to, float width, float life, Color color)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.5f) return;
            RectTransform rt = NewRect("Trail", parent);
            rt.SetAsFirstSibling();
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = from;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            rt.sizeDelta = new Vector2(len + width * 0.5f, width);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            StartCoroutine(TrailRoutine(img, width, life, color));
        }

        private IEnumerator TrailRoutine(Image img, float width, float life, Color color)
        {
            RectTransform rt = img.rectTransform;
            float time = 0f;
            while (time < life)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / life);
                Color c = color;
                c.a *= 1f - t;
                img.color = c;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, width * (1f - t * 0.8f));
                yield return null;
            }
            Destroy(img.gameObject);
        }

        private void SpawnSparkle(RectTransform parent, Vector2 pos, float size, float life, Color color)
        {
            Image img = NewImage("Sparkle", parent, sparkleSprite, new Vector2(size, size), pos);
            img.color = color;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            StartCoroutine(SparkleRoutine(img, life, Vector2.zero, 0f));
        }

        /// <summary>Lấp lánh mờ dần + co lại; có thể bay theo vận tốc và trọng lực (pháo hoa).</summary>
        private IEnumerator SparkleRoutine(Image img, float life, Vector2 velocity, float gravity)
        {
            Color baseColor = img.color;
            RectTransform rt = img.rectTransform;
            float time = 0f;
            while (time < life)
            {
                float dt = Time.deltaTime;
                time += dt;
                float t = Mathf.Clamp01(time / life);
                if (velocity != Vector2.zero || gravity != 0f)
                {
                    velocity *= 1f - Mathf.Clamp01(2.2f * dt);
                    velocity.y -= gravity * dt;
                    rt.anchoredPosition += velocity * dt;
                }
                Color c = baseColor;
                c.a = baseColor.a * (1f - t * t);
                img.color = c;
                float s = Mathf.Lerp(1f, 0.3f, t);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            Destroy(img.gameObject);
        }

        // ================================================================ hand
        private void ShowHand(RectTransform target)
        {
            _handTarget = target;
            _hand.gameObject.SetActive(true);
            if (_handLoop == null) _handLoop = StartCoroutine(HandLoop());
        }

        private void HideHand()
        {
            _handTarget = null;
            if (_handLoop != null)
            {
                StopCoroutine(_handLoop);
                _handLoop = null;
            }
            _hand.gameObject.SetActive(false);
        }

        private IEnumerator HandLoop()
        {
            Vector2 away = new Vector2(70f, -80f);
            while (_handTarget != null)
            {
                float time = 0f;
                const float cycle = 1.1f;
                while (time < cycle && _handTarget != null)
                {
                    time += Time.deltaTime;
                    Vector2 targetPos = (Vector2)_rootTop.InverseTransformPoint(_handTarget.position) + new Vector2(10f, -26f);
                    Vector2 offset;
                    float scale;
                    if (time < 0.35f)
                    {
                        offset = Vector2.Lerp(away, Vector2.zero, PATween.OutCubic(time / 0.35f));
                        scale = 1f;
                    }
                    else if (time < 0.6f)
                    {
                        offset = Vector2.zero;
                        scale = 1f - Mathf.Sin((time - 0.35f) / 0.25f * Mathf.PI) * 0.15f;
                    }
                    else
                    {
                        offset = Vector2.zero;
                        scale = 1f;
                    }
                    _hand.anchoredPosition = targetPos + offset;
                    _hand.localScale = new Vector3(scale, scale, 1f);
                    yield return null;
                }
            }
            _handLoop = null;
            _hand.gameObject.SetActive(false);
        }

        // ================================================================ clear + end card
        private IEnumerator Fireworks()
        {
            Play(sfxWin);
            Color[] colors =
            {
                new Color(1f, 0.85f, 0.3f, 1f), new Color(1f, 0.45f, 0.6f, 1f), new Color(0.45f, 0.85f, 1f, 1f),
                new Color(0.55f, 1f, 0.5f, 1f), new Color(0.85f, 0.55f, 1f, 1f),
            };
            Vector2 size = _canvasRect.rect.size;
            for (int b = 0; b < 8; b++)
            {
                Vector2 center = new Vector2(Random.Range(-size.x * 0.35f, size.x * 0.35f), Random.Range(-100f, size.y * 0.38f));
                Color color = colors[b % colors.Length];
                const int count = 18;
                for (int k = 0; k < count; k++)
                {
                    float ang = (k + Random.value * 0.4f) / count * Mathf.PI * 2f;
                    Vector2 vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(650f, 900f);
                    Image img = NewImage("Firework", _edgeLayer, sparkleSprite, new Vector2(70f, 70f), center);
                    img.color = color;
                    StartCoroutine(SparkleRoutine(img, Random.Range(0.8f, 1.1f), vel, 380f));
                }
                SpawnSparkle(_edgeLayer, center, 220f, 0.35f, Color.white);
                if (b % 2 == 0) Play(sfxStreak, 0.5f, Random.Range(0.9f, 1.3f));
                // Sao lấp lánh rải quanh tháp.
                for (int k = 0; k < 4; k++) SpawnSparkle(_edgeLayer, new Vector2(Random.Range(-size.x * 0.45f, size.x * 0.45f), Random.Range(-size.y * 0.3f, size.y * 0.45f)), Random.Range(60f, 110f), 0.8f, SparkleColor);
                yield return new WaitForSeconds(0.22f);
            }
            yield return new WaitForSeconds(0.8f);
        }

        private IEnumerator EndCard()
        {
            StartCoroutine(FadeMusic(musicVolume * 0.5f, 0.8f));
            StoreBridge.GameEnded();

            RectTransform end = NewRect("EndCard", _canvasRect);
            Stretch(end);
            Image dim = end.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0f);
            dim.raycastTarget = true;
            // Chạm đâu cũng mở store.
            Button anywhere = end.gameObject.AddComponent<Button>();
            anywhere.transition = Selectable.Transition.None;
            anywhere.onClick.AddListener(OpenStore);

            // Tối màn hình.
            float time = 0f;
            const float darken = 0.5f;
            while (time < darken)
            {
                time += Time.deltaTime;
                dim.color = new Color(0.02f, 0f, 0.06f, 0.8f * Mathf.Clamp01(time / darken));
                yield return null;
            }
            _bottomBar.gameObject.SetActive(false);
            _ctaButton = null;

            RectTransform content = NewRect("Content", end);
            content.sizeDelta = new Vector2(RefWidth, RefHeight);

            const float logoW = 820f;
            float logoH = logoW * 719f / 1050f;
            Image logo = NewImage("Logo", content, logoSprite, new Vector2(logoW, logoH), new Vector2(0f, 300f));

            Vector2 buttonSize = new Vector2(520f, 520f * 237f / 537f);
            Image button = NewImage("PlayNow", content, buttonSprite, buttonSize, new Vector2(0f, -360f));
            NewOutlinedText(button.transform, "Play Now", 80f, Color.white, new Color32(206, 84, 8, 255), new Vector2(500f, 160f), new Vector2(0f, 8f), 4.5f);
            button.raycastTarget = true;
            Button btn = button.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OpenStore);

            logo.rectTransform.localScale = Vector3.zero;
            button.rectTransform.localScale = Vector3.zero;
            Play(sfxButton, 0.6f, 1.1f);
            _edgeLayer.SetAsLastSibling();
            yield return StartCoroutine(PATween.Scale(logo.rectTransform, Vector3.zero, Vector3.one, 0.45f, PATween.OutBack));
            yield return StartCoroutine(PATween.Scale(button.rectTransform, Vector3.zero, Vector3.one, 0.3f, PATween.OutBack));

            Vector2 size = _canvasRect.rect.size;
            time = 0f;
            float nextSparkle = 0f;
            while (true)
            {
                time += Time.deltaTime;
                float s = 1f + Mathf.Sin(time * 5f) * 0.06f;
                button.rectTransform.localScale = new Vector3(s, s, 1f);
                if (time >= nextSparkle)
                {
                    nextSparkle = time + 0.25f;
                    SpawnSparkle(_edgeLayer, new Vector2(Random.Range(-size.x * 0.45f, size.x * 0.45f), Random.Range(-size.y * 0.45f, size.y * 0.45f)), Random.Range(50f, 100f), 0.9f, SparkleColor);
                }
                yield return null;
            }
        }

        private void OpenStore()
        {
            if (!_storeOpened) Play(sfxButton, 0.9f, 1f);
            _storeOpened = true;
            StoreBridge.InstallFullGame();
        }

        // ================================================================ build UI
        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private void BuildCanvas()
        {
            GameObject go = new GameObject("PlayableCanvas");
            go.layer = 5;
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            go.AddComponent<GraphicRaycaster>();
            _canvasRect = (RectTransform)go.transform;

            Image bg = NewImage("Background", _canvasRect, backgroundSprite, new Vector2(RefWidth, RefHeight), Vector2.zero);
            _background = bg.rectTransform;
            // Phủ tím nhẹ cho chữ trắng/tháp nổi trên nền.
            RectTransform tint = NewRect("BgTint", _canvasRect);
            Stretch(tint);
            Image tintImg = tint.gameObject.AddComponent<Image>();
            tintImg.color = new Color(0.18f, 0.08f, 0.35f, 0.35f);
            tintImg.raycastTarget = false;

            _root = NewRect("Root", _canvasRect);
            _root.sizeDelta = new Vector2(RefWidth, RefHeight);
        }

        private void BuildTitle()
        {
            _title = NewRect("Title", _root);
            _title.anchoredPosition = new Vector2(0f, TitleY);
            string title = string.IsNullOrEmpty(towerTitle) ? "WORDS" : towerTitle.ToUpper();
            NewOutlinedText(_title, title, 76f, Color.white, Purple, new Vector2(900f, 110f), Vector2.zero, 5f);
        }

        /// <summary>Tháp: mỗi từ một tầng, ô trống căn giữa; tầng trên ngắn, tầng dưới dài.</summary>
        private void BuildTower()
        {
            _tower = NewRect("Tower", _root);
            int n = _words.Length;
            _tierTiles = new Image[n][];
            _tierLabels = new TextMeshProUGUI[n][];
            _tierY = new float[n];
            for (int w = 0; w < n; w++)
            {
                int len = _words[w].Length;
                float y = TowerTopY - w * TierStepY;
                _tierY[w] = y;
                _tierTiles[w] = new Image[len];
                _tierLabels[w] = new TextMeshProUGUI[len];
                for (int i = 0; i < len; i++)
                {
                    float x = (i - (len - 1) * 0.5f) * TierStepX;
                    Image tile = NewImage("Tier" + w + "_" + i, _tower, tileSprite, new Vector2(TierTileW, TierTileH), new Vector2(x, y));
                    tile.color = TierEmpty;
                    _tierTiles[w][i] = tile;
                    _tierLabels[w][i] = NewText("Letter", tile.transform, "", TierFont, LetterTile.LetterColor, new Vector2(TierTileW, TierTileH), new Vector2(0f, 5f));
                }
            }
        }

        private void BuildTray()
        {
            _trayLayer = NewRect("Tray", _root);
            _trayLayer.anchoredPosition = new Vector2(0f, TrayY);
            _traySlots = new Image[_traySize];
            _trayWarnings = new Image[_traySize];
            for (int i = 0; i < _traySize; i++)
            {
                float x = TraySlotX(i);
                Image warn = NewImage("Warn" + i, _trayLayer, trayWarningSprite, new Vector2(TraySlot * 1.25f, TraySlot * 1.25f), new Vector2(x, 0f));
                warn.enabled = false;
                _trayWarnings[i] = warn;
                Image slot = NewImage("Slot" + i, _trayLayer, slotSprite, new Vector2(TraySlot, TraySlot), new Vector2(x, 0f));
                slot.color = new Color(1f, 0.95f, 0.85f, 0.9f);
                _traySlots[i] = slot;
            }
        }

        private float TraySlotX(int i)
        {
            return (i - (_traySize - 1) * 0.5f) * (TraySlot + TrayGap);
        }

        private LetterTile CreateTrayTile(char letter)
        {
            int slot = Mathf.Min(_trayTiles.Count, _traySize - 1);
            Image bg = NewImage("TrayTile_" + letter, _trayLayer, tileSprite, new Vector2(TrayTileW, TrayTileH), new Vector2(TraySlotX(slot), 0f));
            bg.raycastTarget = true;
            TextMeshProUGUI label = NewText("Letter", bg.transform, letter.ToString(), 60f, LetterTile.LetterColor, new Vector2(TrayTileW, TrayTileH), new Vector2(0f, 4f));
            LetterTile tile = bg.gameObject.AddComponent<LetterTile>();
            tile.Letter = letter;
            tile.Rect = bg.rectTransform;
            tile.Background = bg;
            tile.Label = label;
            tile.InTray = true;
            tile.Uses = 1;
            tile.Tapped = OnTileTapped;
            return tile;
        }

        /// <summary>Dồn các ô khay sang trái sau khi lấy một ô ra.</summary>
        private void LayoutTray()
        {
            for (int k = 0; k < _trayTiles.Count; k++)
            {
                RectTransform rt = _trayTiles[k].Rect;
                Vector2 to = new Vector2(TraySlotX(Mathf.Min(k, _traySize - 1)), 0f);
                if ((rt.anchoredPosition - to).sqrMagnitude > 1f) StartCoroutine(SlideTo(rt, to, 0.18f));
            }
        }

        private IEnumerator SlideTo(RectTransform rt, Vector2 to, float duration)
        {
            Vector2 from = rt.anchoredPosition;
            float time = 0f;
            while (time < duration && rt != null)
            {
                time += Time.deltaTime;
                rt.anchoredPosition = Vector2.Lerp(from, to, PATween.OutCubic(Mathf.Clamp01(time / duration)));
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = to;
        }

        /// <summary>Bảng chữ 3x4 trên nền tối; chữ dùng nhiều lần có số lần còn lại ở góc dưới phải.</summary>
        private void BuildBoard()
        {
            char[] letters;
            int[] uses;
            BoardConfig(out letters, out uses);

            float midY = BoardTopRowY - (BoardRows - 1) * BoardStepY * 0.5f;
            _boardRect = NewRect("Board", _root);
            _boardRect.anchoredPosition = new Vector2(0f, midY);
            Image panel = NewImage("Panel", _boardRect, slotSprite, new Vector2(BoardCols * BoardStepX + 36f, BoardRows * BoardStepY + 36f), Vector2.zero);
            panel.color = new Color(0.12f, 0.05f, 0.25f, 0.55f);

            for (int r = 0; r < BoardRows; r++)
            {
                for (int c = 0; c < BoardCols; c++)
                {
                    int k = r * BoardCols + c;
                    if (uses[k] <= 0)
                    {
                        _boardTiles.Add(null);
                        continue;
                    }
                    Vector2 pos = new Vector2((c - (BoardCols - 1) * 0.5f) * BoardStepX, ((BoardRows - 1) * 0.5f - r) * BoardStepY);
                    Image bg = NewImage("Tile_" + letters[k], _boardRect, tileSprite, new Vector2(BoardTileW, BoardTileH), pos);
                    bg.raycastTarget = true;
                    TextMeshProUGUI label = NewText("Letter", bg.transform, letters[k].ToString(), BoardFont, LetterTile.LetterColor, new Vector2(BoardTileW, BoardTileH), new Vector2(0f, 8f));
                    LetterTile tile = bg.gameObject.AddComponent<LetterTile>();
                    tile.Letter = letters[k];
                    tile.Row = r;
                    tile.Col = c;
                    tile.Rect = bg.rectTransform;
                    tile.Background = bg;
                    tile.Label = label;
                    tile.Uses = uses[k];
                    tile.Tapped = OnTileTapped;
                    if (uses[k] > 1)
                    {
                        tile.CountLabel = NewText("Count", bg.transform, uses[k].ToString(), 44f, LetterTile.LetterColor, new Vector2(50f, 50f), new Vector2(BoardTileW * 0.5f - 30f, -BoardTileH * 0.5f + 38f));
                    }
                    tile.SetFree(true, true);
                    _boardTiles.Add(tile);
                }
            }
        }

        private void BuildTopLayers()
        {
            _rootTop = NewRect("RootTop", _canvasRect);
            _rootTop.sizeDelta = new Vector2(RefWidth, RefHeight);
            _fxLayer = NewRect("FxLayer", _rootTop);

            // Lớp hiệu ứng phủ toàn màn hình (sao chạy viền, pháo hoa): toạ độ theo kích thước canvas thật.
            _edgeLayer = NewRect("EdgeLayer", _canvasRect);
            Stretch(_edgeLayer);

            Image hand = NewImage("Hand", _rootTop, handSprite, new Vector2(150f, 150f * 173f / 181f), Vector2.zero);
            _hand = hand.rectTransform;
            _hand.pivot = new Vector2(0.1f, 0.92f);
            _hand.gameObject.SetActive(false);

            RectTransform pill = NewRounded("Banner", _rootTop, new Vector2(740f, 92f), new Vector2(0f, BannerY), new Color(1f, 0.98f, 0.94f, 1f));
            _messageGroup = pill.gameObject.AddComponent<CanvasGroup>();
            _messageGroup.blocksRaycasts = false;
            _message = NewText("Text", pill.transform, "", 46f, Purple, new Vector2(710f, 86f), new Vector2(0f, 2f));

            RectTransform edgesRect = NewRect("RedEdges", _canvasRect);
            Stretch(edgesRect);
            _flashEdges = edgesRect.gameObject.AddComponent<Image>();
            _flashEdges.sprite = flashEdgesSprite;
            _flashEdges.color = new Color(1f, 0.08f, 0.05f, 0f);
            _flashEdges.raycastTarget = false;

            RectTransform blueRect = NewRect("BlueEdges", _canvasRect);
            Stretch(blueRect);
            _blueEdges = blueRect.gameObject.AddComponent<Image>();
            _blueEdges.sprite = flashEdgesSprite;
            _blueEdges.color = new Color(0.3f, 0.65f, 1f, 0f);
            _blueEdges.raycastTarget = false;
        }

        /// <summary>Banner dưới cùng: logo + tên app + nút PLAY NOW. Bấm vào mở store.</summary>
        private void BuildBottomBar()
        {
            _bottomBar = NewRect("BottomBar", _canvasRect);
            _bottomBar.anchorMin = new Vector2(0f, 0f);
            _bottomBar.anchorMax = new Vector2(1f, 0f);
            _bottomBar.pivot = new Vector2(0.5f, 0f);
            _bottomBar.sizeDelta = new Vector2(0f, BottomBarHeight);
            _bottomBar.anchoredPosition = Vector2.zero;
            Image bg = _bottomBar.gameObject.AddComponent<Image>();
            bg.color = new Color(1f, 0.98f, 0.93f, 0.97f);
            bg.raycastTarget = true;
            Button barButton = _bottomBar.gameObject.AddComponent<Button>();
            barButton.transition = Selectable.Transition.None;
            barButton.onClick.AddListener(OpenStore);

            RectTransform line = NewRect("TopLine", _bottomBar);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(0f, 8f);
            line.anchoredPosition = Vector2.zero;
            Image lineImg = line.gameObject.AddComponent<Image>();
            lineImg.color = new Color32(150, 20, 200, 255);
            lineImg.raycastTarget = false;

            const float logoH = 160f;
            float logoW = logoH * 1050f / 719f;
            Image logo = NewImage("Logo", _bottomBar, logoSprite, new Vector2(logoW, logoH), new Vector2(24f + logoW * 0.5f, -4f));
            AnchorLeft(logo.rectTransform);

            TextMeshProUGUI name = NewText("AppName", _bottomBar, "Tile Word\nExplorer", 44f, Brown, new Vector2(300f, 150f), new Vector2(24f + logoW + 14f + 150f, -4f));
            name.alignment = TextAlignmentOptions.Left;
            name.lineSpacing = -12f;
            AnchorLeft(name.rectTransform);

            Vector2 buttonSize = new Vector2(330f, 330f * 237f / 537f);
            Image button = NewImage("PlayNow", _bottomBar, buttonSprite, buttonSize, new Vector2(-24f - buttonSize.x * 0.5f, -2f));
            button.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            button.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            button.raycastTarget = true;
            Button play = button.gameObject.AddComponent<Button>();
            play.transition = Selectable.Transition.None;
            play.onClick.AddListener(OpenStore);
            NewOutlinedText(button.transform, "PLAY NOW", 54f, Color.white, new Color32(206, 84, 8, 255), new Vector2(320f, 120f), new Vector2(0f, 6f), 3.5f);
            _ctaButton = button.rectTransform;
        }

        private static void AnchorLeft(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
        }

        private void ShowMessage(string text)
        {
            _message.text = text;
            StartCoroutine(MessageRoutine());
        }

        private void HideMessage()
        {
            StartCoroutine(PATween.Fade(_messageGroup, _messageGroup.alpha, 0f, 0.2f));
        }

        private IEnumerator MessageRoutine()
        {
            RectTransform rt = (RectTransform)_messageGroup.transform;
            _messageGroup.alpha = 0f;
            rt.localScale = new Vector3(0.8f, 0.8f, 1f);
            yield return StartCoroutine(PATween.Run(0.25f, PATween.OutBack, delegate (float t)
            {
                _messageGroup.alpha = Mathf.Clamp01(t);
                float s = Mathf.LerpUnclamped(0.8f, 1f, t);
                rt.localScale = new Vector3(s, s, 1f);
            }));
        }

        // ================================================================ layout
        private void UpdateLayout()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : RefWidth / RefHeight;
            // Dọc: khớp chiều ngang; ngang/tablet: khớp chiều dọc để toàn bộ layout dọc vẫn nằm gọn.
            float match = aspect > RefWidth / RefHeight ? 1f : 0f;
            if (!Mathf.Approximately(_scaler.matchWidthOrHeight, match)) _scaler.matchWidthOrHeight = match;

            Vector2 size = _canvasRect.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            float cover = Mathf.Max(size.x / RefWidth, size.y / RefHeight);
            _background.sizeDelta = new Vector2(RefWidth * cover, RefHeight * cover);
        }

        // ================================================================ audio
        private void SetupAudio()
        {
            _sfxSources = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                _sfxSources[i] = src;
            }

            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = musicVolume;
            if (music != null)
            {
                _music.clip = music;
                _music.Play();
            }
        }

        private IEnumerator FadeMusic(float to, float duration)
        {
            if (_music == null) yield break;
            float from = _music.volume;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                _music.volume = Mathf.Lerp(from, to, Mathf.Clamp01(time / duration));
                yield return null;
            }
            _music.volume = to;
        }

        private void Play(AudioClip clip)
        {
            Play(clip, 1f, 1f);
        }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _sfxSources == null) return;
            AudioSource src = _sfxSources[_nextSfx];
            _nextSfx = (_nextSfx + 1) % SfxVoices;
            src.Stop();
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
        }

        // ================================================================ helpers
        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        /// <summary>
        /// Nền bo góc ghép từ 3 ảnh thường: mép trái | khối giữa | mép phải (mép trái lật ngang).
        /// Không dùng Image.Type.Sliced: bản build Luna web vẽ Sliced thành hình chữ nhật góc vuông.
        /// </summary>
        private RectTransform NewRounded(string name, Transform parent, Vector2 size, Vector2 pos, Color color)
        {
            RectTransform rt = NewRect(name, parent);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            float h = size.y;
            float capW = Mathf.Min(h * 48f / 128f, size.x * 0.5f);
            float half = size.x * 0.5f;
            Image left = NewImage("CapL", rt, pillCapSprite, new Vector2(capW, h), new Vector2(-half + capW * 0.5f, 0f));
            left.color = color;
            Image right = NewImage("CapR", rt, pillCapSprite, new Vector2(capW, h), new Vector2(half - capW * 0.5f, 0f));
            right.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            right.color = color;
            float midW = size.x - capW * 2f;
            if (midW > 0f)
            {
                Image mid = NewImage("Mid", rt, null, new Vector2(midW, h), Vector2.zero);
                mid.color = color;
            }
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 pos)
        {
            RectTransform rt = NewRect(name, parent);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI NewText(string name, Transform parent, string text, float fontSize, Color color, Vector2 size, Vector2 pos)
        {
            RectTransform rt = NewRect(name, parent);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>Chữ có viền giả: 8 bản sao lệch quanh chữ chính + bóng (không cần material outline của TMP).</summary>
        private TextMeshProUGUI NewOutlinedText(Transform parent, string text, float fontSize, Color fill, Color outline, Vector2 size, Vector2 pos, float o)
        {
            Vector2[] offsets =
            {
                new Vector2(-o, 0f), new Vector2(o, 0f), new Vector2(0f, -o), new Vector2(0f, o),
                new Vector2(-o, -o), new Vector2(o, -o), new Vector2(-o, o), new Vector2(o, o),
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                NewText("Outline", parent, text, fontSize, outline, size, pos + offsets[i]);
            }
            NewText("Shadow", parent, text, fontSize, outline, size, pos + new Vector2(0f, -o * 2f));
            return NewText("Label", parent, text, fontSize, fill, size, pos);
        }
    }
}
