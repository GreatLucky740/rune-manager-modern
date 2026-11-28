using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RuneManagerModern {
  sealed class PvpTeamsForm : Form {
    readonly string jsonPath;
    readonly string catalogPath;
    readonly string iconDir;
    readonly Color Bg = Color.FromArgb(7, 13, 22);
    readonly Color PanelC = Color.FromArgb(15, 25, 39);
    readonly Color Card = Color.FromArgb(18, 32, 48);
    readonly Color Cyan = Color.FromArgb(20, 184, 210);
    readonly Dictionary<int, int> owned = new Dictionary<int, int>();
    readonly Dictionary<int, string> names = new Dictionary<int, string>();
    readonly Dictionary<int, string> elements = new Dictionary<int, string>();
    readonly Dictionary<int, Image> iconCache = new Dictionary<int, Image>();
    CollabIndex pairs = CollabIndex.Empty;
    Dictionary<string, object> data;
    string mode = "arena";
    Button arenaBtn, siegeBtn, siege4Btn;
    Label status, atkHead, defHead;
    Panel atkHost, defHost;

    public PvpTeamsForm(string json, string catalog, Icon icon) {
      jsonPath = json;
      catalogPath = catalog;
      iconDir = Path.GetDirectoryName(catalogPath);
      Text = Loc.T("pvp_title");
      Icon = icon;
      BackColor = Bg;
      ForeColor = Color.White;
      Size = new Size(1280, 820);
      MinimumSize = new Size(900, 560);
      StartPosition = FormStartPosition.CenterParent;
      Build();
      Shown += delegate { LoadAll(); };
      FormClosed += delegate { DropIcons(); };
      Resize += delegate { Fit(atkHost); Fit(defHost); };
    }

    void Build() {
      var top = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = PanelC };
      var title = new Label {
        Text = Loc.T("pvp_title"),
        AutoSize = true,
        Location = new Point(16, 8),
        ForeColor = Color.FromArgb(255, 82, 180),
        Font = new Font("Segoe UI Semibold", 16f)
      };
      status = new Label {
        Text = Loc.T("pvp_head"),
        AutoSize = false,
        Location = new Point(16, 40),
        Size = new Size(900, 22),
        ForeColor = Color.Silver,
        Font = new Font("Segoe UI", 9f)
      };
      arenaBtn = ModeButton(Loc.T("pvp_arena"), 16);
      siegeBtn = ModeButton(Loc.T("pvp_siege"), 150);
      siege4Btn = ModeButton(Loc.T("pvp_siege4"), 284);
      arenaBtn.Click += delegate { ShowMode("arena"); };
      siegeBtn.Click += delegate { ShowMode("siege"); };
      siege4Btn.Click += delegate { ShowMode("siege4"); };
      top.Controls.Add(title);
      top.Controls.Add(status);
      top.Controls.Add(arenaBtn);
      top.Controls.Add(siegeBtn);
      top.Controls.Add(siege4Btn);
      var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Bg, Padding = new Padding(8) };
      split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
      split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
      atkHost = Column(Loc.T("pvp_atk"), out atkHead);
      defHost = Column(Loc.T("pvp_def"), out defHead);
      split.Controls.Add(atkHost, 0, 0);
      split.Controls.Add(defHost, 1, 0);
      Controls.Add(split);
      Controls.Add(top);
    }

    Button ModeButton(string text, int x) {
      var b = new Button {
        Text = text,
        Location = new Point(x, 64),
        Size = new Size(126, 28),
        FlatStyle = FlatStyle.Flat,
        ForeColor = Color.White,
        Font = new Font("Segoe UI Semibold", 9f),
        Cursor = Cursors.Hand,
        BackColor = Color.FromArgb(22, 34, 50)
      };
      b.FlatAppearance.BorderSize = 0;
      return b;
    }

    Panel Column(string title, out Label head) {
      var host = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Margin = new Padding(6) };
      head = new Label {
        Text = title,
        Dock = DockStyle.Top,
        Height = 28,
        ForeColor = Cyan,
        Font = new Font("Segoe UI Semibold", 12f),
        TextAlign = ContentAlignment.MiddleLeft
      };
      var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Bg };
      host.Tag = scroll;
      host.Controls.Add(scroll);
      host.Controls.Add(head);
      return host;
    }

    Panel ListOf(Panel column) {
      return column == null ? null : column.Tag as Panel;
    }

    void LoadAll() {
      try {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = int.MaxValue;
        ser.RecursionLimit = 256;
        using(Perf.T("PvP: catalogue"))LoadCatalog(ser);
        using(Perf.T("PvP: JSON compte"))LoadOwned(ser);
        string teams = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "pvp", "teams.json");
        if (!File.Exists(teams)) {
          status.Text = Loc.T("pvp_missing");
          return;
        }
        data = ser.DeserializeObject(File.ReadAllText(teams)) as Dictionary<string, object>;
        using(Perf.T("PvP: affichage"))ShowMode("arena");
      } catch (Exception ex) {
        status.Text = ex.Message;
      }
    }

    void LoadCatalog(JavaScriptSerializer ser) {
      object[] rows = TeamData.Catalog(catalogPath, ser);
      for (int i = 0; i < rows.Length; i++) {
        Dictionary<string, object> row = AsDict(rows[i]);
        int id = AsInt(Get(row, "id"));
        if (id <= 0) continue;
        names[id] = Convert.ToString(Get(row, "name"));
        elements[id] = Convert.ToString(Get(row, "element"));
      }
      pairs = CollabIndex.Build(rows);
    }

    void LoadOwned(JavaScriptSerializer ser) {
      foreach (KeyValuePair<int, int> kv in TeamData.Owned(jsonPath, () => AsDict(ser.DeserializeObject(ReadShared(jsonPath))))) owned[kv.Key] = kv.Value;
    }

    void CountList(object[] rows) {
      for (int i = 0; i < rows.Length; i++) {
        Dictionary<string, object> row = AsDict(rows[i]);
        int id = AsInt(Get(row, "unit_master_id"));
        if (id <= 0) continue;
        int n;
        owned.TryGetValue(id, out n);
        owned[id] = n + 1;
      }
    }

    void ShowMode(string next) {
      // Fenetre gelee pendant le remplissage : toutes les lignes s'affichent d'un coup.
      Redraw.Freeze(this);
      try {
        mode = next;
        PaintModes();
        Fill(atkHost, atkHead, "atk", Loc.T("pvp_atk"));
        Fill(defHost, defHead, "def", Loc.T("pvp_def"));
        Fit(atkHost);
        Fit(defHost);
      } finally { Redraw.Thaw(this); }
    }

    void PaintModes() {
      PaintMode(arenaBtn, mode == "arena");
      PaintMode(siegeBtn, mode == "siege");
      PaintMode(siege4Btn, mode == "siege4");
    }

    void PaintMode(Button b, bool on) {
      if (b == null) return;
      b.BackColor = on ? Cyan : Color.FromArgb(22, 34, 50);
      b.ForeColor = on ? Color.FromArgb(7, 13, 22) : Color.White;
    }

    void Fill(Panel column, Label head, string side, string title) {
      Panel list = ListOf(column);
      if (list == null) return;
      list.SuspendLayout();
      Clear(list);
      int shown = 0;
      var cards = new List<Control>();
      object[] rows = Teams(side);
      int y = 4;
      int w = Math.Max(240, list.ClientSize.Width - 24);
      for (int i = 0; i < rows.Length; i++) {
        Dictionary<string, object> row = AsDict(rows[i]);
        int[] ids = IdsOf(row);
        if (!CanPlay(ids)) continue;
        int rank = AsInt(Get(row, "rank"));
        Control card = MakeCard(rank, ids, w);
        card.Location = new Point(4, y);
        cards.Add(card);
        y += card.Height + 6;
        shown++;
      }
      list.Controls.AddRange(cards.ToArray());
      if (shown == 0) {
        var empty = new Label {
          Text = Loc.T("pvp_empty"),
          ForeColor = Color.Silver,
          AutoSize = false,
          Size = new Size(w, 32),
          Location = new Point(4, 8),
          Font = new Font("Segoe UI", 9f)
        };
        list.Controls.Add(empty);
        y = 44;
      }
      list.AutoScrollMinSize = new Size(0, y);
      list.ResumeLayout();
      head.Text = title + "  ·  " + string.Format(Loc.T("pvp_count"), shown);
    }

    void Fit(Panel column) {
      Panel list = ListOf(column);
      if (list == null || list.Controls.Count == 0) return;
      int w = Math.Max(240, list.ClientSize.Width - 24);
      int y = 4;
      foreach (Control c in list.Controls) {
        c.SetBounds(4, y, w, c.Height);
        Label namesLbl = c.Tag as Label;
        if (namesLbl != null) namesLbl.Width = Math.Max(40, w - namesLbl.Left - 8);
        y += c.Height + 6;
      }
      list.AutoScrollMinSize = new Size(0, y);
    }

    readonly Font rankFont = new Font("Segoe UI Semibold", 11f), namesFont = new Font("Segoe UI", 9f);
    Control MakeCard(int rank, int[] ids, int width) {
      var card = new TeamCard { Size = new Size(width, 56), BackColor = Card, ForeColor = Color.Gainsboro };
      card.RankText = string.Format(Loc.T("pvp_rank"), rank);
      card.RankRect = new Rectangle(4, 8, 52, 40);
      card.RankColor = Cyan;
      card.RankFont = rankFont;
      card.NamesFont = namesFont;
      card.SlotsX = 60; card.SlotsY = 6; card.NamesTop = 8;
      var bits = new List<string>();
      for (int i = 0; i < ids.Length; i++) {
        int id = ids[i];
        CollabIndex.Link pair = pairs.Of(id);
        card.Slots.Add(new TeamCard.Slot { Icon = IconFor(id), Frame = ElementColor(id), HasMark = pair != null, Collab = pair != null && pair.Collab });
        string label = MonsterLabel(id);
        if (pair != null) label = label + " (" + Loc.T(pair.Collab ? "pair_collab" : "pair_base") + ")";
        bits.Add(label);
      }
      card.Names = string.Join(", ", bits.ToArray());
      return card;
    }

    bool CanPlay(int[] ids) {
      if (ids == null || ids.Length < 3) return false;
      var need = new Dictionary<int, int>();
      for (int i = 0; i < ids.Length; i++) {
        int id = ids[i];
        if (id <= 0) return false;
        int n;
        need.TryGetValue(id, out n);
        need[id] = n + 1;
      }
      foreach (KeyValuePair<int, int> pair in need) {
        int have;
        if (!owned.TryGetValue(pair.Key, out have) || have < pair.Value) return false;
      }
      return true;
    }

    object[] Teams(string side) {
      if (data == null) return new object[0];
      Dictionary<string, object> block = AsDict(Get(data, mode));
      return AsArray(Get(block, side));
    }

    int[] IdsOf(Dictionary<string, object> row) {
      object[] raw = AsArray(Get(row, "ids"));
      var ids = new int[raw.Length];
      for (int i = 0; i < raw.Length; i++) ids[i] = AsInt(raw[i]);
      return ids;
    }

    string MonsterLabel(int id) {
      string name;
      if (!names.TryGetValue(id, out name) || string.IsNullOrEmpty(name)) name = "#" + id.ToString(CultureInfo.InvariantCulture);
      string element;
      elements.TryGetValue(id, out element);
      string el = Loc.Element(element ?? "");
      if (string.IsNullOrEmpty(el) || el == (element ?? "")) return name;
      return name + " (" + el + ")";
    }

    Color ElementColor(int id) {
      string element;
      elements.TryGetValue(id, out element);
      if (element == "water") return Color.FromArgb(70, 140, 220);
      if (element == "fire") return Color.FromArgb(210, 80, 60);
      if (element == "wind") return Color.FromArgb(70, 170, 90);
      if (element == "light") return Color.FromArgb(220, 180, 60);
      if (element == "dark") return Color.FromArgb(140, 80, 180);
      return Color.FromArgb(80, 90, 100);
    }

    Image IconFor(int id) {
      using(Perf.T("PvP: icone"))return IconForCore(id);
    }
    Image IconForCore(int id) {
      Image cached;
      if (iconCache.TryGetValue(id, out cached)) return cached;
      string path = Path.Combine(iconDir, id.ToString(CultureInfo.InvariantCulture) + ".png");
      Image img = null;
      if (File.Exists(path)) {
        try {
          using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
          using (Image tmp = Image.FromStream(fs)) {
            img = new Bitmap(tmp);
          }
        } catch {
          img = null;
        }
      }
      iconCache[id] = img;
      return img;
    }

    void DropIcons() {
      foreach (Image img in iconCache.Values) {
        if (img != null) img.Dispose();
      }
      iconCache.Clear();
    }

    void Clear(Panel list) {
      while (list.Controls.Count > 0) {
        Control c = list.Controls[0];
        list.Controls.RemoveAt(0);
        c.Dispose();
      }
    }

    static string ReadShared(string path) {
      using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
      using (StreamReader reader = new StreamReader(stream)) {
        return reader.ReadToEnd();
      }
    }

    static Dictionary<string, object> AsDict(object x) {
      return x as Dictionary<string, object> ?? new Dictionary<string, object>();
    }

    static object[] AsArray(object x) {
      return x as object[] ?? new object[0];
    }

    static object Get(Dictionary<string, object> d, string key) {
      object value;
      return d != null && d.TryGetValue(key, out value) ? value : null;
    }

    static int AsInt(object x) {
      int n;
      return int.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
    }
  }
}
