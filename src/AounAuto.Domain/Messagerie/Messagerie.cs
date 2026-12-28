namespace AounAuto.Domain.Messagerie;

/// <summary>Client connu par son numéro WhatsApp (créé au premier message, sans compte).</summary>
public class Client
{
    public Guid Id { get; set; }
    public string Telephone { get; set; } = "";
    public string? Nom { get; set; }
    public DateTimeOffset CreeLe { get; set; }

    /// <summary>Saisie une fois par le client ; ensuite seul l'admin la corrige.</summary>
    public DateOnly? DateNaissance { get; set; }

    /// <summary>Accord du client pour recevoir les offres sur WhatsApp (règle Meta pour les messages marketing).</summary>
    public bool AccepteOffres { get; set; }
    public DateTimeOffset? AccepteOffresLe { get; set; }

    /// <summary>Numéro de membre imprimé sur la carte fidélité (1, 2, 3… dans l'ordre d'arrivée), donné par la base.</summary>
    public int NumeroMembre { get; set; }
}

public enum StatutConversation
{
    /// <summary>L'agent répond.</summary>
    Agent = 1,
    /// <summary>L'agent a passé la main : le gérant doit répondre.</summary>
    ATraiter = 2,
    /// <summary>Le gérant a repris la conversation : l'agent se tait.</summary>
    Gerant = 3,
}

/// <summary>Une conversation WhatsApp par client.</summary>
public class Conversation
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public StatutConversation Statut { get; set; } = StatutConversation.Agent;
    public DateTimeOffset DernierMessageLe { get; set; }

    /// <summary>Dernier message du client : ouvre la fenêtre de 24 h de réponse libre (règle Meta).</summary>
    public DateTimeOffset? DernierMessageClientLe { get; set; }

    public string? RaisonATraiter { get; set; }

    /// <summary>Heure d'enregistrement du dernier message client auquel l'agent a répondu (évite doublons et oublis).</summary>
    public DateTimeOffset? DernierEntrantTraiteLe { get; set; }

    public const int LongueurRaisonMax = 500;
}

public enum SensMessage
{
    Entrant = 1,
    Sortant = 2,
}

public enum AuteurMessage
{
    Client = 1,
    Agent = 2,
    Gerant = 3,
}

public class MessageWhatsApp
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public SensMessage Sens { get; set; }
    public AuteurMessage Auteur { get; set; }
    public string Texte { get; set; } = "";

    /// <summary>Identifiant du message chez Meta (« wamid… ») : évite de traiter deux fois le même message.</summary>
    public string? IdMeta { get; set; }

    /// <summary>Heure d'envoi ou de réception indiquée par Meta (affichée au gérant).</summary>
    public DateTimeOffset Le { get; set; }

    /// <summary>Heure d'enregistrement par le serveur : sert à ordonner les échanges pour l'agent.</summary>
    public DateTimeOffset RecuLe { get; set; }

    /// <summary>Raison donnée par Meta quand un message accepté n'a finalement pas été livré ; null = pas d'échec connu.</summary>
    public string? EchecLivraison { get; set; }

    public const int LongueurEchecMax = 300;
}

/// <summary>Trace de chaque outil utilisé par l'agent (table AgentLogs).</summary>
public class JournalAgent
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Outil { get; set; } = "";
    public string Entree { get; set; } = "";
    public string Sortie { get; set; } = "";
    public DateTimeOffset Le { get; set; }
}
