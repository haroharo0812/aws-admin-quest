namespace AwsQuest.Core.Monitor;

public enum AlarmState
{
    Ok,
    Alarm,
    InsufficientData,
}

/// <summary>欠けたデータの扱い (TreatMissingData)。</summary>
public enum MissingData
{
    Missing,
    Ignore,
    Breaching,
    NotBreaching,
}

/// <summary>データ点 1 つ。null = 欠け。</summary>
public enum DataPoint
{
    Good,
    Bad,
    None,
}

public sealed record AlarmResult(AlarmState State, string Reason, bool Documented = true);

/// <summary>
/// CloudWatch アラームの評価 (スライドする評価窓・既定の動き) を、公式ドキュメント
/// 「Configuring how CloudWatch alarms treat missing data」の説明どおりに再現する。
/// 1. 直近 N 点 (Evaluation Periods) に欠けが無ければ、その N 点で判定する。
/// 2. 欠けがあっても評価範囲 (N より広い) の実データが N 点以上あれば、新しい実データ N 点で判定する (扱いの設定は使わない)。
/// 3. 実データが N 点に足りなければ、足りない分を扱いの設定で埋める (実データは全部使い、埋める数は最小)。
///    missing の場合は「早すぎる ALARM を避ける」規則と、全部欠けなら INSUFFICIENT_DATA。
/// 公式の表 (3/3 と 2/3 の 10 行) はテストで全部確かめている。表に無い組み合わせで、
/// 公式の文章からは決めきれないものは Documented = false を返す (画面に「推定」と出す)。
/// </summary>
public static class AlarmEvaluator
{
    /// <param name="range">評価範囲のデータ点 (古い → 新しい)。</param>
    /// <param name="n">Evaluation Periods。</param>
    /// <param name="m">Datapoints to Alarm。</param>
    public static AlarmResult Evaluate(IReadOnlyList<DataPoint> range, int n, int m, MissingData treat, AlarmState current)
    {
        if (n < 1 || m < 1 || m > n) throw new ArgumentOutOfRangeException(nameof(m), "1 ≦ M ≦ N にしてください。");
        if (range.Count < n) throw new ArgumentException("評価範囲は N 点以上にしてください。", nameof(range));

        var lastN = range.Skip(range.Count - n).ToList();
        if (lastN.All(p => p != DataPoint.None))
        {
            var bad = lastN.Count(p => p == DataPoint.Bad);
            return Judge(bad, m, $"直近 {n} 点に欠けなし。超過 {bad} 点");
        }

        var real = range.Where(p => p != DataPoint.None).ToList();
        if (real.Count >= n)
        {
            var recent = real.Skip(real.Count - n).ToList();
            var bad = recent.Count(p => p == DataPoint.Bad);
            return Judge(bad, m, $"欠けはあるが実データが {real.Count} 点あるので、新しい実データ {n} 点で判定 (扱いの設定は不要)。超過 {bad} 点");
        }

        var fill = n - real.Count;
        var realBad = real.Count(p => p == DataPoint.Bad);
        switch (treat)
        {
            case MissingData.Breaching:
                return Judge(realBad + fill, m, $"実データ {real.Count} 点 + 欠け {fill} 点を「超過」で埋めて超過 {realBad + fill} 点");
            case MissingData.NotBreaching:
                return Judge(realBad, m, $"実データ {real.Count} 点 + 欠け {fill} 点を「正常」で埋めて超過 {realBad} 点");
        }

        // missing / ignore
        if (real.Count == 0)
        {
            return treat == MissingData.Missing
                ? new AlarmResult(AlarmState.InsufficientData, "評価範囲がすべて欠け → INSUFFICIENT_DATA")
                : new AlarmResult(current, "評価範囲がすべて欠け → 今の状態を保つ (ignore)");
        }
        if (realBad >= m) return new AlarmResult(AlarmState.Alarm, $"実データだけで超過 {realBad} 点 ≧ M={m}");
        if (real.Any(p => p == DataPoint.Good))
            return new AlarmResult(AlarmState.Ok, $"実データに正常な点があり、超過 {realBad} 点 < M={m}");

        // 実データがすべて超過だが M に届かない
        if (treat == MissingData.Missing)
        {
            // 直近 N 点のうち一番古い超過点が M 点ぶん以上前で、それより新しい点が超過か欠けだけなら ALARM
            var oldest = lastN.FindIndex(p => p == DataPoint.Bad);
            if (oldest >= 0 && n - oldest >= m)
                return new AlarmResult(AlarmState.Alarm, $"一番古い超過点が {n - oldest} 点前 (≧ M={m})、後は欠けだけ → ALARM");
            return new AlarmResult(current, "超過点が新しすぎるので、次の点を待つ (早すぎる ALARM を避ける)", Documented: false);
        }
        return new AlarmResult(current, "実データは超過だけだが M に届かない → 今の状態を保つ (ignore)");
    }

    private static AlarmResult Judge(int bad, int m, string why) =>
        bad >= m ? new AlarmResult(AlarmState.Alarm, why + $" ≧ M={m} → ALARM") : new AlarmResult(AlarmState.Ok, why + $" < M={m} → OK");

    /// <summary>"0 - X - X" 形式 (公式の表と同じ書き方) を読む。</summary>
    public static List<DataPoint> ParsePoints(string s) =>
        s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => t switch
        {
            "0" or "O" => DataPoint.Good,
            "X" => DataPoint.Bad,
            "-" => DataPoint.None,
            _ => throw new FormatException($"データ点は 0 / X / - で書いてください: {t}"),
        }).ToList();

    public static string Format(IEnumerable<DataPoint> points) =>
        string.Join(" ", points.Select(p => p switch { DataPoint.Good => "0", DataPoint.Bad => "X", _ => "-" }));

    public static string Name(AlarmState s) => s switch
    {
        AlarmState.Ok => "OK",
        AlarmState.Alarm => "ALARM",
        _ => "INSUFFICIENT_DATA",
    };

    public static string Name(MissingData t) => t switch
    {
        MissingData.Missing => "missing",
        MissingData.Ignore => "ignore",
        MissingData.Breaching => "breaching",
        _ => "notBreaching",
    };

    /// <summary>
    /// 時系列を 1 点ずつ流して状態の移り変わりを作る (管理コンソールのアラーム試験用)。
    /// 評価範囲は N+2 点 (公式の例: N=3 で 5 点) とする。
    /// </summary>
    public static List<AlarmResult> Timeline(IReadOnlyList<DataPoint> series, int n, int m, MissingData treat)
    {
        var range = n + 2;
        var state = AlarmState.InsufficientData;
        var list = new List<AlarmResult>();
        for (var i = 0; i < series.Count; i++)
        {
            var window = new List<DataPoint>();
            for (var k = i - range + 1; k <= i; k++) window.Add(k < 0 ? DataPoint.None : series[k]);
            var r = Evaluate(window, n, m, treat, state);
            state = r.State;
            list.Add(r);
        }
        return list;
    }
}
