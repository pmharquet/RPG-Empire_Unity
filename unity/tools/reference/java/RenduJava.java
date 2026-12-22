import com.badlogic.gdx.ApplicationAdapter;
import com.badlogic.gdx.Gdx;
import com.badlogic.gdx.backends.lwjgl3.Lwjgl3Application;
import com.badlogic.gdx.backends.lwjgl3.Lwjgl3ApplicationConfiguration;
import com.badlogic.gdx.graphics.GL20;
import com.badlogic.gdx.graphics.OrthographicCamera;
import com.badlogic.gdx.graphics.Pixmap;
import com.badlogic.gdx.graphics.PixmapIO;
import com.badlogic.gdx.graphics.g2d.SpriteBatch;
import com.badlogic.gdx.graphics.glutils.FrameBuffer;
import com.badlogic.gdx.maps.MapLayer;
import com.badlogic.gdx.maps.tiled.TiledMapTileLayer;
import com.badlogic.gdx.maps.tiled.tiles.AnimatedTiledMapTile;
import com.empire.rpg.Main;
import com.empire.rpg.component.Component;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.component.PositionComponent;
import com.empire.rpg.component.pathfinding.Pathfinding;
import com.empire.rpg.entity.PNJ;
import com.empire.rpg.entity.mob.Mob;
import com.empire.rpg.entity.mob.MobFactory;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.map.CollisionManager;
import com.empire.rpg.map.MapManager;
import com.empire.rpg.ui.MobUI;
import com.empire.rpg.map.MobManager;

import java.io.File;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

/**
 * Rend des rectangles de carte avec les classes du jeu Java, hors écran, sans interface.
 * Arguments : dossier de sortie, PNJ « PNJ/image.png,nom,x,y », rectangles « X,L,W,H » en tuiles (L depuis le bas).
 * Écrit carte_X_L_W_H.png et personnages_X_L_W_H.png. À lancer depuis assets/.
 */
public class RenduJava extends ApplicationAdapter {
    private static final int TUILE = 48;
    private static final String[] PNJ_DANS_L_ORDRE = {"pnj_duc", "pnj_shop", "pnj_damien", "pnj_morgane", "pnj_fostine",
        "pnj_pierre", "pnj_marie", "pnj_jean", "pnj_luc", "pnj_paul", "pnj_claude", "pnj_gaspard"};
    private final String[] args;

    private RenduJava(String[] args) {
        this.args = args;
    }

    @Override
    public void create() {
        try {
            rendre();
        } catch (Exception e) {
            e.printStackTrace();
            Runtime.getRuntime().halt(1);
        }
        System.out.println("RENDU " + Gdx.gl.glGetString(GL20.GL_RENDERER));
        System.out.flush();
        Runtime.getRuntime().halt(0);
    }

    private void rendre() throws Exception {
        // Mêmes étapes que Main.create et initializeGame, sans l'intro (152 images plein écran) ni l'interface.
        MapManager carte = new MapManager("rpg-map.tmx", null);
        CollisionManager collisions = new CollisionManager(carte.getTiledMap());
        MobFactory.setPathfinding(new Pathfinding(collisions));
        new MobManager(collisions).loadMobsFromMap(carte.getTiledMap());
        Map<Class<? extends Component>, Component> composants = new HashMap<>();
        composants.put(HealthComponent.class, new HealthComponent(100, 100));
        composants.put(PositionComponent.class, new PositionComponent(8300f, 2530f));
        PlayerCharacter joueur = new PlayerCharacter(2.0f, UUID.randomUUID(), "", composants);
        Main jeu = new Main();
        Method creerPnj = Main.class.getDeclaredMethod("initializePNJ", String.class, float.class, float.class, String.class);
        creerPnj.setAccessible(true);
        for (String arg : args) {
            if (arg.startsWith("PNJ/")) {
                String[] p = arg.split(",");
                creerPnj.invoke(jeu, p[1], Float.parseFloat(p[2]), Float.parseFloat(p[3]), p[0]);
            }
        }
        figerAnimations(carte);
        joueur.update(0f, collisions); // Choisit la première image d'attente

        SpriteBatch batch = new SpriteBatch();
        for (int i = 1; i < args.length; i++) {
            if (args[i].startsWith("PNJ/")) {
                continue;
            }
            String[] r = args[i].split(",");
            int x = Integer.parseInt(r[0]) * TUILE, y = Integer.parseInt(r[1]) * TUILE;
            int w = Integer.parseInt(r[2]) * TUILE, h = Integer.parseInt(r[3]) * TUILE;
            OrthographicCamera camera = new OrthographicCamera(w, h);
            camera.position.set(x + w / 2f, y + h / 2f, 0);
            camera.update();
            for (boolean personnages : new boolean[] {false, true}) {
                FrameBuffer tampon = new FrameBuffer(Pixmap.Format.RGBA8888, w, h, false);
                tampon.begin();
                Gdx.gl.glClearColor(0, 0, 0, 1);
                Gdx.gl.glClear(GL20.GL_COLOR_BUFFER_BIT);
                carte.renderLowerLayers(camera);
                if (personnages) {
                    dessinerPersonnages(jeu, batch, camera, joueur);
                }
                carte.renderUpperLayers(camera);
                Pixmap image = Pixmap.createFromFrameBuffer(0, 0, w, h);
                tampon.end();
                tampon.dispose();
                String nom = (personnages ? "personnages_" : "carte_") + String.join("_", r) + ".png";
                PixmapIO.writePNG(Gdx.files.absolute(new File(args[0], nom).getPath()), image, 1, true);
                image.dispose();
            }
        }
    }

    /** Mêmes appels, dans le même ordre, que Main.render, sans mise à jour. */
    private void dessinerPersonnages(Main jeu, SpriteBatch batch, OrthographicCamera camera, PlayerCharacter joueur)
        throws Exception {
        batch.setProjectionMatrix(camera.combined);
        MobUI barres = new MobUI(); // Ses textures sont partagées : rien n'est rechargé.
        batch.begin();
        for (Mob mob : Mob.allMobs) {
            batch.draw(
                mob.getCurrentTexture(),
                mob.getPosition().x + mob.getOffsetX(),
                mob.getPosition().y + mob.getOffsetY(),
                mob.getCurrentTexture().getRegionWidth() * mob.getScale(),
                mob.getCurrentTexture().getRegionHeight() * mob.getScale()
            );
        }
        for (String champ : PNJ_DANS_L_ORDRE) {
            PNJ pnj = lire(jeu, champ);
            pnj.render(batch);
        }
        joueur.render(batch);
        for (Mob mob : Mob.allMobs) {
            barres.render(batch, mob);
        }
        batch.end();
    }

    /** Remplace chaque tuile animée par sa première image : le rendu ne dépend plus de l'horloge. */
    private static void figerAnimations(MapManager carte) {
        for (MapLayer calque : carte.getTiledMap().getLayers()) {
            if (!(calque instanceof TiledMapTileLayer)) {
                continue;
            }
            TiledMapTileLayer tuiles = (TiledMapTileLayer) calque;
            for (int x = 0; x < tuiles.getWidth(); x++) {
                for (int y = 0; y < tuiles.getHeight(); y++) {
                    TiledMapTileLayer.Cell cellule = tuiles.getCell(x, y);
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

    public static void main(String[] args) {
        Lwjgl3ApplicationConfiguration config = new Lwjgl3ApplicationConfiguration();
        config.setInitialVisible(false);
        config.setWindowedMode(854, 480);
        config.disableAudio(true);
        new Lwjgl3Application(new RenduJava(args), config);
    }
}
