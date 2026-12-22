# Architecture du jeu Unity

RPG Empire est un RPG en vue du dessus : le joueur explore une carte de 200×200 tuiles, combat des monstres, rend des quêtes et commerce. Ce projet est le portage du jeu Java, conservé dans `core/` comme référence. Le projet Unity est dans `unity/` (éditeur **6000.3.21f1**), et tout son code dans `unity/Assets/RpgEmpire/`.

L'idée centrale : **les règles du jeu sont en C# pur dans `Domain` et ignorent Unity**. `Runtime` lit les entrées, fait avancer les règles et affiche le résultat.

Les codes comme JOU-04 ou BUG-22 renvoient à `inventaire-jeu-java.md`.

## 1. Modules

```mermaid
flowchart TB
    Editor["Editor : import, build, captures"]
    Smoke["Smoke : essais du jeu construit"]
    Runtime["Runtime : scène, entrées, affichage, son"]
    Tiled["Tiled : lecture de la carte"]
    Domain["Domain : règles et état de la partie"]
    Assets["assets/ : carte et images d'origine"]
    Content["Content/ : contenu Unity"]
    Data["Data/ : définitions JSON"]

    Smoke --> Runtime
    Editor --> Runtime
    Editor --> Tiled
    Editor --> Domain
    Runtime --> Domain
    Assets -.->|lu par| Editor
    Editor -.->|produit| Content
    Content -.->|affiché par| Runtime
    Data -.->|lu par| Runtime
```

Trait plein : dépendance entre assemblages. Pointillé : données.

| Dossier | Assemblage | Contraintes |
|---|---|---|
| `Domain/` | `RpgEmpire.Domain` | Aucune dépendance ; `UnityEngine` n'y compile pas (`noEngineReferences`) |
| `Tiled/` | `RpgEmpire.Tiled` | Même contrainte ; ignore `Domain` |
| `Runtime/` | `RpgEmpire.Runtime` | Voit `Domain`, jamais `Tiled` : le jeu ne lit pas de `.tmx`, seulement ce que l'éditeur en a produit |
| `Smoke/` | `RpgEmpire.Smoke` | Présent dans le jeu construit mais inerte sans `-rpgSmoke`, `-rpgSmokeScript` ou `-rpgSmokeFocus`. `Runtime` ne le voit pas : comme rien ne le cite, `AlwaysLinkAssembly` empêche la réduction du code de l'enlever |
| `Editor/` | `RpgEmpire.Editor` | Voit `Domain`, `Tiled` et `Runtime`, pas `Smoke` ; absent du jeu construit |
| `Tests/EditMode/`, `Tests/PlayMode/` | `RpgEmpire.Tests.*` | Tests sans boucle de jeu ; tests en scène et tests d'image |

L'espace de noms suit le dossier : `Domain/Quests/` est `RpgEmpire.Domain.Quests`.

### Où chercher

| Pour changer… | Aller dans |
|---|---|
| Un objet, un prix, une quête, la nouvelle partie | `tools/data/convertir.py`, qui génère leurs JSON, puis `donnees-jeu.md` |
| Un monstre, un dialogue, une arme | `Data/{monsters, dialogues, weapons}.json` |
| Une règle d'objet, de quête, de combat ou de monstre | `Domain/{Items, Shop, Quests, Dialogue, Combat, Monsters}` |
| Ce qui lie ces règles : mort, butin, objet consommé | `Domain/Session/GameSession.cs` |
| Les collisions et les zones | `Domain/World`, puis `collisions.md` |
| Le joueur, les monstres, les PNJ à l'écran | `Runtime/{Player, Monsters, Npc, Interaction, Animation}` |
| Un écran ou le HUD | `Runtime/UI`, `Content/UI`, puis `interface.md` |
| La lumière et les shaders | `Domain/Lighting`, `Runtime/{Lighting, Rendering}`, puis `rendu.md` |
| Le relief et les ombres | `Domain/{Relief, Shadows}`, puis `relief.md`, `releve-relief.md` et `volumes-ombre.md` |
| Le format de la sauvegarde | `Domain/Save` ; les fichiers eux-mêmes, `Runtime/Save` |
| Le mode debug (F1) et les mesures | `Runtime/Diagnostics`, puis `performances.md` |
| Un parcours joué de bout en bout | `Tests/PlayMode/Journeys`, puis `parcours.md` |
| Les liens entre tout cela | `Runtime/App` |

