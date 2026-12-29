namespace AounAuto.Domain.Reglages;

/// <summary>Interrupteur d'une fonctionnalité, modifiable sans redéployer (table FeatureFlags).</summary>
public class FonctionActivable
{
    public const string AgentWhatsApp = "agent-whatsapp";

    /// <summary>L'IA de la fenêtre de chat du site ; coupée, les raccourcis marchent encore et le garage répond lui-même.</summary>
    public const string AssistantSite = "assistant-site";

    public string Cle { get; set; } = "";
    public bool Active { get; set; }
}
