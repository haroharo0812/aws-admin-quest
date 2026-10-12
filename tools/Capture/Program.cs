using System.Text;
using AwsQuest.Core.Official;

// 事前調査の取り込み。カタログの全出典・更新履歴・料金表を取り直して、
// src\AwsQuest.Core\Data の控え (baseline\*.txt とカタログのハッシュ) を作り直す。
Console.OutputEncoding = Encoding.UTF8;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
var data = Path.Combine(root, "src", "AwsQuest.Core", "Data");
if (args.Length > 1 && args[1] == "--verify")
{
    // 埋め込みの控えと、いまの公式サイトを比べる (控えを作った直後なら全部「変化なし」になるはず)
    using var h = OfficialVerifier.CreateClient();
    var v = new OfficialVerifier(OfficialCatalog.Bundled, OfficialState.InMemory(), OfficialVerifier.HttpFetch(h));
    var rep = await v.RunAsync();
    foreach (var s in rep.Sources.Where(x => x.Status != SourceStatus.Same))
        Console.WriteLine($"  {StatusText.Name(s.Status)} {s.Source.Id} +{s.Added}/-{s.Removed} {s.Error}");
    Console.WriteLine($"変化なし {rep.Count(SourceStatus.Same)} / 本文に変化 {rep.Count(SourceStatus.TextChanged)} / 要確認 {rep.Count(SourceStatus.FactChanged)} / 失敗 {rep.Count(SourceStatus.Failed)}・更新履歴の新着 {rep.FreshFeedItems}");
    File.WriteAllText(Path.Combine(Path.GetTempPath(), "aws-verify.html"), ReportWriter.Report(rep, OfficialCatalog.Bundled), new UTF8Encoding(false));
    return 0;
}
var catalog = OfficialCatalog.Parse(File.ReadAllText(Path.Combine(data, "official-catalog.json")));
if (args.Length > 1 && args[1] == "--fresh" && Directory.Exists(Path.Combine(data, "baseline")))
    foreach (var f in Directory.GetFiles(Path.Combine(data, "baseline"), "*.txt")) File.Delete(f);
catalog.CapturedAt = DateTime.Now.ToString("yyyy-MM-dd");
using var http = OfficialVerifier.CreateClient();
var r = await Capture.RunAsync(catalog, OfficialVerifier.HttpFetch(http), data, Console.WriteLine);
Console.WriteLine($"出典 {r.Sources} ページ・事実 {r.Facts} 件・問題 {r.Problems.Count} 件");
foreach (var p in r.Problems) Console.WriteLine("  問題: " + p);
File.WriteAllLines(Path.Combine(root, "tools", "Capture", "last-problems.txt"), r.Problems, new UTF8Encoding(false));
return r.Problems.Count == 0 ? 0 : 1;
