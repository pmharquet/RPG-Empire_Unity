# Parcours automatisés

Un joueur automatique lance la scène `Bootstrap` et joue comme une personne : il presse des touches, lit l'écran et marche jusqu'à ses objectifs. Il n'appelle jamais une méthode du jeu pour agir. Le code est dans `unity/Assets/RpgEmpire/Tests/PlayMode/Journeys`.

## Parcours

| Test | Contenu | Bugs du jeu Java couverts |
|---|---|---|
| `Opening` | Intro passée, menu, nom saisi, partie neuve, premiers pas dans les quatre directions | 01, 31 |
| `Intro` | En temps réel, sans toucher à rien : images comparées à celles du Java, vidéo et son jusqu'au bout, menu ouvert seul, puis partie neuve. Demande une sortie audio | 17 |
| `GoblinQuest` | Dialogue du Duc, quête acceptée, dix gobelins tués avec les trois armes, butin, rendu, récompense | 02, 03, 07, 09 |
| `Shop` | Achat, refus faute de pièces, équipement, dégâts mesurés avant et après, revente, rachat | 12, 16 |
| `Save` | Pause, sauvegarde, retour au menu, chargement à l'identique, autre partie neuve | 11, 31 |
| `Death` | Un gobelin frappe des quatre côtés et à sa cadence, mort, réapparition au Port | 04, 05 |
| `Map` | Les onze zones accessibles, chacune annoncée par sa bannière | |
| `Npcs` | Les douze habitants rejoints à pied, chacun répond | |
| `Combo` | Trois clics rapides, puis second clic tardif | 08 |
| `QuestBoard` | Tableau vidé de ses quêtes, puis navigation | 15 |
| `QuestDetails` | Tableau : titre, description, auteur et récompense des quêtes 2 à 8, repli par D, tour complet au clavier | |
| `QuestSteps` | Quêtes 3 et 8 suivies jusqu'au rendu : chaque annonce paraît une fois, dans l'ordre et assez longtemps ; journal lu à chaque étape | 02 |
| `QuestProgress` | Sauvegarde au milieu des quêtes 3, 7 et 8, un lapin de plus non sauvegardé, chargement : progression reprise à la sauvegarde, sans annonce, puis quêtes finies | 02 |
| `BlockingScreens` | Touches de jeu sans effet et monde figé derrière chaque écran | 24 |
| `Gamepad` | Sans clavier ni souris : partie neuve, quête refusée puis acceptée, diaporama en avant et en arrière | |
| `Herbs` | Une herbe cueillie, son étiquette, second appui sans effet, partie sauvegardée puis rechargée sans la faire repousser, repousse en 120 s de jeu, seconde récolte | |
| `Quest2` à `Quest8` | Les quêtes du tableau prises, accomplies à pied et rendues : objets demandés retirés et pas un de plus, pièces reçues une seule fois, quête redevenue disponible sauf la 8, qui quitte le tableau. Les quêtes 3 et 7 comptent les mêmes lapins, et la 3 est refaite depuis zéro. Un lapin ordinaire ne compte pas pour la 4. La 4 part avec l'argent des quêtes 1 à 3 (règle 3). La 5 se fait avec la quête 1 du Duc | 02, 03 |
| `FullGame` | Trois parties neuves et deux chargements d'affilée : chaque partie disparaît en entier au retour au menu | 11 |
| `Healing` | Soins refusés à pleine vie, puis potion et viandes à la suite après de vrais coups : PV, quantités et jauge | 12 |
| `ShieldAndArmor` | Même gobelin, même attaque : coup reçu sans défense, bouclier levé (face, côté, dos, un cas chacun), puis avec chaque armure, seule et avec le bouclier. Boucliers de fer et de carbone de face, avec et sans l'armure de carbone, payés par la quête « Chasse aux lapins ». PV perdus comparés au calcul du domaine. Clic droit sans effet pendant un coup d'épée, avec la lance et avec l'arc | 06, 12 |
| `ShieldFeedback` | En temps réel : bouclier affiché du bon côté, son du bouclier levé, son de parade à la place du son de blessure. Demande une sortie audio | 06 |
| `DialoguePace` | En temps réel, option « Texte progressif » activée : 60 caractères par seconde. Après trois essais avec une image de plus de 0,2 s, échoue avec « machine trop lente » | |
| `EverySound` | Les treize sons, de l'intro à la forge : instant, nombre, volume, pause et coupure | |

Tout parcours échoue aussi à la première erreur du journal de Unity.

`ShieldAndArmor` joint ses mesures au résultat de chaque test et garde dans `unity/TestResults/captures/` une image du bouclier levé par direction, `bouclier-*.png`, à regarder.

## Lancer

`pwsh -File unity/tools/verify.ps1` les joue avec les autres tests PlayMode. Dans l'éditeur : fenêtre Test Runner, onglet PlayMode, catégorie `Parcours`.

**Sauvegardes.** Les parcours sauvegardent pour de vrai. Ils sont ignorés si Unity n'a pas été lancé avec `-rpgSaveDir "D:\dossier-de-test"`, ou si ce dossier est celui du joueur.

