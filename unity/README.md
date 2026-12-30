# Récré Rider, version Unity

Projet Unity 6 (6000.3.28f1, URP) dans `RecreRider/`. La version web en ligne n'est pas modifiée par cette branche.

- Ouvrir `RecreRider/` avec Unity Hub, puis menu **Récré Rider > Préparer le projet** : crée le rendu, les matériaux et la scène.
- **Récré Rider > Fabriquer la version web** ou **Fabriquer le projet Xcode (iPhone)**.
- `tools/art/` : scripts Blender (module Python `bpy`) qui génèrent personnages, vélo, décor, textures et sons.

## État

Vérifié : les scripts du jeu compilent avec le compilateur et les bibliothèques d'Unity 6000.3.28f1 ; 120 000 questions et 3 000 comptes justes générés sans erreur.
Le script d'éditeur compile contre des bouchons des classes URP, dont les signatures ont été relues dans les sources du paquet.
Pas encore vérifié, faute de licence : import des modèles, exécution, rendu et fluidité sur iPhone.

## Provenance

- Corps et visages : base MakeHuman / MPFB, CC0. Police Barlow Condensed, OFL. Tout le reste est généré par les scripts.
