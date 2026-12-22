import com.badlogic.gdx.graphics.Color;
import com.badlogic.gdx.graphics.Pixmap;
import com.badlogic.gdx.graphics.Texture;
import com.badlogic.gdx.graphics.TextureData;
import com.badlogic.gdx.graphics.g2d.BitmapFont;
import com.badlogic.gdx.graphics.g2d.SpriteBatch;
import com.badlogic.gdx.graphics.g2d.TextureRegion;
import com.badlogic.gdx.graphics.glutils.FileTextureData;
import com.badlogic.gdx.graphics.glutils.ShapeRenderer;
import com.badlogic.gdx.math.Affine2;
import com.badlogic.gdx.math.Matrix4;
import com.badlogic.gdx.math.Vector3;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collection;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * Note ce que le jeu dessine pendant une image, puis en déduit la liste des éléments d'interface.
 * Les textes ne sont pas devinés : ils sont relus lettre par lettre dans les coordonnées de glyphes
 * envoyées à la carte graphique. Repère de sortie : 1280x720, origine en haut à gauche.
 */
final class Releve {
    static final float LARGEUR = 1280, HAUTEUR = 720;
    /** Images du monde, qui ne font pas partie de l'interface. */
    private static final List<String> MONDE = Arrays.asList("mobs/", "PNJ/", "Player/", "UI/enemy_health");
    private static final List<String> INTERFACE = Arrays.asList("UI/", "Images/", "exclamation.png", "PPT/", "Background/", "uiskin");
    private static final Pattern NOM_ET_TAILLE = Pattern.compile("(.+)-(\\d+)");
    /** Épaisseur, en unités, sous laquelle un rectangle plein est un trait. */
    private static final float TRAIT = 4;

    private final List<Trace> traces = new ArrayList<>();

    private static final class Trace {
        String type, source;
        Texture texture;
        float[] sommets;
        Matrix4 projection;
        float x, y, largeur, hauteur;
        Color couleur;
        boolean contour;
    }

    void vider() {
        traces.clear();
    }

    private Trace noter(String type, Matrix4 projection, float x, float y, float largeur, float hauteur) {
        Trace t = new Trace();
        t.type = type;
        t.projection = projection;
        Vector3 a = new Vector3(x, y, 0).prj(projection), b = new Vector3(x + largeur, y + hauteur, 0).prj(projection);
        t.x = (Math.min(a.x, b.x) + 1) / 2 * LARGEUR;
        t.y = (1 - Math.max(a.y, b.y)) / 2 * HAUTEUR;
        t.largeur = Math.abs(b.x - a.x) / 2 * LARGEUR;
        t.hauteur = Math.abs(b.y - a.y) / 2 * HAUTEUR;
        traces.add(t);
        return t;
    }

    private static String chemin(Texture texture) {
        TextureData donnees = texture.getTextureData();
        return donnees instanceof FileTextureData ? ((FileTextureData) donnees).getFileHandle().path() : null;
    }

    private static boolean commencePar(String chemin, List<String> debuts) {
        return chemin != null && debuts.stream().anyMatch(chemin::startsWith);
    }

    /** SpriteBatch du jeu, qui note chaque image et chaque texte. */
    static final class Lot extends SpriteBatch {
        private final Releve releve;

        Lot(Releve releve) {
            this.releve = releve;
        }

        private Matrix4 projection() {
            return new Matrix4(getProjectionMatrix()).mul(getTransformMatrix());
        }

        private void image(Texture texture, float x, float y, float largeur, float hauteur) {
            String chemin = chemin(texture);
            if (commencePar(chemin, MONDE)) {
                return;
            }
            if (!commencePar(chemin, INTERFACE)) {
                throw new IllegalStateException("image ni du monde ni de l'interface : " + chemin);
            }
            Trace t = releve.noter("image", projection(), x, y, largeur, hauteur);
            t.texture = texture;
            t.source = chemin;
        }

        /** Formes de dessin que l'interface du jeu n'emploie pas : à gérer si cela change. */
        private void refuser(Texture texture) {
            if (!commencePar(chemin(texture), MONDE)) {
                throw new IllegalStateException("dessin non géré pour " + chemin(texture));
            }
        }

        @Override
        public void draw(Texture texture, float x, float y, float width, float height) {
            super.draw(texture, x, y, width, height);
            image(texture, x, y, width, height);
        }

