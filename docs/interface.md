# Interface Unity (UI Toolkit)

Base commune : `Runtime/UI/Common` (code) et `Content/UI/Common` (thème), sous `unity/Assets/RpgEmpire/`.
Espace de noms : `RpgEmpire.Runtime.UI.Common`.

## Présentateur et vue

- **Présentateur** : C# pur, sans `UnityEngine`. Il reçoit l'état du jeu, décide de ce qui s'affiche et parle à la vue par une interface (`IZoneBannerView`…). Le temps lui arrive par `Tick(float deltaSeconds)`. Il se teste en NUnit avec une fausse vue.
- **Vue** : classe C# ordinaire construite sur la racine d'un UXML. Elle reçoit des données d'affichage prêtes (textes, ratios, booléens), sans règle de jeu ni objet du domaine, et remonte les gestes de la souris par des événements.
- **Assemblage** : un `MonoBehaviour` par groupe d'écrans crée les vues puis les présentateurs (exemple : `HudController`).

`parent.Require<T>("nom")` trouve un élément de l'UXML et échoue clairement s'il manque. `element.SetHidden(bool)` masque par la classe `rpg-hidden`.

## Panneau et repère (BUG-30)

`GameScreen` tient le seul panneau du jeu : l'image du monde agrandie jusqu'aux bords de l'écran, des bandes noires si l'écran n'est pas en 16:9, et `GameScreen.Frame`, un repère fixe de **1280×720** posé exactement sur l'image. `UiHost`, sur le même objet, y place ses couches. Le repère ne change jamais de taille : seule son échelle change. Sa place n'est calculée que dans `GameScreen.Fit()`. Si le facteur n'est pas entier, `WorldImageScaler` garde des pixels réguliers.

| Écran | Image du monde | Place à l'écran | Pixels par unité d'interface |
|---|---|---|---|
| 1920×1080 | ×2 | tout l'écran | 1,5 |
| 2560×1440 | ×2,667 | tout l'écran | 2 |
| 3840×2160 | ×4 | tout l'écran | 3 |
| 1366×768 | ×1,422 | tout l'écran | 1,067 |
| 1920×1200 | ×2 | 1920×1080 au centre | 1,5 |

- Les pixels de l'original en repère HUD se reprennent tels quels, axe y inversé. Un pixel de l'image du monde (960×540) vaut 1,333 px de ce repère.
- Ajouter un modèle : `TemplateContainer root = host.Add(template, UiLayer.Screen);`

| Couche | Contenu |
|---|---|
| `Hud` | état du joueur, bannière, notifications |
| `Screen` | dialogue, inventaire, boutique, quêtes |
| `Menu` | pause, menu principal, intro, diaporama |

L'invite F et les barres de vie des monstres sont des sprites du monde, pas de l'interface.

## Écrans, phases et entrées

| Question | Seul responsable |
|---|---|
| Quel écran est ouvert | `UiScreenStack` (`host.Screens`) |
| Phase : intro, menu principal, partie, pause | `GameFlow`, construit sur la même pile |
| Le monde avance (monstres compris) | `GameFlow.WorldAdvances` : en partie **et** aucun écran bloquant |
| Mode des entrées | `UiInput`, seul à appeler `IPlayerInput.SwitchTo` |
| Échap | `GameFlow.HandleEscape()` : écran du dessus, sinon pause |

L'intro, le menu principal et la pause sont des écrans comme les autres : `PhaseScreens` ouvre celui de la phase.

Chaque frame, le montage lit les touches puis appelle `UiInput.Tick()`, qui traduit `IPlayerInput` en `UiAction`. `UiHost` termine la frame dans son `LateUpdate`.

```csharp
var flow = new GameFlow(host.Screens);
var uiInput = new UiInput(playerInput, flow, screenRouter.Handle, host.Hints.Use); // routeur : tout sauf Échap
```

**Une frame sert au plus une action**, et tout écran qui s'ouvre ou se ferme la termine, clic compris. La touche qui ouvre un écran n'y agit donc pas, et celle qui en ferme un n'atteint pas le jeu. Les écrans n'ont rien à faire pour cela.

