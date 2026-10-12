using AwsQuest.App.Engine;
using AwsQuest.Core.Content;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>用語ずかん。クリアしたステージの用語だけ読める。</summary>
public sealed class GlossaryScene : Scene
{
    private readonly Func<Scene> _back;
    private readonly List<Term> _terms = StageCatalog.All.SelectMany(s => s.Terms).ToList();
    private int _cursor;
    private int _top;
    private const int Rows = 11;

    public GlossaryScene(Game game, Func<Scene> back) : base(game) => _back = back;

    private bool Open(Term t) => Game.Progress.Of(t.Stage).Cleared;

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Navy);
        var opened = _terms.Count(Open);
        Ui.Hud(c, "用語ずかん", $"{opened} / {_terms.Count} 語", Green);

        c.Window(4, 18, 168, 196, Black, Silver);
        for (var i = 0; i < Rows && _top + i < _terms.Count; i++)
        {
            var t = _terms[_top + i];
            var y = 26 + i * 16;
            var sel = _top + i == _cursor;
            if (sel) c.Fill(8, y - 2, 160, 14, Plum);
            var st = StageCatalog.Get(t.Stage);
            c.Fill(12, y + 2, 5, 5, Ui.PhaseColor(st.Phase));
            c.Text(Open(t) ? PixelCanvas.Ellipsis(t.Word, 140, FontSize.Normal) : "？？？？", 22, y, Open(t) ? (sel ? Yellow : White) : Slate);
        }
        // スクロールバー
        var total = Math.Max(1, _terms.Count - Rows);
        c.Fill(166, 24, 2, 184, Slate);
        c.Fill(165, 24 + (int)(170 * (_top / (double)total)), 4, 14, Silver);

        var cur = _terms[_cursor];
        var stage = StageCatalog.Get(cur.Stage);
        c.Window(176, 18, 204, 196, Navy, Ui.PhaseColor(stage.Phase));
        c.Label($"STAGE {stage.No} {stage.Title}", 186, 26, Black, Ui.PhaseColor(stage.Phase));
        if (Open(cur))
        {
            var wl = PixelCanvas.Wrap(cur.Word, 184);
            for (var i = 0; i < wl.Count; i++) c.Text(wl[i], 186, 44 + i * 14, Yellow);
            var dl = PixelCanvas.Wrap(cur.Description, 184);
            for (var i = 0; i < dl.Count && i < 9; i++) c.Text(dl[i], 186, 52 + wl.Count * 14 + i * 15, White);
        }
        else
        {
            c.Sprite("lock", 268, 80, 3);
            c.TextCenter("この用語は", 278, 124, Silver);
            c.TextCenter($"STAGE {stage.No} をクリアすると", 278, 140, Silver);
            c.TextCenter("読めるようになる", 278, 156, Silver);
        }
        c.Text("↑↓ 選ぶ  Esc もどる", 186, 198, Slate, FontSize.Small);
    }

    public void Select(int index)
    {
        _cursor = Math.Clamp(index, 0, _terms.Count - 1);
        if (_cursor < _top) _top = _cursor;
        if (_cursor >= _top + Rows) _top = _cursor - Rows + 1;
    }

    public override void Key(Keys key)
    {
        switch (key)
        {
            case Keys.Up:
                Select(_cursor - 1);
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Down:
                Select(_cursor + 1);
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.PageUp:
                Select(_cursor - Rows);
                break;
            case Keys.PageDown:
                Select(_cursor + Rows);
                break;
            case Keys.Escape:
            case Keys.Back:
            case Keys.G:
                Game.Go(_back());
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        if (button == MouseButtons.Right)
        {
            Game.Go(_back());
            return;
        }
        if (x < 172 && y >= 24)
        {
            var row = (y - 24) / 16;
            if (row < Rows) Select(_top + row);
        }
    }
}
