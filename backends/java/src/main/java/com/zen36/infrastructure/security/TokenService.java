package com.zen36.infrastructure.security;

import java.math.BigInteger;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.KeyFactory;
import java.security.KeyPairGenerator;
import java.security.MessageDigest;
import java.security.Signature;
import java.security.interfaces.RSAPrivateCrtKey;
import java.security.interfaces.RSAPublicKey;
import java.security.spec.PKCS8EncodedKeySpec;
import java.security.spec.RSAPublicKeySpec;
import java.time.Instant;
import java.util.Arrays;
import java.util.Base64;
import java.util.LinkedHashMap;
import java.util.Map;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * RS256 access tokens, the same as TokenSigningKey + JwtAccessTokenIssuer in .NET: same claims (sub, name, email, jti,
 * permission, org_unit, pwd_change), issuer, audience and key id. Point zen36.auth.signing-key-path at the same PEM file as
 * .NET's Auth:SigningKeyPath and a token from one backend works on the other. Without a path (Development only) a
 * temporary key is made, so tokens stop working when the app restarts.
 */
@Component
public class TokenService {

    private static final Logger LOG = LoggerFactory.getLogger(TokenService.class);
    private static final Base64.Encoder URL = Base64.getUrlEncoder().withoutPadding();
    private static final long SKEW_SECONDS = 30;

    private final RSAPrivateCrtKey privateKey;
    private final RSAPublicKey publicKey;
    private final String keyId;
    private final String issuer;
    private final String audience;

    public TokenService(@Value("${zen36.auth.signing-key-path:}") String keyPath, @Value("${zen36.auth.issuer:zen36}") String issuer,
                        @Value("${zen36.auth.audience:zen36-api}") String audience, @Value("${zen36.auth.dev-mode:false}") boolean devMode) throws Exception {
        this.issuer = issuer;
        this.audience = audience;
        if (keyPath != null && !keyPath.isBlank()) {
            privateKey = readPem(Files.readString(Path.of(keyPath)));
        } else {
            var generator = KeyPairGenerator.getInstance("RSA");
            generator.initialize(2048);
            privateKey = (RSAPrivateCrtKey) generator.generateKeyPair().getPrivate();
            LOG.warn("zen36.auth.signing-key-path is not set: using a temporary signing key. Tokens stop working when the app restarts.");
        }
        publicKey = (RSAPublicKey) KeyFactory.getInstance("RSA").generatePublic(new RSAPublicKeySpec(privateKey.getModulus(), privateKey.getPublicExponent()));
        var n = unsigned(publicKey.getModulus());
        var e = unsigned(publicKey.getPublicExponent());
        var both = Arrays.copyOf(n, n.length + e.length);
        System.arraycopy(e, 0, both, n.length, e.length);
        keyId = URL.encodeToString(MessageDigest.getInstance("SHA-256").digest(both)).substring(0, 16);
    }

    /** The public key for /.well-known/jwks.json. */
    public Map<String, Object> publicJwk() {
        var jwk = new LinkedHashMap<String, Object>();
        jwk.put("kty", "RSA");
        jwk.put("use", "sig");
        jwk.put("alg", "RS256");
        jwk.put("kid", keyId);
        jwk.put("n", URL.encodeToString(unsigned(publicKey.getModulus())));
        jwk.put("e", URL.encodeToString(unsigned(publicKey.getPublicExponent())));
        return jwk;
    }

    public String issue(Map<String, Object> claims, Instant now, Instant expires) {
        var payload = new LinkedHashMap<String, Object>(claims);
        payload.put("iss", issuer);
        payload.put("aud", audience);
        payload.put("iat", now.getEpochSecond());
        payload.put("nbf", now.getEpochSecond());
        payload.put("exp", expires.getEpochSecond());
        var header = Map.of("alg", "RS256", "kid", keyId, "typ", "JWT");
        var signingInput = part(header) + "." + part(payload);
        try {
            var signer = Signature.getInstance("SHA256withRSA");
            signer.initSign(privateKey);
            signer.update(signingInput.getBytes(StandardCharsets.US_ASCII));
            return signingInput + "." + URL.encodeToString(signer.sign());
        } catch (Exception ex) {
            throw new IllegalStateException("Cannot sign token", ex);
        }
    }

