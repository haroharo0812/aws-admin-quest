using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AwsQuest.Core.Official;

/// <summary>
/// 公式情報のカタログ。ゲームの台詞・クイズ・管理コンソールが使う「AWS 公式サイトで確かめた事実」を、
/// 出典ページ (docs.aws.amazon.com など) ごとにまとめたもの。
/// 各事実は、出典の本文にそのまま載っている英語の一節 (Anchor) を持つ。
/// 取り直したページに Anchor が見つからなければ「記述が変わった」と判定する。
/// </summary>
public sealed class OfficialCatalog
{
    /// <summary>事前調査で全ページを取得・確認した日。</summary>
    public string CapturedAt { get; set; } = "";

    public List<OfficialSource> Sources { get; set; } = [];

    /// <summary>ドキュメントごとの更新履歴 (Release notes の RSS)。</summary>
    public List<OfficialFeed> Feeds { get; set; } = [];

    /// <summary>AWS の新着情報 (What's New) の RSS。</summary>
    public WhatsNewConfig WhatsNew { get; set; } = new();

    /// <summary>Price List API (認証不要) の東京リージョン (Direct Connect と VPC 関連)。</summary>
    public List<PriceListConfig> PriceLists { get; set; } = [];

    [JsonIgnore]
    public IEnumerable<PriceItem> AllPrices => PriceLists.SelectMany(p => p.Items);

    public PriceItem? Price(string id) => AllPrices.FirstOrDefault(p => p.Id == id);

    [JsonIgnore]
    public IEnumerable<OfficialFact> AllFacts => Sources.SelectMany(s => s.Facts);

    public OfficialSource? Source(string id) => Sources.FirstOrDefault(s => s.Id == id);

    public OfficialSource? SourceOfFact(string key) => Sources.FirstOrDefault(s => s.Facts.Any(f => f.Key == key));

    public OfficialFact? Fact(string key) => AllFacts.FirstOrDefault(f => f.Key == key);

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static OfficialCatalog Parse(string json) =>
        JsonSerializer.Deserialize<OfficialCatalog>(json, Json) ?? throw new InvalidDataException("カタログが空です。");

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    private static OfficialCatalog? _bundled;

    /// <summary>実行ファイルに埋め込んだカタログ (事前調査の結果)。</summary>
    public static OfficialCatalog Bundled => _bundled ??= Parse(ReadResource("official-catalog.json")
        ?? throw new InvalidDataException("埋め込みのカタログが見つかりません。"));

    /// <summary>事前調査のときに取得した本文 (差分表示の基準)。無ければ null。</summary>
    public static string? BundledBaseline(string sourceId) => ReadResource($"baseline/{sourceId}.txt")?.Replace("\r\n", "\n");

    private static string? ReadResource(string name)
    {
        using var s = typeof(OfficialCatalog).Assembly.GetManifestResourceStream(name);
        if (s is null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    public static IEnumerable<string> BundledResourceNames =>
        typeof(OfficialCatalog).Assembly.GetManifestResourceNames();
}

/// <summary>出典ページ 1 つ。</summary>
public sealed class OfficialSource
{
    public string Id { get; set; } = "";
    public string Service { get; set; } = "";
    public Category Category { get; set; }
    public string Title { get; set; } = "";

    /// <summary>人が開くページ (html)。docs.aws.amazon.com は .md 版を取りに行く。</summary>
    public string Url { get; set; } = "";

    /// <summary>事前調査で取った本文 (正規化後) の SHA-256。</summary>
    public string Hash { get; set; } = "";

    public List<OfficialFact> Facts { get; set; } = [];

    /// <summary>取りに行く URL。docs.aws.amazon.com の .html は同じ場所の .md (公式の Markdown 版) に置き換える。</summary>
    [JsonIgnore]
    public string FetchUrl => OfficialText.FetchUrlOf(Url);
}

/// <summary>確かめた事実 1 つ。</summary>
public sealed class OfficialFact
{
    /// <summary>台詞の差し込みにも使う名前 (例: dx.bgp.private.routes)。</summary>
    public string Key { get; set; } = "";

    /// <summary>日本語での説明 (出典の一節が支える内容だけ)。</summary>
    public string Ja { get; set; } = "";

    /// <summary>出典の本文にそのまま載っている英語の一節。</summary>
    public string Anchor { get; set; } = "";

    /// <summary>数値など短い値 (台詞に差し込む)。無ければ null。</summary>
    public string? Value { get; set; }

    /// <summary>値を本文から取り出す正規表現 (グループ 1 が値)。記述が変わっても新しい値を拾えるように。</summary>
    public string? Pattern { get; set; }
}

public enum Category
{
    Overview,
    DirectConnect,
    Network,
    Monitoring,
    Security,
    Build,
    RemoteAccess,
    Cost,
}

public static class CategoryText
{
    public static string Name(Category c) => c switch
    {
        Category.Overview => "全体",
        Category.DirectConnect => "専用線",
        Category.Network => "ネットワーク",
        Category.Monitoring => "監視",
        Category.Security => "セキュリティ",
        Category.Build => "構築",
        Category.RemoteAccess => "iPad 接続",
        _ => "費用",
    };
}

/// <summary>ドキュメントの Release notes (RSS)。</summary>
public sealed class OfficialFeed
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";

    /// <summary>事前調査の時点で一番新しかった項目の日付 (yyyy-MM-dd)。</summary>
    public string BaselineLatest { get; set; } = "";

    /// <summary>事前調査の時点の新しい順の項目 (控え)。</summary>
    public List<FeedItem> Items { get; set; } = [];
}

public sealed record FeedItem(string Date, string Title, string Link);

public sealed class WhatsNewConfig
{
    public string Url { get; set; } = "https://aws.amazon.com/about-aws/whats-new/recent/feed/";

    /// <summary>この基盤に関係する新着だけを拾うための語 (題名と本文の先頭で照合)。</summary>
    public List<string> Keywords { get; set; } = [];

    public List<FeedItem> Items { get; set; } = [];
}

public sealed class PriceListConfig
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Publication { get; set; } = "";
    public List<PriceItem> Items { get; set; } = [];
}

/// <summary>追いかける料金 1 行 (usageType と、説明に含まれる語で照合。段階料金は最初の段)。</summary>
public sealed class PriceItem
{
    public string Id { get; set; } = "";
    public string UsageType { get; set; } = "";

    /// <summary>同じ usageType が複数あるとき、PriceDescription に含まれる語で選ぶ。</summary>
    public string? Match { get; set; }
    public string Ja { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Price { get; set; }
}
