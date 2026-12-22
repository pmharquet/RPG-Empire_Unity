import com.badlogic.gdx.Gdx;
import com.badlogic.gdx.Input;
import com.badlogic.gdx.InputAdapter;
import com.badlogic.gdx.InputProcessor;
import com.badlogic.gdx.graphics.OrthographicCamera;
import com.badlogic.gdx.graphics.g2d.SpriteBatch;
import com.badlogic.gdx.math.Rectangle;
import com.badlogic.gdx.math.Vector2;
import com.badlogic.gdx.scenes.scene2d.ui.TextField;
import com.badlogic.gdx.utils.JsonReader;
import com.badlogic.gdx.utils.JsonValue;
import com.empire.rpg.DialogueManager;
import com.empire.rpg.InteractionImageManager;
import com.empire.rpg.Main;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.component.PositionComponent;
import com.empire.rpg.entity.Item;
import com.empire.rpg.entity.PNJ;
import com.empire.rpg.entity.mob.Mob;
import com.empire.rpg.entity.mob.MobFactory;
import com.empire.rpg.entity.player.Inventory.Inventory;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.entity.player.animations.AnimationState;
import com.empire.rpg.quest.Quest;
import com.empire.rpg.quest.QuestItem;
import com.empire.rpg.quest.QuestPlayer;
import com.empire.rpg.screen.MainMenuScreen;
import com.empire.rpg.screen.PauseScreen;
import com.empire.rpg.shop.Shop;
import com.empire.rpg.shop.Vente;

import java.io.File;
import java.lang.reflect.InvocationTargetException;
import java.lang.reflect.Method;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

/** Suites de gestes de gestes.txt : l'état des écrans, des quêtes, du sac et du joueur après chaque geste. */
final class RejeuGestes {
    private static final String[] CATEGORIES = {"Armes", "Tenue", "Consommable", "Outil", "Objet de quête", "Divers"};
    private static final Map<String, Integer> TOUCHES = Map.ofEntries(Map.entry("ENTREE", Input.Keys.ENTER),
        Map.entry("ESPACE", Input.Keys.SPACE), Map.entry("ECHAP", Input.Keys.ESCAPE), Map.entry("HAUT", Input.Keys.UP),
        Map.entry("BAS", Input.Keys.DOWN), Map.entry("GAUCHE", Input.Keys.LEFT), Map.entry("DROITE", Input.Keys.RIGHT));

    private final Banc banc;
    private final Journal journal;
    private final String quetesLivrees = Gdx.files.local("quests.json").readString("UTF-8");
    /** Identifiant : nom, catégorie, valeur, style. Les articles viennent de shop.json. */
    private final Map<String, String[]> objets = new LinkedHashMap<>();
    private final Map<String, String> ids = new LinkedHashMap<>();
    /** PNJ déplacés par la suite en cours, et leur vraie place. */
    private final Map<PNJ, Vector2> deplaces = new LinkedHashMap<>();

    RejeuGestes(Banc banc, Journal journal) {
        this.banc = banc;
        this.journal = journal;
    }

    void jouer() {
        for (String ligne : Gdx.files.local("gestes.txt").readString("UTF-8").split("\r?\n")) {
            if (ligne.isEmpty() || ligne.startsWith("#")) {
                continue;
            }
            String[] mots = ligne.split(" *\\| *");
            if (mots[0].equals("@")) {
                declarer(mots);
            } else {
                jouer(mots[0], mots[1], mots[2]);
            }
        }
    }

    private void declarer(String[] mots) {
        String[] fiche = mots.length > 3 ? new String[] {mots[2], mots[3], mots[4], "null"} : null;
        for (JsonValue v : new JsonReader().parse(Gdx.files.internal("BDD/shop.json")).get("shop")) {
            if (v.getString("name").equals(mots[2])) {
                fiche = new String[] {mots[2], v.getString("type"), v.getString("valeur"), v.getString("style", "null")};
            }
        }
        if (fiche == null) {
            throw new IllegalArgumentException("article absent de shop.json : " + mots[2]);
        }
        objets.put(mots[1], fiche);
        ids.put(mots[2], mots[1]);
    }

