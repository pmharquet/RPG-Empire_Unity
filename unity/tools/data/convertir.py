"""Convertit les données du jeu Java en JSON propre pour Unity, sans dépendance.

    python unity/tools/data/convertir.py             écrit les fichiers de Data/
    python unity/tools/data/convertir.py --verifier  n'écrit rien, échoue si Data/ n'est pas à jour
    python unity/tools/data/convertir.py --rapport   détaille aussi le sort de chaque champ d'origine

Champs et corrections : docs/donnees-jeu.md.
"""
import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

RACINE = Path(__file__).resolve().parents[3]
SORTIE = RACINE / "unity/Assets/RpgEmpire/Data"
JAVA = "core/src/main/java/com/empire/rpg"

BOUTIQUE = "assets/BDD/shop.json"
INVENTAIRE = "assets/BDD/inventory.json"
CONSTANTES = "assets/BDD/constants.json"
QUETES = "assets/quests.json"
COPIE_QUETES = f"{JAVA}/quest/SaveQuests.json"
ANCIEN_INVENTAIRE = "assets/inventory.json"


class ErreurConversion(Exception):
    pass


# --- Lecture des sources -----------------------------------------------------

def lire_libgdx(texte):
    """Lit le JSON permissif de libGDX : clés et valeurs sans guillemets, virgules facultatives."""
    pos = 0

    def erreur(message):
        ligne = texte.count("\n", 0, pos) + 1
        raise ErreurConversion(f"JSON libGDX, ligne {ligne} : {message}")

    def passer(caracteres):
        nonlocal pos
        while pos < len(texte) and texte[pos] in caracteres:
            pos += 1

    def chaine():
        nonlocal pos
        try:
            valeur, pos = json.decoder.scanstring(texte, pos + 1)
        except json.JSONDecodeError as e:
            erreur(e.msg)
        return valeur

    def nu(fins):
        nonlocal pos
        debut = pos
        while pos < len(texte) and texte[pos] not in fins:
            pos += 1
        mot = texte[debut:pos].strip()
        if not mot:
            erreur("valeur attendue")
        return mot

    def valeur():
        nonlocal pos
        passer(" \t\r\n")
        if pos >= len(texte):
            erreur("fin inattendue")
        c = texte[pos]
        if c == "{":
            pos += 1
            objet = {}
            while True:
                passer(" \t\r\n,")
                if pos >= len(texte):
                    erreur("accolade non fermée")
                if texte[pos] == "}":
                    pos += 1
                    return objet
                cle = chaine() if texte[pos] == '"' else nu(":\n{}[],")
                passer(" \t\r\n")
                if texte[pos:pos + 1] != ":":
                    erreur(f"« : » attendu après {cle!r}")
                if cle in objet:
                    erreur(f"clé en double {cle!r}")
                pos += 1
                objet[cle] = valeur()
        if c == "[":
            pos += 1
            liste = []
            while True:
                passer(" \t\r\n,")
                if pos >= len(texte):
                    erreur("crochet non fermé")
                if texte[pos] == "]":
                    pos += 1
                    return liste
                liste.append(valeur())
        if c == '"':
            return chaine()
        mot = nu("\r\n,{}[]")
        if mot in ("true", "false", "null"):
            return {"true": True, "false": False, "null": None}[mot]
        return int(mot) if re.fullmatch(r"-?\d+", mot) else mot

    resultat = valeur()
    passer(" \t\r\n")
    if pos != len(texte):
        erreur("texte après la fin du document")
    return resultat


def lire(chemin):
    return (RACINE / chemin).read_text(encoding="utf-8-sig")


def lire_butin(classe):
    """Extrait les info.put("Item-…", …) de getDeathInfo."""
    brut = re.findall(r'info\.put\("([^"]+)", (.+)\);', lire(f"{JAVA}/entity/mob/{classe}.java"))
    if not brut:
        raise ErreurConversion(f"{classe}.java : aucun butin trouvé")
    return {cle: json.loads(valeur) for cle, valeur in brut}


