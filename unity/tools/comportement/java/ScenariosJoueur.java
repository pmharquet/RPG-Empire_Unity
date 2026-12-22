import com.badlogic.gdx.math.Rectangle;
import com.empire.rpg.map.CollisionManager;

import java.util.ArrayList;
import java.util.List;
import java.util.Random;

/** Essais du joueur. Les lieux sont tirés au sort avec une graine fixe : mêmes essais à chaque lancement. */
final class ScenariosJoueur {
    private static final String[] DIRECTIONS = {"H", "B", "G", "D", "HG", "HD", "BG", "BD"};
    private static final int COTE = 9600;
    /** Milieu du plus grand carré sans obstacle de la carte. */
    static final float PLAINE_X = 8276;
    static final float PLAINE_Y = 960;

    private final CollisionManager carte;
    private final Random hasard = new Random(20261222);
    private final List<Scenario> liste = new ArrayList<>();

    private ScenariosJoueur(CollisionManager carte) {
        this.carte = carte;
    }

    static List<Scenario> creer(CollisionManager carte) {
        ScenariosJoueur s = new ScenariosJoueur(carte);
        if (carte.isColliding(new Rectangle(PLAINE_X - 330, PLAINE_Y - 330, 660, 660))) {
            throw new IllegalStateException("la plaine des essais n'est plus libre");
        }
        s.enTerrainLibre(PLAINE_X, PLAINE_Y);
        s.contreLesMurs();
        s.passagesEtroits();
        s.promenades();
        s.combat(PLAINE_X, PLAINE_Y);
        return s.liste;
    }

    private Scenario ajouter(String nom, float x, float y) {
        Scenario s = new Scenario(nom, x, y);
        liste.add(s);
        return s;
    }

    private void enTerrainLibre(float x, float y) {
        for (String direction : DIRECTIONS) {
            ajouter("libre-marche-" + direction, x, y).tenir(direction, 100).tenir("", 10);
            ajouter("libre-course-" + direction, x, y).tenir(direction + "+", 60).tenir("", 10);
        }
        Scenario s = ajouter("arrets-repetes", x, y);
        for (int i = 0; i < 10; i++) {
            s.tenir("D", 10).tenir("", 10);
        }
        s = ajouter("marche-course-alternees", x, y);
        for (int i = 0; i < 6; i++) {
            s.tenir("G", 10).tenir("G+", 10);
        }
        s = ajouter("virages", x, y);
        for (String direction : DIRECTIONS) {
            s.tenir(direction, 15);
        }
        for (String touches : new String[] {"GD", "HB", "GDH", "GDB", "HBG", "HBD", "HBGD"}) {
            ajouter("opposees-" + touches, x, y).tenir(touches, 30).tenir("", 5);
        }
    }

    /** Droit sur un mur, puis en diagonale contre lui. */
    private void contreLesMurs() {
        for (int i = 0; i < 64; i++) {
            String direction = DIRECTIONS[i % 4];
            String travers = i % 4 < 2 ? (i % 8 < 4 ? "G" : "D") : (i % 8 < 4 ? "H" : "B");
            String course = i % 16 < 8 ? "" : "+";
            float[] p;
            do {
                p = positionLibre();
            } while (distance(p[0], p[1], direction, 200) >= 200);
            ajouter("mur-" + i + "-" + direction + course, p[0], p[1])
                .tenir(direction + course, course.isEmpty() ? 90 : 50)
                .tenir(direction + travers + course, 60).tenir("", 5);
        }
    }

    /** Couloirs où l'emprise du joueur a moins de 6 px de jeu, abordés de 100 px, avec un décalage de −4 à 4 px. */
    private void passagesEtroits() {
        int trouves = 0;
        while (trouves < 40) {
            boolean vertical = trouves % 2 == 0;
            // Collé à droite ou au-dessus d'un mur, avec un autre mur à moins de 6 px de l'autre côté.
            Rectangle mur = carte.getCollisionRectangles().get(hasard.nextInt(carte.getCollisionRectangles().size));
            float[] p = vertical ? new float[] {mur.x + mur.width + 15, mur.y + 24 + hasard.nextFloat() * mur.height}
                : new float[] {mur.x + 15 + hasard.nextFloat() * mur.width, mur.y + mur.height + 24};
            if (bloque(p[0], p[1]) || distance(p[0], p[1], vertical ? "D" : "H", 6) >= 6) {
                continue;
            }
            String sens = vertical ? (trouves % 4 == 0 ? "H" : "B") : (trouves % 4 == 1 ? "D" : "G");
            float recul = 100;
            float ecart = trouves % 9 - 4;
            float x = vertical ? p[0] + ecart : p[0] + (sens.equals("D") ? -recul : recul);
            float y = vertical ? p[1] + (sens.equals("H") ? -recul : recul) : p[1] + ecart;
            if (bloque(x, y)) {
                // Couloir plus long que le recul : on part de l'intérieur.
                x = p[0];
                y = p[1];
            }
            String course = trouves % 8 < 4 ? "" : "+";
            ajouter("passage-" + trouves + "-" + sens + course, x, y).tenir(sens + course, 80).tenir("", 5);
            trouves++;
        }
    }

