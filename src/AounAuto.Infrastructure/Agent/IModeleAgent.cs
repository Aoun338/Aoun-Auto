using System.Text.Json;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Un outil que le modèle peut appeler ; le schéma d'entrée est un JSON Schema d'objet.</summary>
public sealed record OutilDefinition(string Nom, string Description, JsonElement SchemaEntree);

public sealed record AppelOutil(string Id, string Nom, JsonElement Entree);

public sealed record ResultatOutil(string IdAppel, string Contenu);

/// <summary>Échanges de la conversation, indépendants du fournisseur d'IA.</summary>
public abstract record MessageAgent;

public sealed record MessageUtilisateur(string Texte) : MessageAgent;

public sealed record MessageAssistant(string? Texte, IReadOnlyList<AppelOutil> Appels) : MessageAgent;

public sealed record ResultatsOutils(IReadOnlyList<ResultatOutil> Resultats) : MessageAgent;

/// <summary>Un modèle de langage capable d'appeler des outils (Claude, Ollama, ou un faux pour les tests).</summary>
public interface IModeleAgent
{
    Task<MessageAssistant> RepondreAsync(string consignes, IReadOnlyList<MessageAgent> historique,
        IReadOnlyList<OutilDefinition> outils, CancellationToken ct);
}
