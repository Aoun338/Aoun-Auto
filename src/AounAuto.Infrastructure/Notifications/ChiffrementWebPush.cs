using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AounAuto.Infrastructure.Notifications;

/// <summary>
/// Web Push sans bibliothèque : chiffrement du message (RFC 8291, « aes128gcm ») et signature VAPID (RFC 8292),
/// avec la cryptographie de .NET. Les clés sont en base64url : publique = point P-256 non compressé (65 octets),
/// privée = scalaire d (32 octets).
/// </summary>
public static class ChiffrementWebPush
{
    private const int TailleEnregistrement = 4096;

    public static (string Publique, string Privee) NouvellesCles()
    {
        using var cle = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = cle.ExportParameters(true);
        return (Base64Url(PointNonCompresse(p.Q)), Base64Url(p.D!));
    }

    /// <summary>Corps chiffré à poster tel quel au service de notifications (en-tête Content-Encoding: aes128gcm).</summary>
    public static byte[] Chiffrer(byte[] message, string p256dh, string auth, byte[]? sel = null, ECDiffieHellman? cleServeur = null)
    {
        var clePubliqueClient = DepuisBase64Url(p256dh);
        var secretAuth = DepuisBase64Url(auth);
        if (clePubliqueClient.Length != 65 || clePubliqueClient[0] != 4 || secretAuth.Length < 16)
            throw new ArgumentException("Abonnement Web Push invalide.");

        using var ephemere = cleServeur ?? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var client = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = clePubliqueClient[1..33], Y = clePubliqueClient[33..65] },
        });
        var secretPartage = ephemere.DeriveRawSecretAgreement(client.PublicKey);
        var clePubliqueServeur = PointNonCompresse(ephemere.ExportParameters(false).Q);

        // IKM = HKDF(auth, secret ECDH, "WebPush: info" || 0 || clé client || clé serveur)
        var infoCle = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), clePubliqueClient, clePubliqueServeur);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secretPartage, 32, secretAuth, infoCle);

        sel ??= RandomNumberGenerator.GetBytes(16);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, sel);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        // Un seul enregistrement : le message suivi du délimiteur 0x02 (dernier enregistrement), sans remplissage.
        var clair = new byte[message.Length + 1];
        message.CopyTo(clair, 0);
        clair[^1] = 2;
        if (clair.Length + 16 > TailleEnregistrement - 86)
            throw new ArgumentException("Message de notification trop long.");
        var chiffre = new byte[clair.Length];
        var etiquette = new byte[16];
        using (var aes = new AesGcm(cek, 16))
            aes.Encrypt(nonce, clair, chiffre, etiquette);

        var entete = new byte[16 + 4 + 1 + clePubliqueServeur.Length];
        sel.CopyTo(entete, 0);
        BinaryPrimitives.WriteUInt32BigEndian(entete.AsSpan(16), TailleEnregistrement);
        entete[20] = (byte)clePubliqueServeur.Length;
        clePubliqueServeur.CopyTo(entete, 21);
        return Concat(entete, chiffre, etiquette);
    }

    /// <summary>En-tête Authorization « vapid t=…, k=… » pour l'adresse du service de notifications.</summary>
    public static string EnteteVapid(string endpoint, string clePublique, string clePrivee, string sujet, DateTimeOffset maintenant)
    {
        var origine = new Uri(endpoint).GetLeftPart(UriPartial.Authority);
        var entete = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { ["typ"] = "JWT", ["alg"] = "ES256" }));
        var charge = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = origine,
            ["exp"] = maintenant.AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = sujet,
        }));
        var publique = DepuisBase64Url(clePublique);
        using var cle = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = DepuisBase64Url(clePrivee),
            Q = new ECPoint { X = publique[1..33], Y = publique[33..65] },
        });
        // Signature au format brut r||s (IEEE P1363), celui que demande JWS pour ES256.
        var signature = cle.SignData(Encoding.ASCII.GetBytes($"{entete}.{charge}"), HashAlgorithmName.SHA256);
        return $"vapid t={entete}.{charge}.{Base64Url(signature)}, k={clePublique}";
    }

    public static string Base64Url(byte[] octets) => Convert.ToBase64String(octets).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] DepuisBase64Url(string texte)
    {
        var b = texte.Trim().Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(b.PadRight(b.Length + (4 - b.Length % 4) % 4, '='));
    }

    private static byte[] PointNonCompresse(ECPoint q) => Concat([4], q.X!, q.Y!);

    private static byte[] Concat(params byte[][] parties)
    {
        var resultat = new byte[parties.Sum(p => p.Length)];
        var position = 0;
        foreach (var partie in parties)
        {
            partie.CopyTo(resultat, position);
            position += partie.Length;
        }
        return resultat;
    }
}