**Rien ne prend le focus**, sauf le champ du nom : ni bouton, ni `KeyDownEvent`, et `SelectableListView` retire le focus à ses listes défilantes. Sinon UI Toolkit traiterait aussi Entrée, Espace et les flèches, et l'action partirait deux fois. Le champ du nom est aussi le seul à écouter `KeyDownEvent`, pour ignorer Entrée : c'est le jeu qui valide le nom, et Entrée tenue retirerait le clavier au champ.

### Noms des touches

Un texte cite l'action, jamais la touche : `text="Fermer ({CloseInventory})"` affiche « Fermer (E) », ou le bouton de la manette si elle a servi en dernier. Hors parenthèses, le nom passe en capitales : `SUR {Confirm}` donne « SUR ENTRÉE ». Les noms sont ceux d'`InputButtons`. `{Use|Confirm}` prend la première action qui a une touche ; sans touche, la parenthèse disparaît. `host.Add` s'occupe des textes de l'UXML ; un texte composé en C# passe par `host.Hints.SetText(label, texte)`, avec une mise en forme en troisième paramètre si elle dépend des touches.

### Souris

Le jeu Java n'a pas de bouton : aucun n'est ajouté, mais tout se fait aussi à la souris (CHOIX-06).

| Écran | Clic |
|---|---|
| Inventaire, boutique, tableau, journal | une ligne ou un onglet le choisit, un double-clic l'active ; hors du cadre, l'écran se ferme |
| Tableau, journal | la phrase du bas fait ce qu'elle annonce |
| Dialogue | avance ; « O = Oui » et « N = Non » répondent |
| Diaporama | image suivante, puis ferme |

`ClickFilter`, posé une seule fois dans `UiHost`, écarte les clics qui visaient l'écran précédent : des clics rapprochés au même endroit sont perdus dès qu'un écran s'ouvre ou se ferme, comme un clic dont l'appui a précédé ce changement. Dans un menu (`IgnoresRepeatedClicks`), le second clic d'un double-clic est perdu aussi. Le clic qui rend le focus à la fenêtre (`FocusGuard`) est perdu sans compter : le suivant agit.

### Ajouter un écran

1. **Présentateur** : hériter de `UiScreen`, qui reçoit la pile.

```csharp
public sealed class OptionsPresenter : UiScreen
{
    public OptionsPresenter(UiScreenStack screens) : base(screens) { }

    public void Open() => OpenOnStack();

    protected override void OnOpened() { /* remettre à neuf ; NotifyChanged() est appelé ensuite */ }

    protected override bool HandleAction(UiAction action)
    {
        // Vrai si l'action a servi. Rendre faux pour Cancel laisse la pile fermer l'écran.
    }
}
```

2. **Vue** : hériter de `UiScreenView(root, presenter)` et écrire `Render()`. La base affiche et masque `root` avec l'écran.
3. **Assemblage** : `new OptionsView(host.Add(template, UiLayer.Menu), presenter)`, avant d'ouvrir l'écran.
4. **Contrôle** : ajouter l'écran à la table de `UiAssetsTests`, qui compare noms, classes, variables et polices au code. `python unity/tools/interface.py` le vérifie aussi sans l'éditeur, d'après l'UXML que `BootstrapScene` donne au composant, et signale les styles jamais employés. Il refuse aussi un texte absent du Java : un ajout se range dans `unity/tools/textes_ajoutes.json`, sous le numéro du point de l'inventaire qui l'admet.

- `Close()` retire l'écran de la pile, avec ceux ouverts par-dessus. Un écran qui se termine seul n'a rien d'autre à faire.
- `ToggleAction` : touche de jeu qui a ouvert l'écran et le referme aussi (F, E ou G).
- `IsTextEntry` : vrai pendant une saisie ; seuls Entrée et Échap restent des actions.
- `BlocksGameplay` : vrai par défaut.
- `IgnoresRepeatedClicks` : vrai pour un menu, où un clic suffit pour agir ; faux par défaut.
- Un écran ouvert depuis le menu principal ou la pause se pose au-dessus, et Échap ne ferme que lui. `MainMenuPresenter` et `PausePresenter` passent par `IMenuOverlays` pour ouvrir les options et demander confirmation, réalisés par `MenuOverlays`.

