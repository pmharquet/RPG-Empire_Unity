# Performances et mode debug

## Lancer les mesures

```powershell
pwsh -File unity/tools/measure.ps1
```

1. Fermer tous les Unity : le script refuse de partir sinon. Fermer aussi ce qui charge la machine ; il affiche d'abord les programmes qui prennent plus de 1 % du processeur.
2. Aucune fenêtre ne s'affiche : l'éditeur ouvre la sienne sur un bureau Windows invisible, sans prendre l'écran, le clavier ni la souris. Il lui en faut une : avec `-batchmode`, le temps GPU n'est pas garanti, et son absence est un échec.
3. Lire la ligne de chaque mesure, puis le verdict.

Toutes les mesures se suivent dans une seule session de l'éditeur, arrêtée au bout de 120 minutes (`-TimeoutMinutes`). Chacune a 20 minutes, chargement compris, ou 15 pour `nuit-vue-chargee` et `nuit-trajet-lampadaires`. Les haut-parleurs sont coupés, le son reste mixé. Les parties sont neuves et leur dossier de sauvegarde est à part.

Tout est écrit dans `unity/TestResults/performance/`, vidé des rapports précédents au départ : un rapport JSON par mesure, `performance.xml` (résultat des tests) et `unity.log`.

`verify.ps1` ne lance pas ces mesures : ce sont les tests PlayMode de catégorie `Performance`.

## Ce qui est mesuré

| Rapport | Contenu | Heure du jeu |
|---|---|---|
| `performance` | toute la carte, la caméra en bandes horizontales d'une hauteur d'image | début de partie, 9 h |
| `zone-plaine-midi`, `zone-foret-midi` | le joueur court, poursuivi, à l'endroit le plus chargé de la zone | midi |
| `zone-plaine-minuit`, `zone-foret-minuit` | de même, lampes comprises | minuit |
| `zone-ville-minuit` | vue fixe où le plus de lampes touchent l'image, (19,5 ; 17,5) | minuit |
| `nuit-vue-chargee` | vue fixe où un pixel parcourt le plus de lampes, (10,5 ; 7,5) | minuit |
| `nuit-ombres-de-lampe` | vue fixe où les ombres de lampe redessinent le plus d'objets, (45,5 ; 55,5) | minuit |
| `nuit-trajet-lampadaires` | la caméra va de lampadaire en lampadaire, à la vitesse de course ; les images mesurées ne couvrent que le début du trajet | minuit |

Déroulement de chaque mesure :

1. fermeture de la partie de la mesure précédente ;
2. 300 images sans le jeu, pour connaître les allocations de l'éditeur seul ;
3. 60 images qui allouent exprès 64 Kio, pour vérifier que le compteur d'allocations les voit ;
4. chargement de la scène `Bootstrap` et partie neuve ;
5. 1200 images jouées sans mesure : shaders et réserves ;
6. 3600 images mesurées, par blocs de 300.

Ce que ces mesures ne disent pas :

- Elles tournent dans l'éditeur, qui ajoute son propre temps processeur. `-testPlatform StandaloneWindows64` mesure dans un exécutable de développement et sert de référence ; `measure.ps1` ne le fait pas.
- Chargements, menus, écrans ouverts et attaques du joueur ne sont pas mesurés.
- Sauf en Plaine et en Forêt, le joueur reste au Port et seule la caméra se déplace : les monstres de l'endroit montré n'agissent pas.
- Dans `performance`, la caméra avance d'environ 0,9 tuile par image, bien plus vite que le joueur. Un effet qui dure, comme l'allumage des lampes, ne s'y juge pas.

### Plaine et Forêt

`ZoneSurvey` cherche l'endroit dans la carte chargée. Il compare chaque case de la zone où le joueur peut courir 3 tuiles de chaque côté, d'après :

- les monstres que la simulation y fait agir, à leur place de départ ;
- les triangles de tuiles animées, de décor et de volumes à ombre dans l'image ;
- les lampes par pixel, seulement si elles sont allumées à cette heure.

