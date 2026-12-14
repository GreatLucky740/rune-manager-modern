using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Mesures de performance (ms). Desactive par defaut : cout quasi nul.
  // Activation : fichier "perf-on.txt" a cote de l'exe, variable RM_PERF=1, ou argument --perf.
  // Resultats ecrits dans "perf.log" a cote de l'exe :
  //   [T+ xxx ms]  = temps depuis le lancement du processus
  //   xxx ms  nom  = duree d'une etape
  //   CLIC ...     = temps entre un clic et le moment ou l'appli redevient disponible
  static class Perf {
    public static bool On;
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static readonly object gate=new object();
    static StreamWriter log;
    static DateTime procStart=DateTime.Now;
    static readonly Dictionary<string,List<double>> stats=new Dictionary<string,List<double>>();
    public static void Init(string[] args){
      try{
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        On=Environment.GetEnvironmentVariable("RM_PERF")=="1"||File.Exists(Path.Combine(dir,"perf-on.txt"))||args.Any(a=>a=="--perf"||a=="--perf-bench");
        if(!On)return;
        try{procStart=Process.GetCurrentProcess().StartTime;}catch{}
        log=new StreamWriter(Path.Combine(dir,"perf.log"),true,new UTF8Encoding(false)){AutoFlush=true};
        Write("");Write("==== "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" ====");
        Mark("Main()");
      }catch{On=false;}
    }
    public static double SinceStart{get{return (DateTime.Now-procStart).TotalMilliseconds;}}
    public static double Now{get{return clock.ElapsedTicks*1000.0/Stopwatch.Frequency;}}
    public static void Write(string s){if(!On||log==null)return;lock(gate){try{log.WriteLine(s);}catch{}}}
    public static void Mark(string name){if(On)Write(string.Format("[T+{0,7:0} ms] {1}",SinceStart,name));}
    public static void Record(string name,double ms){
      if(!On)return;
      lock(gate){List<double> l;if(!stats.TryGetValue(name,out l))stats[name]=l=new List<double>();l.Add(ms);}
    }
    public struct Scope:IDisposable{
      readonly string name;readonly double start;
      public Scope(string n){name=On?n:null;start=On?Now:0;}
      public void Dispose(){if(name==null)return;double ms=Now-start;Write(string.Format("  {0,8:0.0} ms  {1}",ms,name));Record(name,ms);}
    }
    public static Scope T(string name){return new Scope(name);}
    public static void Summary(){
      if(!On)return;
      lock(gate){
        Write("---- resume (nb / moyenne / max ms) ----");
        foreach(var kv in stats.OrderByDescending(k=>k.Value.Sum()))Write(string.Format("  {0,4} x  moy {1,8:0.0}  max {2,8:0.0}  {3}",kv.Value.Count,kv.Value.Average(),kv.Value.Max(),kv.Key));
      }
    }

    // ---- Latence des clics : du relachement de la souris jusqu'au premier "idle" ----
    static string pendingClick;static double pendingClickAt;static bool idleHooked;
    sealed class ClickFilter:IMessageFilter{
      public bool PreFilterMessage(ref Message m){
        if(m.Msg==0x0202){ // WM_LBUTTONUP
          try{
            Control c=Control.FromChildHandle(m.HWnd);
            string label=c==null?"?":(!string.IsNullOrWhiteSpace(c.Text)&&c.Text.Length<40?c.Text:(c.Name.Length>0?c.Name:c.GetType().Name));
            Form f=c==null?null:c.FindForm();
            pendingClick=(f!=null&&f.Text.Length>0&&f.Text.Length<40?f.Text+" > ":"")+label.Replace("\r"," ").Replace("\n"," ");
            pendingClickAt=Now;
          }catch{}
        }
        return false;
      }
    }
    public static void HookClicks(){
      if(!On||idleHooked)return;idleHooked=true;
      Application.AddMessageFilter(new ClickFilter());
      Application.Idle+=(s,e)=>{if(pendingClick==null)return;double ms=Now-pendingClickAt;string n=pendingClick;pendingClick=null;Write(string.Format("  {0,8:0.0} ms  CLIC {1}",ms,n));Record("CLIC "+n,ms);};
    }

    // ---- Latence temps reel : ecriture dans full_log.txt -> fin du traitement ----
    public static double LiveAppendedAt=-1;public static string LiveLabel="";
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h,int flags);
    public static int GuiCount(int flags){try{return GetGuiResources(Process.GetCurrentProcess().Handle,flags);}catch{return -1;}}
    public static void LiveDone(bool refreshed){
      if(!On||LiveAppendedAt<0)return;
      double ms=Now-LiveAppendedAt;LiveAppendedAt=-1;
      Write(string.Format("  {0,8:0.0} ms  LIVE bout-en-bout {1}{2}  USER={3} GDI={4}",ms,LiveLabel,refreshed?"":" (aucun changement)",GuiCount(1),GuiCount(0)));
      Record("LIVE bout-en-bout",ms);
    }
  }
}