## 2. Assemblage du jeu

`Runtime/App/GameBootstrap`, dans la scène `Bootstrap.unity`, est le **seul endroit** qui crée les services et les relie. Chaque objet reçoit ses dépendances par son constructeur, ou par une méthode `Initialize` pour un MonoBehaviour. Aucun ne va les chercher.

Trois sortes de données :

- **Définitions** : les JSON de `Data/`, lus une fois par `GameDatabase`, jamais modifiés en jeu.
- **Partie** : `GameSession`, recréée à chaque nouvelle partie ou chargement. Elle possède PV, inventaire, quêtes, combat du joueur et heure du jour.
- **Affichage** : tout le reste, déduit de la partie.

L'interface ne connaît pas `GameSession` : elle déclare ses besoins dans ses dossiers `Contracts/`, et `Runtime/App/Adapters` y répond. Dans l'autre sens, la partie émet des événements C# (`MonsterLooted`, `QuestChanged`, `ZoneEntered`, `PlayerDied`) auxquels l'assemblage s'abonne.

## 3. Trajet d'une image

| | Appel | Rôle |
|---|---|---|
| 1 | `PlayerInputReader.Tick()` | Lit clavier, souris et manette |
| 2 | `UiInput.Tick()` | Donne l'action à l'écran ouvert, ou ouvre un écran ; règle le mode des entrées, Jeu ou Interface |
| 3 | `WorldSimulation.Tick()` | Rejoue le temps écoulé par pas fixes de 1/60 s (détail ci-dessous), puis `GameSession.Tick()` avance l'heure et détecte la zone |
| 4 | `PlayerActor.Render()`, `MonsterSystem.Render()` | Affichent joueur et monstres, lissés entre les deux derniers pas |
| 5 | `InteractionsRoot.Tick()` | Touche F, repousse des herbes, invites au-dessus des PNJ |
| 6 | `WorldCamera.Follow()` | Cadre le joueur |
| 7 | `SessionScreens.Tick()` | Met le HUD à jour |
| 8 | `AudioRoot.Tick()` | Joue les sons de ce qui vient d'arriver |
| 9 | `LateUpdate` | `SunController` applique l'heure, puis les lampes ; `UiHost` clôt la frame des écrans |
| 10 | Rendu | `WorldCamera` dessine une image de 960×540, que `GameScreen` agrandit sous l'interface |

`GameBootstrap.Update()` appelle les étapes 1, 2, 7 et 8 ; `GameWorld.Tick()`, les étapes 3 à 6. Le mode debug passe en dernier. La première image après un retour dans la fenêtre compte pour zéro seconde : l'absence n'avance pas le jeu.

**Un pas de simulation** : `PlayerSimulation.Step()` déplace le joueur et porte ses coups, `GameSession.MoveTo()` transmet la position atteinte, `MonsterSimulation.Step()` fait agir les monstres. Un joueur mort réapparaît avant le pas suivant. Avec les mêmes touches aux mêmes pas, le résultat est donc le même à toute cadence d'affichage.

**Les étapes 3 et 4 ne s'exécutent que si `GameFlow.WorldAdvances`** : en partie, sans écran bloquant ouvert. Les autres ont lieu à chaque image. Un écran bloquant arrête donc le joueur, les monstres et les minuteries (BUG-24) ; les appuis en attente sont oubliés et les effets des coups s'éteignent.

