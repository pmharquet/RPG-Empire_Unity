import com.badlogic.gdx.math.Rectangle;
import com.badlogic.gdx.math.Vector2;
import com.empire.rpg.Main;
import com.empire.rpg.component.CollisionComponent;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.entity.mob.Goblin;
import com.empire.rpg.entity.mob.Mob;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.entity.player.states.AttackingState;
import com.empire.rpg.map.CollisionManager;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;

/** Déplacement et combat du joueur, face à des cibles immobiles. */
final class RejeuJoueur {
    private final Banc banc;
    private final Journal journal;
    private final CollisionManager carte;

    RejeuJoueur(Banc banc, Journal journal) {
        this.banc = banc;
        this.journal = journal;
        carte = Banc.lire(banc.jeu, Main.class, "collisionManager");
    }

    void jouer() {
        ScenariosJoueur.creer(carte).forEach(this::jouer);
    }

    private void jouer(Scenario essai) {
        journal.ligne("S", essai.nom, essai.x, essai.y, essai.face, essai.images);
        essai.noterEntrees(journal);
        PlayerCharacter joueur = banc.nouveauJoueur(essai.x, essai.y, essai.face, 100);
        Mob.allMobs.clear();
        List<HealthComponent> cibles = new ArrayList<>();
        int[] pv = new int[essai.cibles.size()];
        for (float[] c : essai.cibles) {
            pv[cibles.size()] = (int) c[4];
            journal.ligne("T", cibles.size(), c[0], c[1], c[2], c[3], (int) c[4]);
            cibles.add(creerCible(c));
        }

        Journal.Trajet trajet = journal.new Trajet("P", essai.x, essai.y);
        for (int image = 0; image < essai.images; image++) {
            essai.presser(banc, image);
            banc.image();
            trajet.noter(image, joueur.getX(), joueur.getY(), etat(joueur));
            for (int i = 0; i < pv.length; i++) {
                int reste = cibles.get(i).getCurrentHealthPoints();
                if (reste != pv[i]) {
                    journal.ligne("H", image, i, pv[i] - reste, reste);
                    pv[i] = reste;
                }
            }
        }
    }

    /** Gobelin immobile : sa position est hors de l'écran, donc Mob.update ne fait rien, mais son emprise est ici. */
    private HealthComponent creerCible(float[] c) {
        Mob mob = new Goblin(new Vector2(-10000, -10000), carte);
        ((CollisionComponent) mob.getComponent(CollisionComponent.class)).setBoundingBox(new Rectangle(c[0], c[1], c[2], c[3]));
        HealthComponent sante = (HealthComponent) mob.getComponent(HealthComponent.class);
        sante.setMaxHealthPoints((int) c[4]);
        sante.setCurrentHealthPoints((int) c[4]);
        return sante;
    }

    /** État (R repos, M marche, C course, A attaque), orientation, set, attaque. */
    static String etat(PlayerCharacter joueur) {
        boolean attaque = joueur.getCurrentState() instanceof AttackingState;
        String nom = attaque ? "A" : Map.of("StandingState", "R", "WalkingState", "M", "RunningState", "C")
            .get(joueur.getCurrentState().getClass().getSimpleName());
        String face = Map.of("UP", "H", "DOWN", "B", "LEFT", "G", "RIGHT", "D").get(joueur.getFacingDirection());
        int set = 1 + Banc.<Integer>lire(joueur, PlayerCharacter.class, "currentToolSetIndex");
        return nom + " " + face + " " + set + " "
            + (attaque ? ((AttackingState) joueur.getCurrentState()).getAttack().getId() : "-");
    }
}
