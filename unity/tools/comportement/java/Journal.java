import java.io.PrintWriter;
import java.util.Locale;

/** Fichier d'enregistrement : une ligne par fait, mots séparés par des espaces. */
final class Journal {
    private static final double ECART_ADMIS = 0.02;

    private final PrintWriter sortie;

    Journal(PrintWriter sortie) {
        this.sortie = sortie;
    }

    void ligne(Object... mots) {
        for (int i = 0; i < mots.length; i++) {
            sortie.print(i == 0 ? "" : " ");
            sortie.print(mots[i] instanceof Float ? exact((Float) mots[i]) : mots[i] instanceof Double ? nombre((Double) mots[i])
                : mots[i]);
        }
        sortie.print('\n');
    }

    /** Sans arrondi : un départ collé à un mur, décalé de 0,0002 px, passe ou reste bloqué. */
    private static String exact(float v) {
        return Float.toString(v).replaceAll("\\.0$", "");
    }

    private static String nombre(double v) {
        String s = String.format(Locale.ROOT, "%.3f", v).replaceAll("0+$", "").replaceAll("\\.$", "");
        return s.equals("-0") ? "0" : s;
    }

    /** Un trajet à vitesse constante par morceaux : une ligne vaut jusqu'à la suivante. */
    final class Trajet {
        private final String type;
        private String etat;
        private int depuis;
        private double x;
        private double y;
        private double dx;
        private double dy;
        private double xPrecedent;
        private double yPrecedent;

        Trajet(String type, double x, double y) {
            this.type = type;
            xPrecedent = x;
            yPrecedent = y;
        }

        void noter(int image, double nx, double ny, String nouvelEtat) {
            double ecart = Math.max(Math.abs(x + dx * (image - depuis) - nx), Math.abs(y + dy * (image - depuis) - ny));
            if (!nouvelEtat.equals(etat) || ecart > ECART_ADMIS) {
                etat = nouvelEtat;
                depuis = image;
                x = nx;
                y = ny;
                dx = nx - xPrecedent;
                dy = ny - yPrecedent;
                ligne(type, image, x, y, dx, dy, etat);
            }
            xPrecedent = nx;
            yPrecedent = ny;
        }
    }
}
