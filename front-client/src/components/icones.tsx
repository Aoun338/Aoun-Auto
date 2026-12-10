// Icônes et silhouettes dessinées pour l'appli (trait, couleur du texte).

export function Silhouette({ type, className }: { type: string; className?: string }) {
  // w, h, tracé de la caisse, roues (x1, x2, y, rayon)
  const traces: Record<string, [number, number, string, number, number, number, number]> = {
    citadine: [46, 22, "M6 17h34v-5l-5-1-5-6H15l-6 6-3 1z", 13, 33, 17, 3],
    compacte: [52, 22, "M4 17h44v-5l-6-1-6-6H16l-7 6-5 1z", 13, 39, 17, 3],
    berline: [60, 22, "M3 17h54v-4l-9-2-7-6H21l-8 6-10 2z", 14, 46, 17, 3],
    suv: [56, 26, "M3 21h50v-7l-6-2-6-8H14l-6 8-5 2z", 14, 42, 21, 3.5],
    "grand-suv": [62, 28, "M3 22h56v-9l-6-2-5-8H12l-5 8-4 2z", 15, 47, 22, 4],
    utilitaire: [62, 30, "M3 24h56V4H16l-8 9-5 2z", 15, 47, 24, 4],
  };
  const [w, h, d, x1, x2, y, r] = traces[type] ?? traces.berline;
  return (
    <svg width={w} height={h} viewBox={`0 0 ${w} ${h}`} fill="none" stroke="currentColor" strokeWidth={1.6}
      strokeLinejoin="round" aria-hidden="true" className={className}>
      <path d={d} />
      <circle cx={x1} cy={y} r={r} />
      <circle cx={x2} cy={y} r={r} />
    </svg>
  );
}

export function IconeWhatsApp({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" strokeWidth={1.7} strokeLinecap="round"
      strokeLinejoin="round" aria-hidden="true" className={className}>
      <path d="M20 11.5a8 8 0 0 1-11.8 7L4 20l1.5-4.1A8 8 0 1 1 20 11.5z" />
    </svg>
  );
}
