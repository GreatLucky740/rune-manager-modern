using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RuneManagerModern {
  // Cache des projections de Calculate().
  // BestProjection/Score/ExpectedRefinementScore ne dependent QUE de la rune elle-meme et des
  // reglages de score (presets, facteurs set/main, regles). Ils ne dependent ni du stock ni des
  // autres runes. Quand une seule rune change en live, on ne recalcule donc que celle-la au lieu
  // des ~2000 runes x tous les presets. La cle d'une rune contient tous les champs que copie
  // CopyRune ; la cle des reglages est recalculee a chaque Calculate (quelques microsecondes) et
  // vide le cache des qu'un preset, un coefficient ou une regle change.
  public static partial class RuneEngine {
    sealed class ProjCacheEntry {
      public string Key;
      public RuneRow[] Proj;   // null = la projection est la rune elle-meme (deja +12, preset refuse...)
      public double[] Raw;
      public double[] Refine;  // NaN = pas encore calcule
    }
    static readonly ConcurrentDictionary<long,ProjCacheEntry> projCache=new ConcurrentDictionary<long,ProjCacheEntry>();
    static string projCacheSettings="";

    static string ProjectionRuneKey(RuneRow r){
      var sb=new StringBuilder(160);var ci=CultureInfo.InvariantCulture;
      sb.Append(r.Set).Append('|').Append(r.Slot).Append('|').Append(r.Main).Append('|').Append(r.MainValue.ToString("R",ci)).Append('|')
        .Append(r.Innate).Append('|').Append(r.InnateValue.ToString("R",ci)).Append('|').Append(r.Grade).Append('|').Append(r.Stars).Append('|')
        .Append(r.Level).Append('|').Append(r.Ancient?'A':'n').Append(r.LockGem?'L':'n').Append(r.Equipped?'E':'n').Append('|')
        .Append(r.EquippedUnitId).Append('|').Append(r.EquippedMasterId).Append('|').Append(r.Marker).Append('|').Append(r.Obtained.Ticks);
      foreach(var s in r.Subs)sb.Append('#').Append(s.Stat).Append(':').Append(s.Value.ToString("R",ci)).Append(':').Append(s.Grind.ToString("R",ci)).Append(s.Gemmed?'G':'n');
      return sb.ToString();
    }

    static void AppendSorted(StringBuilder sb,IEnumerable<string> items){foreach(var x in items.OrderBy(x=>x,StringComparer.Ordinal))sb.Append(x).Append(',');sb.Append(';');}
    static string ProjectionSettingsKey(){
      var sb=new StringBuilder(4096);var ci=CultureInfo.InvariantCulture;
      sb.Append(FacteurSetAcceptable.ToString("R",ci)).Append('|').Append(FacteurMainAcceptable.ToString("R",ci)).Append('|');
      foreach(var p in Presets){
        sb.Append('[').Append(p.Name).Append('|').Append(p.ScoreFactor.ToString("R",ci)).Append('|');
        AppendSorted(sb,p.W.Select(kv=>kv.Key+"="+kv.Value.ToString("R",ci)));
        AppendSorted(sb,p.Gem.Select(kv=>kv.Key+"="+kv.Value.ToString(ci)));
        AppendSorted(sb,p.Preferred);AppendSorted(sb,p.Accepted);
        foreach(var kv in p.Main.OrderBy(k=>k.Key)){sb.Append(kv.Key).Append(':');AppendSorted(sb,kv.Value);}
        sb.Append('/');
        foreach(var kv in p.MainAccepted.OrderBy(k=>k.Key)){sb.Append(kv.Key).Append(':');AppendSorted(sb,kv.Value);}
        sb.Append(']');
      }
      foreach(var r in ScoreRules){
        sb.Append('{').Append(r.Name).Append('|').Append(r.Stat).Append('|').Append(r.Threshold.ToString("R",ci)).Append('|').Append(r.Bonus.ToString("R",ci)).Append('|').Append(r.Projected).Append('|');
        foreach(var x in r.Sets)sb.Append(x).Append(',');sb.Append('|');foreach(var x in r.Slots)sb.Append(x).Append(',');sb.Append('}');
      }
      return sb.ToString();
    }

    // Prepare le cache pour ce Calculate. Renvoie false si le cache ne doit pas etre utilise
    // (ids en double dans la liste : deux lignes partageraient la meme projection mutable).
    static bool PrepareProjectionCache(List<RuneRow> rows){
      string settings=ProjectionSettingsKey();
      if(!string.Equals(settings,projCacheSettings,StringComparison.Ordinal)){projCache.Clear();projCacheSettings=settings;}
      var ids=new HashSet<long>();
      foreach(var r in rows)if(r==null||!ids.Add(r.Id))return false;
      if(projCache.Count>rows.Count*2+256){foreach(long id in projCache.Keys.ToList())if(!ids.Contains(id)){ProjCacheEntry gone;projCache.TryRemove(id,out gone);}}
      return true;
    }
    static ProjCacheEntry ProjectionEntry(RuneRow row,int n,bool useCache){
      string key=useCache?ProjectionRuneKey(row):null;ProjCacheEntry e;
      if(useCache&&projCache.TryGetValue(row.Id,out e)&&e.Raw.Length==n&&string.Equals(e.Key,key,StringComparison.Ordinal))return e;
      e=new ProjCacheEntry{Key=key,Proj=new RuneRow[n],Raw=new double[n],Refine=new double[n]};
      for(int p=0;p<n;p++){var pr=BestProjection(row,Presets[p]);e.Raw[p]=Score(pr,Presets[p]);e.Proj[p]=ReferenceEquals(pr,row)?null:pr;e.Refine[p]=double.NaN;}
      if(useCache)projCache[row.Id]=e;
      return e;
    }
    static double CachedRefinementScore(ProjCacheEntry e,RuneRow r,int p){
      double v=e.Refine[p];
      if(double.IsNaN(v)){v=ExpectedRefinementScore(r,Presets[p]);e.Refine[p]=v;}
      return v;
    }
  }
}

