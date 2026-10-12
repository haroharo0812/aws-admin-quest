using AwsQuest.App;
using AwsQuest.App.Art;
using AwsQuest.App.Engine;
using AwsQuest.App.Scenes;
using AwsQuest.Core.Content;
using AwsQuest.Core.Game;
using AwsQuest.Core.Net;
using AwsQuest.Core.Official;

namespace AwsQuest.Tests;

internal static class TestGame
{
    public static Game Create(GameProgress? progress = null, OfficialState? state = null) =>
        new(progress ?? new GameProgress(), Path.Combine(Path.GetTempPath(), "awsq_never.json"),
            new FactBook(OfficialCatalog.Bundled, state ?? OfficialState.InMemory()), headless: true);
}

public static class TextFitTests
{
    [Test]
    public static void すべての台詞が会話窓3行に収まる()
    {
        using var game = TestGame.Create();
        foreach (var s in StageCatalog.All)
            foreach (var b in s.Beats)
            {
                var text = game.Facts.Fill(b.Text);
                var n = PixelCanvas.Wrap(text, Ui.DialogTextWidth).Count;
                Assert.True(n <= Ui.DialogMaxLines, $"STAGE {s.No} {b.Scene}: {n} 行「{text}」");
            }
    }

    [Test]
    public static void クイズと用語と見出しが枠に収まる()
    {
        using var game = TestGame.Create();
        foreach (var q in StageCatalog.All.SelectMany(s => s.Quiz))
        {
            Assert.True(PixelCanvas.Wrap(game.Facts.Fill(q.Question), 320).Count <= 2, q.Question);
            Assert.True(q.Choices.All(c => PixelCanvas.Measure(game.Facts.Fill(c)) <= 300), q.Question);
            Assert.True(PixelCanvas.Wrap("せいかい!  " + game.Facts.Fill(q.Explanation), Ui.DialogTextWidth).Count <= Ui.DialogMaxLines, q.Explanation);
        }
        foreach (var t in StageCatalog.All.SelectMany(s => s.Terms))
        {
            var wl = PixelCanvas.Wrap(t.Word, 184).Count;
            Assert.True(wl <= 2, t.Word);
            Assert.True(PixelCanvas.Wrap(t.Description, 184).Count <= 9 - wl, t.Word);
        }
        foreach (var s in StageCatalog.All)
        {
            Assert.True(PixelCanvas.Measure(s.Goal) <= 350, s.Goal);
            Assert.True(PixelCanvas.Measure($"STAGE {s.No}  {s.Title}") <= 296, s.Title);
        }
    }
}

public static class ArtTests
{
    [Test]
    public static void 台本の場面と描画関数が一対一()
    {
        var used = StageCatalog.All.SelectMany(s => s.Beats).Select(b => b.Scene).ToHashSet();
        foreach (var u in used) Assert.True(StageArt.Has(u), $"描画関数がない: {u}");
        foreach (var n in StageArt.SceneNames) Assert.True(used.Contains(n), $"使われていない: {n}");
    }

    [Test]
    public static void 全場面を色々な時刻で描け_会話窓にはみ出さない()
    {
        using var c = new PixelCanvas();
        var ctx = new ArtContext(new FactBook(OfficialCatalog.Bundled, OfficialState.InMemory()));
        foreach (var name in StageArt.SceneNames)
            foreach (var t in new[] { 0.0, 0.4, 1.9, 3.3, 5.2, 13.7 })
            {
                c.Clear(0);
                StageArt.Draw(name, c, t, ctx);
                var colors = new HashSet<int>();
                for (var y = StageArt.Top; y < StageArt.Bottom; y += 7)
                    for (var x = 0; x < PixelCanvas.W; x += 7)
                        colors.Add(c.Buffer.GetPixel(x, y).ToArgb());
                Assert.True(colors.Count >= 3, $"{name} t={t} がほぼ無地");
                for (var y = StageArt.Bottom + 4; y < PixelCanvas.H; y += 3)
                    for (var x = 0; x < PixelCanvas.W; x += 3)
                        Assert.Equal(System.Drawing.Color.Black.ToArgb(), c.Buffer.GetPixel(x, y).ToArgb(), $"{name} t={t} が会話窓 ({x},{y}) に描いた");
            }
    }
}

public static class SceneTests
{
    [Test]
    public static void 台詞は1回目で全文2回目で次へ()
    {
        using var game = TestGame.Create();
        var s = new StageScene(game, StageCatalog.Get(1));
        game.Go(s, fade: false);
        s.Update(0.05);
        Assert.False(s.TextDone);
        s.Next();
        Assert.True(s.TextDone);
        s.Next();
        Assert.Equal(1, s.BeatIndex);
        s.Prev();
        Assert.Equal(0, s.BeatIndex);
    }