        @Override
        public void draw(TextureRegion region, float x, float y, float width, float height) {
            super.draw(region, x, y, width, height);
            image(region.getTexture(), x, y, width, height);
        }

        @Override
        public void draw(Texture texture, float[] sommets, int debut, int nombre) {
            super.draw(texture, sommets, debut, nombre);
            float x0 = Float.MAX_VALUE, y0 = Float.MAX_VALUE, x1 = -Float.MAX_VALUE, y1 = -Float.MAX_VALUE;
            for (int i = debut; i < debut + nombre; i += 5) {
                x0 = Math.min(x0, sommets[i]);
                x1 = Math.max(x1, sommets[i]);
                y0 = Math.min(y0, sommets[i + 1]);
                y1 = Math.max(y1, sommets[i + 1]);
            }
            Trace t = releve.noter("image", projection(), x0, y0, x1 - x0, y1 - y0);
            t.texture = texture;
            t.source = chemin(texture);
            t.sommets = Arrays.copyOfRange(sommets, debut, debut + nombre);
        }

        @Override
        public void draw(Texture t, float x, float y, float ox, float oy, float w, float h, float ex, float ey, float r,
                         int sx, int sy, int sw, int sh, boolean fx, boolean fy) {
            super.draw(t, x, y, ox, oy, w, h, ex, ey, r, sx, sy, sw, sh, fx, fy);
            refuser(t);
        }

        @Override
        public void draw(Texture t, float x, float y, float w, float h, int sx, int sy, int sw, int sh, boolean fx, boolean fy) {
            super.draw(t, x, y, w, h, sx, sy, sw, sh, fx, fy);
            refuser(t);
        }

        @Override
        public void draw(Texture t, float x, float y, int sx, int sy, int sw, int sh) {
            super.draw(t, x, y, sx, sy, sw, sh);
            refuser(t);
        }

        @Override
        public void draw(Texture t, float x, float y, float w, float h, float u, float v, float u2, float v2) {
            super.draw(t, x, y, w, h, u, v, u2, v2);
            refuser(t);
        }

        @Override
        public void draw(TextureRegion g, float x, float y, float ox, float oy, float w, float h, float ex, float ey, float r) {
            super.draw(g, x, y, ox, oy, w, h, ex, ey, r);
            refuser(g.getTexture());
        }

        @Override
        public void draw(TextureRegion g, float x, float y, float ox, float oy, float w, float h, float ex, float ey, float r,
                         boolean horaire) {
            super.draw(g, x, y, ox, oy, w, h, ex, ey, r, horaire);
            refuser(g.getTexture());
        }

        @Override
        public void draw(TextureRegion g, float w, float h, Affine2 transformation) {
            super.draw(g, w, h, transformation);
            refuser(g.getTexture());
        }
    }

    /** ShapeRenderer du jeu, qui note rectangles et lignes. */
    static final class Formes extends ShapeRenderer {
        private final Releve releve;

        Formes(Releve releve) {
            this.releve = releve;
        }

        private Trace forme(String type, float x, float y, float largeur, float hauteur) {
            Trace t = releve.noter(type, new Matrix4(getProjectionMatrix()).mul(getTransformMatrix()), x, y, largeur, hauteur);
            t.couleur = new Color(getColor());
            return t;
        }

        @Override
        public void rect(float x, float y, float width, float height) {
            super.rect(x, y, width, height);
            boolean plein = getCurrentType() == ShapeType.Filled;
            forme(plein && Math.min(width, height) <= TRAIT ? "trait" : "cadre", x, y, width, height).contour = !plein;
        }

        @Override
        public void line(float x, float y, float z, float x2, float y2, float z2, Color c1, Color c2) {
            super.line(x, y, z, x2, y2, z2, c1, c2);
            forme("trait", Math.min(x, x2), Math.min(y, y2), Math.abs(x2 - x), Math.abs(y2 - y));
        }
    }

