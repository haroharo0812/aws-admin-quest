using System.Text.RegularExpressions;

namespace AwsQuest.Core.Official;

public enum FactState
{
    /// <summary>事前調査で確かめたまま (または反映して一節も確認できた)。</summary>
    Verified,

    /// <summary>最後の確認で値が変わっていた、または反映して新しい値になった。</summary>
    Updated,

    /// <summary>公式の記述が見つからなくなった (人が確かめる)。</summary>
    NeedsReview,
}

/// <summary>
/// ゲーム側から見た「いまの事実」。カタログの値に、利用者が反映した値を重ねる。
/// 台詞の {key} を値に置き換え、変わった・見つからない事実には印を付ける。
/// </summary>
public sealed partial class FactBook(OfficialCatalog catalog, OfficialState state)
{
    public const string Missing = "(未確認)";

    public OfficialCatalog Catalog { get; } = catalog;
    public OfficialState State { get; } = state;

    /// <summary>{price.&lt;Id&gt;} は料金 (USD) を差し込む。</summary>
    public const string PricePrefix = "price.";

    /// <summary>カタログそのものの値 ({catalog.date} = 調査日 など)。</summary>
    private string? CatalogValue(string key) => key switch
    {
        "catalog.date" => Catalog.CapturedAt,
        "catalog.sources" => Catalog.Sources.Count.ToString("N0"),
        "catalog.facts" => Catalog.AllFacts.Count().ToString("N0"),
        "catalog.feeds" => Catalog.Feeds.Count.ToString("N0"),
        _ => null,
    };

    public bool Knows(string key) => CatalogValue(key) is not null || (key.StartsWith(PricePrefix, StringComparison.Ordinal)
        ? Catalog.Price(key[PricePrefix.Length..]) is not null
        : Catalog.Fact(key) is not null);

    public string Value(string key)
    {
        if (CatalogValue(key) is { } cv) return cv;
        if (key.StartsWith(PricePrefix, StringComparison.Ordinal))
        {
            var item = Catalog.Price(key[PricePrefix.Length..]);
            return item is null ? Missing : State.PriceOf(item).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
        var src = Catalog.SourceOfFact(key);
        if (src is null) return Missing;
        if (State.Accepted.TryGetValue(src.Id, out var acc) && acc.Values.TryGetValue(key, out var v) && v.Length > 0) return v;
        return Catalog.Fact(key)?.Value ?? Missing;
    }

    public FactState StateOf(string key)
    {
        if (CatalogValue(key) is not null) return FactState.Verified;
        if (key.StartsWith(PricePrefix, StringComparison.Ordinal))
        {
            var item = Catalog.Price(key[PricePrefix.Length..]);
            return item is null ? FactState.NeedsReview : State.Prices.TryGetValue(item.Id, out var p) && p != item.Price ? FactState.Updated : FactState.Verified;
        }
        var src = Catalog.SourceOfFact(key);
        if (src is null) return FactState.NeedsReview;
        var acc = State.Accepted.GetValueOrDefault(src.Id);
        var chk = State.Checks.GetValueOrDefault(src.Id);
        // 最後の確認のほうが新しく、まだ反映していないなら、確認の結果を見せる
        if (chk is not null && !chk.Accepted && (acc is null || chk.CheckedAt > acc.AcceptedAt))
        {
            if (chk.Missing.Contains(key)) return FactState.NeedsReview;
            if (chk.Changed.ContainsKey(key)) return FactState.Updated;
        }
        if (acc is not null)
        {
            if (acc.Missing.Contains(key)) return FactState.NeedsReview;
            var orig = Catalog.Fact(key)?.Value;
            if (acc.Values.TryGetValue(key, out var v) && orig is not null && v != orig) return FactState.Updated;
        }
        return FactState.Verified;
    }

    /// <summary>{key} を値に置き換える。カタログに無い名前はそのまま残す (テストで検出する)。</summary>
    public string Fill(string text) =>
        Placeholder().Replace(text, m => Knows(m.Groups[1].Value) ? Value(m.Groups[1].Value) : m.Value);

    public static IEnumerable<string> KeysIn(string text) => Placeholder().Matches(text).Select(m => m.Groups[1].Value);

    /// <summary>台詞・説明が使っている事実のうち、確かめ直しが要るもの。</summary>
    public IEnumerable<string> Flags(IEnumerable<string> keys) => keys.Where(k => StateOf(k) != FactState.Verified);

    public int CountNeedsReview => Catalog.AllFacts.Count(f => StateOf(f.Key) == FactState.NeedsReview);

    public int CountUpdated => Catalog.AllFacts.Count(f => StateOf(f.Key) == FactState.Updated);

    [GeneratedRegex(@"\{([a-z0-9][A-Za-z0-9_.\-]*)\}")]
    private static partial Regex Placeholder();
}
