// Formulaires : amener l'utilisateur sur un champ (défilement doux puis focus), par exemple le premier champ à corriger.
export function allerAuChamp(id) {
    const bloc = document.getElementById(id);
    if (!bloc) return;
    const reduit = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    bloc.scrollIntoView({ behavior: reduit ? 'auto' : 'smooth', block: 'center' });
    const cible = bloc.matches('input, textarea, select, button, [tabindex]')
        ? bloc
        : bloc.querySelector('input:not([type=hidden]):not([disabled]), textarea:not([disabled]), select:not([disabled]), button:not([disabled]), [tabindex]:not([tabindex="-1"])');
    (cible ?? bloc).focus({ preventScroll: true });
}
