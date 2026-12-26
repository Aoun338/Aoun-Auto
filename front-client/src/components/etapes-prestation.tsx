import { cn } from "@/lib/utils";
import type { EtapeClient } from "@/lib/types";

/** Le déroulé d'une prestation : étapes numérotées, reliées par un trait. */
export function EtapesPrestation({ etapes, className }: { etapes: EtapeClient[]; className?: string }) {
  return (
    <ol className={cn("flex flex-col", className)}>
      {etapes.map((e, i) => (
        <li key={e.titre} className="relative flex gap-3.5 pb-5 last:pb-0">
          {i < etapes.length - 1 && <span aria-hidden="true" className="absolute bottom-0 left-[15px] top-8 w-px bg-white/15" />}
          <span aria-hidden="true" className="titre grid size-8 shrink-0 place-items-center rounded-full border border-rouge-vif/60 bg-rouge-vif/10 text-[13px] font-bold">{i + 1}</span>
          <div className="pt-1">
            <p className="text-[15px] font-semibold leading-snug">{e.titre}</p>
            <p className="mt-0.5 text-sm leading-relaxed text-[#b9b9b9]">{e.detail}</p>
          </div>
        </li>
      ))}
    </ol>
  );
}
