using AwsQuest.App.Engine;
using AwsQuest.Core.Content;
using AwsQuest.Core.Game;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>ステージの結果。得点を数え上げ、★と図鑑に増えた用語を見せる。</summary>
public sealed class ResultScene : Scene
{
    private readonly Stage _stage;
    private readonly int _score;
    private readonly int _firstTry;
    private readonly int _stars;
    private readonly bool _newRecord;

    public ResultScene(Game game, Stage stage, IReadOnlyList<int> tries) : base(game)
    {
        _stage = stage;
        _score = GameProgress.Score(tries);
        _firstTry = tries.Count(t => t == 1);
        _stars = GameProgress.Stars(_firstTry, stage.Quiz.Count);
        _newRecord = _score > game.Progress.Of(stage.No).BestScore;
        game.Progress.Record(stage.No, _score, _firstTry);
        game.Save();
        game.Sfx.Play(Sound.Clear);
    }

    public int Score => _score;

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Navy);
        for (var i = 0; i < 30; i++)
        {
            var y = (int)((Time * 30 + i * 41) % 230) - 10;
            c.Fill((i * 73) % 384, y, 2, 2, new[] { Yellow, Pink, Sky, Green }[i % 4]);
        }
        Ui.Hud(c, $"STAGE {_stage.No}  {_stage.Title}", "クリア!", Yellow);

        c.BigText("STAGE CLEAR", 192 - PixelCanvas.Measure("STAGE CLEAR"), 22, Yellow, 2, Plum);

        c.Window(40, 56, 304, 88, Black, Yellow);
        var shown = (int)(_score * Math.Min(1, Time / 1.2));
        c.Text("得点", 56, 66, Silver);
        c.Text($"{shown,5}", 140, 66, Yellow);
        if (_newRecord && Time > 1.3 && (int)(Time * 3) % 2 == 0) c.Label("NEW RECORD", 210, 66, Black, Pink);
        c.Text($"一発正解 {_firstTry} / {_stage.Quiz.Count}", 56, 84, White);
        for (var i = 0; i < 3; i++)
        {
            if (Time < 1.4 + i * 0.3) break;
            c.Sprite("star", 210 + i * 26, 82, 3, false, i < _stars ? null : "a5");
        }
        c.Text("図鑑に追加:", 56, 108, Green, FontSize.Small);
        var terms = string.Join(" / ", _stage.Terms.Select(t => t.Word));
        var lines = PixelCanvas.Wrap(terms, 270, FontSize.Small);
        for (var i = 0; i < lines.Count && i < 2; i++) c.Text(lines[i], 64, 120 + i * 11, White, FontSize.Small);

        var last = _stage.No == StageCatalog.All.Count;
        var msg = last
            ? $"全ステージ制覇! 総得点 {Game.Progress.TotalScore:N0}。カーネルとディストリの旅はこれでおしまいじゃ。"
            : $"次は STAGE {_stage.No + 1}『{StageCatalog.Get(_stage.No + 1).Title}』。Enter でマップへ。";
        Ui.Dialog(c, "先輩", msg, 999, Time);
    }

    public override void Key(Keys key)
    {
        if (Time < 0.5) return;
        if (key is Keys.Enter or Keys.Space or Keys.Z or Keys.Escape)
            Game.Go(new MapScene(Game, Math.Min(StageCatalog.All.Count, _stage.No + 1)));
    }

    public override void Click(int x, int y, MouseButtons button) => Key(Keys.Enter);
}