    /** Touches au hasard, partout sur la carte. */
    private void promenades() {
        for (int i = 0; i < 200; i++) {
            float[] p;
            do {
                p = positionLibre();
            } while (distance(p[0], p[1], DIRECTIONS[i % 4], 100) >= 100);
            Scenario s = ajouter("promenade-" + i, p[0], p[1]);
            while (s.images < 240) {
                String touches = hasard.nextInt(8) == 0 ? "" : DIRECTIONS[hasard.nextInt(DIRECTIONS.length)];
                s.tenir(touches.isEmpty() || hasard.nextInt(3) > 0 ? touches : touches + "+", 5 + hasard.nextInt(50));
            }
        }
    }

    private void combat(float x, float y) {
        String[] face = {"H", "B", "G", "D"};
        for (int set = 1; set <= 3; set++) {
            for (String direction : face) {
                // La marche d'abord, pour l'orientation ; puis un coup isolé, et la recharge entière.
                ajouter("coup-set" + set + "-" + direction, x, y).appuyer("" + set).tenir(direction, 5).tenir("", 10)
                    .appuyer("C").tenir("", 180);
            }
            ajouter("clics-continus-set" + set, x, y).appuyer("" + set).tenir("", 5);
            repeter("C", 3, 300);
            ajouter("clics-lents-set" + set, x, y).appuyer("" + set).tenir("", 5);
            repeter("C", 25, 400);
            ajouter("parades-set" + set, x, y).appuyer("" + set).tenir("", 5);
            repeter("P", 10, 200);
        }
        for (int delai : new int[] {1, 6, 12, 17, 18, 19, 20, 22, 30, 40, 47, 48, 49, 50, 55, 59, 60, 61, 70, 90}) {
            ajouter("combo-delai-" + delai, x, y).appuyer("C").tenir("", delai).appuyer("C").tenir("", 120);
        }
        for (int delai : new int[] {3, 10, 25, 36, 37, 38, 45, 65, 80}) {
            ajouter("combo-3-clics-" + delai, x, y).appuyer("C").tenir("", 3).appuyer("C").tenir("", delai).appuyer("C")
                .tenir("", 150);
        }
        ajouter("parade-pendant-coup", x, y).appuyer("C").tenir("", 8).appuyer("P").tenir("", 90);
        ajouter("coup-pendant-parade", x, y).appuyer("P").tenir("", 8).appuyer("C").tenir("", 90);
        ajouter("parade-dans-le-combo", x, y).appuyer("C").tenir("", 25).appuyer("P").tenir("", 25).appuyer("C")
            .tenir("", 90);
        ajouter("coup-et-parade-ensemble", x, y).appuyer("CP").tenir("", 90);
        ajouter("changer-pendant-coup", x, y).appuyer("C").tenir("", 8).appuyer("2").tenir("", 30).appuyer("C")
            .tenir("", 90);
        ajouter("changer-avec-file", x, y).appuyer("C").tenir("", 4).appuyer("C").tenir("", 4).appuyer("2")
            .tenir("", 30).appuyer("1").tenir("", 10).appuyer("C").tenir("", 90);
        ajouter("meme-set-pendant-coup", x, y).appuyer("C").tenir("", 8).appuyer("1").tenir("", 60);
        ajouter("recharges-entre-sets", x, y).appuyer("C").tenir("", 22).appuyer("2").tenir("", 3).appuyer("C")
            .tenir("", 22).appuyer("1").tenir("", 3).appuyer("C").tenir("", 40).appuyer("C").tenir("", 90);
        for (String course : new String[] {"", "+"}) {
            ajouter("coup-en-mouvement" + course, x, y).tenir("D" + course, 20).appuyer("C").tenir("D" + course, 60);
            ajouter("combo-en-mouvement" + course, x, y).tenir("H" + course, 20).appuyer("C").tenir("H" + course, 5)
                .appuyer("C").tenir("H" + course, 70);
        }
        ajouter("coup-en-tournant", x, y).tenir("D", 10).appuyer("C").tenir("H", 40);
        ajouter("coup-depuis-l-arret", x, y).appuyer("C").tenir("G", 40);
        zonesTouchees(x, y);
        cibleTuee(x, y);
        contreUnMonstre(x, y);
    }

