using Timer = System.Windows.Forms.Timer;

namespace DianasWordGame;

public sealed class MainForm : Form
{
    // ---- palette ----
    private static readonly Color Bg = Color.FromArgb(20, 22, 31);
    private static readonly Color Card = Color.FromArgb(31, 35, 51);
    private static readonly Color Card2 = Color.FromArgb(42, 47, 69);
    private static readonly Color Fg = Color.FromArgb(238, 240, 248);
    private static readonly Color Muted = Color.FromArgb(154, 160, 184);
    private static readonly Color Accent = Color.FromArgb(124, 156, 255);
    private static readonly Color Good = Color.FromArgb(62, 207, 142);
    private static readonly Color Bad = Color.FromArgb(255, 93, 108);
    private static readonly Color Gold = Color.FromArgb(255, 200, 87);

    private enum Side { Word, Definition }

    private sealed class Tile : Button
    {
        public Side Side;
        public string Key = "";
        public bool Done;
    }

    // ---- UI ----
    private readonly Label _level = new(), _score = new(), _streak = new(), _lives = new(), _best = new(), _flame = new();
    private readonly Panel _timerTrack = new(), _timerFill = new();
    private readonly TableLayoutPanel _wordCol = new(), _defCol = new();
    private readonly Button _hintBtn = new();
    private readonly Label _msg = new();
    private readonly Timer _clock = new() { Interval = 100 };
    private readonly Timer _flash = new() { Interval = 450 };

    // ---- game state ----
    private readonly Random _rng = new();
    private readonly HashSet<string> _used = [];
    private List<WordEntry> _pairs = [];
    private Tile? _sel;
    private Tile? _wrongA, _wrongB;
    private int _levelNo, _score_, _streak_, _lives_, _hints, _matched;
    private double _timeLeft, _timeMax;
    private bool _locked;
    private int _best_;

    private static readonly string BestFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DianasWordGame", "best.txt");

    public MainForm()
    {
        Text = "Diana's Word Game";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);   // the exe's embedded icon, for the title bar
        BackColor = Bg;
        ForeColor = Fg;
        Font = new Font("Segoe UI", 10.5f);
        MinimumSize = new Size(720, 560);
        Size = new Size(1000, 860);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        BuildLayout();
        _lives.ForeColor = Bad;

        // Flame sits left of the streak number in its own label so it can be red while the number stays white.
        _flame.Text = "🔥";
        _flame.ForeColor = Bad;
        _flame.Font = _streak.Font;
        _flame.AutoSize = false;
        _flame.Width = 34;
        _flame.Dock = DockStyle.Left;
        _flame.TextAlign = ContentAlignment.MiddleLeft;
        _flame.Visible = false;
        var streakCard = _streak.Parent!;
        streakCard.Controls.Add(_flame);
        // Dock order (back to front): caption (Top), flame (Left), number (Fill).
        streakCard.Controls.SetChildIndex(_streak, 0);
        streakCard.Controls.SetChildIndex(_flame, 1);
        LoadBest();

        _clock.Tick += (_, _) => OnClock();
        _flash.Tick += (_, _) => EndWrongFlash();

