// Vue 3D de l'inspection : une voiture dessinée par le code (aucun modèle à télécharger, aucun droit à payer),
// à la taille de la catégorie du véhicule et à sa couleur. On la fait tourner au doigt ; un toucher sans glisser
// place un point et renvoie à Blazor la zone (avant, arrière, côtés, toit, vitres, jantes) et le point (x, y, z).
// Repère : x = largeur (+x = côté gauche du conducteur), y = hauteur, z = longueur (+z = avant).
import * as THREE from '../lib/three/three.module.min.js';
import { OrbitControls } from '../lib/three/OrbitControls.js';
import { GLTFLoader } from '../lib/three/GLTFLoader.js';
import { RoomEnvironment } from '../lib/three/RoomEnvironment.js';
import { MeshoptDecoder } from '../lib/three/meshopt_decoder.module.js';

// Vrais modèles 3D (facultatifs) : wwwroot/modeles3d/modeles.json associe un fichier .glb à un modèle du catalogue
// (clé "modele-<Id>", ex. "modele-10" = Peugeot 208) ou, à défaut, à une catégorie ("berline", "suv"…) :
// { "modele-10": { "fichier": "peugeot-208.glb", "rotationY": 0, "peinture": ["Paint"] }, "berline": { … } }.
// La voiture est mise à la taille de la catégorie, la peinture prend la couleur du véhicule.
// Sans fichier (ou s'il ne charge pas), la voiture dessinée reste. Crédits : page /credits-photos.
let manifeste = null;
function chargerManifeste() {
    manifeste ??= fetch('modeles3d/modeles.json', { cache: 'no-cache' })
        .then(r => r.ok ? r.json() : {})
        .catch(() => ({}));
    return manifeste;
}
const chargeur = new GLTFLoader().setMeshoptDecoder(MeshoptDecoder); // fichiers compressés avec gltf-transform (meshopt)
const modelesCharges = new Map();
function chargerModele(fichier) {
    if (!modelesCharges.has(fichier))
        modelesCharges.set(fichier, chargeur.loadAsync('modeles3d/' + fichier).then(g => g.scene).catch(() => null));
    return modelesCharges.get(fichier);
}

// Directions de caméra pour montrer une zone choisie dans la liste.
const DIRECTIONS = {
    Avant: [0.45, 0.45, 1], Arriere: [-0.45, 0.45, -1],
    CoteGauche: [1, 0.35, 0.05], CoteDroit: [-1, 0.35, 0.05],
    Toit: [0.35, 1.6, 0.45], Jantes: [1, 0.12, 0.55], Vitres: [0.55, 0.55, 1],
};

// Dimensions (m) et profil par catégorie : longueur du capot, du pare-brise, de la lunette et du coffre en part de la longueur.
const GABARITS = {
    'citadine':   { L: 3.70, W: 1.66, H: 1.46, capot: 0.20, parebrise: 0.17, lunette: 0.09, coffre: 0.05 },
    'compacte':   { L: 4.25, W: 1.79, H: 1.45, capot: 0.24, parebrise: 0.16, lunette: 0.12, coffre: 0.06 },
    'berline':    { L: 4.70, W: 1.82, H: 1.44, capot: 0.26, parebrise: 0.14, lunette: 0.13, coffre: 0.17 },
    'suv':        { L: 4.50, W: 1.86, H: 1.66, capot: 0.24, parebrise: 0.12, lunette: 0.06, coffre: 0.04 },
    'grand-suv':  { L: 4.90, W: 1.96, H: 1.82, capot: 0.25, parebrise: 0.11, lunette: 0.04, coffre: 0.03 },
    'utilitaire': { L: 4.95, W: 1.96, H: 2.05, capot: 0.13, parebrise: 0.12, lunette: 0.00, coffre: 0.00 },
};

const vues = new Map();
let suivant = 1;

