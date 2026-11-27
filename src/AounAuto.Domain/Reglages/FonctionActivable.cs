namespace AounAuto.Domain.Reglages;

/// <summary>Interrupteur d'une fonctionnalité, modifiable sans redéployer (table FeatureFlags).</summary>
public class FonctionActivable
{
    public const string AgentWhatsApp = "agent-whatsapp";

    public string Cle { get; set; } = "";
    public bool Active { get; set; }
}