        Shown += (_, _) => ShowIntro();
    }

    // =========================================================== layout
    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 4,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));   // title
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));   // hud
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));   // timer bar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // board
        Controls.Add(root);

        // footer (hint + message) docked at bottom
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(16, 6, 16, 10) };
        _hintBtn.Dock = DockStyle.Left;
        _hintBtn.Width = 140;
        StyleButton(_hintBtn, Card2, Fg);
        _hintBtn.Click += (_, _) => UseHint();
        _msg.Dock = DockStyle.Fill;
        _msg.ForeColor = Muted;
        _msg.TextAlign = ContentAlignment.MiddleLeft;
        _msg.Padding = new Padding(14, 0, 0, 0);
        footer.Controls.Add(_msg);
        footer.Controls.Add(_hintBtn);
        Controls.Add(footer);

        root.Controls.Add(new Label
        {
            Text = "🔤 Diana's Word Game",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 17f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 0);

        var hud = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
        for (var i = 0; i < 5; i++) hud.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        AddStat(hud, 0, "LEVEL", _level);
        AddStat(hud, 1, "SCORE", _score);
        AddStat(hud, 2, "STREAK", _streak);
        AddStat(hud, 3, "LIVES", _lives);
        AddStat(hud, 4, "BEST", _best);
        root.Controls.Add(hud, 0, 1);

        _timerTrack.Dock = DockStyle.Fill;
        _timerTrack.BackColor = Card;
        _timerTrack.Margin = new Padding(0, 6, 0, 6);
        _timerFill.Dock = DockStyle.Left;
        _timerFill.BackColor = Accent;
        _timerTrack.Controls.Add(_timerFill);
        _timerTrack.Resize += (_, _) => UpdateTimerBar();
        root.Controls.Add(_timerTrack, 0, 2);

        var board = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        foreach (var col in new[] { _wordCol, _defCol })
        {
            col.Dock = DockStyle.Fill;
            col.ColumnCount = 1;
            col.Margin = new Padding(4);
            col.AutoScroll = true;
            col.Resize += (_, _) => SizeRows(col);
        }
        board.Controls.Add(_wordCol, 0, 0);
        board.Controls.Add(_defCol, 1, 0);
        root.Controls.Add(board, 0, 3);
    }

    private static void AddStat(TableLayoutPanel hud, int col, string caption, Label value)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(4), Padding = new Padding(10, 6, 10, 6) };
        var cap = new Label { Text = caption, Dock = DockStyle.Top, Height = 18, ForeColor = Muted, Font = new Font("Segoe UI", 8f) };
        value.Dock = DockStyle.Fill;
        value.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        value.AutoSize = false;
        value.ForeColor = Fg;
        value.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(value);
        card.Controls.Add(cap);
        hud.Controls.Add(card, col, 0);
    }

    private static void StyleButton(Button b, Color back, Color fore)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 2;
        b.FlatAppearance.BorderColor = back;
        b.BackColor = back;
        b.ForeColor = fore;
        b.Cursor = Cursors.Hand;
        b.UseVisualStyleBackColor = false;
    }

    // =========================================================== flow
    private void ShowIntro()
    {
        MessageBox.Show(this,
            "• Click a word, then the definition that fits it.\n" +
            "• Beat the clock. It gets tighter every level.\n" +
            "• A wrong match costs a life and your streak.\n" +
            "• Streaks multiply points (up to ×5).\n" +
            "• From level 3, decoy definitions match nothing.\n" +
            "• 2 hints per game, but they cost time and streak.",
            "How to play", MessageBoxButtons.OK, MessageBoxIcon.Information);
        NewGame();
    }

    private const int StartingLives = 5;

    private void NewGame()
    {
        _levelNo = 1; _score_ = 0; _streak_ = 0; _lives_ = StartingLives; _hints = 2;
        // Keep the words from the previous game marked as used, so a new game
        // deals fresh words. If the bank runs low, PickWords recycles them.
        if (_used.Count > WordBank.All.Count - 40) _used.Clear();
        StartLevel();
    }

    private static (int Pairs, int Decoys, int Time, double[] Weights) Config(int level)
    {
        var pairs = Math.Min(4 + level, 9);
        var decoys = level >= 3 ? Math.Min(level - 2, 4) : 0;
        var time = Math.Max(25, 20 + pairs * 8 - level * 3);
        double[] w = level <= 2 ? [.7, .3, 0]
                   : level <= 4 ? [.3, .5, .2]
                   : level <= 6 ? [.1, .4, .5]
                   : [0, .25, .75];
        return (pairs, decoys, time, w);
    }

    private List<WordEntry> PickWords(int count, double[] weights)
    {
        List<WordEntry> Pool(int tier) =>
            WordBank.All.Where(e => e.Tier == tier && !_used.Contains(e.Word)).OrderBy(_ => _rng.Next()).ToList();

        var pools = new[] { Pool(1), Pool(2), Pool(3) };
        var picks = new List<WordEntry>();
        for (var i = 0; i < count; i++)
        {
            var r = _rng.NextDouble();
            var t = r < weights[0] ? 0 : r < weights[0] + weights[1] ? 1 : 2;
            for (var k = 0; k < 3 && pools[t].Count == 0; k++) t = (t + 1) % 3;
            if (pools[t].Count == 0)
            {
                // bank exhausted: recycle everything not already in this pick
                _used.Clear();
                foreach (var p in picks) _used.Add(p.Word);
                pools = [Pool(1), Pool(2), Pool(3)];
                i--;
                continue;
            }
            var e = pools[t][^1];
            pools[t].RemoveAt(pools[t].Count - 1);
            picks.Add(e);
        }
        foreach (var p in picks) _used.Add(p.Word);
        return picks;
    }

    private void StartLevel()
    {
        var cfg = Config(_levelNo);
        var picks = PickWords(cfg.Pairs + cfg.Decoys, cfg.Weights);
        _pairs = picks.Take(cfg.Pairs).ToList();
        var decoys = picks.Skip(cfg.Pairs).ToList();

        _matched = 0; _sel = null; _locked = false; _wrongA = _wrongB = null;
        _timeMax = _timeLeft = cfg.Time;

        FillColumn(_wordCol, _pairs.OrderBy(_ => _rng.Next()).Select(p => MakeTile(p.Word, Side.Word, p.Word)));
        FillColumn(_defCol, _pairs.Concat(decoys).OrderBy(_ => _rng.Next()).Select(p => MakeTile(p.Definition, Side.Definition, p.Word)));

        _msg.Text = decoys.Count > 0
            ? (decoys.Count > 1 ? $"Watch out: {decoys.Count} definitions match nothing!" : "Watch out: 1 definition matches nothing!")
            : "Match each word to its meaning.";
        UpdateHud();
        _clock.Start();
    }

    private static void FillColumn(TableLayoutPanel col, IEnumerable<Tile> tiles)
    {
        col.SuspendLayout();
        foreach (Control c in col.Controls) c.Dispose();
        col.Controls.Clear();
        col.RowStyles.Clear();
        var list = tiles.ToList();
        col.RowCount = list.Count;
        for (var i = 0; i < list.Count; i++)
        {
            col.RowStyles.Add(new RowStyle(SizeType.Absolute, MinRowHeight));
            col.Controls.Add(list[i], 0, i);
        }
        col.ResumeLayout();
        SizeRows(col);
    }

    // Tall tiles: rows stretch to fill the column but never drop below MinRowHeight (the column scrolls instead).
    // 42px keeps the busiest level (13 definitions) on screen at the default window size without scrolling.
    private const int MinRowHeight = 42;

    private static void SizeRows(TableLayoutPanel col)
    {
        var n = col.RowStyles.Count;
        if (n == 0) return;
        var h = Math.Max(MinRowHeight, col.ClientSize.Height / n);
        col.SuspendLayout();
        foreach (RowStyle rs in col.RowStyles) rs.Height = h;
        col.ResumeLayout();
        col.HorizontalScroll.Enabled = false;   // tiles always fit the width; never show a horizontal bar
        col.HorizontalScroll.Visible = false;
    }

    private Tile MakeTile(string text, Side side, string key)
    {
        var t = new Tile
        {
            Text = text,
            Side = side,
            Key = key,
            Dock = DockStyle.Fill,
            Margin = new Padding(3),
            TabStop = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = side == Side.Word ? new Font("Segoe UI", 12f, FontStyle.Bold) : new Font("Segoe UI", 10f),
        };
        StyleButton(t, Card, Fg);
        t.Click += (_, _) => OnTile(t);
        return t;
    }

    private static void Colorize(Tile t, Color back, Color border, Color fore)
    {
        t.BackColor = back;
        t.ForeColor = fore;
        t.FlatAppearance.BorderColor = border;
    }

    private void OnTile(Tile t)
    {
        if (_locked || t.Done) return;
        ClearHints();

        if (_sel is null) { _sel = t; Colorize(t, Card2, Accent, Fg); return; }
        if (_sel == t) { Colorize(t, Card, Card, Fg); _sel = null; return; }
        if (_sel.Side == t.Side)
        {
            Colorize(_sel, Card, Card, Fg);
            _sel = t; Colorize(t, Card2, Accent, Fg);
            return;
        }

        var prev = _sel;
        _sel = null;

        if (prev.Key == t.Key)
        {
            foreach (var x in new[] { prev, t })
            {
                x.Done = true;
                Colorize(x, Color.FromArgb(23, 58, 43), Good, Color.FromArgb(168, 240, 207));
                x.Cursor = Cursors.Default;
            }
            _streak_++; _matched++;
            _score_ += 100 * Math.Min(_streak_, 5) + (int)Math.Ceiling(_timeLeft);
            UpdateHud();
            if (_matched == _pairs.Count) LevelDone();
        }
        else
        {
            _locked = true;
            _streak_ = 0; _lives_--;
            _wrongA = prev; _wrongB = t;
            Colorize(prev, Color.FromArgb(61, 29, 37), Bad, Fg);
            Colorize(t, Color.FromArgb(61, 29, 37), Bad, Fg);
            UpdateHud();
            _flash.Start();
        }
    }

    private void EndWrongFlash()
    {
        _flash.Stop();
        foreach (var x in new[] { _wrongA, _wrongB }) if (x is { IsDisposed: false }) Colorize(x, Card, Card, Fg);
        _wrongA = _wrongB = null;
        _locked = false;
        if (_lives_ <= 0) GameOver("Out of lives!");
    }

    private void OnClock()
    {
        _timeLeft -= 0.1;
        UpdateTimerBar();
        if (_timeLeft <= 0) GameOver("Time's up!");
    }

    private void UpdateTimerBar()
    {
        var f = _timeMax <= 0 ? 0 : Math.Clamp(_timeLeft / _timeMax, 0, 1);
        _timerFill.Width = (int)(_timerTrack.ClientSize.Width * f);
        _timerFill.BackColor = f > .5 ? Accent : f > .25 ? Gold : Bad;
    }

    private void UpdateHud()
    {
        _level.Text = _levelNo.ToString();
        _score.Text = _score_.ToString("N0");
        _streak.Text = _streak_.ToString();            // number stays white
        _flame.Visible = _streak_ > 0;                 // red flame only while a streak is active
        _lives.Text = _lives_ > 0 ? string.Join(" ", Enumerable.Repeat("♥", _lives_)) : "—";
        _best.Text = _best_.ToString("N0");
        _hintBtn.Text = $"💡 Hint ({_hints})";
        _hintBtn.Enabled = _hints > 0;
        UpdateTimerBar();
    }

    private IEnumerable<Tile> AllTiles() =>
        _wordCol.Controls.OfType<Tile>().Concat(_defCol.Controls.OfType<Tile>());

    private void ClearHints()
    {
        foreach (var t in AllTiles().Where(t => !t.Done && t != _sel && t != _wrongA && t != _wrongB))
            Colorize(t, Card, Card, Fg);
    }

    private void UseHint()
    {
        if (_hints <= 0 || _locked) return;
        var left = _pairs.Where(p => !AllTiles().Any(t => t.Done && t.Key == p.Word)).ToList();
        if (left.Count == 0) return;
        var pick = left[_rng.Next(left.Count)];

        _hints--; _streak_ = 0;
        _timeLeft = Math.Max(1, _timeLeft - 5);
        ClearHints();
        foreach (var t in AllTiles().Where(t => t.Key == pick.Word && !t.Done && t != _sel))
            Colorize(t, Card, Gold, Fg);
        _msg.Text = "Hint used: streak reset and -5s.";
        UpdateHud();
    }

    private void LevelDone()
    {
        _clock.Stop();
        var bonus = (int)Math.Round(_timeLeft) * 10 + _lives_ * 50;
        _score_ += bonus;
        var extra = "";
        if (_lives_ < StartingLives && _levelNo % 3 == 0) { _lives_++; extra = "\nMilestone: extra life!"; }
        UpdateHud();
        MessageBox.Show(this,
            $"Level {_levelNo} cleared!\n\nBonus: +{bonus} (time + lives){extra}\n\n" +
            $"Next up: more pairs, less time, tougher words{(_levelNo + 1 >= 3 ? ", and decoy definitions" : "")}.",
            "Nice!", MessageBoxButtons.OK, MessageBoxIcon.Information);
        _levelNo++;
        StartLevel();
    }

    private void GameOver(string reason)
    {
        _clock.Stop();
        _flash.Stop();
        _locked = true;
        var newBest = _score_ > _best_;
        if (newBest) { _best_ = _score_; SaveBest(); }
        UpdateHud();
        var quit = ShowGameOverDialog(
            $"{reason}\n\nYou reached level {_levelNo} with {_score_:N0} points." +
            (newBest ? "\n★ New best score!" : ""));
        if (quit) Close(); else NewGame();
    }

    /// <summary>Returns true only when the player explicitly clicks Quit; closing the dialog any other way plays again.</summary>
    private bool ShowGameOverDialog(string message)
    {
        using var dlg = new Form
        {
            Text = "Game over",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = Card,
            ForeColor = Fg,
            Font = Font,
            ClientSize = new Size(380, 190),
        };
        var label = new Label
        {
            Text = message,
            AutoSize = false,
            Location = new Point(20, 18),
            Size = new Size(340, 100),
        };
        var again = new Button { Text = "Play again", DialogResult = DialogResult.OK, Size = new Size(150, 38), Location = new Point(20, 136) };
        var quitBtn = new Button { Text = "Quit", DialogResult = DialogResult.Abort, Size = new Size(150, 38), Location = new Point(210, 136) };
        StyleButton(again, Accent, Color.FromArgb(16, 19, 31));
        StyleButton(quitBtn, Card2, Fg);
        dlg.Controls.AddRange([label, again, quitBtn]);
        dlg.AcceptButton = again;
        dlg.CancelButton = again; // Esc / X = play again, never quit
        return dlg.ShowDialog(this) == DialogResult.Abort;
    }

    // =========================================================== persistence
    private void LoadBest()
    {
        try { if (File.Exists(BestFile)) int.TryParse(File.ReadAllText(BestFile), out _best_); }
        catch { /* best score is optional */ }
        UpdateHud();
    }

    private void SaveBest()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BestFile)!);
            File.WriteAllText(BestFile, _best_.ToString());
        }
        catch { /* ignore */ }
    }
}

