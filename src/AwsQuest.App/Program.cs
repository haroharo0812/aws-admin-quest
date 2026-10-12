using System.Text;
using AwsQuest.App.Engine;
using AwsQuest.Core.Game;
using AwsQuest.Core.Official;

namespace AwsQuest.App;

internal static class Program
{
    /// <summary>
    /// 起動。引数:
    ///   --shots &lt;フォルダ&gt;        全画面を PNG に書き出して終了 (窓は開かず、ネットワークも使わない)
    ///   --verify &lt;報告書.html&gt;    公式サイトと比べて報告書を書き出す (反映はしない)。要確認・失敗があれば終了コード 1
    ///   --research &lt;調査メモ.html&gt; 事前調査の一覧 (出典・事実・一節) を書き出す
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var shots = Array.IndexOf(args, "--shots");
        if (shots >= 0 && shots + 1 < args.Length)
        {
            Shots.Run(Path.GetFullPath(args[shots + 1]));
            return 0;
        }

        var verify = Array.IndexOf(args, "--verify");
        if (verify >= 0 && verify + 1 < args.Length)
            return VerifyToFile(Path.GetFullPath(args[verify + 1]));

        var research = Array.IndexOf(args, "--research");
        if (research >= 0 && research + 1 < args.Length)
        {
            File.WriteAllText(Path.GetFullPath(args[research + 1]), Usage.ResearchDoc(), new UTF8Encoding(false));
            return 0;
        }

        var progressPath = GameProgress.DefaultPath;
        var facts = new FactBook(OfficialCatalog.Bundled, OfficialState.Load(OfficialState.DefaultFolder));
        using var game = new Game(GameProgress.Load(progressPath), progressPath, facts);
        Application.Run(new GameForm(game));
        return 0;
    }

    /// <summary>コマンドラインからの確認 (タスク スケジューラーで定期的に回す用)。保存済みの反映結果を基準にする。</summary>
    private static int VerifyToFile(string path)
    {
        var state = OfficialState.Load(OfficialState.DefaultFolder);
        using var http = OfficialVerifier.CreateClient();
        var v = new OfficialVerifier(OfficialCatalog.Bundled, state, OfficialVerifier.HttpFetch(http));
        var report = v.RunAsync().GetAwaiter().GetResult();
        state.Record(report);
        state.Save();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, ReportWriter.Report(report, OfficialCatalog.Bundled), new UTF8Encoding(false));
        return report.Count(SourceStatus.FactChanged) + report.Count(SourceStatus.Failed) == 0 ? 0 : 1;
    }
}
