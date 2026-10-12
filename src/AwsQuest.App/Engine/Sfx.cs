using System.Media;

namespace AwsQuest.App.Engine;

public enum Sound
{
    Blip,
    Select,
    Confirm,
    Correct,
    Wrong,
    Clear,
}

/// <summary>
/// 矩形波のピコピコ音をその場で WAV にして鳴らす (音声ファイルは同梱しない)。
/// SoundPlayer.Play は非同期なので、ゲームの描画は止まらない。
/// </summary>
public sealed class Sfx : IDisposable
{
    private const int Rate = 22050;
    private readonly Dictionary<Sound, SoundPlayer> _players = [];

    public bool Muted { get; set; }

    public Sfx()
    {
        Add(Sound.Blip, [(880, 0.03)]);
        Add(Sound.Select, [(660, 0.04)]);
        Add(Sound.Confirm, [(784, 0.05), (1046, 0.07)]);
        Add(Sound.Correct, [(784, 0.07), (988, 0.07), (1318, 0.14)]);
        Add(Sound.Wrong, [(196, 0.12), (147, 0.18)]);
        Add(Sound.Clear, [(523, 0.1), (659, 0.1), (784, 0.1), (1046, 0.25)]);
    }

    private void Add(Sound s, (double Hz, double Sec)[] notes)
    {
        var bytes = Wave(notes);
        _players[s] = new SoundPlayer(new MemoryStream(bytes));
        _players[s].Load();
    }

    public void Play(Sound s)
    {
        if (Muted) return;
        try
        {
            _players[s].Play();
        }
        catch
        {
            /* 音が出せない環境でも遊べるようにする */
        }
    }

    /// <summary>8bit モノラルの WAV を組み立てる。</summary>
    public static byte[] Wave((double Hz, double Sec)[] notes)
    {
        var samples = new List<byte>();
        foreach (var (hz, sec) in notes)
        {
            var n = (int)(Rate * sec);
            for (var i = 0; i < n; i++)
            {
                var phase = (i * hz / Rate) % 1.0;
                var env = 1.0 - (double)i / n * 0.7;   // 少しずつ減衰
                var v = (phase < 0.5 ? 1 : -1) * 38 * env;
                samples.Add((byte)(128 + v));
            }
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8);
        w.Write(36 + samples.Count);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);
        w.Write((short)1);      // PCM
        w.Write((short)1);      // モノラル
        w.Write(Rate);
        w.Write(Rate);          // バイト/秒
        w.Write((short)1);      // ブロック
        w.Write((short)8);      // ビット
        w.Write("data"u8);
        w.Write(samples.Count);
        w.Write(samples.ToArray());
        w.Flush();
        return ms.ToArray();
    }

    public void Dispose()
    {
        foreach (var p in _players.Values) p.Dispose();
    }
}