    /** Beaucoup de cibles immobiles autour du joueur : les unes au hasard, les autres au bord de la zone, à 0,5 ou 1 px. */
    private void zonesTouchees(float x, float y) {
        String[] armes = {"epee", "lance", "arc", "parade"};
        float[][] zones = {{80, 40}, {150, 50}, {0, 0}, {50, 25}};
        int[][] avants = {{0, 1}, {0, -1}, {-1, 0}, {1, 0}};
        float cx = x, cy = y - 14; // centre de l'emprise du joueur, 30 × 20 px
        for (int arme = 0; arme < armes.length; arme++) {
            for (int d = 0; d < 4; d++) {
                Scenario s = ajouter("zone-" + armes[arme] + "-" + DIRECTIONS[d], x, y).orienter(DIRECTIONS[d])
                    .appuyer(arme == 3 ? "1" : "" + (arme + 1)).appuyer(arme == 3 ? "P" : "C").tenir("", 70);
                for (int i = 0; i < 60; i++) {
                    s.cible(cx + hasard.nextInt(260) - 146, cy + hasard.nextInt(260) - 154, 32, 48, Scenario.PV_INFINIS);
                }
                int ax = avants[d][0], ay = avants[d][1];
                float large = zones[arme][0] / 2, long_ = zones[arme][1];
                for (float jeu : new float[] {-1, -0.5f, 0.5f, 1}) {
                    float bout = (ax != 0 ? 15 : 10) + long_ + jeu;
                    // Devant, puis de chaque côté, à mi-longueur de la zone.
                    centrer(s, cx + ax * (bout + 16), cy + ay * (bout + 24));
                    float milieu = (ax != 0 ? 15 : 10) + long_ / 2;
                    for (int cote = -1; cote <= 1; cote += 2) {
                        centrer(s, cx + ax * milieu + ay * cote * (large + jeu + 16),
                            cy + ay * milieu + ax * cote * (large + jeu + 24));
                    }
                }
            }
        }
    }

    private static void centrer(Scenario s, float x, float y) {
        s.cible(x - 16, y - 24, 32, 48, Scenario.PV_INFINIS);
    }

    private void cibleTuee(float x, float y) {
        for (int set = 1; set <= 3; set++) {
            ajouter("tuer-set" + set, x, y).orienter("D").cible(x + 20, y - 40, 32, 48, 50)
                .appuyer("" + set).tenir("", 5);
            repeter("C", 20, 600);
        }
    }

    /** Un monstre immobile arrête le joueur : de face, puis en glissant de côté. */
    private void contreUnMonstre(float x, float y) {
        for (String course : new String[] {"", "+"}) {
            for (int ecart = 40; ecart <= 44; ecart++) {
                ajouter("monstre-de-face-" + ecart + course, x, y).cible(x + 15 + ecart, y - 38, 32, 48, Scenario.PV_INFINIS)
                    .tenir("D" + course, 40).tenir("DH" + course, 40).tenir("", 5);
            }
        }
    }

    private void repeter(String appui, int periode, int images) {
        Scenario s = liste.get(liste.size() - 1);
        for (int i = 0; i < images; i += periode) {
            s.appuyer(appui, s.images + i);
        }
        s.tenir("", images + 120);
    }

    private boolean bloque(float x, float y) {
        return carte.isColliding(new Rectangle(x - 15, y - 24, 30, 20));
    }

    private float[] positionLibre() {
        while (true) {
            float x = 48 + hasard.nextInt(COTE - 96), y = 48 + hasard.nextInt(COTE - 96);
            if (!bloque(x, y)) {
                return new float[] {x, y};
            }
        }
    }

    /** Pixels libres dans une direction, au plus max. */
    private float distance(float x, float y, String direction, int max) {
        int dx = direction.equals("G") ? -1 : direction.equals("D") ? 1 : 0;
        int dy = direction.equals("B") ? -1 : direction.equals("H") ? 1 : 0;
        for (int d = 1; d <= max; d++) {
            if (bloque(x + dx * d, y + dy * d)) {
                return d - 1;
            }
        }
        return max;
    }
}
