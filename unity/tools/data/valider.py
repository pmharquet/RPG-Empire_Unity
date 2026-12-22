"""Valide Data/*.json : schémas, unicité, prix et références croisées. Sans dépendance.

    python unity/tools/data/valider.py [dossier Data]
"""
import json
import re
import sys
from pathlib import Path

DATA = Path(__file__).resolve().parents[2] / "Assets/RpgEmpire/Data"
FICHIERS = ("items", "shop", "quests", "new-game")


def _liste(nom, champs):
    """Schéma d'un fichier dont un autre module est propriétaire : seuls les champs lus ici sont contrôlés."""
    element = {"type": "object", "required": list(champs), "properties": champs}
    return {"type": "object", "required": [nom],
            "properties": {nom: {"type": "array", "minItems": 1, "items": element}}}


_TEXTE = {"type": "string"}
SCHEMAS_VOISINS = {
    "monsters": _liste("monsters", {"id": _TEXTE, "loot": {
        "type": "array", "items": {"type": "object", "required": ["itemId"], "properties": {"itemId": _TEXTE}}}}),
    "herbs": _liste("herbs", {"id": _TEXTE, "itemId": _TEXTE}),
}

# Identifiants convenus entre les modules.
OBJETS = set("""
piece-astrale peau-gobelin peau-ogre peau-orc peau-lucas peau-lapin peau-lapin-cornu oreille-gobelin herbe-soin
potion boeuf porc poulet hache pioche lance-ferite lance-acier lance-carbone epee-fer epee-acier epee-carbone
arc-bois arc-fer arc-carbone bouclier-bois bouclier-fer bouclier-carbone fleche-bois fleche-fer fleche-carbone
armure-fer armure-acier armure-carbone divers-1 divers-2
""".split())
MONSTRES = {"goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned"}
PNJ = {"duc-michel", "jean-benoit", "damien", "morgane", "fostine", "pierre", "marie", "jean", "luc", "paul",
       "claude", "gaspard"}
QUETES = set(range(1, 9))

EFFETS = {"damageBonus", "blockPercent", "damageReductionPercent"}
EFFET_PAR_EMPLACEMENT = {
    "lance": "damageBonus", "epee": "damageBonus", "arc": "damageBonus", "carquois": "damageBonus",
    "bouclier": "blockPercent", "tenue": "damageReductionPercent",
}

TYPES = {
    "object": lambda v: isinstance(v, dict),
    "array": lambda v: isinstance(v, list),
    "string": lambda v: isinstance(v, str),
    "boolean": lambda v: isinstance(v, bool),
    "integer": lambda v: isinstance(v, int) and not isinstance(v, bool),
    "number": lambda v: isinstance(v, (int, float)) and not isinstance(v, bool),
}
MOTS_CLES = {"$schema", "$ref", "title", "description", "definitions", "type", "const", "enum", "pattern",
             "minLength", "minimum", "exclusiveMinimum", "maximum", "minItems", "uniqueItems", "items",
             "required", "properties", "additionalProperties"}


def identiques(a, b):
    return type(a) is type(b) and a == b


