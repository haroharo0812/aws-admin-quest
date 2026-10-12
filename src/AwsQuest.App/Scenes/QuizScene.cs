using AwsQuest.App.Engine;
using AwsQuest.Core.Content;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>ステージ終わりのクイズ。まちがえたら選び直せる (一発正解ほど高得点)。</summary>
public sealed class QuizScene : Scene
{
    private readonly Stage _stage;
    private readonly List<int> _tries = [];
    private int _q;
    private int[] _order = [];
    private readonly HashSet<int> _wrong = [];
    private int _cursor;
    private int _triesNow;
    private bool _answered;
    private double _feedbackTime;

    public QuizScene(Game game, Stage stage) : base(game)
    {
        _stage = stage;
        Shuffle();
    }

    public int QuestionIndex => _q;
    public bool Answered => _answered;
    public IReadOnlyList<int> Tries => _tries;

    private QuizQuestion Question => _stage.Quiz[_q];

    /// <summary>選択肢の並びを問題ごとに入れ替える (正解がいつも 1 番にならないように)。</summary>
    private void Shuffle()
    {
        var rnd = new Random(_stage.No * 97 + _q * 13 + (Game.Headless ? 0 : Environment.TickCount));
        _order = Enumerable.Range(0, Question.Choices.Length).OrderBy(_ => rnd.Next()).ToArray();
        _wrong.Clear();
        _cursor = 0;
        _triesNow = 0;
        _answered = false;
    }

    /// <summary>画面上の i 番目の選択肢を選ぶ。</summary>
    public void Choose(int shown)
    {
        if (_answered || _wrong.Contains(shown)) return;
        _triesNow++;
        _feedbackTime = 0;
        if (_order[shown] == Question.Answer)
        {
            _answered = true;
            _tries.Add(_triesNow);
            Game.Sfx.Play(Sound.Correct);
        }
        else
        {
            _wrong.Add(shown);
            Game.Sfx.Play(Sound.Wrong);
        }
    }

    /// <summary>正解の選択肢が画面の何番目にあるか (自動撮影・テスト用)。</summary>
    public int CorrectShownIndex => Array.IndexOf(_order, Question.Answer);

    public void NextQuestion()
    {
        if (!_answered) return;
        if (_q + 1 >= _stage.Quiz.Count)
        {
            Game.Go(new ResultScene(Game, _stage, _tries));
            return;
        }
        _q++;
        Shuffle();
        Game.Sfx.Play(Sound.Blip);
    }

    public override void Update(double dt)
    {
        base.Update(dt);
        _feedbackTime += dt;
    }

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Navy);
        c.Dither(0, 14, PixelCanvas.W, 136, Plum, 1);
        Ui.Hud(c, $"STAGE {_stage.No}  クイズ", $"{_q + 1} / {_stage.Quiz.Count} 問", Yellow);

        c.Sprite("senpai", 10, 24 + (int)(Math.Sin(Time * 2) * 1.5), 2);
        c.Window(40, 20, 340, 40, Black, Yellow);
        var ql = PixelCanvas.Wrap(Game.Facts.Fill(Question.Question), 320);
        for (var i = 0; i < ql.Count && i < 2; i++) c.Text(ql[i], 50, 28 + i * 14, White);

        for (var i = 0; i < _order.Length; i++)
        {
            var y = 68 + i * 24;
            var choice = Game.Facts.Fill(Question.Choices[_order[i]]);
            var isWrong = _wrong.Contains(i);
            var isRight = _answered && _order[i] == Question.Answer;
            var frame = isRight ? Green : isWrong ? Red : i == _cursor ? Yellow : Silver;
            c.Window(40, y, 340, 20, isRight ? Forest : isWrong ? Black : Navy, frame);
            c.Text($"{i + 1}.", 50, y + 4, frame);
            c.Text(PixelCanvas.Ellipsis(choice, 300, FontSize.Normal), 68, y + 4, isWrong ? Slate : White);
            if (isWrong) c.Line(66, y + 10, 68 + PixelCanvas.Measure(choice), y + 10, Red);
            if (!_answered && i == _cursor) Ui.Pointer(c, 30, y + 6, Time);
            if (isRight) c.Sprite("star", 364, y + 6, 1);
        }

        if (_answered)
        {
            var head = _triesNow == 1 ? "せいかい!  " : "せいかい  ";
            var text = head + Game.Facts.Fill(Question.Explanation);
            Ui.Dialog(c, "先輩", text, (int)(_feedbackTime * 60), Time, true, Green);
        }
        else if (_wrong.Count > 0)
            Ui.Dialog(c, "先輩", "ざんねん… もう一度えらんでみよう。", 99, Time, false, Red);
        else
            Ui.Dialog(c, "先輩", "↑↓ で選んで Enter。数字キー 1〜3 でも答えられるよ。", 99, Time, false);
    }

    public override void Key(Keys key)
    {
        if (_answered)
        {
            if (key is Keys.Enter or Keys.Space or Keys.Z or Keys.Right) NextQuestion();
            else if (key == Keys.Escape) Game.Go(new MapScene(Game, _stage.No));
            return;
        }
        switch (key)
        {
            case Keys.Up:
                _cursor = (_cursor + _order.Length - 1) % _order.Length;
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Down:
                _cursor = (_cursor + 1) % _order.Length;
                Game.Sfx.Play(Sound.Select);
                break;
            case Keys.Enter:
            case Keys.Space:
            case Keys.Z:
                Choose(_cursor);
                break;
            case Keys.D1 or Keys.NumPad1:
                Choose(0);
                break;
            case Keys.D2 or Keys.NumPad2:
                Choose(1);
                break;
            case Keys.D3 or Keys.NumPad3:
                if (_order.Length > 2) Choose(2);
                break;
            case Keys.Escape:
                Game.Go(new MapScene(Game, _stage.No));
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        if (_answered)
        {
            NextQuestion();
            return;
        }
        for (var i = 0; i < _order.Length; i++)
        {
            var cy = 68 + i * 24;
            if (x >= 40 && x < 380 && y >= cy && y < cy + 20)
            {
                _cursor = i;
                Choose(i);
                return;
            }
        }
    }
}