L'ordre compte : les monstres visent la position que le joueur vient d'atteindre, et la caméra le suit dans la même image.

## 4. Qui décide de quoi

Un seul propriétaire par sujet. Une seconde version se supprime, tests compris.

| Sujet | Propriétaire |
|---|---|
| Mort du joueur (JOU-11) | `GameSession` la détecte, rend les PV et la position, puis émet `PlayerDied` ; l'assemblage replace alors le joueur (`PlayerSimulation.Place`) et les monstres (`MonsterSimulation.ResetAll`) |
| Combat du joueur, bonus d'équipement | `GameSession.Combat`, prêté à `PlayerSimulation` |
| Mort d'un monstre : butin, puis quêtes | `GameSession.DamageMonster` |
| Consommer un objet | `GameSession.UseItem`, qui refuse si le joueur est mort ou à PV pleins |
| Dialogue | `InteractionRouter` (touche F) → `Conversation` → `GameSession.ApplyDialogue` ; l'interface affiche et transmet les choix |
| Texte progressif d'un dialogue | `DialogueView`, à l'horloge réelle ; personne d'autre n'appelle `DialoguePresenter.Tick` |
| Boutique | S'ouvre à la fin du dialogue de Jean-Benoit, par `MenuCoordinator.OpenShop` |
| Phase : intro, menu, partie, pause | `GameFlow` |
| Écran ouvert | `UiScreenStack` |
| Ouvrir un écran au clavier (E, G) | `ScreenRouter` ; Échap va à `GameFlow.HandleEscape` |
| Le monde avance ou non | `GameFlow.WorldAdvances`, seul calcul de pause |
| Mode des entrées | `UiInput`, déduit de `WorldAdvances` ; les touches de jeu lisent `IPlayerInput.Mode` |
| Panneau d'interface | `GameScreen`, unique ; `UiHost` y place ses couches |
| Invites et barres de vie des monstres | Sprites du monde (`Runtime/Interaction`, `Runtime/Monsters`), pas le HUD |
| Heure du jour | `GameSession.Clock` ; `SunController` la lit sans l'avancer |
| Repousse des herbes | `HerbPatches` ; emplacements dans `Data/herbs.json` |
| Obstacles | `CollisionMap` (section 6) |

## 5. Repères et profondeur

**1 tuile = 1 unité = 48 pixels d'art.** Une position logique est en tuiles, origine en bas à gauche de la carte : X vers la droite, L (ou `Row`) vers le haut de l'image. **Pour un personnage, c'est toujours celle des pieds**, soit 24 px sous la position du jeu Java, qui prenait le centre du sprite. Une règle reprise du Java qui mesure depuis ce centre, comme la zone courante, ajoute `PlayerMetrics.FeetToCenter`, seule définition de cet écart.

Les types de la carte sont dans `Domain.World` : `TileVector` (position ou déplacement), `TileRect` (rectangle, créé par `FromSize`, `FromBounds` ou `FromCenter`), `TileCircle`, `Footprint` (emprise au sol), `TilePoint` (point en double précision des formes et des zones). `Domain.Common.MapPosition` sert aux conversions avec les pixels et le monde 3D. Ne pas en créer d'autres.

Le monde est en 3D : sols à plat, murs et sprites debout, caméra orthographique inclinée à 45°. `WorldProjection` est la seule conversion entre les deux :

- `ToWorld(position, h)` = (X, h, L − h). La caméra compense l'inclinaison : un point s'affiche à la ligne y + z.
- **La hauteur ne change donc jamais l'image**, seulement la profondeur, la lumière et les ombres. Une erreur de hauteur se voit à l'ombre ou au tri, pas à la position.

L'ordre d'affichage vient du tampon de profondeur, selon `Domain.Relief.DepthOrder` : calques du bas, personnages triés par leurs pieds (BUG-22), barres de vie, calques du haut. Le shader des personnages calcule son avance lui-même : l'origine de l'objet doit rester aux pieds, posée au sol. Le décor importé porte déjà son décalage de calque ; ne pas l'ajouter une seconde fois.

