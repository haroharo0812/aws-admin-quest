using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using AwsQuest.App.Engine;
using AwsQuest.App.Scenes;
using AwsQuest.Core.Content;
using AwsQuest.Core.Game;
using AwsQuest.Core.Net;
using AwsQuest.Core.Official;

namespace AwsQuest.App;

/// <summary>
/// 画面を自動で描いて PNG に保存する (--shots &lt;フォルダ&gt;)。窓は開かず、ネットワークも使わない。
/// 全ステージの全コマ + タイトル・マップ・クイズ・結果・図鑑・管理コンソール全タブ・公式情報の確認 (例)。
/// </summary>
public static class Shots
{
    public static void SaveScaled(Bitmap src, string path, int scale)
    {
        using var big = new Bitmap(src.Width * scale, src.Height * scale, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(big))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(src, 0, 0, big.Width, big.Height);
        }
        big.Save(path, ImageFormat.Png);
    }

    public static int Run(string dir, int scale = 2)
    {
        Directory.CreateDirectory(dir);
        var progress = new GameProgress();
        progress.Record(1, 450, 3);
        progress.Record(2, 350, 2);
        progress.Record(3, 300, 2);
        progress.Record(4, 450, 3);
        var facts = new FactBook(OfficialCatalog.Bundled, OfficialState.InMemory());
        using var game = new Game(progress, Path.Combine(dir, "progress.json"), facts, headless: true);
        using var canvas = new PixelCanvas();
        var n = 0;

        void Shot(string name, Scene scene, double time = 1.0)
        {
            scene.Time = time;
            game.Go(scene, fade: false);
            game.Draw(canvas);
            SaveScaled(canvas.Buffer, Path.Combine(dir, name + ".png"), scale);
            n++;
        }

        Shot("00_title", new TitleScene(game));
        Shot("01_map", new MapScene(game, 5), 0.5);

        foreach (var stage in StageCatalog.All)
        {
            for (var b = 0; b < stage.Beats.Count; b++)
            {
                var s = new StageScene(game, stage, b) { ArtTime = 4.5 };
                s.CompleteText();
                Shot($"s{stage.No:00}_{b + 1:00}_{stage.Beats[b].Scene}", s, 4.5);
            }
        }

        var quiz = new QuizScene(game, StageCatalog.Get(2));
        Shot("90_quiz", quiz, 0.4);
        quiz.Choose(quiz.CorrectShownIndex);
        quiz.Update(3);
        Shot("91_quiz_correct", quiz, 1.0);
        Shot("92_result", new ResultScene(game, StageCatalog.Get(4), [1, 1, 2]), 3.0);
        var glossary = new GlossaryScene(game, () => new TitleScene(game));
        glossary.Select(8);
        Shot("93_glossary", glossary);

        var console = new ConsoleScene(game, () => new TitleScene(game));
        for (var i = 0; i < ConsoleScene.Tabs.Length; i++)
        {
            console.Tab = i;
            Shot($"95_console_{i}_{ConsoleScene.Tabs[i].Replace(" ", "")}", console);
        }
        console.Tab = 0;
        console.FlowIndex = 2;
        console.ToggleFault(Faults.DxDown);
        Shot("95_console_0b_専用線断", console);
        console.ToggleFault(Faults.DxDown);
        console.FlowIndex = Tracer.Flows.ToList().FindIndex(f => f.Id == "ipad");
        console.ToggleFault(Faults.ClientVpnTgw);
        Shot("95_console_0c_iPad_TGW案", console);
        console.Tab = 2;
        console.OptionIndex = 7;
        Shot("95_console_2b_iPad_WorkSpaces", console);

        var official = new OfficialScene(game, () => new TitleScene(game));
        Shot("96_official_0_before", official);
        official.LoadDemo();
        Shot("96_official_1_result", official);
        official.Cursor = 1;
        Shot("96_official_2_textchanged", official);
        official.Cursor = 0;
        official.ShowDiff = true;
        Shot("96_official_3_diff", official);
        official.ShowDiff = false;
        for (var v = 1; v < OfficialScene.Views.Length; v++)
        {
            official.View = v;
            official.Cursor = 0;
            Shot($"96_official_{3 + v}_{OfficialScene.Views[v].Replace(" ", "").Replace("'", "")}", official);
        }
        return n;
    }
}