export function creer(element, dotnet, options) {
    if (!webglDisponible()) return 0;
    const id = suivant++;
    const scene = new THREE.Scene();
    scene.background = new THREE.Color(0xF1F5F9);

    const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 100);
    const rendu = new THREE.WebGLRenderer({ antialias: true });
    rendu.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    rendu.toneMapping = THREE.ACESFilmicToneMapping;
    rendu.toneMappingExposure = 1.0;
    // Reflets d'un studio : c'est ce qui donne l'aspect d'une vraie peinture de carrosserie.
    const pmrem = new THREE.PMREMGenerator(rendu);
    scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
    pmrem.dispose();
    element.appendChild(rendu.domElement);
    rendu.domElement.style.touchAction = 'none';

    scene.add(new THREE.HemisphereLight(0xffffff, 0x94A3B8, 0.6));
    const soleil = new THREE.DirectionalLight(0xffffff, 1.2);
    soleil.position.set(4, 8, 6);
    scene.add(soleil);
    const contre = new THREE.DirectionalLight(0xffffff, 0.6);
    contre.position.set(-5, 4, -6);
    contre.intensity = 0.4;
    scene.add(contre);

    const ombre = new THREE.Mesh(new THREE.CircleGeometry(1, 48), new THREE.MeshBasicMaterial({ color: 0x0F172A, transparent: true, opacity: 0.12 }));
    ombre.rotation.x = -Math.PI / 2;
    ombre.position.y = 0.001;
    scene.add(ombre);

    const controles = new OrbitControls(camera, rendu.domElement);
    controles.enableDamping = true;
    controles.enablePan = false;
    controles.maxPolarAngle = Math.PI * 0.49;

    const vue = { id, element, dotnet, scene, camera, rendu, controles, ombre, voiture: null, gabarit: null, reperes: new THREE.Group(), choix: null, anim: null, degats: options.degats || [] };
    scene.add(vue.reperes);
    vues.set(id, vue);

    construireVoiture(vue, options.gabarit, options.couleur);
    poserReperes(vue, options.degats || []);
    cadrer(vue);
    vue.modele = options.modele;
    remplacerParModele(vue);

    // Toucher sans glisser = poser un point.
    let depart = null;
    rendu.domElement.addEventListener('pointerdown', e => { depart = { x: e.clientX, y: e.clientY }; vue.anim = null; });
    rendu.domElement.addEventListener('pointerup', e => {
        if (!depart || !options.modifiable) return;
        const bouge = Math.hypot(e.clientX - depart.x, e.clientY - depart.y);
        depart = null;
        if (bouge < 6) toucher(vue, e);
    });

    vue.redim = new ResizeObserver(() => redimensionner(vue));
    vue.redim.observe(element);
    redimensionner(vue);
    rendu.setAnimationLoop(() => { animer(vue); controles.update(); rendu.render(scene, camera); });
    return id;
}

// Tourne la voiture (la caméra) pour montrer une zone choisie dans la liste « Où ? ».
export function montrerZone(id, zone) {
    const vue = vues.get(id);
    const d = DIRECTIONS[zone];
    if (!vue || !d) return;
    const cible = vue.controles.target;
    const distance = vue.camera.position.distanceTo(cible);
    const direction = new THREE.Vector3(...d).normalize();
    if (zone === 'Jantes' && vue.camera.position.x < 0) direction.x = -direction.x; // garder le côté déjà visible
    const arrivee = cible.clone().addScaledVector(direction, distance);
    arrivee.y = Math.max(arrivee.y, 0.35);
    const reduit = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    if (reduit) { vue.camera.position.copy(arrivee); return; }
    vue.anim = { depart: vue.camera.position.clone().sub(cible), arrivee: arrivee.sub(cible), t0: performance.now(), duree: 700 };
}