    private void jouer(String nom, String sac, String gestes) {
        Gdx.files.local("quests.json").writeString(quetesLivrees, false, "UTF-8");
        StringBuilder lignes = new StringBuilder();
        for (String pile : sac.equals("-") ? new String[0] : sac.split(" ")) {
            String[] p = pile.split("=");
            boolean equipe = p[1].endsWith("*");
            lignes.append(lignes.length() == 0 ? "" : ",").append(enJson(p[0], Integer.parseInt(p[1].replace("*", "")), equipe));
        }
        Gdx.files.local("BDD/inventory.json").writeString("{\"inventory\":[" + lignes + "]}", false, "UTF-8");
        new File("savegame.dat").delete();
        MainMenuScreen.setPlayerName("Essai");
        relancer();
        deplaces.forEach((pnj, place) -> position(pnj).setPosition(place.x, place.y));
        deplaces.clear();
        banc.nouveauJoueur(ScenariosJoueur.PLAINE_X, ScenariosJoueur.PLAINE_Y, "B", 100);
        journal.ligne("S", nom, "|", sac);
        noter("debut");
        for (String geste : gestes.trim().split(" +")) {
            int fois = 1;
            int etoile = geste.lastIndexOf('*');
            if (etoile > 0) {
                fois = Integer.parseInt(geste.substring(etoile + 1));
                geste = geste.substring(0, etoile);
            }
            for (int i = 0; i < fois; i++) {
                if (geste.equals("BLOCAGE")) {
                    prouverBlocage();
                    return;
                }
                if (bloquerait(geste)) {
                    journal.ligne("G", geste, "| BLOQUE");
                    return;
                }
                faire(geste);
                noter(geste);
            }
        }
    }

    /** Ce que fait Main.create pour les menus : les fichiers d'inventaire et de quêtes sont relus tels quels. */
    private void relancer() {
        banc.jeu.setScreen(null);
        banc.clavier = null;
        banc.ferme = false;
        OrthographicCamera camera = Banc.lire(banc.jeu, Main.class, "camera");
        SpriteBatch batch = Banc.lire(banc.jeu, Main.class, "batch");
        for (String champ : new String[] {"showInteractionFrame", "showQuestPlayer", "showDialogueFrame"}) {
            Banc.ecrire(banc.jeu, Main.class, champ, false);
        }
        for (String champ : new String[] {"showInteractionFrame", "showShopFrame", "showVenteFrame"}) {
            Banc.ecrire(null, PlayerCharacter.class, champ, false);
        }
        for (String champ : new String[] {"equippedArmor", "equippedConsommable", "equippedLance", "equippedEpee",
            "equippedBouclier", "equippedArc", "equippedCarquois"}) {
            Banc.ecrire(null, Inventory.class, champ, null);
        }
        Inventory.setShowInteractionFrame(false);
        Shop.setShowShopFrame(false);
        Vente.setShowVenteFrame(false);
        Banc.ecrire(null, InteractionImageManager.class, "isImageVisible", false);
        Quest quest = new Quest(camera, batch);
        QuestPlayer questPlayer = new QuestPlayer(camera, batch, quest.getQuestList());
        Banc.ecrire(banc.jeu, Main.class, "quest", quest);
        Banc.ecrire(banc.jeu, Main.class, "questPlayer", questPlayer);
        Banc.ecrire(banc.jeu, Main.class, "dialogue", new DialogueManager(camera, batch, questPlayer));
        Banc.ecrire(banc.jeu, Main.class, "inventaire", new Inventory(camera, batch));
        Banc.ecrire(banc.jeu, Main.class, "shop", new Shop(camera, batch));
        Banc.ecrire(banc.jeu, Main.class, "vente", new Vente(camera, batch));
        Banc.ecrire(banc.jeu, Main.class, "pauseScreen", new PauseScreen());
        appeler(banc.jeu, Main.class, "initializeGame");
        Mob.allMobs.clear();
    }