Chaque nombre est rapporté à son maximum dans la zone, puis les parts s'additionnent à égalité. C'est un choix d'endroit, pas une estimation du temps. L'endroit peut différer entre midi et minuit.

Le joueur y est posé, puis court en aller-retour par le clavier virtuel. Il est soigné sous la moitié de ses PV : sa mort arrêterait la mesure. Le test échoue si la partie s'est arrêtée ou si aucun monstre n'agit à la fin.

### Vues de nuit

Elles viennent de `unity/tools/lights/light_cost.py`. Le centre de la vue de la Ville est dans un bâtiment et aucun monstre n'agit autour : le joueur n'y serait jamais centré, c'est un pire cas.

Pour `zone-ville-minuit` et `nuit-ombres-de-lampe`, le test échoue aussi si le nombre de lampes à l'image n'est plus celui du calcul (35 et 10) : les lampes ont changé, la pire vue est à rechercher. Son rapport peut alors tenir le budget.

## Lire le résultat

Une ligne par rapport, par exemple (valeurs inventées) :

```text
DOUTE zone-plaine-midi         cpuMs 3,21 / 9,40 | gpuMs 1,80 / 2,90 | alloc 0 o | mémoire 2900 Mo | 1 bloc(s) sur 12 perturbé(s), autres programmes au plus 35 % CPU, 3 % GPU
```

- `OK` : budget tenu. `ECHEC` : budget dépassé. `DOUTE` : un temps dépasse le budget, mais d'autres programmes chargeaient la machine ; rien ne dit si le jeu en est la cause.
- `cpuMs` et `gpuMs` : médiane, puis 99e centile, en millisecondes. `alloc` : 99e centile des octets alloués par image.
- `mémoire` : plus forte mémoire totale relevée, **éditeur compris**. Elle sert à comparer deux passages, pas à connaître celle du jeu.
- `perturbé(s)` : blocs comptés malgré une charge des autres au-dessus des limites. Les pourcentages sont les plus fortes moyennes parmi les blocs comptés.

Un budget tenu avec des blocs perturbés reste `OK` : les autres programmes ralentissent le jeu. Une allocation ou une mesure absente reste un `ECHEC` : ils n'y sont pour rien.

Vient ensuite la taille du dernier exécutable construit par `build.ps1` dans `unity/Builds/Windows`, avec sa date : `measure.ps1` n'en construit pas, il peut dater d'un autre commit. Un exécutable qui ne connaît pas `-rpgSaveDir` est refusé : c'est une ébauche, sa taille n'est pas celle du jeu.

Les tests en échec sont ensuite listés avec leur message. Une mesure arrêtée avant la fin n'a pas de ligne et n'apparaît que là.

| Code de sortie | Sens |
|---|---|
| 0 | toutes les mesures tiennent le budget |
| 1 | un budget dépassé, une mesure manquante, un autre échec de test, ou rien n'a pu être lancé |
| 2 | les seuls échecs sont des `DOUTE` : à relancer sur une machine plus calme |

Dans un rapport JSON :

| Champ | Contenu |
|---|---|
| `passed`, `isDisturbed`, `isInconclusive` | budget tenu ; blocs comptés malgré une perturbation ; `DOUTE` |
| `checks` | chaque règle : limite, valeur mesurée (`null` si les relevés manquent), résultat |
| `metrics` | pour chaque mesure : nombre de relevés, médiane, 99e centile, maximum |
| `blocks` | chaque essai de bloc : première image, charge des autres de 0 à 1, `isDisturbed`, `isKept` s'il est compté |
| `environment` | machine, taille affichée (`screen`), taille d'une ombre de lampe (`lampShadowSize`), mémoire libre à la fin (`freeMemory`) |

En Plaine et en Forêt, `environment` donne aussi l'endroit, chaque charge à côté du maximum de la zone et `monstresActifsALaFin`. Pour `zone-ville-minuit` et `nuit-ombres-de-lampe`, il donne la vue et `lampesDansLImage`.

### Autres programmes

Pendant chaque bloc, `MachineLoadMeter` relève la part de la machine prise par tous les programmes sauf l'éditeur. Au-delà d'une de ces limites (`BlockPlan`), le bloc est perturbé :

