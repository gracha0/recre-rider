# Récré Rider, version Unity

Projet Unity 6 (6000.3.28f1, URP) dans `RecreRider/`. La version web en ligne n'est pas modifiée par cette branche.

- Ouvrir `RecreRider/` avec Unity Hub, puis menu **Récré Rider > Préparer le projet** : crée le rendu, les matériaux et la scène.
- **Récré Rider > Fabriquer la version web** ou **Fabriquer le projet Xcode (iPhone)**.
- `tools/art/` : scripts Blender (module Python `bpy`) qui génèrent personnages, vélo, décor, textures et sons.

## État

Compile et tourne dans Unity 6000.3.28f1 et dans Chrome sur un iMac 2017 (Radeon Pro 560), taille Retina 1920×1200 : 37, 40 et 30 images par seconde sur les parcours 1, 2 et 3. La finesse de l'image 3D s'adapte à l'appareil.
Version téléphone (`Assets/WebGLTemplates/Recre`) : plein écran, zones sûres, disposition paysage, icône d'écran d'accueil. `Builder.Web` fabrique deux jeux d'images, ASTC pour les téléphones (22 Mo en tout) et DXT pour les ordinateurs (28 Mo) ; la page n'en télécharge qu'un. Testée seulement en taille d'iPhone simulée.
Essai de l'auteur sur iPhone X (Safari) : le jeu tourne et le son marche. Restent à confirmer sur l'appareil depuis la version 0.3.0 : bande du bas disparue, sprint, netteté et fluidité.

## Aventure, chapitre 1

`Assets/Scripts/Story.cs` : « La dernière course », puis « Les Corbeaux » (poursuite, carnet, saut final). Réglages de la poursuite en tête de `Race` : `Rhythm`, `Pause`, `Warning`, `Hold`, un nombre par difficulté.

Pilotes automatiques du banc : `?mode=histoire&etape=1&jouer=1&pilote=passif|esquive|frappe&vite=6&graine=1&diff=1` écrit une ligne `BILAN` dans la console ; `saut=1` commence juste avant le saut ; `etape=0&ligne=2` fige une réplique.

`RecreRider.EditorTools.Builder.WebBanc` fabrique le même jeu avec un banc de mesure (`Assets/Scripts/Banc.cs`), par exemple `?mode=fige&d=250&niveau=1&auto=1`.

## Provenance

- Corps et visages : base MakeHuman / MPFB, CC0. Police Barlow Condensed, OFL. Tout le reste est généré par les scripts.
