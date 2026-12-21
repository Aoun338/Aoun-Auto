// Enregistre sur l'appareil un fichier reçu de l'API (le lien direct ne peut pas envoyer le jeton de connexion).
export function telecharger(nom, type, octets) {
    const url = URL.createObjectURL(new Blob([octets], { type }));
    const lien = document.createElement('a');
    lien.href = url;
    lien.download = nom;
    document.body.appendChild(lien);
    lien.click();
    lien.remove();
    setTimeout(() => URL.revokeObjectURL(url), 10000);
}