namespace RuneManagerModern {
  // Cache du JSON SWEX parse (5-6 Mo, ~220 ms par parse). Au chargement, l'import des runes,
  // l'analyse skill-up et SkillUpStockIncluded relisaient chacun tout le fichier. Ces trois
  // lecteurs ne modifient pas l'arbre : ils partagent donc le meme parse tant que le fichier
  // (taille + date) n'a pas change. World Boss modifie son arbre et garde son propre parse.
  // ReleaseJsonCache() libere la memoire a la fin du chargement.
  public static partial class RuneEngine {
    static readonly object jsonGate=new object();
    static string jsonCacheStamp;static Dictionary<string,object> jsonCacheRoot;
    static readonly Dictionary<string,bool> stockIncludedCache=new Dictionary<string,bool>(StringComparer.Ordinal);
    static string JsonStamp(string path){var fi=new System.IO.FileInfo(path);return fi.FullName+"|"+fi.Length.ToString(CultureInfo.InvariantCulture)+"|"+fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);}
    static Dictionary<string,object> ParseJsonRootCached(string path){
      string stamp=JsonStamp(path);
      lock(jsonGate){if(jsonCacheRoot!=null&&string.Equals(stamp,jsonCacheStamp,StringComparison.Ordinal))return jsonCacheRoot;}
      var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};
      var root=D(js.DeserializeObject(ReadSharedText(path)));
      // fichier en cours d'ecriture pendant la lecture : on ne garde pas ce parse
      if(root!=null&&string.Equals(JsonStamp(path),stamp,StringComparison.Ordinal))lock(jsonGate){jsonCacheStamp=stamp;jsonCacheRoot=root;}
      return root;
    }
    public static void ReleaseJsonCache(){lock(jsonGate){jsonCacheRoot=null;jsonCacheStamp=null;}}
  }
}

namespace RuneManagerModern {
  // Index du stock gemmes/meules. CountUsableCraft parcourait toute la liste Stocks (avec LINQ)
  // a chaque appel, et il est appele des milliers de fois (par rune et par sous-stat) dans
  // Calculate et le badge "Tri Amelioration". Pendant un StockSnapshot(), le stock ne change
  // pas : on construit une fois un dictionnaire avec exactement la meme regle de comptage.
  public static partial class RuneEngine {
    static volatile Dictionary<string,int> stockIndex;static int stockIndexDepth;
    static string StockKey(bool ancient,string type,string set,string stat,int grade){return (ancient?"A|":"n|")+type+"|"+set+"|"+stat+"|"+grade.ToString(CultureInfo.InvariantCulture);}
    sealed class StockScope:IDisposable{bool done;public void Dispose(){if(done)return;done=true;if(--stockIndexDepth<=0){stockIndexDepth=0;stockIndex=null;}}}
    public static IDisposable StockSnapshot(){
      if(stockIndexDepth++==0){
        var groups=new Dictionary<string,List<CraftStock>>(StringComparer.Ordinal);
        foreach(var x in Stocks){string k=StockKey(x.Ancient,x.Type,x.Set,x.Stat,x.Grade);List<CraftStock> l;if(!groups.TryGetValue(k,out l))groups[k]=l=new List<CraftStock>();l.Add(x);}
        var idx=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var kv in groups){IEnumerable<CraftStock> rows=kv.Value;if(kv.Value.Any(x=>x.Id>0))rows=kv.Value.Where(x=>x.Id>0);int n=0;foreach(var x in rows)if(x.Amount>0)n+=x.Amount;idx[kv.Key]=n;}
        stockIndex=idx;
      }
      return new StockScope();
    }
  }
}
