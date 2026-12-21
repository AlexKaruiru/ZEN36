using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// The RSA key that signs ZEN36 access tokens (RS256). Only the public half is published (/.well-known/jwks.json), so any
/// split-out service can check tokens itself without calling the identity module or sharing a secret.
/// </summary>
public sealed class TokenSigningKey
{
    public TokenSigningKey(IOptions<AuthOptions> options, IHostEnvironment environment, ILogger<TokenSigningKey> logger)
    {
        RSA rsa;
        var path = options.Value.SigningKeyPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            rsa = RSA.Create();
            rsa.ImportFromPem(File.ReadAllText(path));
        }
        else if (environment.IsDevelopment())
        {
            rsa = RSA.Create(2048);
            logger.LogWarning("Auth:SigningKeyPath is not set: using a temporary signing key. Tokens stop working when the app restarts.");
        }
        else
        {
            throw new InvalidOperationException("Set Auth:SigningKeyPath (RSA private key, PEM) to sign tokens.");
        }

        var parameters = rsa.ExportParameters(false);
        var keyId = Base64UrlEncoder.Encode(SHA256.HashData(parameters.Modulus!.Concat(parameters.Exponent!).ToArray()))[..16];
        Key = new RsaSecurityKey(rsa) { KeyId = keyId };
        Credentials = new SigningCredentials(Key, SecurityAlgorithms.RsaSha256);
        PublicJwk = new
        {
            kty = "RSA", use = "sig", alg = SecurityAlgorithms.RsaSha256, kid = keyId,
            n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent),
        };
    }

    public RsaSecurityKey Key { get; }

    public SigningCredentials Credentials { get; }

    /// <summary>Public key only, as a JSON Web Key.</summary>
    public object PublicJwk { get; }
}
