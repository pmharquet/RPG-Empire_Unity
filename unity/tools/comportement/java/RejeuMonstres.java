import com.badlogic.gdx.math.Rectangle;
import com.badlogic.gdx.math.Vector2;
import com.empire.rpg.Main;
import com.empire.rpg.component.pathfinding.RandomPathfindingStrategy;
import com.empire.rpg.entity.mob.Mob;
import com.empire.rpg.entity.mob.MobFactory;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.map.CollisionManager;

import java.util.Random;

/** Un monstre et le joueur : repérage, poursuite, attaque, laisse, errance. */
final class RejeuMonstres {
    private static final String[] ESPECES = {"goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned"};
    /** Assez de points de vie pour ne jamais mourir : la mort recharge toute la partie. */
    private static final int PV = 1000000;
    private static final float X = ScenariosJoueur.PLAINE_X;
    private static final float Y = ScenariosJoueur.PLAINE_Y;

    private final Banc banc;
    private final Journal journal;
    private final CollisionManager carte;
    private final Random hasard = new Random(20261222);

    RejeuMonstres(Banc banc, Journal journal) {
        this.banc = banc;
        this.journal = journal;
        carte = Banc.lire(banc.jeu, Main.class, "collisionManager");
    }

    void jouer() {
        for (String espece : ESPECES) {
            // Repérage : avant 2 s, un monstre qui n'a rien vu ne bouge pas. L'écran montre 427 px de côté, 240 en hauteur.
            for (int d : new int[] {250, 290, 299, 301, 310}) {
                essai("reperage-" + d + "-G", espece, -d, 0, 110, "");
                essai("reperage-" + d + "-D", espece, d, 0, 110, "");
            }
            for (int d : new int[] {200, 239, 241, 260}) {
                essai("reperage-" + d + "-H", espece, 0, d, 110, "");
                essai("reperage-" + d + "-B", espece, 0, -d, 110, "");
            }
            for (int d : new int[] {180, 211, 213}) {
                essai("reperage-diagonale-" + d, espece, d, d, 110, "");
            }
            // Poursuite puis combat contre un joueur immobile, de huit côtés.
            int[][] cotes = {{-200, 0}, {200, 0}, {0, 200}, {0, -200}, {-150, 150}, {150, 150}, {-150, -150}, {150, -150}};
            for (int i = 0; i < cotes.length; i++) {
                essai("poursuite-" + i, espece, cotes[i][0], cotes[i][1], 600, "");
            }
            // Déjà à portée : dégâts et recharge de chaque espèce. Puis la même chose avec des clics droits continus : la
            // parade ne protège pas (BUG-06).
            essai("contact", espece, 10, -30, 400, "");
            Scenario parade = new Scenario("", X, Y).orienter("D").tenir("", 400);
            for (int i = 0; i < 400; i += 5) {
                parade.appuyer("P", i);
            }
            jouer("contact-parade", espece, X + 10, Y - 30, parade);
            // Joueur en fuite : la laisse de 500 px, puis le retour.
            jouer("laisse-marche", espece, 2064, 4896, new Scenario("", 2214, 4920).tenir("D", 420).tenir("", 480));
            jouer("laisse-course", espece, 2064, 4896, new Scenario("", 2214, 4920).tenir("D+", 210).tenir("", 480));
            for (int i = 0; i < 3; i++) {
                essai("errance-" + i, espece, -380, 0, 1200, "");
            }
            for (int i = 0; i < 12; i++) {
                parmiLesMurs(i, espece);
            }
        }
        for (String espece : new String[] {"goblin", "ogre", "orc", "lucas"}) {
            approches(espece);
        }
    }

    /**
     * Le joueur immobile est posé n'importe où dans sa tuile, le monstre part à 150 px dans n'importe quelle
     * direction. Presque aucun ne frappe : il ne fait jamais la dernière tuile (BUG-38) et mesure mal sa portée (BUG-04).
     */
    private void approches(String espece) {
        for (int i = 0; i < 30; i++) {
            float x = X - 20 + hasard.nextInt(48), y = Y + hasard.nextInt(48);
            double angle = hasard.nextDouble() * 2 * Math.PI;
            jouer("approche-" + i, espece, (float) Math.rint(x + 150 * Math.cos(angle)),
                (float) Math.rint(y + 150 * Math.sin(angle)), new Scenario("", x, y).tenir("", 200));
        }
    }

    private void essai(String nom, String espece, float dx, float dy, int images, String touches) {
        jouer(nom, espece, X + dx, Y + dy, new Scenario("", X, Y).tenir(touches, images));
    }

    /** Départ libre près d'un obstacle, joueur à moins de 280 px. */
    private void parmiLesMurs(int numero, String espece) {
        while (true) {
            float x = 480 + hasard.nextInt(8640), y = 480 + hasard.nextInt(8640);
            double angle = hasard.nextDouble() * 2 * Math.PI, d = 100 + hasard.nextInt(130);
            float jx = (float) Math.rint(x + d * Math.cos(angle)), jy = (float) Math.rint(y + d * Math.sin(angle));
            float tuileX = 48 * (int) (x / 48), tuileY = 48 * (int) (y / 48);
            if (libre(tuileX, tuileY, 48, 48) && libre(jx - 15, jy - 24, 30, 20)
                && !libre(Math.min(x, jx), Math.min(y, jy), Math.abs(x - jx) + 1, Math.abs(y - jy) + 1)) {
                jouer("murs-" + numero, espece, x, y, new Scenario("", jx, jy).tenir("", 400));
                return;
            }
        }
    }

    private boolean libre(float x, float y, float largeur, float hauteur) {
        return !carte.isColliding(new Rectangle(x, y, largeur, hauteur));
    }

    private void jouer(String nom, String espece, float x, float y, Scenario essai) {
        journal.ligne("S", espece + "-" + nom, essai.x, essai.y, essai.face, essai.images);
        essai.noterEntrees(journal);
        journal.ligne("N", espece, x, y);
        PlayerCharacter joueur = banc.nouveauJoueur(essai.x, essai.y, essai.face, PV);
        Mob.allMobs.clear();
        MobFactory.createMob(espece, new Vector2(x, y), carte);
        Mob mob = Mob.allMobs.get(0);
        // Les tirages de l'errance sont les seuls hasards du monstre : graine fixe.
        for (String strategie : new String[] {"passiveStrategy", "aggressiveStrategy"}) {
            Object s = Banc.lire(mob, Mob.class, strategie);
            if (s instanceof RandomPathfindingStrategy) {
                Banc.<Random>lire(s, RandomPathfindingStrategy.class, "random").setSeed(nom.hashCode());
            }
        }

        Journal.Trajet trajetJoueur = journal.new Trajet("P", essai.x, essai.y);
        Journal.Trajet trajet = journal.new Trajet("M", x, y);
        int pv = PV;
        for (int image = 0; image < essai.images; image++) {
            essai.presser(banc, image);
            banc.image();
            trajetJoueur.noter(image, joueur.getX(), joueur.getY(), RejeuJoueur.etat(joueur));
            Rectangle boite = mob.getCollisionBounds();
            // Emprise relative à la position, puis attaque en cours.
            trajet.noter(image, mob.getPosition().x, mob.getPosition().y,
                Math.round(boite.x - mob.getPosition().x) + " " + Math.round(boite.y - mob.getPosition().y) + " "
                    + (Banc.<Boolean>lire(mob, Mob.class, "isAttacking") ? "A" : "-"));
            if (joueur.getHealth() != pv) {
                journal.ligne("J", image, pv - joueur.getHealth());
                pv = joueur.getHealth();
            }
        }
    }
}