namespace RuneManagerModern {
  // Banc de test automatique (--perf-bench) : rejoue des evenements live puis clique
  // chaque bouton, mesure, ferme les fenetres et quitte. Ne sert qu'au developpement.
  sealed partial class MainForm {
    internal bool perfBench;
    bool perfReadyLogged;
    void PerfAfterShown(){
      if(!Perf.On)return;
      Perf.Mark("fin Shown");
      EventHandler once=null;once=(s,e)=>{Application.Idle-=once;if(perfReadyLogged)return;perfReadyLogged=true;Perf.Mark("APPLI PRETE (premier idle apres Shown)");if(perfBench)PerfBenchStart();};
      Application.Idle+=once;
    }
    readonly Queue<Action> benchSteps=new Queue<Action>();
    Timer benchTimer;string benchPending;double benchT0;bool benchWaitLive;int baseForms;readonly bool benchKeepSkill=Environment.GetEnvironmentVariable("RM_BENCH_SKILL")=="1";
    void PerfBenchStart(){
      new System.Threading.Thread(()=>{System.Threading.Thread.Sleep(240000);Perf.Write("!! bench timeout");Perf.Summary();Environment.Exit(2);}){IsBackground=true}.Start();
      string dir=AppDomain.CurrentDomain.BaseDirectory;
      string fixDir=Environment.GetEnvironmentVariable("RM_BENCH_FIX")??Path.Combine(dir,"bench_fix");
      string logPath=Path.Combine(dir,"bench_full_log.txt");
      // attendre la fin du calcul World Boss initial (thread de fond) pour mesurer proprement
      benchSteps.Enqueue(()=>{Perf.Mark("bench: debut");DumpState("apres-chargement");});
      benchSteps.Enqueue(()=>{
        File.WriteAllText(logPath,"");ConnectLiveLog(logPath);
        var w=new FileSystemWatcher(dir,"bench_full_log.txt"){NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size};
        w.Changed+=(s,e)=>{try{BeginInvoke(new Action(KickLiveLog));}catch{}};w.EnableRaisingEvents=true;
      });
      if(benchKeepSkill)benchSteps.Enqueue(()=>{InvokeOnClick(skillButton,EventArgs.Empty);baseForms=Application.OpenForms.Count;Perf.Write("bench: skill-up ouvert USER="+Perf.GuiCount(1));});
      if(Directory.Exists(fixDir))foreach(string fx in Directory.GetFiles(fixDir,"*.txt").OrderBy(x=>x)){
        string file=fx;
        benchSteps.Enqueue(()=>{Perf.LiveLabel=Path.GetFileNameWithoutExtension(file);benchWaitLive=true;benchT0=Perf.Now;Perf.LiveAppendedAt=Perf.Now;File.AppendAllText(logPath,File.ReadAllText(file));});
      }
      benchSteps.Enqueue(()=>{DumpState("apres-live");if(benchKeepSkill){Perf.Write("bench: fin live USER="+Perf.GuiCount(1)+" GDI="+Perf.GuiCount(0));Perf.Summary();Environment.Exit(0);}});
      Action<string,Action> act=(n,a)=>benchSteps.Enqueue(()=>{BeginInvoke(new Action(()=>{benchPending=n;benchT0=Perf.Now;a();}));});
      Func<Button,Action> click=b=>()=>{if(b!=null)InvokeOnClick(b,EventArgs.Empty);};
      act("Tri Potentiel",click(potButton));
      act("Tri Obtenu",click(obtButton));
      act("Tri Amelioration",click(improveButton));
      act("Tri Reeval",click(reevalButton));
      act("Tri Raffinage",click(refinementButton));
      act("Mode liste",click(cardModeButton));
      act("Tri Potentiel (liste)",click(potButton));
      act("Mode cartes",click(cardModeButton));
      act("Recherche 'violent'",()=>{search.Text="violent";searchDebounce.Stop();RefreshGrid();});
      act("Recherche effacee",()=>{search.Text="";searchDebounce.Stop();RefreshGrid();});
      act("Filtre set",()=>{if(set.Items.Count>2)set.SelectedIndex=2;});
      act("Filtre set (tous)",()=>{if(set.Items.Count>0)set.SelectedIndex=0;});
      foreach(var kv in new[]{Tuple.Create("Presets",presetButton),Tuple.Create("Coefficients",coefficientButton),Tuple.Create("Auto keep",autoKeepButton),Tuple.Create("Auto reeval",autoReevalButton),Tuple.Create("Quota",quotaButton),Tuple.Create("Classement SPD",spdRankButton),Tuple.Create("Moyenne",moyButton),Tuple.Create("Skill-up",skillButton),Tuple.Create("RTA",rtaButton),Tuple.Create("PvP",pvpButton),Tuple.Create("Cairos",cairosButton),Tuple.Create("Codes",codesButton),Tuple.Create("Seuil",retentionButton),Tuple.Create("World Boss",worldBossButton)})act(kv.Item1,click(kv.Item2));
      benchSteps.Enqueue(()=>{string cat=Path.Combine(dir,"assets","monsters","catalog.json");benchTimer.Stop();ShotForm("PvP",new PvpTeamsForm(currentFile,cat,Icon));ShotForm("Cairos",new CairosTeamsForm(currentFile,cat,Icon));benchTimer.Start();});
      benchSteps.Enqueue(()=>{Perf.Mark("bench: fin");Perf.Summary();Environment.Exit(0);});
      baseForms=Application.OpenForms.Count;
      Application.Idle+=BenchIdle;
      benchTimer=new Timer{Interval=250};benchTimer.Tick+=(s,e)=>BenchTick();benchTimer.Start();
    }
    double benchLiveWaitStart;
    string benchShot;int benchShotTicks;
    void ShotForm(string name,Form f){
      try{
        f.StartPosition=FormStartPosition.Manual;f.Location=new System.Drawing.Point(0,0);f.Size=new System.Drawing.Size(1280,820);
        f.Show();for(int i=0;i<20;i++){Application.DoEvents();System.Threading.Thread.Sleep(20);}f.Refresh();
        using(var bmp=new System.Drawing.Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shot-"+name+".png"));}
        f.Close();f.Dispose();
      }catch(Exception ex){Perf.Write("shot fail "+name+": "+ex.Message);}
    }
    void BenchTick(){
      if(benchShot!=null){
        if(++benchShotTicks<3)return;
        foreach(Form f in Application.OpenForms.Cast<Form>().ToList())if(f!=this&&f.Visible)try{using(var bmp=new System.Drawing.Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shot-"+benchShot+".png"));}}catch(Exception ex){Perf.Write("shot fail "+ex.Message);}
        benchShot=null;
      }
      if(!benchKeepSkill)CloseBenchForms();
      if(benchPending!=null)return;
      if(benchWaitLive){if(Perf.LiveAppendedAt>=0&&Perf.Now-benchT0<6000)return;if(benchKeepSkill&&Perf.Now-benchT0<900)return;if(Perf.LiveAppendedAt>=0){Perf.Write("  !! live sans traitement: "+Perf.LiveLabel);Perf.LiveAppendedAt=-1;}benchWaitLive=false;}
      if(Application.OpenForms.Count>baseForms)return;
      if(benchSteps.Count>0)benchSteps.Dequeue()();
    }
    void BenchIdle(object s,EventArgs e){
      if(benchPending==null)return;
      double ms=Perf.Now-benchT0;string n=benchPending;benchPending=null;
      Perf.Write(string.Format("  {0,8:0.0} ms  ACTION {1}",ms,n));Perf.Record("ACTION "+n,ms);
      CloseBenchForms();
    }
    void DumpState(string tag){
      try{
        var props=typeof(RuneRow).GetProperties().Where(p=>p.CanRead&&p.GetIndexParameters().Length==0&&(p.PropertyType.IsPrimitive||p.PropertyType==typeof(string)||p.PropertyType==typeof(double[])||p.PropertyType==typeof(DateTime))).OrderBy(p=>p.Name).ToList();
        var fields=typeof(RuneRow).GetFields().Where(f=>f.FieldType.IsPrimitive||f.FieldType==typeof(string)||f.FieldType==typeof(double[])||f.FieldType==typeof(DateTime)).OrderBy(f=>f.Name).ToList();
        Func<object,string> fmt=v=>{if(v==null)return "";var arr=v as double[];if(arr!=null)return string.Join(",",arr.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));if(v is double)return ((double)v).ToString("R",System.Globalization.CultureInfo.InvariantCulture);return Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture);};
        var sb=new StringBuilder();
        sb.AppendLine(string.Join("	",props.Select(p=>p.Name).Concat(fields.Select(f=>f.Name))));
        foreach(var r in all.OrderBy(x=>x.Id))sb.AppendLine(string.Join("	",props.Select(p=>{try{return fmt(p.GetValue(r,null));}catch{return "!";}}).Concat(fields.Select(f=>fmt(f.GetValue(r))))));
        sb.AppendLine("SEUIL="+RuneEngine.SeuilApres12.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+" STOCK="+RuneEngine.StockFingerprint());
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"state-"+tag+".tsv"),sb.ToString());
      }catch(Exception ex){Perf.Write("dump fail "+ex.Message);}
    }
    void CloseBenchForms(){
      foreach(Form f in Application.OpenForms.Cast<Form>().ToList())if(f!=this&&f.Visible&&!f.IsDisposed)try{BeginInvoke(new Action(f.Close));}catch{}
    }
  }
}