### Un seul périphérique

Tout écran s'ouvre, se parcourt, se valide et se quitte au clavier seul ou à la manette seule : `Tests/EditMode/UiDevices` le joue avec les vraies liaisons et les vrais présentateurs. Un écran ajouté rejoint `Place` et `DeviceGame`. La colonne souris est relevée dans les vues, sans test.

Touches en positions QWERTY, boutons au nom Xbox. **vide** : impossible avec ce périphérique ; « - » : sans objet.

| Clavier | Ouvrir | Se déplacer | Valider | Revenir |
|---|---|---|---|---|
| Intro | au démarrage | - | Entrée, Espace | Échap, qui la passe aussi |
| Menu principal | fin de l'intro | W/S, flèches | Entrée, Espace | - |
| Nom | « Nouvelle Partie » | saisie | Entrée | Échap |
| Pause | Échap | W/S, flèches | Entrée, Espace | Échap |
| Options | ligne « Options » | W/S, flèches ; A/D règle | Entrée, Espace | Échap |
| Confirmation | « Retour au menu », « Quitter » | W/S, flèches | Entrée, Espace | Échap |
| Échec de chargement | « Charger », sauvegarde illisible | W/S, flèches | Entrée, Espace | Échap |
| Copie de secours chargée | « Charger » ou « Réessayer », sauvegarde abîmée ou absente | - | Entrée, Espace | Échap, qui lance aussi la partie |
| Sauvegarde | pas d'écran : ligne de la pause ou de la confirmation | - | Entrée, Espace | - |
| Inventaire | E | W/S, flèches ; A/D change de colonne | Entrée, Espace | E, Échap |
| Boutique | F, fin du dialogue du marchand | comme l'inventaire ; Q/E change d'onglet | Entrée, Espace | F, Échap |
| Tableau de quêtes | F | W/S, flèches ; D montre le détail | Entrée, Espace | F, Échap |
| Journal de quêtes | G | W/S, flèches ; D montre le détail | - | G, Échap |
| Dialogue | F | - | Entrée, Espace ; O accepte, N refuse | Échap |
| Diaporama | F | A/D, flèches, Retour arrière | Entrée, Espace | F, Échap |

| Manette | Ouvrir | Se déplacer | Valider | Revenir |
|---|---|---|---|---|
| Intro | au démarrage | - | A | B, Menu, qui la passent aussi |
| Menu principal | fin de l'intro | stick gauche, croix | A | - |
| Nom | « Nouvelle Partie » | pas de saisie : « Joueur » est prérempli | A | B, Menu |
| Pause | Menu | stick gauche, croix | A | B, Menu |
| Options | ligne « Options » | stick gauche, croix ; gauche et droite règlent | A | B, Menu |
| Confirmation | « Retour au menu », « Quitter » | stick gauche, croix | A | B, Menu |
| Échec de chargement | « Charger », sauvegarde illisible | stick gauche, croix | A | B, Menu |
| Copie de secours chargée | « Charger » ou « Réessayer », sauvegarde abîmée ou absente | - | A | B, Menu, qui lancent aussi la partie |
| Sauvegarde | pas d'écran : ligne de la pause ou de la confirmation | - | A | - |
| Inventaire | Y | stick gauche, croix | A | Y, B, Menu |
| Boutique | A, fin du dialogue du marchand | stick gauche, croix ; LB/RB change d'onglet | A | B, Menu |
| Tableau de quêtes | A | stick gauche, croix ; droite montre le détail | A | B, Menu |
| Journal de quêtes | View | stick gauche, croix ; droite montre le détail | - | View, B, Menu |
| Dialogue | A | - | A ; X accepte, RT refuse | B, Menu |
| Diaporama | A | stick gauche, croix, LT | A | B, Menu |