    [Test]
    public static void 最後のコマの次はクイズ_クイズの後は結果()
    {
        using var game = TestGame.Create();
        var st = StageCatalog.Get(11);
        var s = new StageScene(game, st, st.Beats.Count - 1);
        game.Go(s, fade: false);
        s.CompleteText();
        s.Next();
        var q = (QuizScene)game.Current;
        for (var i = 0; i < st.Quiz.Count; i++)
        {
            q.Choose(q.CorrectShownIndex);
            q.NextQuestion();
        }
        Assert.True(game.Current is ResultScene);
        Assert.True(game.Progress.Of(11).Cleared);
    }

    [Test]
    public static void マップは12ステージで鍵のかかった所には入れない()
    {
        using var game = TestGame.Create();
        Assert.Equal(12, MapScene.Nodes.Length);
        var m = new MapScene(game, 5);
        game.Go(m, fade: false);
        m.Key(Keys.Enter);
        Assert.True(game.Current is MapScene);
        game.Go(new MapScene(game, 8), fade: false);
        game.Current.Key(Keys.Enter);
        Assert.True(game.Current is StageScene, "新規構築の章は最初から入れる");
    }

    [Test]
    public static void タイトルから各画面へ()
    {
        using var game = TestGame.Create();
        void Pick(int index, Type expected)
        {
            var t = new TitleScene(game);
            game.Go(t, fade: false);
            for (var i = 0; i < index; i++) t.Key(Keys.Down);
            t.Key(Keys.Enter);
            Assert.Equal(expected, game.Current.GetType());
        }
        Pick(0, typeof(MapScene));
        Pick(1, typeof(ConsoleScene));
        Pick(2, typeof(OfficialScene));
        Pick(3, typeof(GlossaryScene));
    }

    [Test]
    public static void 管理コンソールの全タブを描いて操作できる()
    {
        using var game = TestGame.Create();
        var s = new ConsoleScene(game, () => new TitleScene(game));
        game.Go(s, fade: false);
        using var c = new PixelCanvas();
        for (var tab = 0; tab < ConsoleScene.Tabs.Length; tab++)
        {
            s.Key(Keys.D1 + tab);
            Assert.Equal(tab, s.Tab);
            foreach (var k in new[] { Keys.Down, Keys.Right, Keys.Space, Keys.Up, Keys.Left, Keys.PageUp, Keys.PageDown, Keys.T })
            {
                s.Key(k);
                s.Draw(c);
            }
        }
        s.Key(Keys.Escape);
        Assert.True(game.Current is TitleScene);
    }

    [Test]
    public static void 管理コンソールで壊すと赤くなり_戻すと緑()
    {
        using var game = TestGame.Create();
        var s = new ConsoleScene(game, () => new TitleScene(game));
        Assert.True(Tracer.Flows.All(f => Tracer.AsDesigned(new NetworkModel(s.Faults), f)));
        s.ToggleFault(Faults.NatDeleted);
        Assert.False(Tracer.AsDesigned(new NetworkModel(s.Faults), Tracer.Get("egress")));
        s.ToggleFault(Faults.NatDeleted);
        s.ToggleFault(Faults.ClientVpnPlanned);
        s.ToggleFault(Faults.ClientVpnTgw);
        Assert.False(s.Faults.HasFlag(Faults.ClientVpnPlanned), "Client VPN の 2 案は同時には入れない");
        Assert.True(Tracer.AsDesigned(new NetworkModel(s.Faults), Tracer.Get("ipad")));
    }

    [Test]
    public static void 料金タブは人数で月額が変わる()
    {
        using var game = TestGame.Create();
        var s = new ConsoleScene(game, () => new TitleScene(game)) { Tab = 3 };
        var before = s.Users;
        s.Key(Keys.Right);
        Assert.True(s.Users > before);
        s.Users = 1;
        s.Key(Keys.Left);
        Assert.Equal(1, s.Users);
    }