    /** The claims of a valid token (signature, issuer, audience, lifetime with 30 s skew), else null. */
    public JsonNode validate(String token, Instant now) {
        try {
            var parts = token.split("\\.");
            if (parts.length != 3) {
                return null;
            }
            var header = JsonMapper.shared().readTree(Base64.getUrlDecoder().decode(parts[0]));
            if (!"RS256".equals(header.path("alg").asString())) {
                return null;
            }
            var verifier = Signature.getInstance("SHA256withRSA");
            verifier.initVerify(publicKey);
            verifier.update((parts[0] + "." + parts[1]).getBytes(StandardCharsets.US_ASCII));
            if (!verifier.verify(Base64.getUrlDecoder().decode(parts[2]))) {
                return null;
            }
            var claims = JsonMapper.shared().readTree(Base64.getUrlDecoder().decode(parts[1]));
            var audOk = claims.path("aud").isArray()
                ? java.util.stream.StreamSupport.stream(claims.path("aud").spliterator(), false).anyMatch(a -> audience.equals(a.asString()))
                : audience.equals(claims.path("aud").asString());
            var t = now.getEpochSecond();
            if (!issuer.equals(claims.path("iss").asString()) || !audOk || claims.path("exp").asLong(0) + SKEW_SECONDS < t
                || claims.path("nbf").asLong(0) - SKEW_SECONDS > t) {
                return null;
            }
            return claims;
        } catch (Exception ex) {
            return null;
        }
    }

    private static String part(Map<String, ?> value) {
        return URL.encodeToString(JsonMapper.shared().writeValueAsString(value).getBytes(StandardCharsets.UTF_8));
    }

    private static byte[] unsigned(BigInteger value) {
        var bytes = value.toByteArray();
        return bytes.length > 1 && bytes[0] == 0 ? Arrays.copyOfRange(bytes, 1, bytes.length) : bytes;
    }

    /** PKCS#8 ("PRIVATE KEY") or PKCS#1 ("RSA PRIVATE KEY") PEM, the two forms RSA.ImportFromPem reads in .NET. */
    static RSAPrivateCrtKey readPem(String pem) throws Exception {
        var pkcs1 = pem.contains("BEGIN RSA PRIVATE KEY");
        var der = Base64.getMimeDecoder().decode(pem.replaceAll("-----[A-Z ]+-----", "").replaceAll("\\s", ""));
        if (pkcs1) {
            // Wrap PKCS#1 in a PKCS#8 envelope: SEQUENCE { INTEGER 0, AlgorithmIdentifier rsaEncryption, OCTET STRING der }.
            var algorithm = new byte[] {0x30, 0x0d, 0x06, 0x09, 0x2a, (byte) 0x86, 0x48, (byte) 0x86, (byte) 0xf7, 0x0d, 0x01, 0x01, 0x01, 0x05, 0x00};
            var octet = concat(new byte[] {0x04}, length(der.length), der);
            var body = concat(new byte[] {0x02, 0x01, 0x00}, algorithm, octet);
            der = concat(new byte[] {0x30}, length(body.length), body);
        }
        return (RSAPrivateCrtKey) KeyFactory.getInstance("RSA").generatePrivate(new PKCS8EncodedKeySpec(der));
    }

    private static byte[] length(int n) {
        if (n < 128) {
            return new byte[] {(byte) n};
        }
        return n < 256 ? new byte[] {(byte) 0x81, (byte) n} : new byte[] {(byte) 0x82, (byte) (n >> 8), (byte) n};
    }

    private static byte[] concat(byte[]... parts) {
        var out = new java.io.ByteArrayOutputStream();
        for (var p : parts) {
            out.writeBytes(p);
        }
        return out.toByteArray();
    }
}
