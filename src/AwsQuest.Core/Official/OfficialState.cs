using System.Text;
using System.Text.Json;

namespace AwsQuest.Core.Official;

/// <summary>
/// 利用者が「反映」した結果。%APPDATA%\AwsAdminQuest\official に置く。
/// state.json (確認の記録と反映した値) と text\&lt;出典ID&gt;.txt (反映した本文 = 次の差分の基準)。
/// 何も反映していなければ、埋め込みの事前調査の結果がそのまま基準になる。
/// </summary>
public sealed class OfficialState
{
    public Dictionary<string, AcceptedSource> Accepted { get; set; } = [];

    /// <summary>最後に確認したときの結果 (出典ごと)。</summary>
    public Dictionary<string, CheckRecord> Checks { get; set; } = [];

    public DateTime? LastCheck { get; set; }

    /// <summary>Release notes ごとに「ここまで読んだ」日付。</summary>
    public Dictionary<string, string> FeedSeen { get; set; } = [];

    /// <summary>What's New を「ここまで読んだ」日付。</summary>
    public string WhatsNewSeen { get; set; } = "";

    /// <summary>反映した料金 (料金の Id → 単価)。</summary>
    public Dictionary<string, decimal> Prices { get; set; } = [];

    /// <summary>反映した料金表の公開日 (料金表の名前 → 公開日)。</summary>
    public Dictionary<string, string> PricePublication { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public string? Folder { get; private set; }

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AwsAdminQuest", "official");

    public static OfficialState Load(string folder)
    {
        OfficialState s;
        try
        {
            var path = Path.Combine(folder, "state.json");
            s = File.Exists(path) ? JsonSerializer.Deserialize<OfficialState>(File.ReadAllText(path), OfficialCatalog.Json) ?? new() : new();
        }
        catch (Exception)
        {
            s = new OfficialState();
        }
        s.Folder = folder;
        return s;
    }

    /// <summary>保存先を持たない (テスト・自動撮影用)。</summary>
    public static OfficialState InMemory() => new();

    public void Save()
    {
        if (Folder is null) return;
        Directory.CreateDirectory(Folder);
        var tmp = Path.Combine(Folder, "state.json.tmp");
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, OfficialCatalog.Json), new UTF8Encoding(false));
        File.Move(tmp, Path.Combine(Folder, "state.json"), overwrite: true);
    }

    private readonly Dictionary<string, string> _memoryTexts = [];

    /// <summary>差分の基準にする本文 (反映したもの → 埋め込みの事前調査の本文)。</summary>
    public string? BaselineText(string sourceId)
    {
        if (_memoryTexts.TryGetValue(sourceId, out var m)) return m;
        if (Folder is not null)
        {
            var p = Path.Combine(Folder, "text", sourceId + ".txt");
            if (File.Exists(p)) return File.ReadAllText(p);
        }
        return OfficialCatalog.BundledBaseline(sourceId);
    }

    /// <summary>いまの単価 (反映した値 → 事前調査の値)。</summary>
    public decimal PriceOf(PriceItem item) => Prices.TryGetValue(item.Id, out var p) ? p : item.Price;

    public string BaselineHash(OfficialSource s) => Accepted.TryGetValue(s.Id, out var a) ? a.Hash : s.Hash;

    /// <summary>取り直した本文を新しい基準として受け入れる。</summary>
    public void Accept(SourceResult r)
    {
        if (r.NewText is null) return;
        var acc = new AcceptedSource { Hash = r.NewHash, AcceptedAt = DateTime.Now };
        foreach (var fc in r.Facts)
        {
            if (fc.Found || fc.Extracted is not null) acc.Values[fc.Fact.Key] = fc.Extracted ?? fc.Known ?? "";
            if (!fc.Found) acc.Missing.Add(fc.Fact.Key);
        }
        Accepted[r.Source.Id] = acc;
        if (Folder is null) _memoryTexts[r.Source.Id] = r.NewText;
        else
        {
            var dir = Path.Combine(Folder, "text");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, r.Source.Id + ".txt"), r.NewText, new UTF8Encoding(false));
        }
        if (Checks.TryGetValue(r.Source.Id, out var rec))
        {
            rec.Status = acc.Missing.Count == 0 ? SourceStatus.Same : SourceStatus.FactChanged;
            rec.Accepted = true;
        }
    }

    /// <summary>反映を取り消して、事前調査の基準に戻す。</summary>
    public void Revert(string sourceId)
    {
        Accepted.Remove(sourceId);
        _memoryTexts.Remove(sourceId);
        Checks.Remove(sourceId);
        if (Folder is not null)
        {
            var p = Path.Combine(Folder, "text", sourceId + ".txt");
            if (File.Exists(p)) File.Delete(p);
        }
    }

    /// <summary>確認の結果を記録する (反映はしない)。</summary>
    public void Record(VerifyReport report)
    {
        LastCheck = report.FinishedAt;
        foreach (var r in report.Sources)
        {
            Checks[r.Source.Id] = new CheckRecord
            {
                Status = r.Status,
                CheckedAt = report.FinishedAt,
                Hash = r.NewHash,
                Missing = [.. r.Facts.Where(f => !f.Found).Select(f => f.Fact.Key)],
                Changed = r.Facts.Where(f => f.ValueChanged).ToDictionary(f => f.Fact.Key, f => f.Extracted ?? ""),
                Error = r.Error,
                Added = r.Added,
                Removed = r.Removed,
            };
        }
    }

    public void MarkFeedsSeen(VerifyReport report)
    {
        foreach (var f in report.Feeds.Where(f => f.Error is null && f.Entries.Count > 0))
            FeedSeen[f.Feed.Id] = f.Entries[0].Date;
        if (report.WhatsNew is { Error: null, Entries.Count: > 0 } w) WhatsNewSeen = w.Entries[0].Date;
    }

    public void AcceptPrices(PriceResult p)
    {
        if (p.Error is not null) return;
        PricePublication[p.List.Name] = p.Publication;
        foreach (var r in p.Rows.Where(r => r.NewPrice is not null)) Prices[r.Item.Id] = r.NewPrice!.Value;
    }
}

public sealed class AcceptedSource
{
    public string Hash { get; set; } = "";
    public DateTime AcceptedAt { get; set; }

    /// <summary>反映した時点の値 (Pattern で取り出せたもの、または変わらなかったもの)。</summary>
    public Dictionary<string, string> Values { get; set; } = [];

    /// <summary>反映した本文に一節が見つからなかった事実 (内容を人が確かめる必要がある)。</summary>
    public List<string> Missing { get; set; } = [];
}

public sealed class CheckRecord
{
    public SourceStatus Status { get; set; }
    public DateTime CheckedAt { get; set; }
    public string Hash { get; set; } = "";
    public List<string> Missing { get; set; } = [];
    public Dictionary<string, string> Changed { get; set; } = [];
    public string? Error { get; set; }
    public int Added { get; set; }
    public int Removed { get; set; }
    public bool Accepted { get; set; }
}
