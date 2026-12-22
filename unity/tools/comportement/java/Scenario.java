import java.util.ArrayList;
import java.util.List;
import java.util.TreeMap;

/** Entrées fixes d'un essai. Positions en pixels du jeu d'origine : centre du sprite du joueur, coin bas gauche des cibles. */
final class Scenario {
    static final int PV_INFINIS = 100000;

    final String nom;
    final float x;
    final float y;
    /** Orientation de départ : H, B, G ou D. */
    String face = "B";
    int images;
    /** Image → touches tenues à partir d'elle : H, B, G, D, + pour courir. */
    final TreeMap<Integer, String> tenues = new TreeMap<>();
    /** Image → appuis de cette image : C clic gauche, P clic droit (parade), 1, 2, 3. */
    final TreeMap<Integer, String> appuis = new TreeMap<>();
    /** x, y, largeur, hauteur, points de vie. */
    final List<float[]> cibles = new ArrayList<>();

    Scenario(String nom, float x, float y) {
        this.nom = nom;
        this.x = x;
        this.y = y;
    }

    Scenario orienter(String direction) {
        face = direction;
        return this;
    }

    /** Tient ces touches pendant n images. */
    Scenario tenir(String touches, int n) {
        tenues.put(images, touches);
        images += n;
        return this;
    }

    /** Appuie à la prochaine image, sans faire avancer le temps. */
    Scenario appuyer(String appui) {
        return appuyer(appui, images);
    }

    Scenario appuyer(String appui, int image) {
        appuis.merge(image, appui, String::concat);
        return this;
    }

    Scenario cible(float gauche, float bas, float largeur, float hauteur, int pv) {
        cibles.add(new float[] {gauche, bas, largeur, hauteur, pv});
        return this;
    }

    void noterEntrees(Journal journal) {
        tenues.forEach((image, touches) -> journal.ligne("E", image, touches.isEmpty() ? "-" : touches));
        appuis.forEach((image, appui) -> journal.ligne("A", image, appui));
    }

    void presser(Banc banc, int image) {
        if (tenues.containsKey(image)) {
            banc.tenir(tenues.get(image));
        }
        banc.appuyer(appuis.getOrDefault(image, ""));
    }
}