| Charge des autres | Limite |
|---|---|
| processeur, moyenne du bloc | 10 % |
| processeur, plus fort dixième de seconde | 25 % |
| carte graphique, moteur le plus pris, moyenne du bloc | 5 % |

- Un bloc perturbé est refait au même endroit du trajet, jusqu'à 4 essais, tant que la mesure a commencé depuis moins de 5 minutes. Un seul essai compte : le premier sans perturbation, sinon le moins perturbé. Les essais ne sont jamais moyennés.
- Seule la charge des autres fait refaire un bloc. Une lenteur du jeu reste dans la mesure.
- Les limites n'ont pas encore été réglées sur une machine au repos.
- Le compositeur de Windows (`dwm.exe`) ne compte pas dans la charge graphique : elle suit la cadence du jeu. Un pic graphique plus court qu'un bloc n'est vu que par sa moyenne.
- Les outils que l'éditeur lance à part, comme le compilateur de shaders, comptent parmi les autres.
- Si Windows ne donne pas la charge graphique, `otherGpu` vaut `null`, le script affiche « non lu » et seul le processeur décide.

## Budget

60 images par seconde laissent 16,7 ms. Le budget par défaut (`PerformanceBudget.Default`) vise une forte marge. Un fichier de budget le remplace en entier ; tous les champs sont obligatoires.

```json
{
  "baselineFrames": 300,
  "warmupFrames": 1200,
  "measuredFrames": 3600,
  "minimumSamples": 3000,
  "rules": [
    { "metric": "cpuMs", "statistic": "median", "limit": 4.0 },
    { "metric": "cpuMs", "statistic": "percentile99", "limit": 8.3 },
    { "metric": "gpuMs", "statistic": "median", "limit": 4.0 },
    { "metric": "gpuMs", "statistic": "percentile99", "limit": 8.3 },
    { "metric": "allocatedBytes", "statistic": "percentile99", "limit": 0.0 }
  ]
}
```

Statistiques possibles : `median`, `percentile99`, `maximum`. La limite est comprise. Avec moins de `minimumSamples` mesures, la règle échoue.

| Mesure | Contenu | Source |
|---|---|---|
| `cpuMs` | le plus long du fil principal et du fil de rendu | `FrameTimingManager` |
| `gpuMs` | temps GPU | `FrameTimingManager` |
| `drawCalls`, `setPassCalls`, `triangles` | rendu, interface comprise | `ProfilerRecorder` |
| `usedMemoryBytes`, `managedMemoryBytes` | mémoire totale et gérée, éditeur compris | `ProfilerRecorder` |
| `allocatedTotalBytes` | allocations gérées de l'image, tout le processus | `ProfilerRecorder` |
| `allocatedBytes` | les mêmes, moins la médiane relevée avant de charger le jeu | calcul |

Si le compteur ne voit pas les 64 Kio alloués exprès, `allocatedBytes` est absent du rapport et sa règle échoue : un zéro n'est accepté que d'un compteur qui fonctionne. Le rapport garde le nombre vu dans `allocationControl`. Dans un test, ne pas utiliser `GC.GetAllocatedBytesForCurrentThread`, qui rend toujours 0 dans l'éditeur, mais `Is.Not.AllocatingGCMemory()`.

Variables d'environnement, lues par les tests :

| Variable | Rôle | Défaut |
|---|---|---|
| `RPG_PERF_BUDGET` | fichier JSON de budget | budget ci-dessus |
| `RPG_PERF_REPORT` | fichier du rapport `performance` ; les autres vont dans le même dossier. `measure.ps1` la fixe | `unity/TestResults/performance.json`, ou le dossier de données persistantes dans un exécutable |

## Mémoire et taille : pistes écartées

Étude faite sur `8d4e4640`. Tailles calculées d'après les fichiers et le code d'import, pas relevées dans un exécutable.

