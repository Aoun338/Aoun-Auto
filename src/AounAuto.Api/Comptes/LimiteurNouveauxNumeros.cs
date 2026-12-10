namespace AounAuto.Api.Comptes;

/// <summary>
/// Limite les codes envoyés à des numéros sans compte (inscription ouverte) : chaque code coûte un message WhatsApp.
/// Fenêtre fixe d'une heure, en mémoire (une seule instance de l'API).
/// </summary>
public sealed class LimiteurNouveauxNumeros(TimeProvider horloge)
{
    private static readonly TimeSpan Fenetre = TimeSpan.FromHours(1);
    private readonly Lock _verrou = new();
    private DateTimeOffset _debut = DateTimeOffset.MinValue;
    private int _compte;

    public bool Autoriser(int limiteParHeure)
    {
        lock (_verrou)
        {
            var maintenant = horloge.GetUtcNow();
            if (maintenant - _debut >= Fenetre)
            {
                _debut = maintenant;
                _compte = 0;
            }
            if (_compte >= limiteParHeure)
                return false;
            _compte++;
            return true;
        }
    }
}