En cas d'échec, `unity/TestResults/parcours/` contient, par parcours, un `.txt` (attendu non tenu, dernières étapes, état de la partie) et un `.png` du monde et de l'interface. L'image est rendue exprès, donc disponible aussi sans fenêtre (`-batchmode`) ; si le rendu est uniforme, le texte le dit et aucune image n'est écrite.

## Règles communes

Un parcours sert de preuve : il ne compte que s'il joue comme une personne.

1. **Même pas de temps que le jeu.** 1/60 s par image, fixé par `JourneyFixture`. Ne changer ni `Time.timeScale` ni `Time.captureDeltaTime` dans un parcours.
2. **Temps accéléré seulement s'il donne le même résultat.** Accélérer, c'est enchaîner les images sans attendre, jamais allonger le pas. Ce qui suit l'horloge réelle (son, vidéo de l'intro, chargement, perte de focus) se joue en temps réel : `protected override bool IsRealTime => true;`. Les délais du pilote restent alors comptés en images, donc plus longs sous 60 images/s : pour une durée à contrôler, mesurer avec `Time.realtimeSinceStartup`.
3. **Rien de triché.** Le parcours agit par les touches, la souris ou la manette, et ne fait que lire l'état du jeu. Il ne modifie ni PV, ni objets, ni pièces, ni quêtes, ni position, ni heure, ni monstres, et ne charge pas de sauvegarde préparée hors du jeu. Seule exception, `Quest4` : le montage du test remet les 430 pièces des quêtes 1 à 3 (180, 100 et 150), que `GoblinQuest`, `Quest2` et `Quests3And7` gagnent pour de vrai. Avec les 150 du départ, le parcours achète lui-même de quoi survivre aux Lucas : armure et lance en carbone, 13 potions.
4. **Limites de temps.** Chaque attente a un délai en secondes de jeu. Chaque parcours a 20 minutes réelles, chargement compris (`MaxMilliseconds`).
5. **Attendu chiffré et vu échouer.** L'attendu vient de l'inventaire ou des données, pas d'une exécution précédente. Casser une fois ce que le parcours prouve et vérifier qu'il échoue.
6. **Un fichier par sujet.** `Scenarios/<Sujet>.cs` pour les étapes, `Game/<Sujet>JourneyTests.cs` pour une classe qui hérite de `JourneyFixture`. Ce qui manque au pilote va dans `Pilot/Pilot.<Sujet>.cs`. Aucun changement dans un fichier partagé sans l'accord de son auteur.
7. **Coché après exécution.** Un point de `inventaire-jeu-java.md` n'est coché que quand sa preuve a réussi sur l'arbre intégré.

## Fonctionnement

- `Pilot/` : le joueur automatique, sans dépendance à Unity. `Pilot` attend, appuie, marche par A*, vise et combat. `JourneyRunner` déroule un parcours et constate les échecs.
- `Scenarios/` : les parcours, écrits avec le pilote.
- `Game/` : le lien avec Unity. `VirtualHands` simule un clavier et une souris, `GameLink` donne l'état du jeu, `SaveSandbox` protège les sauvegardes du joueur.

**Temps.** Chaque image avance le jeu de 1/60 s (`Time.captureDeltaTime`), aussi vite que la machine le permet. La simulation est donc celle d'une partie normale : l'accélération ne change aucune collision. Les délais du pilote se comptent en images et ne dépendent pas de la machine.

**Entrées.** Le clavier, la souris et la manette virtuels sont lus par le vrai `PlayerInputReader`, avec les liaisons de `RpgEmpire.inputactions` : changer une touche du jeu sans changer le pilote fait échouer `VirtualHandsTests`. Seule exception, le nom du joueur : un clavier virtuel ne passe pas par Windows, d'où les champs de texte de Unity tirent leurs caractères ; `VirtualHands` les envoie donc lui-même au champ qui a le focus. À la manette, le pilote valide le nom que le jeu propose ; combat, inventaire et repas du pilote restent au clavier.

## Écrire un parcours

```csharp
public static IEnumerator Run(Pilot pilot)
{
    yield return Opening.StartNewGame(pilot);
    yield return pilot.TalkTo(pilot.Npc("marie"));
    yield return pilot.ReadDialogue();
    yield return pilot.WaitForScreen(ScreenKind.Playing);
}
```

`yield return null` attend une image, `yield return` d'une étape l'attend en entier. Toute attente a un délai. `Pilot.Check` et `Pilot.CheckEqual` arrêtent le parcours si l'attendu n'est pas tenu. La classe de test tient en quelques lignes ; le nom passé à `Play` est celui des constats d'échec :

```csharp
public sealed class HerbsJourneyTests : JourneyFixture
{
    [UnityTest, Timeout(MaxMilliseconds)]
    public IEnumerator Herbs_GrowBackAfterTwoMinutes() => Play("herbes", pilot => Herbs.Run(pilot, HerbLink.Find()));
}
```
