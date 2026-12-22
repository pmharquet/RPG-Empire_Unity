import com.badlogic.gdx.Application;
import com.badlogic.gdx.Audio;
import com.badlogic.gdx.Files;
import com.badlogic.gdx.Gdx;
import com.badlogic.gdx.Graphics;
import com.badlogic.gdx.Input;
import com.badlogic.gdx.InputProcessor;
import com.badlogic.gdx.audio.Music;
import com.badlogic.gdx.audio.Sound;
import com.badlogic.gdx.files.FileHandle;
import com.badlogic.gdx.graphics.GL20;
import com.badlogic.gdx.graphics.OrthographicCamera;
import com.badlogic.gdx.utils.GdxNativesLoader;
import com.empire.rpg.Main;
import com.empire.rpg.component.Component;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.component.PositionComponent;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.entity.player.animations.AnimationState;

import java.io.File;
import java.lang.reflect.Field;
import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Proxy;
import java.nio.IntBuffer;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Map;
import java.util.Set;
import java.util.UUID;

/**
 * Fait tourner le vrai com.empire.rpg.Main sans fenêtre : horloge, clavier et souris sont pilotés, OpenGL et le son
 * ne font rien. Aucune règle du jeu n'est réécrite ici, chaque pas est un appel à Main.render().
 * Le jeu écrit ses JSON dans le dossier courant, une copie jetable ; assets/ n'est que lu.
 */
final class Banc {
    static final float PAS = 1f / 60f;

    final Main jeu;
    int images;
    /** Qui reçoit les clics et les lettres : la scène du menu principal, une fois le nom demandé. */
    InputProcessor clavier;
    /** Le jeu a demandé à se fermer. */
    boolean ferme;
    private final Set<Integer> touches = new HashSet<>();
    private final Set<Integer> appuisTouches = new HashSet<>();
    private final Set<Integer> appuisBoutons = new HashSet<>();
    private final File assets;

    Banc(File assets) {
        this.assets = assets;
        GdxNativesLoader.load();
        Gdx.files = simuler(Files.class, (nom, args) -> args != null && args.length > 0 && args[0] instanceof String
            ? fichier(nom, (String) args[0]) : null);
        Gdx.gl = Gdx.gl20 = simuler(GL20.class, Banc::openGl);
        Gdx.graphics = simuler(Graphics.class, (nom, args) -> {
            switch (nom) {
                case "getDeltaTime": return PAS;
                case "getWidth": case "getBackBufferWidth": return 1280;
                case "getHeight": case "getBackBufferHeight": return 720;
                default: return null;
            }
        });
        Gdx.input = simuler(Input.class, (nom, args) -> {
            switch (nom) {
                case "isKeyPressed": return touches.contains(args[0]);
                case "isKeyJustPressed": return appuisTouches.contains(args[0]);
                case "isButtonJustPressed": return appuisBoutons.contains(args[0]);
                case "setInputProcessor": clavier = (InputProcessor) args[0]; return null;
                default: return null;
            }
        });
        Gdx.audio = simuler(Audio.class, (nom, args) -> nom.equals("newSound") ? simuler(Sound.class, (n, a) -> null)
            : nom.equals("newMusic") ? simuler(Music.class, (n, a) -> null) : null);
        Gdx.app = simuler(Application.class, (nom, args) -> {
            ferme |= nom.equals("exit");
            return nom.equals("getType") ? Application.ApplicationType.Desktop : null;
        });

        jeu = new Main();
        jeu.create();
        jeu.resize(1280, 720);
        jeu.setScreen(null); // Ni intro ni menu : ils liraient les mêmes touches (BUG-01). RejeuGestes ouvre le menu.
    }

    /** Une image du jeu. Les touches tenues le restent, les appuis ne valent que pour elle. */
    void image() {
        jeu.render();
        images++;
        appuisTouches.clear();
        appuisBoutons.clear();
    }

    /** Le joueur de Main.initializeGame, posé où l'on veut ; la caméra du jeu est déjà sur lui. */
    PlayerCharacter nouveauJoueur(float x, float y, String face, int pv) {
        Map<Class<? extends Component>, Component> composants = new HashMap<>();
        composants.put(HealthComponent.class, new HealthComponent(pv, pv));
        composants.put(PositionComponent.class, new PositionComponent(x, y));
        PlayerCharacter joueur = new PlayerCharacter(2.0f, UUID.randomUUID(), "", composants);
        String sens = Map.of("H", "UP", "B", "DOWN", "G", "LEFT", "D", "RIGHT").get(face);
        ecrire(joueur, PlayerCharacter.class, "lastFacingDirection", AnimationState.valueOf("STANDING_" + sens));
        ecrire(jeu, Main.class, "player", joueur);
        OrthographicCamera camera = lire(jeu, Main.class, "camera");
        camera.position.set(x, y, 0);
        camera.update();
        return joueur;
    }

