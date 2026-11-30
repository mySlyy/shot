using System;
using System.Linq;
using System.Security.Cryptography.X509Certificates;

namespace SlyyShot.Core;

/// <summary>
/// UPD-07 pinned signer of updates (Azure Trusted Signing, identity validation of Wapsol GmbH): subject CN, O and C
/// exactly, issuer O exactly and issuer CN prefix (Microsoft's identity-verified code-signing CAs; Trusted Signing
/// certificates are short-lived, so no thumbprint pin). Checked after WinVerifyTrust (chain, root, timestamp,
/// revocation). Rotating identity: add the new signer here and release that with the old certificate first, else
/// installed copies refuse the update. CI (slyy-shot-win.yml) checks every signed file with the same rule.
/// </summary>
public static class SignerPin
{
    public sealed record Signer(string SubjectCn, string SubjectO, string SubjectC, string IssuerO, string IssuerCnPrefix);

    public static readonly Signer[] Pinned =
    {
        new("Wapsol GmbH", "Wapsol GmbH", "DE", "Microsoft Corporation", "Microsoft ID Verified CS "),
    };

    public static bool IsPinned(X500DistinguishedName subject, X500DistinguishedName issuer) =>
        Pinned.Any(p => Matches(p, subject, issuer));

    public static bool Matches(Signer p, X500DistinguishedName subject, X500DistinguishedName issuer) =>
        Rdn(subject, "CN") == p.SubjectCn && Rdn(subject, "O") == p.SubjectO && Rdn(subject, "C") == p.SubjectC
        && Rdn(issuer, "O") == p.IssuerO && (Rdn(issuer, "CN") ?? "").StartsWith(p.IssuerCnPrefix, StringComparison.Ordinal);

    /// <summary>Value of an RDN (e.g. "O") in a distinguished name; null if absent or present more than once.</summary>
    public static string? Rdn(X500DistinguishedName dn, string key)
    {
        var values = dn.Decode(X500DistinguishedNameFlags.UseNewLines).Split('\n')
            .Select(x => x.Trim())
            .Where(x => x.StartsWith(key + "=", StringComparison.Ordinal))
            .Select(x => x[(key.Length + 1)..].Trim('"'))
            .ToList();
        return values.Count == 1 ? values[0] : null; // a duplicated RDN never matches a pin
    }
}
