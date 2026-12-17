using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RuneManagerModern {
  // ============================================================================================
  // Artefacts : reprise du classeur "Artifact tool 3.7.2022" (Excel de Jeremy).
  //
  // Score d'un artefact pour un monstre (feuille "Best mon for artifact", colonne AB) :
  //   pour chaque sous-stat : ROUND( ROUND(valeur / jet_moyen, 2) * points(categorie), 2 )
  //   categorie = note du monstre pour cette sous-stat : 3 -> 1 pt, 2 -> 0.5, 1 -> 0.25, 0 -> 0
  //   + malus -2 si la stat principale (PV/ATK/DEF plat) n'est pas preferee par le monstre
  //   Artefact d'element : seulement les monstres de cet element. Archetype : seulement cet archetype.
  // Les artefacts arrivent maintenant directement +15 : plus de montee de niveau. Le potentiel
  // de l'Excel se reduit a la conversion : si la plus faible sous-stat (ou la convertie) est
  // notee < 2, + points(2) - points(cette note).
  // Valeur actuelle du monstre : score de l'artefact qu'il porte deja dans ce slot (0 si vide).
  // Meilleur monstre : parmi les monstres pour qui l'artefact est une amelioration
  //   (potentiel > valeur actuelle, ou monstre qui le porte), celui au plus haut potentiel.
  // Action : marge = meilleur potentiel - 5 (seuil de garde +12/+15 de l'Excel) ; >= 0 Garder, sinon Vendre.
  //
  // Conversion recommandee (meme principe que la gemme recommandee des runes) : pour le meilleur
  // monstre, on cherche la sous-stat a convertir (la convertie si l'artefact en a deja une) et la
  // sous-stat cible (possible pour ce type d'artefact, absente de l'artefact) qui font gagner le
  // plus de points ; la cible garde le nombre de jets de la source. Pierre en stock = cadre rouge.
  //
  // Notes des monstres, par priorite : perso (artefacts-notes.tsv) > stats en jeu (fiche du
  // monstre -> Stats -> Artefacts, captee dans le log SWEX : getUnitStatsArtifactInfo) > Excel
  // (artifact-data.json embarque) > meta RTA (2 premieres sous-stats = 3, 2 suivantes = 2).
  // ============================================================================================
  public sealed class ArtifactEffect { public int Id; public string Name = ""; public double Avg; }

  public sealed class ArtifactSub {
    public int Id; public string Name = ""; public double Value; public int Rolls; public bool Converted;
    public string Text { get { return Name + " " + ArtifactEngine.Fmt(Value) + "%"; } }
  }

  public sealed class ArtifactMonster {
    public long UnitId; public int MasterId; public string Name = "", Element = "", Archetype = "", Pref = "Any", Source = "";
    public int Level, Stars, SkillCount;
    public string Family = "";   // nom de famille (Joker pour Lushen) : recherche par famille
    public bool NotOwned;         // element de la famille absent du compte (notable quand meme)
    public string[] Names = new string[0];   // noms de recherche (collab : nom collab + nom de la version Summoners War)
    // notes 0-3 par sous-stat : W = artefact d'element (slot 1), WT = artefact de type (slot 2) ; idem preference de stat principale
    public Dictionary<int,int> W = new Dictionary<int,int>(), WT = new Dictionary<int,int>(); public string PrefT = "Any";
    public Dictionary<int,int> Notes(int type) { return type == 2 ? WT : W; }
    public string PrefOf(int type) { return type == 2 ? PrefT : Pref; }
    public ArtifactRow Slot1, Slot2;          // artefact d'element (slot 1) et d'archetype (slot 2) portes
    public string BaseArchetype = "";         // archetype detecte (artefact porte, meta) avant notes
    public bool HasNotes { get { return W.Values.Any(v => v > 0) || WT.Values.Any(v => v > 0); } }
  }

  public sealed class ArtifactRow {
    public long Id; public int Type; public string Attribute = "", Archetype = "";
    public bool Intangible;   // element / type "intangible" (code 98) : se pose sur tous les monstres
    public int Rank, NaturalRank, Level; public string Main = ""; public double MainValue; public bool Locked;
    public List<ArtifactSub> Subs = new List<ArtifactSub>();
    public long UnitId; public int UnitMaster; public string EquippedOn = "";
    public int GameIndex = -1;   // place dans l'inventaire du jeu (tri Obtained : rid decroissant, 13 par ligne)
    public double PotAll = double.NaN;   // meilleur potentiel tous monstres confondus (compare au seuil de vente)
    public int Demand;
    public string Protect = "";   // auto-keep : "deck" (monstre dans un deck) ou "wb" (equipe World Boss)
           // monstres (avec notes) qui portent ce type/element et preferent cette stat principale
    // calcul
    public double CurrentScore = double.NaN, BestScore, BestPotential, BestCurrent, Margin;
    public string BestMon = "", Action = ""; public bool Useful; public ArtifactMonster BestMonster;
    // conversion recommandee (pour le meilleur monstre)
    public ArtifactSub ConvSource; public int ConvTarget; public double ConvValue, ConvPotential = double.NaN; public bool ConvInStock;
    public double ConvMin, ConvMax; public bool ConvSure;
    public int ConvStoneRank = 5;   // rarete de la pierre de conversion conseillee : la meilleure en stock, sinon legendaire (comme les gemmes des runes)   // ecart du jet de conversion ; ConvSure = meme le jet mini fait mieux que la stat actuelle
    public string Kind { get { return Type == 1 ? Attribute : Archetype; } }
    public bool Equipped { get { return UnitId > 0; } }
    public static string RankKey(int r) { return r >= 5 ? "legend" : r == 4 ? "hero" : r == 3 ? "rare" : r == 2 ? "magic" : "normal"; }
    // potentiel max : score apres la conversion conseillee (jet moyen), sinon le score actuel (conversion max)
    // Valeur comparee au seuil Keep/Sell ET affichee : le plus haut entre le potentiel tous monstres et la conversion conseillee.
    public double KeepValue { get { double v = PotAll; if (!double.IsNaN(ConvPotential) && (double.IsNaN(v) || ConvPotential > v)) v = ConvPotential; return v; } }
    public double PotMax { get { return !double.IsNaN(KeepValue) ? KeepValue : BestScore; } }
    public string SubText(int i) { return i < Subs.Count ? (Subs[i].Converted ? "⇄ " : "") + Subs[i].Text : ""; }   // ⇄ = sous-stat deja convertie
  }

  public static class ArtifactEngine {
    public static readonly Dictionary<int,ArtifactEffect> Effects = new Dictionary<int,ArtifactEffect>();
    static readonly Dictionary<string,Dictionary<string,object>> excelMonsters = new Dictionary<string,Dictionary<string,object>>(StringComparer.OrdinalIgnoreCase);
    static readonly double[] Pts = { 0, 0.25, 0.5, 1 };
    const double NonPreferredFlat = -2; const int ConvTarget = 2;
    // Seuil de vente : un artefact est garde si son meilleur potentiel (tous monstres) atteint ce seuil.
    public const double DefaultKeepThreshold = 5;
    static double keepThreshold = double.NaN;
    public static string ThresholdPath { get { return Path.Combine(Dir, "artefacts-seuil.txt"); } }
    public static double KeepThreshold {
      get {
        if (double.IsNaN(keepThreshold)) {
          keepThreshold = DefaultKeepThreshold; double v;
          try { if (File.Exists(ThresholdPath) && double.TryParse(File.ReadAllText(ThresholdPath).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > -50 && v < 100) keepThreshold = v; } catch { }
        }
        return keepThreshold;
      }
      set { keepThreshold = value; try { File.WriteAllText(ThresholdPath, value.ToString("0.##", CultureInfo.InvariantCulture)); } catch { } }
    }
    static bool loaded;
    // notes personnelles par unit_master_id (fichier artefacts-notes.tsv : id, pref, notes, archetype)
    public sealed class UserNote { public string Pref = "", PrefT = ""; public string Archetype = ""; public Dictionary<int,int> W = new Dictionary<int,int>(), WT = new Dictionary<int,int>(); }
    public static readonly Dictionary<int,UserNote> UserNotes = new Dictionary<int,UserNote>();

    internal static Dictionary<string,object> D(object o) { return o as Dictionary<string,object>; }
    internal static object[] A(object o) { var a = o as object[]; if (a != null) return a; var l = o as System.Collections.ArrayList; return l != null ? l.ToArray() : new object[0]; }
    internal static object G(Dictionary<string,object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
    internal static double F(object o) { if (o == null) return 0; try { return Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { double v; return double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0; } }
    internal static int I(object o) { return (int)Math.Round(F(o)); }
    internal static long L(object o) { if (o == null) return 0; try { return Convert.ToInt64(o, CultureInfo.InvariantCulture); } catch { return (long)F(o); } }
    internal static string S(object o) { return Convert.ToString(o, CultureInfo.InvariantCulture) ?? ""; }
    internal static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 }; }
    public static string Fmt(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

    static string Dir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
    public static string NotesPath { get { return Path.Combine(Dir, "artefacts-notes.tsv"); } }
    public static string GameStatsPath { get { return Path.Combine(Dir, "artefacts-stats-jeu.json"); } }
    public static string LivePath { get { return Path.Combine(Dir, "artefacts-live.jsonl"); } }

    public static void EnsureLoaded() {
      if (loaded) return; loaded = true;
      using (var st = typeof(ArtifactEngine).Assembly.GetManifestResourceStream("ArtifactData.json")) {
        if (st != null) {
          string text; using (var sr = new StreamReader(st, Encoding.UTF8)) text = sr.ReadToEnd();
          var root = D(Js().DeserializeObject(text));
          foreach (var e in A(G(root, "effects"))) { var d = D(e); var ef = new ArtifactEffect { Id = I(G(d, "id")), Name = S(G(d, "name")), Avg = F(G(d, "avg")) }; Effects[ef.Id] = ef; }
          foreach (var m in A(G(root, "monsters"))) { var d = D(m); if (d == null) continue; excelMonsters[S(G(d, "name")).Trim().ToLowerInvariant() + "|" + S(G(d, "element")).ToLowerInvariant()] = d; }
        }
      }
      LoadUserNotes();
      LoadGameStats();
    }

    public static void LoadUserNotes() {
      UserNotes.Clear();
      try {
        if (!File.Exists(NotesPath)) return;
        foreach (var line in File.ReadAllLines(NotesPath)) {
          var p = line.Split('\t'); int id; if (p.Length < 3 || !int.TryParse(p[0], out id)) continue;
          Func<string, Dictionary<int,int>> parse = txt => { var w = new Dictionary<int,int>(); foreach (var kv in txt.Split(',')) { var x = kv.Split(':'); int e, c; if (x.Length == 2 && int.TryParse(x[0], out e) && int.TryParse(x[1], out c)) w[e] = Math.Max(0, Math.Min(3, c)); } return w; };
          // ancien format (une seule liste) : la meme pour l'element et le type
          var we = parse(p[2]); bool split = p.Length > 5;
          UserNotes[id] = new UserNote { Pref = p[1], W = we, Archetype = p.Length > 3 ? p[3] : "", PrefT = split ? p[4] : p[1], WT = split ? parse(p[5]) : new Dictionary<int,int>(we) };
        }
      } catch { }
    }
    public static void SaveUserNotes() {
      try {
        Func<Dictionary<int,int>, string> fmt = w => string.Join(",", w.Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => x.Key + ":" + x.Value));
        var lines = UserNotes.OrderBy(k => k.Key).Select(k => k.Key + "\t" + k.Value.Pref + "\t" + fmt(k.Value.W) + "\t" + k.Value.Archetype + "\t" + k.Value.PrefT + "\t" + fmt(k.Value.WT));
        File.WriteAllLines(NotesPath, lines);
      } catch { }
    }

    // ---------------- stats en jeu (fiche du monstre -> Stats -> Artefacts) ----------------
    public sealed class GameStat {
      public int MasterId; public string Date = "";
      public readonly Dictionary<int,long>[] Main = { new Dictionary<int,long>(), new Dictionary<int,long>(), new Dictionary<int,long>() };   // [slot] effet -> nombre
      public readonly Dictionary<int,long>[] Sub = { new Dictionary<int,long>(), new Dictionary<int,long>(), new Dictionary<int,long>() };
      public long Total(int slot) { return Main[slot].Values.Sum(); }
      // part d'utilisation d'une sous-stat dans un slot (1 = element, 2 = type), en % de toutes les
      // sous-stats de ce slot : meme calcul que l'ecran "Artifact Engraving Statistics" du jeu
      public double Share(int effect, int slot) {
        long n, t = Sub[slot].Values.Sum(); return t > 0 && Sub[slot].TryGetValue(effect, out n) ? 100.0 * n / t : 0;
      }
    }
    public static readonly Dictionary<int,GameStat> GameStats = new Dictionary<int,GameStat>();
    public static string StatsLogPath = ""; public static long StatsLogOffset;
    public static void LoadGameStats() {
      GameStats.Clear();
      try {
        if (!File.Exists(GameStatsPath)) return;
        var root = D(Js().DeserializeObject(File.ReadAllText(GameStatsPath, Encoding.UTF8)));
        StatsLogPath = S(G(root, "log")); StatsLogOffset = L(G(root, "offset"));
        foreach (var x in A(G(root, "monsters"))) {
          var d = D(x); var gs = new GameStat { MasterId = I(G(d, "id")), Date = S(G(d, "date")) }; if (gs.MasterId <= 0) continue;
          foreach (var t in A(G(d, "main"))) { var v = A(t); if (v.Length == 3) { int s = I(v[0]); if (s >= 1 && s <= 2) gs.Main[s][I(v[1])] = L(v[2]); } }
          foreach (var t in A(G(d, "subs"))) { var v = A(t); if (v.Length == 3) { int s = I(v[0]); if (s >= 1 && s <= 2) gs.Sub[s][I(v[1])] = L(v[2]); } }
          GameStats[gs.MasterId] = gs;
        }
      } catch { }
    }
    public static void SaveGameStats() {
      try {
        var mons = GameStats.Values.OrderBy(g => g.MasterId).Select(g => new Dictionary<string,object> {
          { "id", g.MasterId }, { "date", g.Date },
          { "main", Enumerable.Range(1, 2).SelectMany(s => g.Main[s].Select(kv => new object[] { s, kv.Key, kv.Value })).ToArray() },
          { "subs", Enumerable.Range(1, 2).SelectMany(s => g.Sub[s].Select(kv => new object[] { s, kv.Key, kv.Value })).ToArray() } }).ToArray();
        var root = new Dictionary<string,object> { { "log", StatsLogPath }, { "offset", StatsLogOffset }, { "monsters", mons } };
        File.WriteAllText(GameStatsPath, Js().Serialize(root), new UTF8Encoding(false));
      } catch { }
    }
    // Reponse getUnitStatsArtifactInfo (la requete juste avant donne unit_master_id).
    public static bool CaptureGameStats(int masterId, Dictionary<string,object> resp) {
      if (masterId <= 0 || resp == null) return false;
      var pri = A(G(resp, "primary_effect")); var sec = A(G(resp, "secondary_effect"));
      if (pri.Length == 0 && sec.Length == 0) return false;
      var gs = new GameStat { MasterId = masterId, Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
      foreach (var x in pri) { var d = D(x); int s = I(G(d, "slot_id")); if (s >= 1 && s <= 2) gs.Main[s][I(G(d, "effect_id"))] = L(G(d, "count")); }
      foreach (var x in sec) { var d = D(x); int s = I(G(d, "slot_id")); if (s >= 1 && s <= 2) gs.Sub[s][I(G(d, "effect_id"))] = L(G(d, "count")); }
      GameStats[masterId] = gs;
      return true;
    }
    static bool FromGame(ArtifactMonster mon) {
      var gs = GameStatFor(mon.MasterId); if (gs == null) return false;
      for (int s = 1; s <= 2; s++) {
        var w = mon.Notes(s); int rank = 0;
        foreach (var kv in gs.Sub[s].OrderByDescending(x => x.Value)) {
          if (!Effects.ContainsKey(kv.Key)) continue;
          int cat = rank < 2 ? 3 : rank < 4 ? 2 : rank < 6 ? 1 : 0; if (cat == 0) break;
          w[kv.Key] = cat; rank++;
        }
        var tot = new Dictionary<string,double>();
        foreach (var kv in gs.Main[s]) { string k = kv.Key == 100 ? "HP" : kv.Key == 101 ? "ATK" : kv.Key == 102 ? "DEF" : null; if (k == null) continue; double o; tot.TryGetValue(k, out o); tot[k] = o + kv.Value; }
        if (s == 1) mon.Pref = PrefFromGame(tot); else mon.PrefT = PrefFromGame(tot);
      }
      return mon.HasNotes;
    }

    // ---------------- notes depuis la meta RTA ----------------
    static string Norm(string s) { return new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }
    static Dictionary<string,int> effectByNorm;
    static int EffectFromMetaName(string raw) {
      if (effectByNorm == null) { effectByNorm = new Dictionary<string,int>(); foreach (var e in Effects.Values) effectByNorm[Norm(e.Name)] = e.Id; }
      string n = Norm(raw); int id;
      if (effectByNorm.TryGetValue(n, out id)) return id;
      // formes courtes : "S3 ACC+", "S2 Recovery+", "S3/S4 CRIT DMG+", "First Attack CD+"
      var m = System.Text.RegularExpressions.Regex.Match(raw ?? "", @"^S(\d)(?:/S(\d))?\s*(ACC|Recovery|CRIT DMG)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
      if (m.Success) {
        string kind = m.Groups[3].Value.ToLowerInvariant(); string sk = m.Groups[2].Success ? "Skill 3/4" : "Skill " + m.Groups[1].Value;
        string full = "[" + sk + "] " + (kind == "acc" ? "Accuracy +" : kind == "recovery" ? "Recovery +" : "CRIT DMG +");
        if (effectByNorm.TryGetValue(Norm(full), out id)) return id;
      }
      if (n.StartsWith("firstattackcd")) return effectByNorm.TryGetValue(Norm("First Attack CRIT DMG +"), out id) ? id : 0;
      return 0;
    }
    static readonly Dictionary<int,Dictionary<string,object>> metaById = new Dictionary<int,Dictionary<string,object>>();
    static bool metaLoaded;
    static void EnsureMeta() {
      if (metaLoaded) return; metaLoaded = true;
      try {
        string p = Path.Combine(Dir, "assets", "rta", "rta-meta-top300.json");
        if (!File.Exists(p)) return;
        foreach (var x in A(G(D(Js().DeserializeObject(File.ReadAllText(p))), "monsters"))) { var d = D(x); int id = I(G(d, "id")); if (id > 0) metaById[id] = d; }
      } catch { }
    }
    // stats en jeu : une stat principale a plus de 50 % -> elle seule ; sinon les deux plus hautes (ex. 45 / 40 / 15 -> les deux premieres)
    static string PrefFromGame(Dictionary<string,double> tot) {
      var top = tot.Where(x => x.Value > 0).OrderByDescending(x => x.Value).ToList(); double sum = top.Sum(x => x.Value);
      if (top.Count == 0 || sum <= 0) return "Any";
      Func<string,string> full = k => k == "HP" ? "HP" : k == "ATK" ? "Attack" : "Defense";
      if (top[0].Value > sum * 0.5 || top.Count == 1) return full(top[0].Key);
      var pair = new[] { full(top[0].Key), full(top[1].Key) }.OrderBy(x => x == "Attack" ? 0 : x == "Defense" ? 1 : 2).ToArray();
      return pair[0] + "/" + pair[1];
    }
    static string PrefFromTotals(Dictionary<string,double> tot) {
      if (tot.Count == 0) return "Any";
      var top = tot.OrderByDescending(x => x.Value).ToList(); double sum = top.Sum(x => x.Value);
      if (sum <= 0) return "Any";
      Func<string,string> full = k => k == "HP" ? "HP" : k == "ATK" ? "Attack" : "Defense";
      if (top.Count > 1 && top[1].Value >= sum * 0.3) {
        var pair = new[] { full(top[0].Key), full(top[1].Key) }.OrderBy(x => x == "Attack" ? 0 : x == "Defense" ? 1 : 2).ToArray();
        return pair[0] + "/" + pair[1];
      }
      return full(top[0].Key);
    }
    static string PrefFromMain(string a, string b) {
      var tot = new Dictionary<string,double>();
      foreach (var s in new[] { a, b }) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s ?? "", @"(HP|ATK|DEF)\+\s*([\d.]+)%")) { double v = F(m.Groups[2].Value); string k = m.Groups[1].Value; double o; tot.TryGetValue(k, out o); tot[k] = o + v; }
      return PrefFromTotals(tot);
    }
    static bool FromMeta(int masterId, ArtifactMonster mon) {
      EnsureMeta(); Dictionary<string,object> d;
      if (!metaById.TryGetValue(masterId, out d) && !metaById.TryGetValue(Twin(masterId), out d)) return false;
      foreach (var key in new[] { "art_elem_subs", "art_type_subs" }) {
        int rank = 0; var w = mon.Notes(key == "art_elem_subs" ? 1 : 2);
        foreach (var part in S(G(d, key)).Split(',')) {
          string name = System.Text.RegularExpressions.Regex.Replace(part.Trim(), @"\s*[\d.]+%\s*$", ""); if (name.Length == 0) continue;
          int id = EffectFromMetaName(name); if (id <= 0) continue;
          int cat = rank < 2 ? 3 : 2; int old; w.TryGetValue(id, out old); w[id] = Math.Max(old, cat); rank++;
        }
      }
      mon.Pref = PrefFromMain(S(G(d, "art_elem_main")), ""); mon.PrefT = PrefFromMain(S(G(d, "art_type_main")), "");
      if (mon.Pref == "Any" && mon.PrefT != "Any") mon.Pref = mon.PrefT; else if (mon.PrefT == "Any") mon.PrefT = mon.Pref;
      string role = S(G(d, "role")).ToLowerInvariant(); if (role.Length > 0 && mon.Archetype.Length == 0) mon.Archetype = role;
      return mon.HasNotes;
    }
    public static string MetaRole(int masterId) { EnsureMeta(); Dictionary<string,object> d; return metaById.TryGetValue(masterId, out d) || metaById.TryGetValue(Twin(masterId), out d) ? S(G(d, "role")).ToLowerInvariant() : ""; }

    // Notes par defaut d'un monstre (stats en jeu, sinon Excel, sinon meta), sans les notes perso.
    public static void DefaultNotes(ArtifactMonster mon) {
      EnsureLoaded(); mon.W.Clear(); mon.WT.Clear(); mon.Pref = "Any"; mon.PrefT = "Any"; mon.Source = ""; mon.Archetype = mon.BaseArchetype;
      Dictionary<string,object> x;
      x = null; bool excel = false;
      foreach (var nm in mon.Names.Concat(new[] { mon.Name })) if (!string.IsNullOrEmpty(nm) && excelMonsters.TryGetValue(nm.Trim().ToLowerInvariant() + "|" + mon.Element, out x)) { excel = true; break; }
      if (excel) { string arch = S(G(x, "archetype")); if (arch.Length > 0 && mon.Archetype.Length == 0) mon.Archetype = arch; }
      if (FromGame(mon)) { mon.Source = "Jeu"; return; }
      if (excel) {
        // l'Excel n'a qu'une liste : la meme pour l'element et le type
        foreach (var kv in D(G(x, "w")) ?? new Dictionary<string,object>()) { int id; if (int.TryParse(kv.Key, out id)) { mon.W[id] = I(kv.Value); mon.WT[id] = I(kv.Value); } }
        mon.Pref = S(G(x, "pref")); mon.PrefT = mon.Pref; // vide = aucune preference : malus sur toute stat plate (comme l'Excel)
        string arch = S(G(x, "archetype")); if (arch.Length > 0) mon.Archetype = arch;
        mon.Source = "Excel";
      } else if (FromMeta(mon.MasterId, mon)) mon.Source = "Méta RTA";
    }
    public static void ApplyNotes(ArtifactMonster mon) {
      DefaultNotes(mon);
      UserNote u;
      if (UserNotes.TryGetValue(NoteKey(mon.MasterId), out u) || UserNotes.TryGetValue(mon.MasterId, out u) || UserNotes.TryGetValue(Twin(mon.MasterId), out u)) { mon.W = new Dictionary<int,int>(u.W); mon.WT = new Dictionary<int,int>(u.WT); mon.Pref = u.Pref ?? ""; mon.PrefT = u.PrefT ?? ""; if (!string.IsNullOrEmpty(u.Archetype)) mon.Archetype = u.Archetype; mon.Source = "Perso"; }
    }

    // ---------------- etat des artefacts : export SWEX + changements en direct ----------------
    static readonly string[] AttrNames = { "", "water", "fire", "wind", "light", "dark" };
    static readonly string[] StyleNames = { "", "attack", "defense", "hp", "support" };
    public static bool IsArtifactDict(Dictionary<string,object> d) {
      return d != null && d.ContainsKey("rid") && d.ContainsKey("pri_effect") && d.ContainsKey("sec_effects") && d.ContainsKey("type") && (d.ContainsKey("unit_style") || d.ContainsKey("attribute"));
    }
    static ArtifactRow ParseArtifact(Dictionary<string,object> d) {
      if (d == null) return null;
      var a = new ArtifactRow { Id = L(G(d, "rid")), Type = I(G(d, "type")), Rank = I(G(d, "rank")), NaturalRank = I(G(d, "natural_rank")), Level = I(G(d, "level")), Locked = I(G(d, "locked")) == 1, UnitId = L(G(d, "occupied_id")) };
      int at = I(G(d, "attribute")), st = I(G(d, "unit_style"));
      a.Attribute = at > 0 && at < AttrNames.Length ? AttrNames[at] : ""; a.Archetype = st > 0 && st < StyleNames.Length ? StyleNames[st] : "";
      a.Intangible = a.Type == 1 ? at == 98 : st == 98;
      var pri = A(G(d, "pri_effect")); if (pri.Length >= 2) { int pid = I(pri[0]); a.Main = pid == 100 ? "HP" : pid == 101 ? "ATK" : pid == 102 ? "DEF" : "?"; a.MainValue = F(pri[1]); }
      foreach (var s in A(G(d, "sec_effects"))) {
        var e = A(s); if (e.Length < 2) continue; int id = I(e[0]); ArtifactEffect ef; Effects.TryGetValue(id, out ef);
        a.Subs.Add(new ArtifactSub { Id = id, Name = ef != null ? ef.Name : "#" + id, Value = F(e[1]), Rolls = e.Length > 2 ? I(e[2]) : 0, Converted = (e.Length > 3 && I(e[3]) > 0) || (e.Length > 4 && I(e[4]) > 0) });   // [id, valeur, ameliorations, converti, nb de conversions]
      }
      return a;
    }
    // Garde seulement les champs utiles (comparaison stable, fichier compact).
    internal static Dictionary<string,object> Canon(Dictionary<string,object> a) {
      var r = new Dictionary<string,object>();
      foreach (var k in new[] { "rid", "type", "attribute", "unit_style", "natural_rank", "rank", "level", "pri_effect", "sec_effects", "locked", "occupied_id" }) { object v; if (a.TryGetValue(k, out v)) r[k] = v; }
      return r;
    }
    sealed class UnitInfo { public long Id; public int Master, Level, Stars, Skills; }
    sealed class Craft { public int Type, Kind, Rank, Effect, Qty; }
    // Etat courant : relu seulement quand l'export change, puis modifie par les evenements en direct.
    sealed class BaseState {
      public string Stamp = ""; public long WizardId;
      public readonly Dictionary<long,UnitInfo> Units = new Dictionary<long,UnitInfo>();
      public readonly Dictionary<long,Dictionary<string,object>> Arts = new Dictionary<long,Dictionary<string,object>>();
      public readonly List<Craft> Crafts = new List<Craft>();
      public int CoreFragments;
    }
    static BaseState state;
    static Dictionary<int,Dictionary<string,object>> catalog;
    static string catalogPathLoaded = "";
    public static long WizardId { get { return state == null ? 0 : state.WizardId; } }
    public static bool HasState { get { return state != null; } }
    internal static Dictionary<string,object> StateArt(long rid) { Dictionary<string,object> d; return state != null && state.Arts.TryGetValue(rid, out d) ? d : null; }
    // Reevaluation (fragments de noyau) : meme artefact, meme niveau, au moins 2 sous-stats changees.
    // Une amelioration change le niveau ; une conversion ne change qu'une sous-stat.
    internal static bool LooksReappraised(Dictionary<string,object> old, Dictionary<string,object> now) {
      if (old == null || now == null) return false;
      if (I(G(old, "level")) != I(G(now, "level")) || I(G(old, "type")) != I(G(now, "type"))) return false;
      var po = A(G(old, "pri_effect")); var pn = A(G(now, "pri_effect"));
      if (po.Length < 1 || pn.Length < 1 || I(po[0]) != I(pn[0])) return false;
      var so = A(G(old, "sec_effects")); var sn = A(G(now, "sec_effects"));
      if (sn.Length < 2) return false;
      int diff = Math.Abs(so.Length - sn.Length);
      for (int i = 0; i < Math.Min(so.Length, sn.Length); i++) {
        var a = A(so[i]); var b = A(sn[i]);
        if (a.Length < 2 || b.Length < 2 || I(a[0]) != I(b[0]) || Math.Abs(F(a[1]) - F(b[1])) > 0.001) diff++;
      }
      return diff >= 2;
    }
    public sealed class Reappraisal {
      public ArtifactRow Before, After;
      static double P(ArtifactRow r) { return r == null || double.IsNaN(r.KeepValue) ? double.MinValue : r.KeepValue; }
      public bool TakeAfter { get { return P(After) > P(Before); } }
    }
    // Note le candidat comme l'artefact actuel (memes monstres, memes notes) pour comparer avant / apres.
    public static Reappraisal CompareReappraisal(Analysis res, Dictionary<string,object> cand) {
      if (res == null || cand == null) return null;
      long rid = L(G(cand, "rid")); var cur = res.Artifacts.FirstOrDefault(x => x.Id == rid); if (cur == null) return null;
      var after = ParseArtifact(cand); if (after == null) return null;
      after.UnitId = cur.UnitId; after.UnitMaster = cur.UnitMaster; after.EquippedOn = cur.EquippedOn; after.GameIndex = cur.GameIndex; after.Locked = cur.Locked;
      Evaluate(after, res.Monsters.Where(m => m.HasNotes).ToList(), res.ByUnit);
      Conversion(after);
      return new Reappraisal { Before = cur, After = after };
    }
    // ---- monstres collab : meme groupe de competences que leur version Summoners War (Gandalf / Old Wood, RYU / Douglas...).
    // Les deux partagent stats en jeu, notes perso, Excel et meta ; le nom affiche est "Collab/Version SW".
    static readonly Dictionary<int,int> twinOf = new Dictionary<int,int>();
    static readonly Dictionary<int,string> pairName = new Dictionary<int,string>();
    static readonly Dictionary<int,string[]> pairNames = new Dictionary<int,string[]>();
    public static int Twin(int masterId) { int t; return twinOf.TryGetValue(masterId, out t) ? t : 0; }
    // cle commune des notes perso d'un monstre et de son jumeau
    public static int NoteKey(int masterId) { int t = Twin(masterId); return t > 0 ? Math.Min(masterId, t) : masterId; }
    public static GameStat GameStatFor(int masterId) {
      GameStat a, b; GameStats.TryGetValue(masterId, out a); int t = Twin(masterId); if (t > 0) GameStats.TryGetValue(t, out b); else b = null;
      if (a == null) return b; if (b == null) return a; return string.CompareOrdinal(b.Date, a.Date) > 0 ? b : a;   // le releve le plus recent
    }
    static string StripElement(string name) {
      foreach (var e in new[] { "Water ", "Fire ", "Wind ", "Light ", "Dark " }) if (name.StartsWith(e, StringComparison.OrdinalIgnoreCase) && name.Length > e.Length) return name.Substring(e.Length);
      return name;
    }
    static void BuildTwins() {
      twinOf.Clear(); pairName.Clear(); pairNames.Clear();
      // par groupe de competences : familles differentes, meme element et meme suffixe d'id (x11 <-> x11...)
      foreach (var grp in catalog.Values.GroupBy(c => I(G(c, "skillgroup")))) {
        if (grp.Key <= 0) continue;
        var fams = grp.GroupBy(c => I(G(c, "familyid"))).Where(f => f.Count(c => I(G(c, "id")) % 100 >= 11 && I(G(c, "id")) % 100 <= 15) >= 2).ToList();
        if (fams.Count != 2) continue;
        var collab = fams.FirstOrDefault(f => f.Key == grp.Key) ?? fams.OrderBy(f => f.Key).First(); var sw = fams.First(f => f != collab);
        foreach (var c in collab) {
          int id = I(G(c, "id")); var other = sw.FirstOrDefault(x => I(G(x, "id")) % 100 == id % 100 && S(G(x, "element")) == S(G(c, "element")));
          if (other == null) continue; int oid = I(G(other, "id"));
          string cn = StripElement(S(G(c, "name"))), sn = StripElement(S(G(other, "name")));
          twinOf[id] = oid; twinOf[oid] = id;
          string pn = cn + "/" + sn; pairName[id] = pn; pairName[oid] = pn;
          var names = new[] { S(G(c, "name")), cn, S(G(other, "name")), sn }; pairNames[id] = names; pairNames[oid] = names;
        }
      }
    }
    // fragments de noyau d'artefact (inventaire : type 75, id 2) ; 10 par reevaluation
    public static int CoreFragments { get { return state == null ? 0 : state.CoreFragments; } }

    static string FileStamp(string path) { var fi = new FileInfo(path); return fi.FullName + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; }
    // Charge l'export si besoin. true si l'etat a ete (re)lu.
    public static bool EnsureState(string jsonPath, string catalogPath) {
      EnsureLoaded();
      string stamp = FileStamp(jsonPath);
      if (catalog == null || catalogPathLoaded != catalogPath) {
        catalog = new Dictionary<int,Dictionary<string,object>>(); catalogPathLoaded = catalogPath;
        try { foreach (var x in A(Js().DeserializeObject(File.ReadAllText(catalogPath)))) { var d = D(x); int id = I(G(d, "id")); if (id > 0) catalog[id] = d; } } catch { }
        try { BuildTwins(); } catch { }
      }
      if (state != null && state.Stamp == stamp) return false;
      string text; using (var fs = new FileStream(jsonPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var sr = new StreamReader(fs, Encoding.UTF8)) text = sr.ReadToEnd();
      var root = D(Js().DeserializeObject(text));
      var st = new BaseState { Stamp = stamp };
      st.WizardId = L(G(D(G(root, "wizard_info")), "wizard_id"));
      foreach (var ux in A(G(root, "unit_list"))) {
        var u = D(ux); if (u == null) continue;
        var ui = new UnitInfo { Id = L(G(u, "unit_id")), Master = I(G(u, "unit_master_id")), Level = I(G(u, "unit_level")), Stars = I(G(u, "class")), Skills = A(G(u, "skills")).Length };
        st.Units[ui.Id] = ui;
        foreach (var ax in A(G(u, "artifacts"))) { var d = D(ax); if (d == null) continue; d = Canon(d); d["occupied_id"] = ui.Id; st.Arts[L(G(d, "rid"))] = d; }
      }
      foreach (var ax in A(G(root, "artifacts"))) { var d = D(ax); if (d == null) continue; d = Canon(d); d["occupied_id"] = 0L; st.Arts[L(G(d, "rid"))] = d; }
      foreach (var cx in A(G(root, "artifact_crafts"))) {
        var d = D(cx); string m = S(G(d, "master_id")); if (m.Length != 12) continue;
        // 1 | type (01 element / 02 archetype) | attribut | archetype | rang | effet
        int type = int.Parse(m.Substring(1, 2)), attr = int.Parse(m.Substring(3, 2)), arch = int.Parse(m.Substring(5, 2)), rank = int.Parse(m.Substring(7, 2)), eff = int.Parse(m.Substring(9, 3));
        st.Crafts.Add(new Craft { Type = type, Kind = type == 1 ? attr : arch, Rank = rank, Effect = eff, Qty = I(G(d, "quantity")) });
      }
      foreach (var ix in A(G(root, "inventory_info"))) { var d = D(ix); if (d != null && I(G(d, "item_master_type")) == 75 && I(G(d, "item_master_id")) == 2) st.CoreFragments = I(G(d, "item_quantity")); }
      state = st;
      ArtifactLive.Bind(stamp);
      foreach (var ev in ArtifactLive.Events.ToList()) ApplyEvent(ev, false);
      return true;
    }

    // ---- evenements en direct (appliques a l'etat ; ArtifactLive les enregistre) ----
    // Retourne true si l'etat a change.
    internal static bool ApplyEvent(Dictionary<string,object> ev, bool record) {
      if (state == null || ev == null) return false;
      string op = S(G(ev, "op")); bool changed = false;
      if (op == "up") {
        var a = D(G(ev, "a")); long rid = L(G(a, "rid")); if (rid <= 0) return false;
        Dictionary<string,object> old; state.Arts.TryGetValue(rid, out old);
        var copy = new Dictionary<string,object>(a);
        if (!copy.ContainsKey("occupied_id")) copy["occupied_id"] = old != null ? G(old, "occupied_id") : (object)0L;
        var js = Js();
        if (old == null || js.Serialize(Canon(old)) != js.Serialize(Canon(copy))) { state.Arts[rid] = Canon(copy); changed = true; }
      } else if (op == "unit") {
        long uid = L(G(ev, "u")); var rids = new HashSet<long>(A(G(ev, "rids")).Select(L));
        foreach (var kv in state.Arts) {
          long occ = L(G(kv.Value, "occupied_id"));
          if (occ == uid && !rids.Contains(kv.Key)) { kv.Value["occupied_id"] = 0L; changed = true; }
          else if (rids.Contains(kv.Key) && occ != uid) { kv.Value["occupied_id"] = uid; changed = true; }
        }
      } else if (op == "del") {
        foreach (var x in A(G(ev, "rids"))) if (state.Arts.Remove(L(x))) changed = true;
      }
      if (changed && record) ArtifactLive.Record(ev);
      return changed;
    }

    public sealed class Analysis {
      public List<ArtifactRow> Artifacts = new List<ArtifactRow>();
      public List<ArtifactMonster> Monsters = new List<ArtifactMonster>();
      public Dictionary<long,ArtifactMonster> ByUnit = new Dictionary<long,ArtifactMonster>();
    }

    // Recherche par famille : tous les elements eveilles (et 2e eveil) des familles dont le nom contient q,
    // y compris ceux absents du compte (monstres "fictifs", notes appliquees, pour pouvoir les noter d'avance).
    public static List<ArtifactMonster> FamilyMonsters(string q, IEnumerable<ArtifactMonster> owned) {
      var res = new List<ArtifactMonster>();
      if (catalog == null || string.IsNullOrWhiteSpace(q) || q.Trim().Length < 3) return res;
      q = q.Trim();
      var have = new HashSet<int>(owned.Select(m => NoteKey(m.MasterId)));   // owned = tous les monstres du compte (voir OwnedExtras)
      foreach (var c in catalog.Values) {
        string fam = S(G(c, "family")); int id = I(G(c, "id")); int sub = id % 100;
        if (fam.Length == 0 || fam.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
        if (!((sub >= 11 && sub <= 15) || (sub >= 31 && sub <= 35))) continue;   // eveille / 2e eveil seulement
        if (!have.Add(NoteKey(id))) continue;
        var m = new ArtifactMonster { MasterId = id, Name = pairName.ContainsKey(id) ? pairName[id] : S(G(c, "name")), Names = pairNames.ContainsKey(id) ? pairNames[id] : new[] { S(G(c, "name")) }, Element = S(G(c, "element")).ToLowerInvariant(), Family = fam, NotOwned = true };
        m.Archetype = MetaRole(id); m.BaseArchetype = m.Archetype;
        ApplyNotes(m);
        res.Add(m);
      }
      return res;
    }
    // Monstres du compte qui ne sont pas dans la liste notee (moins de 5 etoiles et sans artefact) :
    // un exemplaire par monstre (collab = version SW), notes appliquees, pour la recherche.
    public static int NaturalStars(int masterId) { Dictionary<string,object> c; return catalog != null && catalog.TryGetValue(masterId, out c) ? I(G(c, "stars")) : 0; }
    public static List<ArtifactMonster> OwnedExtras(Analysis res) {
      var listed = new HashSet<int>(res.Monsters.Select(m => NoteKey(m.MasterId)));
      var best = new Dictionary<int,ArtifactMonster>();
      foreach (var m in res.ByUnit.Values) {
        int k = NoteKey(m.MasterId); if (listed.Contains(k)) continue;
        ArtifactMonster prev; if (!best.TryGetValue(k, out prev) || m.Stars * 100 + m.Level > prev.Stars * 100 + prev.Level) best[k] = m;
      }
      foreach (var m in best.Values) { if (m.Archetype.Length == 0) m.Archetype = MetaRole(m.MasterId); if (m.BaseArchetype.Length == 0) m.BaseArchetype = m.Archetype; ApplyNotes(m); }
      return best.Values.ToList();
    }
    public static Analysis Analyze(string jsonPath, string catalogPath) {
      EnsureState(jsonPath, catalogPath);
      var res = new Analysis();
      var byUnit = new Dictionary<long,ArtifactMonster>();
      foreach (var ui in state.Units.Values) {
        Dictionary<string,object> c; catalog.TryGetValue(ui.Master, out c);
        byUnit[ui.Id] = new ArtifactMonster { UnitId = ui.Id, MasterId = ui.Master, Name = pairName.ContainsKey(ui.Master) ? pairName[ui.Master] : c != null ? S(G(c, "name")) : "#" + ui.Master, Names = pairNames.ContainsKey(ui.Master) ? pairNames[ui.Master] : new[] { c != null ? S(G(c, "name")) : "" }, Element = c != null ? S(G(c, "element")).ToLowerInvariant() : "", Family = c != null ? S(G(c, "family")) : "", Level = ui.Level, Stars = ui.Stars, SkillCount = ui.Skills };
      }
      foreach (var d in state.Arts.Values) {
        var a = ParseArtifact(d); if (a == null) continue;
        ArtifactMonster mon;
        if (a.UnitId > 0 && byUnit.TryGetValue(a.UnitId, out mon)) {
          a.UnitMaster = mon.MasterId; a.EquippedOn = mon.Name;
          if (a.Type == 1) mon.Slot1 = a; else mon.Slot2 = a;
          if (a.Type == 2 && a.Archetype.Length > 0) mon.Archetype = a.Archetype;
        } else a.UnitId = 0;
        res.Artifacts.Add(a);
      }
      var bestByMaster = new Dictionary<int,ArtifactMonster>();
      // un seul exemplaire par monstre : celui qui porte le plus d'artefacts, puis le plus haut niveau
      Func<ArtifactMonster,int> weight = m => (m.Slot1 != null ? 1000 : 0) + (m.Slot2 != null ? 1000 : 0) + m.Stars * 100 + m.Level;
      foreach (var mon in byUnit.Values) {
        if (mon.Stars < 5 && mon.Slot1 == null && mon.Slot2 == null) continue;
        ArtifactMonster prev;
        int key = NoteKey(mon.MasterId);   // un collab et sa version SW comptent comme le meme monstre
        if (!bestByMaster.TryGetValue(key, out prev) || weight(mon) > weight(prev)) bestByMaster[key] = mon;
      }
      foreach (var mon in bestByMaster.Values) {
        if (mon.Archetype.Length == 0) mon.Archetype = MetaRole(mon.MasterId);
        mon.BaseArchetype = mon.Archetype;
        res.Monsters.Add(mon);
      }
      res.ByUnit = byUnit;
      AssignGameIndex(res);
      Reevaluate(res);
      return res;
    }
    // Recalcule notes + scores (apres modification des notes ou des stats en jeu).
    public static void Reevaluate(Analysis res) {
      protectionStamp = ProtectionKey();
      foreach (var mon in res.Monsters) ApplyNotes(mon);
      var scoring = res.Monsters.Where(m => m.HasNotes).ToList();
      foreach (var a in res.Artifacts) {
        a.CurrentScore = double.NaN; a.PotAll = double.NaN; a.Protect = ""; a.BestMonster = null; a.BestMon = ""; a.Action = ""; a.Useful = false;
        a.ConvSource = null; a.ConvTarget = 0; a.ConvValue = 0; a.ConvPotential = double.NaN; a.ConvInStock = false;
        Evaluate(a, scoring, res.ByUnit);
        ApplyProtection(a);
        Conversion(a);
        if (!double.IsNaN(a.KeepValue) && a.BestMonster != null) { a.Margin = R2(a.KeepValue - KeepThreshold); if (a.Protect.Length == 0) a.Action = a.Margin >= 0 ? "Keep" : "Sell"; }
        a.Demand = scoring.Count(m => Fits(a, m) && Prefers(m.PrefOf(a.Type), a.Main));
      }
    }
    // Auto-keep (comme les runes) : artefacts portes par un monstre d'un deck du compte, ou par un monstre
    // des equipes 1 a 3 du World Boss (artefacts du plan World Boss inclus).
    public static readonly HashSet<long> WorldBossUnitIds = new HashSet<long>(), WorldBossArtifactIds = new HashSet<long>();
    static string protectionStamp = "";
    public static string ProtectionKey() {
      long h = 17; foreach (long id in RuneEngine.LiveDeckUnitIds.OrderBy(x => x)) h = h * 31 + id; h = h * 31 + 7;
      foreach (long id in WorldBossUnitIds.OrderBy(x => x)) h = h * 31 + id; h = h * 31 + 7;
      foreach (long id in WorldBossArtifactIds.OrderBy(x => x)) h = h * 31 + id; h = h * 31 + 7;
      foreach (long id in RuneEngine.ProtectedArtifactIds.OrderBy(x => x)) h = h * 31 + id;
      return h.ToString(CultureInfo.InvariantCulture);
    }
    // Les 3 dernieres attaques World Boss du log : tous leurs monstres (20 par attaque). false si aucune attaque vue.
    public static bool SetWorldBossFromEvents(IEnumerable<string> events) {
      var decks = new List<List<long>>();
      if (events != null) foreach (string json in events) {
        if (string.IsNullOrWhiteSpace(json) || json.IndexOf("\"command\":\"BattleWorldBossStart_v2\"", StringComparison.OrdinalIgnoreCase) < 0) continue;
        try {
          var root = D(Js().DeserializeObject(json)); if (root == null || G(root, "ret_code") != null) continue;
          var ids = A(G(root, "unit_id_list")).Select(x => { var d = D(x); return d == null ? L(x) : L(G(d, "unit_id")); }).Where(x => x > 0).ToList();
          if (ids.Count > 0) decks.Add(ids);
        } catch { }
      }
      if (decks.Count == 0) return false;
      foreach (var deck in decks.Skip(Math.Max(0, decks.Count - 3))) foreach (long id in deck) WorldBossUnitIds.Add(id);
      return true;
    }
    public static bool ProtectionChanged() { return ProtectionKey() != protectionStamp; }
    static void ApplyProtection(ArtifactRow a) {
      if ((a.UnitId > 0 && RuneEngine.LiveDeckUnitIds.Contains(a.UnitId)) || RuneEngine.ProtectedArtifactIds.Contains(a.Id)) a.Protect = "deck";
      else if ((a.UnitId > 0 && WorldBossUnitIds.Contains(a.UnitId)) || WorldBossArtifactIds.Contains(a.Id)) a.Protect = "wb";
      if (a.Protect.Length > 0) a.Action = "Keep";
    }
    // Inventaire du jeu, tri Obtained : le plus recent (rid le plus haut) en premier, 13 artefacts par ligne.
    public static void AssignGameIndex(Analysis res) {
      var order = res.Artifacts.OrderByDescending(x => x.Id).ToList();
      for (int i = 0; i < order.Count; i++) order[i].GameIndex = i;
    }
    // Classement des monstres pour un artefact (feuille "Best mon for artifact").
    public sealed class Candidate { public ArtifactMonster Monster; public double Score, Potential, Current; public bool Useful, Owner; public double Gain { get { return Score - Current; } } }
    public static List<Candidate> Candidates(Analysis res, ArtifactRow a) {
      ArtifactMonster owner; res.ByUnit.TryGetValue(a.UnitId, out owner);
      var list = new List<Candidate>();
      foreach (var m in res.Monsters.Where(x => x.HasNotes)) {
        double sc = Score(a, m); if (double.IsNaN(sc)) continue;
        double pot = Potential(a, m, sc), cur = CurrentFor(a, m); bool own = owner != null && owner.MasterId == m.MasterId;
        list.Add(new Candidate { Monster = m, Score = sc, Potential = pot, Current = cur, Owner = own, Useful = R2(pot) > R2(cur) || own });
      }
      return list.OrderByDescending(c => c.Useful).ThenByDescending(c => c.Potential).ThenBy(c => c.Current).ToList();
    }

    public static bool Fits(ArtifactRow a, ArtifactMonster m) {
      if (a.Intangible) return true;
      return a.Type == 1 ? a.Attribute.Length > 0 && string.Equals(a.Attribute, m.Element, StringComparison.OrdinalIgnoreCase)
                         : a.Archetype.Length > 0 && string.Equals(a.Archetype, m.Archetype, StringComparison.OrdinalIgnoreCase);
    }
    // [Skill 3] / [Skill 4] / [Skill 3/4] CRIT DMG : la 3/4 compte comme une 3 et comme une 4 (on garde la meilleure note) ;
    // un monstre a 3 competences n'a pas de competence 4 (la 4 ne vaut rien, la 3/4 vaut la 3).
    public const int S3Crit = 402, S4Crit = 403, S34Crit = 410;
    static int Raw(Dictionary<int,int> w, int effect) { int c; return w.TryGetValue(effect, out c) ? Math.Max(0, Math.Min(3, c)) : 0; }
    public static int Cat(ArtifactMonster m, int effect, int type) {
      var w = m.Notes(type); bool hasS4 = m.SkillCount == 0 || m.SkillCount >= 4;
      if (effect == S4Crit) return hasS4 ? Raw(w, S4Crit) : 0;
      if (effect == S3Crit) return hasS4 ? Raw(w, S3Crit) : Math.Max(Raw(w, S3Crit), Raw(w, S34Crit));   // 3 competences : la 3 = la 3/4
      if (effect == S34Crit) return Math.Max(Raw(w, S34Crit), Math.Max(Raw(w, S3Crit), hasS4 ? Raw(w, S4Crit) : 0));
      return Raw(w, effect);
    }
    public static bool Prefers(string pref, string main) {
      if (pref == "Any") return true;
      if (string.IsNullOrEmpty(pref)) return false;
      if (main == "HP") return pref == "HP" || pref == "Defense/HP" || pref == "Attack/HP";
      if (main == "DEF") return pref == "Defense" || pref == "Defense/HP" || pref == "Attack/Defense";
      if (main == "ATK") return pref == "Attack" || pref == "Attack/Defense" || pref == "Attack/HP";
      return true;
    }
    static double R2(double v) { return Math.Round(v, 2, MidpointRounding.AwayFromZero); }
    public static double RollsOf(ArtifactSub s) { ArtifactEffect e; return Effects.TryGetValue(s.Id, out e) && e.Avg > 0 ? R2(s.Value / e.Avg) : 0; }
    public static double Score(ArtifactRow a, ArtifactMonster m) {
      if (!Fits(a, m)) return double.NaN;
      double sum = 0;
      foreach (var s in a.Subs) sum += R2(RollsOf(s) * Pts[Cat(m, s.Id, a.Type)]);
      if (!Prefers(m.PrefOf(a.Type), a.Main)) sum += NonPreferredFlat;
      return R2(sum);
    }
    public static double Potential(ArtifactRow a, ArtifactMonster m, double score) {
      if (double.IsNaN(score)) return double.NaN;
      var conv = a.Subs.FirstOrDefault(s => s.Converted);
      int worst = conv != null ? Cat(m, conv.Id, a.Type) : (a.Subs.Count > 0 ? a.Subs.Min(s => Cat(m, s.Id, a.Type)) : 0);
      double p = score;
      if (worst < ConvTarget) p += 1.0 * (Pts[ConvTarget] - Pts[worst]);
      return R2(p);
    }
    static double CurrentFor(ArtifactRow a, ArtifactMonster m) {
      if (a.UnitId > 0 && a.UnitId == m.UnitId) return Score(a, m);
      var worn = a.Type == 1 ? m.Slot1 : m.Slot2;
      if (worn == null) return 0;
      double s = Score(worn, m); return double.IsNaN(s) ? 0 : s;
    }
    static void Evaluate(ArtifactRow a, List<ArtifactMonster> mons, Dictionary<long,ArtifactMonster> byUnit) {
      ArtifactMonster owner; byUnit.TryGetValue(a.UnitId, out owner);
      if (owner != null) a.CurrentScore = owner.HasNotes ? Score(a, owner) : double.NaN;
      double bestPotAll = double.NaN;
      ArtifactMonster best = null; double bestPot = double.MinValue, bestCur = 0, bestScore = 0; bool bestUseful = false;
      foreach (var m in mons) {
        double sc = Score(a, m); if (double.IsNaN(sc)) continue;
        double pot = Potential(a, m, sc), cur = CurrentFor(a, m);
        bool isOwner = owner != null && owner.MasterId == m.MasterId;
        bool useful = R2(pot) > R2(cur) || isOwner;
        if (double.IsNaN(bestPotAll) || pot > bestPotAll) bestPotAll = pot;
        bool better;
        if (best == null) better = true;
        else if (useful != bestUseful) better = useful;
        else if (pot != bestPot) better = pot > bestPot;
        else if (cur != bestCur) better = cur < bestCur;
        else better = isOwner;
        if (better) { best = m; bestPot = pot; bestCur = cur; bestScore = sc; bestUseful = useful; }
      }
      if (best == null) { a.BestMon = "—"; a.Action = "Sell"; a.Margin = double.NaN; a.BestPotential = double.NaN; a.BestScore = double.NaN; return; }
      a.BestMonster = best; a.BestMon = best.Name; a.BestPotential = bestPot; a.BestScore = bestScore; a.BestCurrent = bestCur; a.Useful = bestUseful;
      a.PotAll = bestPotAll; a.Margin = R2(bestPotAll - KeepThreshold);
      a.Action = a.Margin >= 0 ? "Keep" : "Sell";
    }

    // Sous-stats possibles par type : 2xx communes, 3xx element, 4xx archetype.
    public static bool EffectAllowed(int type, int effect) { return effect < 300 || (type == 1 ? effect < 400 : effect >= 400); }
    // Ecart d'un jet par sous-stat (releve sur les artefacts non convertis de l'export : valeur a +0 amelioration).
    // Une conversion relance la stat avec le meme nombre d'ameliorations : n jets -> n x [mini, maxi].
    static readonly Dictionary<int,double[]> RollRange = new Dictionary<int,double[]> {
      { 200, new[] { 10.0, 14 } }, { 201, new[] { 10.0, 14 } }, { 202, new[] { 9.0, 13 } }, { 204, new[] { 3.0, 5 } }, { 205, new[] { 2.0, 4 } },
      { 206, new[] { 4.0, 6 } }, { 208, new[] { 2.0, 4 } }, { 209, new[] { 2.0, 4 } }, { 210, new[] { 2.0, 4 } }, { 214, new[] { 2.0, 4 } },
      { 215, new[] { 5.0, 8 } }, { 216, new[] { 4.0, 6 } }, { 217, new[] { 4.0, 6 } }, { 218, new[] { 0.2, 0.3 } }, { 219, new[] { 2.0, 4 } },
      { 220, new[] { 2.0, 4 } }, { 221, new[] { 25.0, 40 } }, { 222, new[] { 4.0, 6 } }, { 223, new[] { 8.0, 12 } }, { 224, new[] { 2.0, 4 } },
      { 225, new[] { 2.0, 4 } }, { 226, new[] { 3.0, 5 } },
      { 300, new[] { 3.0, 5 } }, { 301, new[] { 3.0, 5 } }, { 302, new[] { 3.0, 5 } }, { 303, new[] { 3.0, 5 } }, { 304, new[] { 3.0, 5 } },
      { 305, new[] { 4.0, 6 } }, { 306, new[] { 4.0, 6 } }, { 307, new[] { 4.0, 6 } }, { 308, new[] { 4.0, 6 } }, { 309, new[] { 4.0, 6 } } };
    // nombre de jets d'une sous-stat : 1 + ameliorations ; une stat convertie revient a 0 amelioration dans l'export,
    // on prend alors le nombre de jets que sa valeur represente
    public static int JetsOf(ArtifactSub s) { ArtifactEffect e; int byValue = Effects.TryGetValue(s.Id, out e) && e.Avg > 0 ? (int)Math.Round(s.Value / e.Avg, MidpointRounding.AwayFromZero) : 1; return Math.Max(1, Math.Max(s.Rolls + 1, byValue)); }
    public static double[] RangeOf(int effect) {
      double[] r; if (RollRange.TryGetValue(effect, out r)) return r;
      if (effect >= 400) return new[] { 4.0, 6 };
      ArtifactEffect e; double avg = Effects.TryGetValue(effect, out e) ? e.Avg : 0; return new[] { avg * 2 / 3, avg * 4 / 3 };
    }
    static void Conversion(ArtifactRow a) {
      var m = a.BestMonster; if (m == null || a.Subs.Count == 0) return;
      var conv = a.Subs.FirstOrDefault(s => s.Converted);
      var sources = conv != null ? new List<ArtifactSub> { conv } : a.Subs;
      double bestGain = 0; ArtifactSub src = null; int tgt = 0, bestRank = 5; double tgtVal = 0, tMin = 0, tMax = 0; bool stock = false, sure = false;
      foreach (var s in sources) {
        if (RollsOf(s) <= 0) continue;
        double cost = R2(RollsOf(s) * Pts[Cat(m, s.Id, a.Type)]);
        int n = JetsOf(s);
        foreach (var e in Effects.Values) {
          if (e.Id == s.Id || !EffectAllowed(a.Type, e.Id) || a.Subs.Any(x => x.Id == e.Id) || e.Avg <= 0) continue;
          int c = Cat(m, e.Id, a.Type); if (c <= 0) continue;
          var rg = RangeOf(e.Id); double lo = n * rg[0], hi = n * rg[1], val = n * e.Avg;
          double gain = R2(R2(val / e.Avg) * Pts[c]) - cost; if (gain <= 0.004) continue;   // gain attendu (jet moyen)
          int stockRank = StockRank(a, e.Id); bool inStock = stockRank > 0, isSure = R2(R2(lo / e.Avg) * Pts[c]) > cost + 0.004;
          if (gain > bestGain + 0.004 || (Math.Abs(gain - bestGain) <= 0.004 && inStock && !stock)) { bestGain = gain; src = s; tgt = e.Id; tgtVal = val; tMin = lo; tMax = hi; stock = inStock; sure = isSure; bestRank = inStock ? stockRank : 5; }
        }
      }
      if (src == null) return;
      a.ConvSource = src; a.ConvTarget = tgt; a.ConvValue = tgtVal; a.ConvMin = tMin; a.ConvMax = tMax; a.ConvSure = sure; a.ConvStoneRank = bestRank; a.ConvInStock = stock; a.ConvPotential = R2(a.BestScore + bestGain);
    }
    // meilleure rarete de pierre de conversion en stock pour cet artefact et cette sous-stat (0 = aucune)
    static int StockRank(ArtifactRow a, int effect) {
      if (state == null) return 0;
      int kind = a.Intangible ? 98 : a.Type == 1 ? Array.IndexOf(AttrNames, a.Attribute) : Array.IndexOf(StyleNames, a.Archetype);
      return state.Crafts.Where(c => c.Type == a.Type && c.Kind == kind && c.Effect == effect && c.Qty > 0).Select(c => c.Rank).DefaultIfEmpty(0).Max();
    }
    public static string EffectName(int id) { ArtifactEffect e; return Effects.TryGetValue(id, out e) ? e.Name : "#" + id; }
  }

  // ============================================================================================
  // Artefacts en direct : lit les lignes du log SWEX (full_log.txt) au fil de l'eau.
  //  - tout artefact a nous present dans une reponse (drop, conversion, equipement...) est mis a jour ;
  //  - un monstre a nous avec sa liste d'artefacts fixe ce qu'il porte (les autres repassent en stock) ;
  //  - une vente (commande "Sell..." avec une liste d'artefacts) les retire ;
  //  - getUnitStatsArtifactInfo : stats en jeu du monstre (requete = unit_master_id, reponse = comptes).
  // Les changements sont gardes dans artefacts-live.jsonl tant que l'export SWEX ne change pas.
  // ============================================================================================
  public static class ArtifactLive {
    public static readonly List<Dictionary<string,object>> Events = new List<Dictionary<string,object>>();
    static string boundStamp;
    static int pendingStatsMaster; static readonly List<long> pendingSell = new List<long>();
    // Candidat de reevaluation en attente du choix du joueur (pas applique a l'inventaire avant confirmation).
    public static Dictionary<string,object> PendingReappraisal;
    public static List<long> PendingSellIds { get { return pendingSell.ToList(); } }
    static string lastReappSig;
    static readonly HashSet<Dictionary<string,object>> walkSkip = new HashSet<Dictionary<string,object>>();
    static void CollectArtifacts(object o, int depth, List<Dictionary<string,object>> found) {
      if (depth > 12) return;
      var d = o as Dictionary<string,object>;
      if (d != null) { if (ArtifactEngine.IsArtifactDict(d)) { found.Add(d); return; } foreach (var kv in d) if (!IsSoldList(kv.Key)) CollectArtifacts(kv.Value, depth + 1, found); return; }
      if (o is object[] || o is System.Collections.ArrayList) foreach (var x in ArtifactEngine.A(o)) CollectArtifacts(x, depth + 1, found);
    }

    public static void Bind(string stamp) {
      if (boundStamp == stamp) return;
      boundStamp = stamp; Events.Clear();
      try {
        if (File.Exists(ArtifactEngine.LivePath)) {
          var lines = File.ReadAllLines(ArtifactEngine.LivePath, Encoding.UTF8);
          if (lines.Length > 0 && lines[0] == "#" + stamp) {
            var js = ArtifactEngine.Js();
            foreach (var l in lines.Skip(1)) { if (l.Trim().Length == 0) continue; try { var d = ArtifactEngine.D(js.DeserializeObject(l)); if (d != null) Events.Add(d); } catch { } }
            return;
          }
        }
        // Nouvel export : on garde les evenements notes APRES sa creation (sinon un drop obtenu
        // entre l'export et son rechargement serait perdu).
        var keep = new List<string>();
        try {
          long exportTicks = long.Parse(stamp.Substring(stamp.LastIndexOf('|') + 1));
          if (File.Exists(ArtifactEngine.LivePath)) {
            var js = ArtifactEngine.Js();
            foreach (var l in File.ReadAllLines(ArtifactEngine.LivePath, Encoding.UTF8).Skip(1)) {
              if (l.Trim().Length == 0) continue;
              try { var d = ArtifactEngine.D(js.DeserializeObject(l)); if (d != null && ArtifactEngine.L(ArtifactEngine.G(d, "t")) > exportTicks) { Events.Add(d); keep.Add(l); } } catch { }
            }
          }
        } catch { }
        File.WriteAllText(ArtifactEngine.LivePath, "#" + stamp + "\n" + string.Concat(keep.Select(l => l + "\n")), new UTF8Encoding(false));
      } catch { }
    }
    internal static void Record(Dictionary<string,object> ev) {
      if (!ev.ContainsKey("t")) ev["t"] = DateTime.UtcNow.Ticks;   // heure de l'evenement (comparee a celle de l'export)
      Events.Add(ev);
      try { File.AppendAllText(ArtifactEngine.LivePath, ArtifactEngine.Js().Serialize(ev) + "\n", new UTF8Encoding(false)); } catch { }
    }
    static bool Ours(Dictionary<string,object> d) {
      long w = ArtifactEngine.L(ArtifactEngine.G(d, "wizard_id")), me = ArtifactEngine.WizardId;
      return me <= 0 || w <= 0 || w == me;
    }
    // Ligne de requete. Retourne true si elle concerne les artefacts.
    public static bool OnRequest(string line) {
      if (line.IndexOf("getUnitStatsArtifactInfo", StringComparison.Ordinal) >= 0) {
        try { var d = ArtifactEngine.D(ArtifactEngine.Js().DeserializeObject(line)); pendingStatsMaster = ArtifactEngine.I(ArtifactEngine.G(d, "unit_master_id")); } catch { pendingStatsMaster = 0; }
        return true;
      }
      pendingStatsMaster = 0; pendingSell.Clear();
      if (line.IndexOf("artifact", StringComparison.OrdinalIgnoreCase) < 0) return false;
      try {
        var d = ArtifactEngine.D(ArtifactEngine.Js().DeserializeObject(line));
        string cmd = ArtifactEngine.S(ArtifactEngine.G(d, "command"));
        if (cmd.IndexOf("sell", StringComparison.OrdinalIgnoreCase) < 0) return false;
        foreach (var kv in d) {
          if (kv.Key.IndexOf("artifact", StringComparison.OrdinalIgnoreCase) < 0) continue;
          foreach (var x in ArtifactEngine.A(kv.Value)) { long id = x is Dictionary<string,object> ? ArtifactEngine.L(ArtifactEngine.G((Dictionary<string,object>)x, "rid")) : ArtifactEngine.L(x); if (id > 0) pendingSell.Add(id); }
          long one = ArtifactEngine.L(kv.Value); if (one > 0 && !(kv.Value is object[]) && !(kv.Value is System.Collections.ArrayList)) pendingSell.Add(one);
        }
        return pendingSell.Count > 0;
      } catch { return false; }
    }
    // Ligne de reponse. Bits : 1 = artefacts modifies, 2 = stats en jeu captees, 4 = reevaluation a trancher (PendingReappraisal), 8 = vente confirmee.
    public static int OnResponse(string line) {
      int result = 0;
      bool stats = line.IndexOf("\"getUnitStatsArtifactInfo\"", StringComparison.Ordinal) >= 0;
      bool arts = line.IndexOf("\"pri_effect\"", StringComparison.Ordinal) >= 0 || line.IndexOf("\"artifacts\"", StringComparison.Ordinal) >= 0;
      if (!stats && !arts && pendingSell.Count == 0) { pendingStatsMaster = 0; return 0; }
      Dictionary<string,object> root;
      try { root = ArtifactEngine.D(ArtifactEngine.Js().DeserializeObject(line)); } catch { pendingSell.Clear(); pendingStatsMaster = 0; return 0; }
      if (root == null) return 0;
      bool ok = ArtifactEngine.I(ArtifactEngine.G(root, "ret_code")) == 0;
      if (stats && ok && pendingStatsMaster > 0 && ArtifactEngine.CaptureGameStats(pendingStatsMaster, root)) { ArtifactEngine.SaveGameStats(); result |= 2; }
      pendingStatsMaster = 0;
      if (!ArtifactEngine.HasState) { pendingSell.Clear(); return result; }
      if (ok && pendingSell.Count > 0) {
        result |= 8;
        if (ArtifactEngine.ApplyEvent(new Dictionary<string,object> { { "op", "del" }, { "rids", pendingSell.Cast<object>().ToArray() } }, true)) result |= 1;
      }
      pendingSell.Clear();
      if (ok && arts) {
        string cmd = ArtifactEngine.S(ArtifactEngine.G(root, "command"));
        if (cmd != "getUnitStatsArtifactInfo") {
          walkSkip.Clear();
          var found = new List<Dictionary<string,object>>(); CollectArtifacts(root, 0, found);
          var js = ArtifactEngine.Js(); var seenNow = new HashSet<string>();
          foreach (var d in found) {
            if (!Ours(d)) continue;
            var old = ArtifactEngine.StateArt(ArtifactEngine.L(ArtifactEngine.G(d, "rid")));
            // commande du jeu : convertArtifactByCoreFragment -> artifact_before / artifact_after (sous-stats verrouillables,
            // donc parfois une seule change) ; ConfirmArtifactConversion renvoie ensuite l'artefact garde.
            bool coreAfter = cmd == "convertArtifactByCoreFragment" && ReferenceEquals(d, ArtifactEngine.G(root, "artifact_after"));
            if (cmd == "convertArtifactByCoreFragment" && !coreAfter) continue;
            if (!coreAfter && !ArtifactEngine.LooksReappraised(old, d)) continue;
            var canon = ArtifactEngine.Canon(d); string sig = ArtifactEngine.L(ArtifactEngine.G(d, "rid")) + "|" + ArtifactEngine.I(ArtifactEngine.G(d, "level")) + "|" + js.Serialize(ArtifactEngine.G(d, "sec_effects"));
            if (seenNow.Contains(sig)) { walkSkip.Add(d); continue; }
            seenNow.Add(sig);
            if (sig == lastReappSig) { lastReappSig = null; continue; }   // confirmation du nouveau jet : on l'applique
            lastReappSig = sig; PendingReappraisal = canon; walkSkip.Add(d); result |= 4;
          }
          Walk(root, 0, ref result);
          walkSkip.Clear();
        }
      }
      return result;
    }
    static void Walk(object o, int depth, ref int result) {
      if (depth > 12) return;
      var d = o as Dictionary<string,object>;
      if (d != null) {
        if (ArtifactEngine.IsArtifactDict(d)) {
          if (walkSkip.Contains(d)) return;
          if (Ours(d) && ArtifactEngine.ApplyEvent(new Dictionary<string,object> { { "op", "up" }, { "a", Strip(d) } }, true)) result |= 1;
          return;
        }
        if (d.ContainsKey("unit_id") && d.ContainsKey("unit_master_id") && d.ContainsKey("artifacts") && Ours(d)) {
          long uid = ArtifactEngine.L(ArtifactEngine.G(d, "unit_id"));
          var list = ArtifactEngine.A(ArtifactEngine.G(d, "artifacts"));
          var rids = new List<object>();
          foreach (var x in list) { var a = x as Dictionary<string,object>; if (!ArtifactEngine.IsArtifactDict(a)) continue; var s = Strip(a); s["occupied_id"] = uid; rids.Add(ArtifactEngine.L(ArtifactEngine.G(a, "rid"))); if (!walkSkip.Contains(a) && ArtifactEngine.ApplyEvent(new Dictionary<string,object> { { "op", "up" }, { "a", s } }, true)) result |= 1; }
          if (uid > 0 && ArtifactEngine.ApplyEvent(new Dictionary<string,object> { { "op", "unit" }, { "u", uid }, { "rids", rids.ToArray() } }, true)) result |= 1;
          return;
        }
        foreach (var kv in d) if (!IsSoldList(kv.Key) && (kv.Value is Dictionary<string,object> || kv.Value is object[] || kv.Value is System.Collections.ArrayList)) Walk(kv.Value, depth + 1, ref result);
        return;
      }
      foreach (var x in ArtifactEngine.A(o)) if (x is Dictionary<string,object> || x is object[] || x is System.Collections.ArrayList) Walk(x, depth + 1, ref result);
    }
    static Dictionary<string,object> Strip(Dictionary<string,object> a) { return ArtifactEngine.Canon(a); }
    // artifact_repurchase_list (reponse de SellArtifacts, getArtifactRepurchaseList) : artefacts VENDUS, pas a nous.
    static bool IsSoldList(string key) { return key.IndexOf("repurchase", StringComparison.OrdinalIgnoreCase) >= 0; }

    // Lecture unique de l'historique du log (stats en jeu deja consultees), en arriere-plan.
    // Retourne (unit_master_id, reponse) dans l'ordre du log ; a appliquer sur le fil de l'interface.
    public static List<KeyValuePair<int,Dictionary<string,object>>> ScanLogForStats(string path) {
      var found = new List<KeyValuePair<int,Dictionary<string,object>>>();
      try {
        var fi = new FileInfo(path); if (!fi.Exists) return found;
        long start = ArtifactEngine.StatsLogPath == fi.FullName && ArtifactEngine.StatsLogOffset <= fi.Length ? ArtifactEngine.StatsLogOffset : 0;
        byte[] pat = Encoding.ASCII.GetBytes("getUnitStatsArtifactInfo");
        var hits = new List<long>();
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20)) {
          fs.Position = start; var buf = new byte[4 << 20]; long basePos = start; int keep = 0;
          while (true) {
            int n = fs.Read(buf, keep, buf.Length - keep); if (n <= 0) break; int len = keep + n;
            for (int i = 0; i + pat.Length <= len; i++) {
              if (buf[i] != pat[0]) continue; int j = 1; while (j < pat.Length && buf[i + j] == pat[j]) j++;
              if (j == pat.Length) hits.Add(basePos + i);
            }
            keep = Math.Min(pat.Length - 1, len);
            Buffer.BlockCopy(buf, len - keep, buf, 0, keep); basePos += len - keep;
          }
          int master = 0; var js = ArtifactEngine.Js();
          foreach (long h in hits) {
            string line = ReadLineAt(fs, h); if (line == null) continue;
            Dictionary<string,object> d; try { d = ArtifactEngine.D(js.DeserializeObject(line)); } catch { continue; }
            if (d == null) continue;
            if (d.ContainsKey("unit_master_id") && !d.ContainsKey("primary_effect")) master = ArtifactEngine.I(ArtifactEngine.G(d, "unit_master_id"));
            else if (master > 0 && d.ContainsKey("secondary_effect")) { found.Add(new KeyValuePair<int,Dictionary<string,object>>(master, d)); master = 0; }
          }
        }
        ArtifactEngine.StatsLogPath = fi.FullName; ArtifactEngine.StatsLogOffset = fi.Length;
      } catch { }
      return found;
    }
    static string ReadLineAt(FileStream fs, long pos) {
      long from = Math.Max(0, pos - (1 << 16));
      fs.Position = from; var back = new byte[pos - from]; int r = 0; while (r < back.Length) { int n = fs.Read(back, r, back.Length - r); if (n <= 0) break; r += n; }
      int s = Array.LastIndexOf(back, (byte)'\n', Math.Max(0, r - 1)); long lineStart = s >= 0 ? from + s + 1 : from;
      fs.Position = lineStart; var ms = new MemoryStream(); int b;
      while ((b = fs.ReadByte()) >= 0 && b != '\n') { ms.WriteByte((byte)b); if (ms.Length > (8 << 20)) return null; }
      return Encoding.UTF8.GetString(ms.ToArray()).Trim();
    }
  }
}
