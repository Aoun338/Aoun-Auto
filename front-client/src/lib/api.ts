// Appels à l'API .NET. Le jeton (connexion par code WhatsApp) reste dans le navigateur du client.

const CLE_JETON = "aa_jeton";

export class ErreurApi extends Error {
  constructor(public statut: number, message: string) {
    super(message);
  }
}

export const jeton = {
  lire: () => (typeof window === "undefined" ? null : window.localStorage.getItem(CLE_JETON)),
  ecrire: (valeur: string) => window.localStorage.setItem(CLE_JETON, valeur),
  effacer: () => window.localStorage.removeItem(CLE_JETON),
};

const messages: Record<number, string> = {
  401: "Votre session a expiré : reconnectez-vous.",
  403: "Accès réservé aux clients.",
  429: "Trop de tentatives : réessayez dans quelques minutes.",
};

export async function api<T>(chemin: string, options: { methode?: string; corps?: unknown; formulaire?: FormData; entetes?: Record<string, string> } = {}): Promise<T> {
  const entetes: Record<string, string> = { Accept: "application/json", ...options.entetes };
  const valeur = jeton.lire();
  if (valeur) entetes.Authorization = `Bearer ${valeur}`;
  if (options.corps !== undefined) entetes["Content-Type"] = "application/json";

  let reponse: Response;
  try {
    reponse = await fetch(chemin, {
      method: options.methode ?? "GET",
      headers: entetes,
      // Un formulaire (photo) part tel quel : le navigateur ajoute lui-même le type de contenu.
      body: options.formulaire ?? (options.corps === undefined ? undefined : JSON.stringify(options.corps)),
    });
  } catch {
    throw new ErreurApi(0, "Connexion impossible : vérifiez votre réseau.");
  }

  if (!reponse.ok) {
    let message = messages[reponse.status] ?? "Une erreur est survenue, réessayez.";
    try {
      const corps = await reponse.json();
      if (corps?.erreur) message = corps.erreur;
    } catch {
      /* corps vide */
    }
    throw new ErreurApi(reponse.status, message);
  }
  if (reponse.status === 204) return undefined as T;
  return (await reponse.json()) as T;
}
