using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Rangee de pastilles "Tous / Feu / Eau / Vent / Lumiere / Tenebres" pour filtrer les
  // fenetres Skill-up par element. Dessinee en un seul controle (pas de boutons Windows) :
  // pastille arrondie, icone officielle de l'element (SWARFARM, embarquee dans l'exe :
  // ressources ElementIcon.<element>.png), nom et nombre de monstres.
  sealed class ElementFilterBar : Control {
    public static readonly string[] ElementKeys = { null, "fire", "water", "wind", "light", "dark" };
    // Pastilles personnalisables (artefacts : archetype, rarete, stat principale...) ; null = "Tous".
    public string[] Keys = ElementKeys;
    public Func<string,Image> IconOf = Icon;
    public Func<string,Color> ColorFor = ColorOf;
    public bool ShowCounts = true;
    public string Selected;                       // null = tous
    public event EventHandler SelectedChanged;
    readonly Dictionary<string,int> counts = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly List<Rectangle> chips = new List<Rectangle>();
    int hot = -1;
    static readonly Dictionary<string,Image> icons = new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
    public static Image Icon(string element) {
      Image img;
      if (icons.TryGetValue(element, out img)) return img;
      try {
        using (var st = typeof(ElementFilterBar).Assembly.GetManifestResourceStream("ElementIcon." + element.ToLowerInvariant() + ".png"))
          img = st == null ? null : new Bitmap(Image.FromStream(st));
      } catch { img = null; }
      icons[element] = img;
      return img;
    }
    public Func<string,string> Label = k => k ?? "All";

    public ElementFilterBar() {
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
      Font = new Font("Segoe UI Semibold", 9f);
      Cursor = Cursors.Hand;
      Height = 30;
    }
    public static Color ColorOf(string element) {
      switch ((element ?? "").ToLowerInvariant()) {
        case "fire": return Color.FromArgb(236, 96, 64);
        case "water": return Color.FromArgb(72, 150, 236);
        case "wind": return Color.FromArgb(232, 196, 64);
        case "light": return Color.FromArgb(236, 236, 220);
        case "dark": return Color.FromArgb(168, 96, 220);
        default: return Color.FromArgb(20, 184, 210);
      }
    }
    public void SetCounts(IDictionary<string,int> values, int total) {
      counts.Clear();
      foreach (var kv in values) counts[kv.Key] = kv.Value;
      counts[""] = total;
      Invalidate();
    }
    int CountOf(string key) { int n; return counts.TryGetValue(key ?? "", out n) ? n : 0; }

    // Largeur necessaire pour toutes les pastilles (pour les placer dans une rangee).
    public int PreferredChipsWidth() {
      int x = 0;
      foreach (var k in Keys) {
        string text = Label(k) + (ShowCounts ? "  " + Math.Max(CountOf(k), 999) : "");
        x += TextRenderer.MeasureText(text, Font).Width + (k == null || IconOf(k) == null ? 22 : 44) + 6;
      }
      return x + 2;
    }
    void LayoutChips(Graphics g) {
      chips.Clear();
      int x = 0;
      foreach (var k in Keys) {
        string text = Label(k) + (ShowCounts ? "  " + CountOf(k) : "");
        int w = TextRenderer.MeasureText(g, text, Font).Width + (k == null || IconOf(k) == null ? 22 : 44);
        chips.Add(new Rectangle(x, 1, w, Height - 3));
        x += w + 6;
      }
    }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      g.SmoothingMode = SmoothingMode.AntiAlias;
      LayoutChips(g);
      for (int i = 0; i < Keys.Length; i++) {
        string k = Keys[i]; var r = chips[i];
        bool sel = string.Equals(k, Selected, StringComparison.OrdinalIgnoreCase);
        int n = CountOf(k);
        bool empty = ShowCounts && k != null && n == 0;
        Color c = ColorFor(k);
        Color fill = sel ? Color.FromArgb(70, c) : i == hot ? Color.FromArgb(28, 42, 60) : Color.FromArgb(16, 26, 40);
        Theme.Fill(g, r, r.Height / 2, fill);
        Theme.Stroke(g, r, r.Height / 2, sel ? c : Color.FromArgb(empty ? 30 : 48, 64, 84), sel ? 1.6f : 1f);
        int tx = r.X + 12;
        if (k != null) {
          int d = 20, cy = r.Y + r.Height / 2;
          var img = IconOf(k);
          if (img != null) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var dest = new Rectangle(tx - 4, cy - d / 2, d, d);
            if (empty) {
              // element sans monstre : icone estompee
              using (var ia = new System.Drawing.Imaging.ImageAttributes()) {
                ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f });
                g.DrawImage(img, dest, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
              }
            } else g.DrawImage(img, dest);
            tx += d + 2;
          }
        }
        Color tc = sel ? Color.White : empty ? Color.FromArgb(95, 108, 124) : Color.FromArgb(205, 215, 228);
        TextRenderer.DrawText(g, Label(k), Font, new Point(tx, r.Y + (r.Height - Font.Height) / 2), tc, TextFormatFlags.NoPrefix);
        int lw = TextRenderer.MeasureText(g, Label(k), Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
        if (ShowCounts) TextRenderer.DrawText(g, n.ToString(), Font, new Point(tx + lw + 2, r.Y + (r.Height - Font.Height) / 2), sel ? Color.White : k == null ? Color.FromArgb(20, 184, 210) : empty ? Color.FromArgb(95, 108, 124) : c, TextFormatFlags.NoPrefix);
      }
    }
    int HitTest(Point p) { for (int i = 0; i < chips.Count; i++) if (chips[i].Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { if (hot != -1) { hot = -1; Invalidate(); } base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) {
      int h = HitTest(e.Location);
      if (h >= 0) {
        string k = Keys[h];
        // re-cliquer sur l'element actif revient a "Tous"
        Selected = string.Equals(k, Selected, StringComparison.OrdinalIgnoreCase) ? null : k;
        Invalidate();
        var ev = SelectedChanged; if (ev != null) ev(this, EventArgs.Empty);
      }
      base.OnMouseClick(e);
    }
  }
}
