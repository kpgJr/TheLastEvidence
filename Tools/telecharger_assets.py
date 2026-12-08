#!/usr/bin/env python3
"""
Télécharge depuis Poly Haven (licence CC0) les assets du mode histoire, prêts pour Unity :
FBX 2K + textures (EXR remplacés par PNG), textures de surface 2K, HDRI de nuit.
Équivalent Linux/macOS de Tools/TelechargerDecor.ps1 (PowerShell). Relançable : les fichiers présents sont ignorés.

Usage (à la racine du projet) :  python3 Tools/telecharger_assets.py
Écrit Tools/polyhaven_credits_histoire.csv (crédits) et Tools/polyhaven_dimensions_histoire.txt
(dimensions réelles à reporter dans Assets/Editor/DecorAssets.cs).
"""
import csv
import json
import os
import sys
import urllib.request

RACINE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELES = os.path.join(RACINE, "Assets", "Art", "Decor", "Modeles")
SURFACES = os.path.join(RACINE, "Assets", "Art", "Decor", "Surfaces")
CIELS = os.path.join(RACINE, "Assets", "Art", "Decor", "Ciels")
AGENT = {"User-Agent": "TheLastEvidence-asset-script"}

# Bureau du détective (mode histoire). Les ZIP .blend 4K fournis ne sont pas lisibles sans Blender :
# les mêmes modèles sont pris ici en FBX 2K, plus ceux qui manquaient (radio, cadres, chaises…).
MODELES_HISTOIRE = [
    "wall_clock", "korean_public_payphone_01", "boombox", "classic_laptop", "drawer_cabinet",
    "painted_wooden_chair_01", "brass_vase_03", "ceramic_vase_01", "concrete_cat_statue", "horse_statue_01",
    "marble_bust_01", "magnifying_glass_01", "binder_notebook", "standing_picture_frame_01",
    "hanging_picture_frame_01",
]
SURFACES_HISTOIRE = ["dark_paneled_wood", "decrepit_wallpaper", "brown_leather"]
CIELS_HISTOIRE = ["cobblestone_street_night"]


def api(chemin):
    with urllib.request.urlopen(urllib.request.Request("https://api.polyhaven.com/" + chemin, headers=AGENT), timeout=60) as r:
        return json.load(r)


def fichier(url, dest):
    if os.path.exists(dest):
        return 0
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=300) as r, open(dest + ".part", "wb") as f:
        while True:
            bloc = r.read(1 << 20)
            if not bloc:
                break
            f.write(bloc)
    os.replace(dest + ".part", dest)
    return os.path.getsize(dest)


def auteurs(info):
    return ", ".join(info.get("authors", {}).keys())


def main():
    credits, dimensions = [], []
    total = 0
    for id_ in MODELES_HISTOIRE:
        f, info = api("files/" + id_), api("info/" + id_)
        fbx = f["fbx"]["2k"]["fbx"]
        dest = os.path.join(MODELES, id_)
        total += fichier(fbx["url"], os.path.join(dest, id_ + ".fbx"))
        for nom, inc in fbx.get("include", {}).items():
            url = inc["url"]  # nom = « textures/... » : le sous-dossier est attendu par DecorAssets.cs
            if nom.endswith(".exr"):  # EXR (HDR, lourd) -> la même map en PNG
                url = url.replace("/exr/2k/", "/png/2k/")[:-4] + ".png"
                nom = nom[:-4] + ".png"
            total += fichier(url, os.path.join(dest, nom))
        d = info.get("dimensions") or [0, 0, 0]  # millimètres, axes Blender (X, Y profondeur, Z hauteur)
        dimensions.append(f'{{ "{id_}", new Vector3({d[0] / 1000:.3f}f, {d[2] / 1000:.3f}f, {d[1] / 1000:.3f}f) }},')
        credits.append({"id": id_, "type": "modèle", "nom": info["name"], "auteurs": auteurs(info),
                        "polygones": info.get("polycount", "")})
        print("OK modèle", id_, flush=True)
    for id_ in SURFACES_HISTOIRE:
        f, info = api("files/" + id_), api("info/" + id_)
        dest = os.path.join(SURFACES, id_)
        total += fichier(f["Diffuse"]["2k"]["jpg"]["url"], os.path.join(dest, f"{id_}_diff_2k.jpg"))
        total += fichier(f["nor_gl"]["2k"]["png"]["url"], os.path.join(dest, f"{id_}_nor_gl_2k.png"))
        total += fichier(f["arm"]["2k"]["png"]["url"], os.path.join(dest, f"{id_}_arm_2k.png"))  # R = AO, G = rugosité, B = métal
        credits.append({"id": id_, "type": "texture", "nom": info["name"], "auteurs": auteurs(info), "polygones": ""})
        print("OK surface", id_, flush=True)
    for id_ in CIELS_HISTOIRE:
        f, info = api("files/" + id_), api("info/" + id_)
        total += fichier(f["hdri"]["2k"]["hdr"]["url"], os.path.join(CIELS, f"{id_}_2k.hdr"))
        credits.append({"id": id_, "type": "HDRI", "nom": info["name"], "auteurs": auteurs(info), "polygones": ""})
        print("OK ciel", id_, flush=True)

    with open(os.path.join(RACINE, "Tools", "polyhaven_credits_histoire.csv"), "w", newline="", encoding="utf-8") as c:
        w = csv.DictWriter(c, fieldnames=["id", "type", "nom", "auteurs", "polygones"])
        w.writeheader()
        w.writerows(credits)
    with open(os.path.join(RACINE, "Tools", "polyhaven_dimensions_histoire.txt"), "w", encoding="utf-8") as c:
        c.write("\n".join(dimensions) + "\n")
    print(f"Terminé : {total / 1048576:.1f} Mo téléchargés.")


if __name__ == "__main__":
    sys.exit(main())