function animer(vue) {
    const a = vue.anim;
    if (!a) return;
    const t = Math.min(1, (performance.now() - a.t0) / a.duree);
    const k = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
    // Interpolation sur la sphère autour de la voiture, pour tourner autour et non passer au travers.
    const r = a.depart.length() + (a.arrivee.length() - a.depart.length()) * k;
    const dir = new THREE.Vector3().copy(a.depart).normalize().lerp(a.arrivee.clone().normalize(), k);
    if (dir.lengthSq() < 1e-6) dir.set(0, 1, 0);
    vue.camera.position.copy(vue.controles.target).addScaledVector(dir.normalize(), r);
    if (t >= 1) vue.anim = null;
}

export function mettreAJour(id, options) {
    const vue = vues.get(id);
    if (!vue) return;
    vue.degats = options.degats || [];
    if (options.gabarit !== vue.cle || options.modele !== vue.modele) {
        vue.modele = options.modele;
        construireVoiture(vue, options.gabarit, options.couleur);
        cadrer(vue);
        remplacerParModele(vue);
    } else if (options.couleur !== vue.couleur) {
        peindre(vue, options.couleur);
    }
    poserReperes(vue, vue.degats);
    if (!options.point) poserChoix(vue, null);
}

export function detruire(id) {
    const vue = vues.get(id);
    if (!vue) return;
    vues.delete(id);
    vue.redim.disconnect();
    vue.rendu.setAnimationLoop(null);
    vue.controles.dispose();
    vue.scene.traverse(o => { o.geometry?.dispose(); o.material?.dispose?.(); });
    vue.rendu.dispose();
    vue.rendu.domElement.remove();
}

function webglDisponible() {
    try {
        const c = document.createElement('canvas');
        return !!(window.WebGLRenderingContext && (c.getContext('webgl2') || c.getContext('webgl')));
    } catch {
        return false;
    }
}

function redimensionner(vue) {
    const l = vue.element.clientWidth || 300, h = vue.element.clientHeight || 300;
    vue.rendu.setSize(l, h, false);
    vue.rendu.domElement.style.width = '100%';
    vue.rendu.domElement.style.height = '100%';
    vue.camera.aspect = l / h;
    vue.camera.updateProjectionMatrix();
}

function cadrer(vue) {
    const g = vue.gabarit;
    const distance = g.L * 1.55 + 1.5;
    vue.camera.position.set(distance * 0.62, g.H * 1.35 + 0.8, distance * 0.78);
    vue.controles.target.set(0, g.H * 0.45, 0);
    vue.controles.minDistance = g.L * 0.8;
    vue.controles.maxDistance = g.L * 2.6;
    vue.controles.update();
    vue.ombre.scale.set(g.W * 0.75, g.L * 0.62, 1);
}

