using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RuneManagerModern {
  sealed class CairosTeamsForm : Form {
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
    string mode = "giants";
    Button giantsBtn, dragonsBtn, necroBtn;
    Label status, head;
    Panel host;

    public CairosTeamsForm(string json, string catalog, Icon icon) {
      jsonPath = json;
      catalogPath = catalog;
      iconDir = Path.GetDirectoryName(catalogPath);
      Text = Loc.T("cairos_title");
      Icon = icon;
      BackColor = Bg;
      ForeColor = Color.White;
      Size = new Size(1100, 820);
      MinimumSize = new Size(760, 560);
      StartPosition = FormStartPosition.CenterParent;
      Build();
      Shown += delegate { LoadAll(); };
      FormClosed += delegate { DropIcons(); };
      Resize += delegate { Fit(); };
    }

    void Build() {
      var top = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = PanelC };
      var title = new Label {
        Text = Loc.T("cairos_title"),
        AutoSize = true,
        Location = new Point(16, 8),
        ForeColor = Color.FromArgb(255, 82, 180),
        Font = new Font("Segoe UI Semibold", 16f)
      };
      status = new Label {
        Text = Loc.T("cairos_head"),
        AutoSize = false,
        Location = new Point(16, 40),
        Size = new Size(980, 22),
        ForeColor = Color.Silver,
        Font = new Font("Segoe UI", 9f)
      };
      giantsBtn = ModeButton(Loc.T("cairos_giants"), 16, 210);
      dragonsBtn = ModeButton(Loc.T("cairos_dragons"), 234, 220);
      necroBtn = ModeButton(Loc.T("cairos_necro"), 462, 180);
      giantsBtn.Click += delegate { ShowMode("giants"); };
      dragonsBtn.Click += delegate { ShowMode("dragons"); };
      necroBtn.Click += delegate { ShowMode("necro"); };
      top.Controls.Add(title);
      top.Controls.Add(status);
      top.Controls.Add(giantsBtn);
      top.Controls.Add(dragonsBtn);
      top.Controls.Add(necroBtn);
      host = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(8) };
      head = new Label {
        Text = Loc.T("cairos_giants"),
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
      Controls.Add(host);
      Controls.Add(top);
    }

    Button ModeButton(string text, int x, int w) {
      var b = new Button {
        Text = text,
        Location = new Point(x, 64),
        Size = new Size(w, 28),
        FlatStyle = FlatStyle.Flat,
        ForeColor = Color.White,
        Font = new Font("Segoe UI Semibold", 9f),
        Cursor = Cursors.Hand,
        BackColor = Color.FromArgb(22, 34, 50)
      };
      b.FlatAppearance.BorderSize = 0;
      return b;
    }

    Panel ListOf() {
      return host == null ? null : host.Tag as Panel;
    }

    void LoadAll() {
      try {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = int.MaxValue;
        ser.RecursionLimit = 256;
        using(Perf.T("Cairos: catalogue"))LoadCatalog(ser);
        using(Perf.T("Cairos: JSON compte"))LoadOwned(ser);
        string teams = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "pvp", "cairos.json");
        if (!File.Exists(teams)) {
          status.Text = Loc.T("pvp_missing");
          return;
        }
        data = ser.DeserializeObject(File.ReadAllText(teams)) as Dictionary<string, object>;
        using(Perf.T("Cairos: affichage"))ShowMode("giants");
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
        PaintMode(giantsBtn, mode == "giants");
        PaintMode(dragonsBtn, mode == "dragons");
        PaintMode(necroBtn, mode == "necro");
        Fill();
        Fit();
      } finally { Redraw.Thaw(this); }
    }

    void PaintMode(Button b, bool on) {
      if (b == null) return;
      b.BackColor = on ? Cyan : Color.FromArgb(22, 34, 50);
      b.ForeColor = on ? Color.FromArgb(7, 13, 22) : Color.White;
    }

    string ModeTitle() {
      if (mode == "dragons") return Loc.T("cairos_dragons");
      if (mode == "necro") return Loc.T("cairos_necro");
      return Loc.T("cairos_giants");
    }

    void Fill() {
      Panel list = ListOf();
      if (list == null) return;
      list.SuspendLayout();
      Clear(list);
      int shown = 0;
      var cards = new List<Control>();
      object[] rows = Teams();
      int y = 4;
      int w = Math.Max(280, list.ClientSize.Width - 24);
      for (int i = 0; i < rows.Length; i++) {
        Dictionary<string, object> row = AsDict(rows[i]);
        int[] ids = IdsOf(row);
        if (ids == null || ids.Length < 5) continue;
        Control card = MakeCard(AsInt(Get(row, "rank")), Convert.ToString(Get(row, "tag")), ids, w);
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
      head.Text = ModeTitle() + "  ·  " + string.Format(Loc.T("pvp_count"), shown);
    }

    void Fit() {
      Panel list = ListOf();
      if (list == null || list.Controls.Count == 0) return;
      int w = Math.Max(280, list.ClientSize.Width - 24);
      int y = 4;
      foreach (Control c in list.Controls) {
        c.SetBounds(4, y, w, c.Height);
        Label namesLbl = c.Tag as Label;
        if (namesLbl != null) namesLbl.Width = Math.Max(40, w - namesLbl.Left - 8);
        y += c.Height + 6;
      }
      list.AutoScrollMinSize = new Size(0, y);
    }

    readonly Font rankFont = new Font("Segoe UI Semibold", 11f), tagFont = new Font("Segoe UI", 8f), namesFont = new Font("Segoe UI", 9f);
    Control MakeCard(int rank, string tag, int[] ids, int width) {
      var card = new TeamCard { Size = new Size(width, 64), BackColor = Card, ForeColor = Color.Gainsboro };
      card.RankText = string.Format(Loc.T("pvp_rank"), rank);
      card.RankRect = new Rectangle(4, 6, 78, 24);
      card.RankColor = Cyan;
      card.RankFont = rankFont;
      card.TagText = TagText(tag);
      card.TagRect = new Rectangle(4, 32, 78, 22);
      card.TagColor = TagColor(tag);
      card.TagFont = tagFont;
      card.NamesFont = namesFont;
      card.SlotsX = 88; card.SlotsY = 10; card.NamesTop = 12;
      var bits = new List<string>();
      var left = new Dictionary<int, int>();
      for (int i = 0; i < ids.Length; i++) {
        int have;
        if (!left.ContainsKey(ids[i]) && owned.TryGetValue(ids[i], out have)) left[ids[i]] = have;
      }
      for (int i = 0; i < ids.Length; i++) {
        int id = ids[i];
        int have;
        bool has = left.TryGetValue(id, out have) && have > 0;
        if (has) left[id] = have - 1;
        CollabIndex.Link pair = pairs.Of(id);
        card.Slots.Add(new TeamCard.Slot { Icon = IconFor(id), Frame = has ? ElementColor(id) : Color.FromArgb(190, 60, 60), HasMark = pair != null, Collab = pair != null && pair.Collab });
        string label = MonsterLabel(id);
        if (pair != null) label = label + " (" + Loc.T(pair.Collab ? "pair_collab" : "pair_base") + ")";
        if (!has) label = label + " (" + Loc.T("cairos_missing") + ")";
        if (pair != null && !has && pairs.Owns(owned, pair.PartnerId) && pair.PartnerName.Length > 0) label = label + " · " + string.Format(Loc.T(pair.Collab ? "pair_has_base" : "pair_has_collab"), pair.PartnerName);
        bits.Add(label);
      }
      card.Names = string.Join(", ", bits.ToArray());
      return card;
    }

    string TagText(string tag) {
      if (tag == "Trending") return Loc.T("cairos_trending");
      if (tag == "Hot") return Loc.T("cairos_hot");
      if (tag == "Warming up") return Loc.T("cairos_warming");
      if (tag == "Beginner") return Loc.T("cairos_beginner");
      return "";
    }

    Color TagColor(string tag) {
      if (tag == "Trending") return Color.FromArgb(230, 190, 70);
      if (tag == "Hot") return Color.FromArgb(230, 110, 60);
      if (tag == "Warming up") return Color.FromArgb(90, 190, 210);
      if (tag == "Beginner") return Color.FromArgb(90, 190, 110);
      return Color.Silver;
    }

    object[] Teams() {
      if (data == null) return new object[0];
      return AsArray(Get(data, mode));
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
      using(Perf.T("Cairos: icone"))return IconForCore(id);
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

  sealed class CollabIndex {
    public sealed class Link {
      public bool Collab;
      public int PartnerId;
      public string PartnerName = "";
    }

    public static readonly CollabIndex Empty = new CollabIndex();
    readonly Dictionary<int, Link> links = new Dictionary<int, Link>();
    readonly Dictionary<int, int> familyOf = new Dictionary<int, int>();
    readonly Dictionary<int, string> elementOf = new Dictionary<int, string>();

    public Link Of(int id) {
      Link link;
      return links.TryGetValue(id, out link) ? link : null;
    }

    public bool Owns(Dictionary<int, int> owned, int id) {
      if (owned == null || id <= 0) return false;
      int fam;
      string el;
      if (!familyOf.TryGetValue(id, out fam) || !elementOf.TryGetValue(id, out el)) {
        int n;
        return owned.TryGetValue(id, out n) && n > 0;
      }
      foreach (KeyValuePair<int, int> kv in owned) {
        if (kv.Value <= 0) continue;
        int fam2;
        string el2;
        if (familyOf.TryGetValue(kv.Key, out fam2) && fam2 == fam && elementOf.TryGetValue(kv.Key, out el2) && string.Equals(el2, el, StringComparison.OrdinalIgnoreCase)) return true;
      }
      return false;
    }

    public static Label Mark(bool collab) {
      return new Label {
        Text = collab ? "C" : "B",
        AutoSize = false,
        Size = new Size(14, 12),
        Location = new Point(28, 30),
        BackColor = collab ? Color.FromArgb(230, 170, 50) : Color.FromArgb(186, 196, 206),
        ForeColor = Color.FromArgb(20, 16, 10),
        Font = new Font("Segoe UI", 7f, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleCenter
      };
    }

    public static CollabIndex Build(object[] rows) {
      var index = new CollabIndex();
      if (rows == null) return index;
      var skillOf = new Dictionary<int, int>();
      var nameOf = new Dictionary<int, string>();
      var famsBySkill = new Dictionary<int, List<int>>();
      var elemsByFam = new Dictionary<int, List<string>>();
      var idsByFamElem = new Dictionary<string, List<int>>();
      for (int i = 0; i < rows.Length; i++) {
        Dictionary<string, object> row = rows[i] as Dictionary<string, object>;
        if (row == null) continue;
        int id = Num(row, "id");
        int fam = Num(row, "familyid");
        int skill = Num(row, "skillgroup");
        string el = Convert.ToString(Get(row, "element")) ?? "";
        string name = Convert.ToString(Get(row, "name")) ?? "";
        if (id <= 0 || fam <= 0 || skill <= 0 || el.Length == 0) continue;
        index.familyOf[id] = fam;
        index.elementOf[id] = el;
        skillOf[id] = skill;
        nameOf[id] = name;
        List<int> fams;
        if (!famsBySkill.TryGetValue(skill, out fams)) {
          fams = new List<int>();
          famsBySkill[skill] = fams;
        }
        if (!fams.Contains(fam)) fams.Add(fam);
        List<string> elems;
        if (!elemsByFam.TryGetValue(fam, out elems)) {
          elems = new List<string>();
          elemsByFam[fam] = elems;
        }
        if (!elems.Contains(el)) elems.Add(el);
        string key = fam.ToString(CultureInfo.InvariantCulture) + "|" + el;
        List<int> ids;
        if (!idsByFamElem.TryGetValue(key, out ids)) {
          ids = new List<int>();
          idsByFamElem[key] = ids;
        }
        ids.Add(id);
      }
      foreach (KeyValuePair<int, List<int>> group in famsBySkill) {
        int skill = group.Key;
        List<int> fams = group.Value;
        if (fams.Count < 2 || !fams.Contains(skill)) continue;
        List<string> anchorElems;
        if (!elemsByFam.TryGetValue(skill, out anchorElems)) continue;
        for (int f = 0; f < fams.Count; f++) {
          int other = fams[f];
          if (other == skill) continue;
          List<string> otherElems;
          if (!elemsByFam.TryGetValue(other, out otherElems)) continue;
          bool otherIsCollab = otherElems.Count < anchorElems.Count;
          TagFamily(index, skillOf, nameOf, idsByFamElem, skill, other, !otherIsCollab);
          TagFamily(index, skillOf, nameOf, idsByFamElem, other, skill, otherIsCollab);
        }
      }
      return index;
    }

    static void TagFamily(CollabIndex index, Dictionary<int, int> skillOf, Dictionary<int, string> nameOf, Dictionary<string, List<int>> idsByFamElem, int fam, int partnerFam, bool collab) {
      foreach (KeyValuePair<int, int> kv in index.familyOf) {
        if (kv.Value != fam) continue;
        int id = kv.Key;
        int skill;
        if (!skillOf.TryGetValue(id, out skill)) continue;
        string el;
        if (!index.elementOf.TryGetValue(id, out el)) continue;
        string key = partnerFam.ToString(CultureInfo.InvariantCulture) + "|" + el;
        List<int> partners;
        if (!idsByFamElem.TryGetValue(key, out partners) || partners.Count == 0) continue;
        int partner = Best(partners);
        string partnerName = "";
        nameOf.TryGetValue(partner, out partnerName);
        index.links[id] = new Link { Collab = collab, PartnerId = partner, PartnerName = partnerName ?? "" };
      }
    }

    static int Best(List<int> ids) {
      int best = ids[0];
      for (int i = 1; i < ids.Count; i++) {
        int id = ids[i];
        bool awake = id % 100 >= 10;
        bool bestAwake = best % 100 >= 10;
        if (awake != bestAwake) {
          if (awake) best = id;
        } else if (id > best) best = id;
      }
      return best;
    }

    static int Num(Dictionary<string, object> row, string key) {
      int n;
      return int.TryParse(Convert.ToString(Get(row, key), CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
    }

    static object Get(Dictionary<string, object> row, string key) {
      object value;
      return row != null && row.TryGetValue(key, out value) ? value : null;
    }
  }
}