def valider_schema(valeur, schema, racine, chemin):
    """Sous-ensemble de JSON Schema draft-07 utilisé par Data/schemas ; refuse tout autre mot-clé."""
    inconnus = set(schema) - MOTS_CLES
    if inconnus:
        raise ValueError(f"mot-clé de schéma non pris en charge : {sorted(inconnus)}")
    if "$ref" in schema:
        nom = schema["$ref"].removeprefix("#/definitions/")
        return valider_schema(valeur, racine["definitions"][nom], racine, chemin)
    if "type" in schema and not TYPES[schema["type"]](valeur):
        return [f"{chemin} : type {schema['type']} attendu"]

    erreurs = []
    if "const" in schema and not identiques(valeur, schema["const"]):
        erreurs.append(f"{chemin} : {schema['const']!r} attendu, {valeur!r} trouvé")
    if "enum" in schema and not any(identiques(valeur, v) for v in schema["enum"]):
        erreurs.append(f"{chemin} : {valeur!r} hors de {schema['enum']}")
    if isinstance(valeur, str):
        if "pattern" in schema and not re.search(schema["pattern"], valeur):
            erreurs.append(f"{chemin} : {valeur!r} ne respecte pas {schema['pattern']}")
        if len(valeur) < schema.get("minLength", 0):
            erreurs.append(f"{chemin} : texte vide")
    if TYPES["number"](valeur):
        if valeur < schema.get("minimum", valeur):
            erreurs.append(f"{chemin} : {valeur} inférieur à {schema['minimum']}")
        if "exclusiveMinimum" in schema and valeur <= schema["exclusiveMinimum"]:
            erreurs.append(f"{chemin} : {valeur} doit dépasser {schema['exclusiveMinimum']}")
        if valeur > schema.get("maximum", valeur):
            erreurs.append(f"{chemin} : {valeur} supérieur à {schema['maximum']}")
    if isinstance(valeur, list):
        if len(valeur) < schema.get("minItems", 0):
            erreurs.append(f"{chemin} : liste trop courte")
        if schema.get("uniqueItems"):
            erreurs += [f"{chemin} : doublon {v!r}" for v in doublons(valeur)]
        for i, element in enumerate(valeur):
            erreurs += valider_schema(element, schema.get("items", {}), racine, f"{chemin}[{i}]")
    if isinstance(valeur, dict):
        proprietes = schema.get("properties", {})
        erreurs += [f"{chemin} : champ {c} manquant" for c in schema.get("required", []) if c not in valeur]
        for cle, element in valeur.items():
            if cle in proprietes:
                erreurs += valider_schema(element, proprietes[cle], racine, f"{chemin}.{cle}")
            elif schema.get("additionalProperties") is False:
                erreurs.append(f"{chemin} : champ inconnu {cle}")
    return erreurs


def doublons(valeurs):
    vus, repetes = [], []
    for valeur in valeurs:
        (repetes if valeur in vus else vus).append(valeur)
    return repetes


def valider_coherence(donnees):
    erreurs = []

    def exiger(condition, message):
        if not condition:
            erreurs.append(message)

    def unique(valeurs, quoi):
        for valeur in doublons(valeurs):
            erreurs.append(f"{quoi} en double : {valeur}")

    def connu(cle, ensemble, ou):
        exiger(cle in ensemble, f"{ou} : référence inconnue {cle}")

    catalogue, boutique = donnees["items"], donnees["shop"]
    quetes, depart = donnees["quests"]["quests"], donnees["new-game"]["inventory"]
    monstres, herbes = donnees["monsters"]["monsters"], donnees["herbs"]["herbs"]
    objets = {o["id"]: o for o in catalogue["items"]}

    unique([c["id"] for c in catalogue["categories"]], "catégorie")
    unique([o["id"] for o in catalogue["items"]], "identifiant d'objet")
    unique([o["name"].casefold() for o in catalogue["items"]], "nom d'objet")
    unique([m["id"] for m in monstres], "identifiant de monstre")
    unique([h["id"] for h in herbes], "identifiant d'herbe")
    unique([q["id"] for q in quetes], "identifiant de quête")
    unique([q["title"].casefold() for q in quetes], "titre de quête")
    unique([e["itemId"] for e in depart], "objet de départ")

    for cle in sorted(OBJETS ^ set(objets)):
        erreurs.append(f"objet {cle} : {'manquant' if cle in OBJETS else 'hors du contrat'}")
    for cle in sorted(QUETES ^ {q["id"] for q in quetes}):
        erreurs.append(f"quête {cle} : {'manquante' if cle in QUETES else 'hors du contrat'}")

    for cle in sorted(MONSTRES ^ {m["id"] for m in monstres}):
        erreurs.append(f"monstre {cle} : {'manquant' if cle in MONSTRES else 'hors du contrat'}")

    categories = {c["id"] for c in catalogue["categories"]}
    paliers = {}
    for cle, objet in objets.items():
        connu(objet["category"], categories, f"objet {cle}")
        exiger("blabla" not in objet["description"].lower(), f"objet {cle} : description provisoire")
        emplacement = objet.get("equipSlot")
        attendus = {EFFET_PAR_EMPLACEMENT[emplacement]} if emplacement else set()
        exiger(EFFETS & set(objet) == attendus, f"objet {cle} : effet incohérent avec l'emplacement")
        exiger(("tier" in objet) == bool(emplacement), f"objet {cle} : palier incohérent avec l'emplacement")
        categorie = {None: None, "tenue": "tenue"}.get(emplacement, "armes")
        exiger(objet["category"] == categorie if emplacement else objet["category"] not in ("armes", "tenue"),
               f"objet {cle} : catégorie incohérente avec l'emplacement")
        exiger(("healAmount" in objet) == (objet["category"] == "consommable"),
               f"objet {cle} : healAmount est réservé aux consommables, et obligatoire pour eux")
        if emplacement:
            paliers.setdefault(emplacement, []).append(objet.get("tier"))
    for emplacement in EFFET_PAR_EMPLACEMENT:
        exiger(sorted(paliers.get(emplacement, []), key=str) == [1, 2, 3],
               f"emplacement {emplacement} : paliers 1, 2 et 3 attendus")

    for monstre in monstres:
        for butin in monstre["loot"]:
            connu(butin["itemId"], objets, f"butin de {monstre['id']}")
    for herbe in herbes:
        connu(herbe["itemId"], objets, f"herbe {herbe['id']}")

    monnaie = boutique["currencyItemId"]
    connu(boutique["merchantId"], PNJ, "marchand")
    connu(monnaie, objets, "monnaie")
    exiger(objets.get(monnaie, {}).get("value") == 0, "monnaie : la valeur doit être 0")
    for cle in boutique["itemIds"]:
        connu(cle, objets, "boutique")
        exiger(objets.get(cle, {}).get("value", 1) > 0, f"boutique : {cle} n'a pas de prix")
    for cle, objet in objets.items():
        exiger(objet["buyable"] == (cle in boutique["itemIds"]), f"objet {cle} : buyable contredit la boutique")

    obtenables = {b["itemId"] for m in monstres for b in m["loot"]}
    obtenables |= {h["itemId"] for h in herbes} | set(boutique["itemIds"])
    for quete in quetes:
        ou, objectif = f"quête {quete['id']}", quete["objective"]
        if objectif["type"] == "kill":
            connu(objectif["targetId"], MONSTRES, ou)
        else:
            connu(objectif["targetId"], objets, ou)
            exiger(objectif["targetId"] in obtenables, f"{ou} : {objectif['targetId']} est impossible à obtenir")
        connu(quete["reward"]["itemId"], objets, ou)
        cible, gain = objets.get(objectif["targetId"]), objets.get(quete["reward"]["itemId"])
        if quete["repeatable"] and objectif["type"] == "collect" and cible and gain and cible["buyable"]:
            cout = cible["value"] * objectif["quantity"]
            unitaire = 1 if gain["id"] == monnaie else gain["value"] * boutique["resalePercent"] // 100
            recette = unitaire * quete["reward"]["quantity"]
            exiger(recette <= cout, f"{ou} : répétable et rentable par simple achat ({recette} pour {cout})")
        for champ in ("offer", "turnIn"):
            lieu = quete[champ]
            exiger((lieu["type"] == "npc") == ("npcId" in lieu), f"{ou} : {champ}.npcId va avec le type npc")
            if "npcId" in lieu:
                connu(lieu["npcId"], PNJ, ou)

    for entree in depart:
        connu(entree["itemId"], objets, "nouvelle partie")
    return erreurs