function construireVoiture(vue, cle, couleur) {
    if (vue.voiture) {
        vue.scene.remove(vue.voiture);
        vue.voiture.traverse(o => { o.geometry?.dispose(); o.material?.dispose?.(); });
    }
    const g = { ...(GABARITS[cle] || GABARITS['berline']) };
    vue.gabarit = g;
    vue.cle = cle;
    vue.couleur = couleur;
    vue.peintures = [];
    const { L, W, H } = g;
    const voiture = new THREE.Group();

    const peinture = new THREE.MeshPhysicalMaterial({ color: new THREE.Color(couleur || '#C0C4CA'), metalness: 0.45, roughness: 0.35, clearcoat: 1, clearcoatRoughness: 0.06 });
    vue.peintures.push(peinture);
    const verre = new THREE.MeshStandardMaterial({ color: 0x1E293B, metalness: 0.1, roughness: 0.15, transparent: true, opacity: 0.85 });
    const noir = new THREE.MeshStandardMaterial({ color: 0x111827, roughness: 0.85 });
    const jante = new THREE.MeshStandardMaterial({ color: 0x9CA3AF, metalness: 0.7, roughness: 0.3 });

    const sol = 0.18;                              // bas de caisse
    const ceinture = H * (cle === 'utilitaire' ? 0.50 : 0.56); // haut des portières
    const nezBas = H * 0.30;
    const zAvant = L / 2, zArriere = -L / 2;
    const zBasePareBrise = zAvant - L * g.capot;
    const zHautPareBrise = zBasePareBrise - L * g.parebrise;
    const zBaseLunette = zArriere + L * g.coffre;
    const zHautLunette = zBaseLunette + L * g.lunette;
    const r = Math.max(0.30, H * 0.22);            // rayon des roues
    const zRoueAv = zAvant - L * 0.18, zRoueAr = zArriere + L * 0.18;

    // Caisse : profil de côté (z, y) extrudé sur la largeur, arrondi par un chanfrein.
    const profil = new THREE.Shape();
    profil.moveTo(zArriere + 0.12, sol);
    const arche = r * 1.2;                         // passages de roue
    profil.lineTo(zRoueAr - arche, sol);
    profil.absarc(zRoueAr, sol, arche, Math.PI, 0, true);
    profil.lineTo(zRoueAv - arche, sol);
    profil.absarc(zRoueAv, sol, arche, Math.PI, 0, true);
    profil.lineTo(zAvant - 0.12, sol);
    profil.quadraticCurveTo(zAvant, sol, zAvant, sol + 0.12);
    profil.lineTo(zAvant, nezBas + 0.12);
    profil.quadraticCurveTo(zAvant, ceinture - 0.06, zAvant - 0.25, ceinture - 0.02);
    profil.lineTo(zBasePareBrise, ceinture);
    profil.lineTo(zBaseLunette, ceinture);
    profil.quadraticCurveTo(zArriere, ceinture, zArriere, ceinture - 0.25);
    profil.lineTo(zArriere, sol + 0.12);
    profil.quadraticCurveTo(zArriere, sol, zArriere + 0.12, sol);
    const chanfrein = 0.07;
    const caisse = new THREE.Mesh(new THREE.ExtrudeGeometry(profil, {
        depth: W - 2 * chanfrein, bevelEnabled: true, bevelThickness: chanfrein, bevelSize: chanfrein * 0.8, bevelSegments: 4, curveSegments: 24,
    }), peinture);
    // Le profil est dessiné dans le plan (x = longueur, y = hauteur) et extrudé sur z :
    // on le tourne pour que la longueur suive +z (avant) et la largeur x, puis on le centre.
    caisse.geometry.rotateY(-Math.PI / 2);
    caisse.geometry.translate((W - 2 * chanfrein) / 2, 0, 0);
    caisse.userData.zone = 'Caisse';
    voiture.add(caisse);

    // Habitacle : vitres (pare-brise, côtés, lunette), toit peint au-dessus.
    const largeurHabitacle = W * 0.84;
    const habitacle = new THREE.Shape();
    habitacle.moveTo(zBasePareBrise, ceinture - 0.01);
    habitacle.lineTo(zHautPareBrise, H - 0.03);
    habitacle.lineTo(zHautLunette, H - 0.03);
    habitacle.lineTo(zBaseLunette + (g.lunette === 0 ? 0.05 : 0), ceinture - 0.01);
    const vitres = new THREE.Mesh(new THREE.ExtrudeGeometry(habitacle, {
        depth: largeurHabitacle - 0.08, bevelEnabled: true, bevelThickness: 0.04, bevelSize: 0.03, bevelSegments: 2,
    }), verre);
    vitres.geometry.rotateY(-Math.PI / 2);
    vitres.geometry.translate((largeurHabitacle - 0.08) / 2, 0, 0);
    vitres.userData.zone = 'Vitres';
    voiture.add(vitres);

    const longueurToit = zHautPareBrise - zHautLunette;
    const toit = new THREE.Mesh(new THREE.BoxGeometry(largeurHabitacle + 0.02, 0.05, longueurToit + 0.04), peinture);
    toit.position.set(0, H - 0.005, (zHautPareBrise + zHautLunette) / 2);
    toit.userData.zone = 'Toit';
    voiture.add(toit);

    // Montants entre les vitres latérales (peints).
    const montant = new THREE.BoxGeometry(largeurHabitacle + 0.05, H - ceinture, 0.07);
    const milieu = new THREE.Mesh(montant, peinture);
    milieu.position.set(0, (H + ceinture) / 2, (zHautPareBrise + zHautLunette) / 2 + longueurToit * 0.08);
    milieu.userData.zone = 'Caisse';
    voiture.add(milieu);

    // Roues.
    const pneu = new THREE.CylinderGeometry(r, r, 0.24, 32);
    pneu.rotateZ(Math.PI / 2);
    const disque = new THREE.CylinderGeometry(r * 0.62, r * 0.62, 0.25, 24);
    disque.rotateZ(Math.PI / 2);
    for (const z of [zRoueAv, zRoueAr]) {
        for (const cote of [-1, 1]) {
            const x = cote * (W / 2 - 0.13);
            const p = new THREE.Mesh(pneu, noir);
            p.position.set(x, r, z);
            p.userData.zone = 'Jantes';
            const d = new THREE.Mesh(disque, jante);
            d.position.set(x + cote * 0.005, r, z);
            d.userData.zone = 'Jantes';
            voiture.add(p, d);
        }
    }

    // Phares et feux.
    const phare = new THREE.MeshStandardMaterial({ color: 0xF8FAFC, emissive: 0x94A3B8, emissiveIntensity: 0.4 });
    const feu = new THREE.MeshStandardMaterial({ color: 0xB91C1C, emissive: 0x7F1D1D, emissiveIntensity: 0.5 });
    for (const cote of [-1, 1]) {
        const av = new THREE.Mesh(new THREE.BoxGeometry(W * 0.2, 0.1, 0.03), phare);
        av.position.set(cote * W * 0.3, nezBas + 0.16, zAvant + chanfrein * 0.8 + 0.01);
        av.userData.zone = 'Caisse';
        const ar = new THREE.Mesh(new THREE.BoxGeometry(W * 0.18, 0.08, 0.04), feu);
        ar.position.set(cote * W * 0.32, ceinture - 0.2, zArriere - chanfrein * 0.8 - 0.01);
        ar.userData.zone = 'Caisse';
        voiture.add(av, ar);
    }
    // Calandre.
    const calandre = new THREE.Mesh(new THREE.BoxGeometry(W * 0.36, 0.12, 0.03), noir);
    calandre.position.set(0, nezBas + 0.06, zAvant + chanfrein * 0.8 + 0.01);
    calandre.userData.zone = 'Caisse';
    voiture.add(calandre);

    vue.voiture = voiture;
    vue.scene.add(voiture);
}

