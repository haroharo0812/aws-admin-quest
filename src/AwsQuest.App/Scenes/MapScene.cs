using AwsQuest.App.Engine;
using AwsQuest.Core.Content;
using AwsQuest.Core.Game;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>ステージを選ぶマップ。着任の港 → 運用監視の町 → 新規構築の工事現場 → 検討の丘。</summary>
public sealed class MapScene : Scene
{
    public static readonly (int X, int Y)[] Nodes =
    [
        (22, 110), (54, 76), (82, 112), (110, 74), (140, 110), (168, 74), (196, 110),
        (232, 76), (262, 112), (292, 76), (330, 110), (362, 76),
    ];

    private int _selected;
    private int _from;
    private double _walk = 1;

    public MapScene(Game game, int? select = null) : base(game)
    {
        var firstOpen = StageCatalog.All.FirstOrDefault(s => !game.Progress.Of(s.No).Cleared)?.No ?? StageCatalog.All.Count;
        _selected = Math.Clamp((select ?? firstOpen) - 1, 0, StageCatalog.All.Count - 1);
        _from = _selected;
    }

    public int Selected => _selected + 1;

    public override void Update(double dt)
    {
        base.Update(dt);
        _walk = Math.Min(1, _walk + dt * 3.5);
    }

    public override void Draw(PixelCanvas c)
    {
        var p = Game.Progress;
        c.Clear(Navy);
        // 地方: 着任 (港) / 運用監視 (町) / 新規構築 (工事現場) / 検討 (丘)
        c.Fill(0, 14, 38, 136, Navy);
        c.Dither(0, 14, 38, 136, Sky, 1);
        c.Fill(38, 14, 174, 136, Forest);
        c.Dither(38, 14, 174, 136, Green, 1);
        c.Fill(212, 14, 100, 136, Brown);
        c.Dither(212, 14, 100, 136, Orange, 1);
        c.Fill(312, 14, 72, 136, Plum);
        c.Dither(312, 14, 72, 136, Pink, 1);
        c.Sprite("dc", 4, 26, 1);
        c.Sprite("eye", 70, 30, 2);
        c.Sprite("bell", 150, 28, 2);
        c.Sprite("scroll", 240, 26, 2);
        c.Sprite("server", 270, 30, 2);
        c.Sprite("tablet", 336, 24, 2);
        c.Text("着任", 6, 136, Yellow, FontSize.Small);
        c.Text("運用監視", 100, 136, Green, FontSize.Small);
        c.Text("新規構築", 240, 136, Orange, FontSize.Small);
        c.Text("検討事項", 326, 136, Pink, FontSize.Small);

        for (var i = 0; i + 1 < Nodes.Length; i++)
            c.Line(Nodes[i].X, Nodes[i].Y, Nodes[i + 1].X, Nodes[i + 1].Y, White, 3, (int)(Time * 6));

        foreach (var s in StageCatalog.All)
        {
            var (x, y) = Nodes[s.No - 1];
            var rec = p.Of(s.No);
            if (!p.IsUnlocked(s.No))
            {
                c.Circle(x, y, 7, Slate, true);
                c.Sprite("lock", x - 4, y - 5, 1, false, "a69a");
                continue;
            }
            c.Circle(x, y, 8, Black, true);
            c.Circle(x, y, 7, rec.Cleared ? Yellow : Ui.PhaseColor(s.Phase), true);
            c.TextCenter(s.No.ToString(), x + 1, y - 5, Black, s.No >= 10 ? FontSize.Small : FontSize.Normal);
            if (rec.Cleared) Ui.Stars(c, x - 13, y + 10, GameProgress.Stars(rec.BestCorrect, s.Quiz.Count));
        }

        var a = Nodes[_from];
        var b = Nodes[_selected];
        var hx = a.X + (int)((b.X - a.X) * _walk);
        var hy = a.Y + (int)((b.Y - a.Y) * _walk);
        c.Sprite(_walk < 1 && (int)(Time * 8) % 2 == 0 ? "hero2" : "hero", hx - 10, hy - 34 + (int)(Math.Sin(Time * 4) * 1.5), 2, b.X < a.X);

        var st = StageCatalog.Get(Selected);
        var r = p.Of(Selected);
        Ui.Hud(c, "マップ", $"総得点 {p.TotalScore:N0}  クリア {p.ClearedCount}/{StageCatalog.All.Count}");
        c.Text("G:図鑑 C:コンソール U:公式", 60, 2, Slate, FontSize.Small);

        c.Window(4, 150, 376, 64, Navy, Ui.PhaseColor(st.Phase));
        c.Label(PhaseText.Name(st.Phase), 14, 157, Black, Ui.PhaseColor(st.Phase));
        c.Text($"STAGE {st.No}  {st.Title}", 74, 156, Yellow);
        c.Text(PixelCanvas.Ellipsis(st.Goal, 350, FontSize.Normal), 14, 174, White);
        if (!p.IsUnlocked(st.No))
            c.Text("前のステージをクリアすると進めます", 14, 194, Slate, FontSize.Small);
        else
        {
            c.Text(r.Cleared ? $"最高点 {r.BestScore}" : "Enter で出発", 14, 194, r.Cleared ? Green : Silver, FontSize.Small);
            if (r.Cleared) Ui.Stars(c, 90, 194, GameProgress.Stars(r.BestCorrect, st.Quiz.Count));
            c.Text($"{st.Beats.Count} コマ ＋ クイズ {st.Quiz.Count} 問", 200, 194, Silver, FontSize.Small);
        }
    }

    private void Move(int delta)
    {
        var next = Math.Clamp(_selected + delta, 0, StageCatalog.All.Count - 1);
        if (next == _selected) return;
        _from = _selected;
        _selected = next;
        _walk = 0;
        Game.Sfx.Play(Sound.Select);
    }

    private void Enter()
    {
        if (!Game.Progress.IsUnlocked(Selected))
        {
            Game.Sfx.Play(Sound.Wrong);
            return;
        }
        Game.Sfx.Play(Sound.Confirm);
        Game.Go(new StageScene(Game, StageCatalog.Get(Selected)));
    }

    public override void Key(Keys key)
    {
        switch (key)
        {
            case Keys.Right:
            case Keys.Down:
                Move(1);
                break;
            case Keys.Left:
            case Keys.Up:
                Move(-1);
                break;
            case Keys.Enter:
            case Keys.Space:
            case Keys.Z:
                Enter();
                break;
            case Keys.G:
                Game.Go(new GlossaryScene(Game, () => new MapScene(Game, Selected)));
                break;
            case Keys.C:
                Game.Go(new ConsoleScene(Game, () => new MapScene(Game, Selected)));
                break;
            case Keys.U:
                Game.Go(new OfficialScene(Game, () => new MapScene(Game, Selected)));
                break;
            case Keys.Escape:
                Game.Go(new TitleScene(Game));
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        for (var i = 0; i < StageCatalog.All.Count; i++)
        {
            var (nx, ny) = Nodes[i];
            if (Math.Abs(nx - x) <= 10 && Math.Abs(ny - y) <= 10)
            {
                if (i == _selected) Enter();
                else
                {
                    _from = _selected;
                    _selected = i;
                    _walk = 0;
                    Game.Sfx.Play(Sound.Select);
                }
                return;
            }
        }
        if (y >= 150) Enter();
    }
}
