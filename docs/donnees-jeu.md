# Données du jeu

Fichiers `items.json`, `shop.json`, `quests.json` et `new-game.json` de `unity/Assets/RpgEmpire/Data/`, un schéma par fichier dans `Data/schemas/`. JSON UTF-8, camelCase, `schemaVersion` à 1. Un champ facultatif sans objet est **absent**, jamais `null`.

Ils sont **générés** depuis les données Java : ne pas les modifier à la main, changer `convertir.py` et relancer.

```
python unity/tools/data/convertir.py              # régénère Data/*.json (--rapport : sort de chaque champ d'origine)
python unity/tools/data/convertir.py --verifier   # échoue si un fichier n'est pas à jour
python unity/tools/data/valider.py                # schémas, unicité, prix, références croisées
python -m unittest discover -s unity/tools/data
```

Python 3.9 ou plus, sans dépendance. Les schémas sont écrits à la main.

## items.json

`{ schemaVersion, categories[], items[] }`

`categories[]` : `id`, `name` (libellé affiché). L'ordre est celui de l'inventaire. Ids : `armes`, `tenue`, `consommable`, `outil`, `objet-de-quete`, `divers`.

`items[]` :

| Champ | Type | Présence | Sens |
|---|---|---|---|
| `id` | texte | toujours | identifiant du contrat partagé, utilisé dans les sauvegardes |
| `name`, `description` | texte | toujours | textes affichés |
| `category` | texte | toujours | id de `categories` |
| `value` | entier ≥ 0 | toujours | valeur de base en pièces : prix d'achat si `buyable`, et base de la revente. **0 = sans prix, invendable** |
| `buyable` | booléen | toujours | s'achète ; vrai pour les articles de `shop.json`, et eux seuls (contrôlé) |
| `equipSlot` | texte | objets équipables | `lance`, `epee`, `arc`, `bouclier`, `carquois`, `tenue` ; un seul objet équipé par emplacement |
| `tier` | 1 à 3 | avec `equipSlot` | palier de matière |
| `damageBonus` | entier | lance, epee, arc, carquois | dégâts ajoutés : 0, 5, 10. Pour l'arc, celui des flèches équipées s'ajoute à celui de l'arc |
| `blockPercent` | 0 à 100 | bouclier | part des dégâts de face annulée : 60, 75, 90. Sans bouclier équipé, 60 : règle du combat, absente des données |
| `damageReductionPercent` | 0 à 100 | tenue | part des dégâts annulée : 10, 20, 30 |
| `healAmount` | entier ≥ 1 | consommables | PV rendus |

Les butins sont dans `monsters.json`, les herbes récoltables dans `herbs.json`.

## shop.json

| Champ | Sens |
|---|---|
| `merchantId` | PNJ marchand |
| `currencyItemId` | objet servant de monnaie |
| `resalePercent` | revente = `value * resalePercent / 100`, division entière ; vaut pour tout objet de `value` positive, `buyable` ou non |
| `itemIds[]` | articles, dans l'ordre d'affichage ; stock illimité, prix = `value` de l'objet |

## quests.json

`{ schemaVersion, quests[] }`

| Champ | Sens |
|---|---|
| `id` | entier, 1 à 8 |
| `title`, `description` | textes affichés |
| `giver` | nom affiché du donneur ; seul le Duc Michel a un PNJ |
| `offer` | où accepter : `{ "type": "npc", "npcId": "duc-michel" }` ou `{ "type": "board" }` (tableau de quêtes) |
| `turnIn` | où rendre, même forme |
| `repeatable` | redevient disponible une fois rendue. Fausse pour la 1 (Duc) et la 8 (tableau) : ne pas la déduire du lieu |
| `objective.type` | `collect` : objets possédés, `targetId` est un objet ; `kill` : monstres tués, `targetId` est un monstre |
| `objective.quantity` | quantité requise |
| `objective.summary` | résumé pour le journal, sans la progression |
| `reward` | `itemId`, `quantity` |

Le validateur refuse une quête répétable dont la récompense dépasse le prix d'achat des objets demandés.

## new-game.json

`inventory[]` : `itemId`, `quantity`. Aucun objet équipé. PV, position et état des quêtes ne sont pas ici.

## Lecture en jeu

`RpgEmpire.Runtime.Data.GameDatabase` lit les neuf JSON de `Data/` que porte `GameDataSources` (`items`, `shop`, `quests`, `new-game`, `npcs`, `dialogues`, `monsters`, `herbs` et `weapons`) et les convertit vers les types du domaine. Il reçoit les textes, jamais de chemin :

```csharp
var database = GameDatabase.Load(new GameDataSources
{
    Items = itemsAsset.text, Shop = shopAsset.text, Quests = questsAsset.text, NewGame = newGameAsset.text,
    Npcs = npcsAsset.text, Dialogues = dialoguesAsset.text, Monsters = monstersAsset.text,
    Herbs = herbsAsset.text, Weapons = weaponsAsset.text
});
GameDefinitions definitions = database.CreateDefinitions(zones); // zones : ZoneMap, lue dans la carte Tiled
```