    private void faire(String geste) {
        String[] g = geste.split(":", 2);
        PlayerCharacter joueur = joueur();
        HealthComponent sante = (HealthComponent) joueur.getComponent(HealthComponent.class);
        switch (g[0]) {
            case "aller": {
                Vector2 v = lieu(g[1]);
                placer(joueur, v.x, v.y);
                break;
            }
            case "deplacer": {
                String[] p = g[1].split(",");
                PNJ pnj = pnj(p[0]);
                deplaces.putIfAbsent(pnj, pnj.getPosition());
                position(pnj).setPosition(Float.parseFloat(p[1]), Float.parseFloat(p[2]));
                break;
            }
            case "tourner":
                tourner(joueur, Map.of("H", "UP", "B", "DOWN", "G", "LEFT", "D", "RIGHT").get(g[1]));
                break;
            case "donner": {
                String[] p = g[1].split("=");
                String[] f = objets.get(p[0]);
                Item objet = new Item(f[0], Integer.parseInt(p[1]), f[1], "", Integer.parseInt(f[2]), false, f[3]);
                appeler(Banc.lire(banc.jeu, Main.class, "shop"), Shop.class, "addItemToInventory", objet);
                Inventory.loadInventoryFromJson();
                break;
            }
            case "tuer":
                tuer(g[1]);
                break;
            case "pv":
                sante.setCurrentHealthPoints(Integer.parseInt(g[1]));
                break;
            case "set":
                banc.appuyer(g[1]);
                break;
            case "charger": // Quitter, relancer, « Charger la dernière partie »
                relancer();
                if (!banc.jeu.loadSavedGame()) {
                    journal.ligne("R", "echec");
                    banc.jeu.setScreen(new MainMenuScreen());
                }
                break;
            case "menu": // Quitter, relancer, jusqu'au menu principal
                MainMenuScreen.setPlayerName("");
                relancer();
                banc.jeu.setScreen(new MainMenuScreen());
                break;
            case "nom":
                ecrireNom(g[1]);
                break;
            case "nouvelle": // Quitter, relancer, « Nouvelle Partie » : ne fait que fermer le menu
                relancer();
                break;
            case "mourir":
                joueur.takeDamage(1000);
                banc.image();
                Mob.allMobs.clear();
                break;
            default:
                banc.taper(TOUCHES.containsKey(geste) ? TOUCHES.get(geste) : Input.Keys.valueOf(geste));
        }
        banc.image();
    }

    /**
     * Un clic à la place du champ, puis une image par lettre : le jeu qui tourne derrière lit les mêmes touches. Tant
     * que le nom n'est pas demandé, ni le clic ni les lettres n'arrivent au champ.
     */
    private void ecrireNom(String nom) {
        TextField champ = Banc.lire(menu(), MainMenuScreen.class, "playerNameField");
        InputProcessor clavier = banc.clavier == null ? new InputAdapter() : banc.clavier;
        String attendu = champ.isVisible() ? champ.getText() + nom : champ.getText();
        int x = Math.round(champ.getX() + champ.getWidth() / 2);
        int y = Gdx.graphics.getHeight() - Math.round(champ.getY() + champ.getHeight() / 2);
        clavier.touchDown(x, y, 0, Input.Buttons.LEFT);
        clavier.touchUp(x, y, 0, Input.Buttons.LEFT);
        for (char lettre : nom.toCharArray()) {
            clavier.keyTyped(lettre);
            banc.taper(Input.Keys.valueOf(String.valueOf(lettre).toUpperCase()));
        }
        if (!champ.getText().equals(attendu)) {
            throw new IllegalStateException("champ du nom : " + champ.getText() + ", attendu " + attendu);
        }
    }

    /** Le menu principal, ou null s'il est quitté. */
    private MainMenuScreen menu() {
        Object ecran = Banc.lire(banc.jeu, Main.class, "currentScreen");
        return ecran instanceof MainMenuScreen ? (MainMenuScreen) ecran : null;
    }

    /** W ou S au tableau sans quête disponible ni sélection : la boucle de Quest.getNextQuestByIndex ne finit pas. */
    private boolean bloquerait(String geste) {
        Quest quest = Banc.lire(banc.jeu, Main.class, "quest");
        return (geste.equals("S") || geste.equals("W")) && Banc.<Boolean>lire(banc.jeu, Main.class, "showInteractionFrame")
            && Banc.<Integer>lire(quest, Quest.class, "selectedQuestIndex") == -1
            && quest.getQuestList().stream().noneMatch(q -> q.getStatus() == 0 && !q.isUnique());
    }

    /** Vraie touche S : l'image doit encore tourner au bout de deux secondes. Dernier geste possible du banc. */
    private void prouverBlocage() {
        Thread image = new Thread(() -> banc.taper(Input.Keys.S));
        image.setDaemon(true);
        image.start();
        try {
            image.join(2000);
        } catch (InterruptedException e) {
            throw new IllegalStateException(e);
        }
        journal.ligne("G S |", image.isAlive() && image.getStackTrace().length > 0 ? "BLOQUE par "
            + java.util.Arrays.stream(image.getStackTrace()).filter(t -> t.getClassName().startsWith("com.empire")).findFirst()
                .map(t -> t.getClassName() + "." + t.getMethodName()).orElse("?") : "passe");
    }