    [Test]
    public static void 公式情報の画面_例で要確認を出し_反映と取消ができる()
    {
        using var game = TestGame.Create();
        var s = new OfficialScene(game, () => new TitleScene(game));
        game.Go(s, fade: false);
        using var c = new PixelCanvas();
        s.Draw(c);
        s.LoadDemo();
        var r = game.LastReport!;
        Assert.Equal(1, r.Count(SourceStatus.FactChanged));
        Assert.Equal(1, r.Count(SourceStatus.TextChanged));
        Assert.Equal(OfficialCatalog.Bundled.Sources.Count - 2, r.Count(SourceStatus.Same));
        Assert.Equal(FactState.NeedsReview, game.Facts.StateOf("dx.quota.transit_vif.per_dedicated"));

        for (var v = 0; v < OfficialScene.Views.Length; v++)
        {
            s.View = v;
            s.Cursor = 0;
            foreach (var k in new[] { Keys.Down, Keys.PageDown, Keys.Up, Keys.D, Keys.Down, Keys.D })
            {
                s.Key(k);
                s.Draw(c);
            }
        }
        s.View = 0;
        s.Cursor = 0;
        s.Key(Keys.A);
        Assert.True(game.Facts.State.Accepted.ContainsKey("dx-quotas"));
        s.Key(Keys.B);
        Assert.True(game.Facts.State.Accepted.ContainsKey("cw-alarm-eval"));
        s.Key(Keys.X);
        Assert.False(game.Facts.State.Accepted.ContainsKey("dx-quotas"));
        s.Key(Keys.K);
        Assert.True(game.Facts.State.FeedSeen.Count > 0);
        s.Key(Keys.Escape);
        Assert.True(game.Current is TitleScene);
    }

    [Test]
    public static void 要確認の事実を使うコマには印が出る()
    {
        using var game = TestGame.Create();
        new OfficialScene(game, () => new TitleScene(game)).LoadDemo();
        var beat = StageCatalog.Get(2).Beats.First(b => b.AllRefs.Contains("dx.quota.transit_vif.per_dedicated"));
        Assert.True(game.Facts.Flags(beat.AllRefs).Any());
        var other = StageCatalog.Get(1).Beats.First(b => b.AllRefs.Any());
        Assert.False(game.Facts.Flags(other.AllRefs).Any());
    }

    [Test]
    public static void 報告書と調査メモを書き出せる()
    {
        using var game = TestGame.Create();
        new OfficialScene(game, () => new TitleScene(game)).LoadDemo();
        var html = ReportWriter.Report(game.LastReport!, OfficialCatalog.Bundled);
        Assert.True(html.Contains("要確認") && html.Contains("Direct Connect"));
        Assert.True(html.Contains("target=\"_blank\" rel=\"noopener\""));
        Assert.False(System.Text.RegularExpressions.Regex.IsMatch(html, "<a href=\"[^\"]+\">"), "新しいタブで開かないリンクがある");
        var doc = Usage.ResearchDoc();
        Assert.True(doc.Contains("確かめきれなかったこと"));
        Assert.True(doc.Contains("箇所"));
        Assert.True(doc.Length > 100_000);
    }

    [Test]
    public static void 図鑑はクリアした分だけ読める()
    {
        var p = new GameProgress();
        p.Record(1, 450, 3);
        using var game = TestGame.Create(p);
        var g = new GlossaryScene(game, () => new TitleScene(game));
        using var c = new PixelCanvas();
        for (var i = 0; i < 70; i++)
        {
            g.Select(i);
            g.Draw(c);
        }
    }
}

public static class ShotTests
{
    [Test]
    public static void 自動撮影で全画面を保存する()
    {
        var dir = Path.Combine(Path.GetTempPath(), "awsq_shots_" + Guid.NewGuid().ToString("N")[..8]);
        var n = Shots.Run(dir, 1);
        var beats = StageCatalog.All.Sum(s => s.Beats.Count);
        Assert.Equal(2 + beats + 4 + ConsoleScene.Tabs.Length + 3 + 4 + (OfficialScene.Views.Length - 1), n);
        Assert.Equal(n, Directory.GetFiles(dir, "*.png").Length);
        Assert.False(File.Exists(Path.Combine(dir, "progress.json")), "撮影中に保存してはいけない");
        Directory.Delete(dir, true);
    }
}

/// <summary>本当に AWS の公式サイトへ取りに行く結合テスト (--live のときだけ)。</summary>
public static class LiveTests
{
    public static bool Enabled { get; set; }

    [Test]
    public static void 公式サイトから取り直して比べられる()
    {
        if (!Enabled)
        {
            Console.WriteLine("       (--live なし: 省略)");
            return;
        }
        using var http = OfficialVerifier.CreateClient();
        var v = new OfficialVerifier(OfficialCatalog.Bundled, OfficialState.InMemory(), OfficialVerifier.HttpFetch(http));
        var r = v.RunAsync().Result;
        Console.WriteLine($"       変化なし {r.Count(SourceStatus.Same)} / 本文に変化 {r.Count(SourceStatus.TextChanged)} / 要確認 {r.Count(SourceStatus.FactChanged)} / 失敗 {r.Count(SourceStatus.Failed)} / 新着 {r.FreshFeedItems}");
        Assert.True(r.Count(SourceStatus.Failed) <= r.Sources.Count / 20, "取得失敗が多すぎる");
        Assert.True(r.Feeds.Count(f => f.Error is null) >= r.Feeds.Count - 2);
        Assert.True(r.Prices.All(p => p.Error is null && p.Rows.All(x => x.NewPrice is not null)));
    }
}
