// Retour à la page demandée après la connexion.

/** Page à ouvrir après la connexion : seulement un chemin du site (jamais une autre adresse), l'accueil sinon. */
export function retourSur(chemin: string | null | undefined) {
  if (!chemin || !/^\/(?![/\\])[\w\-/?=&%.]*$/.test(chemin) || chemin.startsWith("/connexion")) return "/";
  return chemin;
}

export const lienConnexion = (retour?: string) => {
  const sur = retourSur(retour);
  return sur === "/" ? "/connexion" : `/connexion?retour=${encodeURIComponent(sur)}`;
};