def charger_sources():
    return {
        "boutique": lire_libgdx(lire(BOUTIQUE)),
        "inventaire": lire_libgdx(lire(INVENTAIRE)),
        "constantes": json.loads(lire(CONSTANTES)),
        "quetes": lire_libgdx(lire(QUETES)),
        "copieQuetes": lire_libgdx(lire(COPIE_QUETES)),
        "ancienInventaire": lire_libgdx(lire(ANCIEN_INVENTAIRE)),
        "butins": {classe: lire_butin(classe) for classe in BUTINS},
    }


# --- Décisions de portage ----------------------------------------------------

CATEGORIES = [
    ("armes", "Armes"),
    ("tenue", "Tenue"),
    ("consommable", "Consommable"),
    ("outil", "Outil"),
    ("objet-de-quete", "Objet de quête"),
    ("divers", "Divers"),
]
ID_CATEGORIE = {nom.lower(): cle for cle, nom in CATEGORIES}

STYLES = {"lance": "lance", "épée": "epee", "arc": "arc", "bouclier": "bouclier", "carquois": "carquois"}

BONUS_DEGATS = [0, 5, 10]
BLOCAGE = [60, 75, 90]
REDUCTION = [10, 20, 30]

# Classe Java -> objet lâché. Les butins eux-mêmes sont dans monsters.json.
BUTINS = {
    "Goblin": "peau-gobelin",
    "Ogre": "peau-ogre",
    "Orc": "peau-orc",
    "Lucas": "peau-lucas",
    "Rabbit": "peau-lapin",
    "RabbitHorned": "peau-lapin-cornu",
}

# Ordre du catalogue. id -> (nom d'origine, description de remplacement ou None si l'origine est gardée).
OBJETS = {
    "piece-astrale": ("Pièce Astrale", "Monnaie de l'Empire, acceptée partout."),
    "peau-gobelin": ("Peau de Gobelin", None),
    "peau-ogre": ("Peau d'Ogre", None),
    "peau-orc": ("Peau d'Orc", None),
    "peau-lucas": ("Peau de Lucas", "Peau de Lucas, un matériau rare et lugubre."),
    "peau-lapin": ("Peau de Lapin", None),
    "peau-lapin-cornu": ("Peau de Lapin Horned", "Peau de lapin cornu, un ingrédient très rare."),
    "oreille-gobelin": ("Oreille de gobelin", "Oreille pointue, prisée des alchimistes."),
    "herbe-soin": ("Herbe de soin", "Plante rare, base de nombreux remèdes."),
    "potion": ("Potion", "Breuvage qui referme les blessures."),
    "boeuf": ("boeuf", "Belle pièce de viande, très nourrissante."),
    "porc": ("Porc", "Tranche grillée, qui redonne des forces."),
    "poulet": ("poulet", "Cuisse rôtie, parfaite pour un petit creux."),
    "hache": ("Hache", "Outil de bûcheron au tranchant solide."),
    "pioche": ("Pioche", "Outil robuste, indispensable aux mineurs."),
    "lance-ferite": ("Lance en ferite", "Lance simple, qui tient l'ennemi à distance."),
    "lance-acier": ("Lance en acier", "Lance équilibrée, à la pointe d'acier trempé."),
    "lance-carbone": ("Lance en carbone", "Lance légère, au tranchant exceptionnel."),
    "epee-fer": ("Épée en fer", "Épée sobre et fiable, idéale pour débuter."),
    "epee-acier": ("Épée en acier", "Lame bien affûtée, appréciée des soldats."),
    "epee-carbone": ("Épée en carbone", "Lame sombre, d'un tranchant inégalé."),
    "arc-bois": ("Arc en bois", "Arc de chasse souple et facile à manier."),
    "arc-fer": ("Arc en fer", "Arc renforcé de fer, au tir plus puissant."),
    "arc-carbone": ("Arc en carbone", "Arc nerveux, digne des meilleurs archers."),
    "bouclier-bois": ("Bouclier en bois", "Bouclier modeste, qui amortit les coups."),
    "bouclier-fer": ("Bouclier en fer", "Bouclier solide, qui arrête les coups de face."),
    "bouclier-carbone": ("Bouclier en carbone", "Bouclier léger, presque infranchissable."),
    "fleche-bois": ("flèche en bois", "Flèche ordinaire, taillée dans un bois droit."),
    "fleche-fer": ("flèche en fer", "Flèche à pointe de fer, plus pénétrante."),
    "fleche-carbone": ("flèche en carbone", "Flèche rapide et précise, à la pointe acérée."),
    "armure-fer": ("Armure de fer", "Armure simple, contre les coups légers."),
    "armure-acier": ("Armure en acier", "Armure de soldat, résistante et bien ajustée."),
    "armure-carbone": ("Armure en carbone", "Armure légère, à la protection remarquable."),
    "divers-1": ("Divers 1", "Bibelot sans usage, qui trouvera preneur."),
    "divers-2": ("Divers 2", "Curiosité un peu plus cotée que les autres."),
}
ID_PAR_NOM = {nom: cle for cle, (nom, _) in OBJETS.items()}