    /** Éléments visibles à la fin de l'image, dans l'ordre de dessin. `image` : pixels, première ligne en bas. */
    List<Map<String, Object>> elements(Pixmap image, Collection<BitmapFont> polices) {
        List<Map<String, Object>> elements = new ArrayList<>();
        int page = -1;
        BitmapFont precedente = null;
        for (Trace t : traces) {
            BitmapFont police = t.sommets == null ? null : police(t.texture, polices);
            Map<String, Object> e = new LinkedHashMap<>();
            e.put("id", null);
            e.put("type", police == null ? t.type : "texte");
            if (police != null) {
                int numero = page(t.texture, police);
                if (police == precedente && numero > page) {
                    // Un texte réparti sur plusieurs textures arrive en plusieurs envois.
                    throw new IllegalStateException("texte réparti sur plusieurs pages de police : non géré");
                }
                page = numero;
                if (!lireTexte(e, t, police, image)) {
                    precedente = police;
                    continue;
                }
            } else {
                if (t.type.equals("image") && !commencePar(t.source, INTERFACE)) {
                    throw new IllegalStateException("police ou image inconnue : " + t.source);
                }
                placer(e, t.x, t.y, t.largeur, t.hauteur);
                if (t.source != null) {
                    e.put("source", t.source);
                }
                if (t.couleur != null) {
                    e.put("couleur", hexa(t.couleur));
                }
            }
            precedente = police;
            if (t.type.equals("cadre") && t.contour) {
                Map<String, Object> fond = elements.stream().filter(f -> f.get("type").equals("cadre") && memeBoite(f, e))
                    .reduce((a, b) -> b).orElse(null);
                if (fond != null) {
                    fond.put("bordure", hexa(t.couleur));
                    continue;
                }
            }
            if (elements.contains(e)) {
                continue; // Le jeu dessine certains cadres deux fois par image.
            }
            // Un fond de cadre est opaque, même déclaré transparent (BUG-23) : il cache ce qui est dessous.
            if (t.type.equals("cadre") && !t.contour || t.source != null && t.source.startsWith("PPT/")) {
                elements.removeIf(f -> contient(e, f));
            }
            elements.add(e);
        }
        Map<String, Integer> compteurs = new HashMap<>();
        for (Map<String, Object> e : elements) {
            String type = (String) e.get("type");
            e.put("id", type + "-" + compteurs.merge(type, 1, Integer::sum));
        }
        return elements;
    }

    private static BitmapFont police(Texture texture, Collection<BitmapFont> polices) {
        return polices.stream().filter(p -> page(texture, p) >= 0).findFirst().orElse(null);
    }

    private static int page(Texture texture, BitmapFont police) {
        for (int i = 0; i < police.getRegions().size; i++) {
            if (police.getRegion(i).getTexture() == texture) {
                return i;
            }
        }
        return -1;
    }

