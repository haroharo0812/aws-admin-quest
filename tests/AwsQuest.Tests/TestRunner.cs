using System.Reflection;
using System.Runtime.CompilerServices;

namespace AwsQuest.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute
{
}

public sealed class AssertException(string message) : Exception(message);

/// <summary>外部パッケージを使わない最小のアサーション。</summary>
public static class Assert
{
    public static void True(bool cond, string? msg = null, [CallerArgumentExpression(nameof(cond))] string? expr = null)
    {
        if (!cond) throw new AssertException(msg ?? $"条件が成り立ちません: {expr}");
    }

    public static void False(bool cond, string? msg = null, [CallerArgumentExpression(nameof(cond))] string? expr = null) =>
        True(!cond, msg, "!" + expr);

    public static void Equal<T>(T expected, T actual, string? msg = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertException($"{msg}{(msg is null ? "" : ": ")}期待 <{expected}> 実際 <{actual}>");
    }

    public static void Null(object? o, string? msg = null) => True(o is null, msg ?? $"null ではありません: {o}");

    public static void NotNull(object? o, string? msg = null) => True(o is not null, msg ?? "null です");

    public static T Throws<T>(Action a) where T : Exception
    {
        try
        {
            a();
        }
        catch (T ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            throw new AssertException($"{typeof(T).Name} ではなく {ex.GetType().Name} が発生: {ex.Message}");
        }
        throw new AssertException($"{typeof(T).Name} が発生しませんでした。");
    }
}

/// <summary>[Test] の付いた static メソッドをすべて実行する。</summary>
public static class TestRunner
{
    public static int Run(string? filter)
    {
        var tests = typeof(TestRunner).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<TestAttribute>() is not null)
            .Where(m => filter is null || $"{m.DeclaringType!.Name}.{m.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name)
            .ToList();

        var failed = new List<string>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var m in tests)
        {
            var name = $"{m.DeclaringType!.Name}.{m.Name}";
            try
            {
                m.Invoke(null, null);
                Console.WriteLine($"  OK   {name}");
            }
            catch (TargetInvocationException tie)
            {
                var ex = tie.InnerException!;
                failed.Add($"{name}: {ex.Message}");
                Console.WriteLine($"  NG   {name}\n       {ex.GetType().Name}: {ex.Message}");
            }
        }
        Console.WriteLine();
        Console.WriteLine($"{tests.Count} 件中 {tests.Count - failed.Count} 件成功 / {failed.Count} 件失敗 ({sw.Elapsed.TotalSeconds:0.0} 秒)");
        foreach (var f in failed) Console.WriteLine("  失敗: " + f);
        return failed.Count == 0 ? 0 : 1;
    }
}
