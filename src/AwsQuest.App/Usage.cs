using AwsQuest.Core.Content;
using AwsQuest.Core.Official;
using AwsQuest.Core.Plan;

namespace AwsQuest.App;

/// <summary>カタログの事実を、台詞・クイズ・管理コンソールのどこで使っているか。</summary>
public static class Usage
{
    public static IEnumerable<string> AllKeys()
    {
        foreach (var s in StageCatalog.All)
        {
            foreach (var b in s.Beats) foreach (var k in b.AllRefs) yield return k;
            foreach (var q in s.Quiz)
            {
                foreach (var k in q.Refs ?? []) yield return k;
                foreach (var k in FactBook.KeysIn(q.Question + string.Join(" ", q.Choices) + q.Explanation)) yield return k;
            }
        }
        foreach (var o in Plans.Remote) foreach (var k in o.Keys) yield return k;
        foreach (var w in Plans.Watch) foreach (var k in w.Keys) yield return k;
    }

    public static Dictionary<string, int> Count() =>
        AllKeys().GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>事前調査の一覧 (docs/調査メモ.html)。どの事実を台詞・クイズ・コンソールで何か所使っているかも載せる。</summary>
    public static string ResearchDoc()
    {
        using var s = typeof(OfficialCatalog).Assembly.GetManifestResourceStream("unverified.json");
        var notes = s is null ? [] : System.Text.Json.JsonSerializer.Deserialize<List<string>>(s) ?? [];
        return ReportWriter.CatalogDoc(OfficialCatalog.Bundled, Count(), notes);
    }
}