| Souris | Ouvrir | Se déplacer | Valider | Revenir |
|---|---|---|---|---|
| Intro | au démarrage | - | clic | clic |
| Menu principal | fin de l'intro | survol | clic | - |
| Nom | « Nouvelle Partie » | pas de saisie : « Joueur » est prérempli | second clic sur « Nouvelle Partie » | choisir une autre ligne |
| Pause | **vide** | survol | clic | « Reprendre » |
| Options | ligne « Options » | survol ; flèches de la ligne | clic | « Retour » |
| Confirmation | « Retour au menu », « Quitter » | survol | clic | « Annuler » |
| Échec de chargement | « Charger », sauvegarde illisible | survol | clic | « Annuler » |
| Copie de secours chargée | « Charger » ou « Réessayer », sauvegarde abîmée ou absente | - | clic | - |
| Sauvegarde | pas d'écran : ligne de la pause ou de la confirmation | - | clic | - |
| Inventaire | **vide** | clic, molette | double-clic | clic hors du cadre |
| Boutique | **vide**, sauf à la fin du dialogue du marchand | clic, molette, onglets | double-clic | clic hors du cadre |
| Tableau de quêtes | **vide** | clic, molette | double-clic, phrase du bas | clic hors du cadre |
| Journal de quêtes | **vide** | clic, molette | - ; un double-clic laisse le détail ouvert | phrase du bas, clic hors du cadre |
| Dialogue | **vide** | - | clic ; « O = Oui » et « N = Non » répondent | **vide** : lire jusqu'au bout |
| Diaporama | **vide** | clic : image suivante ; **vide** pour la précédente | clic | clic sur la dernière image |

Aucun bouton à l'écran n'ouvre ces écrans pendant la partie, où marcher demande déjà le clavier ou la manette.

- À l'ouverture, un menu choisit sa première ligne, un catalogue ses catégories ; le tableau et le journal rouvrent comme ils ont été fermés, avec la quête choisie (ou sa voisine si elle n'est plus listée) et son détail. Sans quête choisie, au premier passage ou après avoir pris ou rendu une quête, bas prend la première et haut la dernière.
- Revenir d'un sous-écran retrouve la ligne qui l'a ouvert.
- Dans un dialogue, valider sur un choix sans répondre vaut refus.
- Une touche tenue n'agit qu'une fois, et pas dans l'écran qu'elle ouvre. Une manette débranchée relâche tout et laisse l'écran tel quel.

## Liste sélectionnable

L'UXML contient un `ui:ScrollView`, ou un simple élément si la liste ne défile pas ; `SelectableListView` fabrique les lignes.

```csharp
var list = new SelectableListPresenter<ShopItem>(
    new SelectableListView(root.Require<ScrollView>("items")),
    item => new ListRowData(item.Name, item.PriceText),
    ListPointerMode.ClickSelects,
    wraps: false);
list.SelectionChanged += ShowDetail;
list.Activated += Buy;
list.SetItems(items);

public bool Handle(UiAction action) => list.Handle(action); // haut, bas, valider
```

- `HoverSelects` (menus) : survoler sélectionne, un clic active. `ClickSelects` (catalogues) : un clic sélectionne, un double-clic active.
- `isEnabled: false` : ligne sautée et inactive.
- Un présentateur qui n'a pas besoin de ce composant complet utilise `ListSelection` (indice, lignes désactivées sautées, boucle) et sa vue `SelectableListView.Render`.
- `Refresh()` relit les lignes sans perdre la sélection ; `Dispose()` détache la vue.

## Thème

`RpgEmpire.tss` importe le thème par défaut d'Unity, `Variables.uss` puis `Common.uss`. Il s'applique à tout le panneau : un écran n'importe que son propre USS, et y utilise les variables `--rpg-*`. Les options reprennent aussi `Menus.uss`.

| Classe | Usage |
|---|---|
| `rpg-screen` | plein écran, contenu centré |
| `rpg-window`, `__title`, `__line` | cadre des écrans de jeu, à la place et à la taille du Java ; titre ; filet |
| `rpg-list--menu` | grandes lignes en police de titre, à ajouter au `ScrollView` |
| `rpg-title` | grand titre rouge |
| `rpg-button` | flèches des options |
| `rpg-hidden` | masqué |

