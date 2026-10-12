using System.Globalization;

namespace AwsQuest.Core.Net;

/// <summary>IPv4 の CIDR (10.20.0.0/16 など)。</summary>
public readonly record struct Cidr(uint Network, int Prefix)
{
    public static Cidr Parse(string s)
    {
        var parts = s.Split('/');
        var ip = Ip.Parse(parts[0]);
        var prefix = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 32;
        if (prefix is < 0 or > 32) throw new FormatException($"プレフィックス長が範囲外: {s}");
        return new Cidr(ip & Mask(prefix), prefix);
    }

    public static uint Mask(int prefix) => prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);

    public bool Contains(uint ip) => (ip & Mask(Prefix)) == Network;

    public bool Contains(Cidr other) => other.Prefix >= Prefix && Contains(other.Network);

    public bool Overlaps(Cidr other) => Contains(other.Network) || other.Contains(Network);

    public long Size => 1L << (32 - Prefix);

    public override string ToString() => $"{Ip.Format(Network)}/{Prefix}";
}

public static class Ip
{
    public static uint Parse(string s)
    {
        var p = s.Split('.');
        if (p.Length != 4) throw new FormatException($"IPv4 アドレスではありません: {s}");
        uint v = 0;
        foreach (var x in p)
        {
            var b = byte.Parse(x, CultureInfo.InvariantCulture);
            v = (v << 8) | b;
        }
        return v;
    }

    public static string Format(uint ip) => $"{ip >> 24}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";

    /// <summary>私設アドレス (RFC 1918) か。インターネットからは届かない。</summary>
    public static bool IsPrivate(uint ip) =>
        Cidr.Parse("10.0.0.0/8").Contains(ip) || Cidr.Parse("172.16.0.0/12").Contains(ip) || Cidr.Parse("192.168.0.0/16").Contains(ip);
}
