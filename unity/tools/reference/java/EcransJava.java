import com.badlogic.gdx.ApplicationAdapter;
import com.badlogic.gdx.Gdx;
import com.badlogic.gdx.Input;
import com.badlogic.gdx.backends.lwjgl3.Lwjgl3Application;
import com.badlogic.gdx.backends.lwjgl3.Lwjgl3ApplicationConfiguration;
import com.badlogic.gdx.graphics.Color;
import com.badlogic.gdx.graphics.GL20;
import com.badlogic.gdx.graphics.OrthographicCamera;
import com.badlogic.gdx.graphics.Pixmap;
import com.badlogic.gdx.graphics.PixmapIO;
import com.badlogic.gdx.graphics.g2d.BitmapFont;
import com.badlogic.gdx.graphics.g2d.SpriteBatch;
import com.badlogic.gdx.graphics.glutils.FrameBuffer;
import com.badlogic.gdx.graphics.glutils.ShapeRenderer;
import com.badlogic.gdx.maps.MapLayer;
import com.badlogic.gdx.maps.tiled.TiledMapTileLayer;
import com.badlogic.gdx.maps.tiled.tiles.AnimatedTiledMapTile;
import com.badlogic.gdx.scenes.scene2d.Stage;
import com.badlogic.gdx.scenes.scene2d.ui.TextField;
import com.empire.rpg.DialogueManager;
import com.empire.rpg.InteractionImageManager;
import com.empire.rpg.Main;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.component.PositionComponent;
import com.empire.rpg.entity.player.Inventory.Inventory;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.map.MapManager;
import com.empire.rpg.quest.Quest;
import com.empire.rpg.quest.QuestPlayer;
import com.empire.rpg.screen.MainMenuScreen;
import com.empire.rpg.screen.PauseScreen;
import com.empire.rpg.screen.Screen;
import com.empire.rpg.shop.Shop;
import com.empire.rpg.shop.Vente;
import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;

import java.io.File;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;

/**
 * Rend les états d'interface de interface/etats.json avec le vrai Main du jeu Java, hors écran.
 * Main.create() et Main.render() sont appelés tels quels ; seuls sont remplacés le clavier, et les
 * SpriteBatch et ShapeRenderer par des versions qui notent ce qu'elles dessinent (voir Releve).
 * Arguments : etats.json, dossier assets, dossier de sortie, noms d'états (tous par défaut).
 * À lancer par ecrans_java.py, dans un dossier jetable : le jeu écrit dans son dossier courant.
 */
public class EcransJava extends ApplicationAdapter {
    /** Le jeu s'ouvre en plein écran ; le menu et la pause, en pixels, sont conçus pour 1920x1080. */
    private static final int LARGEUR = 1920, HAUTEUR = 1080;
    private static final ObjectMapper JSON = new ObjectMapper();
    private final File etats, assets, sortie;
    private final Set<String> demandes = new HashSet<>();
    private final Set<Integer> touches = new HashSet<>();
    private final Releve releve = new Releve();
    private final Map<Integer, FrameBuffer> tampons = new HashMap<>();
    private Main jeu;
    private JsonNode donnees;

    private EcransJava(String[] args) {
        etats = new File(args[0]);
        assets = new File(args[1]);
        sortie = new File(args[2]);
        demandes.addAll(Arrays.asList(args).subList(3, args.length));
    }

    @Override
    public void create() {
        try {
            if (Gdx.graphics.getWidth() != LARGEUR || Gdx.graphics.getHeight() != HAUTEUR) {
                throw new IllegalStateException("fenêtre " + Gdx.graphics.getWidth() + "x" + Gdx.graphics.getHeight()
                    + " au lieu de " + LARGEUR + "x" + HAUTEUR);
            }
            Gdx.input = clavier();
            jeu = new Main();
            jeu.create();
            jeu.setScreen(null); // Quitte l'intro, dont aucune image n'est rendue.
            figerAnimations(lire(jeu, "mapManager"));
            espionner(jeu);
            donnees = JSON.readTree(etats);
            for (JsonNode etat : donnees.get("etats")) {
                String nom = etat.get("nom").asText();
                if (demandes.isEmpty() || demandes.contains(nom)) {
                    try {
                        rendre(nom, etat);
                    } catch (Exception e) { // Les autres états restent utiles : ecrans_java.py signale les manquants.
                        System.err.println("ETAT EN ECHEC " + nom);
                        e.printStackTrace();
                    }
                }
            }
        } catch (Throwable e) {
            e.printStackTrace();
            System.err.flush();
            Runtime.getRuntime().halt(1);
        }
        System.out.println("RENDU " + Gdx.gl.glGetString(GL20.GL_RENDERER));
        System.out.flush();
        Runtime.getRuntime().halt(0);
    }