| Famille | Mémoire |
|---|---|
| tuiles : deux atlas (3072 × 1968 et 3072 × 1008) et leurs masques d'émission | 52,3 Mo |
| diaporama : six images de 1920 × 1080 | 47,5 Mo |
| ombres : soleil 4096, lampes 2048 | 40 Mo |
| maillages de la carte : 378 | 24,2 Mo |
| personnages, dont 8,4 Mo pour le joueur | 14,7 Mo |
| image du monde | 4 Mo, plus 17,8 Mo si l'écran fait 2560 × 1440 |
| sons | 3,1 Mo |

Le total, autour de 200 Mo, convient à n'importe quel PC. Ces pistes ne changent aucun pixel, mais leur gain ne vaut pas leur risque :

| Piste écartée | Gain en mémoire | Pourquoi |
|---|---|---|
| garder le diaporama en PNG et ne décoder que l'image affichée | 47,5 Mo hors diaporama, contre 2,2 Mo de PNG | à-coup possible à chaque image |
| limiter le masque d'émission aux 410 tuiles lumineuses sur 3899 | 15,2 Mo | import et shader à revalider au pixel près |
| retirer de l'atlas les 206 images qu'aucun maillage n'utilise | 2,3 Mo, 3,4 Mo avec leur masque | import à revalider au pixel près |
| resserrer l'atlas du joueur, vide à 95 % | 7 Mo au plus | découpe et pivots à refaire |
| réduire le format de sommet, 68 octets | environ 8 Mo | format, import et shader à refaire |

Compression avec perte des textures et ombres plus petites sont exclues : elles changent l'image.

## Ajouter une mesure

Une autre mesure crée un `PerformanceMeasure` et lui donne son `IPerformanceScenario`, son déplacement et le nom de son rapport.

`BootstrapScenario` est le seul lien avec le jeu : il passe l'intro et le menu, puis attend la partie. Celle-ci replace la caméra sur le joueur à chaque image : un déplacement doit appeler `LookAt` à chaque image.

Le test porte la catégorie `Performance` et `[Explicit]`. Lancé sans `measure.ps1`, il demande `-rpgSaveDir` et un dossier de test : dans l'éditeur, les réglages du joueur fausseraient la mesure. Un exécutable de test ne reçoit pas d'argument et les lit donc.

## Mode debug

F1 le bascule, dans l'éditeur et les exécutables de développement. Coupé, il ne lit que la touche F1 à chaque image : ni dessin, ni allocation. Dans une version finale, les appels à `DebugRoot`, l'affichage et le contenu du shader sont retirés.

| Couleur | Élément |
|---|---|
| rouge | collisions |
| jaune | direction |
| orange | zone d'attaque |
| cyan | chemin des monstres |
| magenta | limites des blocs de carte |
| gris clair | zones nommées |
| rose | halo des lampes choisies par la réserve, avec leur intensité et la force de leur ombre |
| violet | arêtes des volumes invisibles qui projettent les ombres |
| vert à bleu | hauteur du sol, de 0 à 8 tuiles ; le nombre s'affiche là où elle change |

P ajoute 5 PV, O en retire 5 sans descendre sous 1. Les deux touches n'agissent que si le mode debug est actif, et `IPlayerInput` ne les transmet qu'en jeu : dans un dialogue, O ne fait qu'accepter la quête.

Le composant `DebugRoot` est posé dans la scène de démarrage, qui lui fournit son shader (`Runtime/Diagnostics/DebugLines.shader`). `GameBootstrap` appelle :

- `Initialize(DebugContext)` pour chaque monde créé, avec le contexte de `WorldDebug.Describe`. Le contexte porte l'`IPlayerInput` du jeu, la caméra, un calque d'interface qui recouvre l'image du monde, la vie du joueur, une `IDebugSource` par système à montrer et un `IDebugGround` ;
- `Tick()` une fois par image, pause comprise, après la lecture des entrées et le cadrage de la caméra ;
- `Clear()` avant de libérer le monde.

Les sources sont dans `Runtime/App/DebugSources`. Une source dessine avec les méthodes de `DebugCanvas` : `Actor`, `Attack`, `Path`, `Chunk`, `Lamp`, `Line` pour un segment du monde Unity, et `Rectangle`, `Ellipse` ou `Polyline` pour les collisions. Le mode debug alloue du texte à chaque image : il doit rester coupé pendant une mesure.