RENOMMES = {
    "peau-lapin-cornu": "Peau de lapin cornu",
    "boeuf": "Bœuf",
    "poulet": "Poulet",
    "fleche-bois": "Flèche en bois",
    "fleche-fer": "Flèche en fer",
    "fleche-carbone": "Flèche en carbone",
}

# Absents des données Java, demandés par les quêtes 2 et 5.
OBJETS_CREES = {"oreille-gobelin": "objet-de-quete", "herbe-soin": "objet-de-quete"}

# Paliers de matière, du premier au troisième. emplacement -> (champ, valeurs)
EFFETS = {
    "lance": ("damageBonus", BONUS_DEGATS),
    "epee": ("damageBonus", BONUS_DEGATS),
    "arc": ("damageBonus", BONUS_DEGATS),
    "carquois": ("damageBonus", BONUS_DEGATS),
    "bouclier": ("blockPercent", BLOCAGE),
    "tenue": ("damageReductionPercent", REDUCTION),
}
PRIX_ORIGINE_EQUIPEMENT = 30
PRIX_PALIERS = [30, 60, 120]
# Valeur de base des peaux, sans prix dans le Java.
VALEURS_PEAUX = {"peau-lapin": 6, "peau-gobelin": 10, "peau-ogre": 16, "peau-orc": 24, "peau-lapin-cornu": 30,
                 "peau-lucas": 120}
SOINS = {"potion": 50, "boeuf": 20, "porc": 15, "poulet": 10}

MARCHAND = "jean-benoit"
PIECE = "piece-astrale"
DEPART = [(PIECE, 150), ("boeuf", 3), ("potion", 1)]

# id -> (type, cible, quantité, résumé)
OBJECTIFS = {
    1: ("collect", "peau-gobelin", 10, "Rapporter 10 peaux de gobelin"),
    2: ("collect", "herbe-soin", 5, "Rapporter 5 herbes de soin"),
    3: ("kill", "rabbit", 5, "Chasser 5 lapins"),
    4: ("kill", "rabbit-horned", 5, "Chasser 5 lapins cornus"),
    5: ("collect", "oreille-gobelin", 5, "Rapporter 5 oreilles de gobelin"),
    6: ("collect", "peau-orc", 5, "Rapporter 5 peaux d'orc"),
    7: ("kill", "rabbit", 10, "Éliminer 10 lapins"),
    8: ("collect", "pioche", 5, "Rapporter 5 pioches"),
}
RECOMPENSES_MODIFIEES = {8: (50, 200)}
# Quêtes du tableau faisables une seule fois, en plus des quêtes « unique » du Java.
NON_REPETABLES = {8}

# (quête, texte d'origine, correction) : chaque extrait doit apparaître exactement une fois.
CORRECTIONS = [
    (1, "se trouve des repaires de groupe de gobelins", "se trouvent des repaires de groupes de gobelins"),
    (1, "Le Duc Michel, a mis", "Le Duc Michel a mis"),
    (1, "Raportez lui 10 peau de gobelin", "Rapportez-lui 10 peaux de gobelin"),
    (2, "Rapportez lui", "Rapportez-lui"),
    (4, "5 lapins licornes", "5 lapins cornus"),
    (5, "rapportez-les lui", "rapportez-les-lui"),
    (6, "rapportez-les lui", "rapportez-les-lui"),
    (7, "des nuisibles", "des lapins"),
    (7, "pour les éradiquer", "pour en éliminer 10"),
    (8, "Rapportez leur", "Rapportez-leur"),
]
CORRECTIONS_TITRES = [(4, "lapins licorne", "lapins cornus")]


