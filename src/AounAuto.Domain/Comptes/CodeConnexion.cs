namespace AounAuto.Domain.Comptes;

/// <summary>Code à usage unique envoyé au téléphone ; seule son empreinte est gardée.</summary>
public class CodeConnexion
{
    public const int EssaisMaximum = 5;
    public static readonly TimeSpan Validite = TimeSpan.FromMinutes(5);

    public Guid Id { get; set; }
    public string Telephone { get; set; } = "";
    public string CodeHache { get; set; } = "";
    public DateTimeOffset ExpireLe { get; set; }
    public int Essais { get; set; }
    public bool Utilise { get; set; }
}
