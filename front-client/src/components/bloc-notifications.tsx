"use client";

import { useEffect, useState } from "react";
import { Bell, BellOff, Check, Share } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte } from "@/components/communs";
import { ErreurApi } from "@/lib/api";
import { activerNotifications, desactiverNotifications, etatNotifications, type EtatNotifications } from "@/lib/notifications";

/** Activer les notifications du navigateur, avec les explications propres à l'iPhone. */
export function BlocNotifications({ compact = false, onChange }: { compact?: boolean; onChange?: (etat: EtatNotifications) => void }) {
  const [etat, setEtat] = useState<EtatNotifications>("chargement");
  const [envoi, setEnvoi] = useState(false);
  const [erreur, setErreur] = useState<string | null>(null);

  useEffect(() => {
    let annule = false;
    etatNotifications().then((e) => { if (!annule) setEtat(e); }).catch(() => { if (!annule) setEtat("non-supporte"); });
    return () => { annule = true; };
  }, []);

  async function changer(action: () => Promise<EtatNotifications>) {
    setErreur(null);
    setEnvoi(true);
    try {
      const nouvel = await action();
      setEtat(nouvel);
      onChange?.(nouvel);
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Les notifications n'ont pas pu être activées sur ce téléphone.");
    } finally {
      setEnvoi(false);
    }
  }

  if (etat === "chargement") return null;

  const cadre = "rounded-[20px] border border-ligne bg-carte p-4";
  if (etat === "actif") {
    return (
      <div className={`${cadre} flex items-center gap-3`}>
        <span className="grid size-10 shrink-0 place-items-center rounded-full bg-creme text-rouge"><Check className="size-5" strokeWidth={2.6} aria-hidden="true" /></span>
        <p className="flex-1 text-sm">Notifications activées : vous recevrez les offres du garage sur ce téléphone.</p>
        {!compact && (
          <button type="button" disabled={envoi} onClick={() => changer(desactiverNotifications)}
            className="min-h-11 shrink-0 px-2 text-xs font-semibold text-gris underline-offset-2 hover:underline">Désactiver</button>
        )}
      </div>
    );
  }
  if (etat === "ios-a-installer") {
    return (
      <div className={cadre}>
        <p className="flex items-center gap-2 font-semibold"><Bell className="size-5 text-rouge-clair" aria-hidden="true" /> Recevoir les offres sur votre iPhone</p>
        <ol className="mt-2 list-decimal space-y-1 pl-5 text-sm text-gris">
          <li>Touchez <Share className="inline size-4 align-[-2px]" aria-label="Partager" /> en bas de Safari.</li>
          <li>Choisissez « Sur l&apos;écran d&apos;accueil ».</li>
          <li>Ouvrez l&apos;appli depuis la nouvelle icône, puis activez les notifications.</li>
        </ol>
      </div>
    );
  }
  if (etat === "refuse") {
    return (
      <div className={`${cadre} flex items-start gap-3`}>
        <BellOff className="mt-0.5 size-5 shrink-0 text-gris" aria-hidden="true" />
        <p className="text-sm text-gris">Les notifications sont bloquées pour ce site. Pour les recevoir, autorisez-les dans les réglages du navigateur.</p>
      </div>
    );
  }
  if (etat === "non-supporte") {
    return compact ? null : (
      <p className={`${cadre} text-sm text-gris`}>Ce navigateur ne reçoit pas les notifications. Les offres vous arriveront sur WhatsApp si vous les acceptez.</p>
    );
  }
  return (
    <div className={cadre}>
      <p className="flex items-center gap-2 font-semibold"><Bell className="size-5 text-rouge-clair" aria-hidden="true" /> Promos et cadeaux sur votre téléphone</p>
      <p className="mt-1 text-sm text-gris">Une notification quand le garage a une offre pour vous. Vous pouvez l&apos;arrêter à tout moment.</p>
      {erreur && <div className="mt-3"><Alerte>{erreur}</Alerte></div>}
      <Button type="button" variant="contour" size="moyen" className="mt-3 w-full" disabled={envoi} onClick={() => changer(activerNotifications)}>
        <Bell className="size-[18px]" aria-hidden="true" /> Activer les notifications
      </Button>
    </div>
  );
}