function peindre(vue, couleur) {
    vue.couleur = couleur;
    for (const m of vue.peintures) m.color.set(couleur || '#C0C4CA');
}

// Remplace la voiture dessinée par le vrai modèle de la catégorie, s'il existe.
async function remplacerParModele(vue) {
    const cle = vue.cle, modele3d = vue.modele;
    const liste = await chargerManifeste();
    const reglage = (modele3d != null && liste['modele-' + modele3d]) || liste[cle];
    if (!reglage?.fichier) return;
    const source = await chargerModele(reglage.fichier);
    if (!source || !vues.has(vue.id) || vue.cle !== cle || vue.modele !== modele3d) return;

    const modele = source.clone(true);
    modele.rotation.y = (reglage.rotationY || 0) * Math.PI / 180;
    modele.updateMatrixWorld(true);
    // Mise à la taille de la catégorie (longueur sur z), posée au sol et centrée.
    const g = vue.gabarit;
    let boite = new THREE.Box3().setFromObject(modele);
    const taille = boite.getSize(new THREE.Vector3());
    modele.scale.setScalar(g.L / taille.z);
    modele.updateMatrixWorld(true);
    boite = new THREE.Box3().setFromObject(modele);
    const centre = boite.getCenter(new THREE.Vector3());
    modele.position.x -= centre.x;
    modele.position.z -= centre.z;
    modele.position.y -= boite.min.y;
    const enveloppe = new THREE.Group();
    enveloppe.add(modele);
    enveloppe.updateMatrixWorld(true);
    boite = new THREE.Box3().setFromObject(enveloppe);
    g.W = boite.max.x - boite.min.x;
    g.H = boite.max.y;

    const noms = (reglage.peinture || []).map(n => n.toLowerCase());
    const peintures = [];
    modele.traverse(o => {
        if (!o.isMesh) return;
        const nom = `${o.name} ${o.material?.name || ''}`.toLowerCase();
        o.userData.zone = /glass|window|vitre|windshield|verre/.test(nom) ? 'Vitres'
            : /wheel|tire|tyre|rim|jante|pneu/.test(nom) ? 'Jantes' : 'Caisse';
        if (o.material && noms.includes((o.material.name || '').toLowerCase())) {
            o.material = o.material.clone();
            o.material.map = null;
            peintures.push(o.material);
        }
    });

    vue.scene.remove(vue.voiture);
    vue.voiture.traverse(o => { o.geometry?.dispose(); o.material?.dispose?.(); });
    vue.voiture = enveloppe;
    vue.peintures = peintures;
    vue.scene.add(enveloppe);
    peindre(vue, vue.couleur);
    cadrer(vue);
}

