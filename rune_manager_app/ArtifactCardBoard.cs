using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Cartes d'artefacts : meme presentation que les cartes de runes (RuneCardBoard).
  public sealed class ArtifactCardBoard : Panel {
    public const int CardW = 268, CardH = 276, Gap = 8, Pad = 8;
    public List<ArtifactRow> Rows = new List<ArtifactRow>();
    public Func<ArtifactRow, Image> IconOf;
    public Func<ArtifactRow, Image> FaceOf;
    public Func<ArtifactRow, string> TitleOf;
    public Func<ArtifactRow, string> ConvOf;          // ligne de conversion conseillee (vide = aucune)
    public Action<ArtifactRow> Picked;                // double-clic sur une carte
    public Action<ArtifactRow, Point> RightPicked;    // clic droit (position ecran)
    int cols = 1;
    readonly Font titleFont = new Font("Segoe UI Semibold", 9.5f);
    readonly Font mainFont = new Font("Segoe UI Semibold", 14f);
    readonly Font bodyFont = new Font("Segoe UI", 9f);
    readonly Font statFont = new Font("Segoe UI Semibold", 10.5f);
    readonly Font lvFont = new Font("Segoe UI Semibold", 12f);
    readonly Font potLabelFont = new Font("Segoe UI Semibold", 9.5f);
    readonly Font numFont = new Font("Segoe UI Semibold", 13f);
    readonly Font pillFont = new Font("Segoe UI Semibold", 8f);
    public ArtifactCardBoard() {
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
      UpdateStyles(); AutoScroll = true; BackColor = Color.FromArgb(7, 13, 22);
    }
    public void SetRows(List<ArtifactRow> rows) { Rows = rows ?? new List<ArtifactRow>(); LayoutCards(); Invalidate(); }
    void LayoutCards() {
      cols = Math.Max(1, (Math.Max(ClientSize.Width, CardW + Pad * 2) - Pad * 2 + Gap) / (CardW + Gap));
      int n = Rows == null ? 0 : Rows.Count, lines = n == 0 ? 0 : (n + cols - 1) / cols;
      AutoScrollMinSize = new Size(0, Pad + lines * (CardH + Gap));
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutCards(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (!Focused) Focus(); }
    int Hit(Point p) {
      if (Rows == null || Rows.Count == 0) return -1;
      int x = p.X - Pad, y = p.Y - AutoScrollPosition.Y - Pad; if (x < 0 || y < 0) return -1;
      int col = x / (CardW + Gap), row = y / (CardH + Gap);
      if (col >= cols || x % (CardW + Gap) >= CardW || y % (CardH + Gap) >= CardH) return -1;
      int i = row * cols + col; return i < Rows.Count ? i : -1;
    }
    protected override void OnMouseDown(MouseEventArgs e) {
      base.OnMouseDown(e); Focus();
      if (e.Button != MouseButtons.Right || RightPicked == null) return;
      int i = Hit(e.Location); if (i >= 0) RightPicked(Rows[i], PointToScreen(e.Location));
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e) {
      base.OnMouseDoubleClick(e);
      int i = Hit(e.Location); if (i >= 0 && Picked != null) Picked(Rows[i]);
    }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; g.Clear(BackColor);
      if (Rows == null || Rows.Count == 0) return;
      g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
      for (int i = 0; i < Rows.Count; i++) {
        int col = i % cols, row = i / cols;
        var rect = new Rectangle(Pad + col * (CardW + Gap), Pad + row * (CardH + Gap) + AutoScrollPosition.Y, CardW, CardH);
        if (e.ClipRectangle.IntersectsWith(rect)) DrawCard(g, Rows[i], rect);
      }
    }
    static string N(double v) { return double.IsNaN(v) ? "—" : v.ToString("0.00", CultureInfo.InvariantCulture); }
    void DrawCard(Graphics g, ArtifactRow a, Rectangle box) {
      if (a == null) return;
      bool sell = a.Action == "Sell";
      using (var bg = new SolidBrush(sell ? Color.FromArgb(82, 20, 22) : Color.FromArgb(43, 33, 24))) g.FillRectangle(bg, box);
      using (var pen = new Pen(sell ? Color.FromArgb(176, 64, 68) : Color.FromArgb(198, 161, 90), 1f)) g.DrawRectangle(pen, box.X, box.Y, box.Width - 1, box.Height - 1);
      var flagsL = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
      string title = TitleOf != null ? TitleOf(a) : a.Kind;
      TextRenderer.DrawText(g, title, titleFont, new Rectangle(box.X + 8, box.Y + 6, box.Width - 96, 20), Color.FromArgb(238, 122, 216), flagsL);
      int rank = a.NaturalRank > 0 ? a.NaturalRank : a.Rank;
      Color pillBg = rank >= 5 ? Color.FromArgb(92, 62, 18) : rank == 4 ? Color.FromArgb(72, 42, 92) : rank == 3 ? Color.FromArgb(24, 58, 110) : Color.FromArgb(28, 72, 42);
      Color pillFg = rank >= 5 ? Color.FromArgb(255, 214, 130) : rank == 4 ? Color.FromArgb(230, 190, 255) : Color.White;
      var pillBox = new Rectangle(box.Right - 86, box.Y + 7, 78, 18);
      using (var b = new SolidBrush(pillBg)) g.FillRectangle(b, pillBox);
      TextRenderer.DrawText(g, Loc.Quality(rank), pillFont, pillBox, pillFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
      var iconBox = new Rectangle(box.X + 6, box.Y + 26, 76, 76); Rectangle drawn = iconBox;
      Image icon = IconOf == null ? null : IconOf(a);
      if (icon != null) {
        float sc = Math.Min((float)iconBox.Width / Math.Max(1, icon.Width), (float)iconBox.Height / Math.Max(1, icon.Height));
        int dw = Math.Max(1, (int)Math.Round(icon.Width * sc)), dh = Math.Max(1, (int)Math.Round(icon.Height * sc));
        drawn = new Rectangle(iconBox.X + (iconBox.Width - dw) / 2, iconBox.Y + (iconBox.Height - dh) / 2, dw, dh);
        var oi = g.InterpolationMode; var op = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(icon, drawn); g.InterpolationMode = oi; g.PixelOffsetMode = op;
      }
      Image face = FaceOf == null ? null : FaceOf(a);
      if (face != null) {
        var fr = new Rectangle(drawn.X - 1, drawn.Bottom - 32, 32, 32);
        g.DrawImage(face, fr); using (var pen = new Pen(Color.White, 1.4f)) g.DrawRectangle(pen, fr);
      }
      string lv = "+" + a.Level; var lvBox = new Rectangle(drawn.Right - 36, drawn.Bottom - 22, 36, 20);
      TextRenderer.DrawText(g, lv, lvFont, new Rectangle(lvBox.X + 1, lvBox.Y + 1, lvBox.Width, lvBox.Height), Color.FromArgb(180, 0, 0, 0), TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
      TextRenderer.DrawText(g, lv, lvFont, lvBox, Color.White, TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
      TextRenderer.DrawText(g, a.Main + " +" + ArtifactEngine.Fmt(a.MainValue), mainFont, new Rectangle(box.X + 86, box.Y + 28, box.Width - 96, 24), Color.FromArgb(255, 176, 214), flagsL | TextFormatFlags.NoPadding);
      // Potential a droite, meilleur monstre dessous (comme le preset des runes)
      var measure = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
      string pot = N(a.PotMax), potLabel = Loc.T("card_potential");
      int blockW = Math.Max(TextRenderer.MeasureText(g, pot, numFont, new Size(int.MaxValue, 22), measure).Width, TextRenderer.MeasureText(g, potLabel, potLabelFont, new Size(int.MaxValue, 18), measure).Width);
      int right = box.Right - 8, left = right - blockW;
      var numRect = new Rectangle(left, box.Y + 54, blockW, 22); var labRect = new Rectangle(left, numRect.Bottom - 1, blockW, 18);
      TextRenderer.DrawText(g, pot, numFont, numRect, Color.FromArgb(255, 236, 196), measure | TextFormatFlags.Right | TextFormatFlags.Bottom);
      TextRenderer.DrawText(g, potLabel, potLabelFont, labRect, Color.FromArgb(210, 190, 160), measure | TextFormatFlags.Right | TextFormatFlags.Top);
      if (!string.IsNullOrEmpty(a.BestMon)) TextRenderer.DrawText(g, a.BestMon, titleFont, new Rectangle(box.X + 86, labRect.Bottom, box.Right - 8 - (box.X + 86), 16), Color.FromArgb(255, 214, 140), measure | TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
      int sy = box.Y + 116;
      for (int i = 0; i < a.Subs.Count && i < 4; i++) {
        TextRenderer.DrawText(g, a.Subs[i].Text, statFont, new Rectangle(box.X + 10, sy, box.Width - 20, 24), Color.FromArgb(236, 228, 210), flagsL);
        sy += 24;
      }
      string conv = ConvOf == null ? "" : ConvOf(a);
      if (!string.IsNullOrEmpty(conv)) TextRenderer.DrawText(g, conv, bodyFont, new Rectangle(box.X + 10, box.Y + 214, box.Width - 20, 18), a.ConvInStock ? Color.FromArgb(130, 230, 160) : Color.FromArgb(255, 190, 110), flagsL);
      string why = a.Protect == "deck" ? Loc.T("art_keep_deck") : a.Protect == "wb" ? Loc.T("art_keep_wb") : "";
      if (why.Length > 0) TextRenderer.DrawText(g, why, bodyFont, new Rectangle(box.X + 10, box.Bottom - 42, box.Width - 20, 18), Color.FromArgb(150, 210, 90), flagsL);
      if (a.GameIndex >= 0) TextRenderer.DrawText(g, string.Format(CultureInfo.InvariantCulture, Loc.T("game_spot"), a.GameIndex / 13 + 1, a.GameIndex % 13 + 1), bodyFont, new Rectangle(box.X + 10, box.Bottom - 24, 160, 18), Color.FromArgb(236, 220, 190), flagsL);
      Color act = sell ? Color.FromArgb(255, 120, 120) : a.Action == "Keep" ? Color.FromArgb(255, 214, 120) : Color.FromArgb(130, 230, 160);
      TextRenderer.DrawText(g, a.Action ?? "", titleFont, new Rectangle(box.Right - 90, box.Bottom - 24, 80, 18), act, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
    protected override void Dispose(bool disposing) {
      if (disposing) { titleFont.Dispose(); mainFont.Dispose(); bodyFont.Dispose(); statFont.Dispose(); lvFont.Dispose(); potLabelFont.Dispose(); numFont.Dispose(); pillFont.Dispose(); }
      base.Dispose(disposing);
    }
  }
}