def corriger(id_quete, texte, corrections=CORRECTIONS):
    for cible, avant, apres in corrections:
        if cible == id_quete:
            if texte.count(avant) != 1:
                raise ErreurConversion(f"quête {id_quete} : « {avant} » introuvable ou multiple")
            texte = texte.replace(avant, apres)
    return texte


# --- Conversion --------------------------------------------------------------

def convertir(sources):
    origine = {}
    for source in sources["boutique"]["shop"] + sources["inventaire"]["inventory"]:
        origine.setdefault(source["name"], source)
    for butin in sources["butins"].values():
        origine[butin["Item-Name"]] = {
            "type": butin["Item-Type"], "description": butin["Item-Description"], "valeur": 0, "style": "null"}

    articles = [ID_PAR_NOM[article["name"]] for article in sources["boutique"]["shop"]]
    objets, paliers = [], Counter()
    for cle, (nom, description) in OBJETS.items():
        if cle in OBJETS_CREES:
            categorie, valeur, style = OBJETS_CREES[cle], 0, "null"
        else:
            if nom not in origine:
                raise ErreurConversion(f"{cle} : « {nom} » absent des sources")
            source = origine[nom]
            categorie, valeur, style = ID_CATEGORIE[source["type"].lower()], source["valeur"], source["style"]
            description = description or source["description"]
        objet = {"id": cle, "name": RENOMMES.get(cle, nom), "description": description, "category": categorie,
                 "value": VALEURS_PEAUX.get(cle, valeur), "buyable": cle in articles}
        emplacement = "tenue" if categorie == "tenue" else STYLES.get(style)
        if emplacement:
            if valeur != PRIX_ORIGINE_EQUIPEMENT:
                raise ErreurConversion(f"{cle} : prix d'origine {valeur}, {PRIX_ORIGINE_EQUIPEMENT} attendu")
            objet["value"] = PRIX_PALIERS[paliers[emplacement]]
            champ, valeurs = EFFETS[emplacement]
            objet.update({"equipSlot": emplacement, "tier": paliers[emplacement] + 1,
                          champ: valeurs[paliers[emplacement]]})
            paliers[emplacement] += 1
        if cle in SOINS:
            objet["healAmount"] = SOINS[cle]
        objets.append(objet)

    quetes = []
    for source in sources["quetes"]:
        cle = source["id"]
        type_objectif, cible, quantite, resume = OBJECTIFS[cle]
        unique = source.get("unique", False)
        lieu = {"type": "npc", "npcId": "duc-michel"} if unique else {"type": "board"}
        or_ = source["reward"]["gold"]
        if cle in RECOMPENSES_MODIFIEES:
            avant, apres = RECOMPENSES_MODIFIEES[cle]
            if or_ != avant:
                raise ErreurConversion(f"quête {cle} : récompense d'origine {or_}, {avant} attendue")
            or_ = apres
        quetes.append({
            "id": cle,
            "title": corriger(cle, source["title"], CORRECTIONS_TITRES),
            "description": corriger(cle, source["description"]),
            "giver": source["author"],
            "offer": lieu,
            "turnIn": dict(lieu),
            "repeatable": not unique and cle not in NON_REPETABLES,
            "objective": {"type": type_objectif, "targetId": cible, "quantity": quantite, "summary": resume},
            "reward": {"itemId": PIECE, "quantity": or_},
        })

    return {
        "items.json": {
            "schemaVersion": 1,
            "categories": [{"id": cle, "name": nom} for cle, nom in CATEGORIES],
            "items": objets,
        },
        "shop.json": {
            "schemaVersion": 1,
            "merchantId": MARCHAND,
            "currencyItemId": PIECE,
            "resalePercent": 50,
            "itemIds": articles,
        },
        "quests.json": {"schemaVersion": 1, "quests": quetes},
        "new-game.json": {
            "schemaVersion": 1,
            "inventory": [{"itemId": cle, "quantity": quantite} for cle, quantite in DEPART],
        },
    }


# --- Contrôle de couverture --------------------------------------------------

def feuilles(valeur):
    if isinstance(valeur, dict) and valeur:
        return sum(map(feuilles, valeur.values()))
    if isinstance(valeur, list) and valeur:
        return sum(map(feuilles, valeur))
    return 1