// Zone d'un point touché sur la caisse : avant et arrière selon la longueur, sinon le côté.
function zoneDe(vue, objet, point, normale) {
    const z = objet.userData.zone;
    if (z && z !== 'Caisse') return z;
    const { L, H } = vue.gabarit;
    if (normale && normale.y > 0.8 && point.y > H * 0.88) return 'Toit';
    if (point.z > L / 2 - L * 0.22) return 'Avant';
    if (point.z < -L / 2 + L * 0.2) return 'Arriere';
    if (normale && normale.y > 0.8) return point.z > 0 ? 'Avant' : 'Arriere';
    return point.x > 0 ? 'CoteGauche' : 'CoteDroit';
}

function toucher(vue, e) {
    const rect = vue.rendu.domElement.getBoundingClientRect();
    const souris = new THREE.Vector2(((e.clientX - rect.left) / rect.width) * 2 - 1, -((e.clientY - rect.top) / rect.height) * 2 + 1);
    const rayon = new THREE.Raycaster();
    rayon.setFromCamera(souris, vue.camera);
    const touche = rayon.intersectObject(vue.voiture, true)[0];
    if (!touche) return;
    const normale = touche.face ? touche.face.normal.clone().transformDirection(touche.object.matrixWorld) : null;
    const zone = zoneDe(vue, touche.object, touche.point, normale);
    const p = touche.point;
    poserChoix(vue, p);
    vue.dotnet.invokeMethodAsync('PointTouche', zone, arrondi(p.x), arrondi(p.y), arrondi(p.z));
}

function arrondi(v) { return Math.round(v * 1000) / 1000; }

function sphere(couleur, rayon) {
    return new THREE.Mesh(new THREE.SphereGeometry(rayon, 20, 16),
        new THREE.MeshStandardMaterial({ color: couleur, emissive: couleur, emissiveIntensity: 0.35, depthTest: false }));
}

function poserChoix(vue, point) {
    if (vue.choix) {
        vue.scene.remove(vue.choix);
        vue.choix.geometry.dispose();
        vue.choix.material.dispose();
        vue.choix = null;
    }
    if (!point) return;
    vue.choix = sphere(0xF59E0B, 0.07);
    vue.choix.renderOrder = 10;
    vue.choix.position.copy(point);
    vue.scene.add(vue.choix);
}

function poserReperes(vue, degats) {
    for (const r of [...vue.reperes.children]) {
        vue.reperes.remove(r);
        r.geometry.dispose();
        r.material.dispose();
    }
    for (const d of degats) {
        if (d.x == null || d.y == null || d.z == null) continue;
        const r = sphere(0xDC2626, 0.06);
        r.renderOrder = 9;
        r.position.set(d.x, d.y, d.z);
        vue.reperes.add(r);
    }
}