    /** Touches tenues : H, B, G, D, + pour courir. */
    void tenir(String nouvelles) {
        touches.clear();
        for (char t : nouvelles.toCharArray()) {
            touches.add(t == 'H' ? Input.Keys.W : t == 'B' ? Input.Keys.S : t == 'G' ? Input.Keys.A
                : t == 'D' ? Input.Keys.D : Input.Keys.SHIFT_LEFT);
        }
    }

    /** Appuis de la prochaine image : C clic gauche, P clic droit, 1, 2, 3. */
    void appuyer(String appuis) {
        for (char a : appuis.toCharArray()) {
            if (a == 'C' || a == 'P') {
                appuisBoutons.add(a == 'C' ? Input.Buttons.LEFT : Input.Buttons.RIGHT);
            } else {
                appuisTouches.add(Input.Keys.NUM_1 + a - '1');
            }
        }
    }

    /** Une image pendant laquelle cette touche vient d'être enfoncée. */
    void taper(int touche) {
        appuisTouches.add(touche);
        image();
    }

    @SuppressWarnings("unchecked")
    static <T> T lire(Object objet, Class<?> classe, String champ) {
        try {
            Field f = classe.getDeclaredField(champ);
            f.setAccessible(true);
            return (T) f.get(objet);
        } catch (ReflectiveOperationException e) {
            throw new IllegalStateException(e);
        }
    }

    static void ecrire(Object objet, Class<?> classe, String champ, Object valeur) {
        try {
            Field f = classe.getDeclaredField(champ);
            f.setAccessible(true);
            f.set(objet, valeur);
        } catch (ReflectiveOperationException e) {
            throw new IllegalStateException(e);
        }
    }

    private FileHandle fichier(String origine, String chemin) {
        if (origine.equals("classpath")) {
            return new FileHandle(chemin, Files.FileType.Classpath) { };
        }
        File local = new File(chemin);
        boolean copie = origine.equals("local") || local.isAbsolute() || local.exists();
        File cible = copie ? local : new File(assets, chemin);
        if (origine.equals("internal") && !cible.exists()) { // uiskin.json vient d'un jar, comme dans le vrai jeu
            return fichier("classpath", chemin);
        }
        // Chaque joueur recharge 98 planches et chaque monstre 3 : leurs octets restent en mémoire.
        return chemin.startsWith("Player/") || chemin.startsWith("mobs/") ? new Planche(cible) : new FileHandle(cible);
    }

    private static final class Planche extends FileHandle {
        private static final Map<File, byte[]> OCTETS = new HashMap<>();

        Planche(File fichier) {
            super(fichier);
        }

        @Override
        public byte[] readBytes() {
            return OCTETS.computeIfAbsent(file, f -> super.readBytes());
        }
    }

    private static Object openGl(String nom, Object[] args) {
        if (nom.equals("glCreateShader") || nom.equals("glCreateProgram")) {
            return 1;
        }
        // Compilation et édition de liens réussies ; aucun attribut ni uniforme à énumérer.
        if (nom.equals("glGetShaderiv") || nom.equals("glGetProgramiv")) {
            int question = (Integer) args[1];
            ((IntBuffer) args[2]).put(0, question == GL20.GL_COMPILE_STATUS || question == GL20.GL_LINK_STATUS ? 1 : 0);
        }
        return null;
    }

    private interface Reponse {
        Object a(String nom, Object[] args);
    }

    /** Objet dont chaque méthode donne la réponse fournie, ou la valeur neutre de son type. */
    private static <T> T simuler(Class<T> type, Reponse reponse) {
        InvocationHandler relais = (objet, methode, args) -> {
            switch (methode.getName()) {
                case "hashCode": return System.identityHashCode(objet);
                case "equals": return objet == args[0];
                case "toString": return type.getSimpleName();
                default:
            }
            Object valeur = reponse.a(methode.getName(), args);
            Class<?> retour = methode.getReturnType();
            if (valeur != null || !retour.isPrimitive() || retour == void.class) {
                return valeur;
            }
            return retour == boolean.class ? (Object) false : retour == float.class ? (Object) 0f
                : retour == long.class ? (Object) 0L : retour == double.class ? (Object) 0d : (Object) 0;
        };
        return type.cast(Proxy.newProxyInstance(Banc.class.getClassLoader(), new Class<?>[] {type}, relais));
    }
}
