using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RuneManagerModern {
  public sealed class SubStat {
    public string Stat=""; public double Value; public double Grind; public bool Gemmed;
    public string Display { get { string icon=Gemmed?"↻ ":""; string pct=Stat.EndsWith("%")?"%":""; string n=Label(Stat); if(Grind!=0)return icon+(Value+Grind).ToString("0")+n+pct+" · "+Value.ToString("0")+pct+" (+"+Grind.ToString("0")+pct+")";string baseText=icon+n+" +"+Value.ToString("0")+pct;return GrindableStat(Stat)?baseText+" (+0)":baseText; } }
    public string BaseDisplay { get { string pct=Stat.EndsWith("%")?"%":""; return Label(Stat)+" +"+Value.ToString("0")+pct; } }
    static string Label(string s){return s=="Atk%"?"Atk":s=="Def%"?"Def":s=="HP%"?"HP":s=="Atk+"?"Atk":s=="Def+"?"Def":s=="HP+"?"HP":s;}
    static bool GrindableStat(string s){return s=="HP+"||s=="HP%"||s=="Atk+"||s=="Atk%"||s=="Def+"||s=="Def%"||s=="Spd";}
  }
  public sealed class RuneRow {
    public long Id; public long EquippedUnitId; public DateTime Obtained; public string GameSpot {get;set;} public string Set=""; public int Slot; public string Main {get;set;} public double MainValue; public string Innate {get;set;} public double InnateValue {get;set;} public int Grade; public int Stars; public int Level; public bool Ancient; public bool Equipped; public int EquippedMasterId; public string Marker {get;set;} public List<SubStat> Subs=new List<SubStat>();
    public string Quality {get{return Loc.Quality(Grade);}}
    public string Rune {get{return Set+" "+Quality+(Ancient?" "+Loc.T("rune_ancient"):"")+" Slot "+Slot+" +"+Level;}}
    public string MainDisplay {get{return Main.Length==0?"":MainLabel(Main)+" +"+MainValue.ToString("0")+(Main.EndsWith("%")?"%":"");}}
    public string InnateValueText {get{return Innate.Length==0?"":InnateValue.ToString("0");}}
    public string Stat1 {get{return Subs.Count>0?Subs[0].Display:"";}} public string Stat2 {get{return Subs.Count>1?Subs[1].Display:"";}} public string Stat3 {get{return Subs.Count>2?Subs[2].Display:"";}} public string Stat4 {get{return Subs.Count>3?Subs[3].Display:"";}}
    public bool LockGem; public string BestBuild {get;set;} public double Potential {get;set;} public double QuotaMalusPct {get;set;} public double RefinementPotential {get;set;} public double RefinementGain {get;set;} public string RefinementPreset {get;set;} public string RefinementGainText {get{return "+"+RefinementGain.ToString("0.000");}} public double ReevalPriority {get;set;} public string ReevalBestBuild {get;set;} public string Action {get;set;} public string Recommendation {get;set;} public string RecommendSource="",RecommendTarget=""; public bool RecommendationInStock; public double[] Scores=new double[7];
    public RuneRow(){Main="";Innate="";Marker="";BestBuild="";RefinementPreset="";ReevalBestBuild="";Action="";Recommendation="";}
    static string MainLabel(string s){return s=="Atk%"?"Atk":s=="Def%"?"Def":s=="HP%"?"HP":s=="Atk+"?"Atk":s=="Def+"?"Def":s=="HP+"?"HP":s;}
  }
  public sealed class ReappraisalComparison {
    public long RuneId; public double BeforePotential; public double AfterPotential; public string BeforePreset=""; public string AfterPreset=""; public string BeforeStats=""; public string AfterStats="";
    public bool TakeAfter { get { return AfterPotential>BeforePotential; } }
  }
  public sealed class RuneChoiceComparison { public List<RuneRow> Choices=new List<RuneRow>(); public string Signature=""; }
  public sealed class CraftStock { public long Id {get;set;} public bool Ancient {get;set;} public string Type {get;set;} public string Set {get;set;} public string Stat {get;set;} public int Grade {get;set;} public int Amount {get;set;} public string RuneType{get{return Ancient?Loc.T("rune_ancient"):Loc.T("rune_normal");}} public string Quality{get{return Loc.CraftQuality(Grade);}} public CraftStock(){Type="";Set="";Stat="";} }
  public sealed class MonsterCatalogEntry { public int id; public string name="",family="",element="",icon=""; public int stars,skillups,familyid,skillgroup; }
  public sealed class FarmAdvice { public string Set=""; public int Slot,Owned,Target,Manque; public string Dungeon=""; }
  public sealed class SkillUpMonster { public long UnitId; public int MasterId,CatalogId,FamilyId,SkillGroup,NaturalStars,CurrentStars,Level,SkillUpsUsed,SkillUpsToMax; public string Name="",Family="",Element="",Icon=""; public bool Protected,FullySkilled,InSealedShrine; }
public sealed class SkillUpGroup { public SkillUpMonster Target; public List<SkillUpMonster> Fodders=new List<SkillUpMonster>(); public int Available{get{return Fodders.Count;}} public int UsableUpgrades{get{return Math.Min(Available,Math.Max(0,Target.SkillUpsToMax-Target.SkillUpsUsed));}} }
  public sealed class SkillUpRoster { public List<MonsterCatalogEntry> Catalog=new List<MonsterCatalogEntry>(); public List<SkillUpMonster> Owned=new List<SkillUpMonster>(); public HashSet<int> CrossGroups=new HashSet<int>(); public int DevilmonInventory; }
  public sealed class SkillUpElementGap {
    public string Element="", Name="", Icon="", Family="";
    public int CatalogId, Used, ToMax;
    public bool Owned, FullySkilled;
    public SkillUpMonster Display;
    public int Need { get { return Owned?Math.Max(0,ToMax-Used):ToMax; } }
  }
  public sealed class SkillUpFamilyRow {
    public int FamilyId;
    public string Family="";
    public bool Collab;
    public List<SkillUpElementGap> Elements=new List<SkillUpElementGap>();
  }
  public sealed class SkillUpFamily {
    public int FamilyId, SkillGroup, NaturalStars;
    public string Family="", Search="";
    public List<SkillUpFamilyRow> Rows=new List<SkillUpFamilyRow>();
    public List<SkillUpElementGap> Elements=new List<SkillUpElementGap>();
    public int Gaps { get { return (Rows.Count>0?Rows.SelectMany(r=>r.Elements):Elements).Count(x=>!x.Owned||!x.FullySkilled); } }
  }
  public sealed class Preset {
    public string Name=""; public double ScoreFactor=1; public Dictionary<string,double> W=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase); public Dictionary<string,int> Gem=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase); public HashSet<string> Preferred=new HashSet<string>(StringComparer.OrdinalIgnoreCase); public HashSet<string> Accepted=new HashSet<string>(StringComparer.OrdinalIgnoreCase); public Dictionary<int,HashSet<string>> Main=new Dictionary<int,HashSet<string>>(); public Dictionary<int,HashSet<string>> MainAccepted=new Dictionary<int,HashSet<string>>();
  }
  public static partial class RuneEngine {
    public static event Action<RuneChoiceComparison> RuneChoiceDetected;
    public static readonly HashSet<string> SeenRuneChoices=new HashSet<string>();
    static readonly Dictionary<int,string> Sets=new Dictionary<int,string>{{1,"Energy"},{2,"Guard"},{3,"Swift"},{4,"Blade"},{5,"Rage"},{6,"Focus"},{7,"Endure"},{8,"Fatal"},{10,"Despair"},{11,"Vampire"},{13,"Violent"},{14,"Nemesis"},{15,"Will"},{16,"Shield"},{17,"Revenge"},{18,"Destroy"},{19,"Fight"},{20,"Determination"},{21,"Enhance"},{22,"Accuracy"},{23,"Tolerance"},{24,"Seal"},{25,"Intangible"}};
    static readonly Dictionary<int,string> Stats=new Dictionary<int,string>{{1,"HP+"},{2,"HP%"},{3,"Atk+"},{4,"Atk%"},{5,"Def+"},{6,"Def%"},{8,"Spd"},{9,"CtR%"},{10,"CtD%"},{11,"Res%"},{12,"Acc%"}};
    public const int PresetTokenBudget=10;
    public const int PresetTokenUnit=4;
    public static double SnapTokens(double v){if(v<=0)return 0;double snapped=Math.Round(v*PresetTokenUnit,MidpointRounding.AwayFromZero)/PresetTokenUnit;if(snapped>PresetTokenBudget)snapped=PresetTokenBudget;return snapped;}
    public static string FormatTokens(double v){v=SnapTokens(v);string text=Math.Abs(v-Math.Round(v))<0.001?((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture):v.ToString("0.##",CultureInfo.InvariantCulture);if(!Loc.En)text=text.Replace('.',',');return text;}
    public static double ParseTokens(string text){if(string.IsNullOrEmpty(text))return 0;text=text.Trim().Replace(',','.');if(text.EndsWith("%"))text=text.Substring(0,text.Length-1).Trim();double v;if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out v))return 0;return SnapTokens(v);}
    public static double StatTokens(Preset p,string stat){
      if(p==null||string.IsNullOrEmpty(stat))return 0;
      var counts=PresetTokenCounts(p);
      for(int i=0;i<PresetStatOrder.Length;i++)if(string.Equals(PresetStatOrder[i],stat,StringComparison.OrdinalIgnoreCase))return counts[i];
      return 0;
    }
    public static double PresetTokenSum(Preset p){var c=PresetTokenCounts(p);double n=0;for(int i=0;i<c.Length;i++)n+=c[i];return n;}
    public static double[] PresetTokenCounts(Preset p){
      var counts=new double[PresetStatOrder.Length];
      if(p==null)return counts;
      var raw=new double[counts.Length];
      double sum=0,literalSum=0;bool literal=true;
      for(int i=0;i<counts.Length;i++){
        double v;if(!p.W.TryGetValue(PresetStatOrder[i],out v)||v<=0)continue;
        raw[i]=v;sum+=v;
        double exact=v*PresetTokenBudget;
        double n=SnapTokens(exact);
        if(Math.Abs(exact-n)>0.02)literal=false;
        counts[i]=n;literalSum+=n;
      }
      if(sum<=0)return counts;
      if(literal&&literalSum>0.001&&literalSum<=PresetTokenBudget+0.001)return counts;
      int budgetUnits=PresetTokenBudget*PresetTokenUnit;
      var units=new int[counts.Length];
      var frac=new double[counts.Length];
      int used=0;
      for(int i=0;i<counts.Length;i++){
        double exact=raw[i]/sum*budgetUnits;
        units[i]=(int)Math.Floor(exact+1e-9);
        frac[i]=exact-units[i];
        used+=units[i];
      }
      int left=budgetUnits-used;
      while(left>0){
        int best=-1;double bestFrac=-1;
        for(int i=0;i<counts.Length;i++){if(raw[i]<=0)continue;if(frac[i]>bestFrac+1e-9){bestFrac=frac[i];best=i;}}
        if(best<0)break;
        units[best]++;frac[best]=0;left--;
      }
      for(int i=0;i<counts.Length;i++)counts[i]=units[i]/(double)PresetTokenUnit;
      return counts;
    }
    public static int GemRankOf(Preset p,string stat){int n;if(p==null||p.Gem==null||string.IsNullOrEmpty(stat)||!p.Gem.TryGetValue(stat,out n)||n<1)return 0;return n>3?3:n;}
    public static bool HasGemPriority(Preset p){if(p==null||p.Gem==null)return false;foreach(var kv in p.Gem)if(kv.Value>0)return true;return false;}
    public static void ApplyGemRanks(Preset p,string text){if(p==null)return;if(p.Gem==null)p.Gem=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);p.Gem.Clear();if(string.IsNullOrEmpty(text))return;string[] parts=text.Split(',');for(int i=0;i<PresetStatOrder.Length&&i<parts.Length;i++){int n;if(int.TryParse(parts[i].Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)&&n>0)p.Gem[PresetStatOrder[i]]=n>3?3:n;}}
    public static string FormatGemRanks(Preset p){var bits=new string[PresetStatOrder.Length];for(int i=0;i<bits.Length;i++)bits[i]=GemRankOf(p,PresetStatOrder[i]).ToString(CultureInfo.InvariantCulture);return string.Join(",",bits);}
    public static double TokenWeight(double tokens){tokens=SnapTokens(tokens);if(tokens<=0)return 0;return tokens/(double)PresetTokenBudget;}
    public static readonly string[] PresetStatOrder={"HP%","Atk%","Def%","Spd","Res%","Acc%","CtR%","CtD%","HP+","Atk+","Def+"};
    public static readonly List<Preset> Presets=CreatePresets(); public static readonly List<CraftStock> Stocks=new List<CraftStock>(); public static readonly HashSet<long> ProtectedWorldBossRuneIds=new HashSet<long>(); static readonly Dictionary<int,HashSet<long>> LiveDeckRuneIdsByType=new Dictionary<int,HashSet<long>>(); internal static readonly HashSet<long> LiveDeckUnitIds=new HashSet<long>(); static readonly string[] DeckUnitRoots=new[]{"deck_list","defense_deck_info","server_arena_defense_deck_info","raid_deck","guildsiege_defense_deck_unit_list","guildsiege_defense_deck_equip_list","worldboss_used_unit"};
    public const int StockSlotTarget=10;
    public static readonly Dictionary<string,int[]> PresetSlotCounts=new Dictionary<string,int[]>(StringComparer.OrdinalIgnoreCase);
    // Top StockSlotTarget runes +12 by raw score keep +1 stock per set|slot.
    // Rank 11+ of the same set|slot lose the bonus so weak extras can sell.
    static readonly Dictionary<long,double> CraftPotentialFloor=new Dictionary<long,double>();
    static readonly HashSet<long> CraftPotentialHold=new HashSet<long>();
    public static readonly HashSet<long> StockBonusRuneIds=new HashSet<long>();
    public static readonly HashSet<long> StockEligibleIds=new HashSet<long>();
    public static double ScarcityBonus(int[] counts,int slot){
      if(counts==null||counts.Length==0)return 1;
      int idx=Math.Max(0,Math.Min(counts.Length-1,slot-1));
      return counts[idx]<StockSlotTarget?1:0;
    }
    public static double InventoryBonus(Preset p,string set,int slot,long runeId=0){
      if(runeId!=0){
        if(StockBonusRuneIds.Contains(runeId))return 1;
        if(StockEligibleIds.Contains(runeId))return 0;
      }
      int[] c;if(string.IsNullOrEmpty(set)||!PresetSlotCounts.TryGetValue(set,out c)||c==null)c=new int[6];
      return ScarcityBonus(c,slot);
    }
    public static string StockFingerprint(){
      int n=Stocks.Count;long qty=0,mix=0;
      for(int i=0;i<n;i++){var x=Stocks[i];qty+=x.Amount;mix+=x.Id+(x.Amount*17L)+(x.Grade*31L);}
      return n+"|"+qty+"|"+mix;
    }
    public static readonly HashSet<long> ProtectedArtifactIds=new HashSet<long>(); public static int ReappNormal,ReappAncient,RefinementStones;
    // Seuls 3 donjons a runes existent (confirme par Jeremy) : chacun donne un pool
    // fixe de sets. Sets hors de ces 3 pools = pas farmables en donjon (craft/boutique/rift).
    static readonly Dictionary<string,string> SetDungeon=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
      {"Despair","Castel du Géant (GB)"},{"Swift","Castel du Géant (GB)"},{"Fatal","Castel du Géant (GB)"},{"Blade","Castel du Géant (GB)"},{"Energy","Castel du Géant (GB)"},
      {"Violent","Tanière du Dragon (DB)"},{"Guard","Tanière du Dragon (DB)"},{"Focus","Tanière du Dragon (DB)"},{"Endure","Tanière du Dragon (DB)"},{"Shield","Tanière du Dragon (DB)"},{"Revenge","Tanière du Dragon (DB)"},
      {"Rage","Nécropolis (NB)"},{"Vampire","Nécropolis (NB)"},{"Will","Nécropolis (NB)"},{"Nemesis","Nécropolis (NB)"},{"Destroy","Nécropolis (NB)"},
      {"Fight","Craft / Boutique (pas dans GB/DB/NB)"},{"Determination","Craft / Boutique (pas dans GB/DB/NB)"},{"Enhance","Craft / Boutique (pas dans GB/DB/NB)"},
      {"Accuracy","Craft / Boutique (pas dans GB/DB/NB)"},{"Tolerance","Craft / Boutique (pas dans GB/DB/NB)"},
      {"Seal","Craft / Boutique (pas dans GB/DB/NB)"},{"Intangible","Craft / Boutique (pas dans GB/DB/NB)"}
    };
    // Cible par slot (1 rune du set par slot pour ~3 monstres qui l'utilisent).
    // Change juste ce chiffre si tu veux viser plus/moins large.
    const int FarmRotationDepth=3;
    // Manque calcule par SET + SLOT (1 a 6), uniquement pour les sets reellement
    // farmables dans un des 3 donjons (GB/DB/NB) — les sets craft/boutique ne sont
    // jamais utiles ici puisqu'aucun donjon ne peut les fournir.
    public static List<FarmAdvice> RecommendFarm(List<RuneRow> all){
      var sets=Presets.SelectMany(p=>p.Preferred.Concat(p.Accepted)).Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(s=>{string d;return SetDungeon.TryGetValue(s,out d)&&d.IndexOf("Craft",StringComparison.OrdinalIgnoreCase)<0;});
      var result=new List<FarmAdvice>();
      foreach(var set in sets){
        string dungeon=SetDungeon[set];if(Loc.En)dungeon=dungeon.Replace("Castel du Géant","Giant's Keep").Replace("Tanière du Dragon","Dragon's Lair").Replace("Nécropolis","Necropolis").Replace("Craft / Boutique (pas dans GB/DB/NB)","Craft / Shop (not in GB/DB/NB)");
        for(int slot=1;slot<=6;slot++){
          int owned=all.Count(r=>!r.Ancient&&r.Slot==slot&&string.Equals(r.Set,set,StringComparison.OrdinalIgnoreCase));
          int manque=FarmRotationDepth-owned;
          if(manque<=0)continue;
          result.Add(new FarmAdvice{Set=set,Slot=slot,Owned=owned,Target=FarmRotationDepth,Manque=manque,Dungeon=dungeon});
        }
      }
      result.Sort((a,b)=>b.Manque.CompareTo(a.Manque));
      return result;
    }
    static readonly Dictionary<long,Dictionary<string,object>> LiveSummonedUnits=new Dictionary<long,Dictionary<string,object>>();
    static readonly Dictionary<long,int> LiveStorageQuantities=new Dictionary<long,int>();
    public static void ResetLiveSkillUnits(){LiveSummonedUnits.Clear();LiveStorageQuantities.Clear();LiveInventoryUnits.Clear();}
    public static int LimiteRunesConservees=1500; public const double SeuilQualiteMinimum=8.8;
    public static bool SeuilVenteFixe=false;
    public static bool SeuilAuto=false;
    public static double SeuilAutoBase=8.8;
    public const int AutoSeuilMinRunes=5;
    // Nombre de runes comptées avant que la ligne auto puisse monter. Clé preset|set|slot ou set|slot.
    public static readonly Dictionary<string,int> AutoRiseMin=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string,int> AutoRisePreview;
    public static int AutoRiseCount(string key){
      int n;Dictionary<string,int> map=AutoRisePreview!=null?AutoRisePreview:AutoRiseMin;
      if(!string.IsNullOrEmpty(key)&&map.TryGetValue(key,out n)&&n>0)return n;
      return 0;
    }
    public static void SeedAutoRiseFromQuota(){
      if(AutoRiseMin.Count>0)return;
      foreach(var kv in PresetSlotQuota)if(kv.Value>0)AutoRiseMin[kv.Key]=kv.Value;
      foreach(var kv in SlotQuota)if(kv.Value>0)AutoRiseMin[kv.Key]=kv.Value;
    }
    public static double ValeurSeuilVenteFixe=8.8;
    // SeuilParSet : le seuil fixe ou le nombre dynamique s'applique par set et par slot.
    // Sinon les deux champs ci-dessus restent le seuil unique de tous les sets.
    public static bool SeuilParSet=false;
    public static readonly Dictionary<string,double> SeuilFixeParSet=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string,int> LimiteParSet=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string,double> SeuilFixeParSlot=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string,int> LimiteParSlot=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string,double> SeuilEffectif=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public static string SlotThresholdKey(string set,int slot){return (set??"")+"|"+slot.ToString(CultureInfo.InvariantCulture);}
    public static double PoidsP1=1,PoidsP2=.5,PoidsP3=.2,BonusStatPrincipale=1.75,FacteurSetAcceptable=.95,FacteurMainAcceptable=.85,FacteurSetExclu=.85,SeuilApres12=SeuilQualiteMinimum;
    // Pourcentage ajouté au potential affiché, par set. 10 = +10 %. 0 = aucun boost.
    public static readonly Dictionary<string,double> SetPotentialBoost=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    // Quota par set|slot : seules les N meilleures +12 de la case sont gardées. Les autres sont vendues.
    public static readonly Dictionary<string,int> SlotQuota=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    // Quota propre a un preset : cle "preset|set|slot". Les runes de ce preset ne repassent pas dans le quota global.
    public static readonly Dictionary<string,int> PresetSlotQuota=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public static string PresetQuotaKey(string preset,string set,int slot){return (preset??"")+"|"+(set??"")+"|"+slot.ToString(CultureInfo.InvariantCulture);}
    public const double SlotQuotaStartPct=5;
    public const double SlotQuotaStepPct=1;
    public const double SlotQuotaCapPct=50;
    public static double SetPotentialFactor(string set){double pct;if(string.IsNullOrEmpty(set)||!SetPotentialBoost.TryGetValue(set,out pct)||Math.Abs(pct)<0.0001)return 1;double factor=1+pct/100.0;return factor<0?0:factor;}
    public static List<string> AllSetNames(){return Sets.OrderBy(kv=>kv.Key).Select(kv=>kv.Value).ToList();}
    // Regles de bonus pur (bouton "Regles") : liste ouverte, editable via RuneEnhancements.cs
    // (ShowScoreRules). Chaque regle ajoute Bonus au Potential final si la rune est d'un des
    // Sets listes (vide = tous sets) ET si sa valeur pour Stat atteint Threshold. BuiltIn=true
    // pour les 3 regles Spd 23/25/27 historiques (non supprimables, mais modifiables). Projected=true
    // simule les rolls futurs restants (seulement implemente pour Stat=="Spd" pour l'instant) ;
    // sinon on lit juste la valeur actuelle de la sub (ou "toujours vrai" si c'est la stat principale).
    public sealed class ScoreRule{
      public string Name="";
      public List<string> Sets=new List<string>();
      public List<int> Slots=new List<int>();
      public string Stat="Spd";
      public double Threshold=23;
      public double Bonus=.5;
      public bool BuiltIn;
      public bool Projected;
    }
    public static List<ScoreRule> ScoreRules=new List<ScoreRule>{
      new ScoreRule{Name="Spd 23+ sur Will/Despair/Violent/Swift",Sets=new List<string>{"Will","Despair","Violent","Swift"},Stat="Spd",Threshold=23,Bonus=.5,BuiltIn=true,Projected=true},
      new ScoreRule{Name="Spd 25+ sur Will/Despair/Violent/Swift",Sets=new List<string>{"Will","Despair","Violent","Swift"},Stat="Spd",Threshold=25,Bonus=1,BuiltIn=true,Projected=true},
      new ScoreRule{Name="Spd 27+ sur Will/Despair/Violent/Swift",Sets=new List<string>{"Will","Despair","Violent","Swift"},Slots=new List<int>{1,3,4,5,6},Stat="Spd",Threshold=27,Bonus=1,BuiltIn=true,Projected=true},
    };
    // Mode économie de mana : rend l'appli plus dure sur "quelle rune vaut la peine d'etre
    // montee" (Pwr up, Level<12) SANS toucher au seuil de vente des runes deja +12
    // (SeuilApres12 reste la reference du Keep/Sell). PwrUpThreshold() est utilise
    // uniquement pour la branche Level<12.
    public static bool ManaSaverMode=false;
    public static double MargePwrUpStrict=2.0;
    public static double PwrUpThreshold(){return SeuilApres12+(ManaSaverMode?Math.Max(0,MargePwrUpStrict):0);}
    public static double SellThreshold(string set,int slot){double v;if(SeuilEffectif.TryGetValue(SlotThresholdKey(set,slot),out v))return v;return SeuilApres12;}
    public static double SellThreshold(RuneRow r){double v;if(r!=null&&!string.IsNullOrEmpty(r.BestBuild)&&SeuilEffectif.TryGetValue(PresetQuotaKey(r.BestBuild,r.Set,r.Slot),out v))return v;return r==null?SeuilApres12:SellThreshold(r.Set,r.Slot);}
    public static double PwrUpThreshold(string set,int slot){return SellThreshold(set,slot)+(ManaSaverMode?Math.Max(0,MargePwrUpStrict):0);}
    public static double PwrUpThreshold(RuneRow r){return (r==null?SeuilApres12:SellThreshold(r))+(ManaSaverMode?Math.Max(0,MargePwrUpStrict):0);}
    // Ecart minimum pour changer de BestBuild d'un calcul a l'autre (ex. Fast DD <-> Slow
    // DD, qui ne different que par le poids SPD). En dessous, on garde le preset precedent
    // au lieu de basculer pour un gain marginal. InventoryBonus ne choisit plus le preset
    // ni la gemme : il s'ajoute seulement au Potential du preset au max raw.
    public static double BuildStabilityMargin=0.5;
    static Dictionary<string,object> D(object o){return o as Dictionary<string,object>;}
    static object[] A(object o){
      var arr=o as object[];if(arr!=null)return arr;
      var list=o as System.Collections.IList;if(list==null)return new object[0];
      var copy=new object[list.Count];for(int i=0;i<list.Count;i++)copy[i]=list[i];return copy;
    }
    static object G(Dictionary<string,object>d,string k,object z=null){object v;return d!=null&&d.TryGetValue(k,out v)?v:z;} static int I(object o){int v;return int.TryParse(Convert.ToString(o,CultureInfo.InvariantCulture),out v)?v:0;} static long L(object o){long v;return long.TryParse(Convert.ToString(o,CultureInfo.InvariantCulture),out v)?v:0;} static double F(object o){double v;return double.TryParse(Convert.ToString(o,CultureInfo.InvariantCulture),NumberStyles.Any,CultureInfo.InvariantCulture,out v)?v:0;}
    static string ReadSharedText(string path){using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sr=new StreamReader(fs))return sr.ReadToEnd();}
    static string Stat(int id){string s;return Stats.TryGetValue(id,out s)?s:"";} static string SetName(int id){string s;return Sets.TryGetValue(id,out s)?s:"Set "+id;}
    public static int SetOrder(string name){if(string.IsNullOrEmpty(name))return 99;foreach(var kv in Sets)if(string.Equals(kv.Value,name,StringComparison.OrdinalIgnoreCase))return kv.Key;return 99;}
    public static long SnapshotTs;
    public static List<RuneRow> Import(string path,List<RuneRow> previous=null){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};Dictionary<string,object> root;string preStamp=JsonStamp(path);using(Perf.T("Import: parse JSON"))root=ParseJsonRootCached(path);if(root!=null&&JsonStamp(path)==preStamp)TeamData.Remember(path,preStamp,root);var perfRunes=Perf.T("Import: lecture runes/stock");SnapshotTs=L(G(root,"tvalue"));if(SnapshotTs<=0)SnapshotTs=L(G(root,"ts_val"));ReadStocks(root);ReadReappStock(root);ReadRefinementStock(root);var protectedIds=new HashSet<long>();ProtectedArtifactIds.Clear();LiveDeckRuneIdsByType.Clear();CollectDeckRunes(root,protectedIds);CollectDeckRunesByType(root,0);CollectDeckArtifacts(root,ProtectedArtifactIds);var marks=new Dictionary<long,string>();foreach(var x in A(G(root,"rune_lock_list"))){var d=D(x);long id=L(G(d,"rune_id"));int t=I(G(d,"lock_type"));if(t==1)marks[id]="Reeval";else if(t==2)marks[id]="rune spd";}
      var rows=new List<RuneRow>();var seen=new HashSet<long>();LiveDeckUnitIds.Clear();CollectAccountDeckUnits(root,LiveDeckUnitIds);foreach(var ux in A(G(root,"unit_list"))){var u=D(ux);if(u==null||!LiveDeckUnitIds.Contains(L(G(u,"unit_id"))))continue;foreach(var x in A(G(u,"runes"))){long rid=L(G(D(x),"rune_id"));if(rid>0)protectedIds.Add(rid);}}foreach(var x in A(G(root,"runes")))AddRune(D(x),false,rows,seen,marks,protectedIds);foreach(var ux in A(G(root,"unit_list"))){var u=D(ux);if(u==null||G(u,"season_id")!=null)continue;int owner=I(G(u,"unit_master_id"));foreach(var x in A(G(u,"runes"))){int before=rows.Count;AddRune(D(x),true,rows,seen,marks,protectedIds);if(rows.Count>before)rows[rows.Count-1].EquippedMasterId=owner;else{long runeId=L(G(D(x),"rune_id"));var existing=rows.FirstOrDefault(r=>r.Id==runeId);if(existing!=null){existing.Equipped=true;existing.EquippedMasterId=owner;}}}}
      // Le jeu peut avancer date_add d'une rune (ex. annulation d'une vente au marché
      // des runes, ou retour d'échange) sans que ce soit une nouvelle rune pour le
      // joueur. On garde la date d'obtention déjà connue par l'appli pour qu'une
      // rune déjà vue ne saute pas en haut du tri Obtained lors d'un simple réimport.
      if(previous!=null){var priorObtained=previous.ToDictionary(r=>r.Id,r=>r.Obtained);
        // Fast DD et Slow DD (entre autres paires proches) ne different que par le poids
        // de la SPD : deux scores quasi egaux peuvent inverser l'ordre d'un import a
        // l'autre a cause du seul InventoryBonus (qui bouge avec le reste de l'inventaire),
        // sans que la rune elle-meme ait change. On seme BestBuild avec le choix precedent
        // AVANT Calculate() pour que la logique anti flip-flop (voir Calculate) puisse s'en
        // servir meme apres un reimport complet du JSON (une nouvelle RuneRow est creee).
        var priorBuild=previous.ToDictionary(r=>r.Id,r=>r.BestBuild);
        foreach(var r in rows){DateTime prior;if(priorObtained.TryGetValue(r.Id,out prior)&&prior<r.Obtained)r.Obtained=prior;string pb;if(priorBuild.TryGetValue(r.Id,out pb)&&!string.IsNullOrEmpty(pb))r.BestBuild=pb;}
      }
      perfRunes.Dispose();using(Perf.T("Import: Calculate"))Calculate(rows);return rows;}
    public static SkillUpRoster LoadSkillUpRoster(string jsonPath,string catalogPath){
      var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};Dictionary<string,object> root;using(Perf.T("SkillUp: parse JSON"))root=ParseJsonRootCached(jsonPath);
      var catalog=js.Deserialize<List<MonsterCatalogEntry>>(System.IO.File.ReadAllText(catalogPath));var byId=catalog.GroupBy(x=>x.id).ToDictionary(x=>x.Key,x=>x.First());
      var byFamilyElement=catalog.Where(x=>x.familyid>0).GroupBy(x=>((long)x.familyid<<8)+(x.id%10)).ToDictionary(x=>x.Key,x=>x.First());
      Func<int,MonsterCatalogEntry> resolveCatalog=mid=>{MonsterCatalogEntry c;if(byId.TryGetValue(mid,out c))return c;int family=mid/100*100,element=mid%10;byFamilyElement.TryGetValue(((long)family<<8)+element,out c);return c;};
      var protectedIds=new HashSet<long>();CollectUnitIds(G(root,"favorite_unit_list"),protectedIds);CollectUnitIds(G(root,"unit_lock_list"),protectedIds);CollectMarkedUnitIds(G(root,"unit_marker_list"),1,protectedIds);CollectMarkedUnitIds(G(root,"unit_marker_list"),100,protectedIds);
      var owned=new List<SkillUpMonster>();foreach(var ux in A(G(root,"unit_list"))){var u=D(ux);if(u==null)continue;long uid=L(G(u,"unit_id"));Dictionary<string,object> live;if(uid>0&&LiveSummonedUnits.TryGetValue(uid,out live))u=live;int mid=I(G(u,"unit_master_id"));MonsterCatalogEntry c=resolveCatalog(mid);if(c==null)continue;int current=I(G(u,"class")),level=I(G(u,"unit_level")),used=SkillUpsUsed(u),group=c.skillgroup>0?c.skillgroup:(c.familyid>0?c.familyid:mid/100*100);bool full=c.skillups>0&&used>=c.skillups;bool ld=c.element=="light"||c.element=="dark";bool locked=I(G(u,"locked"))!=0||protectedIds.Contains(uid);owned.Add(new SkillUpMonster{UnitId=uid,MasterId=mid,CatalogId=c.id,FamilyId=c.familyid,SkillGroup=group,NaturalStars=c.stars,CurrentStars=current,Level=level,SkillUpsUsed=used,SkillUpsToMax=c.skillups,FullySkilled=full,InSealedShrine=false,Name=c.name,Family=string.IsNullOrEmpty(c.family)?c.name:c.family,Element=c.element,Icon=c.icon,Protected=ld||c.stars>=5||locked||full});}
      object[] sealedStock=A(G(root,"unit_storage_list"));
      if(sealedStock.Length==0)sealedStock=A(G(root,"unit_storage_normal_list"));
      long synthetic=-1;var seenStorage=new HashSet<long>();var effectiveStorage=new List<Dictionary<string,object>>();foreach(var sx in sealedStock){var s=D(sx);if(s!=null)effectiveStorage.Add(s);}foreach(var kv in LiveStorageQuantities){int mid=(int)(kv.Key>>8),cls=(int)(kv.Key&255);if(!effectiveStorage.Any(s=>I(G(s,"unit_master_id"))==mid&&I(G(s,"class"))==cls))effectiveStorage.Add(new Dictionary<string,object>{{"unit_master_id",mid},{"class",cls},{"quantity",kv.Value}});}foreach(var s in effectiveStorage){int mid=I(G(s,"unit_master_id"));if(mid==0)mid=I(G(s,"monster_master_id"));if(mid==0)mid=I(G(s,"item_master_id"));MonsterCatalogEntry c=resolveCatalog(mid);if(mid==0||c==null)continue;int cls=I(G(s,"class"));long storageKey=((long)mid<<8)+(cls&255);int amount;seenStorage.Add(storageKey);if(!LiveStorageQuantities.TryGetValue(storageKey,out amount)){amount=I(G(s,"amount"));if(amount<=0)amount=I(G(s,"quantity"));if(amount<=0)amount=I(G(s,"count"));if(amount<=0)amount=I(G(s,"unit_count"));if(amount<=0)amount=1;}if(amount<=0)continue;int group=c.skillgroup>0?c.skillgroup:(c.familyid>0?c.familyid:mid/100*100);bool ld=c.element=="light"||c.element=="dark";for(int n=0;n<amount;n++)owned.Add(new SkillUpMonster{UnitId=synthetic--,MasterId=mid,CatalogId=c.id,FamilyId=c.familyid,SkillGroup=group,NaturalStars=c.stars,CurrentStars=cls>0?cls:c.stars,Level=1,SkillUpsUsed=0,SkillUpsToMax=c.skillups,FullySkilled=false,InSealedShrine=true,Name=c.name,Family=string.IsNullOrEmpty(c.family)?c.name:c.family,Element=c.element,Icon=c.icon,Protected=ld||c.stars>=5});}
      var known=new HashSet<long>(owned.Where(x=>x.UnitId>0).Select(x=>x.UnitId));foreach(var u in LiveSummonedUnits.Values){long uid=L(G(u,"unit_id"));if(uid<=0||known.Contains(uid))continue;int mid=I(G(u,"unit_master_id"));MonsterCatalogEntry c=resolveCatalog(mid);if(c==null||c.stars<4||c.stars>5)continue;int group=c.skillgroup>0?c.skillgroup:(c.familyid>0?c.familyid:mid/100*100);bool ld=c.element=="light"||c.element=="dark";int used=SkillUpsUsed(u);owned.Add(new SkillUpMonster{UnitId=uid,MasterId=mid,CatalogId=c.id,FamilyId=c.familyid,SkillGroup=group,NaturalStars=c.stars,CurrentStars=I(G(u,"class")),Level=Math.Max(1,I(G(u,"unit_level"))),SkillUpsUsed=used,SkillUpsToMax=c.skillups,FullySkilled=c.skillups>0&&used>=c.skillups,InSealedShrine=false,Name=c.name,Family=string.IsNullOrEmpty(c.family)?c.name:c.family,Element=c.element,Icon=c.icon,Protected=ld||c.stars>=5});known.Add(uid);}
      var crossGroups=new HashSet<int>(catalog.Where(x=>x.skillgroup>0&&x.familyid>0).GroupBy(x=>x.skillgroup).Where(g=>g.Select(x=>x.familyid).Distinct().Count()>1).Select(g=>g.Key));
      return new SkillUpRoster{Catalog=catalog,Owned=owned,CrossGroups=crossGroups,DevilmonInventory=InventoryUnitCount(root,DevilmonMasterId)};
    }
    public static List<SkillUpGroup> AnalyzeSkillUps(string jsonPath,string catalogPath){
      return AnalyzeSkillUps(LoadSkillUpRoster(jsonPath,catalogPath));
    }
    public static List<SkillUpGroup> AnalyzeSkillUps(SkillUpRoster roster){
      var owned=roster.Owned;var crossGroups=roster.CrossGroups;
  var result=new List<SkillUpGroup>();
  foreach(var targetSet in owned.Where(x=>!x.InSealedShrine&&x.NaturalStars>=4&&x.NaturalStars<=5).GroupBy(x=>x.MasterId)){
    SkillUpMonster target=targetSet.Where(x=>!x.FullySkilled).OrderByDescending(x=>x.Protected).ThenByDescending(x=>x.CurrentStars).ThenByDescending(x=>x.Level).FirstOrDefault();
    if(target==null)continue;
    bool equivalentCompleted=crossGroups.Contains(target.SkillGroup)&&owned.Any(x=>!x.InSealedShrine&&x.FullySkilled&&x.SkillGroup==target.SkillGroup&&x.Element==target.Element&&x.FamilyId!=target.FamilyId);
    if(equivalentCompleted)continue;
    int bestEquivalentProgress=owned.Where(x=>!x.InSealedShrine&&!x.FullySkilled&&x.SkillGroup==target.SkillGroup&&x.Element==target.Element).Max(x=>x.SkillUpsUsed);
    if(crossGroups.Contains(target.SkillGroup)&&target.SkillUpsUsed<bestEquivalentProgress)continue;
    var fodder=owned.Where(x=>x.UnitId!=target.UnitId&&x.InSealedShrine&&x.SkillGroup==target.SkillGroup&&(x.NaturalStars==3||x.NaturalStars==4)&&!x.Protected&&x.Element!="light"&&x.Element!="dark").OrderBy(x=>x.NaturalStars).ThenBy(x=>x.Name).ToList();
    if(fodder.Count>0)result.Add(new SkillUpGroup{Target=target,Fodders=fodder});
  }
  return result.OrderByDescending(x=>x.UsableUpgrades).ThenByDescending(x=>x.Target.NaturalStars).ThenBy(x=>x.Target.Family).ThenBy(x=>x.Target.Name).ToList();
    }
    static readonly string[] SkillElements=new[]{"water","fire","wind","light","dark"};
    public static List<SkillUpFamily> AnalyzeSkillUpFamilies(string jsonPath,string catalogPath){
      return AnalyzeSkillUpFamilies(LoadSkillUpRoster(jsonPath,catalogPath));
    }
    public static List<SkillUpFamily> AnalyzeSkillUpFamilies(SkillUpRoster roster){
      var catalog=roster.Catalog;var owned=roster.Owned;
      var island=owned.Where(x=>!x.InSealedShrine&&x.NaturalStars==4&&x.FamilyId>0).ToList();
      var ownedFids=new HashSet<int>(island.Select(x=>x.FamilyId));
      var four=catalog.Where(x=>x.stars==4&&x.familyid>0).ToList();
      var fids=four.Select(x=>x.familyid).Distinct().ToList();
      var sgOf=new Dictionary<int,int>();
      foreach(int fid in fids){int sg=four.Where(x=>x.familyid==fid).Select(x=>x.skillgroup>0?x.skillgroup:fid).GroupBy(x=>x).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();sgOf[fid]=sg>0?sg:fid;}
      var result=new List<SkillUpFamily>();
      foreach(var cluster in fids.GroupBy(fid=>sgOf[fid])){
        var clusterFids=cluster.ToList();
        if(!clusterFids.Any(ownedFids.Contains))continue;
        int sg=cluster.Key;
        clusterFids=clusterFids.OrderBy(fid=>fid==sg?0:1).ThenBy(fid=>fid).ToList();
        var fam=new SkillUpFamily{FamilyId=clusterFids[0],SkillGroup=sg,NaturalStars=4};
        var searchParts=new List<string>();
        foreach(int fid in clusterFids){
          var cat4=four.Where(x=>x.familyid==fid).ToList();
          if(cat4.Count==0)continue;
          string label=FamilyLabel(cat4,island,fid);
          var row=new SkillUpFamilyRow{FamilyId=fid,Family=label,Collab=fid==sg&&clusterFids.Count>1};
          foreach(string extra in cat4.Select(x=>((x.family??"")+" "+(x.name??"")).Trim()))if(extra.Length>0)searchParts.Add(extra);
          searchParts.Add(label);
          foreach(string el in SkillElements){
            var opts=cat4.Where(x=>string.Equals(x.element,el,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>HasHangul(x.name)?1:0).ThenByDescending(x=>x.id%100>=10?1:0).ThenByDescending(x=>string.IsNullOrEmpty(x.icon)?0:1).ThenByDescending(x=>x.id).ToList();
            if(opts.Count==0)continue;
            var c=opts[0];
            string shown=PreferLatin(new[]{c.name,c.family,label});if(string.IsNullOrEmpty(shown))shown=c.name;
            var copies=island.Where(x=>x.FamilyId==fid&&string.Equals(x.Element,el,StringComparison.OrdinalIgnoreCase)).ToList();
            var gap=new SkillUpElementGap{Element=el,Name=shown,Icon=c.icon,Family=label,CatalogId=c.id,ToMax=c.skillups,Display=new SkillUpMonster{MasterId=c.id,CatalogId=c.id,FamilyId=fid,Name=shown,Family=label,Element=el,Icon=c.icon,NaturalStars=4,SkillUpsToMax=c.skillups}};
            if(copies.Count>0){
              var best=copies.OrderByDescending(x=>x.FullySkilled).ThenByDescending(x=>x.SkillUpsUsed).ThenByDescending(x=>x.Level).First();
              gap.Owned=true;gap.FullySkilled=copies.Any(x=>x.FullySkilled);gap.Used=best.SkillUpsUsed;gap.ToMax=best.SkillUpsToMax>0?best.SkillUpsToMax:c.skillups;
              gap.Display=best;if(string.IsNullOrEmpty(gap.Display.Icon))gap.Display.Icon=c.icon;
              if(string.IsNullOrEmpty(gap.Display.Name)||gap.Display.Name==label||HasHangul(gap.Display.Name))gap.Display.Name=shown;
            }
            row.Elements.Add(gap);
          }
          if(row.Elements.Count>0)fam.Rows.Add(row);
        }
        fam.Elements=fam.Rows.SelectMany(r=>r.Elements).ToList();
        fam.Family=string.Join("  /  ",fam.Rows.Select(r=>r.Family).Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
        fam.Search=string.Join(" ",searchParts.Concat(fam.Elements.Select(e=>e.Name+" "+e.Element)).Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
        if(fam.Elements.Count>0)result.Add(fam);
      }
      return result.OrderByDescending(x=>x.Gaps).ThenBy(x=>x.Family).ToList();
    }
    static bool HasHangul(string s){if(string.IsNullOrEmpty(s))return false;for(int i=0;i<s.Length;i++){int c=s[i];if(c>=0xAC00&&c<=0xD7A3)return true;}return false;}
    static bool IsLatinName(string n){if(string.IsNullOrWhiteSpace(n)||HasHangul(n))return false;int letters=0;for(int i=0;i<n.Length;i++)if(char.IsLetter(n[i]))letters++;return letters>=3;}
    static string PreferLatin(IEnumerable<string> names){foreach(string n in names){if(IsLatinName(n))return n.Trim();}return "";}
    static string FamilyLabel(List<MonsterCatalogEntry> cat4,List<SkillUpMonster> island,int fid){
      string latin=PreferLatin(cat4.Select(x=>x.family));if(latin.Length>0)return latin;
      latin=PreferLatin(cat4.Where(x=>x.id%100>=10).Select(x=>x.name));if(latin.Length>0)return latin;
      latin=PreferLatin(cat4.Select(x=>x.name));if(latin.Length>0)return latin;
      latin=PreferLatin(island.Where(x=>x.FamilyId==fid).Select(x=>x.Family));if(latin.Length>0)return latin;
      return cat4.Select(x=>x.family).FirstOrDefault(x=>!string.IsNullOrEmpty(x))??(cat4.Count>0?cat4[0].name:"");
    }
    public static bool SkillUpStockIncluded(string jsonPath){try{string stamp=JsonStamp(jsonPath);bool known;lock(jsonGate){if(stockIncludedCache.TryGetValue(stamp,out known))return known;}var root=ParseJsonRootCached(jsonPath);bool result=A(G(root,"unit_storage_list")).Length>0||A(G(root,"unit_storage_normal_list")).Length>0;if(JsonStamp(jsonPath)==stamp)lock(jsonGate){if(stockIncludedCache.Count>16)stockIncludedCache.Clear();stockIncludedCache[stamp]=result;}return result;}catch{return false;}}
    static int SkillUpsUsed(Dictionary<string,object> unit){int total=0;foreach(var x in A(G(unit,"skills"))){var skill=A(x);if(skill.Length>1)total+=Math.Max(0,I(skill[1])-1);}return total;}
    static void CollectMarkedUnitIds(object o,int lockType,HashSet<long> ids){foreach(var x in A(o)){var d=D(x);if(d==null||I(G(d,"lock_type"))!=lockType)continue;long id=L(G(d,"unit_id"));if(id>0)ids.Add(id);}}
    static void CollectUnitIds(object o,HashSet<long> ids){var d=D(o);if(d!=null){foreach(var kv in d){if(kv.Key.Equals("unit_id",StringComparison.OrdinalIgnoreCase)){long id=L(kv.Value);if(id>0)ids.Add(id);}else if(kv.Key.Equals("unit_id_list",StringComparison.OrdinalIgnoreCase))CollectUnitIds(kv.Value,ids);else CollectUnitIds(kv.Value,ids);}return;}var a=A(o);if(a.Length>0){foreach(var x in a)CollectUnitIds(x,ids);return;}long value=L(o);if(value>0)ids.Add(value);}
    static void ReadStocks(Dictionary<string,object> root){Stocks.Clear();foreach(var x in A(G(root,"rune_craft_item_list"))){var d=D(x);int ct=I(G(d,"craft_type")),type=I(G(d,"craft_type_id")),amount=I(G(d,"amount"));if(amount<=0||ct<1||ct>6)continue;int gradeRaw=type%100,rest=type/100,statId=rest%100,setId=rest/100,grade=gradeRaw>=10?gradeRaw-10:gradeRaw;string stat=Stat(statId),set=(ct==3||ct==4||setId==99)?"Immemorial":SetName(setId);if(stat.Length>0&&set.Length>0)Stocks.Add(new CraftStock{Id=L(G(d,"craft_item_id")),Ancient=ct==5||ct==6,Type=(ct==1||ct==3||ct==5)?"Gemme":"Meule",Set=set,Stat=stat,Grade=grade,Amount=amount});}}
    static void ReadReappStock(Dictionary<string,object> root){ReappNormal=0;ReappAncient=0;foreach(var x in A(G(root,"inventory_info"))){var d=D(x);if(d==null||I(G(d,"item_master_type"))!=37)continue;int id=I(G(d,"item_master_id")),amount=Math.Max(0,I(G(d,"item_quantity")));if(id==1)ReappNormal+=amount;else if(id==2)ReappAncient+=amount;}}
    static void ReadRefinementStock(Dictionary<string,object> root){RefinementStones=0;foreach(var x in A(G(root,"inventory_info"))){var d=D(x);if(d!=null&&I(G(d,"item_master_type"))==114&&I(G(d,"item_master_id"))==1)RefinementStones=Math.Max(0,I(G(d,"item_quantity")));}}
    public static int StockCount(RuneRow r,string type,string stat){int n=CountUsableCraft(r.Ancient,type,r.Set,stat,4)+CountUsableCraft(r.Ancient,type,r.Set,stat,5);if(!r.Ancient)n+=CountUsableCraft(false,type,"Immemorial",stat,4)+CountUsableCraft(false,type,"Immemorial",stat,5);return n;}
    public static int StockCountDetail(RuneRow r,string type,string stat,bool immemorial,int grade){string wanted=immemorial?"Immemorial":r.Set;if(immemorial&&r.Ancient)return 0;return CountUsableCraft(r.Ancient,type,wanted,stat,grade);}
    // Overlay TSV (Id=0) + ligne live (Id reel, amount deja 0) : un Sum brut gardait
    // la meule fantome et HasCraftGrade/CanUseGrind recommandaient encore de meuler.
    // S'il existe une ligne a id reel pour ce tas, on ignore les copies Id=0.
    static int CountUsableCraft(bool ancient,string type,string set,string stat,int grade){
      var idx=stockIndex;if(idx!=null){int c;return idx.TryGetValue(StockKey(ancient,type,set,stat,grade),out c)?c:0;}
      var rows=Stocks.Where(x=>x.Ancient==ancient&&x.Type==type&&x.Set==set&&x.Stat==stat&&x.Grade==grade).ToList();
      if(rows.Any(x=>x.Id>0))rows=rows.Where(x=>x.Id>0).ToList();
      int n=0;foreach(var x in rows)if(x.Amount>0)n+=x.Amount;return n;
    }
    public static void ClearStock(RuneRow r,string type,string stat,bool immemorial,int grade){string wanted=immemorial?"Immemorial":r.Set;if(immemorial&&r.Ancient)return;foreach(var x in Stocks.Where(x=>x.Type==type&&x.Stat==stat&&x.Set==wanted&&x.Ancient==r.Ancient&&x.Grade==grade))x.Amount=0;}
    static void CollectDeckRunes(object o,HashSet<long> ids){var d=D(o);if(d!=null){foreach(var kv in d){if(kv.Key.Equals("rune_id_list",StringComparison.OrdinalIgnoreCase))foreach(var x in A(kv.Value)){long id=L(x);if(id>0)ids.Add(id);}CollectDeckRunes(kv.Value,ids);}return;}foreach(var x in A(o))CollectDeckRunes(x,ids);}
    static void CollectDeckRunesByType(object o,int inheritedType){var d=D(o);if(d!=null){int type=inheritedType;if(G(d,"deck_type")!=null)type=I(G(d,"deck_type"));if(type>0&&G(d,"rune_id_list")!=null){HashSet<long> set;if(!LiveDeckRuneIdsByType.TryGetValue(type,out set)){set=new HashSet<long>();LiveDeckRuneIdsByType[type]=set;}foreach(var x in A(G(d,"rune_id_list"))){long id=L(x);if(id>0)set.Add(id);}}foreach(var kv in d)CollectDeckRunesByType(kv.Value,type);return;}foreach(var x in A(o))CollectDeckRunesByType(x,inheritedType);}
    static void CollectAccountDeckUnits(Dictionary<string,object> root,HashSet<long> ids){if(root==null||ids==null)return;for(int i=0;i<DeckUnitRoots.Length;i++){object v;if(root.TryGetValue(DeckUnitRoots[i],out v))CollectDeckUnits(v,ids);}}
    static void CollectDeckUnits(object o,HashSet<long> ids){var d=D(o);if(d!=null){object list=G(d,"unit_id_list");if(list!=null){foreach(var x in A(list)){var xd=D(x);long id=xd!=null?L(G(xd,"unit_id")):L(x);if(id>0)ids.Add(id);}}object uid=G(d,"unit_id");if(uid!=null&&(G(d,"rune_id_list")!=null||G(d,"pos_id")!=null)){long id=L(uid);if(id>0)ids.Add(id);}foreach(var kv in d)CollectDeckUnits(kv.Value,ids);return;}var a=A(o);if(a.Length>0){foreach(var x in a){var xd=D(x);if(xd!=null)CollectDeckUnits(xd,ids);else{long id=L(x);if(id>0)ids.Add(id);}}return;}}
    static HashSet<long> UnionLiveDeckRuneIds(){var all=new HashSet<long>();foreach(var kv in LiveDeckRuneIdsByType)foreach(long id in kv.Value)all.Add(id);return all;}
    static void RemoveDeckMarker(RuneRow r){if(r==null||string.IsNullOrEmpty(r.Marker)||r.Marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0)return;var parts=r.Marker.Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0&&!x.Equals("Deck",StringComparison.OrdinalIgnoreCase)).ToList();r.Marker=string.Join(" | ",parts.ToArray());}
    static int ProtectEquippedDeckRunes(List<RuneRow> rows){if(rows==null||LiveDeckUnitIds.Count==0)return 0;int n=0;foreach(var r in rows){if(!r.Equipped||r.EquippedUnitId<=0||!LiveDeckUnitIds.Contains(r.EquippedUnitId))continue;if((r.Marker??"").IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0){r.Marker=((r.Marker??"")+" | Deck").Trim(' ','|');n++;}if(r.Level>=12)r.Action="Keep";else r.Action="Pwr up";}return n;}
    static void CollectDeckArtifacts(object o,HashSet<long> ids){var d=D(o);if(d!=null){foreach(var kv in d){if(kv.Key.Equals("artifact_id_list",StringComparison.OrdinalIgnoreCase))foreach(var x in A(kv.Value)){long id=L(x);if(id>0)ids.Add(id);}CollectDeckArtifacts(kv.Value,ids);}return;}foreach(var x in A(o))CollectDeckArtifacts(x,ids);}
    public static int ApplyLiveDeckProtection(List<RuneRow> rows,string json){if(json==null||(json.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0&&json.IndexOf("Defense",StringComparison.OrdinalIgnoreCase)<0))return 0;try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(json));if(root==null||rows==null)return 0;string command=Convert.ToString(G(root,"command"));if(string.IsNullOrEmpty(command)||command.StartsWith("Get",StringComparison.OrdinalIgnoreCase))return 0;if(command.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0&&command.IndexOf("Defense",StringComparison.OrdinalIgnoreCase)<0)return 0;var ids=new HashSet<long>();CollectDeckRunes(root,ids);CollectDeckUnits(root,LiveDeckUnitIds);CollectDeckArtifacts(root,ProtectedArtifactIds);bool replace=command.Equals("setDeckList",StringComparison.OrdinalIgnoreCase);if(replace&&ids.Count>0){int type=I(G(root,"deck_type"));if(type<=0){var first=D(A(G(root,"deck_list")).Length>0?A(G(root,"deck_list"))[0]:null);if(first!=null)type=I(G(first,"deck_type"));}if(type<=0)type=1;HashSet<long> previous;if(!LiveDeckRuneIdsByType.TryGetValue(type,out previous)||previous==null)previous=new HashSet<long>();LiveDeckRuneIdsByType[type]=ids;var union=UnionLiveDeckRuneIds();int changed=0;foreach(var r in rows){bool want=union.Contains(r.Id);bool has=(r.Marker??"").IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0;if(want){if(!has){r.Marker=((r.Marker??"")+" | Deck").Trim(' ','|');changed++;}r.Action=r.Level<12?"Pwr up":"Keep";}else if(has&&previous.Contains(r.Id)){RemoveDeckMarker(r);changed++;}}return changed+ProtectEquippedDeckRunes(rows);}int added=0;foreach(var r in rows.Where(x=>ids.Contains(x.Id))){if((r.Marker??"").IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0){r.Marker=((r.Marker??"")+" | Deck").Trim(' ','|');added++;}r.Action=r.Level<12?"Pwr up":"Keep";}return added+ProtectEquippedDeckRunes(rows);}catch{return 0;}}
    public static List<RuneRow> MistakenSales(List<RuneRow> rows,string json){
      var found=new List<RuneRow>();
      if(rows==null||string.IsNullOrEmpty(json)||json.IndexOf("\"command\":\"SellRune\"",StringComparison.Ordinal)<0)return found;
      try{
        var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};
        var root=D(js.DeserializeObject(json));
        if(root==null||Convert.ToString(G(root,"command"))!="SellRune")return found;
        var ids=new HashSet<long>();
        foreach(var x in A(G(root,"rune_id_list"))){long id=L(x);if(id>0)ids.Add(id);}
        foreach(var x in A(G(root,"runes"))){var d=D(x);long id=L(G(d,"rune_id"));if(id>0)ids.Add(id);}
        if(ids.Count==0)return found;
        foreach(var r in rows)if(r!=null&&ids.Contains(r.Id)&&(r.Action=="Keep"||r.Action=="Pwr up"))found.Add(r);
      }catch{}
      return found;
    }
    public static int ApplyLiveRuneMarker(List<RuneRow> rows,string json){if(json==null||json.IndexOf("setRuneMarker",StringComparison.OrdinalIgnoreCase)<0)return 0;try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(json));if(root==null||!string.Equals(Convert.ToString(G(root,"command")),"setRuneMarker",StringComparison.OrdinalIgnoreCase))return 0;var updates=new List<Tuple<long,int>>();int requestType=I(G(root,"lock_type"));foreach(var x in A(G(root,"rune_id_list"))){long id=L(x);if(id>0)updates.Add(Tuple.Create(id,requestType));}foreach(var x in A(G(root,"rune_lock_list"))){var d=D(x);long id=L(G(d,"rune_id"));if(id>0)updates.Add(Tuple.Create(id,I(G(d,"lock_type"))));}int changed=0;foreach(var update in updates){var r=rows.FirstOrDefault(x=>x.Id==update.Item1);if(r==null)continue;string old=r.Marker;var parts=old.Split(new[]{'|' },StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>!x.Equals("Reeval",StringComparison.OrdinalIgnoreCase)&&!x.Equals("rune spd",StringComparison.OrdinalIgnoreCase)).ToList();if(update.Item2==1)parts.Insert(0,"Reeval");else if(update.Item2==2)parts.Insert(0,"rune spd");r.Marker=string.Join(" | ",parts.Distinct(StringComparer.OrdinalIgnoreCase));if(!string.Equals(old,r.Marker,StringComparison.OrdinalIgnoreCase))changed++;}return changed;}catch{return 0;}}
    public static ReappraisalComparison CompareReappraisal(List<RuneRow> rows,string json){try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(json));if(root==null||I(G(root,"ret_code"))!=0||HasRefinementItem(root)||!string.Equals(Convert.ToString(G(root,"command")),"RevalueRune",StringComparison.OrdinalIgnoreCase))return null;return CompareRuneCandidate(rows,D(G(root,"rune")));}catch{return null;}}
    public static ReappraisalComparison CompareRefinement(List<RuneRow> rows,string json){try{var choice=CompareRuneChoice(rows,json);if(choice!=null&&RuneChoiceDetected!=null)RuneChoiceDetected(choice);var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(json));if(root==null||I(G(root,"ret_code"))!=0||!HasRefinementItem(root))return null;return CompareRuneCandidate(rows,D(G(root,"rune")));}catch{return null;}}
    public static RuneChoiceComparison CompareRuneChoice(List<RuneRow> rows,string json,bool recordSeen=true){try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(json));if(root==null||I(G(root,"ret_code"))!=0)return null;string command=Convert.ToString(G(root,"command"));string cmdKey=command.Replace("_","").ToLowerInvariant();if(command.IndexOf("receive",StringComparison.OrdinalIgnoreCase)<0&&command.IndexOf("reward",StringComparison.OrdinalIgnoreCase)<0&&command.IndexOf("open",StringComparison.OrdinalIgnoreCase)<0&&command.IndexOf("claim",StringComparison.OrdinalIgnoreCase)<0&&cmdKey!="getmaillist")return null;if(cmdKey.IndexOf("guildboss")>=0||cmdKey.IndexOf("siege")>=0||cmdKey.IndexOf("labyrinth")>=0||cmdKey.IndexOf("subjugation")>=0)return null;
      // Bug du 2026-09-15 : ReceiveMail (courrier avec 3 runes en piece jointe, ex :
      // recompense "3 runes Violent" du rune_set_id) contient un rune_list de 3 runes
      // qui ressemble en forme a un choix "1 rune sur 3" (meme nombre, memes champs
      // pri_eff/slot_no/set_id) alors que les 3 sont donnees d'un coup, pas a choisir.
      // Fix du 2026-09-18 (signale par Jeremy, coffre "Blessed Rune Box" jamais detecte) :
      // l'ancien garde-fou excluait TOUTE commande contenant "mail" et toute reponse avec
      // "mail_id_list" — or le vrai choix "1 rune sur 3" d'un coffre arrive justement via
      // ReceiveMail/GetMailList, imbrique dans mail_list[].extra (mail_type 254), et cette
      // meme reponse peut contenir un mail_id_list pour un AUTRE courrier reclame en meme
      // temps. Le bon critere pour distinguer "vrai choix, pas encore pris" de "3 runes deja
      // donnees d'un coup" (bug 2026-09-15) est le rune_id des candidats : 0/absent tant que
      // rien n'est choisi (coffre), toujours reel et positif quand elles sont deja possedees
      // (rune_list du bug). Filtre applique juste en dessous plutot que sur le nom de commande.
      var groups=new List<List<Dictionary<string,object>>>();CollectRuneChoices(root,groups);var selected=groups.FirstOrDefault(x=>(x.Count==3||x.Count==5)&&x.All(d=>L(G(d,"rune_id"))==0));if(selected==null)return null;
      // Signale par Jeremy le 2026-09-16 : un popup "choisis 1 rune" d'un coffre DEJA traite il y
      // a une semaine est ressorti pendant une session de farm sans rapport. Peu importe la cause
      // exacte (relecture du log, fenetre restee ouverte...), un meme coffre ne doit jamais
      // redeclencher le popup une deuxieme fois. Signature basee sur le "rid" (cle du dictionnaire
      // extra, injectee par CollectRuneChoices) puisque rune_id est toujours 0 avant le choix ;
      // repli sur une empreinte des valeurs si "rid" absent (forme en liste, pas en dictionnaire).
      Func<Dictionary<string,object>,string> fp=d=>{object rid;if(d.TryGetValue("rid",out rid)&&rid!=null)return Convert.ToString(rid);return I(G(d,"slot_no"))+"-"+I(G(d,"set_id"))+"-"+L(G(d,"base_value"))+"-"+L(G(d,"sell_value"));};
      string signature=string.Join(",",selected.Select(fp).OrderBy(x=>x));
      if(signature.Length==0)return null;if(recordSeen&&SeenRuneChoices.Contains(signature))return null;
      var candidates=new List<RuneRow>();long fake=-1;foreach(var d in selected){var copy=new Dictionary<string,object>(d);copy["rune_id"]=fake--;var parsed=new List<RuneRow>();AddRune(copy,false,parsed,new HashSet<long>(),new Dictionary<long,string>(),new HashSet<long>());if(parsed.Count>0)candidates.Add(parsed[0]);}if(candidates.Count!=3&&candidates.Count!=5)return null;if(recordSeen)SeenRuneChoices.Add(signature);var test=candidates.Select(CopyRune).ToList();foreach(var candidate in test){double bestRaw=-1;Preset bestP=null;RuneRow bestProj=null;foreach(var preset in Presets){var projection=BestProjection(candidate,preset);double rawScore=Score(projection,preset);if(rawScore>bestRaw){bestRaw=rawScore;bestP=preset;bestProj=projection;}}if(bestP!=null&&bestRaw>0){double bonus=InventoryBonus(bestP,candidate.Set,candidate.Slot);candidate.Potential=Math.Round(bestRaw+bonus,3);candidate.BestBuild=bestP.Name;candidate.Recommendation=Recommend(bestProj,bestP);}}return new RuneChoiceComparison{Choices=test.Where(x=>x.Id<0).OrderByDescending(x=>x.Potential).ToList(),Signature=signature};}catch{return null;}}
    // Cas coffre a choix (ex. Blessed Rune Box) : dictionnaire "extra":{"<rid>":{...rune...},...} —
    // le "rid" (cle) est la seule identite stable du candidat tant que rune_id vaut 0 (rien choisi),
    // donc on le copie dans chaque candidat (cle "rid") pour la signature anti-doublon plus haut.
    static void CollectRuneChoices(object value,List<List<Dictionary<string,object>>> found){var d=D(value);if(d!=null){var direct=new List<Dictionary<string,object>>();foreach(var kv in d){var dd=D(kv.Value);if(dd==null||G(dd,"pri_eff")==null||G(dd,"set_id")==null)continue;var copy=new Dictionary<string,object>(dd);if(!copy.ContainsKey("rid"))copy["rid"]=kv.Key;direct.Add(copy);}if((direct.Count==3||direct.Count==5)&&direct.Count==d.Count)found.Add(direct);foreach(var kv in d)CollectRuneChoices(kv.Value,found);return;}var a=A(value);if(a.Length==3||a.Length==5){var runes=a.Select(D).Where(x=>x!=null&&G(x,"pri_eff")!=null&&G(x,"slot_no")!=null&&G(x,"set_id")!=null).ToList();if(runes.Count==a.Length)found.Add(runes);}foreach(var x in a)CollectRuneChoices(x,found);}
    static ReappraisalComparison CompareRuneCandidate(List<RuneRow> rows,Dictionary<string,object>d){if(d==null)return null;long id=L(G(d,"rune_id"));var current=rows.FirstOrDefault(x=>x.Id==id);if(current==null)return null;var parsed=new List<RuneRow>();AddRune(d,current.Equipped,parsed,new HashSet<long>(),new Dictionary<long,string>(),new HashSet<long>());if(parsed.Count==0)return null;var candidate=parsed[0];candidate.Marker=current.Marker;candidate.Obtained=current.Obtained;candidate.EquippedMasterId=current.EquippedMasterId;var test=rows.Select(CopyRune).ToList();int index=test.FindIndex(x=>x.Id==id);if(index<0)return null;test[index]=candidate;Calculate(test);var scored=test[index];return new ReappraisalComparison{RuneId=id,BeforePotential=current.Potential,AfterPotential=scored.Potential,BeforePreset=current.BestBuild,AfterPreset=scored.BestBuild,BeforeStats=StatsText(current),AfterStats=StatsText(scored)};}
    static bool HasRefinementItem(object value){var d=D(value);if(d!=null){if(I(G(d,"item_master_type"))==114&&I(G(d,"item_master_id"))==1)return true;foreach(var kv in d)if(HasRefinementItem(kv.Value))return true;return false;}foreach(var x in A(value))if(HasRefinementItem(x))return true;return false;}
    static string StatsText(RuneRow r){return string.Join("  ",r.Subs.Select(x=>x.BaseDisplay).ToArray());}
    static void AddRune(Dictionary<string,object>d,bool eq,List<RuneRow> rows,HashSet<long> seen,Dictionary<long,string> marks,HashSet<long> decks){if(d==null||G(d,"season_id")!=null)return;long id=L(G(d,"rune_id"));if(id==0||!seen.Add(id))return;
      // "class" = etoiles (1-6, +10 pour antique) — voir WorldBossOptimizer.cs (var "stars").
      // "rank" = qualite/rarete (1 Magique .. 5 Legendaire, +10 pour antique) — voir
      // WorldBossOptimizer.cs (var "quality"). Grade ici sert de RARETE partout dans ce fichier
      // (Quality, CanRefine, IsBlue, nombre de rolls de substats, etc.), donc doit venir de
      // "rank", pas de "class". Un fix precedent avait bascule sur "class" par erreur (pensant
      // regler un probleme d'etoiles), ce qui faisait passer des runes Heroique(violette) en
      // Legendaire des qu'elles etaient 6 etoiles — bug d'affichage signale par Jeremy.
      int rank=I(G(d,"rank")),cls=I(G(d,"class")),quality=rank>=10?rank-10:rank,stars=cls>=10?cls-10:cls;if(stars<1)stars=1;if(stars>6)stars=6;int extraRaw=I(G(d,"extra"));int baseGrade=extraRaw>=10?extraRaw-10:extraRaw;if(baseGrade>=1&&baseGrade<=5)quality=baseGrade;var r=new RuneRow{Id=id,Set=SetName(I(G(d,"set_id"))),Slot=I(G(d,"slot_no")),Grade=quality,Stars=stars,Level=I(G(d,"upgrade_curr")),Ancient=rank>=10||cls>=10,Equipped=eq,EquippedUnitId=L(G(d,"occupied_id"))};DateTime dt;if(DateTime.TryParse(Convert.ToString(G(d,"date_add")),out dt))r.Obtained=dt;var p=A(G(d,"pri_eff"));if(p.Length>1){r.Main=Stat(I(p[0]));r.MainValue=F(p[1]);}var innate=A(G(d,"prefix_eff"));if(innate.Length>1&&I(innate[0])>0){r.Innate=Stat(I(innate[0]));r.InnateValue=F(innate[1]);}foreach(var sx in A(G(d,"sec_eff"))){var s=A(sx);if(s.Length>1)r.Subs.Add(new SubStat{Stat=Stat(I(s[0])),Value=F(s[1]),Gemmed=s.Length>2&&I(s[2])!=0,Grind=s.Length>3?F(s[3]):0});}string m;if(!marks.TryGetValue(id,out m)||m==null)m="";if(decks.Contains(id))m=(m+" | Deck").Trim(' ','|');r.Marker=m;rows.Add(r);}
    public static List<long> HammerRuneIds(string responseJson){var ids=new List<long>();try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(responseJson));if(root==null||Convert.ToString(G(root,"command"))!="UpgradeRuneList")return ids;foreach(var x in A(G(root,"upgrade_rune_list"))){var d=D(x);if(d==null)continue;long id=L(G(d,"rune_id"));if(id>0)ids.Add(id);}}catch{}return ids;}
    public static string ApplyLiveEvent(List<RuneRow> rows,string responseJson){return ApplyLiveEvent(rows,responseJson,true);}
    public static string ApplyLiveEvent(List<RuneRow> rows,string responseJson,bool allowAdd){
      if(rows==null||string.IsNullOrWhiteSpace(responseJson))return "";
      var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(responseJson));if(root==null||I(G(root,"ret_code"))!=0)return "";string command=Convert.ToString(G(root,"command"));if(command!=null&&command.StartsWith("dimensionarena",StringComparison.OrdinalIgnoreCase))return "";int craftStockUpdates=0;
      // Le batiment de craft (meule/gemme depuis Beast Claw ou Beast Horn) n'envoie pas
      // une commande listee dans IsCraftStockMutationCommand (liste pensee pour
      // combat/achat/amplify/convert), donc son stock ne se mettait jamais a jour en
      // temps reel. Premiere tentative : scanner CHAQUE reponse pour n'importe quel objet
      // ayant la forme craft_item_id+craft_type+craft_type_id+amount, sans regarder sous
      // quelle cle il se trouve. Resultat : des stocks fantomes (bug rapporte) car d'autres
      // reponses du jeu (catalogues/previsualisations/historique) contiennent ailleurs des
      // objets de MEME forme mais dont "amount" ne represente pas le stock reellement
      // possede. Corrige : on ne fait plus confiance qu'aux cles precises deja utilisees
      // ailleurs dans ce fichier pour le stock reel ("rune_craft_item_list" = liste complete,
      // "rune_craft_item" = un seul item, cf. ReadStocks et AmplifyRune_v2/ConvertRune_v2),
      // peu importe leur profondeur dans la reponse — jamais par simple forme d'objet.
      // SellRuneCraftItem_v2 renvoie un "rune_craft_item.amount" BIDON (toujours 5, verifie
      // sur 20 ventes differentes avec sell_amount 8/9/10 variables) : lui faire confiance
      // remettait du stock fantome a chaque vente au lieu de le retirer. Sur une vente, on
      // force donc l'item vendu a 0 au lieu d'utiliser son "amount".
      // Le JSON SWEX EST HubUserLogin (snapshot login). Relog = rune_craft_item_list complet
      // avec le stock reel, y compris les meules R5 absentes du resultat de combat. On
      // l'appliquait seulement a l'import fichier, pas au live log — le meme paquet etait
      // ignore a cause du filtre Hub*. GuestLogin = meme payload.
      if(string.Equals(command,"HubUserLogin",StringComparison.OrdinalIgnoreCase)||string.Equals(command,"GuestLogin",StringComparison.OrdinalIgnoreCase)){
        if(!allowAdd)return "";
        if(A(G(root,"rune_craft_item_list")).Length>0){ReadStocks(root);ReadReappStock(root);ReadRefinementStock(root);craftStockUpdates++;}
      }else if(command.IndexOf("SellRuneCraft",StringComparison.OrdinalIgnoreCase)>=0)ApplySoldCraftStock(root,ref craftStockUpdates);else if(ShouldCollectLiveCraftDrops(command))CollectLiveCraftStocks(root,ref craftStockUpdates);
      int reappUpdates=UpdateLiveReappStock(root,command);int refinementUpdates=UpdateLiveRefinementStock(root,command);
      if(command=="UpgradeRuneList"){
        if(!allowAdd)return "";
        int count=0;DateTime batchObtained=DateTime.Now;foreach(var x in A(G(root,"upgrade_rune_list"))){var d=D(x);if(d==null)continue;long id=L(G(d,"rune_id"));if(id<=0)continue;var existing=rows.FirstOrDefault(r=>r.Id==id);var parsed=new List<RuneRow>();AddRune(d,existing!=null&&existing.Equipped,parsed,new HashSet<long>(),new Dictionary<long,string>(),new HashSet<long>());if(parsed.Count==0)continue;var updated=parsed[0];if(existing!=null){updated.Marker=existing.Marker;updated.Obtained=existing.Obtained;updated.EquippedMasterId=existing.EquippedMasterId;updated.EquippedUnitId=existing.EquippedUnitId;rows[rows.IndexOf(existing)]=updated;}else{updated.Obtained=batchObtained;rows.Add(updated);}count++;}return count>0?Loc.T("live_hammer",count):"";
      }
      if(command=="UpgradeRune_v2"||command=="UpgradeRune"||command=="AmplifyRune_v2"||command=="ConvertRune_v2"||command=="ConfirmRune"||command=="confirmRefineRune"){
        if(!allowAdd)return "";
        var d=D(G(root,"rune"));if(d==null)return "";long id=L(G(d,"rune_id"));if(id<=0)return "";var existing=rows.FirstOrDefault(x=>x.Id==id);if(existing!=null&&existing.Potential>0&&(command=="ConvertRune_v2"||command=="AmplifyRune_v2")){CraftPotentialHold.Add(id);CraftPotentialFloor[id]=existing.Potential;}var parsed=new List<RuneRow>();AddRune(d,existing!=null&&existing.Equipped,parsed,new HashSet<long>(),new Dictionary<long,string>(),new HashSet<long>());if(parsed.Count==0)return "";var updated=parsed[0];if(existing!=null){updated.Marker=existing.Marker;updated.Obtained=existing.Obtained;updated.EquippedMasterId=existing.EquippedMasterId;updated.EquippedUnitId=existing.EquippedUnitId;int index=rows.IndexOf(existing);rows[index]=updated;}else{updated.Obtained=DateTime.Now;rows.Add(updated);}if(command=="AmplifyRune_v2"||command=="ConvertRune_v2")ConsumeLiveCraftStock(D(G(root,"rune_craft_item")));return command=="AmplifyRune_v2"?Loc.T("live_grind",id):command=="ConvertRune_v2"?Loc.T("live_gem",id):command=="ConfirmRune"?Loc.T("live_reapp_pick",id):command=="confirmRefineRune"?Loc.T("live_refine_pick",id):Loc.T("live_upgrade",id,updated.Level);
      }
      if(command=="SellRune"){
        var ids=new HashSet<long>();foreach(var x in A(G(root,"rune_id_list"))){long id=L(x);if(id>0)ids.Add(id);}foreach(var x in A(G(root,"runes"))){var d=D(x);long id=L(G(d,"rune_id"));if(id>0)ids.Add(id);}if(ids.Count==0)return "";int removed=rows.RemoveAll(x=>ids.Contains(x.Id));return removed>0?(removed>1?Loc.T("live_sold_many",removed):Loc.T("live_sold_one",removed)):"";
      }
      if(command=="SummonUnit"){
        int summoned=0;foreach(var x in A(G(root,"unit_list"))){var u=D(x);if(u==null)continue;long id=L(G(u,"unit_id"));if(id<=0)continue;if(!LiveSummonedUnits.ContainsKey(id))summoned++;LiveSummonedUnits[id]=u;}return summoned>0?Loc.T("live_summon",summoned,summoned>1?"s":""):"";
      }
      if(command=="SacrificeUnit_V4"||command=="ConvertUnitToStorage"||command=="getUnitStorageList"){
        int changed=UpdateLiveSkillState(root);return changed>0?(command=="SacrificeUnit_V4"?Loc.T("live_skill_monsters"):Loc.T("live_monster_stock")):"";
      }
      // Les gains de runes ne passent pas par une commande unique : ils peuvent venir
      // d'un combat, d'une récompense ou d'un achat. On accepte uniquement les réponses
      // d'action et les objets qui possèdent la structure complète d'une vraie rune.
      if(allowAdd&&!IsReadOnlyLiveCommand(command)){
        int added=0;long ownerId=L(G(D(G(root,"wizard_info")),"wizard_id"));CollectNewLiveRunes(root,rows,ref added,ownerId);
        if(added>0)return Loc.T("live_new_runes",added,added>1?"s":"",added>1?"s":"")+(craftStockUpdates>0?" • "+Loc.T("live_stock_short"):"")+(reappUpdates>0?" • "+Loc.T("live_reapp_short"):"");
      }
      var updates=new List<string>();if(craftStockUpdates>0)updates.Add(Loc.T("live_stock"));if(reappUpdates>0)updates.Add(Loc.T("live_reapp"));if(refinementUpdates>0)updates.Add(Loc.T("live_refine"));return string.Join(" • ",updates.ToArray());
    }
    static int UpdateLiveSkillState(Dictionary<string,object> root){int changed=UpdateLiveInventoryUnits(root);var target=D(G(root,"target_unit"));if(target!=null){long id=L(G(target,"unit_id"));if(id>0){LiveSummonedUnits[id]=target;changed++;}}foreach(var x in A(G(root,"remove_unit_id_list"))){long id=L(x);if(id>0&&LiveSummonedUnits.Remove(id))changed++;}foreach(var x in A(G(root,"unit_storage_list"))){var s=D(x);if(s==null)continue;int mid=I(G(s,"unit_master_id")),cls=I(G(s,"class"));if(mid<=0)continue;long key=((long)mid<<8)+(cls&255);int amount=Math.Max(0,I(G(s,"quantity")));int old;if(!LiveStorageQuantities.TryGetValue(key,out old)||old!=amount){LiveStorageQuantities[key]=amount;changed++;}}return changed;}
    // "battleScoutResult" EXACTEMENT (arene interserveur/scout) genere jusqu'a 180+ objets rune
    // complets (rune_id/stats reels, wizard_id correct) en simple APERCU/catalogue de
    // recompense possible — confirme sur export reel de Jeremy : AUCUN de ces rune_id n'existe
    // dans son inventaire. Sans exclusion, chacun etait pris pour une "nouvelle rune obtenue"
    // (rune_id inconnu) et ajoute avec la date du jour -> runes fantomes remontant en haut de
    // Tri Obtained et polluant Tri Amelioration Disponible pendant les sessions d'arene.
    // ATTENTION : exclusion sur le NOM EXACT uniquement, pas sur un simple "contient Scout" —
    // une premiere version trop large excluait aussi les vraies recompenses (ex. coffre de
    // scout battle), qui doivent au contraire etre ajoutees normalement.
    // "battleScoutResult" etait exclu (v11) pour bloquer un faux-positif observe pendant l'arene
    // interserveur. Verifie sur 40 vraies reponses "battleScoutResult" (390 Mo de log reel,
    // 11 jours) : c'est en fait le mecanisme du "Scout Battle" (coffre 4h) qui tombe toutes les
    // ~4-8h, et les 550 runes recompensees dedans avaient TOUTES le wizard_id du joueur — aucune
    // trace de la donnee fantome originale sous ce nom de commande. Exclure ce nom bloquait donc
    // uniquement du vrai loot (regression signalee par Jeremy : coffre scout battle plus mis a
    // jour). Le vrai bug fantome (opp_unit_list de battleServerArenaLoadSuccess_v2 /
    // BattleServerGuildWarLoadSuccess) reste corrige plus bas, independamment de cette commande.
    static bool IsReadOnlyLiveCommand(string command){if(string.IsNullOrEmpty(command))return true;if(command.IndexOf("Receive",StringComparison.OrdinalIgnoreCase)>=0&&command.IndexOf("Reward",StringComparison.OrdinalIgnoreCase)>=0)return false;return command.StartsWith("Get",StringComparison.OrdinalIgnoreCase)||command.StartsWith("Hub",StringComparison.OrdinalIgnoreCase)||command.StartsWith("Update",StringComparison.OrdinalIgnoreCase)||command.IndexOf("List",StringComparison.OrdinalIgnoreCase)>=0||command.IndexOf("Info",StringComparison.OrdinalIgnoreCase)>=0;}
    static bool IsCraftStockMutationCommand(string command){if(string.IsNullOrEmpty(command))return false;return command.StartsWith("Battle",StringComparison.OrdinalIgnoreCase)||command.StartsWith("battle",StringComparison.OrdinalIgnoreCase)||command.StartsWith("pick",StringComparison.OrdinalIgnoreCase)||command.StartsWith("Receive",StringComparison.OrdinalIgnoreCase)||command.StartsWith("Buy",StringComparison.OrdinalIgnoreCase)||command.StartsWith("collabo",StringComparison.OrdinalIgnoreCase)||command.StartsWith("AmplifyRune",StringComparison.OrdinalIgnoreCase)||command.StartsWith("ConvertRune",StringComparison.OrdinalIgnoreCase)||command.StartsWith("SellRuneCraft",StringComparison.OrdinalIgnoreCase)||command.Equals("RevalueRune",StringComparison.OrdinalIgnoreCase)||command.StartsWith("combine",StringComparison.OrdinalIgnoreCase)||command.StartsWith("reward",StringComparison.OrdinalIgnoreCase);}
    // Drops NORMAUX confirmes dans full_log.txt (craft_type 1 gemme / 2 meule) :
    // - BattleRiftDungeonResult.item_list[].type==27 (rift/betes, is_boxing:1, amount=stock reel)
    // - BattleWorldBossResult_v2.changed_item_list[].type==27
    // - pickGuildMazeBattleClearReward.pick_changestone_list[].after
    // - getGuildBossReceiveRewardCrate (coffres raid de guilde — nom "get*" mais c'est un claim)
    // battleGuildMazeResult : si les 3 choix sont IDENTIQUES (souvent meule/gemme
    // immemoriale craft_type 3/4), le jeu grant auto dans reward.crate.changestones
    // SANS pickGuildMazeBattleClearReward — confirme log 20/09/2026, craft_type_id 990805
    // (Immemorial SPD legend). selectable_item_list n'est que l'apercu (runecraft_*).
    static bool ShouldCollectLiveCraftDrops(string command){
      if(string.IsNullOrEmpty(command))return false;
      // Convert/Amplify portent rune_craft_item = restant APRES usage, pas un drop.
      // Si on les collectait comme loot, UpdateLiveCraftStock creait une ligne a l'id reel
      // (souvent amount=0) et ConsumeLiveCraftStock croyait l'id connu : la pile TSV/Id=0
      // du meme set/stat/grade (gemme, meule, antique, immemoriale) n'etait jamais videe.
      if(command.StartsWith("AmplifyRune",StringComparison.OrdinalIgnoreCase)||command.StartsWith("ConvertRune",StringComparison.OrdinalIgnoreCase))return false;
      if(command.IndexOf("ReceiveReward",StringComparison.OrdinalIgnoreCase)>=0)return true;
      if(command.StartsWith("Get",StringComparison.OrdinalIgnoreCase)||command.StartsWith("Hub",StringComparison.OrdinalIgnoreCase))return false;
      if(command.IndexOf("RewardInfo",StringComparison.OrdinalIgnoreCase)>=0)return false;
      if(command.IndexOf("Repurchase",StringComparison.OrdinalIgnoreCase)>=0)return false;
      return true;
    }
    static int UpdateLiveReappStock(Dictionary<string,object> root,string command){if(root==null||string.IsNullOrEmpty(command))return 0;bool action=IsCraftStockMutationCommand(command)||command.StartsWith("receivePlayPassReward",StringComparison.OrdinalIgnoreCase);if(!action)return 0;var absolute=new Dictionary<int,int>();CollectAbsoluteReapp(root,absolute);int changed=0;if(absolute.Count>0){foreach(var kv in absolute){if(kv.Key==1){if(ReappNormal!=kv.Value)changed++;ReappNormal=kv.Value;}else if(kv.Key==2){if(ReappAncient!=kv.Value)changed++;ReappAncient=kv.Value;}}return changed;}int normal=0,ancient=0;CollectReappReward(G(root,"reward_normal_list"),ref normal,ref ancient);CollectReappReward(G(root,"reward_pass_list"),ref normal,ref ancient);if(normal>0){ReappNormal+=normal;changed++;}if(ancient>0){ReappAncient+=ancient;changed++;}return changed;}
    static int UpdateLiveRefinementStock(Dictionary<string,object> root,string command){if(root==null||IsReadOnlyLiveCommand(command))return 0;int absolute=-1,reward=0;CollectRefinementItems(root,ref absolute,ref reward);if(absolute>=0){if(RefinementStones==absolute)return 0;RefinementStones=absolute;return 1;}if(reward>0){RefinementStones+=reward;return 1;}return 0;}
    static void CollectRefinementItems(object value,ref int absolute,ref int reward){var d=D(value);if(d!=null){if(I(G(d,"item_master_type"))==114&&I(G(d,"item_master_id"))==1){int amount=G(d,"item_quantity_curr")!=null?I(G(d,"item_quantity_curr")):I(G(d,"item_quantity"));if(G(d,"rid")!=null||G(d,"wizard_id")!=null||G(d,"item_quantity_curr")!=null)absolute=Math.Max(0,amount);else reward+=Math.Max(0,amount);return;}foreach(var kv in d)CollectRefinementItems(kv.Value,ref absolute,ref reward);return;}foreach(var x in A(value))CollectRefinementItems(x,ref absolute,ref reward);}
    static void CollectAbsoluteReapp(object value,Dictionary<int,int> found){var d=D(value);if(d!=null){if(I(G(d,"item_master_type"))==37&&(G(d,"rid")!=null||G(d,"wizard_id")!=null)){int id=I(G(d,"item_master_id"));int amount=G(d,"item_quantity_curr")!=null?I(G(d,"item_quantity_curr")):I(G(d,"item_quantity"));if((id==1||id==2)&&amount>=0)found[id]=amount;}foreach(var kv in d)CollectAbsoluteReapp(kv.Value,found);return;}foreach(var x in A(value))CollectAbsoluteReapp(x,found);}
    static void CollectReappReward(object value,ref int normal,ref int ancient){var d=D(value);if(d!=null){if(I(G(d,"item_master_type"))==37){int id=I(G(d,"item_master_id")),amount=Math.Max(0,I(G(d,"item_quantity")));if(id==1)normal+=amount;else if(id==2)ancient+=amount;}foreach(var kv in d)CollectReappReward(kv.Value,ref normal,ref ancient);return;}foreach(var x in A(value))CollectReappReward(x,ref normal,ref ancient);}
    static void CollectNewLiveRunes(object value,List<RuneRow> rows,ref int added,long ownerId){
      var d=D(value);if(d!=null){
        if(G(d,"rune_id")!=null&&G(d,"slot_no")!=null&&G(d,"set_id")!=null&&G(d,"pri_eff")!=null&&G(d,"sec_eff")!=null){
          // ReceiveGuildSiegeRewardCrate.crate_list contient aussi les coffres des
          // autres membres : meme forme de rune, wizard_id different. Sans ce filtre
          // le coffre de siege ajoutait leur rune (invendable, absente du jeu).
          long id=L(G(d,"rune_id"));long wiz=L(G(d,"wizard_id"));if(G(d,"season_id")!=null)return;if(id>0&&(ownerId<=0||wiz<=0||wiz==ownerId)&&!rows.Any(r=>r.Id==id)){var parsed=new List<RuneRow>();AddRune(d,false,parsed,new HashSet<long>(),new Dictionary<long,string>(),new HashSet<long>());if(parsed.Count>0){var rune=parsed[0];if(rune.Obtained==default(DateTime))rune.Obtained=DateTime.Now;rows.Add(rune);added++;}}return;
        }
        // "opp_unit_list" (arene interserveur "battleServerArenaLoadSuccess_v2" et autres
        // reponses de combat/scout) transporte l'equipe ADVERSE, avec des runes completes
        // (meme forme qu'une vraie rune) mais un wizard_id different du proprietaire —
        // confirme sur donnees reelles de Jeremy. Sans exclusion, chaque debut d'arene
        // ajoutait les runes de l'adversaire comme si c'etaient les siennes. Toute cle
        // commencant par "opp_" designe systematiquement des donnees adverses dans ce jeu.
        foreach(var kv in d){if(kv.Key!=null&&(kv.Key.StartsWith("opp_",StringComparison.OrdinalIgnoreCase)||kv.Key.IndexOf("dimension_arena",StringComparison.OrdinalIgnoreCase)>=0))continue;CollectNewLiveRunes(kv.Value,rows,ref added,ownerId);}return;
      }
      foreach(var x in A(value))CollectNewLiveRunes(x,rows,ref added,ownerId);
    }
    static void ApplySoldCraftStock(Dictionary<string,object> root,ref int updated){
      object single;if(root.TryGetValue("rune_craft_item",out single)){var item=D(single);if(item!=null){long id=L(G(item,"craft_item_id"));if(id>0){var stock=Stocks.FirstOrDefault(x=>x.Id==id);if(stock!=null&&stock.Amount!=0){stock.Amount=0;updated++;}}}}
      object list;if(root.TryGetValue("rune_craft_item_list",out list))foreach(var x in A(list)){var item=D(x);if(item==null)continue;long id=L(G(item,"craft_item_id"));if(id<=0)continue;var stock=Stocks.FirstOrDefault(s=>s.Id==id);if(stock!=null&&stock.Amount!=0){stock.Amount=0;updated++;}}
    }
    // Drops reels confirmes dans full_log.txt :
    // - BattleRiftDungeonResult.item_list type 27 : gemmes/meules NORMALES (craft_type 1/2)
    // - BattleWorldBossResult_v2.changed_item_list type 27 : gemmes/meules NORMALES
    // - pick_changestone_list[].after (labyrinthe de guilde)
    // - getGuildBossReceiveRewardCrate type 27 (coffres)
    // La forme craft_item_id+craft_type+craft_type_id+amount est dans info ; type 27 est le
    // wrapper. Sans ce wrapper, rune_craft_item_list ratait tout le loot rift/raid.
    static bool HasCraftShape(Dictionary<string,object> d){return d!=null&&d.ContainsKey("craft_item_id")&&d.ContainsKey("craft_type")&&d.ContainsKey("craft_type_id")&&(d.ContainsKey("amount")||d.ContainsKey("quantity")||d.ContainsKey("item_quantity"));}
    static Dictionary<string,object> CraftWithAmount(Dictionary<string,object> d){if(d.ContainsKey("amount"))return d;var copy=new Dictionary<string,object>(d);object qty=G(d,"quantity");if(qty==null)qty=G(d,"item_quantity");copy["amount"]=qty??0;return copy;}
    static void CollectLiveCraftStocks(object value,ref int updated){var d=D(value);if(d!=null){
        if(I(G(d,"type"))==27){var info=D(G(d,"info"));if(info!=null&&HasCraftShape(info)){UpdateLiveCraftStock(CraftWithAmount(info));updated++;return;}if(ApplyViewCraftDrop(d,ref updated))return;}
        if(HasCraftShape(d)){UpdateLiveCraftStock(CraftWithAmount(d));updated++;return;}
        foreach(var kv in d){
          if(kv.Key!=null&&(kv.Key.Equals("selectable_item_list",StringComparison.OrdinalIgnoreCase)||kv.Key.Equals("unit_list",StringComparison.OrdinalIgnoreCase)))continue;
          CollectLiveCraftStocks(kv.Value,ref updated);
        }
        return;
      }foreach(var x in A(value))CollectLiveCraftStocks(x,ref updated);}
    static bool ApplyViewCraftDrop(Dictionary<string,object> wrap,ref int updated){var view=D(G(wrap,"view"))??wrap;int ct=I(G(view,"runecraft_type"));if(ct<1||ct>6)return false;int typeId=I(G(view,"runecraft_item_id"));if(typeId<=0)return false;int qty=I(G(view,"item_quantity"));if(qty<=0)qty=I(G(wrap,"quantity"));if(qty<=0)qty=1;IncrementLiveCraftStock(ct,typeId,qty);updated++;return true;}
    static void IncrementLiveCraftStock(int ct,int type,int qty){if(qty<=0||ct<1||ct>6)return;int gradeRaw=type%100,rest=type/100,statId=rest%100,setId=rest/100,grade=gradeRaw>=10?gradeRaw-10:gradeRaw;string stat=Stat(statId),set=(ct==3||ct==4||setId==99)?"Immemorial":SetName(setId);if(stat.Length==0||set.Length==0)return;bool ancient=ct==5||ct==6;string kind=(ct==1||ct==3||ct==5)?"Gemme":"Meule";var stock=Stocks.FirstOrDefault(x=>x.Id==0&&x.Ancient==ancient&&x.Type==kind&&x.Set==set&&x.Stat==stat&&x.Grade==grade);if(stock==null){Stocks.Add(new CraftStock{Id=0,Ancient=ancient,Type=kind,Set=set,Stat=stat,Grade=grade,Amount=qty});return;}stock.Amount=Math.Max(0,stock.Amount)+qty;}
    static void UpdateLiveCraftStock(Dictionary<string,object> d){if(d==null)return;long id=L(G(d,"craft_item_id"));int ct=I(G(d,"craft_type")),type=I(G(d,"craft_type_id")),amount=Math.Max(0,I(G(d,"amount")));if(ct<1||ct>6)return;
      // "GetRuneCraftRepurchaseList" (menu de RACHAT, un catalogue, pas le stock possede)
      // renvoie ce meme format d'objet (craft_item_id/craft_type/craft_type_id/amount) mais
      // avec craft_item_id=-1 pour CHAQUE entree (sentinelle "non possede") — confirme sur
      // donnees reelles. Avant, id<=0 tombait dans le fallback par attributs ci-dessous et
      // ECRASAIT le vrai stock avec la quantite du catalogue (bug de stock corrompu des
      // qu'on ouvrait ce menu). id NEGATIF = jamais un vrai item possede : on l'ignore
      // entierement. Le fallback par attributs reste pour id==0 (deja utilise ailleurs pour
      // des evenements reels sans id fiable).
      if(id<0)return;
      int gradeRaw=type%100,rest=type/100,statId=rest%100,setId=rest/100,grade=gradeRaw>=10?gradeRaw-10:gradeRaw;string stat=Stat(statId),set=(ct==3||ct==4||setId==99)?"Immemorial":SetName(setId);bool ancient=ct==5||ct==6;string kind=(ct==1||ct==3||ct==5)?"Gemme":"Meule";// Chaque meule/gemme a un craft_item_id UNIQUE (pas un "stack" partage). Si id>0, on ne
// doit JAMAIS recycler l'entree d'un AUTRE item juste parce qu'il a le meme type/stat/set/
// grade : ca ecraserait/volerait son compte (bug source de stock fantome). Le fallback par
// attributs sert uniquement quand on n'a vraiment aucun id fiable (id==0).
var stock=id>0?Stocks.FirstOrDefault(x=>x.Id==id):null;if(stock==null&&id==0)stock=Stocks.FirstOrDefault(x=>x.Ancient==ancient&&x.Type==kind&&x.Set==set&&x.Stat==stat&&x.Grade==grade);if(stock==null){stock=new CraftStock{Id=id,Ancient=ancient,Type=kind,Set=set,Stat=stat,Grade=grade};Stocks.Add(stock);}stock.Id=id;stock.Amount=amount;}
    static void ConsumeLiveCraftStock(Dictionary<string,object> d){if(d==null)return;long id=L(G(d,"craft_item_id"));int ct=I(G(d,"craft_type")),type=I(G(d,"craft_type_id")),amount=Math.Max(0,I(G(d,"amount")));if(ct<1||ct>6||id<0)return;
      int gradeRaw=type%100,rest=type/100,statId=rest%100,setId=rest/100,grade=gradeRaw>=10?gradeRaw-10:gradeRaw;string stat=Stat(statId),set=(ct==3||ct==4||setId==99)?"Immemorial":SetName(setId);if(stat.Length==0||set.Length==0)return;bool ancient=ct==5||ct==6;string kind=(ct==1||ct==3||ct==5)?"Gemme":"Meule";
      // Convert/Amplify : amount = restant de CET item. Id connu = on ecrit ce restant.
      // Id inconnu (drop live / TSV overlay sans id) : on retire 1 sur la pile compatible.
      // Avant, on ajoutait une ligne fantome amount=0 et l'ancienne pile restait a 1 —
      // HasGemGrade voyait encore du stock, rune coincée dans Amelioration possible.
      var stock=id>0?Stocks.FirstOrDefault(x=>x.Id==id):null;
      if(stock!=null){
        stock.Amount=amount;
        foreach(var extra in Stocks)if(extra!=stock&&extra.Id==0&&extra.Ancient==ancient&&extra.Type==kind&&extra.Set==set&&extra.Stat==stat&&extra.Grade==grade)extra.Amount=0;
        return;
      }
      var hit=Stocks.FirstOrDefault(x=>x.Id==0&&x.Ancient==ancient&&x.Type==kind&&x.Set==set&&x.Stat==stat&&x.Grade==grade&&x.Amount>0)
           ??Stocks.FirstOrDefault(x=>x.Ancient==ancient&&x.Type==kind&&x.Set==set&&x.Stat==stat&&x.Grade==grade&&x.Amount>0);
      if(hit!=null)hit.Amount=Math.Max(0,hit.Amount-1);}
    // Plus de gel historique: apres +/gemme le potential = recalcul frais.
    public static void CapAfterUpgrade(RuneRow rune,double previousPotential){ }
    public static long LiveRuneId(string responseJson){try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var root=D(js.DeserializeObject(responseJson));return L(G(D(G(root,"rune")),"rune_id"));}catch{return 0;}}
    public static void PreserveAfterCraft(RuneRow rune,double previousPotential){ }
    public static void Calculate(List<RuneRow> rows){
      PresetSlotCounts.Clear();StockBonusRuneIds.Clear();StockEligibleIds.Clear();int n=Presets.Count;if(n<=0||rows==null)return;
      int[,] counts=new int[n,6];var setSlot=new Dictionary<string,int>();var setTotal=new Dictionary<string,int>();
      var raw=new double[rows.Count,n];var projected=new RuneRow[rows.Count,n];
      var bestIdx=new int[rows.Count];var bestVal=new double[rows.Count];
      var opts=new ParallelOptions{MaxDegreeOfParallelism=Accel.Workers};
      var perfP1=Perf.T("Calc: phase1 projections");
      bool useCache=PrepareProjectionCache(rows);var entries=new ProjCacheEntry[rows.Count];
      Parallel.For(0,rows.Count,opts,i=>{
        int bp=0;double best=-1;var e=ProjectionEntry(rows[i],n,useCache);entries[i]=e;
        for(int p=0;p<n;p++){projected[i,p]=e.Proj[p]??rows[i];raw[i,p]=e.Raw[p];if(raw[i,p]>best){best=raw[i,p];bp=p;}}
        bestIdx[i]=bp;bestVal[i]=best;
      });
      // Demande Jeremy 2026-09-17 : recevoir un paquet de runes +0 en donjon faisait bouger le
      // "bonus stock" (ScarcityBonus/InventoryBonus) de runes deja finies (+12/+15), les faisant
      // passer le seuil et apparaitre/disparaitre de Tri Amelioration Disponible pour rien — la
      // rune +0 elle-meme n'avait pas change, juste le compte relatif par slot. Une rune +0 recoit
      // toujours son propre bonus stock normalement (lu depuis PresetSlotCounts plus bas via
      // InventoryBonus), mais ne doit plus ALIMENTER ce compte tant qu'elle n'est pas elle-meme
      // +12 — sinon du loot jamais touche destabilise le score de runes deja gardees.
      perfP1.Dispose();var perfMid=Perf.T("Calc: comptes stock");
      var stockGroups=new Dictionary<string,List<KeyValuePair<double,long>>>(StringComparer.OrdinalIgnoreCase);
      for(int i=0;i<rows.Count;i++){
        int bp=bestIdx[i];double best=bestVal[i];
        var row=rows[i];
        if(row.Level>=12&&!IsBlue(row)&&!ForceInstantSell(row)){
          string setName=row.Set??"";
          int slotIdx=Math.Max(0,Math.Min(5,row.Slot-1));
          int[] pc;if(!PresetSlotCounts.TryGetValue(setName,out pc)||pc==null)PresetSlotCounts[setName]=pc=new int[6];
          pc[slotIdx]++;
          string s=setName.ToLowerInvariant(),k=s+"|"+row.Slot;setSlot[k]=setSlot.ContainsKey(k)?setSlot[k]+1:1;setTotal[s]=setTotal.ContainsKey(s)?setTotal[s]+1:1;
          StockEligibleIds.Add(row.Id);
          List<KeyValuePair<double,long>> group;if(!stockGroups.TryGetValue(k,out group)){group=new List<KeyValuePair<double,long>>();stockGroups[k]=group;}
          group.Add(new KeyValuePair<double,long>(best,row.Id));
        }
        if(best>0&&IsUsable(row,best)&&row.Level>=12)counts[bp,Math.Max(0,row.Slot-1)]++;
      }
      foreach(var group in stockGroups.Values){
        group.Sort(delegate(KeyValuePair<double,long> a,KeyValuePair<double,long> b){int cmp=b.Key.CompareTo(a.Key);return cmp!=0?cmp:b.Value.CompareTo(a.Value);});
        int take=Math.Min(StockSlotTarget,group.Count);
        for(int k=0;k<take;k++)StockBonusRuneIds.Add(group[k].Value);
      }
      double[] avg=new double[n];for(int p=0;p<n;p++){for(int s=0;s<6;s++)avg[p]+=counts[p,s];avg[p]/=6.0;}
      perfMid.Dispose();var perfP2=Perf.T("Calc: phase2 bonus/raffinage/reco");var stockScope=StockSnapshot();
      Parallel.For(0,rows.Count,opts,i=>{
        var r=rows[i];if(r.Scores==null||r.Scores.Length!=n)r.Scores=new double[n];double refinementBest=0;int bp=bestIdx[i],refinementPreset=-1;
        var rawScores=new double[n];
        for(int p=0;p<n;p++){
          rawScores[p]=raw[i,p];
          double bonus=raw[i,p]>0?InventoryBonus(Presets[p],r.Set,r.Slot,r.Id):0;
          r.Scores[p]=raw[i,p]+bonus;
          if(CanRefine(r)){double rs=CachedRefinementScore(entries[i],r,p)+bonus;if(rs>refinementBest){refinementBest=rs;refinementPreset=p;}}
        }
        CalculateReevalPriority(r,counts,avg,setSlot,setTotal);if(bestVal[i]<=0){SetNoPreset(r);return;}
        int named=PreferKeepingGem(r,rawScores,PreferCoveredName(r,rawScores,bp));
        var chosen=projected[i,named];
        r.Recommendation=Recommend(chosen,Presets[named]);
        // Le tooltip (ExplainPotential) lit InventoryBonus du BestBuild affiche. Le palier
        // brut (bp) peut etre un preset plus "complet" (Fast DD HP) alors que le nom montre
        // le preset simple (Fast DD MAX DPS) : sans ca, la grille restait au score brut
        // pendant que le hover ajoutait +1 de stock vide sur l'autre seau.
        double winBonus=raw[i,named]>0?InventoryBonus(Presets[named],r.Set,r.Slot,r.Id):0;
        double shownPot=Math.Round((raw[i,named]+winBonus+RuleBonus(r))*SetPotentialFactor(r.Set),3);if(CraftPotentialHold.Contains(r.Id)){double floorPot;if(CraftPotentialFloor.TryGetValue(r.Id,out floorPot)&&shownPot+0.0000001<floorPot)shownPot=floorPot;}r.Potential=shownPot;r.BestBuild=Presets[named].Name;r.RecommendSource=chosen.RecommendSource;r.RecommendTarget=chosen.RecommendTarget;r.RecommendationInStock=chosen.RecommendationInStock;r.RefinementPotential=Math.Round(refinementBest,3);r.RefinementGain=Math.Round(Math.Max(0,refinementBest-raw[i,named]-winBonus),3);r.RefinementPreset=refinementPreset>=0?Presets[PreferCoveredName(r,rawScores,refinementPreset)].Name:"";
      });
      stockScope.Dispose();perfP2.Dispose();
      CraftPotentialHold.Clear();
      using(Perf.T("Calc: retention+quota")){ApplyRetentionRules(rows);
      ApplySlotQuota(rows);
      ApplySlotQuotaActions(rows);}
    }
    static bool QuotaEligible(RuneRow r){return r!=null&&r.Level>=12&&!IsBlue(r)&&!ForceInstantSell(r);}
    static bool QuotaCandidate(RuneRow r){return r!=null&&!IsBlue(r)&&!ForceInstantSell(r);}
    static double ClassicThreshold(string key){
      double v;
      if(!string.IsNullOrEmpty(key)&&SeuilEffectif.TryGetValue(key,out v))return v;
      int last=string.IsNullOrEmpty(key)?-1:key.LastIndexOf('|');
      int prev=last>0?key.LastIndexOf('|',last-1):-1;
      if(prev>=0&&SeuilEffectif.TryGetValue(key.Substring(prev+1),out v))return v;
      return SeuilApres12;
    }
    static void ApplyQuotaCut(List<RuneRow> list,int q,string key){
      if(list==null||q<1)return;
      var ranked=new List<RuneRow>();
      for(int i=0;i<list.Count;i++)if(list[i].Level>=12)ranked.Add(list[i]);
      if(ranked.Count<q)return;
      ranked.Sort(delegate(RuneRow a,RuneRow b){int c=b.Potential.CompareTo(a.Potential);return c!=0?c:b.Id.CompareTo(a.Id);});
      double classic=ClassicThreshold(key);
      double cut=ranked[q-1].Potential;
      if(cut<classic)cut=classic;
      SeuilEffectif[key]=cut;
      for(int i=0;i<list.Count;i++){
        RuneRow r=list[i];
        if(IsMandatoryProtected(r))continue;
        if(r.Level>=12){
          if(r.Potential+0.0000001>=cut)r.Action="Keep";
          else{r.QuotaMalusPct=100;r.Action="Sell";}
        }else if(r.Potential+0.0000001>=PwrUpThreshold(r))r.Action="Pwr up";
        else{r.QuotaMalusPct=100;r.Action="Sell";}
      }
    }
    public static void ApplySlotQuota(List<RuneRow> rows){
      if(rows==null)return;
      for(int i=0;i<rows.Count;i++)if(rows[i]!=null)rows[i].QuotaMalusPct=0;
      if(SlotQuota.Count==0&&PresetSlotQuota.Count==0)return;
      var covered=new HashSet<long>();
      var groups=new Dictionary<string,List<RuneRow>>(StringComparer.OrdinalIgnoreCase);
      foreach(var r in rows){
        if(!QuotaCandidate(r)||string.IsNullOrEmpty(r.BestBuild))continue;
        string key=PresetQuotaKey(r.BestBuild,r.Set,r.Slot);
        int q;if(!PresetSlotQuota.TryGetValue(key,out q)||q<=0)continue;
        List<RuneRow> list;if(!groups.TryGetValue(key,out list)){list=new List<RuneRow>();groups[key]=list;}
        list.Add(r);covered.Add(r.Id);
      }
      foreach(var kv in groups){int q;if(PresetSlotQuota.TryGetValue(kv.Key,out q)&&q>0)ApplyQuotaCut(kv.Value,q,kv.Key);}
      groups.Clear();
      foreach(var r in rows){
        if(!QuotaCandidate(r)||covered.Contains(r.Id))continue;
        string key=(r.Set??"")+"|"+r.Slot.ToString(CultureInfo.InvariantCulture);
        int q;if(!SlotQuota.TryGetValue(key,out q)||q<=0)continue;
        List<RuneRow> list;if(!groups.TryGetValue(key,out list)){list=new List<RuneRow>();groups[key]=list;}
        list.Add(r);
      }
      foreach(var kv in groups){int q;if(SlotQuota.TryGetValue(kv.Key,out q)&&q>0)ApplyQuotaCut(kv.Value,q,kv.Key);}
    }
    static void ApplySlotQuotaActions(List<RuneRow> rows){}
    // Runes +12, hors bleues et hors vente forcée, dont le potentiel est encore au-dessus du seuil.
    public static Dictionary<string,int> CountAboveSell(List<RuneRow> rows){return CountAboveSell(rows,null);}
    public static Dictionary<string,int> CountAboveSell(List<RuneRow> rows,string preset){
      var map=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
      if(rows==null)return map;
      foreach(var r in rows){
        if(!QuotaEligible(r)||r.Potential+0.0000001<SellThreshold(r))continue;
        if(!string.IsNullOrEmpty(preset)&&!string.Equals(r.BestBuild,preset,StringComparison.OrdinalIgnoreCase))continue;
        string key=(r.Set??"")+"|"+r.Slot.ToString(CultureInfo.InvariantCulture);
        int n;map.TryGetValue(key,out n);map[key]=n+1;
      }
      return map;
    }
    public sealed class AutoSlotLine {
      public double Threshold, Median, Spread, Usefulness;
      public int RuneCount;
      public int RiseMin;
      public bool Fallback;
    }
    public static double SetUsefulness(string set){
      double raw=0;
      foreach(var p in Presets){
        if(p==null||string.IsNullOrEmpty(set))continue;
        double f=p.ScoreFactor;if(f<0)f=0;
        if(p.Preferred.Contains(set))raw+=f;
        else if(p.Accepted.Contains(set))raw+=f*0.35;
      }
      if(raw<=0)return 0;
      return raw>=2?1:raw/2.0;
    }
    static double PresetSetUsefulness(Preset p,string set){
      if(p==null||string.IsNullOrEmpty(set))return 0;
      double f=p.ScoreFactor;if(f<0)f=0;if(f>1)f=1;if(f<=0)f=1;
      if(p.Preferred.Contains(set))return f;
      if(p.Accepted.Contains(set))return 0.35*f;
      return 0;
    }
    static double Percentile(List<double> sorted,double p){
      int n=sorted.Count;if(n<=0)return SeuilQualiteMinimum;if(n==1)return sorted[0];
      double x=(n-1)*p;int i=(int)Math.Floor(x);if(i<0)i=0;if(i>=n-1)return sorted[n-1];
      double f=x-i;return sorted[i]*(1-f)+sorted[i+1]*f;
    }
    public static Dictionary<string,AutoSlotLine> BuildAutoThresholds(List<RuneRow> rows){return BuildAutoThresholds(rows,SeuilAutoBase);}
    // Pour chaque case, les runes sous la ligne forment un lot. Le lot ne se défait pas
    // quand on en vend une partie : la ligne ne redescend pas, et les autres restent en
    // vente, tant que chacune n'a pas été vendue. Ça vaut pour toutes les cases.
    sealed class AutoSellBatch{public double Cut;public HashSet<long> Ids;}
    static readonly Dictionary<string,AutoSellBatch> AutoBatches=new Dictionary<string,AutoSellBatch>(StringComparer.OrdinalIgnoreCase);
    static bool AutoBatchesLoaded;
    static string AutoBatchesSaved="";
    static double AutoBatchesBase=double.NaN;
    static string AutoBatchPath(){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"seuil-auto-lots.txt");}
    static void PrepareAutoBatches(double fallback){
      if(!AutoBatchesLoaded){
        AutoBatchesLoaded=true;
        try{
          string path=AutoBatchPath();
          if(File.Exists(path)){
            string[] lines=File.ReadAllLines(path);
            double fileBase;if(lines.Length>0&&double.TryParse(lines[0],NumberStyles.Any,CultureInfo.InvariantCulture,out fileBase)&&Math.Abs(fileBase-fallback)<=0.0000001){
              AutoBatchesBase=fileBase;
              for(int i=1;i<lines.Length;i++){
                string[] p=lines[i].Split('\t');
                if(p.Length<3)continue;
                double cut;if(!double.TryParse(p[1],NumberStyles.Any,CultureInfo.InvariantCulture,out cut))continue;
                var ids=new HashSet<long>();
                string[] nums=p[2].Split(',');
                for(int n=0;n<nums.Length;n++){long id;if(long.TryParse(nums[n],NumberStyles.Integer,CultureInfo.InvariantCulture,out id))ids.Add(id);}
                if(ids.Count==0||p[0].Length==0)continue;
                AutoBatches[p[0]]=new AutoSellBatch{Cut=cut,Ids=ids};
              }
            }
          }
        }catch{}
      }
      if(double.IsNaN(AutoBatchesBase)||Math.Abs(AutoBatchesBase-fallback)>0.0000001){AutoBatches.Clear();AutoBatchesBase=fallback;AutoBatchesSaved="";}
    }
    static void SaveAutoBatches(double fallback){
      var sb=new StringBuilder();
      sb.Append(fallback.ToString("0.###",CultureInfo.InvariantCulture));
      var keys=new List<string>(AutoBatches.Keys);
      keys.Sort(StringComparer.OrdinalIgnoreCase);
      for(int k=0;k<keys.Count;k++){
        AutoSellBatch batch;if(!AutoBatches.TryGetValue(keys[k],out batch)||batch==null||batch.Ids==null||batch.Ids.Count==0)continue;
        var ids=new List<long>(batch.Ids);ids.Sort();
        sb.Append('\n').Append(keys[k]).Append('\t').Append(batch.Cut.ToString("0.###",CultureInfo.InvariantCulture)).Append('\t');
        for(int i=0;i<ids.Count;i++){if(i>0)sb.Append(',');sb.Append(ids[i].ToString(CultureInfo.InvariantCulture));}
      }
      string text=sb.ToString();
      if(text==AutoBatchesSaved)return;
      AutoBatchesSaved=text;
      try{File.WriteAllText(AutoBatchPath(),text+"\n",new UTF8Encoding(false));}catch{}
    }
    static void LockAutoBatch(string key,List<RuneRow> owned,ref double cut,double fallback,bool commit){
      if(!commit||owned==null)return;
      AutoSellBatch batch;
      if(AutoBatches.TryGetValue(key,out batch)&&batch!=null&&batch.Ids!=null){
        bool any=false;
        for(int i=0;i<owned.Count;i++){
          var r=owned[i];
          if(r==null||IsMandatoryProtected(r)||!batch.Ids.Contains(r.Id))continue;
          if(r.Potential+0.0000001<fallback)continue;
          if(r.Potential+0.0000001>=batch.Cut+0.05)continue;
          any=true;
          if(r.Potential+0.0000001>=cut)cut=r.Potential+0.001;
        }
        if(any&&cut+0.0000001<batch.Cut)cut=batch.Cut;
      }
      HoldKeptFloor(owned,ref cut,fallback,AutoRiseCount(key));
      var ids=new HashSet<long>();
      for(int i=0;i<owned.Count;i++){
        var r=owned[i];
        if(r==null||IsMandatoryProtected(r))continue;
        if(r.Potential+0.0000001>=fallback&&r.Potential+0.0000001<cut)ids.Add(r.Id);
      }
      if(ids.Count==0)AutoBatches.Remove(key);
      else AutoBatches[key]=new AutoSellBatch{Cut=cut,Ids=ids};
    }
    // La ligne ne dépasse pas la N-ième rune comptée. N est le nombre de la case. Les runes de deck ne sont pas dans ce tas.
    static void HoldKeptFloor(List<RuneRow> owned,ref double cut,double fallback,int minRunes){
      if(owned==null||minRunes<1)return;
      var pots=new List<double>();
      for(int i=0;i<owned.Count;i++){var r=owned[i];if(r==null)continue;pots.Add(r.Potential);}
      if(pots.Count<minRunes){if(cut>fallback)cut=fallback;return;}
      pots.Sort();
      double cap=pots[pots.Count-minRunes];
      if(cut>cap)cut=cap;
    }
    static double AutoCut(List<double> sorted,double use,double fallback,out double median,out double spread){
      median=Percentile(sorted,0.5);
      spread=Math.Max(0.15,(Percentile(sorted,0.75)-Percentile(sorted,0.25))/2.0);
      double cut=median+(0.5-use)*2.0*spread;
      if(cut<fallback)cut=fallback;
      return cut;
    }
    static AutoSlotLine ComputeAutoLine(List<RuneRow> owned,double use,double fallback,string key,bool commit){
      if(owned==null)owned=new List<RuneRow>();
      var pile=owned;
      var line=new AutoSlotLine();
      int minRunes=AutoRiseCount(key);bool gated=minRunes>0;
      line.Usefulness=use;line.RuneCount=pile.Count;line.RiseMin=minRunes;
      double cut=fallback,median=fallback,spread=0;bool fallbackLine=true;int used=pile.Count;
      if(pile.Count>0&&(!gated||pile.Count>=minRunes)){
        var vals=new List<double>();
        for(int i=0;i<pile.Count;i++)vals.Add(pile[i].Potential);
        vals.Sort();
        cut=AutoCut(vals,use,fallback,out median,out spread);
        if(gated)HoldKeptFloor(owned,ref cut,fallback,minRunes);
        for(int guard=0;guard<pile.Count;guard++){
          var next=new List<RuneRow>();
          for(int i=0;i<pile.Count;i++){var r=pile[i];if(r.Potential+0.0000001>=cut||IsMandatoryProtected(r))next.Add(r);}
          if(next.Count==pile.Count||(gated&&next.Count<minRunes))break;
          vals.Clear();
          for(int i=0;i<next.Count;i++)vals.Add(next[i].Potential);
          vals.Sort();
          double nextMedian,nextSpread;
          double nextCut=AutoCut(vals,use,fallback,out nextMedian,out nextSpread);
          if(gated)HoldKeptFloor(owned,ref nextCut,fallback,minRunes);
          if(nextCut<=cut+0.0000001)break;
          pile=next;cut=nextCut;median=nextMedian;spread=nextSpread;used=pile.Count;
        }
        fallbackLine=false;
      }
      LockAutoBatch(key,owned,ref cut,fallback,commit);
      if(gated)HoldKeptFloor(owned,ref cut,fallback,minRunes);
      if(fallbackLine&&cut>fallback+0.0000001)fallbackLine=false;
      line.Fallback=fallbackLine;line.Median=median;line.Spread=spread;line.Threshold=cut;line.RuneCount=used;
      return line;
    }
    // La ligne est la médiane du tas encore au-dessus du seuil de base. Les runes que cette
    // ligne enverrait en vente en font encore partie, donc les vendre ferait monter la
    // médiane et révélerait une nouvelle fournée. On retire ces ventes à l'avance, en
    // laissant les keeps forcés, et on recommence tant que la ligne monte.
    // Chaque preset a en plus sa propre ligne par set et par slot.
    public static Dictionary<string,AutoSlotLine> BuildAutoThresholds(List<RuneRow> rows,double fallback){return BuildAutoThresholds(rows,fallback,false);}
    public static Dictionary<string,AutoSlotLine> PreviewAutoThresholds(List<RuneRow> rows,double fallback,Dictionary<string,int> rise){
      AutoRisePreview=rise;
      try{return BuildAutoThresholds(rows,fallback,true);}
      finally{AutoRisePreview=null;}
    }
    static Dictionary<string,AutoSlotLine> BuildAutoThresholds(List<RuneRow> rows,double fallback,bool preview){
      var map=new Dictionary<string,AutoSlotLine>(StringComparer.OrdinalIgnoreCase);
      if(fallback<0)fallback=0;
      bool commit=!preview&&SeuilAuto&&Math.Abs(fallback-SeuilAutoBase)<=0.0000001;
      if(commit)PrepareAutoBatches(fallback);
      var piles=new Dictionary<string,List<RuneRow>>(StringComparer.OrdinalIgnoreCase);
      if(rows!=null)foreach(var r in rows){
        if(r==null||r.Level<12||IsBlue(r)||ForceInstantSell(r)||IsDeckProtected(r)||r.Potential+0.0000001<fallback)continue;
        string sk=SlotThresholdKey(r.Set,r.Slot);
        List<RuneRow> list;if(!piles.TryGetValue(sk,out list)){list=new List<RuneRow>();piles[sk]=list;}
        list.Add(r);
        if(string.IsNullOrEmpty(r.BestBuild))continue;
        string pk=PresetQuotaKey(r.BestBuild,r.Set,r.Slot);
        if(!piles.TryGetValue(pk,out list)){list=new List<RuneRow>();piles[pk]=list;}
        list.Add(r);
      }
      foreach(string setName in AllSetNames()){
        double use=SetUsefulness(setName);
        for(int slot=1;slot<=6;slot++){
          string key=SlotThresholdKey(setName,slot);
          List<RuneRow> pile;piles.TryGetValue(key,out pile);
          map[key]=ComputeAutoLine(pile,use,fallback,key,commit);
        }
      }
      foreach(var preset in Presets){
        if(preset==null||string.IsNullOrEmpty(preset.Name))continue;
        foreach(string setName in AllSetNames()){
          double use=PresetSetUsefulness(preset,setName);
          for(int slot=1;slot<=6;slot++){
            string key=PresetQuotaKey(preset.Name,setName,slot);
            List<RuneRow> pile;piles.TryGetValue(key,out pile);
            map[key]=ComputeAutoLine(pile,use,fallback,key,commit);
          }
        }
      }
      if(commit)SaveAutoBatches(fallback);
      return map;
    }
    public static void ApplyRetentionRules(List<RuneRow> rows){
      if(rows==null)return;
      ProtectEquippedDeckRunes(rows);
      SeuilEffectif.Clear();
      var completed=rows.Where(r=>r.Level>=12).ToList();
      var mandatory=completed.Where(IsMandatoryProtected).OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Id).ToList();
      IEnumerable<RuneRow> eligible=completed.Where(r=>!IsBlue(r)&&!ForceInstantSell(r));
      List<RuneRow> selected;
      if(SeuilAuto){
        var lines=BuildAutoThresholds(rows);
        SeuilApres12=RetentionThreshold(rows,Math.Max(1,LimiteRunesConservees));
        selected=new List<RuneRow>();
        foreach(var r in eligible){
          AutoSlotLine line;double cut;string presetKey=PresetQuotaKey(r.BestBuild,r.Set,r.Slot);
          if(!string.IsNullOrEmpty(r.BestBuild)&&lines.TryGetValue(presetKey,out line))cut=line.Threshold;
          else if(lines.TryGetValue(SlotThresholdKey(r.Set,r.Slot),out line))cut=line.Threshold;
          else cut=SeuilApres12;
          if(r.Potential+0.0000001>=cut)selected.Add(r);
        }
        foreach(var kv in lines)SeuilEffectif[kv.Key]=kv.Value.Threshold;
      }else if(!SeuilParSet){
        if(SeuilVenteFixe){
          SeuilApres12=Math.Max(0,ValeurSeuilVenteFixe);
          selected=eligible.Where(r=>r.Potential>=SeuilApres12).OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();
        }else{
          var ranked=eligible.OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();
          int n=Math.Max(1,LimiteRunesConservees);
          if(ranked.Count>=n){selected=ranked.Take(n).ToList();SeuilApres12=selected[selected.Count-1].Potential;}
          else{selected=ranked.Where(r=>r.Potential>=SeuilQualiteMinimum).ToList();SeuilApres12=SeuilQualiteMinimum;}
        }
      }else if(SeuilVenteFixe){
        SeuilApres12=Math.Max(0,ValeurSeuilVenteFixe);
        foreach(var kv in SeuilFixeParSet){for(int slot=1;slot<=6;slot++){string key=SlotThresholdKey(kv.Key,slot);if(!SeuilEffectif.ContainsKey(key))SeuilEffectif[key]=Math.Max(0,kv.Value);}}
        foreach(var kv in SeuilFixeParSlot)SeuilEffectif[kv.Key]=Math.Max(0,kv.Value);
        selected=eligible.Where(r=>r.Potential>=SellThreshold(r.Set,r.Slot)).OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();
      }else{
        SeuilApres12=SeuilQualiteMinimum;
        var groups=new Dictionary<string,List<RuneRow>>(StringComparer.OrdinalIgnoreCase);
        foreach(var r in eligible){
          string key=SlotThresholdKey(r.Set,r.Slot);
          List<RuneRow> list;if(!groups.TryGetValue(key,out list)){list=new List<RuneRow>();groups[key]=list;}
          list.Add(r);
        }
        foreach(string setName in AllSetNames())for(int slot=1;slot<=6;slot++){string key=SlotThresholdKey(setName,slot);if(!groups.ContainsKey(key))groups[key]=new List<RuneRow>();}
        selected=new List<RuneRow>();
        foreach(var kv in groups){
          var ranked=kv.Value.OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();
          int bar=kv.Key.LastIndexOf('|');string setOnly=bar>0?kv.Key.Substring(0,bar):kv.Key;
          int n;bool hasSlot=LimiteParSlot.TryGetValue(kv.Key,out n);
          if(!hasSlot){if(!LimiteParSet.TryGetValue(setOnly,out n))n=Math.Max(1,LimiteRunesConservees);}
          double limit;
          if(n<=0)limit=101;
          else if(ranked.Count>=n){limit=ranked[n-1].Potential;for(int i=0;i<n;i++)selected.Add(ranked[i]);}
          else{limit=SeuilQualiteMinimum;for(int i=0;i<ranked.Count;i++)if(ranked[i].Potential>=limit)selected.Add(ranked[i]);}
          if(kv.Key.Length>0)SeuilEffectif[kv.Key]=limit;
        }
      }
      var keep=new HashSet<long>(mandatory.Concat(selected).Select(r=>r.Id));
      foreach(var r in rows){if(r.Level>=12)r.Action=keep.Contains(r.Id)?"Keep":"Sell";else r.Action=IsMandatoryProtected(r)||(!IsBlue(r)&&!ForceInstantSell(r)&&r.Potential>=PwrUpThreshold(r))?"Pwr up":"Sell";}
      ApplySlotQuota(rows);
    }
    public static double RetentionThreshold(List<RuneRow> rows,int limit){if(rows==null||limit<1)return SeuilQualiteMinimum;var ranked=rows.Where(r=>r.Level>=12&&!IsBlue(r)&&!ForceInstantSell(r)).OrderByDescending(r=>r.Potential).ThenByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();return ranked.Count>=limit?ranked[limit-1].Potential:SeuilQualiteMinimum;}
    public static int RetentionEligibleCount(List<RuneRow> rows){return rows==null?0:rows.Count(r=>r.Level>=12&&!IsBlue(r)&&!ForceInstantSell(r));}
    public static bool IsDeckProtected(RuneRow r){return r!=null&&r.Marker!=null&&r.Marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0;}
    static bool IsReevalProtected(RuneRow r){return r!=null&&(r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0||MatchesAutoReeval(r));}
    static bool IsSpeedProtected(RuneRow r){return r.Marker.IndexOf("rune spd",StringComparison.OrdinalIgnoreCase)>=0||PowerSpeed(r)||PremiumKeep(r);}
    static bool IsMandatoryProtected(RuneRow r){return ProtectedWorldBossRuneIds.Contains(r.Id)||IsDeckProtected(r)||(!IsBlue(r)&&!ForceInstantSell(r)&&(IsReevalProtected(r)||IsSpeedProtected(r)));}
    static bool IsBlue(RuneRow r){return r.Grade<=3;}
    public static bool CanRefine(RuneRow r){return r!=null&&IsLegendSixStarPlus12(r)&&!r.Ancient&&!r.Set.Equals("Intangible",StringComparison.OrdinalIgnoreCase)&&r.Subs.Count==4&&!r.Subs.Any(x=>x.Gemmed)&&!ForceInstantSell(r);}
    // Hero/Rare/Magic (Grade < 5, icone violette ou bleue) et runes pas encore 6★ +12
    // ("de base") : hors TRI REFINEMENT et TRI REEVAL. Grade = rarete SWEX (5 = legendaire),
    // Stars = etoiles.
    public static bool IsLegendSixStarPlus12(RuneRow r){return r!=null&&r.Grade>=5&&r.Stars>=6&&r.Level>=12;}
    static RuneRow BestProjection(RuneRow source,Preset preset){if(source.Level>=12)return source;if(preset==null||(!preset.Preferred.Contains(source.Set)&&!preset.Accepted.Contains(source.Set))||((source.Slot==2||source.Slot==4||source.Slot==6)&&MainFit(preset,source.Slot,source.Main)<=0))return source;int total=source.Grade>=5?4:source.Grade==4?3:source.Grade==3?2:1;int remaining=Math.Max(0,total-source.Level/3);bool wantSpd=Weight(preset,"Spd",source.Set)>0;var variants=new List<RuneRow>();if(source.Subs.Count>=4)variants.Add(OrderSubsForPreset(CopyRune(source),preset));else{string[] stats=wantSpd?new[]{"Spd","HP%","Atk%","Def%","CtR%","CtD%","Res%","Acc%","HP+","Atk+","Def+"}:new[]{"HP%","Atk%","Def%","CtR%","CtD%","Res%","Acc%","HP+","Atk+","Def+","Spd"};foreach(string stat in stats){if(stat==source.Main||stat==source.Innate||source.Subs.Any(x=>x.Stat==stat)||!SlotPossible(source.Slot,stat)||!AccResCompatible(source,stat))continue;var v=OrderSubsForPreset(CopyRune(source),preset);v.Subs.Add(new SubStat{Stat=stat,Value=RollMax(stat)});variants.Add(OrderSubsForPreset(v,preset));}}if(variants.Count==0)variants.Add(OrderSubsForPreset(CopyRune(source),preset));RuneRow winner=null;double winnerScore=-1;foreach(var variant in variants){int rollTargets=variant.Subs.Count;var allocation=new int[Math.Max(1,rollTargets)];SearchProjection(variant,preset,rollTargets,remaining,0,allocation,ref winner,ref winnerScore);}return winner??CopyRune(source);}
    // Spd en tete seulement si le preset valorise Spd (ex. Fast DD oui, Slow DD non).
    static RuneRow OrderSubsForPreset(RuneRow r,Preset preset){if(r==null||r.Subs.Count==0||preset==null)return r;if(Weight(preset,"Spd",r.Set)<=0)return r;int i=r.Subs.FindIndex(x=>x.Stat=="Spd");if(i>0){var spd=r.Subs[i];r.Subs.RemoveAt(i);r.Subs.Insert(0,spd);}return r;}
    static RuneRow BestRefinementProjection(RuneRow source,Preset preset){var variant=CopyRune(source);foreach(var s in variant.Subs){s.Value=RollMax(s.Stat);s.Gemmed=false;}int rolls=source.Grade>=5?4:source.Grade==4?3:source.Grade==3?2:1;RuneRow winner=null;double score=-1;SearchProjection(variant,preset,variant.Subs.Count,rolls,0,new int[variant.Subs.Count],ref winner,ref score);return winner??variant;}
    static double ExpectedRefinementScore(RuneRow source,Preset preset){if(preset==null||source==null||(!preset.Preferred.Contains(source.Set)&&!preset.Accepted.Contains(source.Set))||((source.Slot==2||source.Slot==4||source.Slot==6)&&MainFit(preset,source.Slot,source.Main)<=0))return 0;var variant=CopyRune(source);foreach(var s in variant.Subs){s.Value=RollAverage(s.Stat);s.Grind=0;s.Gemmed=false;}int rolls=source.Grade>=5?4:source.Grade==4?3:source.Grade==3?2:1;double weighted=0,totalWeight=0;ExpectedRefinementAllocation(variant,preset,rolls,0,new int[variant.Subs.Count],ref weighted,ref totalWeight);return totalWeight>0?weighted/totalWeight:0;}
    static void ExpectedRefinementAllocation(RuneRow variant,Preset preset,int remaining,int index,int[] allocation,ref double weighted,ref double totalWeight){if(index==allocation.Length-1){allocation[index]=remaining;var candidate=CopyRune(variant);candidate.Level=12;int rolls=0;double combinations=1;for(int i=0;i<allocation.Length;i++){rolls+=allocation[i];candidate.Subs[i].Value+=allocation[i]*RollAverage(candidate.Subs[i].Stat);combinations/=Factorial(allocation[i]);}combinations*=Factorial(rolls);weighted+=Score(candidate,preset)*combinations;totalWeight+=combinations;return;}for(int n=0;n<=remaining;n++){allocation[index]=n;ExpectedRefinementAllocation(variant,preset,remaining-n,index+1,allocation,ref weighted,ref totalWeight);}}
    static double Factorial(int n){double result=1;for(int i=2;i<=n;i++)result*=i;return result;}
    static void SearchProjection(RuneRow variant,Preset preset,int targets,int remaining,int index,int[] allocation,ref RuneRow winner,ref double winnerScore){if(targets==0){var empty=CopyRune(variant);empty.Level=12;double emptyScore=Score(empty,preset)+RuleBonus(empty);if(emptyScore>winnerScore){winnerScore=emptyScore;winner=empty;}return;}if(index==targets-1){allocation[index]=remaining;var candidate=CopyRune(variant);candidate.Level=12;for(int i=0;i<targets;i++)candidate.Subs[i].Value+=allocation[i]*RollMax(candidate.Subs[i].Stat);double score=Score(candidate,preset)+RuleBonus(candidate);if(score>winnerScore){winnerScore=score;winner=candidate;}return;}for(int rolls=0;rolls<=remaining;rolls++){allocation[index]=rolls;SearchProjection(variant,preset,targets,remaining-rolls,index+1,allocation,ref winner,ref winnerScore);}}
    static RuneRow CopyRune(RuneRow source){var copy=new RuneRow{Id=source.Id,Set=source.Set,Slot=source.Slot,Main=source.Main,MainValue=source.MainValue,Innate=source.Innate,InnateValue=source.InnateValue,Grade=source.Grade,Stars=source.Stars,Level=source.Level,Ancient=source.Ancient,Equipped=source.Equipped,EquippedUnitId=source.EquippedUnitId,EquippedMasterId=source.EquippedMasterId,Marker=source.Marker,Obtained=source.Obtained};foreach(var s in source.Subs)copy.Subs.Add(new SubStat{Stat=s.Stat,Value=s.Value,Gemmed=s.Gemmed,Grind=s.Grind});return copy;}
    static void CalculateReevalPriority(RuneRow r,int[,] counts,double[] avg,Dictionary<string,int> setSlot,Dictionary<string,int> setTotal){r.ReevalPriority=0;r.ReevalBestBuild="";if(r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)<0||r.Grade<5)return;string sk=r.Set.ToLowerInvariant()+"|"+r.Slot;double setScarcity=1;int ss=setSlot.ContainsKey(sk)?setSlot[sk]:0;double setMean=setTotal.ContainsKey(r.Set.ToLowerInvariant())?setTotal[r.Set.ToLowerInvariant()]/6.0:0;setScarcity=ss<=0?1.35:Math.Max(1,Math.Min(1.35,Math.Pow(Math.Max(1,setMean)/ss,.35)));for(int pi=0;pi<Presets.Count;pi++){var p=Presets[pi];if(!p.Preferred.Contains(r.Set)&&!p.Accepted.Contains(r.Set))continue;double mainF=MainFit(p,r.Slot,r.Main);if((r.Slot==2||r.Slot==4||r.Slot==6)&&mainF<=0)continue;var candidates=p.W.Where(k=>k.Value>0&&k.Key!=r.Main&&k.Key!=r.Innate&&SlotPossible(r.Slot,k.Key)).Select(k=>new{Stat=k.Key,W=Weight(p,k.Key,r.Set)}).OrderByDescending(x=>x.W).ToList();double theoretical=0;int used=0;foreach(var c in candidates){if(used>=4)break;double rolls=3.0;if(c.Stat=="Spd"&&PremiumSet(r.Set))rolls=r.Ancient?4.35:3.85;theoretical+=c.W*rolls;used++;}if(used<4)continue;double slotScarcity=counts[pi,Math.Max(0,r.Slot-1)]<=0?1.45:Math.Max(.82,Math.Min(1.45,Math.Pow(Math.Max(1,avg[pi])/counts[pi,Math.Max(0,r.Slot-1)],.45)));double setFit=p.Preferred.Contains(r.Set)?1:.92;double speedUpside=candidates.Any(x=>x.Stat=="Spd")?(PremiumSet(r.Set)?1.18:1.06):1;double score=theoretical*setFit*speedUpside*p.ScoreFactor*mainF+InventoryBonus(p,r.Set,r.Slot,r.Id);if(score>r.ReevalPriority){r.ReevalPriority=Math.Round(score,3);r.ReevalBestBuild=p.Name;}}}
    static void SetNoPreset(RuneRow r){r.Potential=0;r.BestBuild=Loc.T("no_preset");r.Recommendation="";r.RecommendSource="";r.RecommendTarget="";r.RecommendationInStock=false;r.Action=r.Level<12?(PowerSpeed(r)?"Pwr up":"Sell"):(PremiumKeep(r)?"Keep":"Sell");if(ForceInstantSell(r))r.Action="Sell";if(r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0||r.Marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0)r.Action=r.Level<12?"Pwr up":"Keep";}
    static bool InvalidFlatSlot2(RuneRow r){return r!=null&&r.Slot==2&&(r.Main=="HP+"||r.Main=="Atk+"||r.Main=="Def+");}
    // Plus de vente forcee a 26 Spd pour les slots 4/6 a principale plate. Ce seuil est
    // maintenant la colonne Auto-Keep "Flat46Spd", vide = pas de regle.
    static bool ForceInstantSell(RuneRow r){return InvalidFlatSlot2(r);}
    static bool IsUsable(RuneRow r,double score){if(ForceInstantSell(r))return false;if(IsBlue(r)&&!IsDeckProtected(r))return false;return score>0||IsDeckProtected(r);}
    static double MainFit(Preset p,int slot,string main){if(p==null||(slot!=2&&slot!=4&&slot!=6))return 1;HashSet<string> set;if(p.Main.TryGetValue(slot,out set)&&set.Contains(main))return 1;if(p.MainAccepted.TryGetValue(slot,out set)&&set.Contains(main))return FacteurMainAcceptable;return 0;}
    // Nom affiche seulement : si un autre preset a les memes priorites sur les stats
    // DEJA presentes (ou gemmables depuis une sub morte), on peut montrer le nom plus
    // simple (Bruiser, pas Bruiser ACC sans Acc). Fast DD et Slow DD restent des
    // presets separes : le gagnant est toujours le meilleur Score brut.
    static bool StatOnRune(RuneRow r,string stat){
      if(r==null||string.IsNullOrEmpty(stat))return false;
      if(string.Equals(r.Main,stat,StringComparison.OrdinalIgnoreCase))return true;
      if(string.Equals(r.Innate,stat,StringComparison.OrdinalIgnoreCase))return true;
      for(int i=0;i<r.Subs.Count;i++){
        if(r.Subs[i].Gemmed)continue;
        if(string.Equals(r.Subs[i].Stat,stat,StringComparison.OrdinalIgnoreCase))return true;
      }
      return false;
    }
    static bool CanStillRollNewStat(RuneRow r){return r!=null&&r.Level<12&&r.Subs.Count<4;}
    static double StatPriority(Preset p,string stat){double v;return p!=null&&p.W.TryGetValue(stat,out v)?v:0;}
    static bool CanGemFromJunk(RuneRow r,Preset p,string target){
      if(r==null||p==null||string.IsNullOrEmpty(target)||StatOnRune(r,target))return false;
      if(StatPriority(p,target)<=0)return false;
      if(target==r.Main||target==r.Innate||!SlotPossible(r.Slot,target))return false;
      bool hasGem=false;
      for(int i=0;i<r.Subs.Count;i++)if(r.Subs[i].Gemmed){hasGem=true;break;}
      for(int i=0;i<r.Subs.Count;i++){
        var src=r.Subs[i];
        if(hasGem&&!src.Gemmed)continue;
        if(PercentMustBeKept(r,src,hasGem))continue;
        if(!src.Gemmed&&StatPriority(p,src.Stat)>0)continue;
        if(Weight(p,target,r.Set)+0.0000001<Weight(p,src.Stat,r.Set))continue;
        if(IsFlat(target)&&!IsFlat(src.Stat)&&Weight(p,target,r.Set)<=Weight(p,src.Stat,r.Set)+0.0000001)continue;
        if(!AccResCompatible(r,target,src))continue;
        return true;
      }
      return false;
    }
    static bool SameOnRunePriorities(Preset a,Preset b,RuneRow r){
      if(a==null||b==null||r==null)return false;
      for(int i=0;i<PresetStatOrder.Length;i++){
        string stat=PresetStatOrder[i];
        if(!StatOnRune(r,stat)&&!CanGemFromJunk(r,a,stat)&&!CanGemFromJunk(r,b,stat))continue;
        if(StatPriority(a,stat)!=StatPriority(b,stat))return false;
      }
      return true;
    }
    static bool IsSimplerUnusedExtra(Preset simple,Preset extra,RuneRow r){
      if(simple==null||extra==null||r==null)return false;
      bool strict=false;
      for(int i=0;i<PresetStatOrder.Length;i++){
        string stat=PresetStatOrder[i];
        double sw=StatPriority(simple,stat),ew=StatPriority(extra,stat);
        if(sw>ew)return false;
        if(ew>sw){
          strict=true;
          if(StatOnRune(r,stat)||CanGemFromJunk(r,extra,stat))return false;
        }
      }
      return strict;
    }
    // Egalite de potentiel entre presets (ex. Support qui veut Acc et PvP def qui veut Res,
    // tous deux au meme score car le potentiel compte deja la meilleure gemme possible) :
    // on garde le preset qui valorise la stat DEJA gemmee. Sinon le choix tombait sur
    // l'autre preset, qui conseillait de changer la gemme ; une fois changee, l'egalite
    // basculait et l'appli conseillait de remettre l'ancienne (aller-retour sans fin).
    static int PreferKeepingGem(RuneRow r,double[] scores,int named){
      if(r==null||scores==null||named<0||named>=scores.Length||named>=Presets.Count)return named;
      var gem=r.Subs.FirstOrDefault(x=>x.Gemmed);
      if(gem==null||Weight(Presets[named],gem.Stat,r.Set)>0)return named;
      int best=named;double bestW=0;
      for(int p=0;p<scores.Length&&p<Presets.Count;p++){
        if(p==named||Math.Abs(scores[p]-scores[named])>0.0005)continue;
        double w=Weight(Presets[p],gem.Stat,r.Set);
        if(w>bestW+0.0000001){bestW=w;best=p;}
      }
      return best;
    }
    static int PreferCoveredName(RuneRow r,double[] scores,int bp){
      if(r==null||scores==null||Presets==null||bp<0||bp>=Presets.Count||CanStillRollNewStat(r))return bp;
      int pick=bp;
      int guard=0;
      while(guard++<Presets.Count){
        int next=-1;
        for(int p=0;p<Presets.Count;p++){
          if(p==pick||p>=scores.Length||scores[p]<=0)continue;
          if(!SameOnRunePriorities(Presets[p],Presets[pick],r))continue;
          if(!IsSimplerUnusedExtra(Presets[p],Presets[pick],r))continue;
          next=p;
        }
        if(next<0)break;
        pick=next;
      }
      return pick;
    }
    // Non-grindable get a simulated grind so 1 max roll matches grindable:
    // Crit ↔ Spd (+5), CritD/Acc/Res ↔ % (+10). Then normalize by that full package
    // so EVERY max roll scores the same (weight * 1), e.g. Spd6 = Crit6 = CritD7 = HP%8.
    // Meule hors potential: SubPoints = rolls de valeur seule (gemme deja dans Value).
    // Scale garde l'echelle UI (~2.25 pts / roll max). Contribution (meule +0.5) reste pour
    // classer les gemmes dans Recommend — GemBonus doit etre en unites SubPoints sinon le
    // potential monte encore apres gemme reelle (simulation sous-comptee).
    const double RollPointScale=1.6929; // 1.782 -5%
    static double SubPointOf(Preset p,RuneRow r,string stat,double value){
      double w=Weight(p,stat,r.Set);if(w<=0)return 0;
      double roll=RollMax(stat);if(roll<=0)return 0;
      return w*(value/roll)*RollPointScale;
    }
    static double SubPoints(Preset p,RuneRow r,SubStat s){return SubPointOf(p,r,s.Stat,s.Value);}
    static double Score(RuneRow r,Preset p){if(ForceInstantSell(r))return 0;if(!p.Preferred.Contains(r.Set)&&!p.Accepted.Contains(r.Set))return 0;double mainF=MainFit(p,r.Slot,r.Main);if((r.Slot==2||r.Slot==4||r.Slot==6)&&mainF<=0)return 0;double points=0,bestW=0;foreach(var s in r.Subs){double w=Weight(p,s.Stat,r.Set);bestW=Math.Max(bestW,w);points+=SubPoints(p,r,s);}if(r.Level>=12&&!r.LockGem)points+=GemBonus(r,p);int totalRolls=r.Grade>=5?4:r.Grade==4?3:r.Grade==3?2:1;int remaining=r.Level<12?Math.Max(0,totalRolls-r.Level/3):0;points+=remaining*bestW*.75;double setF=p.Preferred.Contains(r.Set)?1:FacteurSetAcceptable;return 10*Math.Pow(Math.Max(0,points/11),1.15)*setF*mainF*p.ScoreFactor;}
    // Simule le Spd "atteignable" en projetant les rolls futurs restants sur une rune pas
    // encore +12 (ou renvoie le Spd actuel si deja +12). Utilise par les regles Stat=="Spd"
    // Projected=true dans RuleBonus — independant du preset choisi ou de la repartition de
    // rolls jugee "optimale" pour ce preset, sinon le bonus se perdait des qu'un autre stat
    // rapportait un peu plus de points, meme quand la rune POUVAIT viser un palier Spd.
    static double AchievableSpeed(RuneRow r){
      double achievable;
      if(r.Level>=12)achievable=Speed(r);
      else{
        var spdSub=r.Subs.FirstOrDefault(x=>x.Stat=="Spd");
        int total=r.Grade>=5?4:r.Grade==4?3:r.Grade==3?2:1;int remaining=Math.Max(0,total-r.Level/3);
        if(spdSub!=null)achievable=spdSub.Value+remaining*RollMax("Spd");
        else if(remaining>0&&r.Subs.Count<4&&SlotPossible(r.Slot,"Spd")&&r.Main!="Spd"&&r.Innate!="Spd")achievable=remaining*RollMax("Spd");
        else achievable=Speed(r);
      }
      return achievable;
    }
    // Valeur actuelle (non projetee) d'une stat sur une rune, pour les regles perso qui ne
    // sont pas Stat=="Spd"+Projected. Si la stat est la stat principale de la rune, on
    // considere le seuil toujours atteint (valeur sentinelle tres haute).
    static double CurrentStatValue(RuneRow r,string stat){
      if(r.Main==stat)return 999999;
      var sub=r.Subs.FirstOrDefault(x=>x.Stat==stat);
      if(sub==null)return 0;
      return sub.Value+(r.Level>=12?GrindMax(stat,r.Ancient):0);
    }
    // Applique toutes les regles de ScoreRules (bouton "Regles") et additionne les bonus des
    // regles qui matchent (Set + seuil de Stat atteint). Voir commentaire sur ScoreRules.
    static double RuleBonus(RuneRow r){
      double total=0;
      foreach(var rule in ScoreRules){
        if(rule.Sets.Count>0&&!rule.Sets.Any(x=>string.Equals(x,r.Set,StringComparison.OrdinalIgnoreCase)))continue;
        if(rule.Slots.Count>0&&!rule.Slots.Contains(r.Slot))continue;
        double value=rule.Projected&&string.Equals(rule.Stat,"Spd",StringComparison.OrdinalIgnoreCase)?AchievableSpeed(r):CurrentStatValue(r,rule.Stat);
        if(value>=rule.Threshold)total+=rule.Bonus;
      }
      return total;
    }
    static double GemBonus(RuneRow r,Preset p){string src,target;return GemBonusEx(r,p,out src,out target);}
    // Plafond = gemme legendaire de la stat au % le plus haut. Un flat a 90% ne passe
    // pas devant un % a 100% juste parce que la gemme flat a plus de rolls.
    static double GemBonusEx(RuneRow r,Preset p,out string bestSrc,out string bestTarget){
      bestSrc="";bestTarget="";double best=0;bool hasGem=r.Subs.Any(x=>x.Gemmed);
      foreach(var src in r.Subs){if(hasGem&&!src.Gemmed)continue;foreach(string target in p.W.Keys){bool same=src.Stat==target;if(!same&&PercentMustBeKept(r,src,hasGem))continue;if(Weight(p,target,r.Set)<=0||Rank(p,target)>=4||(!same&&r.Subs.Any(x=>x.Stat==target))||target==r.Main||target==r.Innate||!SlotPossible(r.Slot,target)||!AccResCompatible(r,target,src))continue;if(Weight(p,target,r.Set)+0.0000001<Weight(p,src.Stat,r.Set))continue;if(IsFlat(target)&&!IsFlat(src.Stat)&&Weight(p,target,r.Set)<=Weight(p,src.Stat,r.Set)+0.0000001)continue;double gain=SubPointOf(p,r,target,GemMax(target,r.Ancient))-SubPointOf(p,r,src.Stat,src.Value);if(gain>0&&PreferGemTarget(p,r,target,gain,bestTarget,best)){best=gain;bestSrc=src.Stat;bestTarget=target;}}}
      return Math.Max(0,best);
    }
    static bool PreferGemTarget(Preset p,RuneRow r,string candidate,double candidateGain,string current,double currentGain){
      if(current==null||current.Length==0)return true;
      double cw=Weight(p,candidate,r.Set),bw=Weight(p,current,r.Set);
      if(cw>bw+0.0000001)return true;
      if(cw+0.0000001<bw)return false;
      bool candFlat=IsFlat(candidate),curFlat=IsFlat(current);
      if(candFlat!=curFlat)return !candFlat;
      return candidateGain>currentGain;
    }
    // Compare la rune sans la gemme imaginaire deja comptee dans le chiffre.
    // Sinon un CR violet en stock perd contre un CR legendaire theorique,
    // et la case propose de monter une stat deja a 100%.
    static bool GemLowersPotential(RuneRow r,Preset p,SubStat src,string target,double value){
      if(r==null||p==null||src==null||value<=0)return true;
      int idx=-1;
      for(int i=0;i<r.Subs.Count;i++)if(object.ReferenceEquals(r.Subs[i],src)){idx=i;break;}
      if(idx<0)return true;
      RuneRow baseline=CopyRune(r);
      baseline.LockGem=true;
      RuneRow copy=CopyRune(r);
      copy.Subs[idx]=new SubStat{Stat=target,Value=value,Grind=0,Gemmed=true};
      copy.LockGem=true;
      if(ShownGemPotential(copy,p)+0.0000001<ShownGemPotential(baseline,p))return true;
      // Potentiel complet (meilleure gemme encore possible comptee) : apres une gemme, le jeu ne
      // laisse regemmer que cette sous-stat. Une gemme qui ferme une meilleure option (ex. Res 5->9
      // alors que le potentiel comptait Spd 5->10) fait baisser le score : on ne la conseille pas.
      if(r.Level>=12&&!r.LockGem){
        RuneRow now=CopyRune(r);now.LockGem=false;
        RuneRow after=CopyRune(r);after.Subs[idx]=new SubStat{Stat=target,Value=value,Grind=0,Gemmed=true};after.LockGem=false;
        if(ShownGemPotential(after,p)+0.0005<ShownGemPotential(now,p))return true;
      }
      return false;
    }
    static double ShownGemPotential(RuneRow r,Preset p){
      double raw=Score(r,p);
      double bonus=raw>0?InventoryBonus(p,r.Set,r.Slot,r.Id):0;
      return Math.Round((raw+bonus+RuleBonus(r))*SetPotentialFactor(r.Set),3);
    }
    // Le % du preset decide pour toutes les stats. On enleve d'abord le % le plus bas,
    // et on gemme le % le plus haut. A % egal, le % bat le flat.
    static bool BetterGemChoice(Preset p,RuneRow r,SubStat src,string t,double gain,SubStat cur,string curT,double curGain){
      if(cur==null||curT==null||curT.Length==0)return true;
      double sw=Weight(p,src.Stat,r.Set),cw=Weight(p,cur.Stat,r.Set);
      if(sw+0.0000001<cw)return true;
      if(sw>cw+0.0000001)return false;
      int sib=sw<=0?LinkedPriorityRank(p,src.Stat):4;
      int curSib=cw<=0?LinkedPriorityRank(p,cur.Stat):4;
      if(sib>curSib)return true;
      if(sib<curSib)return false;
      double tw=Weight(p,t,r.Set),ctw=Weight(p,curT,r.Set);
      if(tw>ctw+0.0000001)return true;
      if(tw+0.0000001<ctw)return false;
      bool flatT=IsFlat(t),curFlatT=IsFlat(curT);
      if(flatT!=curFlatT)return !flatT;
      bool flatSrc=IsFlat(src.Stat),curFlatSrc=IsFlat(cur.Stat);
      if(flatSrc!=curFlatSrc)return flatSrc;
      return gain>curGain;
    }
    static string Recommend(RuneRow r,Preset p){double best=double.MinValue;SubStat source=null;string target="";bool hasGem=r.Subs.Any(x=>x.Gemmed);r.RecommendationInStock=false;foreach(var src in r.Subs){if(hasGem&&!src.Gemmed)continue;foreach(string t in p.W.Keys){if(Weight(p,t,r.Set)<=0||t==r.Main||t==r.Innate||!SlotPossible(r.Slot,t)||!AccResCompatible(r,t,src))continue;bool same=src.Stat==t;if(!same&&PercentMustBeKept(r,src,hasGem))continue;if(!same&&r.Subs.Any(x=>x.Stat==t))continue;if(same&&WorseSourceCanFillMissingP1(r,p,src,hasGem))continue;if(!GemTargetAllowed(r,p,src,t,same,hasGem))continue;if(IsFlat(t)&&!IsFlat(src.Stat)&&Weight(p,t,r.Set)<=Weight(p,src.Stat,r.Set)+0.0000001)continue;double available=GemRecommendMax(r,t,same,src.Value);if(available<=0)continue;double gain=Contribution(t,available,Weight(p,t,r.Set),r.Ancient)-SourceCost(p,r,src);if(gain<=0||GemLowersPotential(r,p,src,t,available))continue;if(!BetterGemChoice(p,r,src,t,gain,source,target,best))continue;best=gain;source=src;target=t;}}if(source==null){r.RecommendSource="";r.RecommendTarget="";return Loc.T("gem_max");}bool samePick=target==source.Stat;double stockMax=StockGemMax(r,target);double displayed;bool inStock;if(samePick){if(stockMax>source.Value){displayed=stockMax;inStock=true;}else if(GemMax(target,r.Ancient)>source.Value){displayed=GemMax(target,r.Ancient);inStock=false;}else{r.RecommendSource="";r.RecommendTarget="";return Loc.T("gem_max");}}else{displayed=stockMax>0?stockMax:GemMax(target,r.Ancient);inStock=stockMax>0;}double actualGain=Contribution(target,displayed,Weight(p,target,r.Set),r.Ancient)-SourceCost(p,r,source);if((samePick&&displayed<=source.Value)||actualGain<=0||GemLowersPotential(r,p,source,target,displayed)){r.RecommendSource="";r.RecommendTarget="";return Loc.T("gem_max");}r.RecommendSource=source.Stat;r.RecommendTarget=target;r.RecommendationInStock=inStock;return source.BaseDisplay+" → "+new SubStat{Stat=target,Value=displayed}.BaseDisplay;}
    // Same-stat seulement quand aucune stat plus haute en % n'est gemmable.
    // Sinon le % le plus haut gagne, pour toutes les stats. A % egal, un flat
    // peut devenir le pourcentage.
    static bool GemTargetAllowed(RuneRow r,Preset p,SubStat src,string t,bool same,bool hasGem){
      double tw=Weight(p,t,r.Set);
      if(tw<=0)return false;
      if(same)return !HasHigherPercentGem(r,p,hasGem,tw);
      double sw=Weight(p,src.Stat,r.Set);
      if(tw>sw+0.0000001)return true;
      return tw+0.0000001>=sw&&IsFlat(src.Stat)&&!IsFlat(t);
    }
    static bool HasHigherPercentGem(RuneRow r,Preset p,bool hasGem,double than){
      if(r==null||p==null)return false;
      foreach(var src in r.Subs){
        if(hasGem&&!src.Gemmed)continue;
        foreach(string t in p.W.Keys){
          double tw=Weight(p,t,r.Set);
          if(tw<=than+0.0000001||t==r.Main||t==r.Innate||!SlotPossible(r.Slot,t)||!AccResCompatible(r,t,src))continue;
          bool same=src.Stat==t;
          if(!same&&PercentMustBeKept(r,src,hasGem))continue;
          if(!same&&r.Subs.Any(x=>x.Stat==t))continue;
          if(!same){
            double sw=Weight(p,src.Stat,r.Set);
            if(!(tw>sw+0.0000001||(tw+0.0000001>=sw&&IsFlat(src.Stat)&&!IsFlat(t))))continue;
          }
          if(IsFlat(t)&&!IsFlat(src.Stat)&&tw<=Weight(p,src.Stat,r.Set)+0.0000001)continue;
          double available=GemRecommendMax(r,t,same,src.Value);
          if(available<=0)continue;
          if(Contribution(t,available,Weight(p,t,r.Set),r.Ancient)-SourceCost(p,r,src)>0&&!GemLowersPotential(r,p,src,t,available))return true;
        }
      }
      return false;
    }
    // Une sub plus basse en % ne se gemme pas sur elle-meme tant qu'elle peut
    // remplir une stat au moins aussi haute. Toutes les stats, tous les presets.
    static bool WorseSourceCanFillMissingP1(RuneRow r,Preset p,SubStat keep,bool hasGem){
      if(r==null||p==null||keep==null)return false;
      double keepW=Weight(p,keep.Stat,r.Set);
      foreach(var src in r.Subs){
        if(src==keep)continue;
        if(hasGem&&!src.Gemmed)continue;
        if(PercentMustBeKept(r,src,hasGem))continue;
        if(Weight(p,src.Stat,r.Set)+0.0000001>=keepW)continue;
        foreach(string t in p.W.Keys){
          double tw=Weight(p,t,r.Set);
          if(tw+0.0000001<keepW||t==src.Stat||t==r.Main||t==r.Innate)continue;
          if(r.Subs.Any(x=>x.Stat==t)||!SlotPossible(r.Slot,t)||!AccResCompatible(r,t,src))continue;
          if(IsFlat(t)&&!IsFlat(src.Stat)&&tw<=Weight(p,src.Stat,r.Set)+0.0000001)continue;
          double available=DisplayedGemMax(r,t);
          if(Contribution(t,available,Weight(p,t,r.Set),r.Ancient)-SourceCost(p,r,src)>0&&!GemLowersPotential(r,p,src,t,available))return true;
        }
      }
      return false;
    }
    static bool PercentMustBeKept(RuneRow r,SubStat src,bool hasGem){string flat=src.Stat=="HP%"?"HP+":src.Stat=="Atk%"?"Atk+":src.Stat=="Def%"?"Def+":"";if(flat.Length==0)return false;return r.Subs.Any(x=>x.Stat==flat&&(!hasGem||x.Gemmed));}
    static double Contribution(string s,double v,double w,bool a){return w*(v/RollMax(s)+(Grindable(s)?.5:0));}
    // Stats Non (poids 0) avaient un cout de gem identique a 0 : la premiere sub
    // de la liste gagnait, donc CtR% +8 (1 roll) etait gemmee et Atk+ 15 gardé
    // alors que les deux sont Non en Support. On garde un reliquat hors preset :
    // rolls extra + crit/spd/cd valent plus qu'un flat mort.
    static double SourceCost(Preset p,RuneRow r,SubStat src){
      if(src==null)return 0;
      double w=Weight(p,src.Stat,r.Set);
      if(w>0)return Contribution(src.Stat,src.Value,w,r.Ancient);
      return UnusedSubKeep(src);
    }
    static double UnusedSubKeep(SubStat src){
      if(src==null)return 0;
      double max=RollMax(src.Stat);if(max<=0)return 0;
      double kept=src.Value+src.Grind;
      double extra=Math.Max(0,kept/max-1);
      double quality=0.18;
      if(src.Stat=="HP+")quality=.36;
      else if(src.Stat=="Atk+")quality=.08;
      else if(src.Stat=="Def+")quality=.05;
      else if(src.Stat=="Spd"||src.Stat=="CtR%"||src.Stat=="CtD%")quality=.30;
      return quality*(1+extra*1.5);
    }
    // HP+/HP%, Atk+/Atk%, Def+/Def% : si l'une est P1/P2/P3, l'autre P0 se garde
    // quand deux junk se battent (Res% vs HP+ alors que HP% est P2). Tous presets.
    static string LinkedPairStat(string s){if(s=="HP+"||s=="HP%")return s=="HP+"?"HP%":"HP+";if(s=="Atk+"||s=="Atk%")return s=="Atk+"?"Atk%":"Atk+";if(s=="Def+"||s=="Def%")return s=="Def+"?"Def%":"Def+";return "";}
    static int LinkedPriorityRank(Preset p,string s){string o=LinkedPairStat(s);return o.Length==0?4:Rank(p,o);}
    static bool IsFlat(string s){return s=="HP+"||s=="Atk+"||s=="Def+";}
    static bool Grindable(string s){return s=="HP+"||s=="HP%"||s=="Atk+"||s=="Atk%"||s=="Def+"||s=="Def%"||s=="Spd";}
    static bool SlotPossible(int slot,string s){return !(slot==1&&(s=="Def+"||s=="Def%"))&&!(slot==3&&(s=="Atk+"||s=="Atk%"));} static bool AccResCompatible(RuneRow r,string t,SubStat replacing=null){if(t=="Acc%")return r.Main!="Res%"&&!r.Subs.Any(x=>x.Stat=="Res%"&&x!=replacing);if(t=="Res%")return r.Main!="Acc%"&&!r.Subs.Any(x=>x.Stat=="Acc%"&&x!=replacing);return true;}
    static double Weight(Preset p,string s,string set){double pct;if(p==null||!p.W.TryGetValue(s,out pct)||pct<=0)return 0;return pct;}
    static double PresetWeightSum(Preset p){if(p==null)return 0;double sum=0;foreach(var kv in p.W)if(kv.Value>0)sum+=kv.Value;return sum;}
    static int Rank(Preset p,string s){double pct;if(p==null||!p.W.TryGetValue(s,out pct)||pct<=0)return 4;if(pct>=.85)return 1;if(pct>=.35)return 2;return 3;}
    static double RollMax(string s){return s=="HP+"?375:(s=="Atk+"||s=="Def+")?20:(s=="Spd"||s=="CtR%")?6:s=="CtD%"?7:8;} static double RollAverage(string s){return s=="HP+"?255:(s=="Atk+"||s=="Def+")?15:s=="Spd"?5:s=="CtR%"?5:s=="CtD%"?5.5:6;} static double GrindMax(string s,bool a){if(s=="HP+")return a?610:550;if(s=="Atk+"||s=="Def+")return a?34:30;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?12:10;if(s=="Spd")return a?6:5;return 0;} static double GemMax(string s,bool a){if(s=="HP+")return a?640:580;if(s=="Atk+"||s=="Def+")return a?44:40;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?15:13;if(s=="Spd")return a?11:10;if(s=="CtR%")return a?10:9;if(s=="CtD%")return a?12:10;if(s=="Res%"||s=="Acc%")return a?13:11;return 0;}
    static double GemMaxViolet(string s,bool a){if(s=="HP+")return a?440:380;if(s=="Atk+"||s=="Def+")return a?30:26;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?13:11;if(s=="Spd")return a?9:8;if(s=="CtR%")return a?8:7;if(s=="CtD%")return a?10:8;if(s=="Res%"||s=="Acc%")return a?11:9;return 0;}
    static bool HasGemGrade(RuneRow r,string stat,int grade){if(CountUsableCraft(r.Ancient,"Gemme",r.Set,stat,grade)>0)return true;if(!r.Ancient&&CountUsableCraft(false,"Gemme","Immemorial",stat,grade)>0)return true;return false;}
    // Max roll reachable with gems actually owned (0 if none). Violet alone must not claim legend max.
    static double StockGemMax(RuneRow r,string stat){double best=0;if(HasGemGrade(r,stat,5))best=Math.Max(best,GemMax(stat,r.Ancient));if(HasGemGrade(r,stat,4))best=Math.Max(best,GemMaxViolet(stat,r.Ancient));return best;}
    static double DisplayedGemMax(RuneRow r,string stat){double stock=StockGemMax(r,stat);return stock>0?stock:GemMax(stat,r.Ancient);}
    // Same-stat: owned max if it beats current (violet/legend in stock); else still show
    // theoretical legend max for the UI. Different-stat: owned max, else theoretical legend.
    // RecommendationInStock stays false when only a weaker owned grade cannot beat current.
    static double GemRecommendMax(RuneRow r,string stat,bool same,double currentValue){
      double stock=StockGemMax(r,stat);
      if(same){
        if(stock>currentValue)return stock;
        if(GemMax(stat,r.Ancient)>currentValue)return GemMax(stat,r.Ancient);
        return 0;
      }
      return stock>0?stock:GemMax(stat,r.Ancient);
    }
    static bool PremiumSet(string s){return new[]{"Violent","Swift","Will","Intangible","Despair","Seal"}.Contains(s);} static double Speed(RuneRow r){var s=r.Subs.FirstOrDefault(x=>x.Stat=="Spd");return s==null?0:s.Value;}
    // Auto-Keep : grille set x stat editable par l'utilisateur (bouton "Auto-Keep" dans
    // RuneManagerApp.cs). La rune est protegee si une stat inscrite (seuil > 0) peut
    // atteindre ce seuil avec les power-ups restants, en rolls max, meme si la stat n'est
    // pas encore sur la rune (ligne libre). Ex. Destroy seuil Spd 20 : +9 avec 21 Spd, ou
    // +6 avec 14 Spd et 1 roll restant. Sous +12 l'action reste Pwr up, a +12 elle passe
    // en Keep. Le Spd du slot 2 est ignore. Flat46Spd ne vise que les slots 4 et 6 dont
    // la principale est plate. Ces runes ignorent les autres colonnes : une principale
    // plate en 4/6 n'est pas gardee par Def% ou Spd, seulement par Flat46Spd.
    // 0/absent = desactive. Valeurs par defaut = ancien comportement fige (seul SPD :
    // 22 sets premium, 24 les autres). Les colonnes HP+/Atk+/Def+ ne sont plus proposees.
    public static readonly string[] AutoKeepStats={"HP%","Atk%","Def%","Spd","Res%","Acc%","CtR%","CtD%","Flat46Spd"};
    static Dictionary<string,Dictionary<string,double>> BuildDefaultAutoKeep(){var d=new Dictionary<string,Dictionary<string,double>>(StringComparer.OrdinalIgnoreCase);foreach(var setName in Sets.Values.Distinct()){var row=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);foreach(var st in AutoKeepStats)row[st]=0;row["Spd"]=PremiumSet(setName)?22:24;d[setName]=row;}return d;}
    public static Dictionary<string,Dictionary<string,double>> AutoKeepThresholds=BuildDefaultAutoKeep();
    public sealed class AutoReevalRule { public string Set=""; public string Slots=""; public string Innate=""; public double Min; public bool Ancient; }
    public static readonly List<AutoReevalRule> AutoReevalRules=new List<AutoReevalRule>();
    static bool AutoReevalSlot(string slots,int slot){if(string.IsNullOrWhiteSpace(slots))return true;string[] parts=slots.Split(',');for(int i=0;i<parts.Length;i++){int n;if(int.TryParse(parts[i].Trim(),out n)&&n==slot)return true;}return false;}
    static bool AutoReevalInnate(string runeInnate,string ruleInnate){if(string.IsNullOrEmpty(runeInnate)||string.IsNullOrEmpty(ruleInnate))return false;if(string.Equals(runeInnate,ruleInnate,StringComparison.OrdinalIgnoreCase))return true;return string.Equals(runeInnate,ruleInnate+"%",StringComparison.OrdinalIgnoreCase);}
    public static readonly string[] AutoReevalInnateStats={"HP+","HP%","Atk+","Atk%","Def+","Def%","Spd","CtR%","CtD%","Res%","Acc%"};
    public static List<string> InnatesForSlot(int slot){var list=new List<string>();foreach(string stat in AutoReevalInnateStats)if(SlotPossible(slot,stat))list.Add(stat);return list;}
    public static int[] InnateMinimums(string stat,bool ancient){
      if(ancient){
        if(stat=="HP%")return new[]{5,6,7,8,9,10};
        if(stat=="Atk%"||stat=="Def%"||stat=="Res%"||stat=="Acc%")return new[]{4,5,6,7,8,9,10};
        if(stat=="CtR%")return new[]{4,5,6,7};
        if(stat=="CtD%")return new[]{4,5,6,7,8};
        if(stat=="Spd")return new[]{4,5,6,7};
        if(stat=="Atk+"||stat=="Def+"){var a=new int[21];for(int i=0;i<21;i++)a[i]=10+i;return a;}
        if(stat=="HP+"){var a=new List<int>();for(int v=180;v<=540;v+=20)a.Add(v);return a.ToArray();}
        return new int[0];
      }
      if(stat=="HP%")return new[]{5,6,7,8};
      if(stat=="Atk%"||stat=="Def%"||stat=="Res%"||stat=="Acc%")return new[]{4,5,6,7,8};
      if(stat=="CtR%")return new[]{4,5,6};
      if(stat=="CtD%")return new[]{4,5,6,7};
      if(stat=="Spd")return new[]{4,5,6};
      if(stat=="Atk+"||stat=="Def+"){var b=new int[11];for(int i=0;i<11;i++)b[i]=10+i;return b;}
      if(stat=="HP+"){var b=new List<int>();for(int v=135;v<=375;v+=15)b.Add(v);if(b[b.Count-1]!=375)b.Add(375);return b.ToArray();}
      return new int[0];
    }
    static bool AutoReevalMainAllowed(RuneRow r){if(r==null||(r.Slot!=2&&r.Slot!=4&&r.Slot!=6))return true;for(int i=0;i<Presets.Count;i++){Preset p=Presets[i];if(p==null||(!p.Preferred.Contains(r.Set)&&!p.Accepted.Contains(r.Set)))continue;HashSet<string> mains;if(p.Main!=null&&p.Main.TryGetValue(r.Slot,out mains)&&mains!=null&&mains.Contains(r.Main))return true;if(p.MainAccepted!=null&&p.MainAccepted.TryGetValue(r.Slot,out mains)&&mains!=null&&mains.Contains(r.Main))return true;}return false;}
    public static bool MatchesAutoReeval(RuneRow r){if(r==null||r.Grade<5||r.Stars<6||string.IsNullOrEmpty(r.Innate)||r.Set.Equals("Intangible",StringComparison.OrdinalIgnoreCase))return false;if(r.Slot==6&&IsFlat(r.Main))return false;if(!AutoReevalMainAllowed(r))return false;for(int i=0;i<AutoReevalRules.Count;i++){AutoReevalRule rule=AutoReevalRules[i];if(rule==null||string.IsNullOrEmpty(rule.Innate)||rule.Ancient!=r.Ancient)continue;if(!string.IsNullOrEmpty(rule.Set)&&!r.Set.Equals(rule.Set,StringComparison.OrdinalIgnoreCase))continue;if(!AutoReevalSlot(rule.Slots,r.Slot))continue;if(!AutoReevalInnate(r.Innate,rule.Innate.Trim()))continue;if(r.InnateValue+0.0000001<rule.Min)continue;return true;}return false;}
    static int RemainingPowerUps(RuneRow r){if(r==null||r.Level>=12)return 0;int total=r.Grade>=5?4:r.Grade==4?3:r.Grade==3?2:1;return Math.Max(0,total-r.Level/3);}
    static double AchievableAutoKeep(RuneRow r,string stat){var sub=r.Subs.FirstOrDefault(x=>string.Equals(x.Stat,stat,StringComparison.OrdinalIgnoreCase));int remaining=RemainingPowerUps(r);if(sub!=null)return sub.Value+remaining*RollMax(stat);if(remaining>0&&r.Subs.Count<4&&SlotPossible(r.Slot,stat)&&!string.Equals(r.Main,stat,StringComparison.OrdinalIgnoreCase)&&!string.Equals(r.Innate,stat,StringComparison.OrdinalIgnoreCase)&&AccResCompatible(r,stat))return remaining*RollMax(stat);return 0;}
    static bool FlatSlot46(RuneRow r){return r!=null&&(r.Slot==4||r.Slot==6)&&(r.Main=="HP+"||r.Main=="Atk+"||r.Main=="Def+");}
    static bool PremiumKeep(RuneRow r){if(r==null)return false;Dictionary<string,double> row;if(!AutoKeepThresholds.TryGetValue(r.Set,out row))return false;bool flat46=FlatSlot46(r);foreach(var kv in row){if(kv.Value<=0)continue;if(string.Equals(kv.Key,"Flat46Spd",StringComparison.OrdinalIgnoreCase)){if(flat46&&AchievableSpeed(r)>=kv.Value)return true;continue;}if(flat46)continue;if(IsFlat(kv.Key))continue;if(r.Slot==2&&string.Equals(kv.Key,"Spd",StringComparison.OrdinalIgnoreCase))continue;if(AchievableAutoKeep(r,kv.Key)>=kv.Value)return true;}return false;}
    static bool PowerSpeed(RuneRow r){if(r.Slot==2||r.Level>=12||Speed(r)<=0)return false;int rem=r.Grade>=5?Math.Max(0,4-r.Level/3):PremiumSet(r.Set)?Math.Max(0,3-r.Level/3):0;return Speed(r)+rem*6>=23;}
    public static string FormatStatWeight(double v){if(v<=0)return "0%";return Math.Round(v*100).ToString(CultureInfo.InvariantCulture)+"%";}
    public static double ParseStatWeight(string lab,string stat){
      if(string.IsNullOrEmpty(lab))return 0;
      string t=lab.Trim();
      if(t=="Non"||t=="None"||t=="Off"||t=="0"||t=="0%")return 0;
      if(string.Equals(t,"P1",StringComparison.OrdinalIgnoreCase))return IsFlat(stat)?.9:1;
      if(string.Equals(t,"P2",StringComparison.OrdinalIgnoreCase))return .5;
      if(string.Equals(t,"P3",StringComparison.OrdinalIgnoreCase))return .2;
      bool pct=t.EndsWith("%");
      if(pct)t=t.Substring(0,t.Length-1).Trim();
      double v;if(!double.TryParse(t.Replace(',','.'),NumberStyles.Any,CultureInfo.InvariantCulture,out v))return 0;
      if(pct||v>1.0001)v=v/100.0;
      if(v<0)v=0;if(v>1.5)v=1.5;
      return v;
    }
    static HashSet<string> SplitNames(string text){var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);if(string.IsNullOrEmpty(text))return set;foreach(var x in text.Split(',')){string t=x.Trim();if(t.Length>0)set.Add(t);}return set;}
    static Preset P(string name,string[] weights,string pref,string acc,string s2,string s4,string s6){var p=new Preset{Name=name??"",ScoreFactor=(name=="Def DD"||name=="Bomber")?.8:1};for(int i=0;i<PresetStatOrder.Length;i++){string lab=(weights!=null&&i<weights.Length)?weights[i]:"";p.W[PresetStatOrder[i]]=ParseStatWeight(lab,PresetStatOrder[i]);}p.Preferred=SplitNames(pref);p.Accepted=SplitNames(acc);p.Main[2]=SplitNames(s2);p.Main[4]=SplitNames(s4);p.Main[6]=SplitNames(s6);p.MainAccepted[2]=new HashSet<string>(StringComparer.OrdinalIgnoreCase);p.MainAccepted[4]=new HashSet<string>(StringComparer.OrdinalIgnoreCase);p.MainAccepted[6]=new HashSet<string>(StringComparer.OrdinalIgnoreCase);return p;}
    public static Preset MakePreset(string name,string[] weights,string pref,string acc,string s2,string s4,string s6){return MakePreset(name,weights,pref,acc,s2,s4,s6,"","","");}
    public static Preset MakePreset(string name,string[] weights,string pref,string acc,string s2,string s4,string s6,string a2,string a4,string a6){var p=P(name,weights,pref,acc,s2,s4,s6);p.MainAccepted[2]=SplitNames(a2);p.MainAccepted[4]=SplitNames(a4);p.MainAccepted[6]=SplitNames(a6);return p;}
    public static Preset ClonePreset(Preset src,string newName){
      if(src==null)return MakePreset(newName,new string[0],"","","Atk%","CtD%","Atk%");
      var w=new string[PresetStatOrder.Length];
      for(int i=0;i<PresetStatOrder.Length;i++){double v;w[i]=src.W.TryGetValue(PresetStatOrder[i],out v)?FormatStatWeight(v):"0%";}
      var p=MakePreset(newName,w,string.Join(",",src.Preferred),string.Join(",",src.Accepted),src.Main.ContainsKey(2)?string.Join(",",src.Main[2]):"",src.Main.ContainsKey(4)?string.Join(",",src.Main[4]):"",src.Main.ContainsKey(6)?string.Join(",",src.Main[6]):"",src.MainAccepted.ContainsKey(2)?string.Join(",",src.MainAccepted[2]):"",src.MainAccepted.ContainsKey(4)?string.Join(",",src.MainAccepted[4]):"",src.MainAccepted.ContainsKey(6)?string.Join(",",src.MainAccepted[6]):"");
      p.ScoreFactor=src.ScoreFactor;
      if(src.Gem!=null)foreach(var kv in src.Gem)if(kv.Value>0)p.Gem[kv.Key]=kv.Value;
      return p;
    }
    public sealed class KeepSetAverage {
      public string Set;
      public int Count;
      public double Average;
    }
    public sealed class ForcedKeepLine {
      public RuneRow Rune;
      public string Reason;
    }
    public sealed class KeepScoreReport {
      public double ScoreAverage;
      public int ScoreCount;
      public double AllAverage;
      public int AllCount;
      public readonly List<KeepSetAverage> BySet = new List<KeepSetAverage>();
      public readonly List<ForcedKeepLine> Forced = new List<ForcedKeepLine>();
    }
    public static bool EarnedKeep(RuneRow r){
      return r!=null&&r.Level>=12&&r.Action=="Keep"&&!IsBlue(r)&&!ForceInstantSell(r)&&r.Potential+0.0000001>=SellThreshold(r);
    }
    public static string AutoKeepMatch(RuneRow r){
      if(r==null)return "";
      Dictionary<string,double> row;
      if(!AutoKeepThresholds.TryGetValue(r.Set,out row))return "";
      foreach(var kv in row){
        if(kv.Value<=0)continue;
        if(string.Equals(kv.Key,"Flat46Spd",StringComparison.OrdinalIgnoreCase)){
          if(FlatSlot46(r)&&AchievableSpeed(r)>=kv.Value)return "Flat46Spd";
          continue;
        }
        if(FlatSlot46(r))continue;
        if(IsFlat(kv.Key))continue;
        if(r.Slot==2&&string.Equals(kv.Key,"Spd",StringComparison.OrdinalIgnoreCase))continue;
        if(AchievableAutoKeep(r,kv.Key)>=kv.Value)return kv.Key;
      }
      return "";
    }
    // Raison d'auto-keep a afficher dans la colonne Action ("" si la rune est gardee/montee par son seul potentiel).
    public static string ActionTag(RuneRow r){
      if(r==null||(r.Action!="Keep"&&r.Action!="Pwr up"))return "";
      if(IsMandatoryProtected(r))return ForcedKeepReason(r);
      if(r.Action=="Keep"&&r.Level>=12&&!EarnedKeep(r))return ForcedKeepReason(r);
      return "";
    }
    public static string ForcedKeepReason(RuneRow r){
      if(r==null)return "";
      if(ProtectedWorldBossRuneIds.Contains(r.Id))return "wb";
      string marker=r.Marker??"";
      if(marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0)return "deck";
      if(marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0)return "reeval";
      if(MatchesAutoReeval(r))return "reeval";   // regle auto-reeval (sans marqueur) : avant, tombait sur "rule"
      string auto=AutoKeepMatch(r);
      if(auto.Length>0)return auto;
      if(marker.IndexOf("rune spd",StringComparison.OrdinalIgnoreCase)>=0)return "spd";
      if(PowerSpeed(r))return "spd";
      return "rule";
    }
    public static KeepScoreReport KeepScores(List<RuneRow> rows){
      var report=new KeepScoreReport();
      if(rows==null)return report;
      var sums=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
      var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
      double sumAll=0,sumScore=0;
      foreach(var r in rows){
        if(r==null||r.Level<12||r.Action!="Keep")continue;
        report.AllCount++;
        sumAll+=r.Potential;
        if(EarnedKeep(r)){
          report.ScoreCount++;
          sumScore+=r.Potential;
          string set=string.IsNullOrEmpty(r.Set)?"?":r.Set;
          double so;int co;
          sums.TryGetValue(set,out so);
          counts.TryGetValue(set,out co);
          sums[set]=so+r.Potential;
          counts[set]=co+1;
        }else report.Forced.Add(new ForcedKeepLine{Rune=r,Reason=ForcedKeepReason(r)});
      }
      report.AllAverage=report.AllCount==0?0:sumAll/report.AllCount;
      report.ScoreAverage=report.ScoreCount==0?0:sumScore/report.ScoreCount;
      foreach(var kv in counts){
        report.BySet.Add(new KeepSetAverage{Set=kv.Key,Count=kv.Value,Average=sums[kv.Key]/kv.Value});
      }
      report.BySet.Sort((a,b)=>{int c=b.Average.CompareTo(a.Average);return c!=0?c:SetOrder(a.Set).CompareTo(SetOrder(b.Set));});
      report.Forced.Sort((a,b)=>a.Rune.Potential.CompareTo(b.Rune.Potential));
      return report;
    }
    public static void ReplacePresets(IList<Preset> next){
      if(next==null||next.Count==0)return;
      Presets.Clear();
      for(int i=0;i<next.Count;i++)if(next[i]!=null)Presets.Add(next[i]);
    }
    static List<Preset>CreatePresets(){
      var list=new List<Preset>{
        MakePreset("Fast DD MAX DPS",new[]{"0%","100%","0%","100%","0%","0%","100%","100%","0%","90%","0%"},"Swift,Blade,Rage,Violent,Will,Fight,Intangible","Fatal,Despair,Vampire,Nemesis,Shield,Revenge","Atk%,Spd","CtD%","Atk%","","",""),
        MakePreset("Fast DD HP",new[]{"50%","100%","0%","100%","0%","50%","100%","100%","0%","90%","0%"},"Swift,Blade,Rage,Violent,Will,Fight,Intangible","Focus,Fatal,Despair,Vampire,Nemesis,Shield,Revenge","Atk%,Spd","CtD%","Atk%","HP%","HP%","HP%"),
        MakePreset("Slow DD MAX DPS",new[]{"0%","100%","0%","0%","0%","0%","100%","100%","0%","90%","0%"},"Blade,Rage,Violent,Will,Fight,Intangible","Fatal,Despair,Nemesis","Atk%","CtD%","Atk%","","",""),
        MakePreset("Slow DD HP",new[]{"50%","100%","0%","0%","0%","50%","100%","100%","0%","90%","0%"},"Blade,Rage,Violent,Will,Shield,Fight,Intangible","Focus,Fatal,Despair,Vampire,Nemesis,Revenge","Atk%","CtD%","Atk%","HP%","HP%","HP%"),
        MakePreset("Def DD",new[]{"50%","0%","100%","50%","0%","50%","100%","100%","50%","0%","90%"},"Guard,Blade,Rage,Will,Determination,Intangible","Despair,Violent,Fight","Def%","Def%,CtD%","Def%","","",""),
        MakePreset("Bomber",new[]{"50%","100%","0%","100%","0%","100%","0%","0%","20%","90%","0%"},"Fatal,Will,Intangible","Focus,Violent,Fight","Atk%,Spd","Atk%","Atk%","HP%","HP%","HP%,Acc%"),
        MakePreset("Support",new[]{"100%","0%","50%","100%","0%","100%","0%","0%","50%","0%","0%"},"Swift,Despair,Violent,Will,Seal,Intangible","Energy,Guard,Nemesis,Revenge,Determination,Enhance,Accuracy,Tolerance","HP%,Spd","HP%,CtR%","HP%,Acc%","Def%","Def%","Def%"),
        MakePreset("Support ATK",new[]{"100%","100%","50%","100%","0%","100%","0%","0%","50%","0%","0%"},"Swift,Despair,Violent,Will,Seal,Intangible","Energy,Guard,Nemesis,Shield,Revenge,Determination,Enhance,Tolerance","HP%,Atk%,Spd","HP%,Atk%","HP%,Atk%,Acc%","Def%","Def%","Def%"),
        MakePreset("Suppor DEF",new[]{"50%","0%","100%","100%","0%","100%","0%","0%","0%","0%","50%"},"Swift,Despair,Violent,Will,Seal,Intangible","Energy,Guard,Nemesis,Revenge,Determination,Enhance,Accuracy,Tolerance","Def%,Spd","Def%","Def%,Acc%","HP%","HP%","HP%"),
        MakePreset("PvP def ACC",new[]{"100%","0%","50%","100%","0%","100%","0%","0%","50%","0%","0%"},"Swift,Despair,Violent,Nemesis,Will,Seal,Intangible","Energy,Guard,Endure,Shield,Revenge,Destroy,Fight,Determination,Tolerance","HP%,Spd","HP%","HP%,Acc%","Def%","Def%","Def%"),
        MakePreset("PvP def RES",new[]{"100%","0%","50%","100%","100%","0%","0%","0%","50%","0%","0%"},"Swift,Despair,Violent,Nemesis,Will,Seal,Intangible","Energy,Guard,Endure,Shield,Revenge,Destroy,Fight,Determination,Tolerance","HP%,Spd","HP%","HP%","Def%","Def%","Def%,Res%"),
        MakePreset("Bruiser",new[]{"100%","50%","0%","100%","0%","0%","100%","50%","50%","0%","0%"},"Swift,Despair,Vampire,Violent,Will,Revenge,Destroy,Intangible","Nemesis,Seal","HP%,Spd","HP%,CtR%","HP%","Atk%","CtD%","Atk%"),
        MakePreset("Bruiser ACC",new[]{"100%","50%","0%","100%","0%","100%","100%","50%","50%","0%","0%"},"Swift,Despair,Vampire,Violent,Will,Revenge,Destroy,Intangible","Nemesis,Seal","HP%,Spd","HP%,CtR%","HP%","Atk%","CtD%","Atk%")
      };
      for(int i=0;i<list.Count;i++){
        string n=list[i].Name;
        list[i].ScoreFactor=(n=="Def DD"||n=="Bomber")?.9:1;
      }
      return list;
    }
  }
}
