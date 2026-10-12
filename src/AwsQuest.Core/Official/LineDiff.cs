namespace AwsQuest.Core.Official;

public enum DiffKind
{
    Same,
    Added,
    Removed,
}

public sealed record DiffLine(DiffKind Kind, string Text, int OldNo, int NewNo);

/// <summary>
/// 行単位の差分 (最長共通部分列)。公式ページは長くても数千行なので、
/// 先頭と末尾の一致を先に削ってから表を作れば十分に速い。
/// </summary>
public static class LineDiff
{
    public static List<DiffLine> Compute(string oldText, string newText)
    {
        var a = Split(oldText);
        var b = Split(newText);
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head]) head++;
        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)]) tail++;

        var result = new List<DiffLine>();
        for (var i = 0; i < head; i++) result.Add(new DiffLine(DiffKind.Same, a[i], i + 1, i + 1));

        var n = a.Length - head - tail;
        var m = b.Length - head - tail;
        if ((long)n * m > 25_000_000)
        {
            // 大きすぎるときは、まとめて「消えた・増えた」と出す
            for (var i = 0; i < n; i++) result.Add(new DiffLine(DiffKind.Removed, a[head + i], head + i + 1, 0));
            for (var j = 0; j < m; j++) result.Add(new DiffLine(DiffKind.Added, b[head + j], 0, head + j + 1));
        }
        else
        {
            var lcs = new int[n + 1, m + 1];
            for (var i = n - 1; i >= 0; i--)
                for (var j = m - 1; j >= 0; j--)
                    lcs[i, j] = a[head + i] == b[head + j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            int x = 0, y = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && a[head + x] == b[head + y])
                {
                    result.Add(new DiffLine(DiffKind.Same, a[head + x], head + x + 1, head + y + 1));
                    x++;
                    y++;
                }
                else if (y < m && (x == n || lcs[x, y + 1] >= lcs[x + 1, y]))
                {
                    result.Add(new DiffLine(DiffKind.Added, b[head + y], 0, head + y + 1));
                    y++;
                }
                else
                {
                    result.Add(new DiffLine(DiffKind.Removed, a[head + x], head + x + 1, 0));
                    x++;
                }
            }
        }

        for (var k = tail; k > 0; k--)
            result.Add(new DiffLine(DiffKind.Same, a[^k], a.Length - k + 1, b.Length - k + 1));
        return result;
    }

    /// <summary>変わった行のまわり context 行だけを残す (間は null で区切りを表す)。</summary>
    public static List<DiffLine?> Hunks(IReadOnlyList<DiffLine> diff, int context = 2)
    {
        var keep = new bool[diff.Count];
        for (var i = 0; i < diff.Count; i++)
        {
            if (diff[i].Kind == DiffKind.Same) continue;
            for (var k = Math.Max(0, i - context); k <= Math.Min(diff.Count - 1, i + context); k++) keep[k] = true;
        }
        var result = new List<DiffLine?>();
        var gap = false;
        for (var i = 0; i < diff.Count; i++)
        {
            if (keep[i])
            {
                if (gap && result.Count > 0) result.Add(null);
                result.Add(diff[i]);
                gap = false;
            }
            else gap = true;
        }
        return result;
    }

    public static (int Added, int Removed) Count(IEnumerable<DiffLine> diff) =>
        (diff.Count(d => d.Kind == DiffKind.Added), diff.Count(d => d.Kind == DiffKind.Removed));

    private static string[] Split(string s) => s.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
}
