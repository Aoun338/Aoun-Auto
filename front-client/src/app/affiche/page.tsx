"use client";

import { useEffect, useState } from "react";
import QRCode from "qrcode";
import { Printer } from "lucide-react";
import { Button } from "@/components/ui/button";

/**
 * Affiche à imprimer pour le comptoir : le QR code ouvre l'appli sur la page d'arrivée.
 * L'adresse vient du site lui-même : imprimez-la depuis l'adresse publique (https://…), pas depuis localhost.
 */
export default function Affiche() {
  const [adresse, setAdresse] = useState("");
  const [svg, setSvg] = useState("");

  useEffect(() => {
    const cible = `${window.location.origin}/arrivee`;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setAdresse(cible);
    QRCode.toString(cible, { type: "svg", errorCorrectionLevel: "H", margin: 1, color: { dark: "#0b0c0e", light: "#ffffff" } })
      .then(setSvg)
      .catch(() => setSvg(""));
  }, []);

  const local = adresse.includes("localhost") || adresse.includes("127.0.0.1");

  return (
    <main className="mx-auto flex min-h-dvh max-w-[720px] flex-col items-center gap-6 bg-nuit px-6 py-10 print:min-h-0 print:max-w-none print:bg-white print:py-0 print:text-black">
      <div className="flex w-full flex-col items-center gap-6 rounded-[28px] border border-ligne bg-[linear-gradient(160deg,#17181b,#0b0c0e)] px-8 py-10 text-center print:border-0 print:bg-none">
        {/* eslint-disable-next-line @next/next/no-img-element -- logo SVG léger */}
        <img src="/logo/aoun-auto-logo-fond-sombre.svg" alt="Aoun Auto" width={220} height={68} className="h-16 w-auto print:hidden" />
        {/* eslint-disable-next-line @next/next/no-img-element -- logo SVG léger */}
        <img src="/logo/aoun-auto-logo-fond-clair.svg" alt="Aoun Auto" width={220} height={68} className="hidden h-16 w-auto print:block" />
        <h1 className="titre text-[40px] font-extrabold leading-tight">Scannez,<br />votre carte fidélité est prête.</h1>
        <p className="max-w-md text-lg text-gris print:text-neutral-600">Vos tampons, vos cadeaux et les promos du garage, directement sur votre téléphone.</p>
        <div className="rounded-[24px] bg-white p-4 shadow-[0_20px_60px_-20px_rgba(200,16,46,.6)] print:shadow-none">
          {svg
            ? <div className="size-[300px] [&>svg]:size-full" role="img" aria-label={`QR code vers ${adresse}`} dangerouslySetInnerHTML={{ __html: svg }} />
            : <div className="size-[300px]" />}
        </div>
        <ol className="grid gap-2 text-left text-base text-gris-2 print:text-neutral-700">
          <li>1. Ouvrez l&apos;appareil photo et visez le code.</li>
          <li>2. Entrez votre numéro, puis le code reçu sur WhatsApp.</li>
          <li>3. Activez les notifications pour recevoir nos promos.</li>
        </ol>
        <p className="text-sm text-gris print:text-neutral-500">{adresse.replace(/^https?:\/\//, "")}</p>
      </div>
      {local && (
        <p role="alert" className="rounded-2xl border border-[#4a1520] bg-[#2a0910] px-4 py-3 text-sm text-rose print:hidden">
          Cette page est ouverte en local : le QR code mène à {adresse}, que les clients ne peuvent pas ouvrir. Imprimez-la depuis l&apos;adresse publique du site.
        </p>
      )}
      <Button type="button" onClick={() => window.print()} className="print:hidden"><Printer className="size-5" aria-hidden="true" /> Imprimer l&apos;affiche</Button>
    </main>
  );
}
