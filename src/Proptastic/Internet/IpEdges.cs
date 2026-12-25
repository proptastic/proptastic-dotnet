using System.Net;

namespace Proptastic;

/// <summary>The IP addresses <see cref="Internet.IpAddresses"/> draws as edges, version 4 first.</summary>
internal static class IpEdges
{
    /// <summary>
    /// Unspecified, loopback, broadcast, the private ranges, link-local, shared address space,
    /// multicast, then version 6's unspecified, loopback, link-local, documentation, multicast and
    /// IPv4-mapped forms, the mapped one kept as version 6.
    /// </summary>
    internal static readonly IPAddress[] All =
    [
        Four(0, 0, 0, 0),
        Four(127, 0, 0, 1),
        Four(255, 255, 255, 255),
        Four(10, 0, 0, 1),
        Four(172, 16, 0, 1),
        Four(192, 168, 0, 1),
        Four(169, 254, 0, 1),
        Four(100, 64, 0, 1),
        Four(224, 0, 0, 1),
        Six(0, 0, 0, 0, 0, 0, 0, 0),
        Six(0, 0, 0, 0, 0, 0, 0, 1),
        Six(0xfe80, 0, 0, 0, 0, 0, 0, 1),
        Six(0x2001, 0xdb8, 0, 0, 0, 0, 0, 1),
        Six(0xff02, 0, 0, 0, 0, 0, 0, 1),
        Six(0, 0, 0, 0, 0, 0xffff, 0x7f00, 1),
    ];

    private static IPAddress Four(byte first, byte second, byte third, byte fourth) => new([first, second, third, fourth]);

    private static IPAddress Six(params int[] groups)
    {
        var bytes = new byte[16];
        for (var i = 0; i < groups.Length; i++)
        {
            bytes[2 * i] = (byte)(groups[i] >> 8);
            bytes[2 * i + 1] = (byte)groups[i];
        }
        return new IPAddress(bytes);
    }
}