    private void rendre(String nom, JsonNode etat) throws Exception {
        String ecran = etat.get("ecran").asText();
        // Menu et pause en 1920x1080, réduits ensuite par ecrans_java.py ; le reste directement en 1280x720.
        boolean plein = !ecran.equals("jeu");
        int w = plein ? LARGEUR : 1280, h = plein ? HAUTEUR : 720;
        reinitialiser(etat);
        jeu.resize(w, h);
        image(w, h, false, "NUM_" + etat.path("set").asInt(1));
        image(w, h, false);
        MainMenuScreen menu = ecran.equals("menu") ? ouvrirMenu(w, h) : null;
        if (ecran.equals("pause")) {
            image(w, h, false, "ESCAPE");
        }
        for (JsonNode touche : etat.path("touches")) {
            image(w, h, false, touche.asText());
        }
        if (etat.has("saisie")) {
            saisir(menu, etat.get("saisie").asText());
        }
        // Un monstre proche a pu frapper pendant la mise en place.
        PlayerCharacter joueur = lire(jeu, "player");
        ((HealthComponent) joueur.getComponent(HealthComponent.class)).setCurrentHealthPoints(etat.path("pv").asInt(100));
        if (!etat.hasNonNull("zone")) {
            // Bannière au bout de ses 3 secondes : le jeu l'éteint pendant une image (BUG-13).
            ecrire(lire(jeu, "zoneUI"), "displayTime", 4f);
            if (etat.hasNonNull("zoneExpiree")) {
                image(w, h, false); // Dès l'image suivante, le jeu la rallume.
            }
        }
        Pixmap image = image(w, h, true);
        Map<String, Object> rapport = new LinkedHashMap<>();
        rapport.put("nom", nom);
        rapport.put("elements", releve.elements(image, polices(menu)));
        PixmapIO.writePNG(Gdx.files.absolute(new File(sortie, nom + ".png").getPath()), image, 1, true);
        image.dispose();
        JSON.writerWithDefaultPrettyPrinter().writeValue(new File(sortie, nom + ".json"), rapport);
        jeu.setScreen(null);
    }

    /** Une image du jeu, avec les touches qui viennent d'être enfoncées. */
    private Pixmap image(int w, int h, boolean garder, String... enfoncees) throws Exception {
        for (String touche : enfoncees) {
            touches.add(Input.Keys.class.getField(touche).getInt(null));
        }
        releve.vider();
        FrameBuffer tampon = tampons.computeIfAbsent(w, k -> new FrameBuffer(Pixmap.Format.RGBA8888, w, h, false));
        tampon.begin();
        try {
            jeu.render();
            return garder ? Pixmap.createFromFrameBuffer(0, 0, w, h) : null;
        } finally {
            tampon.end();
            touches.clear();
        }
    }