Un sprite mobile s'affiche à `MapPosition.SnappedToPixel()`, la simulation garde la valeur exacte. `GameScreen` remplit l'écran : facteur entier en 1080p (×2) et en 4K (×4), sinon agrandissement net puis réduction (`WorldImageScaler`). L'interface suit, dans un repère fixe de 1280×720.

## 6. Collisions

**`Domain.World.CollisionMap` décide seule de toutes les collisions avec le décor.** Elle a les formes exactes du calque `collision` de Tiled, et se teste sans Unity.

- **Déplacements** du joueur et des monstres : axe par axe, pour glisser le long des murs. La grille de recherche de chemin des monstres, `CollisionGrid`, en est tirée.
- **Flèches** : elles s'y arrêtent aussi, par `MapObstacles`.

**Le jeu ne crée aucun volume physique.** `ObstacleVolumes`, la même carte en volumes 3D, reste dans les tests PlayMode, pour contrôler le domaine. Raisons, mesurées dans Unity sur 6 000 trajets et 18 000 tirs :

- PhysX gonfle la boîte balayée de 0,5 % de sa plus petite demi-dimension, soit 0,02 px pour une flèche et 0,05 px pour le joueur. Il s'arrête donc parfois contre un mur que la boîte ne fait que longer : 39 arrêts trop tôt d'au moins un demi-pixel, jusqu'à 27 tuiles d'écart sur un long trajet.
- PhysX simplifie les prismes : il rogne les ellipses de 0,0029 tuile au plus. Un tir rasant s'y est arrêté 0,011 tuile (0,5 px) trop tard.
- Le domaine donne l'arrêt exact sur les formes de la carte, et les parcours automatisés s'appuient dessus.
- Créer les 2 275 volumes au démarrage prenait de 28 à 144 ms (médiane 66 ms, machine chargée).

Les tests ne tolèrent aucun écart en pixels : `SweepRule` calcule ce que PhysX change à chaque boîte et à chaque prisme, et refuse tout arrêt qui n'en vient pas. Formules et limites dans `collisions.md`, « Volumes 3D ».

Corriger un obstacle se fait dans la carte Tiled. Il n'y a ni collider, ni rigidbody, ni force physique.

## 7. Choix de jeu

Les valeurs sont dans `Data/`. Voici ce qui s'écarte du jeu Java, ou qu'il laissait indécis, avec la raison quand elle ne va pas de soi.

- **Quêtes** : la 1 se rend au Duc, les autres au tableau, où elles redeviennent disponibles. La 8 ne se fait qu'une fois et rapporte 200 pièces : cinq pioches en coûtent 150, la répéter créerait de l'argent à l'infini.
- **Objets de quête** : 12 herbes de soin à cueillir sur la carte ; une oreille sur un gobelin sur deux.
- **Armes** : les trois sets restent. L'arme équipée du même style y ajoute 0, 5 ou 10 dégâts. Sans bouclier équipé, le blocage de face reste à 60 %.
- **Arc** : munitions illimitées ; les flèches équipées ajoutent leur bonus à celui de l'arc.
- **Monstres** : portée mesurée de boîte à boîte (BUG-04), repérage du joueur de centre à centre. Lucas inflige 45 dégâts au lieu de 95, sinon il tue en trois secondes. Ils ne vivent que dans le cadre de la caméra, plus 3 tuiles, sauf un monstre provoqué, qui agit partout : l'arc porte plus loin que cette zone. Ils réapparaissent hors écran après 120 s.
- **Partie** : départ avec 150 pièces, 3 boeufs et 1 potion. La mort ramène au Port à 100 PV, sans rien perdre.
- **Carte** : la zone Île reste inaccessible. Le diaporama, les tuiles Epitech et Lucas sont conservés.

## 8. Règles de code

