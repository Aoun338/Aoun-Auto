// Écran de démarrage : logo et couleurs du garage avant que Blazor soit prêt.
// L'identité vue la dernière fois est gardée sur l'appareil : elle s'affiche tout de suite, puis l'API la met à jour.
(() => {
    const CLE = 'aoun.demarrage';
    const marque = document.getElementById('demarrage-marque');
    const texte = document.getElementById('demarrage-texte');
    const ecran = marque.parentElement;
    let affiche = '';

    // Même règle que EtatGarage.Logo : le logo fourni avec l'appli ne sert qu'à Aoun Auto.
    const resumer = ({ nom, identite }) => ({
        nom,
        logo: identite?.images?.logo ?? (identite?.aounAuto ? 'img/logo/aoun-auto-logo-fond-sombre.svg' : null),
        barre: identite?.couleurs?.barre ?? null,
        action: identite?.couleurs?.action ?? null,
    });

    function afficher(garage) {
        const cle = JSON.stringify(garage);
        if (cle === affiche) return;
        affiche = cle;
        for (const [variable, valeur] of [['--aa-nuit', garage.barre], ['--aa-action', garage.action]])
            valeur ? ecran.style.setProperty(variable, valeur) : ecran.style.removeProperty(variable);
        if (garage.logo) {
            const image = new Image();
            image.alt = garage.nom;
            image.onerror = () => { marque.textContent = garage.nom; };
            image.src = garage.logo;
            marque.replaceChildren(image);
        } else {
            marque.textContent = garage.nom;
        }
    }

    // Le stockage peut être bloqué ou abîmé : l'écran reste alors sans logo jusqu'à la réponse de l'API.
    try {
        const garde = JSON.parse(localStorage.getItem(CLE));
        if (garde?.nom) afficher(garde);
    } catch { }

    fetch('api/garage')
        .then(reponse => reponse.ok ? reponse.json() : null)
        .then(donnees => {
            if (!donnees?.nom) return;
            const garage = resumer(donnees);
            afficher(garage);
            localStorage.setItem(CLE, JSON.stringify(garage));
        })
        .catch(() => { });

    // Tout est téléchargé : Blazor démarre, ce qui prend encore quelques secondes sur un téléphone.
    const racine = document.documentElement;
    const suivi = new MutationObserver(() => {
        if (parseFloat(racine.style.getPropertyValue('--blazor-load-percentage')) < 100) return;
        texte.textContent = 'Ouverture…';
        suivi.disconnect();
    });
    suivi.observe(racine, { attributes: true, attributeFilter: ['style'] });
})();
