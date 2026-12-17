using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Partie ARTEFACTS : bascule RUNES / ARTEFACTS en haut du menu. En mode artefacts, le menu
  // affiche ses propres boutons et la zone principale la liste des artefacts, avec une barre de
  // filtres comme celle des runes. Calculs : ArtifactEngine. Temps reel : ArtifactLive.
  sealed partial class MainForm {
    bool artifactMode;
    Panel modeSwitch, artPanel, artFilterBar;
    ArtifactCardBoard artCards; Button artCardButton;
    FlowLayoutPanel artNavFlow;
    BufferedGrid artGrid;
    TextBox artSearch; Label artSearchHint;
    ComboBox artTypeCombo, artKindCombo, artMainCombo, artActionCombo;
    Label artCounters;
    Button artPotButton, artObtButton, artUpgradeButton, artNotesButton, artThreshButton, artSelectedButton; Panel artCoreRow; Label artSecThresh;
    readonly IconBadge artCoreBadge = new IconBadge(); readonly CountBadge artUpgradeBadge = new CountBadge(); readonly ToolTip artCoreTip = new ToolTip();
    Label artSecList, artSecTools;
    ArtifactEngine.Analysis artData;
    string artView = "pot", artSortKey = "pot"; bool artSortDesc = true;
    int modeSwitchHot = -1;
    Timer artWatch, artLiveTimer;
    string artWatchedStamp = "";
    bool artScanStarted; int artLiveFlags;
    static readonly string[] ArtTypeKeys = { null, "1", "2" };
    static readonly string[] ArtKindKeys = { null, "fire", "water", "wind", "light", "dark", "attack", "defense", "hp", "support" };
    static readonly string[] ArtMainKeys = { null, "HP", "ATK", "DEF" };
    static readonly string[] ArtActionKeys = { null, "Keep", "Sell" };
    static readonly Color ArtSellBack = Color.FromArgb(82, 20, 22), ArtSellSel = Color.FromArgb(120, 36, 40);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    static void SetCue(TextBox t, string text) { if (t.IsHandleCreated) SendMessage(t.Handle, 0x1501, (IntPtr)1, text); }

    sealed class ArtView {
      public ArtifactRow A;
      public string Type { get; set; }
      public string Sub1 { get; set; }
      public string Sub2 { get; set; }
      public string Sub3 { get; set; }
      public string Sub4 { get; set; }
      public string Action { get; set; }
      public string PotValue { get; set; }
      public string Conv { get; set; }
      public string Game { get; set; }
    }

    static string Num(double v) { return double.IsNaN(v) ? "—" : v.ToString("0.00", CultureInfo.InvariantCulture); }
    string ArchName(string a) {
      switch ((a ?? "").ToLowerInvariant()) { case "attack": return Loc.T("arch_attack"); case "defense": return Loc.T("arch_defense"); case "hp": return Loc.T("arch_hp"); case "support": return Loc.T("arch_support"); default: return a ?? ""; }
    }
    string KindName(string k) { return string.IsNullOrEmpty(k) ? Loc.T("art_intangible") : Array.IndexOf(ElementFilterBar.ElementKeys, k) > 0 ? ElementName(k) : ArchName(k); }
    string SourceName(string s) { return s == "" ? Loc.T("art_src_none") : s == "Perso" ? Loc.T("art_src_user") : s == "Jeu" ? Loc.T("art_src_game") : s == "Méta RTA" ? Loc.T("art_src_meta") : s; }
    static Color SourceColor(string s) { return s == "Perso" ? Color.FromArgb(255, 176, 60) : s == "Jeu" ? Color.FromArgb(60, 225, 130) : s == "Excel" ? Color.FromArgb(34, 211, 238) : s == "" ? Color.FromArgb(255, 90, 100) : Color.FromArgb(110, 150, 255); }
    static Color ArchColor(string a) {
      switch ((a ?? "").ToLowerInvariant()) { case "attack": return Color.FromArgb(236, 96, 64); case "defense": return Color.FromArgb(232, 196, 64); case "hp": return Color.FromArgb(90, 210, 120); case "support": return Color.FromArgb(72, 150, 236); default: return Color.FromArgb(20, 184, 210); }
    }
    static Color KindColor(ArtifactRow a) { return a.Type == 1 ? ElementFilterBar.ColorOf(a.Attribute) : ArchColor(a.Archetype); }
    string CatalogPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "monsters", "catalog.json"); } }

    // ---------------------------------------------------------------- icones officielles
    static readonly Dictionary<string,Image> artIconRes = new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,Image> artIcons = new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
    static Image ArtRes(string name) {
      Image img; if (artIconRes.TryGetValue(name, out img)) return img;
      try { using (var st = typeof(MainForm).Assembly.GetManifestResourceStream("ArtifactIcon." + name + ".png")) img = st == null ? null : new Bitmap(Image.FromStream(st)); } catch { img = null; }
      artIconRes[name] = img; return img;
    }
    // fond de rarete + cadre (element / archetype) + symbole, comme dans le jeu
    static Image ArtifactIcon(ArtifactRow a, int size) {
      string rank = ArtifactRow.RankKey(a.NaturalRank > 0 ? a.NaturalRank : a.Rank); string key = a.Type + "|" + a.Kind + "|" + rank + "|" + size;
      Image img; if (artIcons.TryGetValue(key, out img)) return img;
      var b = new Bitmap(size, size);
      using (var g = Graphics.FromImage(b)) {
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // icone capturee en jeu (heros / legende) ; sinon composition SWARFARM
        var game = ArtRes("game_" + rank + "_" + (a.Kind.Length > 0 ? a.Kind : a.Type == 1 ? "allelem" : "alltype"));
        if (game != null) { g.DrawImage(game, new Rectangle(0, 0, size, size)); artIcons[key] = b; return b; }
        var bg = ArtRes("bg_" + rank); var frame = ArtRes((a.Type == 1 ? "element_" : "archetype_") + rank); var sym = ArtRes(a.Kind);
        if (bg != null) g.DrawImage(bg, new Rectangle(0, 0, size, size));
        if (frame != null) g.DrawImage(frame, new Rectangle(0, 0, size, size));
        if (sym != null) { int s = size / 2; g.DrawImage(sym, new Rectangle((size - s) / 2, (size - s) / 2, s, s)); }
      }
      artIcons[key] = b; return b;
    }

    // ---------------------------------------------------------------- menu
    void InitArtifactMode() {
      if (leftNav == null || navFlow == null) return;
      modeSwitch = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = NavBg, Cursor = Cursors.Hand };
      typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(modeSwitch, true, null);
      modeSwitch.Paint += PaintModeSwitch;
      modeSwitch.MouseMove += (s, e) => { int h = e.X < modeSwitch.Width / 2 ? 0 : 1; if (h != modeSwitchHot) { modeSwitchHot = h; modeSwitch.Invalidate(); } };
      modeSwitch.MouseLeave += (s, e) => { modeSwitchHot = -1; modeSwitch.Invalidate(); };
      modeSwitch.MouseClick += (s, e) => SetArtifactMode(e.X >= modeSwitch.Width / 2);
      artNavFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = NavBg, Padding = new Padding(0, 4, 0, 8), Visible = false };
      leftNav.Controls.Add(modeSwitch); leftNav.Controls.Add(artNavFlow);
      // ordre de docking : artNavFlow / navFlow (Fill) < modeSwitch (Top, sous l'en-tete) < en-tete < pied
      leftNav.Controls.SetChildIndex(artNavFlow, 0);
      leftNav.Controls.SetChildIndex(navFlow, 1);
      leftNav.Controls.SetChildIndex(modeSwitch, 2);
      Color LegendaryOrange = Color.FromArgb(255, 170, 40), EpicPurple = Color.FromArgb(150, 90, 230);
      artSecList = NavSection("art_sec_sorts"); artNavFlow.Controls.Add(artSecList);
      artPotButton = ArtNavButton("sort_potential", "pot", LegendaryOrange);
      artObtButton = ArtNavButton("sort_obtained", "obtained", LegendaryOrange);
      artUpgradeButton = ArtNavButton("sort_upgrade", "upgrade", LegendaryOrange);
      ConfigureCountBadge(artUpgradeBadge, 5, 6, NormalActionBorder); artUpgradeBadge.Click += (s, e) => artUpgradeButton.PerformClick(); artUpgradeButton.Controls.Add(artUpgradeBadge); artUpgradeBadge.BringToFront();
      // fragments de noyau : meme pastille que les pierres de reevaluation des runes
      artCoreBadge.SetBounds(150, 5, 70, 32); artCoreBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right; artCoreBadge.Text = "x0"; artCoreBadge.BadgeColor = Teal; artCoreBadge.WideLayout = true; artCoreBadge.ContentAlignRight = true;
      artCoreBadge.Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
      var core = ArtRes("core_fragment"); if (core != null) artCoreBadge.IconImage = HighQualityScale(core, 28, 28);
      artCoreTip.SetToolTip(artCoreBadge, Loc.T("art_tip_core"));
      // plus de bouton Reappraisal : juste le stock de fragments de noyau (texte + pastille), non cliquable
      artCoreRow = new Panel { BackColor = Color.Transparent };
      artCoreRow.Paint += (s, e) => TextRenderer.DrawText(e.Graphics, Loc.T("art_core_label"), artCoreRow.Font, new Rectangle(12, 0, artCoreRow.Width - artCoreBadge.Width - 16, artCoreRow.Height), Color.FromArgb(205, 216, 228), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
      artCoreTip.SetToolTip(artCoreRow, Loc.T("art_tip_core"));
      artCoreRow.Controls.Add(artCoreBadge); artNavFlow.Controls.Add(artCoreRow);
      artSecTools = NavSection("art_sec_tools"); artNavFlow.Controls.Add(artSecTools);
      artNotesButton = NavItem(Loc.T("art_notes"), EpicPurple); artNotesButton.Click += (s, e) => ShowArtifactNotes(null); artNavFlow.Controls.Add(artNotesButton);
      artSecThresh = NavSection("nav_keep"); artNavFlow.Controls.Add(artSecThresh);
      artThreshButton = NavItem(ArtThreshText(), LegendaryOrange); artThreshButton.Click += (s, e) => ShowArtifactThreshold(); artNavFlow.Controls.Add(artThreshButton);
      artSelectedButton = artPotButton;
      BuildArtifactPanel();
      artWatch = new Timer { Interval = 2000 };
      artWatch.Tick += (s, e) => { if (!artifactMode || string.IsNullOrWhiteSpace(currentFile) || !File.Exists(currentFile)) return; string st = ArtStamp(); if (st != artWatchedStamp) RefreshArtifacts(); };
      artLiveTimer = new Timer { Interval = 350 };
      artLiveTimer.Tick += (s, e) => { artLiveTimer.Stop(); ApplyArtifactLiveChanges(); };
    }
    Button ArtNavButton(string key, string view, Color accent) {
      var b = NavItem(Loc.T(key), accent);
      b.Click += (s, e) => {
        if (currentTool != null) CloseTool(); artView = view; artSelectedButton = b;
        artSortKey = view == "obtained" ? "obtained" : view == "reapp" ? "reapp" : view == "upgrade" ? "conv" : "pot"; artSortDesc = true;
        PaintArtNav(); RenderArtifacts(); status.Text = Loc.T("art_status_" + view);
      };
      artNavFlow.Controls.Add(b);
      return b;
    }
    void PaintArtNav() { if (artNavFlow == null) return; foreach (Control c in artNavFlow.Controls) { var b = c as Button; if (b == null) continue; bool on = b == artSelectedButton || b == currentToolButton; b.BackColor = on ? NavActive : NavIdle; b.ForeColor = on ? Color.White : Color.FromArgb(205, 216, 228); b.Invalidate(); } }
    void SyncArtNavSizes() {
      if (artNavFlow == null || potButton == null) return;
      foreach (Control c in artNavFlow.Controls) {
        var b = c as Button;
        if (b != null) { b.Size = potButton.Size; b.Font = potButton.Font; b.Margin = potButton.Margin; b.Padding = potButton.Padding; continue; }
        if (c == artCoreRow) { c.Size = potButton.Size; c.Font = potButton.Font; c.Margin = potButton.Margin; artCoreBadge.Location = new Point(c.Width - artCoreBadge.Width - 6, Math.Max(0, (c.Height - artCoreBadge.Height) / 2)); c.Invalidate(); continue; }
        var l = c as Label; if (l != null && navSortLbl != null) { l.Size = navSortLbl.Size; l.Font = navSortLbl.Font; l.Margin = navSortLbl.Margin; }
      }
      UpdateArtBadges();
    }
    // Les boutons du menu font la meme largeur que la bascule : marge 8 px de chaque cote.
    const int NavSwitchPad = 8;
    void PaintModeSwitch(object sender, PaintEventArgs e) {
      var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(NavBg);
      int left = NavSwitchPad + 2, total = Math.Max(40, NavFullW - NavSwitchPad * 2 - 5), gap = 6, segW = (total - gap) / 2, h = modeSwitch.Height - 12;
      if (potButton != null && potButton.Width > 60) { left = potButton.Margin.Left + 2; total = potButton.Width - 5; segW = (total - gap) / 2; }
      for (int i = 0; i < 2; i++) {
        bool on = (i == 1) == artifactMode;
        var r = new Rectangle(left + i * (segW + gap), 6, i == 0 ? segW : total - segW - gap, h);
        Color fill = on ? NavActive : i == modeSwitchHot ? NavHover : NavIdle;
        Theme.Fill(g, r, 10, fill);
        Theme.Stroke(g, r, 10, on ? Color.FromArgb(160, Cyan) : Color.FromArgb(30, 42, 58), on ? 1.4f : 1f);
        if (on) Theme.Fill(g, new Rectangle(r.X + r.Width / 2 - 14, r.Bottom - 4, 28, 3), 1, Cyan);
        TextRenderer.DrawText(g, i == 0 ? Loc.T("mode_runes") : Loc.T("mode_artifacts"), new Font("Segoe UI Semibold", 9.5f), r, on ? Color.White : Color.FromArgb(170, 185, 200), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
      }
    }
    void SetArtifactMode(bool on) {
      if (artNavFlow == null || on == artifactMode) { if (modeSwitch != null) modeSwitch.Invalidate(); return; }
      if (currentTool != null) CloseTool();
      artifactMode = on;
      if (on) SyncArtNavSizes();
      navFlow.Visible = !on; artNavFlow.Visible = on;
      if (filterBar != null) filterBar.Visible = !on;
      artPanel.Visible = on;
      if (on) { artPanel.BringToFront(); artWatch.Start(); if (all != null) RefreshWorldBossSaleProtection(); if (artData != null && ArtStamp() == artWatchedStamp) { if (ArtifactEngine.ProtectionChanged()) ArtifactEngine.Reevaluate(artData); RenderArtifacts(); } else RefreshArtifacts(); PaintArtNav(); LayoutArtFilterBar(); StartArtifactLogScan(); status.Text = Loc.T("art_hint"); }
      else { artWatch.Stop(); PaintNavSelection(); ScheduleFitColumns(); }
      modeSwitch.Invalidate();
    }

    void ApplyArtifactLanguage() {
      if (artNavFlow == null) return;
      artSecList.Text = Loc.T("art_sec_sorts"); artSecTools.Text = Loc.T("art_sec_tools");
      artPotButton.Text = Loc.T("sort_potential"); artObtButton.Text = Loc.T("sort_obtained"); artUpgradeButton.Text = Loc.T("sort_upgrade");
      artCoreRow.Invalidate(); artCoreTip.SetToolTip(artCoreRow, Loc.T("art_tip_core")); artSecThresh.Text = Loc.T("nav_keep"); artThreshButton.Text = ArtThreshText(); artNotesButton.Text = Loc.T("art_notes"); artCoreTip.SetToolTip(artCoreBadge, Loc.T("art_tip_core"));
      var keys = new Dictionary<string,string> { { "Type", "art_col_type" }, { "Sub1", "art_col_sub1" }, { "Sub2", "art_col_sub2" }, { "Sub3", "art_col_sub3" }, { "Sub4", "art_col_sub4" }, { "Action", "art_col_action" }, { "PotValue", "art_col_best" }, { "Conv", "art_col_pot" }, { "Game", "col_game" } };
      foreach (DataGridViewColumn c in artGrid.Columns) { string k; if (keys.TryGetValue(c.Name, out k)) c.HeaderText = Loc.T(k); }
      FillArtCombos();
      SetCue(artSearch, Loc.T("art_search")); artSearchHint.Text = Loc.T("art_search");
      modeSwitch.Invalidate();
      if (artifactMode) RenderArtifacts();
    }

    // ---------------------------------------------------------------- barre de filtres (comme les runes)
    bool artFillingCombos;
    ComboBox ArtCombo() {
      var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = ComboBg, ForeColor = Color.White, Size = new Size(142, 32) };
      c.SelectedIndexChanged += (s, e) => { if (!artFillingCombos) RenderArtifacts(); };
      artFilterBar.Controls.Add(c);
      return c;
    }
    void FillCombo(ComboBox c, string[] keys, string allKey, Func<string,string> label) {
      int keep = Math.Max(0, c.SelectedIndex);
      c.BeginUpdate(); c.Items.Clear();
      foreach (var k in keys) c.Items.Add(k == null ? Loc.T(allKey) : label(k));
      c.EndUpdate(); c.SelectedIndex = keep < c.Items.Count ? keep : 0;
    }
    void FillArtCombos() {
      artFillingCombos = true;
      try {
        FillCombo(artTypeCombo, ArtTypeKeys, "art_f_all_types", k => k == "1" ? Loc.T("art_type_elem") : Loc.T("art_type_arch"));
        FillCombo(artKindCombo, ArtKindKeys, "art_f_all_kinds", KindName);
        FillCombo(artMainCombo, ArtMainKeys, "art_f_all_mains", k => k == "HP" ? Loc.T("art_main_hp") : k);
        FillCombo(artActionCombo, ArtActionKeys, "filter_all_actions", k => k);
      } finally { artFillingCombos = false; }
    }
    static string ComboKey(ComboBox c, string[] keys) { int i = c.SelectedIndex; return i > 0 && i < keys.Length ? keys[i] : null; }
    void LayoutArtFilterBar() {
      if (artFilterBar == null) return;
      int pad = 12, gap = 8, h = 32, x = pad, y = 10, maxRight = Math.Max(300, artFilterBar.ClientSize.Width - pad - (artCardButton == null ? 0 : 100));
      if (artCardButton != null) artCardButton.SetBounds(Math.Max(pad, artFilterBar.ClientSize.Width - pad - 92), 10, 92, 32);
      Action<Control, int> place = (c, w) => { if (x + w > maxRight && x > pad) { x = pad; y += h + gap; } c.SetBounds(x, y, w, h); x += w + gap; };
      place(artSearch, 220);
      foreach (var c in new[] { artTypeCombo, artKindCombo, artMainCombo, artActionCombo }) place(c, 142);
      var pref = artCounters.PreferredSize; place(artCounters, Math.Max(60, pref.Width + 8));
      int need = y + h + 10; if (Math.Abs(artFilterBar.Height - need) > 2) artFilterBar.Height = need;
    }

    // ---------------------------------------------------------------- liste
    void BuildArtifactPanel() {
      artPanel = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Visible = false };
      artFilterBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Panel, Padding = new Padding(12, 8, 12, 8) };
      artSearch = new TextBox { BackColor = Bg, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Font = Font };
      artSearch.HandleCreated += (s, e) => SetCue(artSearch, Loc.T("art_search"));
      artFilterBar.Controls.Add(artSearch);
      artSearchHint = new Label { Text = Loc.T("art_search"), AutoSize = false, BackColor = Bg, ForeColor = Color.FromArgb(130, 150, 165), TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.IBeam, Dock = DockStyle.Fill };
      artSearchHint.Click += (s, e) => artSearch.Focus();
      artSearch.Controls.Add(artSearchHint);
      artSearch.TextChanged += (s, e) => artSearchHint.Visible = artSearch.Text.Length == 0;
      var debounce = new Timer { Interval = 150 }; debounce.Tick += (s, e) => { debounce.Stop(); RenderArtifacts(); };
      artSearch.TextChanged += (s, e) => { debounce.Stop(); debounce.Start(); };
      artTypeCombo = ArtCombo(); artKindCombo = ArtCombo(); artMainCombo = ArtCombo(); artActionCombo = ArtCombo();
      FillArtCombos();
      artCounters = new Label { AutoSize = false, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI Semibold", 9.5f), TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent, UseCompatibleTextRendering = true };
      artFilterBar.Controls.Add(artCounters);
      artFilterBar.Resize += (s, e) => LayoutArtFilterBar();

      artGrid = new BufferedGrid { Dock = DockStyle.Fill, BackgroundColor = Bg, BorderStyle = BorderStyle.None, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, GridColor = Color.FromArgb(32, 46, 62), CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ShowCellToolTips = true };
      artGrid.RowTemplate.Height = 56;
      artGrid.EnableHeadersVisualStyles = false; artGrid.ColumnHeadersHeight = 38; artGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
      artGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(18, 34, 50), ForeColor = Color.FromArgb(190, 210, 228), Font = new Font("Segoe UI Semibold", ArtHeadSize), SelectionBackColor = Color.FromArgb(18, 34, 50), Alignment = DataGridViewContentAlignment.MiddleCenter };
      artGrid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Bg, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", ArtBodySize), SelectionBackColor = Color.FromArgb(26, 52, 72), SelectionForeColor = Color.White, Alignment = DataGridViewContentAlignment.MiddleCenter };
      artGrid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(10, 18, 29) };
      Action<string, string, int, string> col = (prop, key, w, sort) => { var c = new DataGridViewTextBoxColumn { DataPropertyName = prop, HeaderText = Loc.T(key), FillWeight = w, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.Programmatic, Tag = sort, Name = prop }; artGrid.Columns.Add(c); };
      col("Game", "col_game", 110, "game"); col("Type", "art_col_type", 64, "type");
      col("Sub1", "art_col_sub1", 148, null); col("Sub2", "art_col_sub2", 148, null); col("Sub3", "art_col_sub3", 148, null); col("Sub4", "art_col_sub4", 148, null);
      col("Action", "art_col_action", 60, "action"); col("PotValue", "art_col_best", 104, "pot"); col("Conv", "art_col_pot", 250, "conv");
      foreach (var n in new[] { "Sub1", "Sub2", "Sub3", "Sub4", "Conv" }) artGrid.Columns[n].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
      foreach (DataGridViewColumn c in artGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
      artGrid.Resize += (s, e) => FitArtColumns();
      artGrid.CellFormatting += ArtCellFormatting;
      artGrid.CellPainting += ArtCellPainting;
      artGrid.CellToolTipTextNeeded += ArtCellToolTip;
      artGrid.ColumnHeaderMouseClick += (s, e) => { var key = artGrid.Columns[e.ColumnIndex].Tag as string; if (key == null) return; if (artSortKey == key) artSortDesc = !artSortDesc; else { artSortKey = key; artSortDesc = key != "type" && key != "slot" && key != "main" && key != "game"; } RenderArtifacts(); };
      artGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowArtifactCandidates(ArtAt(e.RowIndex)); };
      artGrid.CellMouseClick += (s, e) => { if (e.Button != MouseButtons.Right || e.RowIndex < 0) return; artGrid.ClearSelection(); artGrid.Rows[e.RowIndex].Selected = true; var a = ArtAt(e.RowIndex); if (a == null) return; var m = new ContextMenuStrip { BackColor = Panel, ForeColor = Color.White, ShowImageMargin = false, Font = new Font("Segoe UI Semibold", 10) }; var i1 = new ToolStripMenuItem(Loc.T("art_menu_best")); i1.Click += (s2, e2) => ShowArtifactCandidates(a); m.Items.Add(i1); if (a.BestMonster != null) { var i2 = new ToolStripMenuItem(Loc.T("art_menu_notes", a.BestMonster.Name)); var bm = a.BestMonster; i2.Click += (s2, e2) => ShowArtifactNotes(bm); m.Items.Add(i2); } m.Show(Cursor.Position); };
      // Vue cartes (meme bouton et meme reglage que les runes)
      artCards = new ArtifactCardBoard { Dock = DockStyle.Fill, BackColor = Bg, Visible = runeCardMode, IconOf = a => ArtifactIcon(a, 76), FaceOf = a => a.UnitMaster > 0 ? WorldBossMonsterIcon(a.UnitMaster, "", "") : null, TitleOf = a => KindName(a.Kind) + "  •  " + Loc.T(a.Type == 1 ? "art_type_elem" : "art_type_arch"), ConvOf = a => a.ConvSource == null ? "" : "⇄ " + ConvLeft(a) + " → " + ConvRight(a) };
      artCards.Picked = a => ShowArtifactCandidates(a);
      artCardButton = new Button { Text = Loc.T(runeCardMode ? "list_view" : "card_view"), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(26, 70, 83), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9f), Cursor = Cursors.Hand, TabStop = false };
      artCardButton.FlatAppearance.BorderSize = 0;
      artCardButton.Click += (s, e) => { runeCardMode = !runeCardMode; ApplyRuneCardMode(); SaveEngineSettings(); };
      artFilterBar.Controls.Add(artCardButton);
      artGrid.Visible = !runeCardMode;
      artPanel.Controls.Add(artGrid); artPanel.Controls.Add(artCards); artPanel.Controls.Add(artFilterBar);
      centerPanel.Controls.Add(artPanel);
    }
    ArtifactRow ArtAt(int row) { var v = row >= 0 && row < artGrid.Rows.Count ? artGrid.Rows[row].DataBoundItem as ArtView : null; return v == null ? null : v.A; }

    void ArtCellFormatting(object sender, DataGridViewCellFormattingEventArgs e) {
      if (e.RowIndex < 0) return;
      var v = artGrid.Rows[e.RowIndex].DataBoundItem as ArtView; if (v == null) return;
      string name = artGrid.Columns[e.ColumnIndex].Name; var a = v.A;
      if (a.Action == "Sell") { e.CellStyle.BackColor = ArtSellBack; e.CellStyle.SelectionBackColor = ArtSellSel; }
      if (name == "Action") { e.CellStyle.Font = ArtBold(0); Color c = a.Action == "Sell" ? Color.FromArgb(255, 110, 110) : Color.FromArgb(22, 210, 119); e.CellStyle.ForeColor = c; e.CellStyle.SelectionForeColor = c; }
      else if (name == "PotValue") { e.CellStyle.ForeColor = Color.FromArgb(238, 214, 166); e.CellStyle.Font = ArtBold(0.5f); }
      else if (name == "Game") { e.CellStyle.ForeColor = Color.FromArgb(166, 182, 200); }
    }
    void ArtCellToolTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e) {
      if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
      var a = ArtAt(e.RowIndex); if (a == null) return;
      string name = artGrid.Columns[e.ColumnIndex].Name;
      if (name == "Type") e.ToolTipText = KindName(a.Kind) + " • " + Loc.T("quality_" + ArtifactRow.RankKey(a.NaturalRank > 0 ? a.NaturalRank : a.Rank)) + " • " + (a.Main == "HP" ? Loc.T("art_main_hp") : a.Main) + " " + a.MainValue.ToString("0", CultureInfo.InvariantCulture) + (a.Equipped ? "\n" + Loc.T("art_worn_by", a.EquippedOn) : "");
      else if (name == "Conv" && a.ConvSource == null && a.BestMonster != null) e.ToolTipText = Loc.T("art_conv_max_tip", a.BestMon);
      else if (name == "Conv" && a.ConvSource != null) e.ToolTipText = Loc.T("art_conv_tip", a.ConvSource.Text, ArtifactEngine.EffectName(a.ConvTarget) + " " + ArtifactEngine.Fmt(a.ConvMin) + "–" + ArtifactEngine.Fmt(a.ConvMax) + "% (" + Loc.T("art_conv_avg", ArtifactEngine.Fmt(a.ConvValue)) + ")", Num(a.ConvPotential), a.ConvInStock ? Loc.T("art_conv_stock") : "") + "\n" + Loc.T("art_conv_stone", Loc.T("quality_" + ArtifactRow.RankKey(a.ConvStoneRank)) + (a.ConvInStock ? "" : " — " + Loc.T("art_conv_nostock"))) + "\n" + Loc.T(a.ConvSure ? "art_conv_sure" : "art_conv_likely");
      else if (name.StartsWith("Sub")) { int i = name[3] - '1'; if (i < a.Subs.Count) e.ToolTipText = a.Subs[i].Text; }
      else if (name == "Action" && a.Protect.Length > 0) e.ToolTipText = (a.Protect == "deck" && string.IsNullOrEmpty(a.EquippedOn) ? Loc.T("art_keep_deck_saved") : Loc.T(a.Protect == "deck" ? "art_keep_deck_tip" : "art_keep_wb_tip", a.EquippedOn));
    }
    void ArtCellPainting(object sender, DataGridViewCellPaintingEventArgs e) {
      if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
      string name = artGrid.Columns[e.ColumnIndex].Name;
      if (name != "Type" && name != "Conv") return;
      var a = ArtAt(e.RowIndex); if (a == null) return;
      e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
      var g = e.Graphics; var r = e.CellBounds; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.AntiAlias;
      var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
      if (name == "Type") {
        // icone de l'artefact ; s'il est equipe, visage du monstre en bas a droite (comme les runes)
        int icon = Math.Min(50, r.Height - 4); var box = new Rectangle(r.X + Math.Max(2, (r.Width - icon - 8) / 2), r.Y + (r.Height - icon) / 2, icon, icon);
        g.DrawImage(ArtifactIcon(a, box.Width), box);   // icone a la taille exacte : un seul redimensionnement (net)
        if (a.Equipped && a.UnitMaster > 0) {
          var face = WorldBossMonsterIcon(a.UnitMaster, a.EquippedOn, "");
          if (face != null) { var fr = new Rectangle(box.Right - 18, box.Bottom - 22, 25, 25); g.DrawImage(face, fr); using (var p = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f)) g.DrawRectangle(p, fr); }
        }
      } else {
        if (a.ConvSource == null) {
          // aucune conversion ne fait mieux pour le meilleur monstre : l'artefact est deja au maximum
          if (a.BestMonster != null) TextRenderer.DrawText(g, Loc.T("art_conv_max"), ArtBold(0), r, Color.FromArgb(60, 225, 130), flags | TextFormatFlags.HorizontalCenter);
          else TextRenderer.DrawText(g, "—", e.CellStyle.Font, r, Color.FromArgb(110, 125, 140), flags | TextFormatFlags.HorizontalCenter);
        }
        else {
          // valeur apres conversion, puis "⇄ source → cible" (meme dessin que la gemme conseillee des runes)
          int x = r.X + 6, y = r.Y, h = r.Height;
          Func<string, Font, int> W = (t, f) => TextRenderer.MeasureText(g, t, f, new Size(int.MaxValue, h), flags & ~TextFormatFlags.EndEllipsis).Width;
          // le potentiel apres conversion est dans la colonne Potential Value
          string left = ConvLeft(a), right = ConvRight(a);
          int partStart = x;
          // comme la gemme conseillee des runes : source verte (couleur de qualite si deja convertie), cible selon l'ecart
          // avec la stat actuelle : orange = gain sur meme au jet mini, violet = gain au jet moyen
          Color leftC = a.ConvSource.Converted ? ArtRollColor(a.ConvSource) : Color.FromArgb(45, 210, 115);
          Color rightC = StoneColor(a.ConvStoneRank);
          var parts = new[] { Tuple.Create("⇄ ", Color.FromArgb(255, 92, 145)), Tuple.Create(left, leftC), Tuple.Create(" → ", Color.FromArgb(236, 228, 210)), Tuple.Create(right, rightC) };
          int end = x;
          foreach (var p in parts) { if (x >= r.Right - 4) break; TextRenderer.DrawText(g, p.Item1, e.CellStyle.Font, new Rectangle(x, y, Math.Max(1, r.Right - 4 - x), h), p.Item2, flags); x += W(p.Item1, e.CellStyle.Font); end = Math.Min(x, r.Right - 4); }
          if (a.ConvInStock) using (var pen = new Pen(Color.FromArgb(239, 68, 68), 1.5f)) g.DrawRectangle(pen, new Rectangle(partStart - 3, r.Y + 7, Math.Max(10, end - partStart + 6), r.Height - 14));
        }
      }
      e.Handled = true;
    }

    // qualite du jet d'une sous-stat dans son ecart : orange = jet maxi, violet = au-dessus de la moyenne, bleu = en dessous
    // couleur de rarete de la pierre de conversion (comme les gemmes des runes) : legendaire orange, heros violet, rare bleu
    // Polices de la grille : la plus grande qui laisse tout le texte tenir dans sa cellule (voir FitArtColumns).
    const float ArtBodyMax = 11f, ArtBodyMin = 9f;
    float ArtBodySize = ArtBodyMax; float ArtHeadSize { get { return ArtBodySize - 0.5f; } }
    readonly Dictionary<float,Font> artBoldCache = new Dictionary<float,Font>();
    Font ArtBold(float plus) { float k = ArtBodySize + plus; Font f; if (!artBoldCache.TryGetValue(k, out f)) artBoldCache[k] = f = new Font("Segoe UI Semibold", k); return f; }
    static string ConvLeft(ArtifactRow a) { return a.ConvSource.Name + " " + ArtifactEngine.Fmt(a.ConvSource.Value) + "%"; }
    static string ConvRight(ArtifactRow a) { return ArtifactEngine.EffectName(a.ConvTarget) + " " + ArtifactEngine.Fmt(a.ConvMin) + "–" + ArtifactEngine.Fmt(a.ConvMax) + "%"; }
    // Largeur de chaque colonne mesuree sur son contenu (comme la grille des runes) ; si tout ne tient pas,
    // la police descend par pas de 0,5 jusqu'a ce que ca tienne (11 pt maxi, 9 pt mini).
    bool artFitting;
    void FitArtColumns() {
      if (artFitting || artGrid == null || artGrid.IsDisposed || artGrid.Columns.Count == 0 || artGrid.ClientSize.Width < 200) return;
      artFitting = true;
      try {
        int avail = artGrid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
        var rows = new List<ArtView>(); var src = artGrid.DataSource as List<ArtView>;
        if (src != null) { int first = Math.Max(0, artGrid.FirstDisplayedScrollingRowIndex); int lim = 40; try { lim = Math.Max(40, artGrid.DisplayedRowCount(false) + 12); } catch { } for (int i = 0; i < src.Count && rows.Count < lim; i++) rows.Add(src[(first + i) % src.Count]); }
        int[] w = null; float size = ArtBodyMax;
        for (; size >= ArtBodyMin; size -= 0.5f) {
          w = MeasureArtColumns(rows, size);
          if (w.Sum() <= avail) break;
        }
        if (size < ArtBodyMin) size = ArtBodyMin;
        if (size != ArtBodySize) {
          ArtBodySize = size;
          artGrid.DefaultCellStyle.Font = new Font("Segoe UI", size);
          artGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", ArtHeadSize);
        }
        int spare = avail - w.Sum();
        var grow = new[] { "Sub1", "Sub2", "Sub3", "Sub4", "Conv" };
        for (int c = 0; c < artGrid.Columns.Count; c++) {
          int add = spare > 0 && Array.IndexOf(grow, artGrid.Columns[c].Name) >= 0 ? spare / grow.Length : 0;
          artGrid.Columns[c].Width = w[c] + add;
        }
      } finally { artFitting = false; }
    }
    int[] MeasureArtColumns(List<ArtView> rows, float size) {
      using (var body = new Font("Segoe UI", size)) using (var bold = new Font("Segoe UI Semibold", size)) using (var boldPlus = new Font("Segoe UI Semibold", size + 0.5f)) using (var head = new Font("Segoe UI Semibold", size - 0.5f)) {
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        Func<string, Font, int> W = (t, f) => string.IsNullOrEmpty(t) ? 0 : TextRenderer.MeasureText(t, f, new Size(int.MaxValue, 40), flags).Width;
        var res = new int[artGrid.Columns.Count];
        for (int c = 0; c < artGrid.Columns.Count; c++) {
          var col = artGrid.Columns[c]; string n = col.Name;
          int m = W(col.HeaderText, head) + 22;   // + fleche de tri
          if (n == "Type") { res[c] = Math.Max(m, 74); continue; }
          foreach (var v in rows) {
            int x;
            switch (n) {
              case "Game": x = W(v.Game, body); break;
              case "Sub1": x = W(v.Sub1, body); break; case "Sub2": x = W(v.Sub2, body); break;
              case "Sub3": x = W(v.Sub3, body); break; case "Sub4": x = W(v.Sub4, body); break;
              case "Action": x = W(v.Action, bold); break;
              case "PotValue": x = W(v.PotValue, boldPlus); break;
              case "Conv": x = v.A.ConvSource == null ? W(Loc.T("art_conv_max"), bold) : W("⇄ ", body) + W(ConvLeft(v.A), body) + W(" → ", body) + W(ConvRight(v.A), body); break;
              default: x = 0; break;
            }
            m = Math.Max(m, x + 16);
          }
          res[c] = m;
        }
        return res;
      }
    }
    static Color StoneColor(int rank) { return rank >= 5 ? Color.FromArgb(255, 126, 20) : rank == 4 ? Color.FromArgb(183, 58, 255) : Color.FromArgb(52, 160, 255); }
    static Color ArtRollColor(ArtifactSub s) {
      var rg = ArtifactEngine.RangeOf(s.Id); int n = ArtifactEngine.JetsOf(s); double lo = n * rg[0], hi = n * rg[1];
      if (s.Value >= hi - 0.0001) return Color.FromArgb(255, 126, 20);
      if (s.Value >= (lo + hi) / 2 - 0.0001) return Color.FromArgb(183, 58, 255);
      return Color.FromArgb(52, 160, 255);
    }
    string ArtStamp() { try { var fi = new FileInfo(currentFile); return fi.FullName + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; } catch { return ""; } }
    void RefreshArtifacts() {
      if (string.IsNullOrWhiteSpace(currentFile) || !File.Exists(currentFile)) { artData = null; artCounters.Text = Loc.T("import_first"); artGrid.DataSource = null; LayoutArtFilterBar(); return; }
      try {
        UseWaitCursor = true;
        using (Perf.T("ARTEFACTS: analyse")) artData = ArtifactEngine.Analyze(currentFile, CatalogPath);
        artWatchedStamp = ArtStamp();
      } catch (Exception ex) { artCounters.Text = Loc.T("art_fail", ex.Message); artData = null; LayoutArtFilterBar(); }
      finally { UseWaitCursor = false; }
      RenderArtifacts();
    }
    bool ArtMatches(ArtifactRow a) {
      string t = ComboKey(artTypeCombo, ArtTypeKeys), k = ComboKey(artKindCombo, ArtKindKeys), m = ComboKey(artMainCombo, ArtMainKeys), act = ComboKey(artActionCombo, ArtActionKeys);
      if (t != null && a.Type.ToString() != t) return false;
      if (k != null && a.Kind != k && !a.Intangible) return false;   // un intangible va a tous les elements / types
      if (m != null && a.Main != m) return false;
      if (act != null && a.Action != act) return false;
      string q = artSearch.Text.Trim();
      if (q.Length > 0) {
        bool hit = a.EquippedOn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || a.BestMon.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || KindName(a.Kind).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || a.Subs.Any(s => s.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        if (!hit) return false;
      }
      return true;
    }
    bool ArtInView(ArtifactRow a, string view) {
      switch (view) {
        // amelioration disponible : une conversion conseillee dont la pierre est en stock (comme les gemmes des runes)
        case "upgrade": return a.ConvSource != null && a.ConvInStock;
        // reevaluation (fragments de noyau) : +15 a vendre pour ses sous-stats, mais dont la base (type/element +
        // stat principale) est voulue par au moins un monstre -> refaire les sous-stats vaut le coup
        case "reapp": return a.Level >= 15 && a.Action == "Sell" && a.Demand > 0;
        default: return true;
      }
    }
    void RenderArtifacts() {
      if (artGrid == null) return;
      if (artData == null) { artGrid.DataSource = null; UpdateArtBadges(); return; }
      var rows = artData.Artifacts.Where(a => ArtInView(a, artView) && ArtMatches(a));
      Func<ArtifactRow,IComparable> key;
      switch (artSortKey) {
        case "type": key = a => a.Type * 10 + Array.IndexOf(ArtKindKeys, a.Kind); break;
        case "slot": key = a => a.Equipped ? a.EquippedOn : "~"; break;
        case "obtained": key = a => a.Id; break;
        // legendaires d'abord, puis la base la plus demandee, puis les plus mauvaises sous-stats
        case "reapp": key = a => (a.NaturalRank > 0 ? a.NaturalRank : a.Rank) * 1000000.0 + a.Demand * 1000.0 + (500 - (double.IsNaN(a.PotMax) ? 0 : a.PotMax)); break;
        case "game": key = a => a.GameIndex; break;
        case "action": key = a => a.Action == "Keep" ? 1 : 0; break;
        case "conv": key = a => !double.IsNaN(a.ConvPotential) ? a.ConvPotential : a.BestMonster != null && !double.IsNaN(a.BestScore) ? a.BestScore : -99; break;
        default: key = a => double.IsNaN(a.PotMax) ? -99 : a.PotMax; break;
      }
      var list = (artSortDesc ? rows.OrderByDescending(key) : rows.OrderBy(key)).ThenByDescending(a => double.IsNaN(a.PotMax) ? -99 : a.PotMax).Select(a => new ArtView {
        A = a,
        Type = KindName(a.Kind),
        Sub1 = a.SubText(0), Sub2 = a.SubText(1), Sub3 = a.SubText(2), Sub4 = a.SubText(3),
        Action = a.Protect == "deck" ? Loc.T("art_keep_deck") : a.Protect == "wb" ? Loc.T("art_keep_wb") : a.Action, PotValue = Num(a.PotMax), Conv = a.ConvSource == null ? "" : Num(a.ConvPotential),
        Game = a.GameIndex < 0 ? "" : string.Format(CultureInfo.InvariantCulture, Loc.T("game_spot"), a.GameIndex / 13 + 1, a.GameIndex % 13 + 1)
      }).ToList();
      int first = artGrid.FirstDisplayedScrollingRowIndex;
      artGrid.DataSource = list;
      if (artCards != null) artCards.SetRows(list.Select(v => v.A).ToList());
      if (first > 0 && first < list.Count) try { artGrid.FirstDisplayedScrollingRowIndex = first; } catch { }
      FitArtColumns();
      foreach (DataGridViewColumn c in artGrid.Columns) c.HeaderCell.SortGlyphDirection = (c.Tag as string) == artSortKey ? (artSortDesc ? SortOrder.Descending : SortOrder.Ascending) : SortOrder.None;
      artCounters.Text = Loc.T("art_counters", artData.Artifacts.Count.ToString("N0"), artData.Artifacts.Count(x => x.Action == "Keep").ToString("N0"), artData.Artifacts.Count(x => x.Action == "Sell").ToString("N0"), list.Count.ToString("N0"));
      LayoutArtFilterBar();
      UpdateArtBadges();
    }
    void UpdateArtBadges() {
      if (artData == null) return;
      int up = artData.Artifacts.Count(a => ArtInView(a, "upgrade"));
      artUpgradeBadge.Text = up.ToString(); artUpgradeBadge.Visible = up > 0;
      // pastille a droite du bouton (comme cote runes), le texte garde sa place a gauche
      artUpgradeBadge.Location = new Point(artUpgradeButton.Width - artUpgradeBadge.Width - 4, Math.Max(0, (artUpgradeButton.Height - artUpgradeBadge.Height) / 2));
      var pad = up > 0 ? new Padding(12, 0, 48, 0) : new Padding(12, 0, 12, 0); if (artUpgradeButton.Padding != pad) artUpgradeButton.Padding = pad;
      artUpgradeBadge.BringToFront(); artUpgradeBadge.Invalidate();
      artCoreBadge.Text = "x" + ArtifactEngine.CoreFragments; artCoreBadge.Invalidate();
    }

    // ---------------------------------------------------------------- temps reel (log SWEX)
    bool ArtNeedsState(string line) { return line.IndexOf("\"pri_effect\"", StringComparison.Ordinal) >= 0 || line.IndexOf("\"artifacts\"", StringComparison.Ordinal) >= 0; }
    void ArtLiveRequest(string line) { try { if (ArtifactLive.OnRequest(line)) PrepareArtifactSale(); } catch { } }
    // Vente d'artefacts : avant que le jeu confirme, on note ceux qui etaient en Keep (vente par erreur).
    List<ArtifactRow> artPendingMistake;
    void PrepareArtifactSale() {
      artPendingMistake = null;
      var ids = new HashSet<long>(ArtifactLive.PendingSellIds); if (ids.Count == 0) return;
      if (string.IsNullOrWhiteSpace(currentFile) || !File.Exists(currentFile)) return;
      if (ArtifactEngine.EnsureState(currentFile, CatalogPath)) artData = null;
      var res = artData ?? ArtifactEngine.Analyze(currentFile, CatalogPath);
      if (res == null) return;
      var hit = res.Artifacts.Where(a => ids.Contains(a.Id) && a.Action == "Keep").ToList();
      if (hit.Count > 0) artPendingMistake = hit;
    }
    // Pages fermees automatiquement : rachat des objets vendus par erreur, ou choix confirme dans le jeu.
    readonly List<KeyValuePair<Form, HashSet<long>>> soldForms = new List<KeyValuePair<Form, HashSet<long>>>();
    readonly Dictionary<Form, Action<HashSet<long>>> soldRefresh = new Dictionary<Form, Action<HashSet<long>>>();
    void TrackSoldForm(Form f, IEnumerable<long> ids, Action<HashSet<long>> refresh) {
      soldForms.Add(new KeyValuePair<Form, HashSet<long>>(f, new HashSet<long>(ids)));
      if (refresh != null) soldRefresh[f] = refresh;
      f.FormClosed += (s, e) => { soldForms.RemoveAll(k => k.Key == f); soldRefresh.Remove(f); };
    }
    void SoldBoughtBack(long id) {
      foreach (var kv in soldForms.ToList()) {
        if (!kv.Value.Remove(id) || kv.Key.IsDisposed) continue;
        if (kv.Value.Count == 0) kv.Key.Close();
        else { Action<HashSet<long>> r; if (soldRefresh.TryGetValue(kv.Key, out r)) r(kv.Value); }
      }
    }
    void LiveCloseChecks(string line) {
      if (line.IndexOf("\"ret_code\":0", StringComparison.Ordinal) < 0) return;
      try {
        if (line.IndexOf("\"command\":\"ConfirmArtifactConversion\"", StringComparison.Ordinal) >= 0) { if (artReappForm != null && !artReappForm.IsDisposed) artReappForm.Close(); return; }
        if (line.IndexOf("\"command\":\"ConfirmRune\"", StringComparison.Ordinal) >= 0) { if (reappDecisionForm != null && !reappDecisionForm.IsDisposed) reappDecisionForm.Close(); return; }
        if (line.IndexOf("\"command\":\"confirmRefineRune\"", StringComparison.Ordinal) >= 0) { if (refineDecisionForm != null && !refineDecisionForm.IsDisposed) refineDecisionForm.Close(); return; }
        if (soldForms.Count == 0 || line.IndexOf("epurchase", StringComparison.OrdinalIgnoreCase) < 0) return;
        var root = ArtifactEngine.Js().DeserializeObject(line) as Dictionary<string, object>; if (root == null) return;
        string cmd = Convert.ToString(root.ContainsKey("command") ? root["command"] : "");
        if (cmd.IndexOf("epurchase", StringComparison.OrdinalIgnoreCase) < 0 || cmd.StartsWith("get", StringComparison.OrdinalIgnoreCase)) return;
        var ids = new List<long>(); CollectBoughtIds(root, 0, ids);
        foreach (long id in ids) SoldBoughtBack(id);
      } catch { }
    }
    static void CollectBoughtIds(object o, int depth, List<long> ids) {
      if (depth > 8) return;
      var d = o as Dictionary<string, object>;
      if (d != null) {
        object v;
        if (d.TryGetValue("rune_id", out v) && d.ContainsKey("sec_eff")) { try { ids.Add(Convert.ToInt64(v)); } catch { } return; }
        if (ArtifactEngine.IsArtifactDict(d) && d.TryGetValue("rid", out v)) { try { ids.Add(Convert.ToInt64(v)); } catch { } return; }
        foreach (var kv in d) CollectBoughtIds(kv.Value, depth + 1, ids);
        return;
      }
      var arr = o as object[]; if (arr == null) { var al = o as System.Collections.ArrayList; if (al != null) arr = al.ToArray(); }
      if (arr != null) foreach (var x in arr) CollectBoughtIds(x, depth + 1, ids);
    }
    void ShowArtifactMistakenSale(List<ArtifactRow> rows) {
      if (rows == null) return;
      rows = rows.Where(a => a != null).ToList(); if (rows.Count == 0) return;
      const int cw = ArtifactCardBoard.CardW, ch = ArtifactCardBoard.CardH, gap = ArtifactCardBoard.Gap, pad = ArtifactCardBoard.Pad;
      int cols = Math.Min(3, rows.Count), lines = (rows.Count + cols - 1) / cols;
      int maxLines = Math.Max(1, Math.Min(lines, (Screen.PrimaryScreen.WorkingArea.Height - 200) / (ch + gap)));
      bool scroll = lines > maxLines;
      int boardW = pad * 2 + cols * cw + (cols - 1) * gap + (scroll ? SystemInformation.VerticalScrollBarWidth : 0);
      int boardH = pad * 2 + maxLines * ch + (maxLines - 1) * gap;
      var f = new Form { Text = Loc.T("sold_mistake_title"), StartPosition = FormStartPosition.Manual, TopMost = true, BackColor = Color.FromArgb(7, 18, 30), ForeColor = Color.White, FormBorderStyle = FormBorderStyle.FixedToolWindow, ShowInTaskbar = false };
      f.ClientSize = new Size(Math.Max(420, boardW), 52 + boardH + 50);
      var area = Screen.PrimaryScreen.WorkingArea; f.Location = new Point(Math.Max(area.Left, area.Right - f.Width - 20), area.Top + 20);
      var title = new Label { ForeColor = Color.FromArgb(255, 120, 110), Font = new Font("Segoe UI", 14, FontStyle.Bold), AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Top, Height = 52 };
      var cards = new ArtifactCardBoard { Location = new Point((f.ClientSize.Width - boardW) / 2, 52), Size = new Size(boardW, boardH), BackColor = Color.FromArgb(7, 18, 30), IconOf = a => ArtifactIcon(a, 76), FaceOf = a => a.UnitMaster > 0 ? WorldBossMonsterIcon(a.UnitMaster, "", "") : null, TitleOf = a => KindName(a.Kind) + "  •  " + Loc.T(a.Type == 1 ? "art_type_elem" : "art_type_arch") };
      Action<HashSet<long>> fill = keep => {
        var shown = rows.Where(a => keep == null || keep.Contains(a.Id)).ToList();
        title.Text = shown.Count == 1 ? Loc.T("art_sold_mistake_one") : Loc.T("art_sold_mistake_many", shown.Count);
        cards.SetRows(shown);
      };
      fill(null);
      var close = new Button { Text = Loc.T("close"), Size = new Size(120, 30), Location = new Point(f.ClientSize.Width - 136, f.ClientSize.Height - 42), BackColor = Color.FromArgb(180, 45, 65), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
      close.Click += (s, e) => f.Close();
      f.Controls.Add(cards); f.Controls.Add(close); f.Controls.Add(title);
      TrackSoldForm(f, rows.Select(a => a.Id), fill);
      f.Show(this);
    }
    void ArtLiveResponse(string line) {
      try {
        if (ArtNeedsState(line) && !string.IsNullOrWhiteSpace(currentFile) && File.Exists(currentFile) && ArtifactEngine.EnsureState(currentFile, CatalogPath)) { artData = null; artLiveFlags |= 1; }
        int r = ArtifactLive.OnResponse(line);
        if ((r & 4) != 0) { r &= ~4; ShowArtifactReappraisal(); }
        if ((r & 8) != 0) { r &= ~8; var m = artPendingMistake; artPendingMistake = null; if (m != null) ShowArtifactMistakenSale(m); }
        if (r != 0 || artLiveFlags != 0) { artLiveFlags |= r; if (artLiveTimer != null) { artLiveTimer.Stop(); artLiveTimer.Start(); } }
      } catch { }
    }
    // Reevaluation avec fragments de noyau : quel jet garder (meme principe que les runes).
    Form artReappForm;
    void ShowArtifactReappraisal() {
      var cand = ArtifactLive.PendingReappraisal; ArtifactLive.PendingReappraisal = null;
      if (cand == null || string.IsNullOrWhiteSpace(currentFile) || !File.Exists(currentFile)) return;
      ArtifactEngine.Reappraisal c;
      try { var res = artData ?? ArtifactEngine.Analyze(currentFile, CatalogPath); c = ArtifactEngine.CompareReappraisal(res, cand); } catch { return; }
      if (c == null) return;
      if (artReappForm != null && !artReappForm.IsDisposed) artReappForm.Close();
      var f = new Form { Text = Loc.T("art_reapp_title"), Size = new Size(600, 360), StartPosition = FormStartPosition.Manual, TopMost = true, BackColor = Color.FromArgb(7, 18, 30), ForeColor = Color.White, FormBorderStyle = FormBorderStyle.FixedToolWindow, ShowInTaskbar = false };
      artReappForm = f; f.FormClosed += (s, e) => { if (artReappForm == f) artReappForm = null; };
      var area = Screen.PrimaryScreen.WorkingArea; f.Location = new Point(area.Right - f.Width - 20, area.Top + 20);
      bool take = c.TakeAfter;
      Color vc = take ? Color.FromArgb(30, 235, 155) : Color.FromArgb(255, 190, 60);
      f.Controls.Add(new Label { Text = Loc.T(take ? "art_take_new" : "art_keep_current"), ForeColor = vc, Font = new Font("Segoe UI", 17, FontStyle.Bold), AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Top, Height = 52 });
      Func<ArtifactRow, string, bool, Label> side = (a, head, win) => {
        var sb = new System.Text.StringBuilder();
        sb.Append(head).Append("\r\n");
        sb.Append("Potential  ").Append(double.IsNaN(a.KeepValue) ? "—" : a.KeepValue.ToString("0.00", CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append(Loc.T("art_reapp_best", string.IsNullOrEmpty(a.BestMon) ? "—" : a.BestMon)).Append("\r\n");
        if (a.Equipped && !double.IsNaN(a.CurrentScore)) sb.Append(Loc.T("art_reapp_worn", a.EquippedOn, a.CurrentScore.ToString("0.00", CultureInfo.InvariantCulture))).Append("\r\n");
        sb.Append("\r\n");
        foreach (var s in a.Subs) sb.Append(s.Text).Append("\r\n");
        return new Label { Text = sb.ToString(), Font = new Font("Segoe UI", 10), AutoSize = false, Size = new Size(275, 215), Padding = new Padding(8), BackColor = win ? Color.FromArgb(16, 44, 52) : Color.FromArgb(13, 30, 45) };
      };
      var before = side(c.Before, Loc.T("art_before"), !take); before.Location = new Point(14, 62);
      var after = side(c.After, Loc.T("art_after"), take); after.Location = new Point(299, 62);
      var close = new Button { Text = Loc.T("close"), Location = new Point(454, 286), Size = new Size(120, 30), BackColor = Color.FromArgb(180, 45, 65), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
      close.Click += (s, e) => f.Close();
      f.Controls.Add(before); f.Controls.Add(after); f.Controls.Add(close);
      f.Show(this);
      status.Text = Loc.T("art_reapp_status");
    }
    void ApplyArtifactLiveChanges() {
      int flags = artLiveFlags; artLiveFlags = 0;
      if (flags == 0) return;
      if (!artifactMode) { artData = null; return; }
      try { artData = ArtifactEngine.Analyze(currentFile, CatalogPath); } catch { return; }
      RenderArtifacts();
      status.Text = (flags & 2) != 0 ? Loc.T("art_game_saved") : Loc.T("art_live_updated");
      if (artNotesRefresh != null) artNotesRefresh();
    }
    // Stats en jeu deja consultees : lecture unique du log en arriere-plan (puis seulement la suite).
    void StartArtifactLogScan() {
      if (artScanStarted || string.IsNullOrWhiteSpace(liveLogPath) || !File.Exists(liveLogPath)) return;
      artScanStarted = true; string path = liveLogPath;
      var th = new System.Threading.Thread(() => {
        var found = ArtifactLive.ScanLogForStats(path);
        try {
          BeginInvoke(new Action(() => {
            int n = 0; foreach (var kv in found) if (ArtifactEngine.CaptureGameStats(kv.Key, kv.Value)) n++;
            ArtifactEngine.SaveGameStats();
            if (n > 0) { if (artData != null) { ArtifactEngine.Reevaluate(artData); RenderArtifacts(); } status.Text = Loc.T("art_scan_done", n); if (artNotesRefresh != null) artNotesRefresh(); }
          }));
        } catch { }
      }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
      th.Start();
    }

    // ---------------------------------------------------------------- meilleurs monstres pour un artefact
    void ApplyArtCardMode() {
      if (artCards == null || artGrid == null) return;
      bool wasHidden = !artGrid.Visible;
      artCards.Visible = runeCardMode; artGrid.Visible = !runeCardMode;
      if (artCardButton != null) artCardButton.Text = Loc.T(runeCardMode ? "list_view" : "card_view");
      if (runeCardMode) artCards.Invalidate(); else if (wasHidden) FitArtColumns();
    }
    void ShowArtifactCandidates(ArtifactRow a) {
      if (a == null || artData == null) return;
      var f = new Form { Text = Loc.T("art_best_title"), BackColor = Bg, ForeColor = Color.White };
      var top = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Panel };
      var pic = new PictureBox { Image = ArtifactIcon(a, 64), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(12, 10, 64, 64), BackColor = Panel };
      var txt = new Label { Location = new Point(86, 8), AutoSize = true, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 10),
        Text = KindName(a.Kind) + " • " + Loc.T("quality_" + ArtifactRow.RankKey(a.Rank)) + " • " + (a.Main == "HP" ? Loc.T("art_main_hp") : a.Main) + "\n" + string.Join("   ", a.Subs.Select(s => s.Text)) + (a.Equipped ? "\n" + Loc.T("art_worn_by", a.EquippedOn) : "") };
      top.Controls.Add(pic); top.Controls.Add(txt);
      var g = new BufferedGrid { Dock = DockStyle.Fill, BackgroundColor = Bg, BorderStyle = BorderStyle.None, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, GridColor = Color.FromArgb(32, 46, 62) };
      g.EnableHeadersVisualStyles = false; g.ColumnHeadersHeight = 34; g.RowTemplate.Height = 36;
      g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(18, 34, 50), ForeColor = Color.FromArgb(190, 210, 228), Font = new Font("Segoe UI Semibold", 9), SelectionBackColor = Color.FromArgb(18, 34, 50) };
      g.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Bg, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 9.5f), SelectionBackColor = Color.FromArgb(26, 52, 72), SelectionForeColor = Color.White, Alignment = DataGridViewContentAlignment.MiddleCenter };
      Action<string, string, int> col = (p, h, w) => g.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = p, HeaderText = h, FillWeight = w, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, Name = p });
      col("Monster", Loc.T("art_c_monster"), 160); col("Source", Loc.T("art_c_source"), 70); col("Score", Loc.T("art_col_best"), 70); col("Current", Loc.T("art_c_current"), 90); col("Gain", Loc.T("art_col_gain"), 60); col("Note", "", 110);
      var cands = ArtifactEngine.Candidates(artData, a).Take(40).ToList();
      var rows = cands.Select(c => new { Monster = c.Monster.Name, Source = SourceName(c.Monster.Source), Score = Num(c.Score), Current = Num(c.Current), Gain = (c.Gain >= 0 ? "+" : "") + Num(c.Gain), Note = c.Owner ? Loc.T("art_c_owner") : c.Useful ? Loc.T("art_c_upgrade") : "" }).ToList();
      g.DataSource = rows;
      g.CellFormatting += (s, e) => { if (e.RowIndex < 0 || e.RowIndex >= rows.Count) return; var r = rows[e.RowIndex]; string n = g.Columns[e.ColumnIndex].Name; if (n == "Gain") e.CellStyle.ForeColor = r.Gain.StartsWith("+") && r.Gain != "+0.00" ? Color.FromArgb(80, 225, 160) : Color.FromArgb(150, 160, 175); if (n == "Note") e.CellStyle.ForeColor = Color.FromArgb(255, 176, 60); if (n == "Score") e.CellStyle.ForeColor = Color.FromArgb(238, 214, 166); if (n == "Source") e.CellStyle.ForeColor = SourceColor(cands[e.RowIndex].Monster.Source); };
      g.CellPainting += (s, e) => {
        if (e.RowIndex < 0 || e.RowIndex >= cands.Count || g.Columns[e.ColumnIndex].Name != "Monster") return;
        e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
        var m = cands[e.RowIndex].Monster; var face = WorldBossMonsterIcon(m.MasterId, m.Name, ""); var r = e.CellBounds; int ic = r.Height - 6;
        if (face != null) { e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic; e.Graphics.DrawImage(face, new Rectangle(r.X + 6, r.Y + 3, ic, ic)); }
        TextRenderer.DrawText(e.Graphics, m.Name, e.CellStyle.Font, new Rectangle(r.X + ic + 12, r.Y, r.Width - ic - 14, r.Height), Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        e.Handled = true;
      };
      if (rows.Count == 0) txt.Text += "\n" + Loc.T("art_no_candidate");
      f.Controls.Add(g); f.Controls.Add(top);
      OpenTool(f, 760, false);
    }

    // ---------------------------------------------------------------- notes des monstres
    static readonly string[] PrefKeys = { "", "Any", "Attack", "Defense", "HP", "Attack/Defense", "Attack/HP", "Defense/HP" };
    Action artNotesRefresh;
    string PrefName(string p) {
      switch (p ?? "") { case "": return Loc.T("art_pref_none"); case "Any": return Loc.T("art_pref_any"); case "Attack": return "ATK"; case "Defense": return "DEF"; case "HP": return Loc.T("art_main_hp"); default: return p.Replace("Attack", "ATK").Replace("Defense", "DEF").Replace("HP", Loc.T("art_main_hp")); }
    }
    // ---------------------------------------------------------------- seuil de vente
    string ArtThreshText() { return Loc.T("art_thr_btn", ArtifactEngine.KeepThreshold.ToString("0.00", CultureInfo.InvariantCulture)); }
    void ShowArtifactThreshold() {
      if (ToggleOffTool(artThreshButton)) return;
      if (artData == null) RefreshArtifacts();
      if (artData == null) { MessageBox.Show(Loc.T("import_first"), Loc.T("art_thr_title"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
      var f = new Form { Text = Loc.T("art_thr_title"), BackColor = Bg, ForeColor = Color.White, Padding = new Padding(20, 16, 20, 16) };
      var info = new Label { Dock = DockStyle.Top, Height = 64, Text = Loc.T("art_thr_info", ArtifactEngine.DefaultKeepThreshold.ToString("0.00", CultureInfo.InvariantCulture)), ForeColor = Color.FromArgb(180, 195, 210), Font = new Font("Segoe UI", 10f) };
      var row = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, WrapContents = false, BackColor = Bg };
      var lbl = new Label { Text = Loc.T("art_thr_label"), AutoSize = true, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 12, 10, 0) };
      var num = new NumericUpDown { DecimalPlaces = 2, Increment = 0.25m, Minimum = -10, Maximum = 30, Width = 110, Font = new Font("Segoe UI Semibold", 13f), BackColor = Panel, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 6, 18, 0), TextAlign = HorizontalAlignment.Center };
      num.Value = (decimal)Math.Max(-10, Math.Min(30, ArtifactEngine.KeepThreshold));
      var apply = Button(Loc.T("art_thr_apply"), 0, 0, 140, Color.FromArgb(22, 210, 119), 34); apply.Margin = new Padding(0, 8, 8, 0);
      var def = Button(Loc.T("art_thr_default"), 0, 0, 140, Color.FromArgb(82, 70, 135), 34); def.Margin = new Padding(0, 8, 0, 0);
      row.Controls.Add(lbl); row.Controls.Add(num); row.Controls.Add(apply); row.Controls.Add(def);
      var preview = new Label { Dock = DockStyle.Top, Height = 70, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI Semibold", 11f), Padding = new Padding(0, 14, 0, 0) };
      Func<double, int> keepAt = t => artData.Artifacts.Count(a => a.Protect.Length > 0 || (a.BestMonster != null && !double.IsNaN(a.KeepValue) && Math.Round(a.KeepValue - t, 2, MidpointRounding.AwayFromZero) >= 0));
      Action refresh = () => {
        double t = (double)num.Value; int total = artData.Artifacts.Count, k = keepAt(t), cur = artData.Artifacts.Count(a => a.Action == "Keep");
        preview.Text = Loc.T("art_thr_preview", k.ToString("N0"), (total - k).ToString("N0"), cur.ToString("N0"), (total - cur).ToString("N0"));
        bool changed = Math.Abs(t - ArtifactEngine.KeepThreshold) > 0.0001;
        apply.ForeColor = changed ? Color.White : Color.FromArgb(150, 165, 180);
      };
      num.ValueChanged += (s, e) => refresh();
      apply.Click += (s, e) => {
        ArtifactEngine.KeepThreshold = (double)num.Value;
        ArtifactEngine.Reevaluate(artData); RenderArtifacts();
        artThreshButton.Text = ArtThreshText(); refresh();
        status.Text = Loc.T("art_thr_applied", ArtifactEngine.KeepThreshold.ToString("0.00", CultureInfo.InvariantCulture));
      };
      def.Click += (s, e) => num.Value = (decimal)ArtifactEngine.DefaultKeepThreshold;
      f.Controls.Add(preview); f.Controls.Add(row); f.Controls.Add(info);
      refresh();
      OpenToolFrom(artThreshButton, f, 640, false);
      PaintArtNav();
    }
    void ShowArtifactNotes(ArtifactMonster focus) {
      if (artData == null) RefreshArtifacts();
      if (artData == null) { MessageBox.Show(Loc.T("import_first"), Loc.T("art_notes"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
      if (focus == null && ToggleOffTool(artNotesButton)) return;
      if (focus != null && currentToolButton == artNotesButton) CloseTool();
      var f = new Form { Text = Loc.T("art_notes_title"), BackColor = Bg, ForeColor = Color.White };
      f.FormClosed += (s, e) => artNotesRefresh = null;
      var left = new Panel { Dock = DockStyle.Left, Width = 384, BackColor = Panel, Padding = new Padding(10) };
      var search = new TextBox { Dock = DockStyle.Top, BackColor = Bg, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f) };
      search.HandleCreated += (s, e) => SetCue(search, Loc.T("art_notes_search"));
      var searchHint = new Label { Text = Loc.T("art_notes_search"), AutoSize = false, BackColor = Bg, ForeColor = Color.FromArgb(130, 150, 165), TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.IBeam, Dock = DockStyle.Fill };
      searchHint.Click += (s, e) => search.Focus(); search.Controls.Add(searchHint);
      search.TextChanged += (s, e) => searchHint.Visible = search.Text.Length == 0;
      // retour visuel au clic : cadre cyan autour de la recherche, fond un peu plus clair, curseur dans la case
      var searchWrap = new Panel { Dock = DockStyle.Top, Height = search.PreferredHeight + 4, Padding = new Padding(2), BackColor = Color.FromArgb(40, 56, 74) };
      search.Dock = DockStyle.Fill; search.BorderStyle = BorderStyle.None; searchWrap.Controls.Add(search);
      Action<bool> focusLook = on => { searchWrap.BackColor = on ? Cyan : Color.FromArgb(40, 56, 74); search.BackColor = on ? Color.FromArgb(18, 30, 44) : Bg; searchHint.BackColor = search.BackColor; };
      search.GotFocus += (s, e) => focusLook(true); search.LostFocus += (s, e) => focusLook(false);
      searchHint.Click += (s, e) => focusLook(true); searchWrap.Click += (s, e) => search.Focus();
      // legende des pastilles (origine des notes)
      var legendBar = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Panel };
      legendBar.Paint += (s, e) => {
        int x = 2; var font = new Font("Segoe UI", 8.5f);
        foreach (var src in new[] { "Jeu", "Excel", "Méta RTA", "Perso", "" }) {
          using (var b = new SolidBrush(SourceColor(src))) e.Graphics.FillEllipse(b, x, 9, 9, 9);
          string t = SourceName(src); TextRenderer.DrawText(e.Graphics, t, font, new Point(x + 12, 5), Color.FromArgb(170, 185, 200)); x += 12 + TextRenderer.MeasureText(t, font).Width + 8;
        }
      };
      var icons = new ListView { Dock = DockStyle.Fill, View = View.LargeIcon, OwnerDraw = true, BackColor = Bg, ForeColor = Color.White, BorderStyle = BorderStyle.None, MultiSelect = false, HideSelection = false, ShowItemToolTips = true, LargeImageList = new ImageList { ImageSize = new Size(56, 56), ColorDepth = ColorDepth.Depth32Bit } };
      typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(icons, true, null);
      icons.HandleCreated += (s, e) => SendMessage(icons.Handle, 0x1035, IntPtr.Zero, (IntPtr)((64 << 16) | 64));   // LVM_SETICONSPACING
      left.Controls.Add(icons); left.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Panel }); left.Controls.Add(legendBar); left.Controls.Add(searchWrap);
      var right = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(16, 10, 16, 10) };
      var head = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Bg };
      var face = new PictureBox { Bounds = new Rectangle(0, 2, 56, 56), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Bg };
      var monTitle = new Label { Location = new Point(66, 0), AutoSize = true, Font = new Font("Segoe UI Semibold", 15), ForeColor = Color.White };
      var monInfo = new Label { Location = new Point(68, 34), AutoSize = true, Font = new Font("Segoe UI", 9.5f), ForeColor = Color.FromArgb(166, 182, 200) };
      head.Controls.Add(face); head.Controls.Add(monTitle); head.Controls.Add(monInfo);
      var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Bg, WrapContents = false };
      var prefLbl = new Label { Text = Loc.T("art_pref"), AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(0, 9, 6, 0), Font = new Font("Segoe UI", 9.5f) };
      var pref = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, BackColor = Panel, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 5, 18, 0) };
      foreach (var p in PrefKeys) pref.Items.Add(PrefName(p));
      var archLbl = new Label { Text = Loc.T("art_arch"), AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(0, 9, 6, 0), Font = new Font("Segoe UI", 9.5f) };
      var arch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, BackColor = Panel, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 5, 18, 0) };
      var archKeys = new[] { "", "attack", "defense", "hp", "support" };
      foreach (var k in archKeys) arch.Items.Add(k == "" ? "—" : ArchName(k));
      var reset = Button(Loc.T("art_reset"), 0, 0, 230, Color.FromArgb(82, 70, 135), 30); reset.Margin = new Padding(0, 4, 0, 0);
      int slot = 1;
      var slotElem = Button(Loc.T("art_slot_elem"), 0, 0, 150, Cyan, 30); var slotType = Button(Loc.T("art_slot_type"), 0, 0, 150, Cyan, 30);
      slotElem.Margin = new Padding(0, 4, 4, 0); slotType.Margin = new Padding(0, 4, 22, 0);
      bar.Controls.Add(slotElem); bar.Controls.Add(slotType);
      bar.Controls.Add(prefLbl); bar.Controls.Add(pref); bar.Controls.Add(archLbl); bar.Controls.Add(arch); bar.Controls.Add(reset);
      var legend = new Label { Dock = DockStyle.Top, Height = 22, Text = Loc.T("art_notes_legend"), ForeColor = Color.FromArgb(140, 155, 170), Font = new Font("Segoe UI", 8.5f) };
      var gameHint = new Label { Dock = DockStyle.Top, Height = 24, ForeColor = Color.FromArgb(60, 225, 130), Font = new Font("Segoe UI Semibold", 8.5f) };
      var g = new BufferedGrid { Dock = DockStyle.Fill, BackgroundColor = Bg, BorderStyle = BorderStyle.None, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.CellSelect, GridColor = Color.FromArgb(32, 46, 62), ColumnHeadersVisible = true };
      g.EnableHeadersVisualStyles = false; g.ColumnHeadersHeight = 32; g.RowTemplate.Height = 28;
      g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(18, 34, 50), ForeColor = Color.FromArgb(190, 210, 228), Font = new Font("Segoe UI Semibold", 9), SelectionBackColor = Color.FromArgb(18, 34, 50) };
      g.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Bg, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 9.5f), SelectionBackColor = Bg, SelectionForeColor = Color.Gainsboro };
      g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("art_effect"), Name = "Effect", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 60 });
      g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("art_col_game"), Name = "Game", Width = 110, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
      g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("art_note"), Name = "Note", Width = 260, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
      // lignes : sous-stats possibles pour le type d'artefact choisi (2xx communes, 3xx element, 4xx type)
      var effects = new List<ArtifactEffect>();
      Action buildRows = () => {
        effects = ArtifactEngine.Effects.Values.Where(e => ArtifactEngine.EffectAllowed(slot, e.Id)).OrderBy(e => e.Id).ToList();
        g.Rows.Clear(); foreach (var e in effects) g.Rows.Add(e.Name, "", "");
      };
      buildRows();
      right.Controls.Add(g); right.Controls.Add(gameHint); right.Controls.Add(legend); right.Controls.Add(bar); right.Controls.Add(head);
      f.Controls.Add(right); f.Controls.Add(left);

      // ordre du tri "Highest Grade" du jeu : etoiles, puis eveil (2e eveil > eveille > non eveille), niveau, etoiles naturelles
      Func<IEnumerable<ArtifactMonster>, List<ArtifactMonster>> gameOrder = src => src
        .OrderBy(m => m.NotOwned ? 1 : 0).ThenByDescending(m => m.Stars)
        .ThenByDescending(m => m.MasterId % 100 >= 30 ? 2 : m.MasterId % 100 >= 10 ? 1 : 0)
        .ThenByDescending(m => m.Level).ThenByDescending(m => ArtifactEngine.NaturalStars(m.MasterId)).ThenBy(m => m.MasterId).ToList();
      var monsters = gameOrder(artData.Monsters);
      var extras = ArtifactEngine.OwnedExtras(artData);
      ArtifactMonster cur = null; bool loading = false;
      Action fill = () => {
        string q = search.Text.Trim();
        Func<string, bool> has = t => !string.IsNullOrEmpty(t) && t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        // en recherche : aussi les monstres du compte hors liste (moins de 5 etoiles sans artefact)
        var pool = q.Length == 0 ? monsters : monsters.Concat(extras).ToList();
        var shown = pool.Where(m => q.Length == 0 || has(m.Name) || m.Names.Any(has) || has(m.Family) || has(ElementName(m.Element))).ToList();
        // nom de famille : tous les elements de la famille ; seuls ceux absents du compte sont grises
        shown.AddRange(ArtifactEngine.FamilyMonsters(q, monsters.Concat(extras)));
        if (q.Length > 0) shown = gameOrder(shown);
        icons.BeginUpdate(); icons.Items.Clear();
        foreach (var m in shown) icons.Items.Add(new ListViewItem("") { Tag = m, ToolTipText = m.Name + (m.Family.Length > 0 && m.Family != m.Name ? " (" + m.Family + ")" : "") + " — " + SourceName(m.Source) + (m.NotOwned ? "\n" + Loc.T("art_not_owned") : "") });
        icons.EndUpdate();
        foreach (ListViewItem it in icons.Items) if (it.Tag == cur) { it.Selected = true; it.EnsureVisible(); }
        if (cur == null && icons.Items.Count > 0) icons.Items[0].Selected = true;
      };
      icons.DrawItem += (s, e) => {
        var m = e.Item.Tag as ArtifactMonster; if (m == null) return;
        var r = e.Bounds; int sz = 56; var box = new Rectangle(r.X + (r.Width - sz) / 2, r.Y + 3, sz, sz);
        var gr = e.Graphics; gr.InterpolationMode = InterpolationMode.HighQualityBicubic; gr.SmoothingMode = SmoothingMode.AntiAlias;
        // la zone d'un element (77 px) deborde sur la ligne suivante (pas de 64 px) : ne repeindre que sa propre ligne,
        // sinon le fond de la ligne du dessous coupe le bas des icones du dessus
        using (var b = new SolidBrush(Bg)) gr.FillRectangle(b, new Rectangle(r.X, r.Y, r.Width, Math.Min(r.Height, 64)));
        var img = WorldBossMonsterIcon(m.MasterId, m.Name, "");
        if (img != null) {
          if (m.HasNotes && !m.NotOwned) gr.DrawImage(img, box);
          else using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.4f }); gr.DrawImage(img, box, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia); }
        }
        if (e.Item.Selected) using (var p = new Pen(Cyan, 2.5f)) gr.DrawRectangle(p, Rectangle.Inflate(box, 1, 1));
        using (var b = new SolidBrush(SourceColor(m.Source))) gr.FillEllipse(b, box.Right - 12, box.Bottom - 12, 11, 11);
        using (var p = new Pen(Bg, 1.5f)) gr.DrawEllipse(p, box.Right - 12, box.Bottom - 12, 11, 11);
      };
      Action show = () => {
        if (cur == null) return; loading = true;
        face.Image = WorldBossMonsterIcon(cur.MasterId, cur.Name, "");
        monTitle.Text = cur.Name + (cur.NotOwned ? "  " + Loc.T("art_not_owned_short") : "");
        monInfo.Text = ElementName(cur.Element) + "  •  " + (cur.Archetype.Length > 0 ? ArchName(cur.Archetype) : "?") + "  •  " + Loc.T("art_source", SourceName(cur.Source));
        int pi = Array.IndexOf(PrefKeys, cur.PrefOf(slot) ?? ""); pref.SelectedIndex = pi < 0 ? 0 : pi;
        slotElem.BackColor = slot == 1 ? NavActive : NavIdle; slotType.BackColor = slot == 2 ? NavActive : NavIdle;
        int ai = Array.IndexOf(archKeys, (cur.Archetype ?? "").ToLowerInvariant()); arch.SelectedIndex = ai < 0 ? 0 : ai;
        // pas de Enabled=false (texte gris illisible sur fond sombre) : bouton toujours lisible, juste attenue sans notes perso
        bool canReset = cur.Source == "Perso"; reset.Tag = canReset;
        reset.ForeColor = canReset ? Color.White : Color.FromArgb(170, 180, 198);
        reset.FlatAppearance.BorderColor = canReset ? Color.FromArgb(150, 130, 230) : Color.FromArgb(70, 80, 105);
        reset.Cursor = canReset ? Cursors.Hand : Cursors.Default; reset.Invalidate();
        var gs = ArtifactEngine.GameStatFor(cur.MasterId); bool hasGame = gs != null;
        gameHint.Text = hasGame ? Loc.T("art_game_have", gs.Date) : Loc.T("art_game_hint");
        gameHint.ForeColor = hasGame ? Color.FromArgb(60, 225, 130) : Color.FromArgb(255, 176, 60);
        for (int i = 0; i < effects.Count; i++) { double share = hasGame ? gs.Share(effects[i].Id, slot) : 0; g.Rows[i].Cells[1].Value = hasGame && share > 0 ? share.ToString("0.0", CultureInfo.InvariantCulture) + " %" : ""; }
        g.Invalidate(); loading = false;
      };
      artNotesRefresh = () => { if (f.IsDisposed) return; icons.Invalidate(); show(); };
      Action commit = () => {
        if (cur == null) return;
        string pk = PrefKeys[Math.Max(0, pref.SelectedIndex)];
        var note = new ArtifactEngine.UserNote { Pref = slot == 1 ? pk : cur.Pref, PrefT = slot == 2 ? pk : cur.PrefT, Archetype = archKeys[Math.Max(0, arch.SelectedIndex)], W = new Dictionary<int,int>(cur.W), WT = new Dictionary<int,int>(cur.WT) };
        int key = ArtifactEngine.NoteKey(cur.MasterId); ArtifactEngine.UserNotes.Remove(cur.MasterId); ArtifactEngine.UserNotes.Remove(ArtifactEngine.Twin(cur.MasterId));
        ArtifactEngine.UserNotes[key] = note; ArtifactEngine.SaveUserNotes();
        ArtifactEngine.Reevaluate(artData); if (!artData.Monsters.Contains(cur)) ArtifactEngine.ApplyNotes(cur); RenderArtifacts(); icons.Invalidate(); show();
      };
      icons.SelectedIndexChanged += (s, e) => { if (icons.SelectedItems.Count == 0) return; cur = icons.SelectedItems[0].Tag as ArtifactMonster; show(); icons.Invalidate(); };
      search.TextChanged += (s, e) => fill();
      Action<int> setSlot = n => { if (slot == n) return; slot = n; buildRows(); show(); };
      slotElem.Click += (s, e) => setSlot(1); slotType.Click += (s, e) => setSlot(2);
      pref.SelectedIndexChanged += (s, e) => { if (!loading) commit(); };
      arch.SelectedIndexChanged += (s, e) => { if (!loading) commit(); };
      reset.Click += (s, e) => { if (cur == null || !(reset.Tag is bool && (bool)reset.Tag)) return; ArtifactEngine.UserNotes.Remove(cur.MasterId); ArtifactEngine.UserNotes.Remove(ArtifactEngine.Twin(cur.MasterId)); ArtifactEngine.UserNotes.Remove(ArtifactEngine.NoteKey(cur.MasterId)); ArtifactEngine.SaveUserNotes(); ArtifactEngine.Reevaluate(artData); if (!artData.Monsters.Contains(cur)) ArtifactEngine.ApplyNotes(cur); RenderArtifacts(); icons.Invalidate(); show(); };
      // colonne "Note" : 4 cases 0 / 1 / 2 / 3, clic pour choisir
      Color[] segColors = { Color.FromArgb(70, 82, 96), Color.FromArgb(80, 160, 255), Color.FromArgb(186, 120, 255), Color.FromArgb(255, 160, 50) };
      Func<Rectangle, int, Rectangle> seg = (cell, i) => { int w = (cell.Width - 20) / 4; return new Rectangle(cell.X + 6 + i * (w + 3), cell.Y + 4, w, cell.Height - 9); };
      g.CellPainting += (s, e) => {
        if (e.RowIndex < 0 || e.ColumnIndex != 2 || cur == null) return;
        e.PaintBackground(e.CellBounds, false);
        int v; cur.Notes(slot).TryGetValue(effects[e.RowIndex].Id, out v);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < 4; i++) {
          var r = seg(e.CellBounds, i); bool on = i == v;
          Theme.Fill(e.Graphics, r, 6, on ? Color.FromArgb(i == 0 ? 120 : 200, segColors[i]) : Color.FromArgb(16, 26, 40));
          Theme.Stroke(e.Graphics, r, 6, on ? segColors[i] : Color.FromArgb(40, 56, 74), 1f);
          TextRenderer.DrawText(e.Graphics, i.ToString(), new Font("Segoe UI Semibold", 9), r, on ? Color.White : Color.FromArgb(120, 135, 150), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        e.Handled = true;
      };
      g.CellFormatting += (s, e) => {
        if (e.RowIndex < 0 || cur == null) return;
        if (e.ColumnIndex == 1) { e.CellStyle.ForeColor = Color.FromArgb(60, 225, 130); return; }
        if (e.ColumnIndex != 0) return;
        int v; cur.Notes(slot).TryGetValue(effects[e.RowIndex].Id, out v); e.CellStyle.ForeColor = v >= 3 ? Color.FromArgb(255, 176, 60) : v == 2 ? Color.FromArgb(196, 140, 255) : v == 1 ? Color.FromArgb(120, 185, 255) : Color.FromArgb(140, 150, 162);
      };
      g.CellMouseClick += (s, e) => {
        if (e.RowIndex < 0 || e.ColumnIndex != 2 || cur == null) return;
        var cell = g.GetCellDisplayRectangle(2, e.RowIndex, false);
        for (int i = 0; i < 4; i++) { var r = seg(new Rectangle(0, 0, cell.Width, cell.Height), i); if (e.X >= r.X && e.X < r.Right) { int id = effects[e.RowIndex].Id; if (i == 0) cur.Notes(slot).Remove(id); else cur.Notes(slot)[id] = i; commit(); g.InvalidateRow(e.RowIndex); break; } }
      };
      if (focus != null) cur = monsters.FirstOrDefault(m => m.MasterId == focus.MasterId);
      fill();
      OpenToolFrom(artNotesButton, f, 1150, true);
      PaintArtNav();
    }
  }
}