| Membre | Contenu |
|---|---|
| `Items`, `Quests`, `Monsters`, `Dialogues`, `Combat` | catalogues du domaine |
| `CategoryNames` | libellé de chaque `ItemCategory` |
| `ShopArticleIds`, `MerchantId` | articles achetables et marchand |
| `HerbSpots` | emplacements des herbes, à passer à `HerbPatches` |
| `QuestSummaries` | résumé de l'objectif, par id de quête |
| `CreateDefinitions(zones)` | `GameDefinitions` complet, pour `GameSession` |
| `CopyNewGame()` | copie du contenu de `new-game.json` |
| `CopyNpcs()` | copie des PNJ, car `NpcDefinition` est modifiable : à appeler une fois |

Données invalides : `GameDataException`, dont `Errors` liste toutes les erreurs trouvées avec leur chemin (`items.json > items[9].value : entier attendu`). La lecture est stricte : champ inconnu, clé en double ou mauvais type sont refusés. Seule limite, `weapons.json` : une incohérence jugée par `CombatCatalog` n'est signalée qu'une à la fois.

Certaines valeurs sont aussi fixées dans le domaine (effets par palier, blocage sans bouclier, revente à 50 %, monnaie, objet des herbes). Le lecteur refuse un JSON qui les contredit : changer les deux ensemble.

`npcs.json`, `dialogues.json`, `monsters.json`, `herbs.json` et `weapons.json` ne viennent pas de `convertir.py` et n'ont pas de schéma ici. `valider.py` lit `monsters.json` et `herbs.json` pour vérifier que chaque objet demandé par une quête peut s'obtenir : boutique, butin ou herbe.

## Écarts avec les données Java

### Textes corrigés

| Quête | Avant | Après |
|---|---|---|
| 1 | se trouve des repaires de groupe de gobelins | se trouvent des repaires de groupes de gobelins |
| 1 | Le Duc Michel, a mis | Le Duc Michel a mis |
| 1 | Raportez lui 10 peau de gobelin | Rapportez-lui 10 peaux de gobelin |
| 2 | Rapportez lui | Rapportez-lui |
| 4 | Chasse aux lapins licorne (titre) | Chasse aux lapins cornus |
| 4 | 5 lapins licornes | 5 lapins cornus |
| 5 | rapportez-les lui | rapportez-les-lui |
| 6 | rapportez-les lui | rapportez-les-lui |
| 7 | des nuisibles | des lapins |
| 7 | pour les éradiquer | pour en éliminer 10 |
| 8 | Rapportez leur | Rapportez-leur |

Noms d'objets corrigés, identifiants inchangés :

| Avant | Après |
|---|---|
| Peau de Lapin Horned | Peau de lapin cornu |
| boeuf | Bœuf |
| poulet | Poulet |
| flèche en bois, en fer, en carbone | Flèche en bois, en fer, en carbone |

Descriptions d'objets raccourcies pour tenir dans le cadre du détail (CHOIX-62) :

| Avant | Après |
|---|---|
| Peau de Lucas, un matériau aussi rare que lugubre. | Peau de Lucas, un matériau rare et lugubre. |
| Peau de lapin avec des cornes, un ingrédient très rare. | Peau de lapin cornu, un ingrédient très rare. |

Les autres noms et titres de quêtes sont inchangés, dont « Lance en ferite ».

### Valeurs modifiées ou ajoutées

- Descriptions « Blablabla » des 26 articles et « Blablablazf » de la pièce astrale : remplacées.
- Équipement : 30 pour tous → 30, 60, 120 selon le palier.
- Quête 8 : récompense 50 → 200, non répétable.
- `herbe-soin` et `oreille-gobelin` : créés pour les quêtes 2 et 5.
- Peaux : le Java ne leur donne aucun prix ; valeurs de base : lapin 6, gobelin 10, ogre 16, orc 24, lapin cornu 30, Lucas 120. Oreille et herbe : 0.
- Objectifs, lieux, effets d'équipement et soins : tirés des règles de portage. « Soigne 50 HP » vient de `assets/inventory.json`.
- Styles d'arme en ASCII : « épée » → `epee`. L'emplacement `tenue` vient du type.

### Données écartées

`convertir.py` échoue si un champ d'origine n'est ni repris ni écarté avec un motif.

| Source | Écarté | Motif |
|---|---|---|
| `shop.json`, `inventory.json` | `class`, `id`, `components` | détails internes de libGDX et de l'ECS |
| `shop.json`, `inventory.json` | `states` | toujours faux |
| `shop.json`, `inventory.json` | `style` « null » | objet sans style |
| `shop.json` | `quantity` | toujours 1, stock illimité |
| `inventory.json` | quantités (86, 1760, 7, 5) | reste de test, remplacé par `new-game.json` |
| `quests.json` | `class`, `type` (quête 2) | technique ; jamais lu, sens inconnu |
| `constants.json` | tout | animations et combat du joueur, à porter par ces modules |
| `entity/mob/*.java` | quantité des butins | portée par `monsters.json` |
| `quest/SaveQuests.json` | tout | copie exacte de `quests.json`, vérifiée |
| `assets/inventory.json` | nom, quantité, `class` | fichier orphelin, même objet que Potion |