    private void tuer(String espece) {
        PlayerCharacter joueur = joueur();
        float x = joueur.getX();
        float y = joueur.getY();
        placer(joueur, ScenariosJoueur.PLAINE_X, ScenariosJoueur.PLAINE_Y);
        tourner(joueur, "RIGHT");
        MobFactory.createMob(espece, new Vector2(joueur.getX() + 10, joueur.getY() - 30),
            Banc.lire(banc.jeu, Main.class, "collisionManager"));
        Mob mob = Mob.allMobs.get(0);
        HealthComponent sante = (HealthComponent) mob.getComponent(HealthComponent.class);
        sante.setCurrentHealthPoints(1);
        mob.getCollisionBounds().setPosition(joueur.getX() + 25, joueur.getY() - 20);
        banc.appuyer("C");
        for (int i = 0; i < 90; i++) {
            banc.image();
        }
        if (sante.getCurrentHealthPoints() > 0 || Mob.allMobs.contains(mob)) {
            throw new IllegalStateException(espece + " a survécu");
        }
        placer(joueur, x, y);
    }

    private static void tourner(PlayerCharacter joueur, String cote) {
        Banc.ecrire(joueur, PlayerCharacter.class, "lastFacingDirection", AnimationState.valueOf("STANDING_" + cote));
    }

    /** Le jeu ne recale la boîte de collision qu'en marchant : sans elle, les coups partiraient de l'ancien endroit. */
    private static void placer(PlayerCharacter joueur, float x, float y) {
        Rectangle boite = joueur.getCollisionBounds();
        boite.setPosition(boite.x + x - joueur.getX(), boite.y + y - joueur.getY());
        ((PositionComponent) joueur.getComponent(PositionComponent.class)).setPosition(x, y);
    }

    private Vector2 lieu(String nom) {
        if (nom.contains(",")) {
            String[] xy = nom.split(",");
            return new Vector2(Float.parseFloat(xy[0]), Float.parseFloat(xy[1]));
        }
        if (nom.equals("tableau")) {
            return new Vector2(52 * 48, 45 * 49);
        }
        if (nom.equals("marchand")) {
            return new Vector2(1330, 1850);
        }
        return pnj(nom).getPosition().add(48, 10);
    }

    private PNJ pnj(String nom) {
        for (PNJ pnj : Banc.<List<PNJ>>lire(banc.jeu, Main.class, "pnjList")) {
            if (pnj.getName().equals(nom)) {
                return pnj;
            }
        }
        throw new IllegalArgumentException(nom);
    }

    private static PositionComponent position(PNJ pnj) {
        return (PositionComponent) pnj.getComponent(PositionComponent.class);
    }

    private void noter(String geste) {
        PlayerCharacter joueur = joueur();
        HealthComponent sante = (HealthComponent) joueur.getComponent(HealthComponent.class);
        String[] etat = RejeuJoueur.etat(joueur).split(" ");
        journal.ligne("G", geste, "|", ecrans(), "|", quetes(), "|", sac(), "|", sante.getCurrentHealthPoints(),
            joueur.getX(), joueur.getY(), etat[1], etat[2], "|", joueur.getName().isEmpty() ? "-" : joueur.getName());
    }

    private String ecrans() {
        Main jeu = banc.jeu;
        java.util.List<String> ouverts = new java.util.ArrayList<>();
        MainMenuScreen menu = menu();
        if (menu != null) {
            TextField champ = Banc.lire(menu, MainMenuScreen.class, "playerNameField");
            ouverts.add("menu " + Banc.<String[]>lire(menu, MainMenuScreen.class, "options")
                [Banc.<Integer>lire(menu, MainMenuScreen.class, "selectedOption")]
                + (champ.isVisible() ? " nom «" + champ.getText() + "»" : "")
                + Banc.<String>lire(menu, MainMenuScreen.class, "statusMessage").replaceAll("^(.)", " : $1")
                + (banc.ferme ? " : jeu fermé" : ""));
        }
        DialogueManager dialogue = Banc.lire(jeu, Main.class, "dialogue");
        if (dialogue.isShowDialogueFrame()) {
            ouverts.add("dialogue " + Banc.lire(dialogue, DialogueManager.class, "currentSpeaker") + " "
                + (1 + Banc.<Integer>lire(dialogue, DialogueManager.class, "dialogueIndex")));
        }
        if (Banc.<Boolean>lire(jeu, Main.class, "showInteractionFrame")) {
            Quest quest = Banc.lire(jeu, Main.class, "quest");
            boolean detail = Banc.<Boolean>lire(quest, Quest.class, "showDescription")
                && !Banc.<String>lire(quest, Quest.class, "descriptionText").isEmpty();
            ouverts.add("tableau " + liste(quest.getQuestList(), q -> q.getStatus() == 0 && !q.isUnique(),
                Banc.<Integer>lire(quest, Quest.class, "selectedQuestIndex")) + (detail ? " detail" : ""));
        }
        if (Banc.<Boolean>lire(jeu, Main.class, "showQuestPlayer")) {
            QuestPlayer q = Banc.lire(jeu, Main.class, "questPlayer");
            int choix = Banc.<Integer>lire(q, QuestPlayer.class, "selectedQuestIndex");
            ouverts.add("journal " + liste(q.getQuestList(), x -> x.getStatus() > 0, choix)
                + (choix >= 0 && Banc.<Boolean>lire(q, QuestPlayer.class, "showDescription") ? " detail" : ""));
        }
        if (Inventory.getShowInteractionFrame()) {
            ouverts.add("inventaire " + catalogue(Banc.lire(jeu, Main.class, "inventaire"), Inventory.class));
        }
        if (Shop.getShowShopFrame()) {
            ouverts.add("achat " + catalogue(Banc.lire(jeu, Main.class, "shop"), Shop.class));
        }
        if (Vente.getShowVenteFrame()) {
            ouverts.add("vente " + catalogue(Banc.lire(jeu, Main.class, "vente"), Vente.class));
        }
        if (InteractionImageManager.getIsImageVisible()) {
            ouverts.add("diapo");
        }
        PauseScreen pause = Banc.lire(jeu, Main.class, "pauseScreen");
        if (pause.isVisible()) {
            ouverts.add("pause " + Banc.<String[]>lire(pause, PauseScreen.class, "options")
                [Banc.<Integer>lire(pause, PauseScreen.class, "selectedOption")]
                + Banc.<String>lire(pause, PauseScreen.class, "statusMessage").replaceAll("^(.)", " : $1"));
        }
        return ouverts.isEmpty() ? "-" : String.join(" + ", ouverts);
    }

