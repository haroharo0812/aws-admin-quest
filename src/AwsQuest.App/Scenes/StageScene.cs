using AwsQuest.App.Art;
using AwsQuest.App.Engine;
using AwsQuest.Core.Content;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>
/// ステージ本編。上でアニメーション、下の会話窓で台詞を 1 文字ずつ出す。
/// 同じ場面が続くコマでは、アニメーションの時間を引き継いで途切れないようにする。
/// </summary>
public sealed class StageScene : Scene
{
    private readonly Stage _stage;

    public int BeatIndex { get; private set; }

    /// <summary>場面 (Scene 名) が始まってからの秒数。アニメーションはこれで描く。</summary>
    public double ArtTime { get; set; }

    /// <summary>台詞を出し始めてからの秒数。</summary>
    public double TextTime { get; set; }

    public bool Auto { get; private set; }
    private double _autoWait;

    public StageScene(Game game, Stage stage, int beat = 0) : base(game)
    {
        _stage = stage;
        BeatIndex = Math.Clamp(beat, 0, stage.Beats.Count - 1);
    }

    public Beat Beat => _stage.Beats[BeatIndex];

    public string CurrentText => Game.Facts.Fill(Beat.Text);

    public int Typed => (int)(TextTime * Game.Progress.TextSpeed);

    public bool TextDone => Typed >= CurrentText.Length;

    public void CompleteText() => TextTime = CurrentText.Length / (double)Game.Progress.TextSpeed + 0.01;

    public override void Update(double dt)
    {
        base.Update(dt);
        ArtTime += dt;
        var before = Typed;
        TextTime += dt;
        if (Typed != before && Typed < CurrentText.Length && Typed % 4 == 0) Game.Sfx.Play(Sound.Blip);

        if (Auto && TextDone)
        {
            _autoWait += dt;
            if (_autoWait > 2.6) Next();
        }
    }

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Black);
        StageArt.Draw(Beat.Scene, c, ArtTime, new ArtContext(Game.Facts));
        DrawSourceBadge(c);

        var right = $"{(Auto ? "AUTO  " : "")}{BeatIndex + 1}/{_stage.Beats.Count}";
        Ui.Hud(c, $"STAGE {_stage.No}  {_stage.Title}", right, Ui.PhaseColor(_stage.Phase));
        var barW = 60;
        var bx = PixelCanvas.W - 8 - PixelCanvas.Measure(right) - barW;
        c.Bar(bx, 5, barW, 3, (BeatIndex + 1) / (double)_stage.Beats.Count, Ui.PhaseColor(_stage.Phase));

        Ui.Dialog(c, Beat.Speaker, CurrentText, Typed, Time);
    }

    /// <summary>このコマの台詞が拠りどころにしている公式情報の状態 (右上の小札)。</summary>
    private void DrawSourceBadge(PixelCanvas c)
    {
        var refs = Beat.AllRefs.ToList();
        if (refs.Count == 0) return;
        var flagged = Game.Facts.Flags(refs).ToList();
        var text = flagged.Count > 0
            ? $"! 公式の記述に変化 ({flagged.Count})"
            : $"公式確認 {Game.Facts.Catalog.CapturedAt}";
        var w = PixelCanvas.Measure(text, FontSize.Small) + 6;
        c.Label(text, PixelCanvas.W - w - 2, StageArt.Bottom - 12, Black, flagged.Count > 0 ? Orange : Green);
    }

    public void Next()
    {
        _autoWait = 0;
        if (!TextDone)
        {
            CompleteText();
            return;
        }
        if (BeatIndex + 1 >= _stage.Beats.Count)
        {
            Game.Sfx.Play(Sound.Confirm);
            Game.Go(new QuizScene(Game, _stage));
            return;
        }
        Game.Sfx.Play(Sound.Blip);
        GoTo(BeatIndex + 1);
    }

    public void Prev()
    {
        if (BeatIndex == 0) return;
        Game.Sfx.Play(Sound.Select);
        GoTo(BeatIndex - 1);
    }

    private void GoTo(int index)
    {
        var sameScene = _stage.Beats[index].Scene == Beat.Scene;
        BeatIndex = index;
        TextTime = 0;
        _autoWait = 0;
        if (!sameScene) ArtTime = 0;
    }

    public override void Key(Keys key)
    {
        switch (key)
        {
            case Keys.Enter:
            case Keys.Space:
            case Keys.Z:
            case Keys.Right:
                Next();
                break;
            case Keys.Left:
            case Keys.Back:
                Prev();
                break;
            case Keys.A:
                Auto = !Auto;
                _autoWait = 0;
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Escape:
                Game.Go(new MapScene(Game, _stage.No));
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        if (button == MouseButtons.Right) Prev();
        else Next();
    }
}
