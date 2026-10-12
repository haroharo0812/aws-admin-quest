namespace AwsQuest.Tests;

internal static class Program
{
    /// <summary>
    /// dotnet run                       … 全テストを実行 (ネットワークは使わない)
    /// dotnet run -- --filter Alarm     … 名前に Alarm を含むものだけ
    /// dotnet run -- --live             … AWS の公式サイトへ実際に取りに行くテストも行う
    /// dotnet run -- --make-icon &lt;パス&gt;
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var icon = Array.IndexOf(args, "--make-icon");
        if (icon >= 0 && icon + 1 < args.Length)
        {
            IconMaker.Write(args[icon + 1]);
            Console.WriteLine($"アイコンを書き出しました: {args[icon + 1]}");
            return 0;
        }
        LiveTests.Enabled = args.Contains("--live");
        var fi = Array.IndexOf(args, "--filter");
        return TestRunner.Run(fi >= 0 && fi + 1 < args.Length ? args[fi + 1] : null);
    }
}