    /** Remet fichiers, joueur et cadres dans l'état d'une partie qui commence, puis applique les données de l'état. */
    private void reinitialiser(JsonNode etat) throws Exception {
        for (String fichier : new String[] {"quests.json", "BDD/inventory.json", "BDD/shop.json"}) {
            Files.copy(new File(assets, fichier).toPath(), new File(fichier).toPath(), StandardCopyOption.REPLACE_EXISTING);
        }
        if (etat.hasNonNull("inventaire")) {
            JSON.writeValue(new File("BDD/inventory.json"),
                Map.of("inventory", donnees.get("inventaires").get(etat.get("inventaire").asText())));
        }
        File sauvegarde = new File("savegame.dat");
        Files.deleteIfExists(sauvegarde.toPath());
        if (etat.path("sauvegardeImpossible").asBoolean()) {
            sauvegarde.mkdir(); // Un dossier à la place du fichier : l'écriture échoue.
        }
        Inventory.setShowInteractionFrame(false);
        Shop.setShowShopFrame(false);
        Vente.setShowVenteFrame(false);
        for (String champ : new String[] {"showInteractionFrame", "showShopFrame", "showVenteFrame"}) {
            ecrire(PlayerCharacter.class, champ, false);
        }
        ecrire(InteractionImageManager.class, "isImageVisible", false);
        ecrire(jeu, "showInteractionFrame", false);
        ecrire(jeu, "showQuestPlayer", false);

        // Mêmes constructeurs que Main.create.
        OrthographicCamera camera = lire(jeu, "camera");
        SpriteBatch batch = lire(jeu, "batch");
        Quest quete = new Quest(camera, batch);
        for (Iterator<Map.Entry<String, JsonNode>> i = etat.path("quetes").fields(); i.hasNext(); ) {
            Map.Entry<String, JsonNode> q = i.next();
            Method statut = Quest.class.getDeclaredMethod("saveQuestStatus", int.class, int.class);
            statut.setAccessible(true);
            statut.invoke(quete, Integer.parseInt(q.getKey()), q.getValue().asInt());
        }
        QuestPlayer journal = new QuestPlayer(camera, batch, quete.getQuestList());
        ecrire(jeu, "quest", quete);
        ecrire(jeu, "questPlayer", journal);
        ecrire(jeu, "dialogue", new DialogueManager(camera, batch, journal));
        ecrire(jeu, "inventaire", new Inventory(camera, batch));
        ecrire(jeu, "shop", new Shop(camera, batch));
        ecrire(jeu, "vente", new Vente(camera, batch));
        ecrire(jeu, "pauseScreen", new PauseScreen());
        for (String champ : CADRES) {
            espionner(lire(jeu, champ));
        }

        PlayerCharacter joueur = lire(jeu, "player");
        JsonNode place = etat.path("joueur");
        ((PositionComponent) joueur.getComponent(PositionComponent.class))
            .setPosition((float) place.path(0).asDouble(8300), (float) place.path(1).asDouble(2530));
        ((HealthComponent) joueur.getComponent(HealthComponent.class)).setCurrentHealthPoints(100);
        ecrire(lire(jeu, "zoneUI"), "currentZoneName", null);
        camera.position.set(joueur.getX(), joueur.getY(), 0);
        camera.update();
    }

    private MainMenuScreen ouvrirMenu(int w, int h) throws Exception {
        MainMenuScreen.setPlayerName("");
        MainMenuScreen menu = new MainMenuScreen();
        ecrire(menu, "batch", new Releve.Lot(releve));
        jeu.setScreen(new Screen() {
            @Override
            public void show() {
            }

            @Override
            public void render(float delta) {
                releve.vider(); // Le menu commence par effacer l'écran : ce que Main a dessiné ne se voit pas.
                menu.render(delta);
            }

            @Override
            public void resize(int largeur, int hauteur) {
            }

            @Override
            public void dispose() {
            }
        });
        image(w, h, false); // La première image crée le Stage, avec son propre SpriteBatch.
        ecrire(lire(menu, "stage"), Stage.class, "batch", new Releve.Lot(releve));
        return menu;
    }

    /** Clique dans le champ de nom, puis tape le texte. */
    private void saisir(MainMenuScreen menu, String texte) throws Exception {
        Stage stage = lire(menu, "stage");
        TextField champ = lire(menu, "playerNameField");
        stage.touchDown((int) (champ.getX() + champ.getWidth() / 2), (int) (HAUTEUR - champ.getY() - champ.getHeight() / 2), 0, 0);
        if (!champ.hasKeyboardFocus()) {
            throw new IllegalStateException("le clic n'a pas atteint le champ de nom");
        }
        for (char c : texte.toCharArray()) {
            stage.keyTyped(c);
        }
        if (!champ.getText().equals(texte)) {
            throw new IllegalStateException("champ de nom : « " + champ.getText() + " » au lieu de « " + texte + " »");
        }
    }