    private static String liste(List<QuestItem> quetes, java.util.function.Predicate<QuestItem> visible, int choix) {
        String s = quetes.stream().filter(visible).map(q -> q.getId() + (quetes.indexOf(q) == choix ? "*" : ""))
            .collect(Collectors.joining(","));
        return s.isEmpty() ? "vide" : s;
    }

    /** Catégorie, colonne (c catégories, o objets), rang choisi, premier rang visible, contenu de la catégorie. */
    private String catalogue(Object menu, Class<?> classe) {
        int categorie = Banc.<Integer>lire(menu, classe, "selectedCategoryIndex");
        List<Item> contenu = Banc.<List<Item>>lire(menu, classe, "items").stream()
            .filter(i -> i.getType().equalsIgnoreCase(CATEGORIES[categorie])).collect(Collectors.toList());
        return categorie + (Banc.<Boolean>lire(menu, classe, "inCategorySelection") ? " c " : " o ")
            + Banc.lire(menu, classe, "selectedObjectIndex") + " " + Banc.lire(menu, classe, "scrollOffset") + " ["
            + contenu.stream().map(i -> pile(i.getName(), i.getQuantity(), i.getStates())).collect(Collectors.joining(" ")) + "]";
    }

    private String pile(String nom, int quantite, boolean equipe) {
        return ids.getOrDefault(nom, nom) + "=" + quantite + (equipe ? "*" : "");
    }

    private String quetes() {
        return Banc.<Quest>lire(banc.jeu, Main.class, "quest").getQuestList().stream()
            .map(q -> q.getId() + ":" + q.getStatus()).collect(Collectors.joining(" "));
    }

    /** Le fichier fait foi : c'est ce qui reste au joueur. */
    private String sac() {
        java.util.List<String> piles = new java.util.ArrayList<>();
        for (JsonValue v : new JsonReader().parse(Gdx.files.local("BDD/inventory.json")).get("inventory")) {
            piles.add(pile(v.getString("name"), v.getInt("quantity"), v.getBoolean("states", false)));
        }
        return piles.isEmpty() ? "vide" : String.join(" ", piles);
    }

    private String enJson(String id, int quantite, boolean equipe) {
        String[] f = objets.get(id);
        return "{name:\"" + f[0] + "\",quantity:" + quantite + ",type:\"" + f[1] + "\",description:\"\",valeur:" + f[2]
            + ",states:" + equipe + ",style:\"" + f[3] + "\"}";
    }

    private PlayerCharacter joueur() {
        return Banc.lire(banc.jeu, Main.class, "player");
    }

    private static void appeler(Object objet, Class<?> classe, String methode, Object... args) {
        try {
            for (Method m : classe.getDeclaredMethods()) {
                if (m.getName().equals(methode) && m.getParameterCount() == args.length) {
                    m.setAccessible(true);
                    m.invoke(objet, args);
                    return;
                }
            }
            throw new IllegalArgumentException(methode);
        } catch (IllegalAccessException | InvocationTargetException e) {
            throw new IllegalStateException(e);
        }
    }
}