```xml
<ui:VisualElement class="rpg-screen">
    <ui:VisualElement class="rpg-window">
        <ui:Label text="Inventaire" class="rpg-window__title" />
        <ui:VisualElement name="items" class="rpg-list" />
    </ui:VisualElement>
</ui:VisualElement>
```

Conventions : classes `rpg-bloc__element--variante`, noms d'éléments en kebab-case, `enable-rich-text="false"` sur tout texte venant des données ou du joueur. Donner sa couleur à un texte par une classe posée sur le `Label` lui-même : le thème par défaut peut fixer celle des `Label`.

### Menus

Menu principal, nom et pause sont posés aux places exactes du jeu Java, relevées par `unity/tools/reference` (MEN-01 à 04, PAU-01 et 02). `rpg-menu`, dans `Menus.uss`, porte leurs couleurs : titre `#FF0000`, ligne choisie `#FFFF00`, sans fond ni trait.

- Une ligne ajoutée ne déplace aucune entrée du Java (CHOIX-08). Au menu, « Options » suit « Quitter le jeu » et le message descend de 40 px. En pause, « Options » précède « Reprendre », qui reste choisie à l'ouverture, « Retour au menu » suit « Quitter », et le message passe à sa droite.
- « Charger la dernière partie » se choisit toujours ; sans sauvegarde, valider affiche « Aucune sauvegarde trouvée ».
- Si la sauvegarde existe mais ne se charge pas, `LoadFailurePresenter` dit pourquoi. Il propose de réessayer si le fichier est occupé, et la copie de secours si elle est plus ancienne et peut-être lisible, avec un avertissement.
- Si la copie de secours a été chargée d'office (`IGameStarter.LoadedFrom`), le même écran le dit avant de lancer la partie, avec « Continuer » pour seul choix.
- `QuitGuard` répond à toute fermeture du jeu, croix et Alt+F4 compris. Il écrit les réglages, affichage réel relu. Si la partie n'est pas sauvegardée, il refuse une fois, met en pause et pose la question de la pause ; redemander devant la question ferme le jeu. Rien n'est demandé dans l'éditeur, avec `-batchmode`, avec `-rpgSmoke`, ni quand Windows s'arrête (`SM_SHUTTINGDOWN`) : la documentation d'Unity ne dit pas si `wantsToQuit` est alors appelé.
- Les options, la confirmation et l'échec de chargement (CHOIX-54), absents du Java, reprennent la mise en page du menu principal.
- Tous ces écrans ont un fond noir opaque, comme dans le Java (BUG-23) : en pause, ni le monde ni le HUD ne se voient.
- Chaque partie a sa propre horloge : `GameSettingsTarget.Bind(session.Clock)`, à appeler au début de chacune, lui donne le réglage « Jour permanent ».

### Cadres du jeu Java

Inventaire, boutique, tableau, journal et dialogue reprennent le Java au pixel : ses coordonnées (854×480) sont multipliées par 1280/854 en largeur et par 1,5 en hauteur. Une ligne de texte y fait 30 px, et le haut du `Label` est 6,75 px au-dessus de la hauteur écrite dans le code Java.

- `WindowText.Mark(texte, choisie)` ajoute « -> », seule marque de la ligne choisie.
- `WindowText.Wrap(texte, largeur)` coupe les lignes là où le Java les coupe ; la largeur est celle de son code. Le style ne coupe rien (`white-space: pre`).
- Le solde, l'effet d'un objet et la raison d'un refus n'existent pas dans le Java : ils occupent des places vides, sans rien déplacer (CHOIX-16).

### Polices

