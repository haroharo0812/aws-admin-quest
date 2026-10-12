namespace AwsQuest.Core.Content;

/// <summary>
/// 1 コマ分の解説。画面上のアニメーション (Scene) と、下の会話窓に出す台詞の組。
/// 台詞の {key} は公式情報カタログの値 (事前調査で確かめ、利用者が更新できる) に置き換えて表示する。
/// Refs は、台詞が拠りどころにしている事実の key (画面の右上に出典の状態を出す)。
/// </summary>
public sealed record Beat(string Scene, string Speaker, string Text, string[]? Refs = null)
{
    public IEnumerable<string> AllRefs => (Refs ?? []).Concat(Official.FactBook.KeysIn(Text)).Distinct();
}

/// <summary>ステージ終わりのクイズ 1 問。Answer は Choices の添字。</summary>
public sealed record QuizQuestion(string Question, string[] Choices, int Answer, string Explanation, string[]? Refs = null);

/// <summary>図鑑に載る用語。クリアしたステージの用語だけ読める。</summary>
public sealed record Term(string Word, string Description, int Stage);

public sealed class Stage
{
    public required int No { get; init; }
    public required string Title { get; init; }
    public required string MapName { get; init; }
    public required Phase Phase { get; init; }
    public required string Goal { get; init; }
    public required IReadOnlyList<Beat> Beats { get; init; }
    public required IReadOnlyList<QuizQuestion> Quiz { get; init; }
    public required IReadOnlyList<Term> Terms { get; init; }
}

/// <summary>旅の章。</summary>
public enum Phase
{
    /// <summary>着任 (基盤の全体を知る)。</summary>
    Arrival,

    /// <summary>既存基盤の運用監視。</summary>
    Operate,

    /// <summary>新規サービスの構築。</summary>
    Build,

    /// <summary>検討事項 (iPad からの接続)。</summary>
    Plan,
}

public static class PhaseText
{
    public static string Name(Phase p) => p switch
    {
        Phase.Arrival => "着任",
        Phase.Operate => "運用監視",
        Phase.Build => "新規構築",
        _ => "検討事項",
    };
}
