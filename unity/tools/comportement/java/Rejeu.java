import java.io.File;
import java.io.OutputStream;
import java.io.PrintStream;
import java.io.PrintWriter;
import java.util.Locale;

/** Arguments : dossier assets, sujet (joueur, monstres, menus, quetes, sac, zones), fichier de sortie. Format décrit dans rejouer.py. */
public final class Rejeu {
    private Rejeu() {
    }

    public static void main(String[] args) throws Exception {
        PrintStream console = new PrintStream(System.out, true, "UTF-8");
        System.setOut(new PrintStream(OutputStream.nullOutputStream())); // le jeu commente chaque coup
        long debut = System.nanoTime();
        Banc banc = new Banc(new File(args[0]));
        try (PrintWriter sortie = new PrintWriter(args[2], "UTF-8")) {
            Journal journal = new Journal(sortie);
            switch (args[1]) {
                case "joueur": new RejeuJoueur(banc, journal).jouer(); break;
                case "monstres": new RejeuMonstres(banc, journal).jouer(); break;
                case "menus": new RejeuMenus(banc, journal).jouer(); break;
                case "quetes":
                case "sac":
                case "zones": new RejeuGestes(banc, journal).jouer(); break;
                default: throw new IllegalArgumentException(args[1]);
            }
        }
        console.printf(Locale.ROOT, "%s : %d images rejouées en %.0f s, mémoire Java %d Mo%n", args[1], banc.images,
            (System.nanoTime() - debut) / 1e9, Runtime.getRuntime().totalMemory() >> 20);
        Runtime.getRuntime().halt(0);
    }
}
