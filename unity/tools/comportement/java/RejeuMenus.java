import com.badlogic.gdx.Gdx;
import com.badlogic.gdx.Input;
import com.badlogic.gdx.math.Vector2;
import com.empire.rpg.DialogueManager;
import com.empire.rpg.Main;
import com.empire.rpg.component.HealthComponent;
import com.empire.rpg.entity.Item;
import com.empire.rpg.entity.PNJ;
import com.empire.rpg.entity.mob.Mob;
import com.empire.rpg.entity.mob.MobFactory;
import com.empire.rpg.entity.player.Inventory.Inventory;
import com.empire.rpg.entity.player.PlayerCharacter;
import com.empire.rpg.quest.Quest;
import com.empire.rpg.quest.QuestItem;
import com.empire.rpg.screen.MainMenuScreen;
import com.empire.rpg.shop.Shop;
import com.empire.rpg.shop.Vente;

import java.util.ArrayList;
import java.util.List;
import java.util.stream.Collectors;

/** Boutique, dialogues et quêtes, commandés par les touches du jeu. */
final class RejeuMenus {
    private static final String ARGENT = "Pièce Astrale";
    private static final String[] CATEGORIES = {"Armes", "Tenue", "Consommable", "Outil", "Objet de quête", "Divers"};

    private final Banc banc;
    private final Journal journal;

    RejeuMenus(Banc banc, Journal journal) {
        this.banc = banc;
        this.journal = journal;
    }

    void jouer() {
        Mob.allMobs.clear();
        dialogues();
        quetes();
        boutique();
        rendus();
        butins();
        sauvegarde();
    }

    private void dialogues() {
        DialogueManager dialogue = Banc.lire(banc.jeu, Main.class, "dialogue");
        for (PNJ pnj : Banc.<List<PNJ>>lire(banc.jeu, Main.class, "pnjList")) {
            banc.nouveauJoueur(pnj.getPosition().x, pnj.getPosition().y - 20, "B", 100);
            banc.taper(Input.Keys.F);
            int repliques = 0;
            while (dialogue.isShowDialogueFrame()) {
                repliques++;
                banc.taper(Input.Keys.ENTER);
            }
            journal.ligne("D", pnj.getName(), repliques);
        }
    }

    private void quetes() {
        List<QuestItem> quetes = Banc.<Quest>lire(banc.jeu, Main.class, "quest").getQuestList();
        // Chez le Duc, touche O à la dernière réplique.
        DialogueManager dialogue = Banc.lire(banc.jeu, Main.class, "dialogue");
        PNJ duc = Banc.<List<PNJ>>lire(banc.jeu, Main.class, "pnjList").get(0);
        banc.nouveauJoueur(duc.getPosition().x, duc.getPosition().y - 20, "B", 100);
        journal.ligne("Q", "depart", statuts(quetes));
        banc.taper(Input.Keys.F);
        int repliques = Banc.<java.util.Map<String, List<String>>>lire(dialogue, DialogueManager.class, "dialogues")
            .get(duc.getName()).size();
        for (int i = 1; i < repliques; i++) {
            banc.taper(Input.Keys.ENTER);
        }
        banc.taper(Input.Keys.O);
        journal.ligne("Q", "duc-O", statuts(dialogue.getQuestList()));

        // Au tableau : S choisit la quête disponible suivante, Entrée l'accepte. La dernière bloquerait le jeu (BUG-15).
        banc.nouveauJoueur(52 * 48, 45 * 49, "B", 100);
        banc.taper(Input.Keys.F);
        List<QuestItem> tableau = quetes.stream().filter(q -> !q.isUnique()).collect(Collectors.toList());
        for (QuestItem quete : tableau) {
            banc.taper(Input.Keys.S);
            banc.taper(Input.Keys.ENTER);
            journal.ligne("Q", "tableau-" + quete.getId(), statuts(quetes));
        }
        banc.taper(Input.Keys.F);
        for (QuestItem q : quetes) {
            journal.ligne("R", q.getId(), q.getReward().getGold(), q.isUnique() ? "unique" : "tableau", q.getTitle());
        }
    }

    private static String statuts(List<QuestItem> quetes) {
        return quetes.stream().map(q -> q.getId() + ":" + q.getStatus()).collect(Collectors.joining(" "));
    }

