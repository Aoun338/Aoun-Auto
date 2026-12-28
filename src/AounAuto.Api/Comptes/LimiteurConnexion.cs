using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace AounAuto.Api.Comptes;

/// <summary>
/// Limites de la connexion, en mémoire (une seule instance de l'API). Une seule personne ne doit pouvoir bloquer
/// ni les inscriptions de tous, ni la connexion de l'admin en demandant des codes sur son numéro.
/// Les limites par adresse restent larges : au garage, tous les clients partagent le même Wi-Fi.
/// </summary>
public sealed class LimiteurConnexion : IDisposable
{
    public const int CodesParNumeroEtAdresse = 3;
    public const int CodesParNumero = 12;
    public const int CodesParAdresse = 30;
    public const int NouveauxNumerosParAdresse = 10;
    public const int EssaisParAdresse = 60;

    private static readonly TimeSpan DixMinutes = TimeSpan.FromMinutes(10);
    private readonly PartitionedRateLimiter<string> _numeroEtAdresse = Creer(CodesParNumeroEtAdresse, DixMinutes);
    private readonly PartitionedRateLimiter<string> _numero = Creer(CodesParNumero, DixMinutes);
    private readonly PartitionedRateLimiter<string> _adresse = Creer(CodesParAdresse, DixMinutes);
    private readonly PartitionedRateLimiter<string> _nouveaux = Creer(NouveauxNumerosParAdresse, TimeSpan.FromHours(1));
    private readonly PartitionedRateLimiter<string> _essais = Creer(EssaisParAdresse, DixMinutes);

    /// <summary>Demande de code. Une demande refusée pour son adresse ne compte pas dans la limite du numéro.</summary>
    public bool AutoriserCode(string telephone, IPAddress? ip)
    {
        var adresse = Cle(ip);
        return Prendre(_adresse, adresse) && Prendre(_numeroEtAdresse, $"{telephone}|{adresse}") && Prendre(_numero, telephone);
    }

    /// <summary>Code vers un numéro sans compte (inscription).</summary>
    public bool AutoriserNouveau(IPAddress? ip) => Prendre(_nouveaux, Cle(ip));

    /// <summary>Essai d'un code reçu.</summary>
    public bool AutoriserEssai(IPAddress? ip) => Prendre(_essais, Cle(ip));

    public void Dispose()
    {
        foreach (var limiteur in new[] { _numeroEtAdresse, _numero, _adresse, _nouveaux, _essais })
            limiteur.Dispose();
    }

    /// <summary>En IPv6, un abonné dispose d'un /64 entier : on compte le réseau, pas l'adresse.</summary>
    private static string Cle(IPAddress? ip)
    {
        if (ip is null)
            return "";
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        return ip.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(ip.GetAddressBytes().AsSpan(0, 8)) : ip.ToString();
    }

    private static bool Prendre(PartitionedRateLimiter<string> limiteur, string cle)
    {
        using var bail = limiteur.AttemptAcquire(cle);
        return bail.IsAcquired;
    }

    private static PartitionedRateLimiter<string> Creer(int maximum, TimeSpan fenetre) => PartitionedRateLimiter.Create<string, string>(
        cle => RateLimitPartition.GetFixedWindowLimiter(cle, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = maximum,
            Window = fenetre,
            QueueLimit = 0,
        }));
}
