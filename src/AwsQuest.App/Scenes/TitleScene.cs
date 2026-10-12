using AwsQuest.App.Engine;
using AwsQuest.Core.Official;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>タイトル画面。</summary>
public sealed class TitleScene : Scene
{
    private static readonly string[] Items = ["ぼうけんを はじめる", "管理コンソール", "公式情報の確認", "用語ずかん", "おわる"];
    private int _cursor;

    /// <summary>背景に流す、本物の API 名・メトリクス名。</summary>
    private static readonly string[] Rain =
    [
        "ConnectionState", "DescribeAlarms", "StatusCheckFailed", "CreateTransitGatewayRoute", "BGP", "LOA-CFA", "7224:7300",
        "TreatMissingData", "GetCostAndUsage", "StartSession", "DetectStackDrift", "CreateChangeSet", "ClientVpnEndpoint",
        "VerifiedAccess", "FlowLogs", "AssociateTransitGatewayRouteTable", "EqTY2", "HealthyHostCount", "GuardDuty", "Budgets",
    ];

    public TitleScene(Game game) : base(game)
    {
    }

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Black);
        for (var col = 0; col < 12; col++)
        {
            var y = (int)((Time * (10 + col % 4 * 4) + col * 37) % 260) - 40;
            for (var i = 0; i < 5; i++)
            {
                var s = Rain[(col * 3 + i) % Rain.Length];
                c.Text(s.Length > 12 ? s[..12] : s, 4 + col * 32, y - i * 11, i == 0 ? Brown : Navy, FontSize.Small);
            }
        }
        c.Dither(0, 10, PixelCanvas.W, 56, Black, 3);
        c.Fill(0, 186, PixelCanvas.W, 30, Navy);
        c.Dither(0, 186, PixelCanvas.W, 4, Orange, 2);

        const string title = "AWS 管理者クエスト";
        var tw = PixelCanvas.Measure(title) * 2;
        var bob = (int)(Math.Sin(Time * 2) * 2);
        c.BigText(title, (PixelCanvas.W - tw) / 2, 16 + bob, Orange, 2, Brown);
        c.TextCenter("～ 既存基盤の運用監視と、新しいサービスの構築 ～", 192, 50, White, FontSize.Normal, true);

        c.Sprite("senpai", 28, 124, 4);
        c.Sprite("hero", 322, 126, 4, true);
        c.Sprite("cloud", 40, 74, 3);
        c.Sprite("cloud", 300, 82, 2);

        c.Window(110, 70, 164, 86, Navy, White);
        for (var i = 0; i < Items.Length; i++)
        {
            var y = 78 + i * 15;
            c.Text(Items[i], 132, y, i == _cursor ? Yellow : White);
            if (i == _cursor) Ui.Pointer(c, 120, y + 2, Time);
        }

        var f = Game.Facts;
        var st = f.State.LastCheck is { } last
            ? $"公式情報: {last:MM/dd HH:mm} に確認・要確認 {f.CountNeedsReview} 件"
            : $"公式情報: 事前調査 {f.Catalog.CapturedAt} の {f.Catalog.AllFacts.Count()} 件 (U で最新を確認)";
        c.TextCenter(st, 192, 192, f.CountNeedsReview > 0 ? Orange : White, FontSize.Small, true);
        c.TextCenter($"F1 操作説明   M 音 {(Game.Progress.Muted ? "OFF" : "ON")}   総得点 {Game.Progress.TotalScore:N0}", 192, 204, Silver, FontSize.Small, true);
    }

    public override void Key(Keys key)
    {
        switch (key)
        {
            case Keys.Up:
                _cursor = (_cursor + Items.Length - 1) % Items.Length;
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Down:
                _cursor = (_cursor + 1) % Items.Length;
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Enter:
            case Keys.Space:
            case Keys.Z:
                Choose();
                break;
            case Keys.C:
                Game.Go(new ConsoleScene(Game, () => new TitleScene(Game)));
                break;
            case Keys.U:
                Game.Go(new OfficialScene(Game, () => new TitleScene(Game)));
                break;
            case Keys.Escape:
                Game.Exit();
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        for (var i = 0; i < Items.Length; i++)
        {
            var iy = 78 + i * 15;
            if (x >= 116 && x <= 270 && y >= iy - 2 && y < iy + 13)
            {
                _cursor = i;
                Choose();
                return;
            }
        }
    }

    private void Choose()
    {
        Game.Sfx.Play(Sound.Confirm);
        switch (_cursor)
        {
            case 0:
                Game.Go(new MapScene(Game));
                break;
            case 1:
                Game.Go(new ConsoleScene(Game, () => new TitleScene(Game)));
                break;
            case 2:
                Game.Go(new OfficialScene(Game, () => new TitleScene(Game)));
                break;
            case 3:
                Game.Go(new GlossaryScene(Game, () => new TitleScene(Game)));
                break;
            default:
                Game.Exit();
                break;
        }
    }
}
