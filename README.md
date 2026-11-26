# chameleo

Projet Blender / Unity.

## Avant de cloner : installer Git LFS

Les fichiers lourds (`.blend`, `.fbx`, textures, sons…) sont stockés avec [Git LFS](https://git-lfs.com).
Sans Git LFS, ils arrivent sous forme de petits fichiers texte inutilisables.

```bash
brew install git-lfs   # macOS (Windows : inclus dans Git for Windows)
git lfs install
git clone https://github.com/Marwan550-mmi/chameleo.git
```

## Travailler à deux sur un même `.blend`

Git ne sait pas fusionner deux versions d'un fichier `.blend`. Avant de modifier un fichier, verrouille-le :

```bash
git lfs lock chemin/vers/scene.blend     # je prends le fichier
git lfs locks                            # qui a verrouillé quoi
git lfs unlock chemin/vers/scene.blend   # je libère après mon push
```

Un push qui modifie un fichier verrouillé par l'autre est refusé.