class Couverture:
    """Exige que chaque champ d'origine soit repris, modifié ou écarté avec un motif."""

    def __init__(self):
        self.lignes = []

    def noter(self, chemin, valeur, sort, motif=""):
        self.lignes.append((chemin, feuilles(valeur), sort, motif))

    def enregistrement(self, chemin, source, regles):
        """regles : clé -> motif d'écart (str), ou (valeur attendue, valeur produite, motif de modification)."""
        for cle, valeur in source.items():
            ici = f"{chemin}.{cle}"
            if cle not in regles:
                raise ErreurConversion(f"{ici} : donnée d'origine ni reprise ni écartée")
            regle = regles[cle]
            if isinstance(regle, str):
                self.noter(ici, valeur, "écarté", regle)
                continue
            attendue, produite, motif = regle
            if attendue != produite:
                raise ErreurConversion(f"{ici} : {attendue!r} attendu, {produite!r} produit")
            self.noter(ici, valeur, "modifié" if motif else "repris", motif)


def controler(sources, sorties):
    couverture = Couverture()
    objets = {objet["id"]: objet for objet in sorties["items.json"]["items"]}
    noms_categories = {c["id"]: c["name"] for c in sorties["items.json"]["categories"]}
    technique = "détail interne de libGDX ou de l'ECS Java"

    def regle_nom(origine, objet):
        nouveau = RENOMMES.get(objet["id"], origine)
        return nouveau, objet["name"], "nom corrigé" if nouveau != origine else ""

    def regles_objet(source, motif_quantite):
        objet = objets[ID_PAR_NOM[source["name"]]]
        emplacement = STYLES.get(source["style"])
        if source["type"] == "Tenue":
            regle_style = "« null » ; l'emplacement vient du type Tenue"
        elif emplacement is None:
            if "equipSlot" in objet:
                raise ErreurConversion(f"{objet['id']} : emplacement sans style d'origine")
            regle_style = "« null » : objet non équipable"
        else:
            motif = "identifiant ASCII" if emplacement != source["style"] else ""
            regle_style = (emplacement, objet.get("equipSlot"), motif)
        if not source["description"].startswith("Blablabla") or "Blabla" in objet["description"]:
            raise ErreurConversion(f"{objet['id']} : texte provisoire mal remplacé")
        prix = PRIX_PALIERS[objet["tier"] - 1] if "tier" in objet else source["valeur"]
        return {
            "class": technique, "id": technique, "components": technique,
            "name": regle_nom(source["name"], objet),
            "type": (source["type"], noms_categories[objet["category"]], ""),
            "valeur": (prix, objet["value"], "prix par palier" if prix != source["valeur"] else ""),
            "description": (OBJETS[objet["id"]][1], objet["description"], "texte provisoire remplacé"),
            "quantity": motif_quantite,
            "states": "aucun objet équipé au départ",
            "style": regle_style,
        }

    for i, source in enumerate(sources["boutique"]["shop"]):
        if ID_PAR_NOM[source["name"]] != sorties["shop.json"]["itemIds"][i]:
            raise ErreurConversion(f"{BOUTIQUE}[{i}] : article absent de shop.json")
        couverture.enregistrement(f"{BOUTIQUE}[{i}]", source,
                                  regles_objet(source, "stock illimité, achat à l'unité"))
    for i, source in enumerate(sources["inventaire"]["inventory"]):
        couverture.enregistrement(f"{INVENTAIRE}[{i}]", source,
                                  regles_objet(source, "reste de test, remplacé par new-game.json"))
    for nom, liste in (("boutique", "shop"), ("inventaire", "inventory")):
        if set(sources[nom]) != {liste}:
            raise ErreurConversion(f"{nom} : clé racine inconnue")

    animation = "animation du joueur, hors de ces fichiers"
    combat = "combat du joueur, hors de ces fichiers"
    couverture.enregistrement(CONSTANTES, sources["constantes"], {
        "spritesheets": animation, "animations": animation, "attacks": combat, "tools": combat})

    for classe, cle in BUTINS.items():
        source, objet, description = sources["butins"][classe], objets[cle], OBJETS[cle][1]
        couverture.enregistrement(f"{classe}.java", source, {
            "Item-Name": regle_nom(source["Item-Name"], objet),
            "Item-Description": (description or source["Item-Description"], objet["description"],
                                 "texte raccourci pour tenir dans le cadre" if description else ""),
            "Item-Quantity": "butin porté par monsters.json",
            "Item-Type": (source["Item-Type"], objet["category"], ""),
        })

    quetes = {quete["id"]: quete for quete in sorties["quests.json"]["quests"]}
    for i, source in enumerate(sources["quetes"]):
        cle, quete = source["id"], quetes[source["id"]]
        titre = corriger(cle, source["title"], CORRECTIONS_TITRES)
        corrigee = corriger(cle, source["description"])
        recompense = RECOMPENSES_MODIFIEES.get(cle, (None, source["reward"]["gold"]))[1]
        if set(source["reward"]) != {"gold"}:
            raise ErreurConversion(f"quête {cle} : récompense inconnue")
        couverture.enregistrement(f"{QUETES}[{i}]", source, {
            "class": technique,
            "id": (cle, quete["id"], ""),
            "title": (titre, quete["title"], "créature renommée" if titre != source["title"] else ""),
            "description": (corrigee, quete["description"],
                            "fautes corrigées" if corrigee != source["description"] else ""),
            "author": (source["author"], quete["giver"], ""),
            "unique": (source.get("unique"), not quete["repeatable"], ""),
            "reward": (recompense, quete["reward"]["quantity"],
                       "récompense réévaluée" if cle in RECOMPENSES_MODIFIEES else ""),
            "type": "jamais lu par le Java, sens inconnu (NDT-02)",
        })

    if sources["copieQuetes"] != sources["quetes"]:
        raise ErreurConversion(f"{COPIE_QUETES} n'est plus une copie de {QUETES}")
    couverture.noter(COPIE_QUETES, sources["copieQuetes"], "écarté", f"copie exacte de {QUETES}")

    soin = f"Soigne {objets['potion']['healAmount']} HP"
    for i, source in enumerate(sources["ancienInventaire"]):
        couverture.enregistrement(f"{ANCIEN_INVENTAIRE}[{i}]", source, {
            "class": technique,
            "name": "fichier orphelin ; même objet que « Potion » de la boutique",
            "quantity": "fichier orphelin, remplacé par new-game.json",
            "description": (source["description"], soin, "devient healAmount"),
            "type": (source["type"], noms_categories[objets["potion"]["category"]], ""),
        })
    return couverture.lignes