    /** Chaque article : acheté avec trop peu d'argent, puis avec la somme exacte, puis revendu. */
    private void boutique() {
        banc.nouveauJoueur(1320, 1850, "B", 100);
        List<Item> articles = Banc.lire(Banc.lire(banc.jeu, Main.class, "shop"), Shop.class, "items");
        for (Item article : new ArrayList<>(articles)) {
            for (int argent : new int[] {article.getValeur() - 1, article.getValeur()}) {
                ecrireInventaire(argent);
                banc.taper(Input.Keys.F);
                choisir(CATEGORIES, article.getType(), rang(articles, article));
                banc.taper(Input.Keys.SPACE);
                quitterSelection(CATEGORIES, article.getType());
                banc.taper(Input.Keys.F);
                journal.ligne("ACHAT", argent, possede(ARGENT), possede(article.getName()), article.getName());
            }
            // Vente : l'article vient d'être acheté, il est seul de son nom.
            banc.taper(Input.Keys.F);
            banc.taper(Input.Keys.E);
            Vente.loadVenteFromJson();
            List<Item> possedes = Banc.lire(null, Vente.class, "items");
            Item objet = possedes.stream().filter(i -> i.getName().equals(article.getName())).findFirst().get();
            int avant = possede(ARGENT);
            choisir(CATEGORIES, objet.getType(), rang(possedes, objet));
            banc.taper(Input.Keys.SPACE);
            quitterSelection(CATEGORIES, objet.getType());
            banc.taper(Input.Keys.F);
            Inventory.loadInventoryFromJson();
            journal.ligne("VENTE", possede(ARGENT) - avant, possede(article.getName()), article.getName());
        }
    }

    /** Quête acceptée, objets de sa description dans l'inventaire : tout ce qui pourrait la rendre est essayé. */
    private void rendus() {
        String[] objets = {"Peau de Gobelin", "Herbe de soin", "Peau de Lapin", "Peau de Lapin Horned",
            "Oreille de gobelin", "Peau d'Orc", "Peau de Lapin", "Pioche"};
        int[] quantites = {10, 5, 5, 5, 5, 5, 10, 5};
        List<QuestItem> quetes = Banc.<Quest>lire(banc.jeu, Main.class, "quest").getQuestList();
        DialogueManager dialogue = Banc.lire(banc.jeu, Main.class, "dialogue");
        for (QuestItem quete : quetes) {
            String objet = objets[quete.getId() - 1];
            ecrireInventaire(1000, objet, quantites[quete.getId() - 1]);
            for (PNJ pnj : Banc.<List<PNJ>>lire(banc.jeu, Main.class, "pnjList")) {
                banc.nouveauJoueur(pnj.getPosition().x, pnj.getPosition().y - 20, "B", 100);
                banc.taper(Input.Keys.F);
                while (dialogue.isShowDialogueFrame()) {
                    banc.taper(Input.Keys.ENTER);
                }
                banc.taper(Input.Keys.F);
                banc.taper(Input.Keys.O);
            }
            // Au tableau, sans W ni S : toutes les quêtes étant acceptées, ils bloqueraient le jeu (BUG-15).
            banc.nouveauJoueur(52 * 48, 45 * 49, "B", 100);
            banc.taper(Input.Keys.F);
            banc.taper(Input.Keys.ENTER);
            banc.taper(Input.Keys.F);
            // Dans le journal, sur la quête.
            banc.taper(Input.Keys.G);
            for (int i = 0; i < quete.getId(); i++) {
                banc.taper(Input.Keys.S);
            }
            banc.taper(Input.Keys.D);
            banc.taper(Input.Keys.ENTER);
            banc.taper(Input.Keys.D);
            banc.taper(Input.Keys.G);
            Inventory.loadInventoryFromJson();
            journal.ligne("RENDU", quete.getId(), quete.getStatus(), possede(ARGENT) - 1000, possede(objet), objet);
        }
    }

    /** Chaque espèce, tuée d'un coup d'épée. */
    private void butins() {
        for (String espece : new String[] {"goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned"}) {
            ecrireInventaire(0);
            PlayerCharacter joueur = banc.nouveauJoueur(ScenariosJoueur.PLAINE_X, ScenariosJoueur.PLAINE_Y, "D", 100);
            Mob.allMobs.clear();
            MobFactory.createMob(espece, new Vector2(joueur.getX() + 10, joueur.getY() - 30),
                Banc.lire(banc.jeu, Main.class, "collisionManager"));
            Mob mob = Mob.allMobs.get(0);
            HealthComponent sante = (HealthComponent) mob.getComponent(HealthComponent.class);
            sante.setCurrentHealthPoints(1);
            mob.getCollisionBounds().setPosition(joueur.getX() + 25, joueur.getY() - 20);
            banc.appuyer("C");
            for (int i = 0; i < 60; i++) {
                banc.image();
            }
            Inventory.loadInventoryFromJson();
            int gagnes = Banc.<List<Item>>lire(null, Inventory.class, "items").stream().mapToInt(Item::getQuantity).sum();
            journal.ligne("BUTIN", espece, sante.getCurrentHealthPoints() <= 0 ? "mort" : "vivant",
                Mob.allMobs.contains(mob) ? "present" : "retire", gagnes);
        }
    }

