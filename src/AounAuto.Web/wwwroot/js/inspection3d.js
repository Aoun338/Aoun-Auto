// Vue 3D de l'inspection : une voiture dessinée par le code (aucun modèle à télécharger, aucun droit à payer),
// à la taille de la catégorie du véhicule et à sa couleur. On la fait tourner au doigt ; un toucher sans glisser
// place un point et renvoie à Blazor la zone (avant, arrière, côtés, toit, vitres, jantes) et le point (x, y, z).
// Repère : x = largeur (+x = côté gauche du conducteur), y = hauteur, z = longueur (+z = avant).
import * as THREE from '../lib/three/three.module.min.js';
import { OrbitControls } from '../lib/three/OrbitControls.js';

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
    element.appendChild(rendu.domElement);
    rendu.domElement.style.touchAction = 'none';

    scene.add(new THREE.HemisphereLight(0xffffff, 0x94A3B8, 1.6));
    const soleil = new THREE.DirectionalLight(0xffffff, 1.6);
    soleil.position.set(4, 8, 6);
    scene.add(soleil);
    const contre = new THREE.DirectionalLight(0xffffff, 0.6);
    contre.position.set(-5, 4, -6);
    scene.add(contre);

    const ombre = new THREE.Mesh(new THREE.CircleGeometry(1, 48), new THREE.MeshBasicMaterial({ color: 0x0F172A, transparent: true, opacity: 0.12 }));
    ombre.rotation.x = -Math.PI / 2;
    ombre.position.y = 0.001;
    scene.add(ombre);

    const controles = new OrbitControls(camera, rendu.domElement);
    controles.enableDamping = true;
    controles.enablePan = false;
    controles.maxPolarAngle = Math.PI * 0.49;

    const vue = { id, element, dotnet, scene, camera, rendu, controles, ombre, voiture: null, gabarit: null, reperes: new THREE.Group(), choix: null };
    scene.add(vue.reperes);
    vues.set(id, vue);

    construireVoiture(vue, options.gabarit, options.couleur);
    poserReperes(vue, options.degats || []);
    cadrer(vue);

    // Toucher sans glisser = poser un point.
    let depart = null;
    rendu.domElement.addEventListener('pointerdown', e => { depart = { x: e.clientX, y: e.clientY }; });
    rendu.domElement.addEventListener('pointerup', e => {
        if (!depart || !options.modifiable) return;
        const bouge = Math.hypot(e.clientX - depart.x, e.clientY - depart.y);
        depart = null;
        if (bouge < 6) toucher(vue, e);
    });

    vue.redim = new ResizeObserver(() => redimensionner(vue));
    vue.redim.observe(element);
    redimensionner(vue);
    rendu.setAnimationLoop(() => { controles.update(); rendu.render(scene, camera); });
    return id;
}

export function mettreAJour(id, options) {
    const vue = vues.get(id);
    if (!vue) return;
    if (options.gabarit !== vue.gabarit || options.couleur !== vue.couleur) {
        construireVoiture(vue, options.gabarit, options.couleur);
        cadrer(vue);
    }
    poserReperes(vue, options.degats || []);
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
    vue.couleur = couleur;
    const { L, W, H } = g;
    const voiture = new THREE.Group();

    const peinture = new THREE.MeshStandardMaterial({ color: new THREE.Color(couleur || '#C0C4CA'), metalness: 0.35, roughness: 0.38 });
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

// Zone d'un point touché sur la caisse : avant et arrière selon la longueur, sinon le côté.
function zoneDe(vue, objet, point, normale) {
    const z = objet.userData.zone;
    if (z && z !== 'Caisse') return z;
    const { L } = vue.gabarit;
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