def valider(donnees, schemas):
    erreurs = []
    for nom, schema in schemas.items():
        erreurs += valider_schema(donnees[nom], schema, schema, f"{nom}.json")
    # La cohérence suppose une structure correcte.
    return erreurs or valider_coherence(donnees)


def sans_doublon(paires):
    for cle in doublons([cle for cle, _ in paires]):
        raise ValueError(f"clé JSON en double : {cle}")
    return dict(paires)


def charger(dossier):
    def lire(chemin):
        return json.loads(chemin.read_text(encoding="utf-8"), object_pairs_hook=sans_doublon)

    dossier = Path(dossier)
    schemas = {nom: lire(dossier / f"schemas/{nom}.schema.json") for nom in FICHIERS}
    schemas.update(SCHEMAS_VOISINS)
    return {nom: lire(dossier / f"{nom}.json") for nom in schemas}, schemas


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        donnees, schemas = charger(sys.argv[1] if len(sys.argv) > 1 else DATA)
        erreurs = valider(donnees, schemas)
    except (OSError, ValueError) as e:
        erreurs = [str(e)]
    for erreur in erreurs:
        print(f"ERREUR {erreur}", file=sys.stderr)
    if not erreurs:
        print(f"Données valides : {len(donnees['items']['items'])} objets, {len(donnees['shop']['itemIds'])} articles, "
              f"{len(donnees['quests']['quests'])} quêtes, {len(donnees['monsters']['monsters'])} monstres, "
              f"{len(donnees['herbs']['herbs'])} herbes")
    return 1 if erreurs else 0


if __name__ == "__main__":
    sys.exit(main())
