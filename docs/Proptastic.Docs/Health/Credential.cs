// Health checks: a password as a login keeps it, slow to draw, and a document format to round-trip.
using System.Security.Cryptography;

namespace Health;

/// <summary>
/// A password as a login keeps it: salted, then stretched by PBKDF2 over enough rounds that each
/// guess costs an attacker time, and so costs a draw time too. It keeps the password only so the
/// page's first property can check against it.
/// </summary>
public sealed class Credential
{
    /// <summary>Enough rounds that drawing 100 takes over a second on a fast machine.</summary>
    private const int Rounds = 300_000;

    private readonly byte[] salt;
    private readonly byte[] hash;

    private Credential(string password, byte[] salt)
    {
        Password = password;
        this.salt = salt;
        hash = Stretched(password, salt);
    }

    public string Password { get; }

    public static Credential Of(string password) => new(password, RandomNumberGenerator.GetBytes(16));

    public bool Matches(string attempt) =>
        CryptographicOperations.FixedTimeEquals(hash, Stretched(attempt, salt));

    public override string ToString() => $"Credential[{Password}]";

    private static byte[] Stretched(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Rounds, HashAlgorithmName.SHA256, 32);
}

/// <summary>A document format, which this page only needs to round-trip.</summary>
public static class Document
{
    public static string Format(string text) => $"<doc>{text}</doc>";

    public static string Parse(string formatted) => formatted["<doc>".Length..^"</doc>".Length];
}

public static class Orders
{
    private static readonly HashSet<string> Discounted = [];

    // snippet: discounted
    /// <summary>
    /// An order's total, a tenth off the first time it's priced: the
    /// orders discounted kept in a cache that outlives each call.
    /// </summary>
    public static int Priced(string order, int total)
    {
        bool first;
        lock (Discounted)
        {
            first = Discounted.Add(order);
        }
        return first ? total - total / 10 : total;
    }
    // end snippet
}
