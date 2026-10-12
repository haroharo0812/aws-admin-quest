using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AwsQuest.Core.Official;

/// <summary>RSS 2.0 の項目 (Release notes と What's New の両方で使う)。</summary>
public sealed record RssEntry(DateTime Published, string Title, string Link, string Summary, string Guid)
{
    public string Date => Published == DateTime.MinValue ? "" : Published.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public static partial class RssParser
{
    /// <summary>新しい順に並べて返す。日付の読めない項目は最後。</summary>
    public static List<RssEntry> Parse(string xml)
    {
        var doc = XDocument.Parse(xml);
        var list = new List<RssEntry>();
        foreach (var item in doc.Descendants("item"))
        {
            var pub = (string?)item.Element("pubDate") ?? "";
            DateTime.TryParse(pub, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var when);
            list.Add(new RssEntry(
                when,
                Clean((string?)item.Element("title") ?? ""),
                ((string?)item.Element("link") ?? "").Trim(),
                Clean(StripTags((string?)item.Element("description") ?? "")),
                ((string?)item.Element("guid") ?? "").Trim()));
        }
        return [.. list.OrderByDescending(e => e.Published)];
    }

    /// <summary>基準日 (yyyy-MM-dd) より新しい項目。基準日の当日分は「既知」とみなす。</summary>
    public static List<RssEntry> NewerThan(IEnumerable<RssEntry> entries, string baselineDate)
    {
        if (!DateTime.TryParseExact(baselineDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var b))
            return [.. entries];
        return [.. entries.Where(e => e.Published.Date > b.Date)];
    }

    /// <summary>この基盤に関係する語を題名に含む新着だけ (要約まで見ると関係の薄いものまで拾うので題名だけ)。</summary>
    public static List<(RssEntry Entry, string Keyword)> Filter(IEnumerable<RssEntry> entries, IEnumerable<string> keywords)
    {
        var keys = keywords.ToList();
        var result = new List<(RssEntry, string)>();
        foreach (var e in entries)
        {
            var hit = keys.FirstOrDefault(k => e.Title.Contains(k, StringComparison.OrdinalIgnoreCase));
            if (hit is not null) result.Add((e, hit));
        }
        return result;
    }

    private static string StripTags(string s) => Tag().Replace(WebUtility.HtmlDecode(s), " ");

    private static string Clean(string s) => Ws().Replace(WebUtility.HtmlDecode(s), " ").Trim();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Ws();
}

/// <summary>Price List API の CSV (見出しは 6 行目、1 行 1 単価)。</summary>
public static class PriceListParser
{
    public sealed record Row(string UsageType, string Description, string Unit, decimal Price, string EffectiveDate, string StartingRange);

    public sealed record Result(string Publication, List<Row> Rows);

    public static Result Parse(string csv, IReadOnlyCollection<string>? onlyUsageTypes = null)
    {
        var lines = csv.Replace("\r\n", "\n").Split('\n');
        var publication = "";
        var header = -1;
        for (var i = 0; i < Math.Min(lines.Length, 12); i++)
        {
            var f = SplitCsv(lines[i]);
            if (f.Count >= 2 && f[0] == "Publication Date") publication = f[1];
            if (f.Count > 5 && f[0] == "SKU")
            {
                header = i;
                break;
            }
        }
        if (header < 0) throw new InvalidDataException("Price List の見出し行が見つかりません。");
        var head = SplitCsv(lines[header]);
        int Col(string name) => head.IndexOf(name);
        int cUsage = Col("usageType"), cDesc = Col("PriceDescription"), cUnit = Col("Unit"), cPrice = Col("PricePerUnit"), cEff = Col("EffectiveDate"), cStart = Col("StartingRange");
        if (cUsage < 0 || cPrice < 0) throw new InvalidDataException("Price List に usageType / PricePerUnit 列がありません。");

        var rows = new List<Row>();
        var want = onlyUsageTypes?.ToHashSet(StringComparer.Ordinal);
        for (var i = header + 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f.Count <= Math.Max(cUsage, cPrice)) continue;
            var usage = f[cUsage];
            if (want is not null && !want.Contains(usage)) continue;
            if (!decimal.TryParse(f[cPrice], NumberStyles.Float, CultureInfo.InvariantCulture, out var price)) continue;
            rows.Add(new Row(usage, cDesc >= 0 ? f[cDesc] : "", cUnit >= 0 ? f[cUnit] : "", price, cEff >= 0 ? f[cEff] : "", cStart >= 0 && cStart < f.Count ? f[cStart] : ""));
        }
        return new Result(publication, rows);
    }

    /// <summary>追いかける 1 行に当たる単価 (説明の語で絞り、段階料金なら最初の段)。</summary>
    public static Row? Find(IEnumerable<Row> rows, PriceItem item) =>
        rows.Where(r => r.UsageType == item.UsageType && (item.Match is null || r.Description.Contains(item.Match, StringComparison.Ordinal)))
            .OrderBy(r => r.StartingRange is "0" or "" ? 0 : 1)
            .FirstOrDefault();

    /// <summary>引用符つき CSV の 1 行を分ける (引用符の中のカンマと "" に対応)。</summary>
    public static List<string> SplitCsv(string line)
    {
        var fields = new List<string>();
        var sb = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else quoted = false;
                }
                else sb.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',')
            {
                fields.Add(sb.ToString());
                sb.Clear();
            }
            else sb.Append(ch);
        }
        fields.Add(sb.ToString());
        return fields;
    }
}
