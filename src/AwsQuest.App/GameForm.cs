using System.Diagnostics;
using System.Drawing.Drawing2D;
using AwsQuest.App.Engine;

namespace AwsQuest.App;

/// <summary>
/// ゲームの窓。384×216 のキャンバスを整数倍に拡大して描き、残りは黒帯にする。
/// 約 60 fps でゲームを進めて再描画する。
/// </summary>
public sealed class GameForm : Form
{
    private readonly Game _game;
    private readonly PixelCanvas _canvas = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _last;
    private bool _help;
    private FormWindowState _restoreState;
    private Rectangle _restoreBounds;

    public GameForm(Game game)
    {
        _game = game;
        _game.ExitRequested += Close;

        Text = "AWS 管理者クエスト ～運用監視と新規構築～";
        ClientSize = new Size(PixelCanvas.W * 3, PixelCanvas.H * 3);
        MinimumSize = new Size(PixelCanvas.W + 16, PixelCanvas.H + 39);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            /* アイコンが無くても動かす */
        }

        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(0.1, now - _last);
        _last = now;
        if (!_help) _game.Update(dt);
        Invalidate();
    }

    /// <summary>キャンバスを窓に収める位置 (整数倍・中央寄せ)。</summary>
    private Rectangle Viewport()
    {
        var cs = ClientSize;
        var scale = Math.Max(1, Math.Min(cs.Width / PixelCanvas.W, cs.Height / PixelCanvas.H));
        var w = PixelCanvas.W * scale;
        var h = PixelCanvas.H * scale;
        return new Rectangle((cs.Width - w) / 2, (cs.Height - h) / 2, w, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        _game.Draw(_canvas);
        if (_help) Ui.Help(_canvas);

        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.CompositingQuality = CompositingQuality.HighSpeed;
        g.DrawImage(_canvas.Buffer, Viewport());
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    /// <summary>矢印・Tab などフォーカス移動に使われるキーも、すべてゲームに渡す。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if ((keyData & (Keys.Control | Keys.Alt)) != 0) return base.ProcessCmdKey(ref msg, keyData);
        HandleKey(key, (keyData & Keys.Shift) != 0);
        return true;
    }

    private void HandleKey(Keys key, bool shift)
    {
        switch (key)
        {
            case Keys.F1:
                _help = !_help;
                return;
            case Keys.F11:
                ToggleFullScreen();
                return;
            case Keys.F12:
                SaveScreenshot();
                return;
            case Keys.M:
                _game.ToggleMute();
                return;
            case Keys.Oemplus or Keys.Add:
                _game.Progress.TextSpeed = Math.Min(120, _game.Progress.TextSpeed + 10);
                _game.Save();
                return;
            case Keys.OemMinus or Keys.Subtract:
                _game.Progress.TextSpeed = Math.Max(10, _game.Progress.TextSpeed - 10);
                _game.Save();
                return;
        }
        if (_help)
        {
            if (key is Keys.Escape or Keys.Enter) _help = false;
            return;
        }
        if (_game.Fading) return;
        if (key == Keys.Escape && WindowState == FormWindowState.Maximized && FormBorderStyle == FormBorderStyle.None && _game.Current is Scenes.TitleScene)
        {
            ToggleFullScreen();
            return;
        }
        _game.Current.Key(key);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_help)
        {
            _help = false;
            return;
        }
        if (_game.Fading) return;
        var vp = Viewport();
        if (!vp.Contains(e.Location)) return;
        var x = (e.X - vp.X) * PixelCanvas.W / vp.Width;
        var y = (e.Y - vp.Y) * PixelCanvas.H / vp.Height;
        _game.Current.Click(x, y, e.Button);
    }

    private void ToggleFullScreen()
    {
        if (FormBorderStyle == FormBorderStyle.None)
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = _restoreState;
            if (_restoreState == FormWindowState.Normal) Bounds = _restoreBounds;
        }
        else
        {
            _restoreState = WindowState;
            _restoreBounds = Bounds;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            WindowState = FormWindowState.Maximized;
        }
    }

    /// <summary>今の画面を 3 倍に拡大して「ピクチャ\AwsQuest」へ保存する。</summary>
    private void SaveScreenshot()
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "AwsAdminQuest");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"awsquest_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            Shots.SaveScaled(_canvas.Buffer, path, 3);
            _game.Sfx.Play(Sound.Confirm);
        }
        catch
        {
            _game.Sfx.Play(Sound.Wrong);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _game.Current.Leave();
        _game.Save();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _canvas.Dispose();
        }
        base.Dispose(disposing);
    }
}