- Titres : `SinisterRegular.ttf`. Tous les accents français y sont, œ et ’ compris, mais **pas** « » … – — × ni l'espace fine : écrire « ... » avec trois points et éviter les guillemets français dans un titre.
  Unity applique son crénage (table GPOS), que libGDX ignore, et ne permet pas de le couper sur un fichier .ttf. Un `letter-spacing` négatif dans `Menus.uss` rend aux textes la longueur du Java ; Unity le lit en centièmes de la taille du texte, pas en pixels.
  **Écart accepté** : dans « Quitter le jeu » (menu principal), trois lettres du milieu (« er l ») sont à 2,2 à 2,4 px de leur place du Java, pour 2,1 px admis. Le contrôle automatique ne le voit pas : il ne mesure que les bords du texte. Solution connue : la police sans crénage que fabrique le menu « RPG Empire > Fabriquer la police des titres », avec des espacements resserrés, ramène cet écart à 1,6 px.
- Texte : `RpgEmpireSans-Regular.ttf`, fabriquée par `unity/tools/police/generer.py`. Le Java écrit avec `lsans-15` de libGDX, une image de Liberation Sans. Le script prend les contours de Liberation Sans dans le paquet `com.unity.ugui` et leur donne les avances et les crénages de l'image, pour que les lignes aient la même longueur. Licence OFL 1.1 : `RpgEmpireSans-OFL.txt`. Elle réserve le nom « Liberation », d'où le nom du fichier. Elle garde tous les signes de Liberation Sans : œ, ’, … et les tirets longs, absents de `lsans-15`, s'affichent aussi.
  Le style ne lit pas ce fichier, mais `RpgEmpireSans.asset`, que le menu « RPG Empire/Fabriquer la police des textes » (`TextFont`) en tire : ses lettres sont huit fois plus petites, et les tailles de `Variables.uss` huit fois plus grandes. Unity arrondit une taille au pixel d'écran ; 22,5 px s'affichait à 23 et les lignes dépassaient de 2 % celles du Java. Après un changement du `.ttf`, supprimer le `.asset` et le refaire. L'éditeur peut y ajouter les crénages lus en jouant : ne pas commiter ce changement.

### Images

Chaque écran range ses images dans son dossier `Content/UI/<Sujet>/Images`. `UiTextureImporter` règle leur import sous `Content/UI` : filtre Point, taille d'origine, sans compression ni mipmap. Il convertit aussi les pixels semi-transparents (`UiBlend`) : le jeu Java mélange en sRGB, l'interface d'Unity en linéaire, et le voile du cadre des PV y serait trop clair. Le fichier reste celui du Java.

## HUD

`HudController` expose trois présentateurs, prêts après son `Awake` :

| Présentateur | Appels du jeu |
|---|---|
| `PlayerStatus` | `SetHealth(pv, pvMax)`, `SetWeapon("SW01")` (`HB01`, `BO02`) |
| `ZoneBanner` | `SetZone(nom)` à chaque frame, nul hors zone |
| `Notifications` | `NotifyLoot(nom, quantité)`, `NotifyQuest(QuestNotice.Accepted, titre)` |

Bannière et notifications n'avancent que si aucun écran n'est ouvert (`HudAnnouncements`) : une annonce ne vieillit que lorsqu'elle est lisible. Celles d'une quête acceptée au tableau paraissent à sa fermeture.

## Boutique et dialogue

- `MenuCoordinator.OpenShop()` est la seule entrée de la boutique, à la fin du dialogue de Jean-Benoit. Il n'écoute aucune touche.
- Les répliques s'affichent d'un coup, comme dans le Java ; le texte progressif est une option, désactivée par défaut (CHOIX-14).
- `DialoguePresenter.Open(conversation, closed)` affiche une `IConversation` et lui transmet les choix ; le domaine la déroule. `closed` est appelé une fois, écran déjà fermé, que la conversation soit finie ou coupée par Échap.

## Mise en scène

1. L'objet de `GameScreen` porte aussi `UiHost`. Son `PanelSettings`, `Settings/GamePanel.asset`, utilise le thème `Content/UI/Common/RpgEmpire.tss`.
2. `HudController` : hôte et `Hud.uxml`.
3. `WindowsRoot` : hôte et UXML de l'inventaire, de la boutique, du tableau, du journal et du dialogue ; appeler `Initialize` à chaque partie, et `Clear` avant de libérer ses présentateurs.
4. `MenusRoot` : hôte, `Menus.uxml`, vidéo et son d'intro ; appeler `Initialize`.
