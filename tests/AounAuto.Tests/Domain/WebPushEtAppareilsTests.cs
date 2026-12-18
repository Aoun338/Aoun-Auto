using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.EspaceClient;
using AounAuto.Infrastructure.Notifications;

namespace AounAuto.Tests.Domain;

public class WebPushEtAppareilsTests
{
    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SM-A546B) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36", "Android", "Chrome")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SAMSUNG SM-A546B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/26.0 Chrome/122.0.0.0 Mobile Safari/537.36", "Android", "Samsung Internet")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_2 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.2 Mobile/15E148 Safari/604.1", "iPhone", "Safari")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_2 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0 Mobile/15E148 Safari/604.1", "iPhone", "Chrome")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0", "Windows", "Edge")]
    [InlineData("Mozilla/5.0 (Android 14; Mobile; rv:133.0) Gecko/133.0 Firefox/133.0", "Android", "Firefox")]
    [InlineData(null, "Autre", "Autre")]
    public void Lit_plateforme_et_navigateur(string? userAgent, string plateforme, string navigateur) =>
        Assert.Equal((plateforme, navigateur), DescriptionAppareil.Lire(userAgent));

    [Theory]
    [InlineData("SM-A546B", "SM-A546B")]
    [InlineData("  Pixel 8 Pro ", "Pixel 8 Pro")]
    [InlineData("", null)]
    [InlineData("<script>", null)]
    public void Modele_nettoye(string indique, string? attendu) => Assert.Equal(attendu, DescriptionAppareil.Modele(indique));

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://web.push.apple.com/QGx", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/x", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com:8443/x", false)]
    [InlineData("https://evilfcm.googleapis.com.attaquant.tn/x", false)]
    [InlineData("https://169.254.169.254/latest", false)]
    [InlineData("https://localhost/x", false)]
    [InlineData(null, false)]
    public void Seuls_les_services_de_notifications_connus(string? endpoint, bool accepte) =>
        Assert.Equal(accepte, ServiceNotifications.EndpointAcceptable(endpoint));

    [Fact]
    public void Message_chiffre_se_dechiffre_cote_navigateur()
    {
        // Le « navigateur » : une paire de clés P-256 et un secret auth, comme ceux de PushSubscription.
        using var navigateur = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = navigateur.ExportParameters(false).Q;
        var p256dh = ChiffrementWebPush.Base64Url([4, .. q.X!, .. q.Y!]);
        var auth = RandomNumberGenerator.GetBytes(16);
        var message = Encoding.UTF8.GetBytes("{\"titre\":\"Promo Aïd\",\"texte\":\"−15 %\"}");

        var corps = ChiffrementWebPush.Chiffrer(message, p256dh, ChiffrementWebPush.Base64Url(auth));

        Assert.Equal(message, Dechiffrer(corps, navigateur, auth));
    }

    [Fact]
    public void Entete_vapid_signe_et_verifiable()
    {
        var (publique, privee) = ChiffrementWebPush.NouvellesCles();
        var maintenant = DateTimeOffset.UtcNow;

        var entete = ChiffrementWebPush.EnteteVapid("https://fcm.googleapis.com/fcm/send/abc", publique, privee, "mailto:test@exemple.tn", maintenant);

        Assert.StartsWith("vapid t=", entete);
        Assert.EndsWith($", k={publique}", entete);
        var jwt = entete["vapid t=".Length..entete.IndexOf(',')].Split('.');
        var charge = JsonDocument.Parse(ChiffrementWebPush.DepuisBase64Url(jwt[1])).RootElement;
        Assert.Equal("https://fcm.googleapis.com", charge.GetProperty("aud").GetString());
        Assert.Equal("mailto:test@exemple.tn", charge.GetProperty("sub").GetString());
        Assert.InRange(charge.GetProperty("exp").GetInt64(), maintenant.ToUnixTimeSeconds(), maintenant.AddHours(24).ToUnixTimeSeconds());
        var cle = ChiffrementWebPush.DepuisBase64Url(publique);
        using var verif = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = cle[1..33], Y = cle[33..65] },
        });
        Assert.True(verif.VerifyData(Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), ChiffrementWebPush.DepuisBase64Url(jwt[2]), HashAlgorithmName.SHA256));
    }

    /// <summary>Déchiffrement RFC 8291 côté navigateur, écrit à part pour vérifier l'envoi.</summary>
    private static byte[] Dechiffrer(byte[] corps, ECDiffieHellman navigateur, byte[] auth)
    {
        var sel = corps[..16];
        Assert.Equal(4096u, BinaryPrimitives.ReadUInt32BigEndian(corps.AsSpan(16)));
        var longueurCle = corps[20];
        var cleServeur = corps[21..(21 + longueurCle)];
        var chiffre = corps[(21 + longueurCle)..];
        using var serveur = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = cleServeur[1..33], Y = cleServeur[33..65] },
        });
        var q = navigateur.ExportParameters(false).Q;
        byte[] cleNavigateur = [4, .. q.X!, .. q.Y!];
        var secret = navigateur.DeriveRawSecretAgreement(serveur.PublicKey);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth,
            [.. Encoding.ASCII.GetBytes("WebPush: info\0"), .. cleNavigateur, .. cleServeur]);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, sel);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var clair = new byte[chiffre.Length - 16];
        using var aes = new AesGcm(cek, 16);
        aes.Decrypt(nonce, chiffre[..^16], chiffre[^16..], clair);
        Assert.Equal(2, clair[^1]);
        return clair[..^1];
    }
}
