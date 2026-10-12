using System.Text.Json;

namespace AwsQuest.Core.Game;

/// <summary>1 ステージ分の記録。</summary>
public sealed class StageRecord
{
    public bool Cleared { get; set; }
    public int BestScore { get; set; }
    public int BestCorrect { get; set; }
}

/// <summary>
/// 進み具合 (クリア状況・最高点)。%APPDATA%\AwsQuest\progress.json に保存する。
/// 壊れていたら最初からやり直せばよいので、読めないときは空で始める。
/// </summary>
public sealed class GameProgress
{
    public const int PointsPerCorrect = 100;

    /// <summary>1 回目で正解したときの上乗せ。</summary>
    public const int FirstTryBonus = 50;

    public Dictionary<int, StageRecord> Stages { get; set; } = [];
    public bool Muted { get; set; }

    /// <summary>台詞を 1 文字ずつ出す速さ (文字/秒)。</summary>
    public int TextSpeed { get; set; } = 40;

    public StageRecord Of(int stageNo)
    {
        if (!Stages.TryGetValue(stageNo, out var r)) Stages[stageNo] = r = new StageRecord();
        return r;
    }

    /// <summary>各章の最初の面 (StageCatalog が決める)。最初から選べる。</summary>
    public static HashSet<int> ChapterStarts { get; } = [1];

    /// <summary>章の最初の面は最初から、それ以降は前の面をクリアすると選べる。</summary>
    public bool IsUnlocked(int stageNo) => stageNo <= 1 || ChapterStarts.Contains(stageNo) || Of(stageNo - 1).Cleared;

    public int TotalScore => Stages.Values.Sum(s => s.BestScore);

    public int ClearedCount => Stages.Values.Count(s => s.Cleared);

    /// <summary>クイズの採点。tries は各問で正解までに選んだ回数 (1 = 一発正解)。</summary>
    public static int Score(IEnumerable<int> tries) =>
        tries.Sum(t => t switch
        {
            1 => PointsPerCorrect + FirstTryBonus,
            2 => PointsPerCorrect / 2,
            _ => 0,
        });

    /// <summary>一発正解の数で ★ を 0〜3 個。</summary>
    public static int Stars(int firstTryCorrect, int questions) =>
        questions == 0 ? 3 : firstTryCorrect * 3 / questions;

    /// <summary>結果を記録する。最高点は上書きしない。</summary>
    public void Record(int stageNo, int score, int firstTryCorrect)
    {
        var r = Of(stageNo);
        r.Cleared = true;
        r.BestScore = Math.Max(r.BestScore, score);
        r.BestCorrect = Math.Max(r.BestCorrect, firstTryCorrect);
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AwsAdminQuest", "progress.json");

    public static GameProgress Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<GameProgress>(File.ReadAllText(path), Json) ?? new GameProgress();
        }
        catch
        {
            /* 壊れた保存データは捨てて最初から */
        }
        return new GameProgress();
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
        }
        catch
        {
            /* 保存できなくても遊べるようにする */
        }
    }
}