    /** Sauvegarde par le menu pause, partie modifiée, chargement, puis mort. */
    private void sauvegarde() {
        MainMenuScreen.setPlayerName("Essai");
        PlayerCharacter joueur = banc.nouveauJoueur(ScenariosJoueur.PLAINE_X, ScenariosJoueur.PLAINE_Y, "D", 100);
        ((HealthComponent) joueur.getComponent(HealthComponent.class)).setCurrentHealthPoints(37);
        Mob.allMobs.clear();
        ecrireInventaire(123);
        banc.appuyer("3");
        banc.image();
        etatPartie("avant");
        banc.taper(Input.Keys.ESCAPE);
        banc.taper(Input.Keys.DOWN);
        banc.taper(Input.Keys.ENTER);
        banc.taper(Input.Keys.ESCAPE);
        etatPartie("sauvee");
        banc.nouveauJoueur(5280, 5088, "H", 80);
        ecrireInventaire(456);
        banc.appuyer("2");
        banc.image();
        etatPartie("modifiee");
        banc.jeu.loadSavedGame(); // ce que fait « Charger la dernière partie »
        etatPartie("chargee");
        Banc.<PlayerCharacter>lire(banc.jeu, Main.class, "player").takeDamage(1000);
        banc.image();
        etatPartie("mort");
    }

    private void etatPartie(String moment) {
        PlayerCharacter joueur = Banc.lire(banc.jeu, Main.class, "player");
        HealthComponent sante = (HealthComponent) joueur.getComponent(HealthComponent.class);
        journal.ligne("PARTIE", moment, joueur.getX(), joueur.getY(), sante.getCurrentHealthPoints(),
            sante.getMaxHealthPoints(), RejeuJoueur.etat(joueur), possede(ARGENT), Mob.allMobs.size(),
            statuts(Banc.<Quest>lire(banc.jeu, Main.class, "quest").getQuestList()), joueur.getName().isEmpty() ? "-" : joueur.getName());
    }

    private static int rang(List<Item> objets, Item cherche) {
        return objets.stream().filter(i -> i.getType().equalsIgnoreCase(cherche.getType())).collect(Collectors.toList())
            .indexOf(cherche);
    }

    /** Descend jusqu'à la catégorie, y entre, descend jusqu'à l'objet. */
    private void choisir(String[] categories, String type, int rang) {
        for (String categorie : categories) {
            if (categorie.equalsIgnoreCase(type)) {
                break;
            }
            banc.taper(Input.Keys.S);
        }
        banc.taper(Input.Keys.D);
        for (int i = 0; i < rang; i++) {
            banc.taper(Input.Keys.S);
        }
    }

    private void quitterSelection(String[] categories, String type) {
        banc.taper(Input.Keys.A);
        for (String categorie : categories) {
            if (categorie.equalsIgnoreCase(type)) {
                break;
            }
            banc.taper(Input.Keys.W);
        }
    }

    private static void ecrireInventaire(int argent) {
        ecrireInventaire(argent, null, 0);
    }

    private static void ecrireInventaire(int argent, String objet, int quantite) {
        Gdx.files.local("BDD/inventory.json").writeString("{\"inventory\":[" + ligneInventaire(ARGENT, argent)
            + (objet == null ? "" : "," + ligneInventaire(objet, quantite)) + "]}", false, "UTF-8");
        Inventory.loadInventoryFromJson();
    }

    private static String ligneInventaire(String nom, int quantite) {
        return "{name:\"" + nom + "\",quantity:" + quantite
            + ",type:Divers,description:\"\",valeur:0,states:false,style:\"null\"}";
    }

    private static int possede(String nom) {
        return Banc.<List<Item>>lire(null, Inventory.class, "items").stream().filter(i -> i.getName().equals(nom))
            .mapToInt(Item::getQuantity).sum();
    }
}
