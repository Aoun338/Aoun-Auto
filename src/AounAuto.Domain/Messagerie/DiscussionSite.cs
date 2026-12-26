namespace AounAuto.Domain.Messagerie;

/// <summary>Ce dont l'agent a besoin pour répondre, que le client écrive sur WhatsApp ou sur le site.</summary>
public interface IEchangeAgent
{
    Guid Id { get; }
    StatutConversation Statut { get; set; }
    string? RaisonATraiter { get; set; }
}

/// <summary>
/// Discussion ouverte dans la fenêtre de chat du site client. Le visiteur n'a pas forcément de compte :
/// il est reconnu par un jeton tiré au hasard, gardé dans son navigateur (la base n'en garde que l'empreinte).
/// </summary>
public class DiscussionSite : IEchangeAgent
{
    public const int PhotosMaximum = 6;
    public const int MessagesClientMaximum = 100;
    public const int NomMaximum = 100;
    public const int VoitureMaximum = 100;

    public Guid Id { get; set; }
    public string JetonHache { get; set; } = "";
    public StatutConversation Statut { get; set; } = StatutConversation.Agent;
    public string? RaisonATraiter { get; set; }

    /// <summary>Le garage doit répondre : l'assistant a passé la main, ou le visiteur a réécrit après une réponse du gérant.</summary>
    public bool AttendReponse { get; set; }

    /// <summary>Laissés par le visiteur pour être rappelé.</summary>
    public string? Nom { get; set; }
    public string? Telephone { get; set; }
    public string? Voiture { get; set; }

    /// <summary>Vrai si le numéro vient d'un client connecté par code ; faux s'il a seulement été saisi.</summary>
    public bool TelephoneVerifie { get; set; }

    public DateTimeOffset CreeLe { get; set; }
    public DateTimeOffset DernierMessageLe { get; set; }

    /// <summary>L'humain est demandé : la raison la plus récente remplace l'ancienne.</summary>
    public void PasserAuGarage(string raison)
    {
        // Si le gérant répond déjà lui-même, l'assistant reste silencieux.
        if (Statut == StatutConversation.Agent)
            Statut = StatutConversation.ATraiter;
        RaisonATraiter = raison.Length > Conversation.LongueurRaisonMax ? raison[..Conversation.LongueurRaisonMax] : raison;
        AttendReponse = true;
    }
}

/// <summary>Ce que la fenêtre de chat affiche sous un message.</summary>
public enum ActionChat
{
    /// <summary>Bouton vers la réservation en ligne.</summary>
    Reserver = 1,
    /// <summary>Petit formulaire : prénom, téléphone, voiture.</summary>
    Coordonnees = 2,
}

public class MessageSite
{
    public const int TexteMaximum = 1000;

    public Guid Id { get; set; }
    public Guid DiscussionId { get; set; }

    /// <summary>Ordre d'arrivée, donné par la base (deux messages peuvent avoir la même heure).</summary>
    public long Numero { get; set; }
    public AuteurMessage Auteur { get; set; }
    public string Texte { get; set; } = "";
    public ActionChat? Action { get; set; }

    /// <summary>Photo envoyée par le visiteur (nom du fichier sur le disque), sinon null.</summary>
    public string? PhotoFichier { get; set; }
    public string? PhotoType { get; set; }
    public DateTimeOffset Le { get; set; }
}