- Pas de singleton, d'état statique modifiable, de `Find*`, de `Resources.Load` ni de `SendMessage` ; ni injection automatique, ni ECS, ni bus d'événements global.
- `Domain` reçoit le temps et le hasard (`Tick(float)`, `IRandom`) : ni horloge système, ni `UnityEngine.Random`. Le JSON se lit et s'écrit dans `Runtime`.
- Dans `Runtime`, `UI` ne référence ni `World`, ni le joueur, ni les monstres. Le compilateur ne le vérifie pas : c'est une règle de relecture.
- C# 9, types nullables activés partout. Identifiants en anglais ; commentaires et textes en français. `record` et `init` seulement dans `Domain`.
- Champ réglé dans l'inspecteur : `[SerializeField] private Light _sun = null!;`. Ni `?.` ni `??` sur un objet Unity : ils ignorent sa destruction.
- Identifiants de données en minuscules avec tirets (`rabbit-horned`), sauf ceux des armes et des attaques, repris du jeu Java (`SW01`, `ONE_SLASH1`).
- Un `.meta` se commite avec son fichier. Les `.asmdef`, `ProjectSettings/`, `Packages/` et `Assets/Settings/` changent dans un commit dédié.

## 9. Vérifier

| Commande | Effet |
|---|---|
| `unity/tools/verify.ps1` | Compile, lance les tests EditMode et PlayMode, puis treize contrôles Python qui comparent surtout les données, la carte et les images au jeu Java. Projet fermé dans l'éditeur, GPU nécessaire |
| `unity/tools/verify.ps1 -Pure` | `Domain`, `Tiled`, les calculs de l'import de la carte (`Editor/Map/Planning`) et leurs tests, sans éditeur |
| `unity/tools/verify.ps1 -Tools` | Les tests des scripts Python : tous les `test_*.py` de `unity/tools` |
| `… -Strict` | Échoue aussi sur les avertissements C# |

La dernière ligne donne le verdict : « Tout est vert. » (code 0), « ECHEC » (1) ou « INCOMPLET » (2) si un contrôle n'a pas pu tourner. Comptent aussi comme des échecs : zéro test exécuté, un test ignoré ou sans conclusion hors de la liste `$manualTests`, une exception au journal hors d'un test. Un test sans fin est fermé après 22 minutes. Les rapports sont dans `unity/TestResults/`.

Des contrôles lisent les sources Java : `core/` doit rester dans le dépôt.

Un script ne prend jamais l'écran ni le clavier de celui qui travaille. Il ouvre l'éditeur par `Start-UnityEditor` (`unity-session.ps1`) et le jeu par `Start-HiddenDesktopProcess` (`hidden-desktop.ps1`) ; tout autre `Start-Process` a `-WindowStyle Hidden`, sinon `verify.ps1` échoue. En Python, `subprocess` reçoit `CREATE_NO_WINDOW` : aucun contrôle ne le vérifie.

Un test d'image part d'une scène vide, attend par `yield return null` (jamais `WaitForEndOfFrame`) et rend par `RenderPipeline.SubmitRenderRequest`.

## Autres documents

| Document | Contenu |
|---|---|
| `inventaire-jeu-java.md` | Tout ce que fait le jeu Java, ses bugs et les codes cités ici |
| `donnees-jeu.md` | Format des JSON |
| `collisions.md` | Carte des obstacles, grille de marche, zones |
| `interface.md` | Écrans, HUD, thème, ajout d'un écran |
| `rendu.md`, `volumes-ombre.md` | Shaders et couleurs, ombres portées |
| `relief.md`, `releve-relief.md` | Géométrie tirée de la carte, relevé des hauteurs qui la corrige |
| `audio.md` | Sons et écarts avec le jeu Java |
| `performances.md`, `validation-visuelle.md` | Budget et mode debug ; comparaison des images avec le jeu Java |
| `parcours.md` | Parties jouées par un joueur automatique, et comment en ajouter |