    private Input clavier() {
        return (Input) Proxy.newProxyInstance(Input.class.getClassLoader(), new Class<?>[] {Input.class}, (p, m, a) -> {
            if (m.getName().equals("isKeyJustPressed")) {
                return touches.contains((Integer) a[0]);
            }
            Class<?> r = m.getReturnType();
            return r == boolean.class ? (Object) false : r == int.class ? (Object) 0 : r == float.class ? (Object) 0f
                : r == long.class ? (Object) 0L : null;
        });
    }

    private static final String[] CADRES = {"quest", "questPlayer", "dialogue", "inventaire", "shop", "vente", "pauseScreen"};

    /** Remplace les SpriteBatch et ShapeRenderer de l'objet par des versions qui notent ce qu'elles dessinent. */
    private void espionner(Object objet) throws Exception {
        for (Field f : objet.getClass().getDeclaredFields()) {
            f.setAccessible(true);
            Object valeur = f.get(objet);
            if (f.getType() == SpriteBatch.class && valeur != null && !(valeur instanceof Releve.Lot)) {
                Releve.Lot lot = new Releve.Lot(releve);
                lot.setProjectionMatrix(((SpriteBatch) valeur).getProjectionMatrix());
                f.set(objet, lot);
                ((SpriteBatch) valeur).dispose();
            } else if (f.getType() == ShapeRenderer.class && valeur != null && !(valeur instanceof Releve.Formes)) {
                Releve.Formes formes = new Releve.Formes(releve);
                formes.setProjectionMatrix(((ShapeRenderer) valeur).getProjectionMatrix());
                f.set(objet, formes);
                ((ShapeRenderer) valeur).dispose();
            }
        }
    }

    /** Polices en service. À relire après chaque image : la pause en crée deux par image (BUG-29). */
    private List<BitmapFont> polices(MainMenuScreen menu) throws Exception {
        List<Object> objets = new ArrayList<>(Arrays.<Object>asList(jeu, lire(jeu, "zoneUI")));
        for (String champ : CADRES) {
            objets.add(lire(jeu, champ));
        }
        if (menu != null) {
            objets.add(menu);
        }
        List<BitmapFont> polices = new ArrayList<>();
        for (Object objet : objets) {
            for (Field f : objet.getClass().getDeclaredFields()) {
                f.setAccessible(true);
                if (f.getType() == BitmapFont.class && f.get(objet) != null) {
                    polices.add((BitmapFont) f.get(objet));
                }
            }
        }
        return polices;
    }

    /** Remplace chaque tuile animée par sa première image : le rendu ne dépend plus de l'horloge. */
    private static void figerAnimations(MapManager carte) {
        for (MapLayer calque : carte.getTiledMap().getLayers()) {
            if (calque instanceof TiledMapTileLayer) {
                TiledMapTileLayer tuiles = (TiledMapTileLayer) calque;
                for (int i = 0; i < tuiles.getWidth() * tuiles.getHeight(); i++) {
                    TiledMapTileLayer.Cell cellule = tuiles.getCell(i % tuiles.getWidth(), i / tuiles.getWidth());
                    if (cellule != null && cellule.getTile() instanceof AnimatedTiledMapTile) {
                        cellule.setTile(((AnimatedTiledMapTile) cellule.getTile()).getFrameTiles()[0]);
                    }
                }
            }
        }
    }

    @SuppressWarnings("unchecked")
    private static <T> T lire(Object objet, String champ) throws Exception {
        Field f = objet.getClass().getDeclaredField(champ);
        f.setAccessible(true);
        return (T) f.get(objet);
    }

    /** Champ d'instance, ou champ statique si `objet` est une classe. */
    private static void ecrire(Object objet, String champ, Object valeur) throws Exception {
        ecrire(objet, objet instanceof Class ? (Class<?>) objet : objet.getClass(), champ, valeur);
    }

    private static void ecrire(Object objet, Class<?> classe, String champ, Object valeur) throws Exception {
        Field f = classe.getDeclaredField(champ);
        f.setAccessible(true);
        f.set(objet, valeur);
    }

    public static void main(String[] args) {
        Lwjgl3ApplicationConfiguration config = new Lwjgl3ApplicationConfiguration();
        config.setInitialVisible(false);
        config.setDecorated(false);
        config.setWindowedMode(LARGEUR, HAUTEUR);
        config.disableAudio(true);
        new Lwjgl3Application(new EcransJava(args), config);
    }
}
