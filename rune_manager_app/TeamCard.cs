using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Carte d'equipe (PvP / Cairos) dessinee en UN seul controle. Avant, chaque carte creait
  // ~12 controles Windows (panel, label de rang, 4-5 cadres + PictureBox + badge C/B, label
  // des noms) : plus de 1000 handles pour la fenetre PvP (~800 ms). Le rendu est identique :
  // memes positions, couleurs, polices et alignements que les anciens controles.
  sealed class TeamCard : Control {
    public sealed class Slot {
      public Image Icon; public Color Frame; public bool HasMark; public bool Collab;
    }
    public string RankText = "", TagText = "", Names = "";
    public Color RankColor = Color.White, TagColor = Color.Silver;
    public Rectangle RankRect, TagRect;
    public Font RankFont, TagFont, NamesFont;
    public int SlotsX, SlotsY, NamesTop;
    public readonly List<Slot> Slots = new List<Slot>();
    static readonly Font MarkFont = new Font("Segoe UI", 7f, FontStyle.Bold);
    static readonly Color IconBg = Color.FromArgb(10, 16, 26), MarkFore = Color.FromArgb(20, 16, 10);
    static readonly Color MarkCollab = Color.FromArgb(230, 170, 50), MarkBase = Color.FromArgb(186, 196, 206);

    public TeamCard() {
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
      ForeColor = Color.Gainsboro;
    }
    int NamesLeft { get { return SlotsX + Slots.Count * 48 + 6; } }

    protected override void OnPaint(PaintEventArgs e) {
      Graphics g = e.Graphics;
      const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak;
      if (RankText.Length > 0) TextRenderer.DrawText(g, RankText, RankFont, RankRect, RankColor, center);
      if (TagText.Length > 0) TextRenderer.DrawText(g, TagText, TagFont, TagRect, TagColor, center | TextFormatFlags.EndEllipsis);
      int x = SlotsX;
      foreach (Slot s in Slots) {
        var frame = new Rectangle(x, SlotsY, 44, 44);
        using (var b = new SolidBrush(s.Frame)) g.FillRectangle(b, frame);
        var inner = new Rectangle(x + 2, SlotsY + 2, 40, 40);
        using (var b = new SolidBrush(IconBg)) g.FillRectangle(b, inner);
        if (s.Icon != null) {
          // equivalent de PictureBoxSizeMode.Zoom
          float scale = Math.Min((float)inner.Width / s.Icon.Width, (float)inner.Height / s.Icon.Height);
          int w = (int)(s.Icon.Width * scale), h = (int)(s.Icon.Height * scale);
          g.DrawImage(s.Icon, new Rectangle(inner.X + (inner.Width - w) / 2, inner.Y + (inner.Height - h) / 2, w, h));
        }
        if (s.HasMark) {
          var mark = new Rectangle(x + 28, SlotsY + 30, 14, 12);
          using (var b = new SolidBrush(s.Collab ? MarkCollab : MarkBase)) g.FillRectangle(b, mark);
          TextRenderer.DrawText(g, s.Collab ? "C" : "B", MarkFont, mark, MarkFore, center);
        }
        x += 48;
      }
      var names = new Rectangle(NamesLeft, NamesTop, Math.Max(40, Width - NamesLeft - 8), 40);
      TextRenderer.DrawText(g, Names, NamesFont, names, ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
  }

  // Donnees partagees par les fenetres PvP / Cairos, gardees tant que les fichiers ne changent pas.
  static class TeamData {
    static readonly object gate = new object();
    static string catalogStamp; static object[] catalogRows;
    static string ownedStamp; static Dictionary<int, int> ownedCounts;

    static string Stamp(string path) {
      var fi = new FileInfo(path);
      return fi.FullName + "|" + fi.Length.ToString(CultureInfo.InvariantCulture) + "|" + fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
    }
    // Lignes du catalogue des monstres (lecture seule pour les appelants).
    public static object[] Catalog(string path, JavaScriptSerializer ser) {
      string stamp = Stamp(path);
      lock (gate) { if (catalogRows != null && stamp == catalogStamp) return catalogRows; }
      object[] rows = ser.DeserializeObject(File.ReadAllText(path)) as object[] ?? new object[0];
      lock (gate) { catalogStamp = stamp; catalogRows = rows; }
      return rows;
    }
    // Nombre de monstres possedes par unit_master_id (unit_list + unit_storage_list).
    // Calcule pendant l'import des runes (RuneEngine) : plus besoin de re-parser le JSON.
    public static Dictionary<int, int> Owned(string jsonPath, Func<Dictionary<string, object>> parse) {
      string stamp = Stamp(jsonPath);
      lock (gate) { if (ownedCounts != null && stamp == ownedStamp) return new Dictionary<int, int>(ownedCounts); }
      var counts = CountOwned(parse());
      if (Stamp(jsonPath) == stamp) lock (gate) { ownedStamp = stamp; ownedCounts = counts; }
      return new Dictionary<int, int>(counts);
    }
    public static void Remember(string jsonPath, string stamp, Dictionary<string, object> root) {
      try { var counts = CountOwned(root); lock (gate) { ownedStamp = stamp; ownedCounts = counts; } } catch { }
    }
    static Dictionary<int, int> CountOwned(Dictionary<string, object> root) {
      var owned = new Dictionary<int, int>();
      Count(owned, Get(root, "unit_list"));
      Count(owned, Get(root, "unit_storage_list"));
      return owned;
    }
    static void Count(Dictionary<int, int> owned, object list) {
      object[] rows = list as object[] ?? new object[0];
      for (int i = 0; i < rows.Length; i++) {
        var row = rows[i] as Dictionary<string, object> ?? new Dictionary<string, object>();
        int id;
        if (!int.TryParse(Convert.ToString(Get(row, "unit_master_id"), CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) id = 0;
        if (id <= 0) continue;
        int n;
        owned.TryGetValue(id, out n);
        owned[id] = n + 1;
      }
    }
    static object Get(Dictionary<string, object> d, string key) {
      object value;
      return d != null && d.TryGetValue(key, out value) ? value : null;
    }
  }
}

namespace RuneManagerModern {
  // Gele l'affichage d'une fenetre (WM_SETREDRAW) pendant qu'on la remplit, puis la repeint
  // en une seule fois : evite que les lignes apparaissent une par une.
  static class Redraw {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr rgn, uint flags);
    const int WM_SETREDRAW = 0x000B;
    const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100, RDW_FRAME = 0x400;
    static readonly System.Collections.Generic.Dictionary<IntPtr, int> depth = new System.Collections.Generic.Dictionary<IntPtr, int>();
    public static void Freeze(Control c) {
      if (c == null || !c.IsHandleCreated) return;
      int d; depth.TryGetValue(c.Handle, out d); depth[c.Handle] = d + 1;
      if (d == 0) SendMessage(c.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }
    public static void Thaw(Control c) {
      if (c == null || !c.IsHandleCreated) return;
      int d; if (!depth.TryGetValue(c.Handle, out d)) return;
      if (d > 1) { depth[c.Handle] = d - 1; return; }
      depth.Remove(c.Handle);
      SendMessage(c.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
      RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_FRAME | RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
    }
  }
}
