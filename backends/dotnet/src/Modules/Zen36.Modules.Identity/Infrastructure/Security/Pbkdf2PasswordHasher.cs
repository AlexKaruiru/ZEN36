using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Zen36.Modules.Identity.Application.Interfaces;

namespace Zen36.Modules.Identity.Infrastructure.Security;

/// <summary>PBKDF2-HMAC-SHA256 (built into .NET), 16-byte salt, 32-byte key: "pbkdf2-sha256$iterations$salt$hash".</summary>
internal sealed class Pbkdf2PasswordHasher(IOptionsMonitor<IamOptions> options) : IPasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";

    public string Hash(string password)
    {
        var iterations = Math.Max(100_000, options.CurrentValue.PasswordHashIterations);
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);
        return $"{Prefix}${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public (bool Ok, bool NeedsRehash) Verify(string hash, string password)
    {
        var parts = hash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations) || iterations <= 0)
        {
            return (false, false);
        }

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return (false, false);
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        var ok = CryptographicOperations.FixedTimeEquals(actual, expected);
        return (ok, ok && iterations < options.CurrentValue.PasswordHashIterations);
    }
}