# --- Ligne de commande -------------------------------------------------------

def serialiser(donnees):
    return json.dumps(donnees, ensure_ascii=False, indent=2) + "\n"


def main():
    options = argparse.ArgumentParser(description="Convertit les données Java en JSON pour Unity.")
    options.add_argument("--verifier", action="store_true", help="compare sans écrire")
    options.add_argument("--rapport", action="store_true", help="détaille le sort de chaque champ d'origine")
    arguments = options.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

    try:
        sources = charger_sources()
        sorties = convertir(sources)
        lignes = controler(sources, sorties)
    except ErreurConversion as e:
        print(f"ÉCHEC : {e}", file=sys.stderr)
        return 1

    if arguments.rapport:
        for chemin, nombre, sort, motif in lignes:
            print(f"{sort:8} {nombre:5}  {chemin}{' : ' + motif if motif else ''}")
    totaux = Counter()
    for _, nombre, sort, _ in lignes:
        totaux[sort] += nombre
    print(f"{sum(totaux.values())} valeurs d'origine : {totaux['repris']} reprises, "
          f"{totaux['modifié']} modifiées, {totaux['écarté']} écartées")

    perimes = []
    for nom, donnees in sorties.items():
        chemin, texte = SORTIE / nom, serialiser(donnees)
        if arguments.verifier:
            if not chemin.exists() or chemin.read_text(encoding="utf-8") != texte:
                perimes.append(nom)
        else:
            chemin.parent.mkdir(parents=True, exist_ok=True)
            chemin.write_bytes(texte.encode("utf-8"))
            print(f"écrit : {chemin.relative_to(RACINE).as_posix()}")
    if perimes:
        print(f"ÉCHEC : à régénérer : {', '.join(perimes)}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