    /** Remplit e avec le texte de t. Faux s'il n'y a rien de visible. */
    private static boolean lireTexte(Map<String, Object> e, Trace t, BitmapFont police, Pixmap image) {
        BitmapFont.BitmapFontData donnees = police.getData();
        Map<List<Float>, BitmapFont.Glyph> glyphes = new HashMap<>();
        for (BitmapFont.Glyph[] pageDeGlyphes : donnees.glyphs) {
            for (BitmapFont.Glyph g : pageDeGlyphes == null ? new BitmapFont.Glyph[0] : pageDeGlyphes) {
                if (g != null && g.width > 0) {
                    glyphes.putIfAbsent(Arrays.asList(g.u, g.v, g.u2, g.v2), g);
                }
            }
        }
        StringBuilder texte = new StringBuilder();
        float[] s = t.sommets;
        float x0 = Float.MAX_VALUE, x1 = -Float.MAX_VALUE, precedent = -Float.MAX_VALUE;
        float haut = Float.NaN, bas = Float.NaN, dessine = 0, nominal = 0;
        for (int i = 0; i < s.length; i += 20) {
            if (s[i] < precedent - 1) {
                texte.append('\n');
            }
            precedent = s[i];
            BitmapFont.Glyph g = glyphes.get(Arrays.asList(s[i + 3], s[i + 4], s[i + 13], s[i + 14]));
            if (g == null) {
                if (s[i + 10] != s[i]) {
                    throw new IllegalStateException("glyphe inconnu dans " + donnees);
                }
                texte.append(' ');
                continue;
            }
            texte.append((char) g.id);
            dessine += s[i + 11] - s[i + 1];
            nominal += g.height;
        }
        if (nominal == 0) {
            return false;
        }
        float echelle = Math.round(dessine / nominal * 20) / 20f;
        for (int i = 0; i < s.length; i += 20) {
            BitmapFont.Glyph g = glyphes.get(Arrays.asList(s[i + 3], s[i + 4], s[i + 13], s[i + 14]));
            if (g != null && g.id != ' ') {
                x0 = Math.min(x0, s[i]);
                x1 = Math.max(x1, s[i + 10]);
                // BitmapFontCache pose le glyphe à : y + (ascent + yoffset) * échelle, y étant le haut des capitales.
                float sommet = s[i + 1] - (donnees.ascent / donnees.scaleY + g.yoffset) * echelle;
                haut = Float.isNaN(haut) ? sommet : Math.max(haut, sommet);
                bas = Float.isNaN(bas) ? sommet : Math.min(bas, sommet);
            }
        }
        float capitale = donnees.capHeight / donnees.scaleY * echelle;
        Releve boite = new Releve();
        Trace b = boite.noter("texte", t.projection, x0, bas - capitale, x1 - x0, haut - bas + capitale);
        placer(e, b.x, b.y, b.largeur, b.hauteur);
        e.put("texte", texte.toString().stripTrailing());

        String nom = donnees.name != null && NOM_ET_TAILLE.matcher(donnees.name).matches()
            ? donnees.name : donnees.fontFile.nameWithoutExtension();
        Matcher m = NOM_ET_TAILLE.matcher(nom);
        if (!m.matches()) {
            throw new IllegalStateException("taille de police introuvable : " + nom);
        }
        Color couleur = new Color();
        Color.abgr8888ToColor(couleur, s[2]);
        // FreeType écrit la couleur demandée dans la texture : on la lit à l'écran.
        e.put("couleur", chemin(t.texture) == null ? couleurVue(image, b) : hexa(couleur));
        e.put("police", m.group(1));
        float unite = t.projection.val[Matrix4.M11] * HAUTEUR / 2;
        e.put("taille", arrondi(Integer.parseInt(m.group(2)) * echelle * unite));
        return true;
    }

    /** Couleur la plus fréquente dans la boîte, hors fond (pris juste à gauche du texte). */
    private static String couleurVue(Pixmap image, Trace b) {
        float k = image.getWidth() / LARGEUR;
        int x0 = Math.round(b.x * k), x1 = Math.round((b.x + b.largeur) * k);
        int y0 = Math.round((HAUTEUR - b.y - b.hauteur) * k), y1 = Math.round((HAUTEUR - b.y) * k);
        int fond = image.getPixel(Math.max(0, x0 - 3), (y0 + y1) / 2);
        Map<Integer, Integer> nombres = new HashMap<>();
        for (int y = y0; y < y1; y++) {
            for (int x = x0; x < x1; x++) {
                int p = image.getPixel(x, y);
                if (p >>> 8 != fond >>> 8) {
                    nombres.merge(p >>> 8, 1, Integer::sum);
                }
            }
        }
        return nombres.entrySet().stream().max(Map.Entry.comparingByValue())
            .map(p -> String.format("#%06X", p.getKey())).orElse(null);
    }

    private static void placer(Map<String, Object> e, float x, float y, float largeur, float hauteur) {
        e.put("x", arrondi(x));
        e.put("y", arrondi(y));
        e.put("largeur", arrondi(largeur));
        e.put("hauteur", arrondi(hauteur));
    }

    private static double arrondi(float v) {
        return Math.round(v * 100) / 100.0;
    }

    private static String hexa(Color c) {
        return "#" + c.toString().substring(0, 6).toUpperCase();
    }

    private static double lire(Map<String, Object> e, String champ) {
        return (Double) e.get(champ);
    }

    private static boolean memeBoite(Map<String, Object> a, Map<String, Object> b) {
        return List.of("x", "y", "largeur", "hauteur").stream().allMatch(c -> Math.abs(lire(a, c) - lire(b, c)) < 0.1);
    }

    private static boolean contient(Map<String, Object> a, Map<String, Object> b) {
        return lire(b, "x") >= lire(a, "x") - 0.5 && lire(b, "y") >= lire(a, "y") - 0.5
            && lire(b, "x") + lire(b, "largeur") <= lire(a, "x") + lire(a, "largeur") + 0.5
            && lire(b, "y") + lire(b, "hauteur") <= lire(a, "y") + lire(a, "hauteur") + 0.5;
    }
}
