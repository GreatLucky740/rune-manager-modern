using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Net;
using System.Net.Cache;
using System.Collections;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RuneManagerModern {
  delegate bool EnumWinProc(IntPtr hWnd, IntPtr lParam);
  [StructLayout(LayoutKind.Sequential)] struct NativeRect{public int Left,Top,Right,Bottom;}
  sealed class QuietForm:Form{
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{CreateParams cp=base.CreateParams;cp.ExStyle|=0x08000000|0x00000080;return cp;}}
  }
  sealed class BufferedGrid:DataGridView {
    public BufferedGrid(){DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);UpdateStyles();}
  }
  sealed class BufferedFlow:FlowLayoutPanel {
    public BufferedFlow(){DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);UpdateStyles();}
  }
  sealed class CountBadge:Control {
    public Color BadgeColor=Color.FromArgb(5,86,82);
    public static Image NewIcon;
    public bool UseNewTag;
    public CountBadge(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;ForeColor=Color.White;Font=new Font("Segoe UI",9.75f,FontStyle.Bold);Cursor=Cursors.Hand;Size=new Size(30,30);}
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);
      e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
      if(UseNewTag){
        // Pastille arrondie avec le nombre (ex. "12", "99+") a la place de l'image "NEW".
        int pillN;string pillT=(Text??"").Replace(" ","").Replace(" ","").Replace(",","");
        if(int.TryParse(pillT,NumberStyles.Integer,CultureInfo.InvariantCulture,out pillN)&&pillN>0){
          string label=pillN>99?"99+":pillN.ToString(CultureInfo.InvariantCulture);
          using(var pf=new Font("Segoe UI",8.5f,FontStyle.Bold)){
            Size ts=TextRenderer.MeasureText(label,pf,new Size(200,40),TextFormatFlags.NoPadding);
            int ph=Math.Min(Height-2,20),pw=Math.Min(Width-2,Math.Max(ph,ts.Width+12));
            var pr=new Rectangle(Width-pw-1,(Height-ph)/2,pw,ph);
            using(var path=Rounded(pr,ph/2))using(var fill=new SolidBrush(Color.FromArgb(218,70,62)))e.Graphics.FillPath(fill,path);
            TextRenderer.DrawText(e.Graphics,label,pf,pr,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
          }
          return;
        }
        if(NewIcon==null)return;
        e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
        float iw=NewIcon.Width,ih=NewIcon.Height;
        if(iw<1||ih<1)return;
        float s=Math.Min(ClientSize.Width/iw,ClientSize.Height/ih);
        int dw=Math.Max(1,(int)Math.Round(iw*s)),dh=Math.Max(1,(int)Math.Round(ih*s));
        e.Graphics.DrawImage(NewIcon,new Rectangle((ClientSize.Width-dw)/2,(ClientSize.Height-dh)/2,dw,dh));
        return;
      }
      var rect=new Rectangle(3,3,Width-7,Height-7);
      using(var path=Rounded(rect,6)){
        using(var fill=new SolidBrush(Color.FromArgb(22,34,50)))e.Graphics.FillPath(fill,path);
        using(var pen=new Pen(BadgeColor,1.5f))e.Graphics.DrawPath(pen,path);
      }
      var textFont=(Text!=null&&Text.Length>=3)?new Font(Font.FontFamily,Font.Size*0.8f,Font.Style):Font;
      TextRenderer.DrawText(e.Graphics,Text,textFont,rect,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
      if(textFont!=Font)textFont.Dispose();
    }
    static GraphicsPath Rounded(Rectangle r,int radius){var p=new GraphicsPath();int d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
    protected override void OnTextChanged(EventArgs e){
      base.OnTextChanged(e);
      if(UseNewTag){
        int n;string t=(Text??"").Replace(" ","").Replace("\u00A0","").Replace(",","");
        Visible=int.TryParse(t,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)&&n>0;
      }
      Invalidate();
    }
  }
  sealed class IconBadge:Control {
    // Remplace Label+BackgroundImage : celui-ci laissait voir le carre noir de l'image
    // source (fond non transparent / Zoom qui deforme) autour de la pierre. Ici on
    // decoupe l'icone dans un cercle propre (anti-alias) et on dessine nous-memes le
    // fond degrade + le compteur, donc plus aucun carre noir visible.
    public Image IconImage;
    public Color BadgeColor=Color.FromArgb(17,130,121);
    public bool WideLayout=false;
    // Pour un badge WideLayout place a GAUCHE du texte du bouton (ex: pierre normale
    // dans TRI REEVAL) : colle le bloc icone+"xN" vers la droite du badge (donc pres
    // du texte), au lieu de vers la gauche (qui le colle au bord du bouton).
    public bool ContentAlignRight=false;
    public IconBadge(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;ForeColor=Color.White;Font=new Font("Segoe UI Semibold",7f,FontStyle.Bold);Cursor=Cursors.Hand;}
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      // Plus de rond/pilule colore derriere (abandonne apres test) : juste l'icone +
      // le texte, directement sur le fond du bouton.
      // Non-wide : zone de texte fixe en pixels (pas une fraction de Height) pour
      // garantir que "xN" ne soit jamais rogne, quelle que soit la taille du badge.
      // L'icone prend tout le reste au-dessus, agrandie au maximum.
      const int textZone=14,textGap=1,topMargin=1;
      int d=WideLayout?Height-4:Math.Max(10,Height-textZone-textGap-topMargin);
      Rectangle iconRect;
      if(WideLayout){
        // Icone+texte formen un seul bloc, colle du cote du texte du bouton (avant :
        // icone toujours collee a gauche du badge => pour le badge de gauche (avant
        // "TRI REEVAL"), le bloc se retrouvait colle au bord du bouton au lieu d'etre
        // pres du texte). On mesure le texte reel pour placer le bloc correctement.
        var textSize=TextRenderer.MeasureText(Text,Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        int unit=d+2+textSize.Width;
        int startX=ContentAlignRight?Math.Max(0,Width-2-unit):2;
        iconRect=new Rectangle(startX,2,d,d);
      }else{
        iconRect=new Rectangle((Width-d)/2,topMargin,d,d);
      }
      if(IconImage!=null){
        // Avant : clip elliptique dur en plus de l'alpha de l'image -> le clip GDI+ est
        // aliase (pas anti-alias), ca laissait un liseré sombre a la frontiere du cercle
        // meme avec un PNG deja detoure proprement. On s'appuie desormais uniquement sur
        // le canal alpha (deja nettoye au chargement), plus de decoupe dure en trop.
        g.DrawImage(IconImage,iconRect);
      }
      if(WideLayout){
        var textRect=new Rectangle(iconRect.Right+2,0,Width-iconRect.Right-2,Height);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(textRect.X,textRect.Y+1,textRect.Width,textRect.Height),Color.FromArgb(150,0,0,0),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g,Text,Font,textRect,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
      }else{
        // Plus de rectangle de fond (lisait comme une tache noire sur l'icone, meme
        // fonce en teal) : ombre portee seule sous le texte, comme les CountBadge.
        var chip=new Rectangle(0,iconRect.Bottom+textGap,Width,Height-iconRect.Bottom-textGap);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(chip.X,chip.Y+1,chip.Width,chip.Height),Color.FromArgb(200,0,0,0),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g,Text,Font,chip,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
      }
    }
    static GraphicsPath Rounded(Rectangle r,int radius){var p=new GraphicsPath();int d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
    protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
  }
  sealed class StockViewRow {
    public Image IconeSet {get;set;} public string Set {get;set;} public string Type {get;set;} public string Stat {get;set;} public string Qualite {get;set;} public string Rune {get;set;} public int Quantite {get;set;} public CraftStock Source {get;set;} public string Vider {get{return Loc.T("stock_clear",Quantite);}}
  }
  sealed class WorldBossChangeRow {public string Monster{get;set;} public string Changement{get;set;} public string Actuel{get;set;} public string Nouveau{get;set;} public double Gain{get;set;} public WorldBossChangeRow(){Monster=Changement=Actuel=Nouveau="";}}
  sealed class WorldBossSavedPlan {public List<WorldBossRow> Rows=new List<WorldBossRow>();public List<WorldBossSkillRecommendation> SkillRecommendations=new List<WorldBossSkillRecommendation>();public List<string> InventoryKeys=new List<string>();public double CurrentTotal,OptimizedTotal;public int WaterCount;public bool UsesGameOrder;public string Formula="";public WorldBossResult ToResult(){return new WorldBossResult{Rows=Rows??new List<WorldBossRow>(),SkillRecommendations=SkillRecommendations??new List<WorldBossSkillRecommendation>(),InventoryKeys=InventoryKeys??new List<string>(),CurrentTotal=CurrentTotal,OptimizedTotal=OptimizedTotal,WaterCount=WaterCount,UsesGameOrder=UsesGameOrder,Formula=Formula};}public static WorldBossSavedPlan From(WorldBossResult x){return new WorldBossSavedPlan{Rows=x.Rows,SkillRecommendations=x.SkillRecommendations,InventoryKeys=x.InventoryKeys,CurrentTotal=x.CurrentTotal,OptimizedTotal=x.OptimizedTotal,WaterCount=x.WaterCount,UsesGameOrder=x.UsesGameOrder,Formula=x.Formula};}}
  static class Program {
    static bool reportingCrash;
    static void ReportCrash(Exception ex){try{string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RuneManagerModern");Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"crash.log"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\r\n"+(ex==null?Loc.L("Erreur inconnue","Unknown error"):ex.ToString())+"\r\n\r\n");}catch{}if(reportingCrash)return;reportingCrash=true;try{MessageBox.Show(Loc.T("crash",ex==null?Loc.L("Erreur inconnue","Unknown error"):ex.Message),"Rune Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);}catch{}finally{reportingCrash=false;}}
    [STAThread] static void Main(string[] args){
      Perf.Init(args);
      // JIT multicoeur : .NET memorise les methodes compilees au demarrage et les precompile en
      // parallele aux lancements suivants (pas de droits admin requis, fichier a cote de l'exe).
      try{System.Runtime.ProfileOptimization.SetProfileRoot(AppDomain.CurrentDomain.BaseDirectory);System.Runtime.ProfileOptimization.StartProfile("startup.jitprofile");}catch{}
      if(args.Length>1&&args[0]=="--craft-stock-test"){RuneEngine.Import(args[1]);var violent=RuneEngine.Stocks.Where(x=>x.Type=="Meule"&&x.Set=="Violent"&&x.Stat=="Atk%").OrderByDescending(x=>x.Grade).ToList();Console.WriteLine("STOCK_LINES="+RuneEngine.Stocks.Count+" STOCK_TOTAL="+RuneEngine.Stocks.Sum(x=>x.Amount)+" VIOLENT_ATK="+string.Join(",",violent.Select(x=>"G"+x.Grade+"="+x.Amount).ToArray())+" INVALID="+RuneEngine.Stocks.Count(x=>string.IsNullOrWhiteSpace(x.Set)||string.IsNullOrWhiteSpace(x.Stat)||x.Grade<1||x.Grade>5));return;}
      if(args.Length>2&&args[0]=="--rune-choice-test"){var rows=RuneEngine.Import(args[1]);var choice=RuneEngine.CompareRuneChoice(rows,File.ReadAllText(args[2]));Console.WriteLine(choice==null?"CHOICE_NOT_FOUND":"CHOICES="+choice.Choices.Count+" BEST="+choice.Choices[0].Rune+" POTENTIAL="+choice.Choices[0].Potential.ToString("0.000")+" PRESET="+choice.Choices[0].BestBuild);return;}
      if(args.Length>1&&args[0]=="--self-test"){var sw=Stopwatch.StartNew();var x=RuneEngine.Import(args[1]);var re=x.Where(r=>r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(r=>r.ReevalPriority).ToList();Console.WriteLine("RUNES="+x.Count+" KEEP="+x.Count(r=>r.Action=="Keep")+" PWR="+x.Count(r=>r.Action=="Pwr up")+" SELL="+x.Count(r=>r.Action=="Sell")+" RETAINED="+x.Count(r=>r.Action!="Sell")+" THRESHOLD="+RuneEngine.SeuilApres12.ToString("0.000")+" BLUE_ERRORS="+x.Count(r=>r.Grade<=3&&r.Marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)<0&&r.Action!="Sell")+" DECK_SELL_ERRORS="+x.Count(r=>r.Marker.IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0&&r.Action=="Sell")+" REEVAL="+re.Count+" REAPP_NORMAL="+RuneEngine.ReappNormal+" REAPP_ANCIENT="+RuneEngine.ReappAncient+" REEVAL_TOP="+(re.Count>0?re[0].ReevalPriority:0)+" STOCK_LIGNES="+RuneEngine.Stocks.Count+" STOCK_TOTAL="+RuneEngine.Stocks.Sum(s=>s.Amount)+" MS="+sw.ElapsedMilliseconds);return;}
      if(args.Length>2&&args[0]=="--skill-test"){var x=RuneEngine.AnalyzeSkillUps(args[1],args[2]);Console.WriteLine("GROUPES="+x.Count+" DOUBLONS="+x.Sum(g=>g.Available)+" MAX="+(x.Count==0?0:x.Max(g=>g.Available))+" CIBLES="+string.Join(",",x.Select(g=>g.Target.Name+"/"+g.Target.Element).ToArray()));return;}
      if(args.Length>2&&args[0]=="--worldboss-test"){var x=WorldBossOptimizer.Analyze(args[1],args[2]);string dir=Path.GetDirectoryName(args[2]);var anders=x.SkillRecommendations.FirstOrDefault(r=>r.UnitId%1000000==476040);long ubelId=28533046994;int ubelRank=x.CandidateRanks.ContainsKey(ubelId)?x.CandidateRanks[ubelId]:0;double ubelScore=x.CandidateScores.ContainsKey(ubelId)?x.CandidateScores[ubelId]:0;var molong=x.Rows.FirstOrDefault(r=>r.Monster.StartsWith("Mo Long"));var missing=x.Rows.Where(r=>!File.Exists(Path.Combine(dir,r.MasterId+".png"))).Select(r=>r.Monster+":"+r.MasterId).Concat(x.SkillRecommendations.Where(r=>!File.Exists(Path.Combine(dir,r.MasterId+".png"))).Select(r=>r.Monster+":"+r.MasterId)).Distinct().ToArray();Console.WriteLine("ROWS="+x.Rows.Count+" RECS="+x.SkillRecommendations.Count+" RECOMMENDED="+string.Join(",",x.SkillRecommendations.Select(r=>r.Monster).Distinct().ToArray())+" ICONS_MISSING="+missing.Length+" MISSING="+string.Join(",",missing)+" ANDERS_ICON="+(anders==null?0:anders.MasterId)+" UBEL_RANK="+ubelRank+" UBEL_SCORE="+ubelScore.ToString("0")+" MOLONG="+(molong==null?"missing":string.Join(" / ",molong.ArtifactDetails.Select(a=>a.Restriction+" "+a.Main).ToArray()))+" SETS="+string.Join(" || ",x.Rows.Select(r=>r.RuneSets).ToArray()));return;}
      if(args.Length>2&&args[0]=="--worldboss-stability"){var first=WorldBossOptimizer.Analyze(args[1],args[2]);var saved=WorldBossSavedPlan.From(first);var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};string serialized=js.Serialize(saved);var restored=js.Deserialize<WorldBossSavedPlan>(serialized).ToResult();var second=WorldBossOptimizer.Analyze(args[1],args[2],null,restored);var old=first.Rows.ToDictionary(x=>x.UnitId,x=>string.Join(",",x.RuneDetails.OrderBy(r=>r.Slot).Select(r=>r.Id).Concat(x.ArtifactDetails.Select(a=>a.Id))));int changed=second.Rows.Count(x=>!old.ContainsKey(x.UnitId)||old[x.UnitId]!=string.Join(",",x.RuneDetails.OrderBy(r=>r.Slot).Select(r=>r.Id).Concat(x.ArtifactDetails.Select(a=>a.Id))));Console.WriteLine("STABILITY_ROWS="+second.Rows.Count+" CHANGED="+changed+" SERIALIZED="+serialized.Length);return;}
      if(args.Length>3&&args[0]=="--worldboss-plan-test"){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var saved=js.Deserialize<WorldBossSavedPlan>(File.ReadAllText(args[3]));var previous=saved.ToResult();var next=WorldBossOptimizer.Analyze(args[1],args[2],null,previous);var old=previous.Rows.ToDictionary(x=>x.UnitId,x=>string.Join(",",x.RuneDetails.OrderBy(r=>r.Slot).Select(r=>r.Id).Concat(x.ArtifactDetails.Select(a=>a.Id))));var oldPositions=previous.Rows.ToDictionary(x=>x.UnitId,x=>x.Team+":"+x.Position);int changed=next.Rows.Count(x=>!old.ContainsKey(x.UnitId)||old[x.UnitId]!=string.Join(",",x.RuneDetails.OrderBy(r=>r.Slot).Select(r=>r.Id).Concat(x.ArtifactDetails.Select(a=>a.Id))));int moved=next.Rows.Count(x=>!oldPositions.ContainsKey(x.UnitId)||oldPositions[x.UnitId]!=x.Team+":"+x.Position);var teshar=next.Rows.FirstOrDefault(x=>x.Monster.StartsWith("Teshar",StringComparison.OrdinalIgnoreCase));var bolverk=next.Rows.FirstOrDefault(x=>x.Monster.StartsWith("Bolverk",StringComparison.OrdinalIgnoreCase));var bastets=next.Rows.Where(x=>x.Monster.StartsWith("Bastet",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.UnitId).ToList();Func<WorldBossRow,string> rank=x=>x==null?"ABSENT":((x.Team-1)*20+x.Position).ToString();Console.WriteLine("PERSISTED_PLAN_ROWS="+next.Rows.Count+" CHANGED="+changed+" MOVED="+moved+" TESHAR="+rank(teshar)+" BOLVERK="+rank(bolverk)+" BASTET="+string.Join(",",bastets.Select(rank).ToArray())+" FORMULA="+previous.Formula);return;}
      if(args.Length>3&&args[0]=="--worldboss-calibration-test"){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var saved=js.Deserialize<WorldBossSavedPlan>(File.ReadAllText(args[3]));saved.Formula=WorldBossResult.CurrentFormula;var next=WorldBossOptimizer.Analyze(args[1],args[2],null,saved.ToResult());int[] truth={14511,20511,21111,14411,24511,15711,26111,17411,28911,25611,21211,29311,14611,20511,22611,25311,25711,34411,18611,32811,27911,16611,31311,13811,13811,19711,25211,35611,26811,18911,16811,14513,33411,21511,32911,19211,34911,17011,21811,16911,17911,18411,28211,33211,19911,21411,19411,13411,30711,29211,23111,11911,18811,25011,11211,24911,15511,13911,22711,28611};var expected=truth.Select((master,index)=>new{master,pos=index+1}).GroupBy(x=>x.master).ToDictionary(g=>g.Key,g=>new Queue<int>(g.Select(x=>x.pos)));double error=0;int measured=0;foreach(var group in next.Rows.OrderBy(r=>r.Team).ThenBy(r=>r.Position).GroupBy(r=>r.MasterId)){Queue<int> targets;if(!expected.TryGetValue(group.Key,out targets))continue;foreach(var row in group.OrderBy(r=>r.Team).ThenBy(r=>r.Position)){if(targets.Count==0)break;int actual=(row.Team-1)*20+row.Position,target=targets.Dequeue();error+=Math.Abs(actual-target);measured++;}}Console.WriteLine("CALIBRATION_MAE="+(measured>0?error/measured:999).ToString("0.000")+" MEASURED="+measured+"/60");return;}
      if(args.Length>4&&args[0]=="--worldboss-seal-plan"){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256};var saved=js.Deserialize<WorldBossSavedPlan>(File.ReadAllText(args[3]));var previous=saved.ToResult();previous.InventoryKeys=WorldBossOptimizer.Analyze(args[1],args[2]).InventoryKeys;var sealedPlan=WorldBossOptimizer.Analyze(args[1],args[2],null,previous);File.WriteAllText(args[4],js.Serialize(WorldBossSavedPlan.From(sealedPlan)));Console.WriteLine("SEALED_ROWS="+sealedPlan.Rows.Count);return;}
      if(args.Length>3&&args[0]=="--worldboss-rune-test"){var x=WorldBossOptimizer.Analyze(args[1],args[2]);long id=long.Parse(args[3]);var rune=x.Rows.SelectMany(r=>r.RuneDetails).FirstOrDefault(r=>r.Id==id);Console.WriteLine(rune==null?"RUNE_NOT_ASSIGNED":"GRADE="+rune.Grade+" ANCIENT="+rune.Ancient+" MAIN="+rune.Main+" SUBS="+string.Join(" | ",rune.Stats.ToArray()));return;}
      if(args.Length>2&&args[0]=="--worldboss-debug"){var x=WorldBossOptimizer.Analyze(args[1],args[2]);foreach(var r in x.Rows.Where(r=>r.Changes>0))Console.WriteLine("T"+r.Team+"#"+r.Position+" "+r.Monster+" CH="+r.Changes+" CURRENT_R="+r.CurrentRuneIds.Count+" CURRENT_A="+r.CurrentArtifactIds.Count+" PROPOSED_R="+r.RuneDetails.Count+" PROPOSED_A="+r.ArtifactDetails.Count);return;}
      if(args.Length>2&&args[0]=="--worldboss-skill-debug"){var x=WorldBossOptimizer.Analyze(args[1],args[2]);foreach(var r in x.SkillRecommendations)Console.WriteLine(r.Copy+" "+r.Monster+" LV="+r.CurrentLevel+" SK="+r.Current+"/"+r.Maximum+" MAX="+r.MaximumScore.ToString("0.0")+" TEAM="+r.InCurrentTeam+" REASON="+r.Reason);return;}
      if(args.Length>2&&args[0]=="--rta-test"){var owned=RtaData.Owned(args[1],args[2]);var season=RtaData.LoadSeason(args[2]);var top=season.Where(x=>owned.ContainsKey(x.Id)).OrderByDescending(x=>x.Played).FirstOrDefault();Console.WriteLine("RTA="+season.Count+" OWNED="+owned.Count+" TOP="+(top==null?"aucun":top.Name+"/"+(top.WinRate*100).ToString("0.00")+"%")+" PAIRS="+(top==null?0:RtaData.LoadPairs(top.Id).Count));return;}
      if(args.Length>2&&args[0]=="--rta-build-test"){var season=RtaData.LoadSeason(args[2]);var rows=RtaBuildOptimizer.BuildForTest(args[1],args[2],season);foreach(var r in rows)Console.WriteLine(r.Turn+" "+r.Tier+" "+r.Monster+" | "+r.Meta+" | "+r.Focus+" | "+r.Sets+" | "+r.Runes+" | "+r.Artifacts);return;}
      try{new System.Threading.Thread(Accel.Warmup){IsBackground=true,Name="d3d-warmup"}.Start();Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.AboveNormal;int workers,ports;System.Threading.ThreadPool.GetMinThreads(out workers,out ports);System.Threading.ThreadPool.SetMinThreads(Math.Max(workers,Math.Max(Environment.ProcessorCount,Accel.Workers)),ports);}catch{}
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);Application.ThreadException+=(s,e)=>ReportCrash(e.Exception);AppDomain.CurrentDomain.UnhandledException+=(s,e)=>ReportCrash(e.ExceptionObject as Exception);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Perf.HookClicks();Perf.Mark("avant new MainForm");MainForm mf;using(Perf.T("MainForm() total"))mf=new MainForm();Perf.Mark("MainForm construite");if(args.Contains("--perf-bench"))mf.perfBench=true;Application.Run(mf);
    }
  }
  sealed partial class MainForm:Form {
    readonly Color Bg=Color.FromArgb(7,13,22), Panel=Color.FromArgb(15,25,39), Teal=Color.FromArgb(17,130,121), Cyan=Color.FromArgb(20,184,210), Grid=Color.FromArgb(15,25,39);
    // Contour rouge = "action a faire" (idee de Jeremy, etendue depuis World Boss a
    // Skill-up et Tri Amelioration) : bordure du bouton passe en rouge quand son badge
    // affiche un compte > 0, revient a l'orange normal sinon. NormalActionBorder =
    // meme orange que les autres boutons "outils/fonction".
    readonly Color RedAlertBorder=Color.FromArgb(218,70,62), NormalActionBorder=Color.FromArgb(255,170,40);
const int AppBuild=79;
const string AppVersion="1.46";
    void SetActionBorder(Button b,bool active){SetActionBorder(b,null,active);}
    // Le cadre du badge suit la meme couleur que le contour du bouton ou il se trouve
    // (rouge si action a faire, orange sinon) au lieu d'une couleur fixe independante.
    void SetActionBorder(Button b,CountBadge badge,bool active){Color idle=b==spdRankButton?CroquisViolet:b==updateButton?Cyan:NormalActionBorder;Color c=active&&b!=updateButton?RedAlertBorder:idle;if(b!=null)b.FlatAppearance.BorderColor=c;if(badge!=null)badge.Invalidate();}
    void SetCountAlert(Button b,CountBadge badge,int count){
      if(badge!=null)badge.Text=count.ToString(CultureInfo.InvariantCulture);
      bool on=count>0;
      if(b!=null&&b!=reevalButton&&b!=refinementButton){
        Padding pad=on?new Padding(12,0,48,0):new Padding(12,0,12,0);
        if(b.Padding!=pad)b.Padding=pad;
      }
      SetActionBorder(b,badge,on);
      if(on&&badge!=null)badge.BringToFront();
      if(!toolbarLayoutBusy){PlaceNavBadges();PaintNavSelection();}
      if(navRail!=null)navRail.Invalidate();
    }
    readonly DataGridView grid=new BufferedGrid(); readonly Label status=new Label(), counters=new Label(); readonly IconBadge reappNormalBadge=new IconBadge(),reappAncientBadge=new IconBadge(),refinementBadge=new IconBadge(); readonly CountBadge improveBadge=new CountBadge(),skillBadge=new CountBadge(),worldBossBadge=new CountBadge(),spdRankBadge=new CountBadge(),updateBadge=new CountBadge(),codesBadge=new CountBadge(); readonly TextBox search=new TextBox(); readonly Label searchHint=new Label(); readonly ComboBox set=new ComboBox(),slot=new ComboBox(),action=new ComboBox(),build=new ComboBox(),runeType=new ComboBox();
    readonly Dictionary<string,Image> setIcons=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,Image> runeIcons=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase); readonly Image[] slotLayers=new Image[7]; readonly Dictionary<int,Image> worldBossMonsterIcons=new Dictionary<int,Image>(),monsterPortraits=new Dictionary<int,Image>(); readonly Dictionary<int,string> portraitPathById=new Dictionary<int,string>(); readonly Dictionary<string,string[]> portraitFilesByPrefix=new Dictionary<string,string[]>(); readonly Dictionary<long,double> upgradeCaps=new Dictionary<long,double>(),craftPotentials=new Dictionary<long,double>();
    readonly Image[] croquis3dSlot=new Image[7]; readonly Image[] croquis3dBlankSlot=new Image[7]; readonly Dictionary<string,Bitmap> croquis3dBaseByKey=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,Image> croquis3dByKey=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,Image> croquis3dPulseByKey=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,Image> croquis3dGifByKey=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase); readonly HashSet<Image> ancientGifAnimating=new HashSet<Image>(); readonly EventHandler ancientGifHandler; readonly Dictionary<string,Bitmap> croquis3dFitByKey=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,RectangleF> croquis3dOpaqueByKey=new Dictionary<string,RectangleF>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string,RectangleF> croquis3dSetByKey=new Dictionary<string,RectangleF>(StringComparer.OrdinalIgnoreCase); readonly RectangleF[] croquis3dSetBounds=new RectangleF[7]; readonly RectangleF[] croquis3dOpaqueBounds=new RectangleF[7];
    static readonly Color CroquisOrange=Color.FromArgb(255,170,40),CroquisViolet=Color.FromArgb(150,90,230),CroquisBlue=Color.FromArgb(20,184,210);
    Point[] shineOuterPts,shineInnerPts; float[] shineOuterAng,shineInnerAng; int shineMapW,shineMapH;
    readonly HashSet<long> hiddenUpgradeIds=new HashSet<long>(); readonly HashSet<int> hiddenSkillTargetIds=new HashSet<int>();
    readonly List<FileSystemWatcher> jsonWatchers=new List<FileSystemWatcher>(),logWatchers=new List<FileSystemWatcher>(); readonly Timer jsonDebounce=new Timer(),jsonPollTimer=new Timer(),liveLogTimer=new Timer(),worldBossTimer=new Timer(),ancientShineTimer=new Timer(),updateCheckTimer=new Timer(),resizeDebounce=new Timer(),searchDebounce=new Timer{Interval=120}; float ancientPulseT; Font runeLvFont; string pendingJson="",liveLogPath="",liveLogPending="",jsonPollPath=""; DateTime lastAutoImport=DateTime.MinValue,liveLogStableSince=DateTime.MinValue; long liveLogOffset=0,liveLogObservedLength=-1,lastImportLength=0,jsonPollSize=-1; Action liveStockRefresh;
    List<RuneRow> all=new List<RuneRow>(); List<SkillUpGroup> skillGroups=new List<SkillUpGroup>(); List<SkillUpFamily> skillFamilies=new List<SkillUpFamily>(); int skillGroupsRevision,worldBossRevision; readonly List<string> liveSavedEvents=new List<string>(); readonly List<WorldBossChangeRow> worldBossChanges=new List<WorldBossChangeRow>(); string currentFile="",viewMode="normal",worldBossCalculatedFile=""; bool potentialDesc=true,liveAwaitingResponse=false,liveAwaitingRequest=false,liveRequestEquipment=false,liveRequestSkill=false,liveRequestCraft=false,showHiddenSkillTargets=false,worldBossCalculating=false; Button worldBossButton,retentionButton,rtaButton,pvpButton,cairosButton,codesButton,improveButton,skillButton,reevalButton,refinementButton,spdRankButton,moyButton,importButton,potButton,obtButton,presetButton,coefficientButton,autoKeepButton,autoReevalButton,quotaButton,rulesButton; Panel row2Divider,row1Divider,topBar; Label titleLabel; ComboBox langCombo; PictureBox paypalButton,discordButton,twitchButton; Button updateButton; Label versionLabel; readonly ToolTip reappNormalTip=new ToolTip(),reappAncientTip=new ToolTip(),refinementTip=new ToolTip(),paypalTip=new ToolTip(),discordTip=new ToolTip(),twitchTip=new ToolTip(),searchTip=new ToolTip(),updateTip=new ToolTip(); bool applyingLang; const int Row2Gap=8; const string PaypalDonateUrl="https://www.paypal.me/greatlucky"; const string DiscordInviteUrl="https://discord.gg/YGEt9eNKuH"; const string TwitchUrl="https://www.twitch.tv/imgreatlucky"; const string UpdateManifestUrl="https://api.github.com/repos/GreatLucky740/rune-manager-modern/contents/tools/update.json"; string pendingUpdateUrl="",pendingUpdateVersion=""; string[] pendingUpdateNotes=new string[0]; bool updateAvailable,updateCheckBusy,codesRefreshBusy; WorldBossResult worldBossLatest,worldBossSeen;
    Action codesWindowFill; bool toolbarLayoutBusy;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint pid);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWinProc lpEnumFunc,IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd,StringBuilder lpString,int nMaxCount);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd,out NativeRect lpRect);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd,int nIndex);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd,int nIndex,int dwNewLong);
    [DllImport("user32.dll")] static extern void keybd_event(byte bVk,byte bScan,uint dwFlags,UIntPtr dwExtraInfo);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc,IntPtr hgdi);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr ho);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdc,int x,int y,int cx,int cy,IntPtr hdcSrc,int x1,int y1,int rop);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr hdcDest,int xDest,int yDest,int wDest,int hDest,IntPtr hdcSrc,int xSrc,int ySrc,int wSrc,int hSrc,int rop);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr hdc,int mode);
    readonly ToolTip navPinTip=new ToolTip(),navRailTip=new ToolTip();
    // Le bouton WORLD BOSS MAX change de largeur au runtime (Padding gauche 16->38
    // quand le badge de compte s'affiche), mais skillButton/rtaButton/divider/retention
    // ont ete positionnes une seule fois a la construction (avant que le badge
    // n'apparaisse) => sans ceci ils restaient fixes et WORLD BOSS MAX les depassait.
    // worldBossButton n'est plus ajoute a top.Controls (bouton retire de l'interface) mais garde
    // ses coordonnees d'origine (18,rowY2 ...) — s'appuyer sur worldBossButton.Right ici faisait
    // sauter skill-up a la place theorique du bouton cache des qu'un refresh (badge, etc.)
    // redeclenchait ce calcul. Part directement de x=18 tant que le bouton reste cache.
    void RelayoutRow2(){LayoutToolbar();}
    string LastJsonPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dernier-json.txt");}}
    string LastJsonMetaPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dernier-json-meta.txt");}}
    string SnapshotJsonPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dernier-import.json");}}
    string StockSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"stock-sauvegarde-v2.tsv");}}
    string SettingsSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"parametres-runes.tsv");}}
    string RetentionSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"seuil-dynamique.txt");}}
    string LiveSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"changements-live.jsonl");}}
    string CapsSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"plafonds-potential-v2.tsv");}}
    string CraftPotentialSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"potential-gemmes-meules-v2.tsv");}}
    string SpdBestSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"spd-record-vu.tsv");}}
    string RuneChoiceSeenSavePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"choix-rune-vus.tsv");}}
    Form runeChoiceForm,reappDecisionForm,refineDecisionForm,hammerDecisionForm; RuneCardBoard runeCards,hammerCards; Button cardModeButton; bool runeCardMode=true; Label hammerTitle; DataGridView hammerGrid; readonly List<long> hammerShownIds=new List<long>(); List<long> hammerSlotOrder; readonly Dictionary<long,RuneRow> hammerSeen=new Dictionary<long,RuneRow>();readonly Dictionary<long,RuneRow> hammerScreenSeen=new Dictionary<long,RuneRow>();readonly HashSet<long> hammerSoldIds=new HashSet<long>(); readonly List<RuneRow> hammerBoundRows=new List<RuneRow>(); bool hammerPosSaved; Point hammerWindowPos;
    Dictionary<string,double> spdSeenBest=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public MainForm(){Perf.Mark("ctor: debut corps (apres init. des champs)");ancientGifHandler=OnAncientGifFrame;using(Perf.T("ctor: reglages")){LoadRetentionSetting();LoadEngineSettings();RuneEngine.SeedAutoRiseFromQuota();SaveEngineSettings();LoadSpdSeenBest();LoadRuneChoiceSeen();}RuneEngine.RuneChoiceDetected+=ShowRuneChoiceDecision;Text=Loc.T("app_title");using(Perf.T("ctor: icone"))Icon=LoadAppIcon();WindowState=FormWindowState.Maximized;MinimumSize=ToolbarMinSize();BackColor=Bg;ForeColor=Color.White;Font=new Font("Segoe UI",10);KeyPreview=true;FormClosing+=ClosingWithSave;using(Perf.T("ctor: BuildUi"))BuildUi();using(Perf.T("ctor: InstallRuneEnhancements"))InstallRuneEnhancements();}
    static Size ToolbarMinSize(){
      int mw=640,mh=420;
      try{
        var wa=Screen.PrimaryScreen.WorkingArea;
        if(wa.Width<720)mw=Math.Max(520,wa.Width-16);
        if(wa.Height<500)mh=Math.Max(360,wa.Height-16);
      }catch{}
      return new Size(mw,mh);
    }
    Icon LoadAppIcon(){try{string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","app_icon.ico");if(File.Exists(p))return new Icon(p,256,256);}catch{}return SystemIcons.Application;}
    void BuildUi(){
      using(Perf.T("BuildUi: BuildShell"))BuildShell();
      titleLabel=new Label{Text="RUNE MANAGER",ForeColor=Cyan,Font=new Font("Segoe UI Semibold",15),AutoSize=false,Size=new Size(228,26),Location=new Point(14,10),TextAlign=ContentAlignment.MiddleLeft};navHeader.Controls.Add(titleLabel);
      Color LegendaryOrange=Color.FromArgb(255,170,40),EpicPurple=Color.FromArgb(150,90,230);
      Color OutilsColor=EpicPurple,FonctionColor=LegendaryOrange,SeuilColor=LegendaryOrange;
      importButton=NavItem(Loc.T("import_json"),Cyan);importButton.Location=new Point(8,146);importButton.Size=new Size(236,36);importButton.Click+=(s,e)=>ChooseFile();navHeader.Controls.Add(importButton);
      langCombo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=ComboBg,ForeColor=Color.White,Size=new Size(228,28)};
      langCombo.Items.Add("Français");langCombo.Items.Add("English");langCombo.SelectedIndex=Loc.En?1:0;
      langCombo.SelectedIndexChanged+=(s,e)=>{if(applyingLang)return;string next=langCombo.SelectedIndex==1?"en":"fr";if(next==Loc.Lang)return;Loc.Lang=next;SaveEngineSettings();ApplyLanguage();};
      navFooter.Controls.Add(langCombo);
      navPinButton=new Button{Text="",AutoSize=false,FlatStyle=FlatStyle.Flat,BackColor=NavIdle,ForeColor=Color.FromArgb(205,216,228),Font=new Font("Segoe UI Semibold",7f),Cursor=Cursors.Hand,UseMnemonic=false,TabStop=false};
      navPinButton.FlatAppearance.BorderSize=1;navPinButton.FlatAppearance.BorderColor=Color.FromArgb(40,70,90);
      navPinButton.Click+=(s,e)=>ToggleNavPin();navPinButton.Paint+=(s,e)=>{var pb=(Button)s;float px=Math.Max(9f,Math.Min(pb.Width,pb.Height)*0.58f);using(var pf=new Font("Segoe MDL2 Assets",px,GraphicsUnit.Pixel))TextRenderer.DrawText(e.Graphics,navPinned?"":"",pf,pb.ClientRectangle,pb.ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);};navFooter.Controls.Add(navPinButton);
      paypalButton=new PictureBox{Size=new Size(32,32),SizeMode=PictureBoxSizeMode.Zoom,Image=LoadPaypalIcon(),Cursor=Cursors.Hand,BackColor=Color.Transparent};paypalButton.Click+=(s,e)=>OpenPaypalDonate();paypalTip.SetToolTip(paypalButton,Loc.T("tip_paypal"));navFooter.Controls.Add(paypalButton);
      discordButton=new PictureBox{Size=new Size(32,32),SizeMode=PictureBoxSizeMode.Zoom,Image=LoadDiscordIcon(),Cursor=Cursors.Hand,BackColor=Color.Transparent};discordButton.Click+=(s,e)=>OpenDiscordInvite();discordTip.SetToolTip(discordButton,Loc.T("tip_discord"));navFooter.Controls.Add(discordButton);
      twitchButton=new PictureBox{Size=new Size(32,32),SizeMode=PictureBoxSizeMode.Zoom,Image=LoadTwitchIcon(),Cursor=Cursors.Hand,BackColor=Color.Transparent};twitchButton.Click+=(s,e)=>OpenTwitchChannel();twitchTip.SetToolTip(twitchButton,Loc.T("tip_twitch"));navFooter.Controls.Add(twitchButton);
      updateButton=NavItem(Loc.T("update_check_btn"),Cyan);updateButton.Click+=(s,e)=>{if(updateAvailable)ShowUpdateDialog();else StartUpdateCheck(true);};navFooter.Controls.Add(updateButton);ConfigureCountBadge(updateBadge,3,3,Cyan);updateBadge.Click+=(s,e)=>{if(updateAvailable)ShowUpdateDialog();else StartUpdateCheck(true);};updateButton.Controls.Add(updateBadge);updateBadge.BringToFront();updateTip.SetToolTip(updateButton,Loc.T("tip_update_check"));updateTip.SetToolTip(updateBadge,Loc.T("tip_update_check"));
      versionLabel=new Label{AutoSize=true,Text="v"+AppVersion,ForeColor=Color.FromArgb(150,170,185),Font=new Font("Segoe UI",8f),TextAlign=ContentAlignment.TopCenter};navFooter.Controls.Add(versionLabel);
      search.SetBounds(12,10,220,32);search.BackColor=Bg;search.ForeColor=Color.White;search.BorderStyle=BorderStyle.FixedSingle;search.TextChanged+=(s,e)=>{RefreshSearchHint();searchDebounce.Stop();searchDebounce.Start();};searchDebounce.Tick+=(s,e)=>{searchDebounce.Stop();RefreshGrid();};filterBar.Controls.Add(search);
      searchHint.AutoSize=false;searchHint.BackColor=Bg;searchHint.ForeColor=Color.FromArgb(130,150,165);searchHint.TextAlign=ContentAlignment.MiddleLeft;searchHint.Cursor=Cursors.IBeam;searchHint.Click+=(s,e)=>search.Focus();filterBar.Controls.Add(searchHint);RefreshSearchHint();searchTip.SetToolTip(search,Loc.T("search_tip"));searchTip.SetToolTip(searchHint,Loc.T("search_tip"));
      int cx=240;AddCombo(filterBar,set,cx,Loc.T("filter_all_sets"));cx+=150;AddCombo(filterBar,slot,cx,Loc.T("filter_all_slots"));cx+=150;AddCombo(filterBar,action,cx,Loc.T("filter_all_actions"));cx+=150;AddCombo(filterBar,build,cx,Loc.T("filter_all_presets"));cx+=150;AddCombo(filterBar,runeType,cx,Loc.T("filter_all_runes"));runeType.Items.Add(Loc.T("filter_normal"));runeType.Items.Add(Loc.T("filter_ancient"));runeType.Items.Add(Loc.T("filter_decks"));
      counters.AutoSize=true;counters.MinimumSize=new Size(0,32);counters.ForeColor=Color.Gainsboro;counters.Font=new Font("Segoe UI Semibold",9.5f);counters.TextAlign=ContentAlignment.MiddleLeft;counters.BackColor=Color.Transparent;counters.UseCompatibleTextRendering=true;filterBar.Controls.Add(counters);
      cardModeButton=new Button{Text=Loc.T(runeCardMode?"list_view":"card_view"),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(26,70,83),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",9f),Cursor=Cursors.Hand};
      cardModeButton.FlatAppearance.BorderSize=0;cardModeButton.Click+=(s,e)=>{runeCardMode=!runeCardMode;ApplyRuneCardMode();SaveEngineSettings();};filterBar.Controls.Add(cardModeButton);
      navSortLbl=NavSection("nav_sort");navFlow.Controls.Add(navSortLbl);
      potButton=NavItem(Loc.T("sort_potential"),LegendaryOrange);potButton.Click+=(s,e)=>{ShowRuneList();viewMode="potential";potentialDesc=true;RefreshGrid();status.Text=Loc.T("status_potential");PaintNavSelection();};navFlow.Controls.Add(potButton);
      obtButton=NavItem(Loc.T("sort_obtained"),LegendaryOrange);obtButton.Click+=(s,e)=>{ShowRuneList();SortObtained();PaintNavSelection();};navFlow.Controls.Add(obtButton);
      improveButton=NavItem(Loc.T("sort_upgrade"),LegendaryOrange);improveButton.Click+=(s,e)=>{ShowRuneList();viewMode="upgrade";potentialDesc=true;RefreshGrid();status.Text=Loc.T("status_upgrade");PaintNavSelection();};navFlow.Controls.Add(improveButton);ConfigureCountBadge(improveBadge,5,6,NormalActionBorder);improveBadge.Click+=(s,e)=>improveButton.PerformClick();improveButton.Controls.Add(improveBadge);improveBadge.BringToFront();
      reevalButton=NavItem(Loc.T("sort_reeval"),LegendaryOrange);reevalButton.Click+=(s,e)=>{ShowRuneList();SortReeval();PaintNavSelection();};navFlow.Controls.Add(reevalButton);ConfigureReappBadge(reappNormalBadge,4,5,"reappraisal-stone.png",Loc.T("tip_reapp_n"));ConfigureReappBadge(reappAncientBadge,70,5,"ancient-reappraisal-stone.png",Loc.T("tip_reapp_a"));reappNormalBadge.Click+=(s,e)=>SortReeval();reappAncientBadge.Click+=(s,e)=>SortReeval();reevalButton.Controls.Add(reappNormalBadge);reevalButton.Controls.Add(reappAncientBadge);reappNormalBadge.BringToFront();reappAncientBadge.BringToFront();
      refinementButton=NavItem(Loc.T("sort_refinement"),LegendaryOrange);refinementButton.Click+=(s,e)=>{ShowRuneList();viewMode="refinement";potentialDesc=true;RefreshGrid();status.Text=Loc.T("status_refinement");PaintNavSelection();};navFlow.Controls.Add(refinementButton);ConfigureRefinementBadge(refinementBadge,2,5);refinementBadge.Click+=(s,e)=>refinementButton.PerformClick();refinementButton.Controls.Add(refinementBadge);refinementBadge.BringToFront();
      navToolsLbl=NavSection("nav_tools");navFlow.Controls.Add(navToolsLbl);
      presetButton=NavItem(Loc.T("preset"),OutilsColor);presetButton.Click+=(s,e)=>ShowPresets();navFlow.Controls.Add(presetButton);
      coefficientButton=NavItem(Loc.T("coefficient"),OutilsColor);coefficientButton.Click+=(s,e)=>ShowCoefficients();navFlow.Controls.Add(coefficientButton);
      autoKeepButton=NavItem(Loc.T("autokeep"),OutilsColor);autoKeepButton.Click+=(s,e)=>ShowAutoKeepSettings();navFlow.Controls.Add(autoKeepButton);
      autoReevalButton=NavItem(Loc.T("autoreeval"),OutilsColor);autoReevalButton.Click+=(s,e)=>ShowAutoReevalSettings();navFlow.Controls.Add(autoReevalButton);
      quotaButton=NavItem(Loc.T("quota"),OutilsColor);quotaButton.Click+=(s,e)=>ShowSlotQuota();navFlow.Controls.Add(quotaButton);
      spdRankButton=NavItem(Loc.T("spd_rank"),OutilsColor);spdRankButton.Click+=(s,e)=>ShowSpdRanking();navFlow.Controls.Add(spdRankButton);ConfigureCountBadge(spdRankBadge,5,6,CroquisViolet);spdRankBadge.Click+=(s,e)=>spdRankButton.PerformClick();spdRankButton.Controls.Add(spdRankBadge);spdRankBadge.BringToFront();
      moyButton=NavItem(Loc.T("moy"),OutilsColor);moyButton.Click+=(s,e)=>ShowKeepAverage();navFlow.Controls.Add(moyButton);
      rulesButton=NavItem(Loc.T("rules"),OutilsColor);rulesButton.Click+=(s,e)=>ShowScoreRules();
      navAppLbl=NavSection("nav_app");navFlow.Controls.Add(navAppLbl);
      worldBossButton=NavItem("WORLD BOSS MAX",FonctionColor);worldBossButton.Click+=(s,e)=>ShowWorldBoss();ConfigureCountBadge(worldBossBadge,7,1,NormalActionBorder);worldBossBadge.Text="0";worldBossBadge.Visible=false;worldBossBadge.Click+=(s,e)=>ShowWorldBoss();worldBossButton.Controls.Add(worldBossBadge);worldBossBadge.BringToFront();
      skillButton=NavItem(Loc.T("skillup"),FonctionColor);skillButton.Click+=(s,e)=>ShowSkillUps();navFlow.Controls.Add(skillButton);ConfigureCountBadge(skillBadge,5,6,NormalActionBorder);skillBadge.Click+=(s,e)=>skillButton.PerformClick();skillButton.Controls.Add(skillBadge);skillBadge.BringToFront();BuildSkill5Button(FonctionColor);
      rtaButton=NavItem(Loc.T("rta"),FonctionColor);rtaButton.Click+=(s,e)=>ShowRtaAdvisor();navFlow.Controls.Add(rtaButton);
      pvpButton=NavItem(Loc.T("pvp"),FonctionColor);pvpButton.Click+=(s,e)=>ShowPvpTeams();navFlow.Controls.Add(pvpButton);
      cairosButton=NavItem(Loc.T("cairos"),FonctionColor);cairosButton.Click+=(s,e)=>ShowCairosTeams();navFlow.Controls.Add(cairosButton);
      codesButton=NavItem(Loc.T("codes"),FonctionColor);codesButton.Click+=(s,e)=>ShowGameCodes();navFlow.Controls.Add(codesButton);ConfigureCountBadge(codesBadge,5,6,NormalActionBorder);codesBadge.Click+=(s,e)=>codesButton.PerformClick();codesButton.Controls.Add(codesBadge);codesBadge.BringToFront();
      navKeepLbl=NavSection("nav_keep");navFlow.Controls.Add(navKeepLbl);
      retentionButton=NavItem("",SeuilColor);retentionButton.Click+=(s,e)=>ShowRetentionSettings();navFlow.Controls.Add(retentionButton);RefreshRetentionButton();
      row1Divider=new Panel();row2Divider=new Panel();
      status.ForeColor=Color.Silver;
      grid.Dock=DockStyle.Fill;grid.BackgroundColor=Grid;grid.BorderStyle=BorderStyle.None;grid.GridColor=Color.Black;grid.CellBorderStyle=DataGridViewCellBorderStyle.Single;grid.RowHeadersVisible=false;grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.ReadOnly=true;grid.MultiSelect=false;grid.SelectionMode=DataGridViewSelectionMode.CellSelect;grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;grid.RowTemplate.Height=56;grid.EnableHeadersVisualStyles=false;grid.ColumnHeadersHeight=44;grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",12),SelectionBackColor=Teal};grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Grid,ForeColor=Color.White,Font=new Font("Segoe UI",12),SelectionBackColor=Color.FromArgb(26,70,83),SelectionForeColor=Color.White,Padding=new Padding(2,0,2,0)};grid.CellFormatting+=FormatCell;grid.CellPainting+=PaintCraftBorder;grid.KeyDown+=GridKeyDown;grid.CellMouseDown+=GridMouseDown;grid.CellToolTipTextNeeded+=(s,e)=>{if(e.RowIndex>=0){var r=grid.Rows[e.RowIndex].DataBoundItem as RuneRow;if(r!=null&&e.ColumnIndex>=0&&e.ColumnIndex<grid.Columns.Count&&grid.Columns[e.ColumnIndex].Name=="Rune")e.ToolTipText=r.Rune;}};
      using(Perf.T("BuildUi: AddColumns"))AddColumns();jsonDebounce.Interval=1200;jsonDebounce.Tick+=(s,e)=>ImportPendingJson();jsonPollTimer.Interval=1500;jsonPollTimer.Tick+=(s,e)=>PollJsonExports();liveLogTimer.Interval=500;liveLogTimer.Tick+=(s,e)=>ReadLiveLog();worldBossTimer.Interval=700;worldBossTimer.Tick+=(s,e)=>{worldBossTimer.Stop();StartWorldBossRealtimeCalculation();};ancientShineTimer.Interval=90;ancientShineTimer.Tick+=(s,e)=>TickAncientShine();resizeDebounce.Interval=80;resizeDebounce.Tick+=(s,e)=>{resizeDebounce.Stop();LayoutToolbar();FitColumns();};Shown+=(s,e)=>{Perf.Mark("Shown");using(Perf.T("Shown: LayoutToolbar"))LayoutToolbar();using(Perf.T("Shown: TryAutoLoad"))TryAutoLoad();using(Perf.T("Shown: WorldBoss events"))LoadWorldBossOrderEvents();using(Perf.T("Shown: WorldBoss real order"))LoadWorldBossRealOrder();using(Perf.T("Shown: StartJsonWatcher"))StartJsonWatcher();using(Perf.T("Shown: StartLiveLog"))StartLiveLog();ancientShineTimer.Start();using(Perf.T("Shown: StartUpdateCheck"))StartUpdateCheck(false);using(Perf.T("Shown: StartGameCodesRefresh"))StartGameCodesRefresh();PerfAfterShown();if(!updateCheckTimer.Enabled){updateCheckTimer.Interval=600000;updateCheckTimer.Tick+=(t,ev)=>{StartUpdateCheck(false);StartGameCodesRefresh();};updateCheckTimer.Start();}};      Resize+=(s,e)=>{resizeDebounce.Stop();resizeDebounce.Start();};grid.Resize+=(s,e)=>{if(runeCardMode||grid==null||!grid.Visible||grid.ClientSize.Width<80)return;resizeDebounce.Stop();resizeDebounce.Start();};
      using(Perf.T("BuildUi: InitArtifactMode"))InitArtifactMode();
      using(Perf.T("BuildUi: InitNavAutoHide"))InitNavAutoHide();
      using(Perf.T("BuildUi: ApplyLanguage"))ApplyLanguage();
    }
    void PlaceLangCombo(){
      if(navFooter==null)return;
      int pad=Math.Max(8,navGap),gap=Math.Max(6,navGap);
      int y=Math.Max(4,navGap-2),w=Math.Max(140,navFooter.ClientSize.Width-pad*2);
      int pinW=navPinButton==null?0:Math.Max(26,navLangH);
      if(langCombo!=null){
        int comboW=Math.Max(100,w-pinW-(pinW>0?gap:0));
        langCombo.SetBounds(pad,y,comboW,navLangH);
        if(navPinButton!=null)navPinButton.SetBounds(langCombo.Right+gap,y,pinW,navLangH);
        y=langCombo.Bottom+gap;
      }
      int x=pad;
      if(paypalButton!=null){paypalButton.Size=new Size(navIconS,navIconS);paypalButton.Location=new Point(x,y);x+=paypalButton.Width+gap;}
      if(discordButton!=null){discordButton.Size=new Size(navIconS,navIconS);discordButton.Location=new Point(x,y);x+=discordButton.Width+gap;}
      if(twitchButton!=null){twitchButton.Size=new Size(navIconS,navIconS);twitchButton.Location=new Point(x,y);x+=twitchButton.Width+gap;}
      int iconBottom=y;
      if(paypalButton!=null)iconBottom=Math.Max(iconBottom,paypalButton.Bottom);
      if(discordButton!=null)iconBottom=Math.Max(iconBottom,discordButton.Bottom);
      if(twitchButton!=null)iconBottom=Math.Max(iconBottom,twitchButton.Bottom);
      y=iconBottom+gap;
      if(updateButton!=null){updateButton.SetBounds(pad,y,w,navBtnH);y=updateButton.Bottom+2;}
      if(versionLabel!=null){
        int vx=pad+(w-versionLabel.Width)/2;
        versionLabel.Location=new Point(Math.Max(pad,vx),y);
      }
    }
    void OpenPaypalDonate(){try{Process.Start(PaypalDonateUrl);}catch{}}
    void OpenDiscordInvite(){try{Process.Start(DiscordInviteUrl);}catch{}}
    void OpenTwitchChannel(){try{Process.Start(TwitchUrl);}catch{}}
    void StartUpdateCheck(){StartUpdateCheck(false);}
    void StartUpdateCheck(bool report){
      if(updateCheckBusy)return;
      updateCheckBusy=true;
      System.Threading.ThreadPool.QueueUserWorkItem(_=>{
        try{
          ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
          var req=(HttpWebRequest)WebRequest.Create(UpdateManifestUrl);
          req.Timeout=8000;req.ReadWriteTimeout=8000;req.UserAgent="RuneManager/"+AppBuild;
          req.Accept="application/vnd.github.raw";
          req.CachePolicy=new RequestCachePolicy(RequestCacheLevel.BypassCache);
          req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
          string json;
          using(var resp=req.GetResponse())
          using(var sr=new StreamReader(resp.GetResponseStream()))
            json=sr.ReadToEnd();
          var ser=new JavaScriptSerializer();
          var root=ser.DeserializeObject(json) as Dictionary<string,object>;
          if(root!=null&&root.ContainsKey("content")&&root.ContainsKey("encoding")){
            string enc=Convert.ToString(root["encoding"]);
            if(string.Equals(enc,"base64",StringComparison.OrdinalIgnoreCase)){
              string b64=Convert.ToString(root["content"]).Replace("\n","").Replace("\r","");
              json=Encoding.UTF8.GetString(Convert.FromBase64String(b64));
              root=ser.DeserializeObject(json) as Dictionary<string,object>;
            }
          }
          if(root==null){FinishUpdateCheck(true,report);return;}
          object b;if(!root.TryGetValue("build",out b)){FinishUpdateCheck(true,report);return;}
          int remote=Convert.ToInt32(b,CultureInfo.InvariantCulture);
          if(remote<=AppBuild){FinishUpdateCheck(false,report);return;}
          string ver=root.ContainsKey("version")?Convert.ToString(root["version"]):remote.ToString(CultureInfo.InvariantCulture);
          string url=root.ContainsKey("url")?Convert.ToString(root["url"]):DiscordInviteUrl;
          string notesKey=Loc.En?"notes_en":"notes_fr";
          var notes=new List<string>();object n;
          if(!root.TryGetValue(notesKey,out n))root.TryGetValue("notes_fr",out n);
          var list=n as IEnumerable;
          if(list!=null&&!(n is string))foreach(var x in list){string line=Convert.ToString(x);if(!string.IsNullOrWhiteSpace(line))notes.Add(line);}
          if(IsHandleCreated&&!IsDisposed)BeginInvoke((MethodInvoker)delegate{updateCheckBusy=false;if(!IsDisposed)ApplyRemoteUpdate(ver,url,notes.ToArray());});
          else updateCheckBusy=false;
        }catch{FinishUpdateCheck(true,report);}
      });
    }
    void FinishUpdateCheck(bool failed,bool report){
      if(!(IsHandleCreated&&!IsDisposed)){updateCheckBusy=false;return;}
      BeginInvoke((MethodInvoker)delegate{
        updateCheckBusy=false;
        if(IsDisposed)return;
        if(failed){if(!updateAvailable)MarkUpdateIdle();}else MarkUpdateIdle();
        if(report){
          string msg=failed?Loc.T("update_fail"):Loc.T("update_ok");
          status.Text=msg;
          if(!failed)MessageBox.Show(msg,Loc.T("update_check_btn"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
      });
    }
    void MarkUpdateIdle(){
      updateAvailable=false;
      if(updateButton==null)return;
      updateButton.Visible=true;updateButton.Text=Loc.T("update_check_btn");updateButton.Padding=new Padding(16,0,16,0);
      SetActionBorder(updateButton,updateBadge,false);
      if(updateBadge!=null)updateBadge.Visible=false;
      updateTip.SetToolTip(updateButton,Loc.T("tip_update_check"));
      PlaceLangCombo();
    }
    void ApplyRemoteUpdate(string ver,string url,string[] notes){
      pendingUpdateVersion=ver??"";pendingUpdateUrl=string.IsNullOrWhiteSpace(url)?DiscordInviteUrl:url;pendingUpdateNotes=notes??new string[0];
      updateAvailable=true;
      if(updateButton!=null){
        updateButton.Visible=true;updateButton.Text=Loc.T("update_check_btn");updateButton.Padding=new Padding(72,0,16,0);
        SetActionBorder(updateButton,updateBadge,false);
        if(updateBadge!=null){updateBadge.Visible=true;updateBadge.BringToFront();updateTip.SetToolTip(updateBadge,Loc.T("tip_update"));}
        updateTip.SetToolTip(updateButton,Loc.T("tip_update"));
      }
      PlaceLangCombo();
      status.Text=Loc.T("update_status",pendingUpdateVersion);
    }
    void ShowUpdateDialog(){
      if(updateButton==null)return;
      if(!updateAvailable){StartUpdateCheck(true);return;}
      var f=new Form{Text=Loc.T("update_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,ClientSize=new Size(520,420),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent};
      var title=new Label{Text=Loc.T("update_head",string.IsNullOrEmpty(pendingUpdateVersion)?"?":pendingUpdateVersion),Dock=DockStyle.Top,Height=72,BackColor=Panel,ForeColor=Color.FromArgb(255,178,55),Font=new Font("Segoe UI Semibold",16),Padding=new Padding(18,12,18,8)};
      var wrap=new Panel{Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(22,16,18,16),AutoScroll=true};
      var body=new Label{AutoSize=true,MaximumSize=new Size(460,0),BackColor=Bg,ForeColor=Color.Gainsboro,Font=new Font("Segoe UI",11),Text=pendingUpdateNotes.Length==0?Loc.T("update_none"):"• "+string.Join("\r\n\r\n• ",pendingUpdateNotes)};
      wrap.Controls.Add(body);
      var bar=new Panel{Dock=DockStyle.Bottom,Height=58,BackColor=Panel};
      var later=Button(Loc.T("update_later"),18,12,0,Color.FromArgb(120,140,155),36);later.Click+=(s,e)=>f.Close();bar.Controls.Add(later);
      later.PerformLayout();
      var dl=Button(Loc.T("update_download"),later.Right+10,12,0,CroquisOrange,36);dl.Click+=(s,e)=>StartUpdateApply(f,dl);bar.Controls.Add(dl);
      f.Controls.Add(wrap);f.Controls.Add(title);f.Controls.Add(bar);
      f.ShowDialog(this);
    }
    void StartUpdateApply(Form dialog,Button dl){
      string url=string.IsNullOrWhiteSpace(pendingUpdateUrl)?DiscordInviteUrl:pendingUpdateUrl;
      if(!url.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){try{Process.Start(url);}catch{}if(dialog!=null)dialog.Close();return;}
      if(dl!=null){dl.Enabled=false;dl.Text=Loc.T("update_applying");}
      if(status!=null)status.Text=Loc.T("update_applying");
      System.Threading.ThreadPool.QueueUserWorkItem(_=>{
        try{
          ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
          string tmp=Path.Combine(Path.GetTempPath(),"Rune_Manager_Update.exe");
          var req=(HttpWebRequest)WebRequest.Create(url);
          req.Timeout=180000;req.ReadWriteTimeout=180000;req.UserAgent="RuneManager/"+AppBuild;req.AllowAutoRedirect=true;
          using(var resp=req.GetResponse())
          using(var input=resp.GetResponseStream())
          using(var output=File.Create(tmp)){
            var buf=new byte[64*1024];int n;int first=input.Read(buf,0,buf.Length);
            if(first<2||buf[0]!='M'||buf[1]!='Z')throw new InvalidOperationException("not-exe");
            output.Write(buf,0,first);
            while((n=input.Read(buf,0,buf.Length))>0)output.Write(buf,0,n);
          }
          string root=Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).FullName;
          Process.Start(new ProcessStartInfo(tmp){UseShellExecute=true,Arguments="--target \""+root+"\" --wait "+Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture)});
          if(IsHandleCreated&&!IsDisposed)BeginInvoke((MethodInvoker)delegate{if(dialog!=null&&!dialog.IsDisposed)dialog.Close();Close();});
        }catch{
          if(IsHandleCreated&&!IsDisposed)BeginInvoke((MethodInvoker)delegate{
            if(dl!=null){dl.Enabled=true;dl.Text=Loc.T("update_download");}
            if(status!=null)status.Text=Loc.T("update_dl_fail");
            MessageBox.Show(Loc.T("update_dl_fail"),Loc.T("update_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);
          });
        }
      });
    }
    static Image LoadPaypalIcon(){
      string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","paypal.png");
      try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read))using(var img=Image.FromStream(fs))return new Bitmap(img);}}catch{}
      return null;
    }
    static Image LoadDiscordIcon(){
      string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","discord.png");
      try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read))using(var img=Image.FromStream(fs))return new Bitmap(img);}}catch{}
      return null;
    }
    static Image LoadTwitchIcon(){
      string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","twitch.png");
      try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read))using(var img=Image.FromStream(fs))return new Bitmap(img);}}catch{}
      return null;
    }
    // Les listes de filtres changent d'index pendant ApplyLanguage, ce qui relancait RefreshGrid
    // plusieurs fois : on regroupe en un seul rafraichissement a la fin. (Ce premier
    // rafraichissement est necessaire : FitColumns en depend.)
    void ApplyLanguage(){
      bool outer=fillingFilters;fillingFilters=true;if(!outer)filterRefreshWanted=false;
      try{ApplyLanguageCore();ApplyArtifactLanguage();}finally{fillingFilters=outer;}
      if(outer)return;
      if(filterRefreshWanted)RefreshGrid();
      filterRefreshWanted=false;
    }
    void ApplyLanguageCore(){
      applyingLang=true;
      Text=Loc.T("app_title");
      if(importButton!=null)importButton.Text=Loc.T("import_json");
      if(potButton!=null)potButton.Text=Loc.T("sort_potential");
      if(obtButton!=null)obtButton.Text=Loc.T("sort_obtained");
      if(improveButton!=null)improveButton.Text=Loc.T("sort_upgrade");
      if(reevalButton!=null)reevalButton.Text=Loc.T("sort_reeval");
      if(refinementButton!=null)refinementButton.Text=Loc.T("sort_refinement");
      if(presetButton!=null)presetButton.Text=Loc.T("preset");
      if(coefficientButton!=null)coefficientButton.Text=Loc.T("coefficient");
      if(autoKeepButton!=null)autoKeepButton.Text=Loc.T("autokeep");
      if(autoReevalButton!=null)autoReevalButton.Text=Loc.T("autoreeval");
      if(quotaButton!=null)quotaButton.Text=Loc.T("quota");
      if(rulesButton!=null)rulesButton.Text=Loc.T("rules");
      if(skillButton!=null)skillButton.Text=Loc.T("skillup");
      if(skill5Button!=null)skill5Button.Text=Loc.T("skillup5");
      if(codesButton!=null)codesButton.Text=Loc.T("codes");
      if(spdRankButton!=null)spdRankButton.Text=Loc.T("spd_rank");
      RefreshRtaSavedStatus(currentFile);
      if(pvpButton!=null)pvpButton.Text=Loc.T("pvp");
      if(cairosButton!=null)cairosButton.Text=Loc.T("cairos");
      if(moyButton!=null)moyButton.Text=Loc.T("moy");
      reappNormalTip.SetToolTip(reappNormalBadge,Loc.T("tip_reapp_n"));
      reappAncientTip.SetToolTip(reappAncientBadge,Loc.T("tip_reapp_a"));
      refinementTip.SetToolTip(refinementBadge,Loc.T("tip_refine"));
      if(paypalButton!=null)paypalTip.SetToolTip(paypalButton,Loc.T("tip_paypal"));
      if(discordButton!=null)discordTip.SetToolTip(discordButton,Loc.T("tip_discord"));
      if(twitchButton!=null)twitchTip.SetToolTip(twitchButton,Loc.T("tip_twitch"));
      if(updateButton!=null){if(updateAvailable){updateButton.Text=Loc.T("update_check_btn");updateTip.SetToolTip(updateButton,Loc.T("tip_update"));if(updateBadge!=null)updateTip.SetToolTip(updateBadge,Loc.T("tip_update"));}else{updateButton.Text=Loc.T("update_check_btn");updateTip.SetToolTip(updateButton,Loc.T("tip_update_check"));if(updateBadge!=null)updateTip.SetToolTip(updateBadge,Loc.T("tip_update_check"));}}
      if(searchTip!=null){searchTip.SetToolTip(search,Loc.T("search_tip"));searchTip.SetToolTip(searchHint,Loc.T("search_tip"));}
      RefreshSearchHint();
      if(langCombo!=null){int want=Loc.En?1:0;if(langCombo.SelectedIndex!=want)langCombo.SelectedIndex=want;}
      if(navSortLbl!=null)navSortLbl.Text=Loc.T("nav_sort");
      if(navToolsLbl!=null)navToolsLbl.Text=Loc.T("nav_tools");
      if(navAppLbl!=null)navAppLbl.Text=Loc.T("nav_app");
      if(navKeepLbl!=null)navKeepLbl.Text=Loc.T("nav_keep");
      PaintNavPin();
      if(navRail!=null&&navRailTip!=null){navRailTip.SetToolTip(navRail,Loc.T("nav_hover"));navRail.Invalidate();}
      RefreshFilterLabels();
      ApplyColumnHeaders();
      RefreshRetentionButton();
      ApplyRuneCardMode();
      LayoutToolbar();
      if(all.Count>0){RuneEngine.Calculate(all);FillFilters();if(viewMode=="obtained")SortObtained();else if(viewMode=="reeval")SortReeval();else RefreshGrid();}
      RefreshOpenTour();
      applyingLang=false;
    }
    void RefreshSearchHint(){
      if(searchHint==null||search==null)return;
      searchHint.Text=Loc.T("search_hint");
      searchHint.Visible=string.IsNullOrEmpty(search.Text);
      searchHint.SetBounds(search.Left+6,search.Top+1,Math.Max(10,search.Width-8),search.Height-2);
      if(searchHint.Visible)searchHint.BringToFront();
    }
    int FlowToolbar(Control[] items,int x0,int y,int gap,int maxRight,int rowH){
      int x=x0,bottom=y+rowH;
      if(items==null)return bottom;
      for(int i=0;i<items.Length;i++){
        Control c=items[i];
        if(c==null)continue;
        int w=Math.Max(1,c.Width);
        bool thin=w<=4;
        if(x>x0&&x+w>maxRight){x=x0;y+=rowH+gap;}
        if(thin&&x==x0){c.Location=new Point(-20,y);continue;}
        c.Location=new Point(x,y);
        if(thin)c.Height=rowH;
        x+=w+gap;
        int h=c.Height>0?c.Height:rowH;
        if(y+h>bottom)bottom=y+h;
      }
      return bottom;
    }
    void PlaceFilterCounters(){
      if(counters==null||filterBar==null)return;
      int pad=12,gap=8,filterH=32;
      int avail=filterBar.ClientSize.Width;
      if(avail<200)avail=Math.Max(ClientSize.Width-(navPinned?NavFullW:NavRailW),600);
      int reserve=cardModeButton==null?0:100;
      int maxRight=Math.Max(280,avail-pad-reserve);
      if(cardModeButton!=null)cardModeButton.SetBounds(Math.Max(pad,filterBar.ClientSize.Width-pad-92),10,92,32);
      Size pref=counters.PreferredSize;
      int cw=Math.Max(40,pref.Width+8);
      int ch=Math.Max(filterH,pref.Height);
      int cx=pad,cy=10;
      if(runeType!=null){cx=runeType.Right+gap;cy=runeType.Top;}
      if(cx+cw>maxRight){cx=pad;if(runeType!=null)cy=runeType.Bottom+gap;}
      counters.AutoSize=false;
      counters.SetBounds(cx,cy,cw,ch);
      if(!toolbarLayoutBusy){
        int need=Math.Max(52,Math.Max(runeType!=null?runeType.Bottom:0,counters.Bottom)+10);
        if(Math.Abs(filterBar.Height-need)>2)filterBar.Height=need;
      }
    }
    void LayoutToolbar(){
      if(toolbarLayoutBusy||potButton==null||filterBar==null)return;
      toolbarLayoutBusy=true;
      try{
        ApplyNavChrome();
        CompactNavChrome();
        PlaceLangCombo();
        int pad=12,gap=8,filterH=32;
        int avail=filterBar.ClientSize.Width;
        if(avail<200)avail=Math.Max(ClientSize.Width-(navPinned?NavFullW:NavRailW),600);
        int reserve=cardModeButton==null?0:100;
        int maxRight=Math.Max(280,avail-pad-reserve);
        int y=10;
        if(search!=null){
          int comboBlock=150*5+gap*4;
          int remain=maxRight-pad-comboBlock-gap-340;
          search.Width=Math.Max(140,Math.Min(220,remain>0?remain:160));
          search.Height=filterH;search.Location=new Point(pad,y);
        }
        y=FlowToolbar(new Control[]{search,set,slot,action,build,runeType},pad,y,gap,maxRight,filterH);
        PlaceFilterCounters();
        if(counters!=null&&counters.Bottom>y)y=counters.Bottom;
        RefreshSearchHint();
        int need=y+10;if(need<52)need=52;
        if(Math.Abs(filterBar.Height-need)>2)filterBar.Height=need;
        int nw=Math.Max(200,NavFullW-16);
        Button[] nav={importButton,potButton,obtButton,improveButton,reevalButton,refinementButton,presetButton,coefficientButton,autoKeepButton,autoReevalButton,quotaButton,spdRankButton,moyButton,skillButton,rtaButton,pvpButton,cairosButton,codesButton,retentionButton,updateButton};
        for(int i=0;i<nav.Length;i++)if(nav[i]!=null)nav[i].Width=nw;
        Label[] secs={navSortLbl,navToolsLbl,navAppLbl,navKeepLbl};
        for(int i=0;i<secs.Length;i++)if(secs[i]!=null)secs[i].Width=nw-4;
        PlaceNavBadges();
        FitNavButtonText();
        PaintNavSelection();
      }finally{toolbarLayoutBusy=false;}
    }
    void RefreshFilterLabels(){
      if(all.Count>0){FillFilters();return;}
      ReplaceFirst(set,Loc.T("filter_all_sets"));ReplaceFirst(slot,Loc.T("filter_all_slots"));ReplaceFirst(action,Loc.T("filter_all_actions"));ReplaceFirst(build,Loc.T("filter_all_presets"));
      int typeIdx=runeType.SelectedIndex;runeType.Items.Clear();runeType.Items.Add(Loc.T("filter_all_runes"));runeType.Items.Add(Loc.T("filter_normal"));runeType.Items.Add(Loc.T("filter_ancient"));runeType.Items.Add(Loc.T("filter_decks"));runeType.SelectedIndex=Math.Max(0,Math.Min(3,typeIdx));
    }
    void ReplaceFirst(ComboBox c,string first){if(c.Items.Count==0){c.Items.Add(first);c.SelectedIndex=0;return;}c.Items[0]=first;}
    void ApplyColumnHeaders(){if(grid.Columns.Count<12)return;if(grid.Columns.Contains("GameSpot"))grid.Columns["GameSpot"].HeaderText=Loc.T("col_game");grid.Columns["Rune"].HeaderText=Loc.T("col_rune");grid.Columns["MainDisplay"].HeaderText=Loc.T("col_main");grid.Columns["Innate"].HeaderText=Loc.T("col_innate");grid.Columns["InnateValueText"].HeaderText=Loc.T("col_innate_val");grid.Columns["Stat1"].HeaderText=Loc.T("col_stat1");grid.Columns["Stat2"].HeaderText=Loc.T("col_stat2");grid.Columns["Stat3"].HeaderText=Loc.T("col_stat3");grid.Columns["Stat4"].HeaderText=Loc.T("col_stat4");grid.Columns["Action"].HeaderText=Loc.T("col_action");ConfigureGridForView();}
    // w = largeur MINIMALE (0 = aucune). AutoSize ajuste la largeur reelle au texte
    // + Padding ; MinimumSize.Height=32 garde toutes les lignes alignees (le texte
    // seul sur une police 9pt tient toujours sous 32, donc la hauteur ne bouge pas).
    Button Button(string text,int x,int y,int w,Color c){return Button(text,x,y,w,c,32);}
    // Surcharge avec hauteur explicite : lignes 1/2 (h=42) agrandies pour que les
    // badges rond/icone dedans deviennent plus lisibles ; police plus grande avec.
    // Style "fantome" (idee de Jeremy) : plus de fond de couleur pleine — fond sombre
    // du bandeau + contour colore (c) repris des couleurs de rarete des runes, avec
    // une legere surbrillance teintee au survol/clic.
    Button Button(string text,int x,int y,int w,Color c,int h){var b=new Button{Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(w,h),Padding=new Padding(16,0,16,0),Location=new Point(x,y),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(22,34,50),ForeColor=Color.Gainsboro,Font=new Font("Segoe UI Semibold",h>=40?10.5f:9f),Cursor=Cursors.Hand,TextAlign=ContentAlignment.MiddleCenter};b.FlatAppearance.BorderSize=2;b.FlatAppearance.BorderColor=c;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(55,c.R,c.G,c.B);b.FlatAppearance.MouseDownBackColor=Color.FromArgb(90,c.R,c.G,c.B);return b;}
    void ShowRtaAdvisor(){if(ToggleOffTool(rtaButton))return;if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){MessageBox.Show(Loc.T("import_first"),Loc.T("rta_title"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog)){MessageBox.Show(Loc.T("catalog_missing"),Loc.T("rta_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);return;}OpenToolFrom(rtaButton,new RtaAdvisorForm(currentFile,catalog,Icon),1280,true);}
    void ShowPvpTeams(){if(ToggleOffTool(pvpButton))return;if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){MessageBox.Show(Loc.T("import_first"),Loc.T("pvp_title"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog)){MessageBox.Show(Loc.T("catalog_missing"),Loc.T("pvp_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);return;}OpenToolFrom(pvpButton,new PvpTeamsForm(currentFile,catalog,Icon),1280,true);}
    void ShowCairosTeams(){if(ToggleOffTool(cairosButton))return;if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){MessageBox.Show(Loc.T("import_first"),Loc.T("cairos_title"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog)){MessageBox.Show(Loc.T("catalog_missing"),Loc.T("cairos_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);return;}OpenToolFrom(cairosButton,new CairosTeamsForm(currentFile,catalog,Icon),1100,true);}
    DataGridView moyGrid; Dictionary<long,string> moyReasonById;
    void ShowKeepAverage(){if(ToggleOffTool(moyButton))return;if(all==null||all.Count==0){MessageBox.Show(Loc.T("import_first"),Loc.T("moy_title"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}OpenToolFrom(moyButton,new KeepAverageForm(all,Icon,BindMoyRunes,delegate{moyGrid=null;moyReasonById=null;},GetSetIcon),980,true);}
    void BindMoyRunes(DataGridView view,List<RuneRow> rows,List<string> reasons){
      if(view==null||view.IsDisposed)return;
      moyGrid=view;
      moyReasonById=new Dictionary<long,string>();
      if(rows==null)rows=new List<RuneRow>();
      if(reasons==null)reasons=new List<string>();
      for(int i=0;i<rows.Count&&i<reasons.Count;i++)if(rows[i]!=null&&!moyReasonById.ContainsKey(rows[i].Id))moyReasonById[rows[i].Id]=reasons[i]??"";
      if(view.Columns.Count==0){
        view.BackgroundColor=Grid;view.BorderStyle=BorderStyle.None;view.GridColor=Color.Black;view.CellBorderStyle=DataGridViewCellBorderStyle.Single;view.RowHeadersVisible=false;view.AllowUserToAddRows=false;view.AllowUserToDeleteRows=false;view.ReadOnly=true;view.MultiSelect=false;view.SelectionMode=DataGridViewSelectionMode.CellSelect;view.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;view.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;view.AutoGenerateColumns=false;view.RowTemplate.Height=56;view.EnableHeadersVisualStyles=false;view.ColumnHeadersHeight=44;view.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;view.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",12),SelectionBackColor=Teal};view.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Grid,ForeColor=Color.White,Font=new Font("Segoe UI",12),SelectionBackColor=Color.FromArgb(26,70,83),SelectionForeColor=Color.White,Padding=new Padding(2,0,2,0)};
        string[] names={Loc.T("col_rune"),Loc.T("col_main"),Loc.T("col_innate"),Loc.T("col_innate_val"),Loc.T("col_stat1"),Loc.T("col_stat2"),Loc.T("col_stat3"),Loc.T("col_stat4"),Loc.T("col_potential")};
        string[] props={"Rune","MainDisplay","Innate","InnateValueText","Stat1","Stat2","Stat3","Stat4","Potential"};
        for(int i=0;i<names.Length;i++)view.Columns.Add(new DataGridViewTextBoxColumn{Name=props[i],HeaderText=names[i],DataPropertyName=props[i],SortMode=DataGridViewColumnSortMode.NotSortable});
        view.Columns["Potential"].DefaultCellStyle.Format="0.000";
        view.Columns.Add(new DataGridViewTextBoxColumn{Name="MoyReason",HeaderText=Loc.T("moy_reason"),SortMode=DataGridViewColumnSortMode.NotSortable,Width=120});
        view.CellFormatting+=FormatCell;view.CellPainting+=PaintCraftBorder;
        view.CellToolTipTextNeeded+=(s,e)=>{if(e.RowIndex<0)return;var tip=view.Rows[e.RowIndex].DataBoundItem as RuneRow;if(tip!=null&&e.ColumnIndex>=0&&e.ColumnIndex<view.Columns.Count&&view.Columns[e.ColumnIndex].Name=="Rune")e.ToolTipText=tip.Rune;};
        view.Resize+=(s,e)=>{if(!view.IsDisposed)FitMoyColumns(view);};
      }
      view.RowTemplate.Height=56;view.DataSource=null;view.DataSource=rows;
      for(int i=0;i<view.Rows.Count;i++)if(view.Rows[i].Height!=56)view.Rows[i].Height=56;
      if(view.IsHandleCreated)view.BeginInvoke((Action)delegate{if(!view.IsDisposed)FitMoyColumns(view);});else FitMoyColumns(view);
    }
    void PaintMoyReason(DataGridViewCellPaintingEventArgs e,RuneRow r){
      e.Paint(e.CellBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border|DataGridViewPaintParts.SelectionBackground);
      string text="";if(r!=null&&moyReasonById!=null&&moyReasonById.ContainsKey(r.Id))text=moyReasonById[r.Id];
      Color color=(e.State&DataGridViewElementStates.Selected)!=0?e.CellStyle.SelectionForeColor:e.CellStyle.ForeColor;
      Font font=e.CellStyle.Font??grid.Font;
      var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.Left;
      TextRenderer.DrawText(e.Graphics,text,font,new Rectangle(e.CellBounds.X+6,e.CellBounds.Y,Math.Max(1,e.CellBounds.Width-10),e.CellBounds.Height),color,flags);
      e.Handled=true;
    }
    void FitMoyColumns(DataGridView view){
      if(view==null||view.IsDisposed||view.Columns.Count<10||!view.Visible||view.ClientSize.Width<80)return;
      int[] caps={90,145,105,100,245,245,245,245,125};
      int vis=0;try{vis=view.DisplayedRowCount(false);}catch{}
      int limit=Math.Min(view.Rows.Count,Math.Max(36,vis+12));
      Font body=view.DefaultCellStyle.Font,head=view.ColumnHeadersDefaultCellStyle.Font;
      for(int c=0;c<9;c++){
        view.Columns[c].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;
        if(c==0){view.Columns[c].Width=90;continue;}
        int w=TextRenderer.MeasureText(view.Columns[c].HeaderText,head).Width+18;
        for(int r=0;r<limit;r++){object v=view.Rows[r].Cells[c].Value;if(v!=null)w=Math.Max(w,TextRenderer.MeasureText(Convert.ToString(v),body).Width+12);}
        view.Columns[c].Width=Math.Min(caps[c],Math.Max(62,w));
      }
      int reasonW=TextRenderer.MeasureText(view.Columns[9].HeaderText,head).Width+16;
      if(moyReasonById!=null)foreach(var kv in moyReasonById){int w=TextRenderer.MeasureText(kv.Value,body).Width+16;if(w>reasonW)reasonW=w;}
      if(reasonW<88)reasonW=88;if(reasonW>188)reasonW=188;
      view.Columns[9].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;view.Columns[9].Width=reasonW;
      int total=0;for(int c=0;c<view.Columns.Count;c++)total+=view.Columns[c].Width;
      int spare=view.ClientSize.Width-4-total;
      if(spare>0){int[] grow={4,5,6,7};int each=spare/grow.Length;foreach(int c in grow)view.Columns[c].Width+=each;}
    }
    void StartGameCodesRefresh(){
      if(codesRefreshBusy)return;
      codesRefreshBusy=true;
      System.Threading.ThreadPool.QueueUserWorkItem(_=>{
        SwGameCodesRefresh result=null;Exception err=null;
        try{result=SwGameCodes.Refresh();}catch(Exception ex){err=ex;}
        if(!(IsHandleCreated&&!IsDisposed)){codesRefreshBusy=false;return;}
        BeginInvoke((MethodInvoker)delegate{
          codesRefreshBusy=false;
          if(IsDisposed)return;
          RefreshCodesBadge();
          if(err!=null)status.Text=Loc.T("codes_fail",err.Message);
          else if(result!=null&&(result.Added>0||result.Removed>0))status.Text=Loc.T("codes_status",result.Codes.Count,result.Added,result.Removed);
          if(codesWindowFill!=null)codesWindowFill();
        });
      });
    }
    void RefreshCodesBadge(){SetCountAlert(codesButton,codesBadge,SwGameCodes.UnusedCount());}
    void ShowGameCodes(){
      if(ToggleOffTool(codesButton))return;
      var f=new Form{Text=Loc.T("codes_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(980,580),MinimumSize=new Size(860,420),StartPosition=FormStartPosition.CenterParent};
      var head=new Panel{Dock=DockStyle.Top,Height=50,BackColor=Panel};
      var src=new Label{Text=Loc.T("codes_src"),AutoSize=true,ForeColor=Color.Silver,Cursor=Cursors.Hand};
      src.Click+=(s,e)=>{try{Process.Start(SwGameCodes.PageUrl);}catch{}};
      var showUsed=new CheckBox{Text=Loc.T("codes_show_used"),AutoSize=true,ForeColor=Color.Gainsboro,BackColor=Panel};
      head.Controls.Add(src);head.Controls.Add(showUsed);
      head.Resize+=(s,e)=>{src.Location=new Point(18,(head.Height-src.Height)/2);showUsed.Location=new Point(Math.Max(src.Right+16,head.ClientSize.Width-showUsed.Width-18),(head.Height-showUsed.Height)/2);};
      var body=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=Bg,Padding=new Padding(16,12,8,16)};
      var note=new Label{Text=Loc.T("codes_load"),AutoSize=true,Margin=new Padding(8,24,8,8),ForeColor=Color.Silver,Font=new Font("Segoe UI",11)};
      f.Controls.Add(body);f.Controls.Add(head);
      Action sizeCards=delegate{
        int w=Math.Max(780,body.ClientSize.Width-8);
        foreach(Control c in body.Controls)if(c.Tag as string=="code-row")c.Width=w;
      };
      body.Resize+=(s,e)=>sizeCards();
      Action fill=null;
      fill=delegate{
        body.SuspendLayout();
        body.Controls.Clear();
        var list=SwGameCodes.LastFetch??new List<SwGameCode>();
        var visible=new List<SwGameCode>();
        foreach(var c in list)if(c!=null&&(showUsed.Checked||!SwGameCodes.IsUsed(c.Code)))visible.Add(c);
        if(visible.Count==0){
          body.Controls.Add(new Label{Text=Loc.T("codes_empty"),AutoSize=true,Margin=new Padding(8,24,8,8),ForeColor=Color.Silver,Font=new Font("Segoe UI",11)});
          body.ResumeLayout();return;
        }
        int cardW=Math.Max(780,body.ClientSize.Width-8);
        foreach(var code in visible){
          string captured=code.Code;bool used=SwGameCodes.IsUsed(captured);
          var card=new Panel{Tag="code-row",Height=112,Width=cardW,Margin=new Padding(0,0,0,10),BackColor=used?Color.FromArgb(16,22,30):Color.FromArgb(14,26,40)};
          var accent=new Panel{Dock=DockStyle.Left,Width=4,BackColor=used?Color.FromArgb(70,82,96):Cyan};
          var actions=new Panel{Dock=DockStyle.Right,Width=188,BackColor=Color.Transparent};
          var left=new Panel{Dock=DockStyle.Left,Width=268,BackColor=Color.Transparent};
          var mid=new Panel{Dock=DockStyle.Fill,BackColor=Color.Transparent};
          var copy=Button(captured,16,18,236,Cyan,44);copy.AutoSize=false;copy.Size=new Size(236,44);copy.Font=new Font("Segoe UI Semibold",11);
          var copyTip=new ToolTip();copyTip.SetToolTip(copy,Loc.T("codes_copy"));
          copy.Click+=(s,e)=>{try{Clipboard.SetText(captured);status.Text=Loc.T("codes_copied",captured);}catch{}};
          var date=new Label{Text=code.Added??"",AutoSize=true,Location=new Point(16,70),ForeColor=Color.FromArgb(160,176,192),Font=new Font("Segoe UI",8.5f)};
          left.Controls.Add(copy);left.Controls.Add(date);
          var rewards=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,Padding=new Padding(8,18,8,8),BackColor=Color.Transparent};
          foreach(var rw in code.Rewards){
            string qty=(rw.Qty??"").Trim();
            if(qty.StartsWith("x",StringComparison.OrdinalIgnoreCase))qty=qty.Substring(1).Trim();
            var chip=new Panel{Height=72,Width=132,Margin=new Padding(4,0,10,0),BackColor=Color.FromArgb(20,34,50)};
            var pic=new PictureBox{Size=new Size(36,36),Location=new Point(10,18),SizeMode=PictureBoxSizeMode.Zoom,Image=rw.Icon};
            var name=new Label{Text=rw.Name??"",AutoSize=true,Location=new Point(52,14),ForeColor=Color.FromArgb(170,186,200),Font=new Font("Segoe UI",8.5f)};
            var amount=new Label{Text="× "+qty,AutoSize=true,Location=new Point(52,36),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",12)};
            var tip=new ToolTip();tip.SetToolTip(chip,(rw.Name??"")+"  × "+qty);tip.SetToolTip(pic,(rw.Name??"")+"  × "+qty);
            chip.Controls.Add(pic);chip.Controls.Add(name);chip.Controls.Add(amount);
            int need=Math.Max(name.PreferredWidth,amount.PreferredWidth)+64;
            chip.Width=Math.Max(126,need);
            rewards.Controls.Add(chip);
          }
          var hive=Button(Loc.T("codes_hive"),0,0,0,Color.FromArgb(70,118,176),34);
          string hiveUrl=code.HiveUrl;
          hive.Click+=(s,e)=>{try{if(!string.IsNullOrEmpty(hiveUrl))Process.Start(hiveUrl);}catch{}};
          var hide=Button(used?Loc.T("codes_restore"):Loc.T("codes_used"),0,0,0,used?Color.FromArgb(70,140,110):Color.FromArgb(176,72,72),34);
          bool capturedUsed=used;
          hide.Click+=(s,e)=>{SwGameCodes.MarkUsed(captured,!capturedUsed);RefreshCodesBadge();fill();};
          actions.Width=Math.Max(176,Math.Max(hive.PreferredSize.Width,hide.PreferredSize.Width)+24);
          Action placeActions=delegate{
            int pad=10;
            hive.Left=Math.Max(pad,actions.Width-hive.Width-pad);
            hide.Left=Math.Max(pad,actions.Width-hide.Width-pad);
            hive.Top=20;hide.Top=hive.Bottom+8;
          };
          actions.Resize+=(s,e)=>placeActions();
          actions.Controls.Add(hive);actions.Controls.Add(hide);placeActions();
          card.Controls.Add(mid);card.Controls.Add(left);card.Controls.Add(actions);card.Controls.Add(accent);
          mid.Controls.Add(rewards);
          body.Controls.Add(card);
        }
        body.ResumeLayout(true);
        sizeCards();
      };
      showUsed.CheckedChanged+=(s,e)=>fill();
      codesWindowFill=fill;
      f.FormClosed+=(s,e)=>{if(codesWindowFill==fill)codesWindowFill=null;};
      f.Shown+=(s,e)=>{
        head.PerformLayout();
        if(SwGameCodes.LastFetch!=null)fill();
        else body.Controls.Add(note);
        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
          SwGameCodesRefresh result=null;Exception err=null;
          try{result=SwGameCodes.Refresh();}catch(Exception ex){err=ex;}
          if(f.IsDisposed)return;
          f.BeginInvoke((MethodInvoker)delegate{
            if(f.IsDisposed)return;
            RefreshCodesBadge();
            if(err!=null){
              body.Controls.Clear();
              body.Controls.Add(new Label{Text=Loc.T("codes_fail",err.Message),AutoSize=true,MaximumSize=new Size(820,0),Margin=new Padding(8,24,8,8),ForeColor=Color.FromArgb(255,140,130)});
            }else{
              if(result!=null)status.Text=Loc.T("codes_status",result.Codes.Count,result.Added,result.Removed);
              fill();
            }
          });
        });
      };
      OpenToolFrom(codesButton,f,920,false);
    }
    void RefreshRtaSavedStatus(string jsonPath){if(rtaButton==null)return;int saved=RtaTargetEditor.SavedProfileCount();if(saved==0){rtaButton.Text=Loc.T("rta");return;}int runeUp=RtaTargetEditor.CountSavedRuneImprovements(jsonPath),artifactUp=RtaTargetEditor.CountSavedArtifactImprovements(jsonPath);rtaButton.Text="RTA "+saved+" • R↑"+runeUp+" A↑"+artifactUp;}
    // Badges agrandis avec les boutons (h=42) : rond 30->40, icone-rond 26->34,
    // pilule refinement 42x26->55x34, police proportionnelle a la taille (au lieu
    // des tailles fixes de l'ancien petit format).
    // Police alignee sur celle des boutons (Segoe UI Semibold) au lieu de Segoe UI
    // normal — le cadre doit avoir l'air de faire partie du bouton, pas d'etre colle dessus.
    void ConfigureCountBadge(CountBadge badge,int x,int y,Color color){
      badge.UseNewTag=true;
      if(CountBadge.NewIcon==null){
        string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","new-tag.png");
        try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read))using(var img=Image.FromStream(fs))CountBadge.NewIcon=HighQualityScale(img,60,30);}}catch{}
      }
      badge.SetBounds(x,y,60,30);badge.Text="0";badge.BadgeColor=color;badge.Visible=false;badge.Invalidate();
    }
    void ConfigureReappBadge(IconBadge badge,int x,int y,string imageName,string tip){badge.SetBounds(x,y,70,32);badge.Text="x0";badge.BadgeColor=Teal;badge.WideLayout=true;badge.ContentAlignRight=(badge==reappNormalBadge);badge.Font=new Font("Segoe UI Semibold",8.5f,FontStyle.Bold);string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets",imageName);try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read)){using(var img=Image.FromStream(fs))badge.IconImage=HighQualityScale(img,28,28);}}}catch{}if(badge==reappNormalBadge)reappNormalTip.SetToolTip(badge,tip);else reappAncientTip.SetToolTip(badge,tip);}
    // Meme style rond que les pierres reeval (icone + "xN" en chip dessous), plus
    // la pilule large d'avant.
    void ConfigureRefinementBadge(IconBadge badge,int x,int y){badge.SetBounds(x,y,64,32);badge.Text="x0";badge.BadgeColor=Teal;badge.WideLayout=true;badge.ContentAlignRight=true;badge.Font=new Font("Segoe UI Semibold",8.5f,FontStyle.Bold);string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","refinement-stone.png");try{if(File.Exists(p)){using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read)){using(var img=Image.FromStream(fs))badge.IconImage=HighQualityScale(img,28,28);}}}catch{}refinementTip.SetToolTip(badge,Loc.T("tip_refine"));}
    // Meme fond que les boutons (22,34,50) au lieu du Bg quasi-noir (7,13,22) : les
    // filtres faisaient tache, trop sombres comparé au reste de la barre.
    static readonly Color ComboBg=Color.FromArgb(22,34,50);
    void AddCombo(Control p,ComboBox c,int x,string first){c.SetBounds(x,10,142,32);c.DropDownStyle=ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;c.BackColor=ComboBg;c.ForeColor=Color.White;c.Items.Add(first);c.SelectedIndex=0;c.SelectedIndexChanged+=(s,e)=>{if(fillingFilters){filterRefreshWanted=true;return;}RefreshGrid();};p.Controls.Add(c);}
    // FillFilters vide puis remplit 5 listes : chaque changement d'index relancait RefreshGrid
    // (5 rafraichissements complets de la grille). On les regroupe en un seul a la fin.
    bool fillingFilters,filterRefreshWanted;
    void AddColumns(){string[] names={Loc.T("col_rune"),Loc.T("col_main"),Loc.T("col_innate"),Loc.T("col_innate_val"),Loc.T("col_stat1"),Loc.T("col_stat2"),Loc.T("col_stat3"),Loc.T("col_stat4"),Loc.T("col_action"),Loc.T("col_potential"),Loc.T("col_gem"),Loc.T("col_preset")};string[] props={"Rune","MainDisplay","Innate","InnateValueText","Stat1","Stat2","Stat3","Stat4","Action","Potential","Recommendation","BestBuild"};for(int i=0;i<names.Length;i++)grid.Columns.Add(new DataGridViewTextBoxColumn{Name=props[i],HeaderText=names[i],DataPropertyName=props[i],SortMode=DataGridViewColumnSortMode.NotSortable});grid.Columns.Insert(0,new DataGridViewTextBoxColumn{Name="GameSpot",HeaderText=Loc.T("col_game"),DataPropertyName="GameSpot",SortMode=DataGridViewColumnSortMode.NotSortable});grid.Columns["Potential"].DefaultCellStyle.Format="0.000";}
    string DefaultExportFolder(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Summoners War Exporter Files");}
    string ActiveExportFolder(){if(!string.IsNullOrWhiteSpace(currentFile)){string folder=Path.GetDirectoryName(currentFile);if(!string.IsNullOrWhiteSpace(folder)&&Directory.Exists(folder))return folder;}return DefaultExportFolder();}
    IEnumerable<string> ExportFolderCandidates(){
      var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      Action<string> add=p=>{
        if(string.IsNullOrWhiteSpace(p))return;
        try{p=Path.GetFullPath(p);}catch{return;}
        seen.Add(p);
      };
      if(!string.IsNullOrWhiteSpace(currentFile))add(Path.GetDirectoryName(currentFile));
      string name="Summoners War Exporter Files";
      string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
      add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),name));
      add(Path.Combine(user,"Desktop",name));
      add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),name));
      try{
        foreach(string dir in Directory.GetDirectories(user,"OneDrive*")){
          add(Path.Combine(dir,"Desktop",name));
          add(Path.Combine(dir,name));
        }
      }catch{}
      add(SwexConfiguredFolder());
      return seen;
    }
    string SwexConfiguredFolder(){
      try{
        string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Summoners War Exporter","storage","Config.json");
        if(!File.Exists(cfg))return "";
        var root=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.DeserializeObject(File.ReadAllText(cfg)) as Dictionary<string,object>;
        object app;if(root==null||!root.TryGetValue("App",out app))return "";
        var settings=app as Dictionary<string,object>;object path;
        if(settings==null||!settings.TryGetValue("filesPath",out path))return "";
        return Convert.ToString(path)??"";
      }catch{return "";}
    }
    string FindFullLog(){
      string best=null;DateTime bestTime=DateTime.MinValue;
      foreach(string folder in ExportFolderCandidates()){
        if(!Directory.Exists(folder))continue;
        string p=Path.Combine(folder,"full_log.txt");
        if(!File.Exists(p))continue;
        DateTime t=File.GetLastWriteTimeUtc(p);
        if(best==null||t>bestTime){best=p;bestTime=t;}
      }
      return best??"";
    }
    void ChooseFile(){using(var d=new OpenFileDialog{Filter=Loc.T("filter_json"),Title=Loc.T("open_json")})if(d.ShowDialog()==DialogResult.OK){LoadFile(d.FileName,false);StartJsonWatcher();StartLiveLog();}}
    string ReadLastJsonPath(){
      try{
        if(!File.Exists(LastJsonPath))return "";
        string p=File.ReadAllText(LastJsonPath).Trim();
        return p.Length>0&&File.Exists(p)?p:"";
      }catch{return "";}
    }
    void RememberJson(string path){
      if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))return;
      try{
        string snap=SnapshotJsonPath;
        if(path.Equals(snap,StringComparison.OrdinalIgnoreCase))return;
        File.WriteAllText(LastJsonPath,path);
        File.Copy(path,snap,true);
        var fi=new FileInfo(path);
        File.WriteAllText(LastJsonMetaPath,fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)+"\t"+fi.Length.ToString(CultureInfo.InvariantCulture));
      }catch{}
    }
    bool JsonUnchangedSinceLastLoad(string path){
      try{
        if(string.IsNullOrWhiteSpace(path)||!File.Exists(path)||!File.Exists(LastJsonMetaPath))return false;
        string[] p=File.ReadAllText(LastJsonMetaPath).Trim().Split('\t');
        long ticks,len;
        if(p.Length<2||!long.TryParse(p[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out ticks)||!long.TryParse(p[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out len))return false;
        var fi=new FileInfo(path);
        return fi.LastWriteTimeUtc.Ticks==ticks&&fi.Length==len;
      }catch{return false;}
    }
    bool IsSnapshotJson(string path){
      return !string.IsNullOrWhiteSpace(path)&&path.Equals(SnapshotJsonPath,StringComparison.OrdinalIgnoreCase);
    }
    bool IsIgnoredJson(string path){
      if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||IsSnapshotJson(path))return true;
      string name=Path.GetFileName(path);
      return name.Equals("Artifact_Manager_Data.json",StringComparison.OrdinalIgnoreCase);
    }
    void TryAutoLoad(){
      try{
        FileInfo best=null;
        Action<string> consider=p=>{
          if(string.IsNullOrWhiteSpace(p)||!File.Exists(p)||IsIgnoredJson(p))return;
          var f=new FileInfo(p);
          if(f.Length<=100000)return;
          if(best==null||f.LastWriteTimeUtc>best.LastWriteTimeUtc)best=f;
        };
        consider(ReadLastJsonPath());
        foreach(string folder in ExportFolderCandidates()){
          if(!Directory.Exists(folder))continue;
          var f=new DirectoryInfo(folder).GetFiles("*.json").Where(x=>x.Length>100000).OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
          if(f!=null)consider(f.FullName);
        }
        if(best==null){
          string snap=SnapshotJsonPath;
          if(File.Exists(snap)&&new FileInfo(snap).Length>100000)best=new FileInfo(snap);
        }
        if(best!=null)LoadFile(best.FullName,JsonUnchangedSinceLastLoad(best.FullName));
      }catch{}
    }
    void StopJsonWatchers(){
      foreach(var w in jsonWatchers){
        try{w.EnableRaisingEvents=false;w.Created-=JsonDetected;w.Changed-=JsonDetected;w.Dispose();}catch{}
      }
      jsonWatchers.Clear();
    }
    void WatchJsonFolder(string folder){
      if(string.IsNullOrWhiteSpace(folder)||!Directory.Exists(folder))return;
      foreach(var w in jsonWatchers)if(string.Equals(w.Path,folder,StringComparison.OrdinalIgnoreCase))return;
      var watcher=new FileSystemWatcher(folder,"*.json");
      watcher.InternalBufferSize=65536;
      watcher.NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.CreationTime|NotifyFilters.Size;
      watcher.Created+=JsonDetected;watcher.Changed+=JsonDetected;watcher.Renamed+=(s,e)=>QueueJson(e.FullPath);
      watcher.EnableRaisingEvents=true;
      jsonWatchers.Add(watcher);
    }
    void StartJsonWatcher(){
      StopJsonWatchers();
      WatchJsonFolder(DefaultExportFolder());
      string last=ReadLastJsonPath();
      if(last.Length>0)WatchJsonFolder(Path.GetDirectoryName(last));
      if(!string.IsNullOrWhiteSpace(currentFile))WatchJsonFolder(Path.GetDirectoryName(currentFile));
      jsonPollTimer.Stop();jsonPollTimer.Start();
      if(jsonWatchers.Count>0)status.Text=(status.Text.Length>0?status.Text+"  •  ":"")+Loc.T("status_json_watch");
    }
    void JsonDetected(object sender,FileSystemEventArgs e){QueueJson(e.FullPath);}
    // liveSavedEvents (donc gameOrder/les 3 vraies teams World Boss) est en memoire pure et
    // repart a zero a chaque lancement de l'appli : sans combat World Boss REFAIT pendant
    // que l'appli tourne, "MODE VERIF - EQUIP. REEL" retombe sur le plan sauvegarde, qui
    // peut avoir derive au fil des recalculs de formule (le module recommande d'autres
    // monstres et ca finit par remplacer les vrais). On persiste donc sur disque les 3
    // dernieres compositions REELLEMENT vues (BattleWorldBossStart_v2), separement du
    // plan, pour les recharger immediatement au demarrage.
    string WorldBossRealOrderPath(){return Path.Combine(WorldBossDataFolder(),"worldboss-real-order.txt");}
    void LoadWorldBossRealOrder(){try{string path=WorldBossRealOrderPath();if(!File.Exists(path))return;var lines=File.ReadAllLines(path).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).ToList();if(lines.Count==60)WorldBossOptimizer.RealOrderNames=lines;}catch{}}
    void SaveWorldBossRealOrder(List<string> names){try{string path=WorldBossRealOrderPath();Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllLines(path,names);}catch{}}
    // Petite boite de dialogue "coller du texte" maison (WinForms n'a pas d'InputBox
    // multiligne integre). Retourne null si Annuler, sinon le texte tape/colle.
    string PromptMultilineText(string prompt,string initial,Form owner){
      using(var dlg=new Form{Text=Loc.L("Coller l'ordre réel","Paste the real order"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(640,540),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false}){
        var label=new Label{Text=prompt,Dock=DockStyle.Top,Height=76,Padding=new Padding(10,8,10,4),ForeColor=Color.Silver,Font=new Font("Segoe UI",9)};
        var box=new TextBox{Multiline=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=initial,BackColor=Color.FromArgb(30,40,50),ForeColor=Color.White,Font=new Font("Segoe UI",10)};
        var buttons=new Panel{Dock=DockStyle.Bottom,Height=48};
        var ok=Button("OK",dlg.ClientSize.Width-220,8,90,Color.FromArgb(53,94,116));ok.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        var cancel=Button(Loc.L("Annuler","Cancel"),dlg.ClientSize.Width-120,8,100,Color.FromArgb(90,90,90));cancel.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        bool okClicked=false;
        ok.Click+=(s,e)=>{okClicked=true;dlg.Close();};
        cancel.Click+=(s,e)=>{dlg.Close();};
        buttons.Controls.Add(ok);buttons.Controls.Add(cancel);
        dlg.Controls.Add(box);dlg.Controls.Add(buttons);dlg.Controls.Add(label);
        dlg.ShowDialog(owner);
        return okClicked?box.Text:null;
      }
    }
    string WorldBossOrderEventsPath(){return Path.Combine(WorldBossDataFolder(),"worldboss-order-events.jsonl");}
    void LoadWorldBossOrderEvents(){try{string path=WorldBossOrderEventsPath();if(!File.Exists(path))return;foreach(string line in File.ReadAllLines(path))if(!string.IsNullOrWhiteSpace(line))liveSavedEvents.Add(line);}catch{}}
    void SaveWorldBossOrderEvent(string line){try{string path=WorldBossOrderEventsPath();Directory.CreateDirectory(Path.GetDirectoryName(path));var kept=new List<string>();if(File.Exists(path))kept.AddRange(File.ReadAllLines(path).Where(x=>!string.IsNullOrWhiteSpace(x)));kept.Add(line);while(kept.Count>3)kept.RemoveAt(0);File.WriteAllLines(path,kept);}catch{}}
    void StartLiveLog(){
      WriteSwexGuides();
      liveLogTimer.Stop();
      liveLogPath="";
      liveLogOffset=0;liveLogObservedLength=-1;liveLogStableSince=DateTime.UtcNow;liveLogPending="";
      liveAwaitingResponse=false;liveAwaitingRequest=false;liveRequestCraft=liveRequestEquipment=liveRequestSkill=false;
      ConnectLiveLog(FindFullLog());
      RefreshFullLogWatchers();
      // SWEX peut créer son journal après le démarrage de Rune Manager. Garder
      // la surveillance active permet de détecter ce cas sans redémarrer l'appli.
      liveLogTimer.Start();
    }
    void RefreshFullLogWatchers(){
      foreach(string folder in ExportFolderCandidates()){
        if(string.IsNullOrWhiteSpace(folder)||!Directory.Exists(folder))continue;
        bool already=false;
        foreach(var w in logWatchers)if(string.Equals(w.Path,folder,StringComparison.OrdinalIgnoreCase)&&string.Equals(w.Filter,"full_log.txt",StringComparison.OrdinalIgnoreCase)){already=true;break;}
        if(already)continue;
        try{
          var watcher=new FileSystemWatcher(folder,"full_log.txt");
          watcher.NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.CreationTime|NotifyFilters.Size;
          FileSystemEventHandler on=(s,e)=>{try{if(IsHandleCreated)BeginInvoke(new Action(KickLiveLog));}catch{}};
          watcher.Created+=on;watcher.Changed+=on;watcher.Renamed+=(s,e)=>{try{if(IsHandleCreated)BeginInvoke(new Action(KickLiveLog));}catch{}};
          watcher.EnableRaisingEvents=true;
          logWatchers.Add(watcher);
        }catch{}
      }
    }
    void WriteSwexGuides(){
      try{
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        File.WriteAllText(Path.Combine(dir,"LISEZ_MOI_SWEX.txt"),SwexGuideFr,Encoding.UTF8);
        File.WriteAllText(Path.Combine(dir,"README_SWEX.txt"),SwexGuideEn,Encoding.UTF8);
      }catch{}
    }
    const string SwexGuideFr="RÉGLAGES SWEX — RUNE MANAGER\r\n\r\nPlugins\r\n[x] ProfileExport\r\n[x] FullLogger\r\n\r\nProfileExport\r\n[x] Merge sealed monster storage into profile data (Currently not working)\r\n\r\nFullLogger\r\n[ ] Delete log file before quitting app\r\n\r\nfull_log.txt est détecté même s'il apparaît après le lancement de Rune Manager.\r\nPas besoin de redémarrer l'appli.\r\n";
    const string SwexGuideEn="SWEX SETTINGS — RUNE MANAGER\r\n\r\nPlugins\r\n[x] ProfileExport\r\n[x] FullLogger\r\n\r\nProfileExport\r\n[x] Merge sealed monster storage into profile data (Currently not working)\r\n\r\nFullLogger\r\n[ ] Delete log file before quitting app\r\n\r\nfull_log.txt is detected even if it shows up after Rune Manager starts.\r\nNo restart needed.\r\n";
    void ConnectLiveLog(string path){
      if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))return;
      try{
        liveLogPath=path;liveLogOffset=new FileInfo(path).Length;liveLogObservedLength=liveLogOffset;liveLogStableSince=DateTime.UtcNow;liveLogPending="";
        liveAwaitingResponse=false;liveAwaitingRequest=false;liveRequestCraft=liveRequestEquipment=liveRequestSkill=false;
        status.Text=(status.Text.Length>0?status.Text+"  •  ":"")+Loc.T("status_swex_on",Path.GetFileName(Path.GetDirectoryName(path)));
        if(IsHandleCreated)BeginInvoke(new Action(TryShowPendingMailRuneChoice));
      }catch(Exception ex){status.Text=Loc.T("status_swex_fail",ex.Message);}
    }
    // Temps reel : le watcher de full_log.txt relance un minuteur court (LiveQuickMs). On lit
    // des que la taille du fichier n'a pas bouge pendant LiveQuickStableMs (au lieu de 400 ms
    // + attente du minuteur de 500 ms). Les lignes incompletes restent dans liveLogPending,
    // donc lire tot ne perd rien. Le minuteur de 500 ms reste comme filet de securite.
    const int LiveQuickMs=25,LiveQuickStableMs=20,LiveSlowStableMs=150;
    Timer liveQuickTimer;bool liveQuickMode;
    void KickLiveLog(){
      if(liveQuickTimer==null){liveQuickTimer=new Timer{Interval=LiveQuickMs};liveQuickTimer.Tick+=(s,e)=>{liveQuickTimer.Stop();liveQuickMode=true;try{ReadLiveLog();}finally{liveQuickMode=false;}};}
      liveQuickTimer.Stop();liveQuickTimer.Start();
    }
    void ReadLiveLog(){
      if(string.IsNullOrWhiteSpace(liveLogPath)||!File.Exists(liveLogPath)){
        string found=FindFullLog();
        if(found.Length>0){ConnectLiveLog(found);return;}
        RefreshFullLogWatchers();
        if(string.IsNullOrWhiteSpace(liveLogPath))status.Text=Loc.T("status_swex_missing",ActiveExportFolder());
        return;
      }
      try{long observed=new FileInfo(liveLogPath).Length;if(observed!=liveLogObservedLength){liveLogObservedLength=observed;liveLogStableSince=DateTime.UtcNow;if(liveQuickMode)KickLiveLog();return;}if(observed==liveLogOffset)return;if((DateTime.UtcNow-liveLogStableSince).TotalMilliseconds<(liveQuickMode?LiveQuickStableMs:LiveSlowStableMs)){if(liveQuickMode)KickLiveLog();return;}using(var fs=new FileStream(liveLogPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){if(fs.Length<liveLogOffset){liveLogOffset=0;liveLogPending="";liveAwaitingResponse=false;liveAwaitingRequest=false;liveRequestCraft=liveRequestEquipment=liveRequestSkill=false;}if(fs.Length==liveLogOffset)return;fs.Seek(liveLogOffset,SeekOrigin.Begin);using(var sr=new StreamReader(fs,Encoding.UTF8,true,4096,true)){liveLogPending+=sr.ReadToEnd();liveLogOffset=fs.Position;liveLogObservedLength=liveLogOffset;}}ProcessLiveLog();}catch(IOException){}catch(UnauthorizedAccessException){}catch(Exception ex){status.Text=Loc.T("status_swex_read",ex.Message);}
    }
    bool IsWorldBossSkillEvent(string line){if(string.IsNullOrEmpty(line))return false;return line.IndexOf("\"command\":\"UpgradeUnitSkill",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("\"command\":\"PowerupUnit",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("\"command\":\"SacrificeUnit",StringComparison.OrdinalIgnoreCase)>=0;}
    void ProcessLiveLog(){var perfLive=Perf.T("LIVE traitement");bool perfRefreshed=false;try{ProcessLiveLogCore(out perfRefreshed);}finally{perfLive.Dispose();Perf.LiveDone(perfRefreshed);}}
    void ProcessLiveLogCore(out bool perfRefreshed){perfRefreshed=false;
      string normalized=liveLogPending.Replace("\r\n","\n");int lastNewline=normalized.LastIndexOf('\n');if(lastNewline<0)return;string complete=normalized.Substring(0,lastNewline+1);liveLogPending=normalized.Substring(lastNewline+1);string[] lines=complete.Split('\n');var messages=new List<string>();var craftIds=new HashSet<long>();var hammerIds=new List<long>();bool skillChanged=false,equipmentChanged=false;var before=all.ToDictionary(x=>x.Id,x=>Tuple.Create(x.Level,x.Potential));string stockBefore=RuneEngine.StockFingerprint();for(int i=0;i<lines.Length;i++){string line=lines[i].Trim();if(line=="Request:"){liveAwaitingRequest=true;continue;}if(line=="Response:"){liveAwaitingRequest=false;liveAwaitingResponse=true;continue;}if(liveAwaitingRequest&&line.Length>0){liveAwaitingRequest=false;DismissLiveChoice(line);ArtLiveRequest(line);bool worldBossOrder=line.IndexOf("\"command\":\"BattleWorldBossStart_v2\"",StringComparison.OrdinalIgnoreCase)>=0&&line.IndexOf("\"unit_id_list\"",StringComparison.OrdinalIgnoreCase)>=0;liveRequestEquipment=line.IndexOf("\"command\":\"UpdateUnitEquip\"",StringComparison.Ordinal)>=0;liveRequestCraft=line.IndexOf("\"command\":\"AmplifyRune_v2\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"ConvertRune_v2\"",StringComparison.Ordinal)>=0;liveRequestSkill=IsWorldBossSkillEvent(line)||line.IndexOf("\"command\":\"SummonUnit\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"ConvertUnitToStorage\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"getUnitStorageList\"",StringComparison.Ordinal)>=0;int protectedCount=RuneEngine.ApplyLiveDeckProtection(all,line);int markerCount=RuneEngine.ApplyLiveRuneMarker(all,line);if(protectedCount>0)messages.Add(protectedCount+" rune"+(protectedCount>1?"s":"")+Loc.L(" protégée"+(protectedCount>1?"s":"")+" par les decks"," protected by decks"));if(markerCount>0)messages.Add(Loc.L("Marquage de rune mis à jour","Rune marker updated"));if(worldBossOrder){liveSavedEvents.Add(line);while(liveSavedEvents.Count(x=>x.IndexOf("\"command\":\"BattleWorldBossStart_v2\"",StringComparison.OrdinalIgnoreCase)>=0)>3){int old=liveSavedEvents.FindIndex(x=>x.IndexOf("\"command\":\"BattleWorldBossStart_v2\"",StringComparison.OrdinalIgnoreCase)>=0);if(old>=0)liveSavedEvents.RemoveAt(old);else break;}SaveWorldBossOrderEvent(line);messages.Add(Loc.L("Ordre réel du World Boss enregistré","Real World Boss order saved"));if(artifactMode&&artData!=null&&all!=null){try{RefreshWorldBossSaleProtection();ArtifactEngine.Reevaluate(artData);RenderArtifacts();}catch{}}}else if(protectedCount>0||markerCount>0)liveSavedEvents.Add(line);continue;}if(!liveAwaitingResponse||line.Length==0)continue;liveAwaitingResponse=false;DismissLiveChoice(line);ArtLiveResponse(line);bool craft=liveRequestCraft||line.IndexOf("\"command\":\"AmplifyRune_v2\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"ConvertRune_v2\"",StringComparison.Ordinal)>=0;bool equipmentEvent=liveRequestEquipment||line.IndexOf("\"command\":\"UpdateUnitEquip\"",StringComparison.Ordinal)>=0;bool skillEvent=liveRequestSkill||IsWorldBossSkillEvent(line)||line.IndexOf("\"command\":\"SummonUnit\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"ConvertUnitToStorage\"",StringComparison.Ordinal)>=0||line.IndexOf("\"command\":\"getUnitStorageList\"",StringComparison.Ordinal)>=0;liveRequestCraft=liveRequestEquipment=liveRequestSkill=false;try{var refinementComparison=RuneEngine.CompareRefinement(all,line);if(refinementComparison!=null){ShowRefinementDecision(refinementComparison);messages.Add(Loc.L("Comparaison de raffinage calculée","Refinement comparison computed"));}var comparison=RuneEngine.CompareReappraisal(all,line);if(comparison!=null){ShowReappraisalDecision(comparison);messages.Add(Loc.L("Comparaison de réévaluation calculée","Reappraisal comparison computed"));}int markerCount=RuneEngine.ApplyLiveRuneMarker(all,line);LiveCloseChecks(line);var mistaken=RuneEngine.MistakenSales(all,line);string message=RuneEngine.ApplyLiveEvent(all,line);if(mistaken.Count>0)ShowMistakenSale(mistaken);if(line.IndexOf("\"command\":\"UpgradeRuneList\"",StringComparison.Ordinal)>=0)hammerIds.AddRange(RuneEngine.HammerRuneIds(line));if(markerCount>0)messages.Add(Loc.L("Marquage de rune confirmé","Rune marker confirmed"));if(message.Length>0)messages.Add(message);if(skillEvent)skillChanged=true;if(equipmentEvent)equipmentChanged=true;if(markerCount>0||message.Length>0||skillEvent||equipmentEvent){if(line.IndexOf("\"command\":\"HubUserLogin\"",StringComparison.OrdinalIgnoreCase)<0&&line.IndexOf("\"command\":\"GuestLogin\"",StringComparison.OrdinalIgnoreCase)<0)liveSavedEvents.Add(line);if(craft){long id=RuneEngine.LiveRuneId(line);if(id>0)craftIds.Add(id);}}}catch{}}
      bool stockChanged=RuneEngine.StockFingerprint()!=stockBefore;if(messages.Count==0&&!skillChanged&&!equipmentChanged&&!stockChanged)return;perfRefreshed=true;Perf.Write("  (live: parse/apply "+lines.Length+" lignes)");using(Perf.T("LIVE: Calculate"))RuneEngine.Calculate(all);upgradeCaps.Clear();craftPotentials.Clear();using(Perf.T("LIVE: ApplyRetentionRules"))RuneEngine.ApplyRetentionRules(all);using(Perf.T("LIVE: hammer"))if(hammerIds.Count>0)ShowHammerResult(hammerIds);else RefreshOpenHammer();if(skillChanged)using(Perf.T("LIVE: RefreshSkillUpSummary"))RefreshSkillUpSummary();RefreshReappBadges();using(Perf.T("LIVE: RefreshUpgradeBadge"))RefreshUpgradeBadge();bool inventoryChanged=all.Count!=before.Count||all.Any(r=>!before.ContainsKey(r.Id));using(Perf.T("LIVE: RefreshCurrentView"))RefreshCurrentView(inventoryChanged||stockChanged);if(stockChanged)using(Perf.T("LIVE: RefreshAfterStockChange"))RefreshAfterStockChange();if(equipmentChanged&&messages.Count==0)messages.Add(Loc.T("status_wb_equip"));if(stockChanged&&!messages.Any(m=>m.IndexOf("stock",StringComparison.OrdinalIgnoreCase)>=0))messages.Add(Loc.T("live_stock"));if(liveStockRefresh!=null)try{liveStockRefresh();}catch{}using(Perf.T("LIVE: sauvegardes")){if(craftIds.Count>0||stockChanged||messages.Any(m=>m.IndexOf("stock",StringComparison.OrdinalIgnoreCase)>=0))SaveStock();SaveLiveChanges(true);}status.Text=(messages.Count>0?string.Join(" • ",messages.ToArray()):Loc.T("status_skill_updated"))+Loc.T("status_live_done");
    }
    void RefreshCurrentView(bool inventoryChanged=false){long topId=0;int top=grid.FirstDisplayedScrollingRowIndex;if(top>=0&&top<grid.Rows.Count){var visible=grid.Rows[top].DataBoundItem as RuneRow;if(visible!=null)topId=visible.Id;}if(viewMode=="obtained")SortObtained();else if(viewMode=="reeval")SortReeval();else RefreshGrid();RestoreGridPosition(inventoryChanged?0:topId,inventoryChanged?0:top);RefreshRetentionButton();QueueWorldBossRealtimeCalculation();}
    void RestoreGridPosition(long topId,int fallback){if(grid.Rows.Count==0)return;int target=-1;if(topId>0)for(int i=0;i<grid.Rows.Count;i++){var r=grid.Rows[i].DataBoundItem as RuneRow;if(r!=null&&r.Id==topId){target=i;break;}}if(target<0)target=Math.Min(Math.Max(0,fallback),grid.Rows.Count-1);try{grid.FirstDisplayedScrollingRowIndex=target;}catch{}}
    void RefreshRetentionButton(){if(retentionButton==null)return;string baseText=RuneEngine.SeuilAuto?Loc.T("seuil_auto"):(RuneEngine.SeuilParSet?(RuneEngine.SeuilVenteFixe?Loc.T("seuil_set_fix"):Loc.T("seuil_set_dyn")):(RuneEngine.SeuilVenteFixe?Loc.T("seuil_fixe",RuneEngine.SeuilApres12.ToString("0.000")):Loc.T("seuil_dyn",RuneEngine.LimiteRunesConservees.ToString("N0"),RuneEngine.SeuilApres12.ToString("0.000"))));retentionButton.Text=baseText+(RuneEngine.ManaSaverMode?Loc.T("eco_mana"):"");if(!toolbarLayoutBusy)LayoutToolbar();}
    // Alerte "rune vendue par erreur" : affiche la ou les runes a racheter avec le meme
    // visuel que la vue Cartes (icone, monstre equipe, principale, stats, potentiel...).
    void ShowMistakenSale(List<RuneRow> rows){
      if(rows==null)return;
      rows=rows.Where(r=>r!=null).ToList();
      if(rows.Count==0)return;
      const int cardW=268,cardH=276,gap=8,pad=8;
      int cols=Math.Min(3,rows.Count),lines=(rows.Count+cols-1)/cols;
      int maxLines=Math.Max(1,Math.Min(lines,(Screen.PrimaryScreen.WorkingArea.Height-200)/(cardH+gap)));
      bool scroll=lines>maxLines;
      int boardW=pad*2+cols*cardW+(cols-1)*gap+(scroll?SystemInformation.VerticalScrollBarWidth:0);
      int boardH=pad*2+maxLines*cardH+(maxLines-1)*gap;
      string head=rows.Count==1?Loc.T("sold_mistake_one",rows[0].Action):Loc.T("sold_mistake_many",rows.Count);
      var f=new Form{Text=Loc.T("sold_mistake_title"),StartPosition=FormStartPosition.Manual,TopMost=true,BackColor=Color.FromArgb(7,18,30),ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedToolWindow,ShowInTaskbar=false};
      f.ClientSize=new Size(Math.Max(420,boardW),52+boardH+50);
      var area=Screen.PrimaryScreen.WorkingArea;f.Location=new Point(Math.Max(area.Left,area.Right-f.Width-20),area.Top+20);
      var title=new Label{Text=head,ForeColor=Color.FromArgb(255,120,110),Font=new Font("Segoe UI",14,FontStyle.Bold),AutoSize=false,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Top,Height=52};
      var cards=new RuneCardBoard{Location=new Point((f.ClientSize.Width-boardW)/2,52),Size=new Size(boardW,boardH),BackColor=Color.FromArgb(7,18,30),IconOf=LoadCardIcon,FaceOf=LoadCardFace,PaintStat=PaintCardStatLine,PaintRecommend=PaintCardRecommendation,PresetOf=CardPreset};
      var close=new Button{Text=Loc.T("close"),Size=new Size(120,30),Location=new Point(f.ClientSize.Width-136,f.ClientSize.Height-42),BackColor=Color.FromArgb(180,45,65),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
      close.Click+=(s,e)=>f.Close();
      f.Controls.Add(cards);f.Controls.Add(close);f.Controls.Add(title);
      cards.SetRows(rows);
      var shownRows=rows;TrackSoldForm(f,rows.Select(r=>r.Id),keep=>{var left=shownRows.Where(r=>keep.Contains(r.Id)).ToList();cards.SetRows(left);title.Text=left.Count==1?Loc.T("sold_mistake_one",left[0].Action):Loc.T("sold_mistake_many",left.Count);});
      f.Show(this);
    }
    void ShowRetentionSettings(){
      if(ToggleOffTool(retentionButton))return;
      var f=new Form{Text=Loc.T("retention_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,ClientSize=new Size(540,448),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent};
      var header=new Panel{Dock=DockStyle.Top,Height=96,BackColor=Bg};
      header.Controls.Add(new Label{Text=Loc.T("retention_mode"),AutoSize=true,Location=new Point(16,10),Font=new Font("Segoe UI Semibold",12)});
      header.Controls.Add(new Label{Text=Loc.T("retention_scope"),AutoSize=true,Location=new Point(286,10),Font=new Font("Segoe UI Semibold",12)});
      var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(16,40),Size=new Size(250,32),Font=new Font("Segoe UI",11),BackColor=Bg,ForeColor=Color.White};
      mode.Items.Add(Loc.T("retention_dyn"));mode.Items.Add(Loc.T("retention_fix"));mode.Items.Add(Loc.T("retention_auto"));mode.SelectedIndex=RuneEngine.SeuilAuto?2:(RuneEngine.SeuilVenteFixe?1:0);header.Controls.Add(mode);
      var scope=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(286,40),Size=new Size(230,32),Font=new Font("Segoe UI",11),BackColor=Bg,ForeColor=Color.White};
      scope.Items.Add(Loc.T("retention_all"));scope.Items.Add(Loc.T("retention_each"));scope.SelectedIndex=RuneEngine.SeuilParSet?1:0;header.Controls.Add(scope);
      var valuePanel=new Panel{Dock=DockStyle.Top,Height=78,BackColor=Bg};
      var dynamicLabel=new Label{Text=Loc.T("retention_count"),AutoSize=true,Location=new Point(16,6)};
      var number=new NumericUpDown{Minimum=10,Maximum=10000,Increment=10,Value=Math.Max(10,Math.Min(10000,RuneEngine.LimiteRunesConservees)),Location=new Point(16,30),Size=new Size(220,30),Font=new Font("Segoe UI",11),ThousandsSeparator=true};
      var fixedLabel=new Label{Text=Loc.T("retention_score"),AutoSize=true,Location=new Point(270,6)};
      decimal autoBase=(decimal)Math.Max(0,Math.Min(100,RuneEngine.SeuilAutoBase));decimal fixedScore=(decimal)Math.Max(0,Math.Min(100,RuneEngine.ValeurSeuilVenteFixe));
      var fixedValue=new NumericUpDown{Minimum=0,Maximum=100,DecimalPlaces=3,Increment=.050M,Value=RuneEngine.SeuilAuto?autoBase:fixedScore,Location=new Point(270,30),Size=new Size(220,30),Font=new Font("Segoe UI",11)};
      valuePanel.Controls.Add(dynamicLabel);valuePanel.Controls.Add(number);valuePanel.Controls.Add(fixedLabel);valuePanel.Controls.Add(fixedValue);
      var info=new Label{Dock=DockStyle.Top,Height=52,ForeColor=Color.FromArgb(90,225,180),Font=new Font("Segoe UI Semibold",10),Padding=new Padding(16,4,16,0)};
      var scores=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
      var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
      var lockedScore=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var lockedCount=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var above=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
      var dynScore=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
      var autoLines=new Dictionary<string,RuneEngine.AutoSlotLine>(StringComparer.OrdinalIgnoreCase);
      var autoRise=new Dictionary<string,int>(RuneEngine.AutoRiseMin,StringComparer.OrdinalIgnoreCase);
      foreach(string setName in RuneEngine.AllSetNames()){
        double setScore;int setCount;bool hasSetScore=RuneEngine.SeuilFixeParSet.TryGetValue(setName,out setScore);bool hasSetCount=RuneEngine.LimiteParSet.TryGetValue(setName,out setCount)&&setCount>0;
        for(int slot=1;slot<=6;slot++){
          string key=RuneEngine.SlotThresholdKey(setName,slot);double sv;int cv;
          if(RuneEngine.SeuilFixeParSlot.TryGetValue(key,out sv)){scores[key]=sv;lockedScore.Add(key);}
          else if(hasSetScore){scores[key]=setScore;lockedScore.Add(key);}
          else scores[key]=RuneEngine.ValeurSeuilVenteFixe;
          if(RuneEngine.LimiteParSlot.TryGetValue(key,out cv)&&cv>=0){counts[key]=cv;if(cv!=RuneEngine.LimiteRunesConservees)lockedCount.Add(key);}
          else if(hasSetCount){counts[key]=setCount;lockedCount.Add(key);}
          else counts[key]=RuneEngine.LimiteRunesConservees;
        }
      }
      var grid=new DataGridView{Dock=DockStyle.Top,Height=260,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,EditMode=DataGridViewEditMode.EditOnEnter,RowTemplate={Height=40},AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ScrollBars=ScrollBars.Vertical};
      grid.DefaultCellStyle.BackColor=Panel;grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);grid.ColumnHeadersHeight=32;
      var iconCol=new DataGridViewImageColumn{HeaderText=Loc.T("retention_col_set"),FillWeight=70,ImageLayout=DataGridViewImageCellLayout.Zoom,SortMode=DataGridViewColumnSortMode.NotSortable};
      grid.Columns.Add(iconCol);
      for(int slot=1;slot<=6;slot++){var col=new DataGridViewTextBoxColumn{HeaderText="Slot "+slot.ToString(CultureInfo.InvariantCulture),FillWeight=55,SortMode=DataGridViewColumnSortMode.NotSortable};col.DefaultCellStyle.Padding=new Padding(4,0,46,0);col.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleLeft;grid.Columns.Add(col);}
      foreach(string setName in RuneEngine.AllSetNames()){Image icon=GetSetIcon(setName);int rowIndex=grid.Rows.Add(icon==null?(object)DBNull.Value:new Bitmap(icon),"","","","","","");grid.Rows[rowIndex].Tag=setName;grid.Rows[rowIndex].Cells[0].ToolTipText=setName;}
      var mana=new Panel{Dock=DockStyle.Top,Height=118,BackColor=Bg};
      var manaTitle=new Label{Text=Loc.T("retention_mana"),AutoSize=true,Location=new Point(16,8),Font=new Font("Segoe UI Semibold",12)};
      var manaCheck=new CheckBox{Text=Loc.T("retention_mana_check"),AutoSize=true,Location=new Point(16,38),Checked=RuneEngine.ManaSaverMode,ForeColor=Color.White};
      var marginLabel=new Label{Text=Loc.T("retention_margin"),AutoSize=true,Location=new Point(16,74)};
      var margin=new NumericUpDown{Minimum=0,Maximum=50,DecimalPlaces=3,Increment=.250M,Value=(decimal)Math.Max(0,Math.Min(50,RuneEngine.MargePwrUpStrict)),Location=new Point(286,70),Size=new Size(220,30),Font=new Font("Segoe UI",10),Enabled=RuneEngine.ManaSaverMode};
      manaCheck.CheckedChanged+=(s,e)=>margin.Enabled=marginLabel.Enabled=manaCheck.Checked;
      mana.Controls.Add(manaTitle);mana.Controls.Add(manaCheck);mana.Controls.Add(marginLabel);mana.Controls.Add(margin);
      var buttons=new Panel{Dock=DockStyle.Bottom,Height=56,BackColor=Bg};
      var export=Button(Loc.T("seuil_export"),16,12,120,Color.FromArgb(80,90,105));
      var import=Button(Loc.T("seuil_import"),150,12,120,Color.FromArgb(80,90,105));
      var ok=Button(Loc.T("apply"),300,12,110,Teal);
      var cancel=Button(Loc.T("cancel").ToUpperInvariant(),420,12,105,Color.FromArgb(80,90,105));
      buttons.Controls.Add(export);buttons.Controls.Add(import);buttons.Controls.Add(ok);buttons.Controls.Add(cancel);
      bool layingButtons=false;
      Action layoutButtons=delegate{
        if(layingButtons)return;
        layingButtons=true;
        try{
          Button[] rowBtns=new Button[]{export,import,ok,cancel};
          int gap=8,padL=12,padT=10,padR=12,padB=8;
          int limit=buttons.ClientSize.Width-padR;if(limit<80)limit=80;
          int x=padL,y=padT,rowH=0;
          for(int i=0;i<rowBtns.Length;i++){
            Button b=rowBtns[i];
            int w=TextRenderer.MeasureText(b.Text,b.Font).Width+b.Padding.Horizontal+8;
            if(w<b.MinimumSize.Width)w=b.MinimumSize.Width;
            int h=32;
            if(x>padL&&x+w>limit){x=padL;y+=rowH+6;rowH=0;}
            b.AutoSize=false;b.Anchor=AnchorStyles.Top|AnchorStyles.Left;b.SetBounds(x,y,w,h);
            x+=w+gap;if(h>rowH)rowH=h;
          }
          int need=y+rowH+padB;if(need<52)need=52;
          if(buttons.Height!=need)buttons.Height=need;
          if(mana.ClientSize.Width>0&&mana.ClientSize.Width<540){
            margin.Location=new Point(16,96);
            int mw=Math.Min(220,Math.Max(140,mana.ClientSize.Width-32));
            margin.Size=new Size(mw,30);
            if(mana.Height!=140)mana.Height=140;
          }else if(margin.Left!=286){
            margin.Location=new Point(286,70);margin.Size=new Size(220,30);
            if(mana.Height!=118)mana.Height=118;
          }
        }finally{layingButtons=false;}
      };
      int shownMode=mode.SelectedIndex,shownScope=scope.SelectedIndex;bool busy=false;string badSet="";string autoPreset="";
      Func<string,int,int> slotKeep=(setName,slot)=>all.Count(r=>r.Level>=12&&r.Grade>3&&r.Slot==slot&&string.Equals(r.Set,setName,StringComparison.OrdinalIgnoreCase)&&r.Potential+0.0000001>=RuneEngine.RetentionThreshold(all,(int)number.Value));
      Func<bool> pull=delegate{
        if(shownMode==2){
          badSet="";
          foreach(DataGridViewRow row in grid.Rows){
            string name=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(name))continue;
            for(int slot=1;slot<=6;slot++){
              string key=autoPreset.Length==0?RuneEngine.SlotThresholdKey(name,slot):RuneEngine.PresetQuotaKey(autoPreset,name,slot);
              string cell=(Convert.ToString(row.Cells[slot].Value)??"").Trim();
              if(cell.Length==0){autoRise.Remove(key);continue;}
              int n;string raw=cell.Replace(" ","").Replace(",","").Replace(".","");
              if(!int.TryParse(raw,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<1||n>500){badSet=name+" "+slot.ToString(CultureInfo.InvariantCulture);return false;}
              autoRise[key]=n;
            }
          }
          return true;
        }
        badSet="";bool fixedShown=shownMode==1;
        foreach(DataGridViewRow row in grid.Rows){
          string name=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(name))continue;
          for(int slot=1;slot<=6;slot++){
            string key=RuneEngine.SlotThresholdKey(name,slot);string cell=(Convert.ToString(row.Cells[slot].Value)??"").Trim();
            if(cell.Length==0){if(fixedShown)scores[key]=(double)fixedValue.Value;else counts[key]=slotKeep(name,slot);continue;}
            if(fixedShown){double v;if(!TryDouble(cell,out v)||v<0||v>100){badSet=name+" "+slot.ToString(CultureInfo.InvariantCulture);return false;}scores[key]=v;if(shownScope==1){if(Math.Abs(v-(double)fixedValue.Value)>0.0000001)lockedScore.Add(key);else lockedScore.Remove(key);}}
            else{int n;string raw=cell.Replace(" ","").Replace(",","").Replace(".","");if(!int.TryParse(raw,out n)||n<0||n>10000){badSet=name+" "+slot.ToString(CultureInfo.InvariantCulture);return false;}counts[key]=n;if(shownScope==1){if(n!=slotKeep(name,slot))lockedCount.Add(key);else lockedCount.Remove(key);}}
          }
        }
        return true;
      };
      Action countAbove=delegate{
        above.Clear();dynScore.Clear();bool fixedMode=mode.SelectedIndex!=0;
        foreach(DataGridViewRow row in grid.Rows){
          string name=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(name))continue;
          for(int slot=1;slot<=6;slot++){
            string viewPreset=mode.SelectedIndex==2?autoPreset:"";
            string key=viewPreset.Length==0?RuneEngine.SlotThresholdKey(name,slot):RuneEngine.PresetQuotaKey(viewPreset,name,slot);string cell=(Convert.ToString(row.Cells[slot].Value)??"").Trim();
            var ranked=all.Where(r=>r.Level>=12&&r.Grade>3&&r.Slot==slot&&string.Equals(r.Set,name,StringComparison.OrdinalIgnoreCase)&&(viewPreset.Length==0||string.Equals(r.BestBuild,viewPreset,StringComparison.OrdinalIgnoreCase))&&(mode.SelectedIndex!=2||!RuneEngine.IsDeckProtected(r))).OrderByDescending(r=>r.Potential).ToList();
            int n=0;double score=RuneEngine.SeuilQualiteMinimum;
            if(mode.SelectedIndex==2){RuneEngine.AutoSlotLine auto;if(autoLines.TryGetValue(key,out auto)){score=auto.Threshold;n=ranked.Count(r=>r.Potential+0.0000001>=score);row.Cells[slot].ToolTipText=(auto.Fallback&&auto.RiseMin>0)?Loc.T("retention_auto_fallback",score.ToString("0.000",CultureInfo.InvariantCulture),auto.RiseMin.ToString(CultureInfo.InvariantCulture)):Loc.T("retention_auto_tip",score.ToString("0.000",CultureInfo.InvariantCulture),auto.Median.ToString("0.000",CultureInfo.InvariantCulture),auto.Spread.ToString("0.000",CultureInfo.InvariantCulture),((int)Math.Round(auto.Usefulness*100)).ToString(CultureInfo.InvariantCulture),auto.RuneCount.ToString(CultureInfo.InvariantCulture));}else row.Cells[slot].ToolTipText="";}
            else if(fixedMode){if(TryDouble(cell,out score))n=ranked.Count(r=>r.Potential+0.0000001>=score);row.Cells[slot].ToolTipText=Loc.T("quota_above",n.ToString(CultureInfo.InvariantCulture));}
            else{
              int keep;string raw=cell.Replace(" ","").Replace(",","").Replace(".","");
              if(!int.TryParse(raw,out keep)||keep<0)keep=slotKeep(name,slot);
              if(keep<=0)score=101;
              else if(ranked.Count>=keep)score=ranked[keep-1].Potential;
              n=keep<=0?0:ranked.Count(r=>r.Potential+0.0000001>=score);
              dynScore[key]=score;row.Cells[slot].ToolTipText=Loc.T("retention_dyn_cell",score.ToString("0.000",CultureInfo.InvariantCulture),n.ToString(CultureInfo.InvariantCulture));
            }
            above[key]=n;
          }
        }
      };
      Action writeGrid=delegate{
        bool auto=mode.SelectedIndex==2;bool fixedMode=mode.SelectedIndex==1;
        grid.ReadOnly=false;if(grid.Columns.Count>0)grid.Columns[0].ReadOnly=true;
        for(int c=1;c<=6&&c<grid.Columns.Count;c++)grid.Columns[c].DefaultCellStyle.Padding=new Padding(4,0,46,0);
        if(auto){autoLines.Clear();foreach(var kv in RuneEngine.PreviewAutoThresholds(all,(double)fixedValue.Value,autoRise))autoLines[kv.Key]=kv.Value;}
        foreach(DataGridViewRow row in grid.Rows){
          string name=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(name))continue;
          string viewPreset=auto?autoPreset:"";
          for(int slot=1;slot<=6;slot++){
            string key=viewPreset.Length==0?RuneEngine.SlotThresholdKey(name,slot):RuneEngine.PresetQuotaKey(viewPreset,name,slot);
            if(auto){int n;row.Cells[slot].Value=autoRise.TryGetValue(key,out n)&&n>0?n.ToString(CultureInfo.InvariantCulture):"";}
            else if(fixedMode){double v;if(!scores.TryGetValue(key,out v))v=(double)fixedValue.Value;row.Cells[slot].Value=v.ToString("0.000",CultureInfo.InvariantCulture);}
            else{int n;if(!counts.TryGetValue(key,out n)||n<0)n=(int)number.Value;row.Cells[slot].Value=n.ToString(CultureInfo.InvariantCulture);}
          }
        }
        shownMode=mode.SelectedIndex;countAbove();grid.Invalidate();
      };
      grid.CellPainting+=(s,e)=>{
        if(e.RowIndex<0||e.ColumnIndex<1||e.ColumnIndex>6)return;
        if(grid.IsCurrentCellInEditMode&&grid.CurrentCellAddress.X==e.ColumnIndex&&grid.CurrentCellAddress.Y==e.RowIndex)return;
        e.Paint(e.ClipBounds,DataGridViewPaintParts.All);
        string name=Convert.ToString(grid.Rows[e.RowIndex].Tag);string viewPreset=mode.SelectedIndex==2?autoPreset:"";string key=string.IsNullOrEmpty(name)?"":(viewPreset.Length==0?RuneEngine.SlotThresholdKey(name,e.ColumnIndex):RuneEngine.PresetQuotaKey(viewPreset,name,e.ColumnIndex));int n=0;double score=0;
        if(key.Length>0)above.TryGetValue(key,out n);
        bool showScore=false;if(mode.SelectedIndex==0&&key.Length>0&&e.CellBounds.Width>=150&&dynScore.TryGetValue(key,out score))showScore=true;
        if(mode.SelectedIndex==2&&key.Length>0&&e.CellBounds.Width>=150){RuneEngine.AutoSlotLine line;if(autoLines.TryGetValue(key,out line)){var lineRect=new Rectangle(e.CellBounds.Right-112,e.CellBounds.Y,62,e.CellBounds.Height);TextRenderer.DrawText(e.Graphics,line.Threshold.ToString("0.000",CultureInfo.InvariantCulture),grid.Font,lineRect,Color.FromArgb(90,225,180),TextFormatFlags.Right|TextFormatFlags.VerticalCenter);}}
        if(showScore){var scoreRect=new Rectangle(e.CellBounds.Right-112,e.CellBounds.Y,62,e.CellBounds.Height);TextRenderer.DrawText(e.Graphics,score.ToString("0.000",CultureInfo.InvariantCulture),grid.Font,scoreRect,Color.FromArgb(90,225,180),TextFormatFlags.Right|TextFormatFlags.VerticalCenter);}
        var rect=new Rectangle(e.CellBounds.Right-46,e.CellBounds.Y,42,e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics,n.ToString(CultureInfo.InvariantCulture),grid.Font,rect,Color.FromArgb(140,165,180),TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        e.Handled=true;
      };
      Func<int> estimateEach=delegate{
        int kept=0;bool fixedMode=mode.SelectedIndex==1;
        foreach(DataGridViewRow row in grid.Rows){
          string name=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(name))continue;
          for(int slot=1;slot<=6;slot++){
            string cell=(Convert.ToString(row.Cells[slot].Value)??"").Trim();if(cell.Length==0)continue;
            if(fixedMode){double v;if(!TryDouble(cell,out v))continue;kept+=all.Count(r=>r.Level>=12&&r.Grade>3&&r.Slot==slot&&string.Equals(r.Set,name,StringComparison.OrdinalIgnoreCase)&&r.Potential+0.0000001>=v);}
            else{int n;string raw=cell.Replace(" ","").Replace(",","").Replace(".","");if(!int.TryParse(raw,out n)||n<0)continue;if(n<=0)continue;var ranked=all.Where(r=>r.Level>=12&&r.Grade>3&&r.Slot==slot&&string.Equals(r.Set,name,StringComparison.OrdinalIgnoreCase)).OrderByDescending(r=>r.Potential).ToList();if(ranked.Count>=n)kept+=n;else kept+=ranked.Count(r=>r.Potential+0.0000001>=RuneEngine.SeuilQualiteMinimum);}
          }
        }
        return kept;
      };
      var presetBar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=0,Visible=false,AutoScroll=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,BackColor=Bg,Padding=new Padding(8,2,8,2)};
      var autoPresetBtns=new List<Button>();
      Action paintAutoPresets=delegate{foreach(Button b in autoPresetBtns){bool on=string.Equals(Convert.ToString(b.Tag)??"",autoPreset,StringComparison.Ordinal);b.FlatAppearance.BorderColor=on?CroquisOrange:Color.FromArgb(80,100,120);b.ForeColor=on?Color.White:Color.Gainsboro;}};
      bool fitting=false;
      Action fitInfo=delegate{
        int w=Math.Max(160,f.ClientSize.Width-info.Padding.Horizontal-4);
        Size sz=TextRenderer.MeasureText(info.Text??"",info.Font,new Size(w,1000),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl);
        int h=sz.Height+info.Padding.Vertical+8;if(h<28)h=28;if(h>240)h=240;info.Height=h;
      };
      Action fitGrid=delegate{
        layoutButtons();fitInfo();
        if(fitting||!grid.Visible)return;
        fitting=true;
        try{
          int used=header.Height+info.Height+mana.Height+buttons.Height;
          if(presetBar.Visible)used+=presetBar.Height;
          if(valuePanel.Visible)used+=valuePanel.Height;
          int avail=f.ClientSize.Height-used;
          if(avail<32)avail=32;
          int n=grid.Rows.Count;if(n<1)n=1;
          int hh=grid.ColumnHeadersHeight;
          int rowH=(avail-hh-4)/n;
          if(rowH>36)rowH=36;
          if(rowH<22)rowH=22;
          grid.RowTemplate.Height=rowH;
          foreach(DataGridViewRow row in grid.Rows)if(row.Height!=rowH)row.Height=rowH;
          int need=hh+n*rowH+2;
          grid.ScrollBars=need<=avail?ScrollBars.None:ScrollBars.Vertical;
          grid.Height=need<=avail?need:avail;
        }finally{fitting=false;}
      };
      Action refresh=delegate{
        bool auto=mode.SelectedIndex==2;bool each=auto||scope.SelectedIndex==1;bool fixedMode=mode.SelectedIndex==1;
        scope.Enabled=!auto;valuePanel.Visible=auto||!each;grid.Visible=each;grid.ReadOnly=false;if(grid.Columns.Count>0)grid.Columns[0].ReadOnly=true;
        presetBar.Visible=auto;presetBar.Height=auto?104:0;if(auto)paintAutoPresets();
        dynamicLabel.Visible=number.Visible=!auto;
        if(auto){fixedLabel.Text=Loc.T("retention_auto_base");fixedLabel.Location=new Point(16,6);fixedValue.Location=new Point(16,30);fixedLabel.Enabled=fixedValue.Enabled=true;writeGrid();info.Text=Loc.T("retention_auto_info");}
        else{fixedLabel.Text=Loc.T("retention_score");fixedLabel.Location=new Point(270,6);fixedValue.Location=new Point(270,30);number.Enabled=dynamicLabel.Enabled=!fixedMode;fixedValue.Enabled=fixedLabel.Enabled=fixedMode;
        if(each){countAbove();info.Text=fixedMode?Loc.T("retention_each_fixed"):Loc.T("retention_each_dyn");}
        else{double value=fixedMode?(double)fixedValue.Value:RuneEngine.RetentionThreshold(all,(int)number.Value);int eligible=RuneEngine.RetentionEligibleCount(all);info.Text=fixedMode?Loc.T("retention_fix_info",value.ToString("0.000")):Loc.T("retention_dyn_info",value.ToString("0.000"),eligible.ToString("N0"));}}
        fitGrid();
      };
      var autoPresetChoices=new List<string>();autoPresetChoices.Add("");foreach(var p in RuneEngine.Presets)if(p!=null&&!string.IsNullOrEmpty(p.Name))autoPresetChoices.Add(p.Name);
      foreach(string presetName in autoPresetChoices){
        string captured=presetName;
        var b=Button(captured.Length==0?Loc.T("quota_all"):captured,0,0,0,Color.FromArgb(80,100,120),32);
        b.Tag=captured;b.Margin=new Padding(4,2,4,2);
        b.Click+=(s,e)=>{grid.EndEdit();if(shownMode==2&&!pull()){MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("retention_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}autoPreset=captured;paintAutoPresets();writeGrid();refresh();};
        presetBar.Controls.Add(b);autoPresetBtns.Add(b);
      }
      Action snapshot=delegate{
        foreach(string setName in RuneEngine.AllSetNames())for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(setName,slot);if(!lockedScore.Contains(key))scores[key]=(double)fixedValue.Value;if(!lockedCount.Contains(key))counts[key]=slotKeep(setName,slot);}
      };
      mode.SelectedIndexChanged+=(s,e)=>{
        if(busy)return;grid.EndEdit();
        if(shownMode==2)autoBase=fixedValue.Value;else if(shownMode==1)fixedScore=fixedValue.Value;
        if(!pull()){busy=true;mode.SelectedIndex=shownMode;busy=false;MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("retention_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        busy=true;fixedValue.Value=mode.SelectedIndex==2?autoBase:fixedScore;busy=false;writeGrid();refresh();
      };
      scope.SelectedIndexChanged+=(s,e)=>{
        if(busy)return;grid.EndEdit();
        if(shownScope==1&&!pull()){busy=true;scope.SelectedIndex=shownScope;busy=false;MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("retention_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        if(scope.SelectedIndex==1)snapshot();
        shownScope=scope.SelectedIndex;writeGrid();refresh();
      };
      number.ValueChanged+=(s,e)=>refresh();fixedValue.ValueChanged+=(s,e)=>{if(busy)return;grid.EndEdit();if(shownMode==2&&!pull()){busy=true;return;}if(mode.SelectedIndex==2)autoBase=fixedValue.Value;else if(mode.SelectedIndex==1)fixedScore=fixedValue.Value;refresh();};
      grid.CellEndEdit+=(s,e)=>{if(shownMode==2&&!pull()){MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("retention_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}refresh();};
      export.Click+=(s,e)=>{
        grid.EndEdit();if(!pull()){MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("seuil_export_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        using(var d=new SaveFileDialog{Filter=Loc.T("seuil_filter"),Title=Loc.T("seuil_export_title"),FileName="rune-manager-seuil.txt",OverwritePrompt=true}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            var lines=new List<string>();
            bool autoMode=mode.SelectedIndex==2;bool fixedMode=mode.SelectedIndex==1;
            string head=autoMode?"AUTO\t"+((int)number.Value).ToString(CultureInfo.InvariantCulture)+"\t"+((double)fixedValue.Value).ToString(CultureInfo.InvariantCulture):(fixedMode?"FIXED\t"+((double)fixedValue.Value).ToString(CultureInfo.InvariantCulture):"DYNAMIC\t"+((int)number.Value).ToString(CultureInfo.InvariantCulture));
            lines.Add(head+"\tMANA\t"+(manaCheck.Checked?"1":"0")+"\t"+((double)margin.Value).ToString(CultureInfo.InvariantCulture));
            lines.Add("SCOPE\t"+(autoMode||scope.SelectedIndex==1?"SET":"ALL"));
            foreach(string setName in RuneEngine.AllSetNames())for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(setName,slot);double sv;int cv;if(!scores.TryGetValue(key,out sv))sv=(double)fixedValue.Value;if(!counts.TryGetValue(key,out cv))cv=(int)number.Value;lines.Add("SETSLOTSCORE\t"+setName+"\t"+slot.ToString(CultureInfo.InvariantCulture)+"\t"+sv.ToString(CultureInfo.InvariantCulture));lines.Add("SETSLOTCOUNT\t"+setName+"\t"+slot.ToString(CultureInfo.InvariantCulture)+"\t"+cv.ToString(CultureInfo.InvariantCulture));}
            File.WriteAllLines(d.FileName,lines);status.Text=Loc.T("seuil_export_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("seuil_export_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      import.Click+=(s,e)=>{
        using(var d=new OpenFileDialog{Filter=Loc.T("seuil_filter"),Title=Loc.T("seuil_import_title")}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            string[] fileLines=File.ReadAllLines(d.FileName);if(fileLines.Length==0){MessageBox.Show(Loc.T("seuil_import_bad"),Loc.T("seuil_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            string[] x=fileLines[0].Trim().Split('\t');int limit;double value;bool parsed=false;bool fixedMode=false;bool autoMode=false;bool each=false;bool sawScope=false;
            if(x.Length>=1&&x[0]=="AUTO"){autoMode=true;parsed=true;if(x.Length>=2&&int.TryParse(x[1],out limit))number.Value=Math.Max(10,Math.Min(10000,limit));}
            else if(x.Length>=2&&x[0]=="FIXED"&&TryDouble(x[1],out value)){fixedMode=true;parsed=true;}
            else if(x.Length>=2&&x[0]=="DYNAMIC"&&int.TryParse(x[1],out limit)){fixedMode=false;parsed=true;}
            else if(int.TryParse(fileLines[0].Trim(),out limit)){fixedMode=false;parsed=true;x=new[]{"DYNAMIC",limit.ToString(CultureInfo.InvariantCulture)};}
            if(!parsed){MessageBox.Show(Loc.T("seuil_import_bad"),Loc.T("seuil_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            var nextScores=new Dictionary<string,double>(scores,StringComparer.OrdinalIgnoreCase);
            var nextCounts=new Dictionary<string,int>(counts,StringComparer.OrdinalIgnoreCase);
            var nextLockS=new HashSet<string>(lockedScore,StringComparer.OrdinalIgnoreCase);
            var nextLockC=new HashSet<string>(lockedCount,StringComparer.OrdinalIgnoreCase);
            for(int i=1;i<fileLines.Length;i++){string[] part=fileLines[i].Split('\t');if(part.Length>=2&&part[0]=="SCOPE"){each=part[1]=="SET";sawScope=true;}else if(part.Length>=4&&part[0]=="SETSLOTSCORE"){int slot;if(int.TryParse(part[2],out slot)&&slot>=1&&slot<=6&&TryDouble(part[3],out value)){string key=RuneEngine.SlotThresholdKey(part[1],slot);nextScores[key]=Math.Max(0,Math.Min(100,value));nextLockS.Add(key);}}else if(part.Length>=4&&part[0]=="SETSLOTCOUNT"){int slot;if(int.TryParse(part[2],out slot)&&slot>=1&&slot<=6&&int.TryParse(part[3],out limit)&&limit>=0){string key=RuneEngine.SlotThresholdKey(part[1],slot);nextCounts[key]=Math.Max(0,Math.Min(10000,limit));nextLockC.Add(key);}}else if(part.Length>=3&&part[0]=="SETSCORE"&&TryDouble(part[2],out value)){for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(part[1],slot);if(nextLockS.Contains(key))continue;nextScores[key]=Math.Max(0,Math.Min(100,value));nextLockS.Add(key);}}else if(part.Length>=3&&part[0]=="SETCOUNT"&&int.TryParse(part[2],out limit)&&limit>=0){for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(part[1],slot);if(nextLockC.Contains(key))continue;nextCounts[key]=Math.Max(0,Math.Min(10000,limit));nextLockC.Add(key);}}}
            busy=true;
            if(autoMode){double baseScore;if(x.Length>=3&&TryDouble(x[2],out baseScore))autoBase=(decimal)Math.Max(0,Math.Min(100,baseScore));fixedValue.Value=autoBase;}
            else if(fixedMode){fixedValue.Value=(decimal)Math.Max(0,Math.Min(100,double.Parse(x[1].Replace(',','.'),CultureInfo.InvariantCulture)));fixedScore=fixedValue.Value;}
            else number.Value=Math.Max(10,Math.Min(10000,int.Parse(x[1],CultureInfo.InvariantCulture)));
            int manaIdx=Array.IndexOf(x,"MANA");double margeVal;if(manaIdx>=0&&manaIdx+2<x.Length){manaCheck.Checked=x[manaIdx+1]=="1";if(TryDouble(x[manaIdx+2],out margeVal))margin.Value=(decimal)Math.Max(0,Math.Min(50,margeVal));}
            mode.SelectedIndex=autoMode?2:(fixedMode?1:0);if(sawScope&&!autoMode)scope.SelectedIndex=each?1:0;
            scores.Clear();foreach(var kv in nextScores)scores[kv.Key]=kv.Value;counts.Clear();foreach(var kv in nextCounts)counts[kv.Key]=kv.Value;lockedScore.Clear();foreach(string n in nextLockS)lockedScore.Add(n);lockedCount.Clear();foreach(string n in nextLockC)lockedCount.Add(n);
            shownMode=mode.SelectedIndex;shownScope=scope.SelectedIndex;busy=false;writeGrid();refresh();status.Text=Loc.T("seuil_import_ok");
          }catch(Exception ex){busy=false;MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("seuil_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      ok.Click+=(s,e)=>{
        grid.EndEdit();if(!pull()){MessageBox.Show(Loc.T("retention_bad",badSet),Loc.T("retention_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        bool auto=mode.SelectedIndex==2;bool each=auto||scope.SelectedIndex==1;
        RuneEngine.SeuilAuto=auto;RuneEngine.SeuilParSet=each;RuneEngine.SeuilVenteFixe=!auto&&mode.SelectedIndex==1;RuneEngine.LimiteRunesConservees=(int)number.Value;if(auto)RuneEngine.SeuilAutoBase=(double)fixedValue.Value;else RuneEngine.ValeurSeuilVenteFixe=(double)fixedValue.Value;RuneEngine.ManaSaverMode=manaCheck.Checked;RuneEngine.MargePwrUpStrict=(double)margin.Value;
        RuneEngine.AutoRiseMin.Clear();foreach(var kv in autoRise)if(kv.Value>0)RuneEngine.AutoRiseMin[kv.Key]=kv.Value;
        if(!auto){RuneEngine.SeuilFixeParSet.Clear();RuneEngine.LimiteParSet.Clear();RuneEngine.SeuilFixeParSlot.Clear();RuneEngine.LimiteParSlot.Clear();if(scope.SelectedIndex==1){foreach(var kv in scores)RuneEngine.SeuilFixeParSlot[kv.Key]=kv.Value;foreach(var kv in counts)if(kv.Value>=0)RuneEngine.LimiteParSlot[kv.Key]=kv.Value;}}
        RuneEngine.ApplyRetentionRules(all);SaveRetentionSetting();RefreshUpgradeBadge();RefreshGrid();RefreshRetentionButton();
        string msg=auto?Loc.T("status_seuil_auto",RuneEngine.SeuilAutoBase.ToString("0.000")):(each?Loc.T("status_seuil_set"):(RuneEngine.SeuilVenteFixe?Loc.T("status_seuil_fix",RuneEngine.SeuilApres12.ToString("0.000")):Loc.T("status_seuil_dyn",RuneEngine.SeuilApres12.ToString("0.000"))));
        status.Text=msg+(RuneEngine.ManaSaverMode?Loc.T("status_mana",RuneEngine.MargePwrUpStrict.ToString("0.000")):"");f.Close();
      };
      cancel.Click+=(s,e)=>f.Close();
      if(scope.SelectedIndex==1)snapshot();
      writeGrid();refresh();
      f.Resize+=(s,e)=>fitGrid();
      f.Controls.Add(mana);f.Controls.Add(info);f.Controls.Add(grid);f.Controls.Add(presetBar);f.Controls.Add(valuePanel);f.Controls.Add(header);f.Controls.Add(buttons);
      OpenToolFrom(retentionButton,f,860,false);
    }
    void ShowRetentionSettingsLegacy(){var f=new Form{Text="Seuil dynamique",Icon=Icon,BackColor=Bg,ForeColor=Color.White,ClientSize=new Size(500,245),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent};f.Controls.Add(new Label{Text="Nombre de runes fortes à conserver",AutoSize=true,Location=new Point(28,25),Font=new Font("Segoe UI Semibold",12)});var number=new NumericUpDown{Minimum=10,Maximum=10000,Increment=10,Value=Math.Max(10,Math.Min(10000,RuneEngine.LimiteRunesConservees)),Location=new Point(30,62),Size=new Size(180,32),Font=new Font("Segoe UI",12),ThousandsSeparator=true};var threshold=new Label{AutoSize=false,Location=new Point(28,108),Size=new Size(445,72),ForeColor=Color.FromArgb(90,225,180),Font=new Font("Segoe UI Semibold",11)};Action update=delegate{int requested=(int)number.Value,eligible=RuneEngine.RetentionEligibleCount(all);double value=RuneEngine.RetentionThreshold(all,requested);threshold.Text="Seuil correspondant : "+value.ToString("0.000")+"\r\nRunes admissibles (score ≥ 8,8) : "+eligible.ToString("N0")+(eligible<requested?"\r\nQuota non rempli : seulement "+eligible.ToString("N0")+" runes admissibles.":"");threshold.ForeColor=eligible<requested?Color.FromArgb(255,190,70):Color.FromArgb(90,225,180);};number.ValueChanged+=(s,e)=>update();f.Controls.Add(number);f.Controls.Add(threshold);var ok=Button("APPLIQUER",250,195,105,Teal);var cancel=Button("ANNULER",365,195,105,Color.FromArgb(80,90,105));ok.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;f.Controls.Add(ok);f.Controls.Add(cancel);f.AcceptButton=ok;f.CancelButton=cancel;update();if(f.ShowDialog(this)!=DialogResult.OK)return;long topId=0;int top=grid.FirstDisplayedScrollingRowIndex;if(top>=0&&top<grid.Rows.Count){var r=grid.Rows[top].DataBoundItem as RuneRow;if(r!=null)topId=r.Id;}RuneEngine.LimiteRunesConservees=(int)number.Value;RuneEngine.ApplyRetentionRules(all);SaveRetentionSetting();SaveEngineSettings();RefreshUpgradeBadge();if(viewMode=="obtained")SortObtained();else if(viewMode=="reeval")SortReeval();else RefreshGrid();RestoreGridPosition(topId,top);RefreshRetentionButton();int eligibleNow=RuneEngine.RetentionEligibleCount(all);status.Text="Seuil dynamique : "+RuneEngine.LimiteRunesConservees.ToString("N0")+" demandées • "+eligibleNow.ToString("N0")+" admissibles • seuil "+RuneEngine.SeuilApres12.ToString("0.000");}
    void CloseLiveDecision(ref Form f){var x=f;f=null;if(x!=null&&!x.IsDisposed)try{x.Close();}catch{}}
    // Clic en jeu : ConfirmRune (reeval), confirmRefineRune (refinement), ReceiveMail.selected_rid (coffre 1 parmi 3/5).
    // Ferme la page-conseil sans attendre le bouton FERMER. Appeler sur Request ET Response du live log.
    void DismissLiveChoice(string line){
      if(string.IsNullOrEmpty(line))return;
      if(line.IndexOf("\"command\":\"ConfirmRune\"",StringComparison.OrdinalIgnoreCase)>=0)CloseLiveDecision(ref reappDecisionForm);
      if(line.IndexOf("\"command\":\"confirmRefineRune\"",StringComparison.OrdinalIgnoreCase)>=0)CloseLiveDecision(ref refineDecisionForm);
      if(line.IndexOf("\"selected_rid\"",StringComparison.OrdinalIgnoreCase)>=0)CloseLiveDecision(ref runeChoiceForm);
    }
    void ShowReappraisalDecision(ReappraisalComparison c){if(reappDecisionForm!=null&&!reappDecisionForm.IsDisposed)reappDecisionForm.Close();var f=new Form{Text=Loc.T("reeval_title"),Size=new Size(540,300),StartPosition=FormStartPosition.Manual,TopMost=true,BackColor=Color.FromArgb(7,18,30),ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedToolWindow,ShowInTaskbar=false};reappDecisionForm=f;f.FormClosed+=(s,e)=>{if(reappDecisionForm==f)reappDecisionForm=null;};var area=Screen.PrimaryScreen.WorkingArea;f.Location=new Point(area.Right-f.Width-20,area.Top+20);string verdict=c.TakeAfter?Loc.T("take_new"):Loc.T("keep_current");Color verdictColor=c.TakeAfter?Color.FromArgb(30,235,155):Color.FromArgb(255,190,60);var title=new Label{Text=verdict,ForeColor=verdictColor,Font=new Font("Segoe UI",17,FontStyle.Bold),AutoSize=false,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Top,Height=52};var beforeLabel=new Label{Text=Loc.T("before")+"\r\nPotential  "+c.BeforePotential.ToString("0.000")+"\r\n"+Loc.T("preset_colon",c.BeforePreset)+"\r\n"+c.BeforeStats,Font=new Font("Segoe UI",10),AutoSize=false,Location=new Point(18,62),Size=new Size(245,155),Padding=new Padding(8),BackColor=Color.FromArgb(13,30,45)};var afterLabel=new Label{Text=Loc.T("after")+"\r\nPotential  "+c.AfterPotential.ToString("0.000")+"\r\n"+Loc.T("preset_colon",c.AfterPreset)+"\r\n"+c.AfterStats,Font=new Font("Segoe UI",10),AutoSize=false,Location=new Point(272,62),Size=new Size(245,155),Padding=new Padding(8),BackColor=Color.FromArgb(13,30,45)};var close=new Button{Text=Loc.T("close"),Location=new Point(397,228),Size=new Size(120,30),BackColor=Color.FromArgb(180,45,65),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};close.Click+=(s,e)=>f.Close();f.Controls.Add(title);f.Controls.Add(beforeLabel);f.Controls.Add(afterLabel);f.Controls.Add(close);f.Show(this);}
    void ShowHammerResult(List<long> ids){
      if(ids==null||ids.Count==0)return;
      var incoming=new List<long>();
      foreach(long id in ids)if(id>0&&!incoming.Contains(id))incoming.Add(id);
      if(incoming.Count==0)return;
      if(!HammerBatchContinues(incoming)){hammerSlotOrder=null;hammerSeen.Clear();hammerScreenSeen.Clear();hammerSoldIds.Clear();hammerShownIds.Clear();hammerShownIds.AddRange(incoming);}
      bool todo=false;foreach(var r in all)if(incoming.Contains(r.Id)&&HammerNeedsDecision(r)){todo=true;break;}
      if(!todo){ClearHammerBatch();CloseHammerQuiet();return;}
      EnsureHammerForm();BindHammerGrid();OpenHammerDrawer();
    }
    bool HammerBatchContinues(List<long> incoming){if(hammerSlotOrder==null||hammerSlotOrder.Count==0)return false;var known=new HashSet<long>(hammerSlotOrder);foreach(long id in incoming)if(!known.Contains(id))return false;return true;}
    void ClearHammerBatch(){hammerShownIds.Clear();hammerSlotOrder=null;hammerSeen.Clear();hammerScreenSeen.Clear();hammerSoldIds.Clear();hammerBoundRows.Clear();}
    static List<RuneRow> SortHammerRows(List<RuneRow> rows){return rows.OrderByDescending(r=>r.Stars).ThenByDescending(r=>r.Grade).ThenBy(r=>r.Slot).ThenByDescending(r=>r.Id).ToList();}
    void RefreshOpenHammer(){if(hammerDecisionForm==null||hammerDecisionForm.IsDisposed||hammerShownIds.Count==0)return;BindHammerGrid();}
    void EnsureHammerForm(){if(hammerDecisionForm!=null&&!hammerDecisionForm.IsDisposed)return;var f=new Form{Text=Loc.T("hammer_title",0),Icon=Icon,TopLevel=false,FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,BackColor=Bg,ForeColor=Color.White};hammerDecisionForm=f;hammerTitle=new Label{Dock=DockStyle.Top,Height=62,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.FromArgb(255,184,45),Font=new Font("Segoe UI Semibold",16)};hammerGrid=new BufferedGrid{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,BackgroundColor=Bg,GridColor=Color.FromArgb(45,65,82),SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowTemplate={Height=64}};hammerGrid.EnableHeadersVisualStyles=false;hammerGrid.ColumnHeadersHeight=32;hammerGrid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",11),SelectionBackColor=Teal};hammerGrid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,SelectionBackColor=Color.FromArgb(26,70,83),Font=new Font("Segoe UI",10)};string[] heads={Loc.T("col_action"),Loc.T("col_rune"),Loc.T("col_main"),Loc.T("chest_subs"),Loc.T("col_potential"),Loc.T("col_preset"),Loc.T("col_game")};string[] props={"Action","Rune","Main","Subs","Potential","Preset","GameSpot"};int[] widths={110,96,150,360,120,170,130};for(int i=0;i<heads.Length;i++){var col=new DataGridViewTextBoxColumn{HeaderText=heads[i],DataPropertyName=props[i],FillWeight=widths[i]};hammerGrid.Columns.Add(col);}hammerGrid.Columns[6].DisplayIndex=0;hammerGrid.CellFormatting+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex<0)return;string action=Convert.ToString(hammerGrid.Rows[e.RowIndex].Cells[0].Value);if(action=="Sell"){e.CellStyle.BackColor=Color.FromArgb(82,20,22);e.CellStyle.SelectionBackColor=Color.FromArgb(120,36,40);}if(e.ColumnIndex==0){Color c=action=="Sell"?Color.FromArgb(255,110,110):Color.FromArgb(22,210,119);e.CellStyle.ForeColor=c;e.CellStyle.SelectionForeColor=c;}};for(int i=0;i<hammerGrid.Columns.Count;i++)hammerGrid.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;hammerGrid.CellPainting+=PaintHammerRuneCell;hammerCards=new RuneCardBoard{Dock=DockStyle.Fill,BackColor=Bg,Visible=runeCardMode,IconOf=LoadCardIcon,FaceOf=LoadCardFace,PaintStat=PaintCardStatLine,PaintRecommend=PaintCardRecommendation,PresetOf=CardPreset};hammerGrid.Visible=!runeCardMode;var closeLbl=new Label{Text="✕",Size=new Size(36,36),Anchor=AnchorStyles.Top|AnchorStyles.Right,ForeColor=Color.Silver,Font=new Font("Segoe UI Semibold",12f),TextAlign=ContentAlignment.MiddleCenter,Cursor=Cursors.Hand,BackColor=Color.Transparent};
      closeLbl.Click+=(s,e)=>CloseHammerQuiet();
      f.Resize+=(s,e)=>{if(!f.IsDisposed)closeLbl.Location=new Point(Math.Max(0,f.ClientSize.Width-40),12);};
      f.Controls.Add(hammerGrid);f.Controls.Add(hammerCards);f.Controls.Add(hammerTitle);f.Controls.Add(closeLbl);closeLbl.BringToFront();f.FormClosed+=(s,e)=>{if(hammerDecisionForm==f){hammerDecisionForm=null;hammerGrid=null;hammerCards=null;hammerTitle=null;ClearHammerBatch();HideHammerDrawer();}};}
    void OpenHammerDrawer(){
      if(hammerDecisionForm==null||hammerDecisionForm.IsDisposed||hammerDrawer==null)return;
      if(!hammerDrawer.Controls.Contains(hammerDecisionForm)){
        hammerDecisionForm.TopLevel=false;hammerDecisionForm.FormBorderStyle=FormBorderStyle.None;hammerDecisionForm.Dock=DockStyle.Fill;
        hammerDrawer.Controls.Add(hammerDecisionForm);hammerDecisionForm.Visible=true;
      }
      hammerDrawer.Visible=true;PlaceHammerDrawer();
    }
    void PlaceHammerDrawer(){
      if(hammerDrawer==null||hammerDrawer.IsDisposed||!hammerDrawer.Visible)return;
      int x=NavRailW;
      if(shellRoot!=null&&shellRoot.ColumnStyles.Count>0)x=(int)shellRoot.ColumnStyles[0].Width;
      int avail=Math.Max(280,ClientSize.Width-x);
      int w=Math.Min(860,Math.Max(560,avail-280));
      if(w>avail-8)w=Math.Max(280,avail-8);
      hammerDrawer.Bounds=new Rectangle(x,0,w,Math.Max(1,ClientSize.Height-24));
      hammerDrawer.BringToFront();
      if(leftNav!=null&&leftNav.Visible)leftNav.BringToFront();
      FrontTour();
    }
    void HideHammerDrawer(){if(hammerDrawer==null||hammerDrawer.IsDisposed)return;var f=hammerDecisionForm;if(f!=null&&!f.IsDisposed&&hammerDrawer.Controls.Contains(f))hammerDrawer.Controls.Remove(f);var extra=new List<Control>();foreach(Control c in hammerDrawer.Controls)extra.Add(c);foreach(Control c in extra){hammerDrawer.Controls.Remove(c);c.Dispose();}hammerDrawer.Visible=false;}
    void ShowQuiet(Form f){if(f==null||f.IsDisposed)return;IntPtr before=GetForegroundWindow();f.ShowInTaskbar=false;if(f.Owner==null)f.Owner=this;if(!f.Visible)f.Show();else if(f.WindowState==FormWindowState.Minimized)ShowWindow(f.Handle,4);ParkBehindGame(f,before);GiveBackFocus(before);if(IsHandleCreated)BeginInvoke(new Action(delegate{if(f.IsDisposed)return;ParkBehindGame(f,before);GiveBackFocus(before);}));}
    void ParkBehindGame(Form f,IntPtr before){if(f==null||f.IsDisposed||!f.IsHandleCreated)return;IntPtr anchor=before;if(anchor==IntPtr.Zero||anchor==f.Handle||IsOurProcess(anchor))anchor=FindGameWindow();if(anchor==IntPtr.Zero||anchor==f.Handle)return;SetWindowPos(f.Handle,anchor,0,0,0,0,1|2|16|64);int style=GetWindowLong(f.Handle,-20);if((style&0x08000000)!=0)SetWindowLong(f.Handle,-20,style&~0x08000000);}
    void GiveBackFocus(IntPtr before){if(before==IntPtr.Zero||IsOurProcess(before))return;IntPtr now=GetForegroundWindow();if(now==before||!IsOurProcess(now))return;keybd_event(0x12,0,0,UIntPtr.Zero);SetForegroundWindow(before);keybd_event(0x12,0,2,UIntPtr.Zero);}
    bool IsOurProcess(IntPtr hWnd){if(hWnd==IntPtr.Zero)return false;uint pid;GetWindowThreadProcessId(hWnd,out pid);return pid==(uint)Process.GetCurrentProcess().Id;}
    IntPtr FindGameWindow(){IntPtr best=IntPtr.Zero;int bestArea=0;EnumWindows(delegate(IntPtr h,IntPtr l){if(!IsWindowVisible(h)||IsOurProcess(h))return true;var sb=new StringBuilder(512);if(GetWindowText(h,sb,sb.Capacity)<=0)return true;if(sb.ToString().IndexOf("Summoners War",StringComparison.OrdinalIgnoreCase)<0)return true;NativeRect r;if(!GetWindowRect(h,out r))return true;int area=Math.Max(0,r.Right-r.Left)*Math.Max(0,r.Bottom-r.Top);if(area>bestArea){bestArea=area;best=h;}return true;},IntPtr.Zero);return best;}
    void CloseHammerQuiet(){HideHammerDrawer();var f=hammerDecisionForm;if(f==null||f.IsDisposed)return;try{f.Close();}catch{}}
    bool HammerNeedsDecision(RuneRow r){return r!=null&&(r.Action=="Sell"||(r.Action=="Pwr up"&&r.Level<12));}
    // Grille "Power Up Selected" du jeu (tri Grade, 5 par ligne) : les runes ameliorees ET les autres runes non equipees
    // de +1 a +11 (ex. une +9 non concernee), sauf celles enregistrees dans un deck (le jeu ne les montre pas).
    // Etoiles, rarete (antiques melangees aux autres), niveau decroissants, puis slot croissant et la plus recente.
    List<RuneRow> HammerScreenOrder(List<RuneRow> batch){
      var ids=new HashSet<long>(batch.Select(r=>r.Id));
      var pool=all==null?batch:all.Where(r=>r!=null&&(ids.Contains(r.Id)||(!r.Equipped&&r.Level>0&&r.Level<12&&(r.Marker??"").IndexOf("Deck",StringComparison.Ordinal)<0)));
      var seen=new HashSet<long>();var list=pool.Where(r=>seen.Add(r.Id)).ToList();
      // rune vendue pendant la session : le jeu laisse une case "SOLD", on garde donc sa place
      var alive=all==null?new HashSet<long>():new HashSet<long>(all.Where(r=>r!=null).Select(r=>r.Id));
      hammerSoldIds.RemoveWhere(alive.Contains);   // rachetee : redevient normale
      foreach(var kv in hammerScreenSeen)if(!alive.Contains(kv.Key)&&seen.Add(kv.Key)){list.Add(kv.Value);hammerSoldIds.Add(kv.Key);}
      foreach(var r in list)if(!hammerSoldIds.Contains(r.Id))hammerScreenSeen[r.Id]=r;
      return list.OrderByDescending(r=>r.Stars).ThenByDescending(r=>r.Grade).ThenByDescending(r=>r.Level).ThenBy(r=>r.Slot).ThenByDescending(r=>r.Id).ToList();
    }
    void BindHammerGrid(){
      if((hammerGrid==null||hammerGrid.IsDisposed)&&(hammerCards==null||hammerCards.IsDisposed))return;
      var map=new Dictionary<long,RuneRow>();foreach(var r in all)if(!map.ContainsKey(r.Id))map[r.Id]=r;
      if(hammerSlotOrder==null){var seeded=new List<RuneRow>();foreach(long id in hammerShownIds){RuneRow found;if(map.TryGetValue(id,out found))seeded.Add(found);}seeded=SortHammerRows(seeded);hammerSlotOrder=new List<long>();foreach(var r in seeded){hammerSlotOrder.Add(r.Id);hammerSeen[r.Id]=r;}}
      var rows=new List<RuneRow>();var live=new List<RuneRow>();
      foreach(long id in hammerSlotOrder){RuneRow found;if(map.TryGetValue(id,out found)){hammerSeen[id]=found;rows.Add(found);live.Add(found);}}
      if(live.Count==0||live.Count(HammerNeedsDecision)==0){ClearHammerBatch();CloseHammerQuiet();return;}
      var ordered=HammerScreenOrder(rows);var spotOf=new Dictionary<long,string>();for(int k=0;k<ordered.Count;k++)spotOf[ordered[k].Id]=string.Format(CultureInfo.InvariantCulture,Loc.T("game_spot"),k/5+1,k%5+1);var shown=ordered.Where(r=>!hammerSoldIds.Contains(r.Id)).ToList();hammerBoundRows.Clear();hammerBoundRows.AddRange(shown);
      int sell=live.Count(r=>r.Action=="Sell"),pwr=live.Count(r=>r.Action=="Pwr up"),kept=live.Count(r=>r.Action=="Keep");
      if(hammerTitle!=null)hammerTitle.Text=string.Format(Loc.T("hammer_head"),sell,pwr,kept);
      if(hammerDecisionForm!=null)hammerDecisionForm.Text=string.Format(Loc.T("hammer_title"),rows.Count);
      if(hammerCards!=null&&!hammerCards.IsDisposed){hammerCards.Visible=runeCardMode;hammerCards.SetRows(shown);}
      if(hammerGrid!=null&&!hammerGrid.IsDisposed){hammerGrid.Visible=!runeCardMode;hammerGrid.DataSource=shown.Select(x=>new{Action=x.Action,Rune="",Main=x.MainDisplay,Subs=x.Subs==null?"":string.Join("  •  ",x.Subs.Select(s=>s.Display).ToArray()),Potential=x.Potential.ToString("0.000"),Preset=x.BestBuild,GameSpot=spotOf.ContainsKey(x.Id)?spotOf[x.Id]:""}).ToList();}
    }
    void PaintHammerRuneCell(object sender,DataGridViewCellPaintingEventArgs e){if(e.RowIndex<0||e.ColumnIndex!=1||hammerGrid==null||hammerGrid.IsDisposed)return;if(e.RowIndex>=hammerBoundRows.Count)return;var r=hammerBoundRows[e.RowIndex];if(r==null)return;bool selected=(e.State&DataGridViewElementStates.Selected)!=0;e.PaintBackground(e.CellBounds,selected);e.Paint(e.CellBounds,DataGridViewPaintParts.Border);e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;Image preview=LoadCroquis3dPreview(r.Set,r.Slot,CroquisPaintGrade(r.Grade,r.Level),r.Ancient);if(preview!=null){int pad=r.Ancient?2:6;Size destSize=CroquisIconPaintSize(preview,r.Ancient?LoadCroquis3dPreview(r.Set,r.Slot,CroquisPaintGrade(r.Grade,r.Level),false):null,Math.Max(24,e.CellBounds.Width-pad),Math.Max(24,e.CellBounds.Height-pad));var dest=new Rectangle(e.CellBounds.X+(e.CellBounds.Width-destSize.Width)/2,e.CellBounds.Y+(e.CellBounds.Height-destSize.Height)/2,destSize.Width,destSize.Height);e.Graphics.DrawImage(preview,dest);DrawRuneCellOverlays(e.Graphics,e.CellBounds,r);}e.Handled=true;}
    Point ClampHammerPos(Point p){Rectangle area=Screen.PrimaryScreen.WorkingArea;foreach(var s in Screen.AllScreens)if(s.WorkingArea.Contains(p)){area=s.WorkingArea;break;}int x=Math.Max(area.Left,Math.Min(p.X,area.Right-120));int y=Math.Max(area.Top,Math.Min(p.Y,area.Bottom-80));return new Point(x,y);}
    void ShowRefinementDecision(ReappraisalComparison c){if(refineDecisionForm!=null&&!refineDecisionForm.IsDisposed)refineDecisionForm.Close();var f=new Form{Text=Loc.T("refine_title"),Size=new Size(540,300),StartPosition=FormStartPosition.Manual,TopMost=true,BackColor=Color.FromArgb(7,18,30),ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedToolWindow,ShowInTaskbar=false};refineDecisionForm=f;f.FormClosed+=(s,e)=>{if(refineDecisionForm==f)refineDecisionForm=null;};var area=Screen.PrimaryScreen.WorkingArea;f.Location=new Point(area.Right-f.Width-20,area.Top+20);string verdict=c.TakeAfter?Loc.T("take_new"):Loc.T("keep_current");Color verdictColor=c.TakeAfter?Color.FromArgb(30,235,155):Color.FromArgb(255,190,60);var title=new Label{Text=verdict,ForeColor=verdictColor,Font=new Font("Segoe UI",17,FontStyle.Bold),AutoSize=false,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Top,Height=52};var beforeLabel=new Label{Text=Loc.T("before_refine")+"\r\nPotential  "+c.BeforePotential.ToString("0.000")+"\r\n"+Loc.T("preset_colon",c.BeforePreset)+"\r\n"+c.BeforeStats,Font=new Font("Segoe UI",10),AutoSize=false,Location=new Point(18,62),Size=new Size(245,155),Padding=new Padding(8),BackColor=Color.FromArgb(13,30,45)};var afterLabel=new Label{Text=Loc.T("after_refine")+"\r\nPotential  "+c.AfterPotential.ToString("0.000")+"\r\n"+Loc.T("preset_colon",c.AfterPreset)+"\r\n"+c.AfterStats,Font=new Font("Segoe UI",10),AutoSize=false,Location=new Point(272,62),Size=new Size(245,155),Padding=new Padding(8),BackColor=Color.FromArgb(13,30,45)};var close=new Button{Text=Loc.T("close"),Location=new Point(397,228),Size=new Size(120,30),BackColor=Color.FromArgb(180,45,65),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};close.Click+=(s,e)=>f.Close();f.Controls.Add(title);f.Controls.Add(beforeLabel);f.Controls.Add(afterLabel);f.Controls.Add(close);f.Show(this);}
    void ShowRuneChoiceDecision(RuneChoiceComparison comparison){if(comparison==null||comparison.Choices==null||comparison.Choices.Count==0)return;
      // Sauve la signature deja consommee (RuneEngine.CompareRuneChoice l'a ajoutee) tout de
      // suite, pas seulement a la fermeture de l'appli — protege meme apres un crash/coupure.
      // Ferme aussi un ancien popup de coffre encore ouvert (jamais traite) avant d'en ouvrir un
      // nouveau, pour ne pas en accumuler qui reviennent au premier plan (TopMost) sans prevenir.
      SaveRuneChoiceSeen();if(runeChoiceForm!=null&&!runeChoiceForm.IsDisposed)runeChoiceForm.Close();
      var f=new Form{Text=Loc.T("chest_title",comparison.Choices.Count),Icon=Icon,Size=new Size(1120,520),StartPosition=FormStartPosition.CenterScreen,TopMost=true,BackColor=Bg,ForeColor=Color.White};runeChoiceForm=f;f.FormClosed+=(s,e)=>{if(runeChoiceForm==f)runeChoiceForm=null;};var title=new Label{Text=Loc.T("chest_head"),Dock=DockStyle.Top,Height=62,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.FromArgb(255,184,45),Font=new Font("Segoe UI Semibold",18)};var g=new BufferedGrid{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,BackgroundColor=Bg,GridColor=Color.FromArgb(45,65,82),SelectionMode=DataGridViewSelectionMode.FullRowSelect,RowTemplate={Height=56}};g.EnableHeadersVisualStyles=false;g.ColumnHeadersHeight=42;g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",11),SelectionBackColor=Teal};g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,SelectionBackColor=Color.FromArgb(26,70,83),Font=new Font("Segoe UI",10)};string[] heads={Loc.T("chest_rank"),Loc.T("col_rune"),Loc.T("col_main"),Loc.T("chest_subs"),Loc.T("col_potential"),Loc.T("col_preset"),Loc.T("chest_advice")};string[] props={"Rank","Rune","Main","Subs","Potential","Preset","Advice"};int[] widths={90,190,150,330,105,150,115};for(int i=0;i<heads.Length;i++)g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=heads[i],DataPropertyName=props[i],Width=widths[i]});int rank=0;g.DataSource=comparison.Choices.Select(x=>new{Rank=++rank,Rune=x.Set+" • slot "+x.Slot+" • "+x.Quality,Main=x.MainDisplay,Subs=string.Join("  •  ",x.Subs.Select(s=>s.BaseDisplay)),Potential=x.Potential.ToString("0.000"),Preset=x.BestBuild,Advice=rank==1?Loc.T("take"):"—"}).ToList();f.Controls.Add(g);f.Controls.Add(title);f.Shown+=(s,e)=>BringRuneChoiceForward(f);f.Show(this);BringRuneChoiceForward(f);}
    void BringRuneChoiceForward(Form f){
      if(f==null||f.IsDisposed)return;
      try{
        f.TopMost=true;f.ShowInTaskbar=true;f.WindowState=FormWindowState.Normal;f.Activate();f.BringToFront();
        keybd_event(0x12,0,0,UIntPtr.Zero);ShowWindow(f.Handle,9);SetForegroundWindow(f.Handle);keybd_event(0x12,0,2,UIntPtr.Zero);
      }catch{}
    }
    string ReadLiveLogTail(){
      if(string.IsNullOrWhiteSpace(liveLogPath)||!File.Exists(liveLogPath))return "";
      try{
        using(var fs=new FileStream(liveLogPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
          long take=Math.Min(fs.Length,16000000);fs.Seek(fs.Length-take,SeekOrigin.Begin);
          using(var sr=new StreamReader(fs,Encoding.UTF8,true,4096,true)){sr.ReadLine();return sr.ReadToEnd();}
        }
      }catch{return "";}
    }
    static string ExtractLastCommandJson(string text,string command){
      if(string.IsNullOrEmpty(text)||string.IsNullOrEmpty(command))return "";
      string needle="\"command\":\""+command+"\"";
      int hit=text.LastIndexOf(needle,StringComparison.Ordinal);
      if(hit<0)return "";
      int start=text.LastIndexOf('{',hit);if(start<0)return "";
      return SliceJsonObject(text,start);
    }
    static string SliceJsonObject(string text,int start){
      int depth=0;bool inStr=false;bool esc=false;
      for(int i=start;i<text.Length;i++){
        char c=text[i];
        if(inStr){if(esc)esc=false;else if(c=='\\')esc=true;else if(c=='"')inStr=false;continue;}
        if(c=='"'){inStr=true;continue;}
        if(c=='{')depth++;else if(c=='}'){depth--;if(depth==0)return text.Substring(start,i-start+1);}
      }
      return "";
    }
    static bool MailChoiceAlreadyTaken(string signature,string tail){
      if(string.IsNullOrEmpty(signature)||string.IsNullOrEmpty(tail))return false;
      string[] rids=signature.Split(',');
      for(int i=0;i<rids.Length;i++){
        string rid=rids[i];if(rid.Length==0)continue;
        if(tail.IndexOf("\"selected_rid\":"+rid,StringComparison.Ordinal)>=0)return true;
        if(tail.IndexOf("\"selected_rid\":\""+rid+"\"",StringComparison.Ordinal)>=0)return true;
      }
      return false;
    }
    bool TryShowPendingFromJson(string json,string tail){
      if(string.IsNullOrEmpty(json))return false;
      var choice=RuneEngine.CompareRuneChoice(all,json,false);
      if(choice==null||choice.Choices==null||choice.Choices.Count==0)return false;
      if(MailChoiceAlreadyTaken(choice.Signature,tail))return false;
      ShowRuneChoiceDecision(choice);
      return true;
    }
    void TryShowPendingMailRuneChoice(){
      try{
        string tail=ReadLiveLogTail();
        if(string.IsNullOrEmpty(tail))return;
        if(TryShowPendingFromJson(ExtractLastCommandJson(tail,"GetMailList"),tail))return;
        TryShowPendingFromJson(ExtractLastCommandJson(tail,"ReceiveMail"),tail);
      }catch{}
    }
    void QueueJson(string path){
      if(IsIgnoredJson(path)||!File.Exists(path))return;
      if(InvokeRequired){
        try{BeginInvoke((MethodInvoker)delegate{QueueJson(path);});}catch{}
        return;
      }
      pendingJson=path;jsonDebounce.Stop();jsonDebounce.Start();status.Text=Loc.T("status_json_detected");
    }
    void PollJsonExports(){
      try{
        FileInfo best=null;
        Action<string> consider=p=>{
          if(IsIgnoredJson(p)||!File.Exists(p))return;
          var f=new FileInfo(p);
          if(f.Length<=100000)return;
          if(best==null||f.LastWriteTimeUtc>best.LastWriteTimeUtc||(f.LastWriteTimeUtc==best.LastWriteTimeUtc&&f.Length>best.Length))best=f;
        };
        consider(currentFile);consider(ReadLastJsonPath());
        string folder=DefaultExportFolder();
        if(Directory.Exists(folder)){
          var f=new DirectoryInfo(folder).GetFiles("*.json").Where(x=>x.Length>100000).OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
          if(f!=null)consider(f.FullName);
        }
        if(best==null)return;
        if(best.FullName.Equals(currentFile,StringComparison.OrdinalIgnoreCase)&&best.LastWriteTimeUtc<=lastAutoImport&&best.Length==lastImportLength){jsonPollPath="";jsonPollSize=-1;return;}
        if(!best.FullName.Equals(jsonPollPath,StringComparison.OrdinalIgnoreCase)||best.Length!=jsonPollSize){jsonPollPath=best.FullName;jsonPollSize=best.Length;return;}
        QueueJson(best.FullName);
      }catch{}
    }
    void ImportPendingJson(){
      jsonDebounce.Stop();string path=pendingJson;pendingJson="";
      if(IsIgnoredJson(path)||!File.Exists(path))return;
      try{
        long len;DateTime write;
        using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){len=fs.Length;if(len==0){pendingJson=path;jsonDebounce.Start();return;}}
        write=File.GetLastWriteTimeUtc(path);
        if(path.Equals(currentFile,StringComparison.OrdinalIgnoreCase)&&write<=lastAutoImport&&len==lastImportLength)return;
        if(!LoadFile(path,false)){pendingJson=path;jsonDebounce.Start();return;}
        status.Text=Loc.T("status_json_imported",all.Count.ToString("N0"),Path.GetFileName(path));
      }catch(IOException){pendingJson=path;jsonDebounce.Start();}
      catch(UnauthorizedAccessException){pendingJson=path;jsonDebounce.Start();}
    }
    bool LoadFile(string f){return LoadFile(f,false);}
    bool LoadFile(string f,bool restoreLive){try{UseWaitCursor=true;status.Text=Loc.T("status_importing");Application.DoEvents();var sw=Stopwatch.StartNew();var perfLoad=Perf.T("LoadFile total");hiddenUpgradeIds.Clear();RuneEngine.ResetLiveSkillUnits();using(Perf.T("LoadFile: RuneEngine.Import"))all=RuneEngine.Import(f,all);using(Perf.T("LoadFile: LoadSavedStock"))LoadSavedStock(f);using(Perf.T("LoadFile: LoadLiveChanges"))LoadLiveChanges(f,restoreLive);if(!restoreLive)SaveLiveChanges(true);using(Perf.T("LoadFile: Calculate (2e)"))RuneEngine.Calculate(all);if(restoreLive)LoadUpgradeCaps(f);else{upgradeCaps.Clear();craftPotentials.Clear();}using(Perf.T("LoadFile: ApplyRetentionRules"))RuneEngine.ApplyRetentionRules(all);currentFile=f;using(Perf.T("LoadFile: RememberJson"))RememberJson(f);try{var fi=new FileInfo(f);lastAutoImport=fi.LastWriteTimeUtc;lastImportLength=fi.Length;}catch{}using(Perf.T("LoadFile: WB sale protection"))RefreshWorldBossSaleProtection();using(Perf.T("LoadFile: RefreshRtaSavedStatus"))RefreshRtaSavedStatus(f);RefreshReappBadges();using(Perf.T("LoadFile: RefreshSkillUpSummary"))RefreshSkillUpSummary();using(Perf.T("LoadFile: RefreshUpgradeBadge"))RefreshUpgradeBadge();using(Perf.T("LoadFile: RefreshSpdRankBadge"))RefreshSpdRankBadge();RuneEngine.ReleaseJsonCache();using(Perf.T("LoadFile: FillFilters"))FillFilters(false);using(Perf.T("LoadFile: SortObtained"))SortObtained();QueueWorldBossRealtimeCalculation();perfLoad.Dispose();status.Text=Loc.T("status_imported",all.Count.ToString("N0"),sw.Elapsed.TotalSeconds.ToString("0.0"),RuneEngine.LimiteRunesConservees.ToString("N0"),RuneEngine.SeuilApres12.ToString("0.###"),Path.GetFileName(f));return true;}catch(Exception ex){MessageBox.Show(Loc.T("status_import_fail",ex.Message),"Rune Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);return false;}finally{UseWaitCursor=false;}}
    void RefreshReappBadges(){reappNormalBadge.Text="x"+RuneEngine.ReappNormal;reappAncientBadge.Text="x"+RuneEngine.ReappAncient;refinementBadge.Text="x"+RuneEngine.RefinementStones;reappNormalBadge.BringToFront();reappAncientBadge.BringToFront();refinementBadge.BringToFront();SetActionBorder(reevalButton,RuneEngine.ReappNormal>0||RuneEngine.ReappAncient>0);SetActionBorder(refinementButton,RuneEngine.RefinementStones>0);}
    void RefreshSkillUpSummary(){if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile))return;string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog))return;try{var roster=RuneEngine.LoadSkillUpRoster(currentFile,catalog);skillGroups=RuneEngine.AnalyzeSkillUps(roster);skillFamilies=RuneEngine.AnalyzeSkillUpFamilies(roster);skillGroups5=RuneEngine.AnalyzeSkillUps5(roster);skillGroupsRevision++;RefreshSkillUpBadge();}catch{}}
    void RefreshSkillUpBadge(){RefreshSkillUp5Badge();if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){SetCountAlert(skillButton,skillBadge,0);return;}int count=RuneEngine.SkillUpStockIncluded(currentFile)?WithoutHiddenFodder(skillGroups.Where(x=>!hiddenSkillTargetIds.Contains(x.Target.MasterId))).Sum(x=>x.UsableUpgrades):-1;SetCountAlert(skillButton,skillBadge,count>0?count:0);}
    void RefreshUpgradeBadge(){using(RuneEngine.StockSnapshot()){RefreshUpgradeBadgeCore();}}
    void RefreshUpgradeBadgeCore(){int count=all.Count(r=>r.Level>=12&&r.Action!="Sell"&&r.Potential>=RuneEngine.SellThreshold(r)&&!hiddenUpgradeIds.Contains(r.Id)&&HasAvailableImprovement(r));SetCountAlert(improveButton,improveBadge,count);}
    // Notification "nouveau record SPD" : compare le SPD max actuel de chaque slot+set au
    // dernier etat vu (spdSeenBest, persiste sur disque). Si une rune montee ameliore le SPD
    // max d'un slot, ce slot compte dans le badge et le contour du bouton passe rouge — meme
    // cadre/fonctionnement que les autres boutons (improveBadge etc). Se remet a zero des que
    // Jeremy ouvre le Classement SPD (notification consultee).
    void RefreshSpdRankBadge(){
      if(all.Count==0){SetCountAlert(spdRankButton,spdRankBadge,0);return;}
      var current=CurrentSpdBestMap();
      if(spdSeenBest.Count==0)spdSeenBest=new Dictionary<string,double>(current,StringComparer.OrdinalIgnoreCase);
      int count=0;foreach(var kv in current){double prev;if(!spdSeenBest.TryGetValue(kv.Key,out prev)||kv.Value>prev)count++;}
      SetCountAlert(spdRankButton,spdRankBadge,count);
    }
    void LoadSpdSeenBest(){spdSeenBest.Clear();if(!File.Exists(SpdBestSavePath))return;try{foreach(string line in File.ReadAllLines(SpdBestSavePath)){string[] p=line.Split('\t');double v;if(p.Length==3&&double.TryParse(p[2],NumberStyles.Any,CultureInfo.InvariantCulture,out v))spdSeenBest[p[0]+"|"+p[1]]=v;}}catch{}}
    void SaveSpdSeenBest(){try{File.WriteAllLines(SpdBestSavePath,spdSeenBest.Select(kv=>{int bar=kv.Key.IndexOf('|');return kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+kv.Value.ToString(CultureInfo.InvariantCulture);}));}catch{}}
    // Demande Jeremy 2026-09-16 : un coffre "choisis 1 rune" deja traite il y a une semaine est
    // ressorti pendant une session de farm. La deduplication (RuneEngine.SeenRuneChoices) doit
    // survivre aux redemarrages de l'appli, sinon un rechargement repart de zero et peut rejouer
    // un vieux coffre. Persiste juste les signatures (memes rune_id reels tries).
    void LoadRuneChoiceSeen(){RuneEngine.SeenRuneChoices.Clear();if(!File.Exists(RuneChoiceSeenSavePath))return;try{foreach(string line in File.ReadAllLines(RuneChoiceSeenSavePath))if(!string.IsNullOrWhiteSpace(line))RuneEngine.SeenRuneChoices.Add(line.Trim());}catch{}}
    void SaveRuneChoiceSeen(){try{File.WriteAllLines(RuneChoiceSeenSavePath,RuneEngine.SeenRuneChoices);}catch{}}
    void FillFilters(){FillFilters(true);}
    void FillFilters(bool refresh){bool outer=fillingFilters;fillingFilters=true;if(!outer)filterRefreshWanted=false;try{FillFiltersCore();}finally{fillingFilters=outer;}if(outer)return;if(filterRefreshWanted&&refresh)RefreshGrid();filterRefreshWanted=false;}
    void FillFiltersCore(){int setI=set.SelectedIndex,slotI=slot.SelectedIndex,actionI=action.SelectedIndex,buildI=build.SelectedIndex,typeI=runeType.SelectedIndex;Fill(set,Loc.T("filter_all_sets"),all.Select(x=>x.Set));Fill(action,Loc.T("filter_all_actions"),new[]{"Keep","Pwr up","Sell"});Fill(build,Loc.T("filter_all_presets"),all.Select(x=>x.BestBuild));slot.Items.Clear();slot.Items.Add(Loc.T("filter_all_slots"));for(int i=1;i<=6;i++)slot.Items.Add("Slot "+i);runeType.Items.Clear();runeType.Items.Add(Loc.T("filter_all_runes"));runeType.Items.Add(Loc.T("filter_normal"));runeType.Items.Add(Loc.T("filter_ancient"));runeType.Items.Add(Loc.T("filter_decks"));Action<ComboBox,int> pick=(c,i)=>{if(c.Items.Count==0)return;c.SelectedIndex=Math.Max(0,Math.Min(c.Items.Count-1,i));};pick(set,setI);pick(slot,slotI);pick(action,actionI);pick(build,buildI);pick(runeType,typeI);}
    void Fill(ComboBox c,string first,IEnumerable<string> vals){c.Items.Clear();c.Items.Add(first);var items=vals.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToList();if(c==set)items=items.OrderBy(x=>RuneEngine.SetOrder(x)).ThenBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();else items=items.OrderBy(x=>x).ToList();foreach(var v in items)c.Items.Add(v);c.SelectedIndex=0;}
    // Demande Jeremy : bouton TRI REFINEMENT limite a ces 4 sets seulement (Violent, Swift,
    // Will, Despair), meme si CanRefine() (utilise pour le calcul global de RefinementGain)
    // reste valable pour tous les sets.
    static readonly HashSet<string> RefinementAllowedSets=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Violent","Swift","Will","Despair"};
    // Regroupe les 3 conditions du bouton TRI REFINEMENT (set autorisé, slot != 2, aucune
    // sous-stat flat) en une seule methode partagee — reutilisee aussi par ShowSpdRanking().
    static bool IsRefinementEligible(RuneRow r){return RuneEngine.CanRefine(r)&&RefinementAllowedSets.Contains(r.Set)&&r.Slot!=2&&!r.Subs.Any(x=>x.Stat=="HP+"||x.Stat=="Atk+"||x.Stat=="Def+");}
    // SPD "de base" (hors meule/Grind) : Main + Innate + toutes les sous-stats SPD. Demande
    // Jeremy pour reperer, par set+slot, la ou le SPD manque le plus avant de reorienter la
    // recommandation de refinement (actuellement basee sur le Potential moyen) vers le SPD.
    static double SpdBase(RuneRow r){double v=0;if(r.Main=="Spd")v+=r.MainValue;if(r.Innate=="Spd")v+=r.InnateValue;foreach(var sub in r.Subs)if(sub.Stat=="Spd")v+=sub.Value;return v;}
    static double SpdWithGrind(RuneRow r){double v=SpdBase(r);foreach(var sub in r.Subs)if(sub.Stat=="Spd")v+=sub.Grind;return v;}
    IEnumerable<RuneRow> Filter(){RefreshWorldBossSaleProtection();IEnumerable<RuneRow> q=all;bool selling=Convert.ToString(action.SelectedItem)=="Sell";string s=search.Text.Trim();int exactLevel;
      // "violent slot 1" (nom de set + "slot" + numero) : filtre ce set+slot precis et trie
      // par SPD (base, hors meule) decroissant — outil de verification manuelle demande par
      // Jeremy, pour qu'il puisse lui-meme controler quelle rune est la plus rapide sur un
      // slot/set donne (sans les exclusions specifiques a TRI REFINEMENT ou au Classement
      // SPD, qui se sont plantees plusieurs fois : gemme, antique, sous-stat flat...). Ce
      // resultat ignore volontairement les autres filtres (set/slot/action/etc.) — recherche
      // prioritaire, court-circuite le reste de Filter().
      int slotIdx=s.ToLowerInvariant().IndexOf("slot");
      if(slotIdx>=0){
        string afterSlot=s.Substring(slotIdx+4).Trim();
        int digitCount=0;while(digitCount<afterSlot.Length&&char.IsDigit(afterSlot[digitCount]))digitCount++;
        int spdSearchSlot;
        if(digitCount>0&&int.TryParse(afterSlot.Substring(0,digitCount),out spdSearchSlot)&&spdSearchSlot>=1&&spdSearchSlot<=6){
          string setToken=s.Substring(0,slotIdx).Trim();
          string matchedSet=setToken.Length>0?all.Select(r=>r.Set).Distinct().FirstOrDefault(name=>name.IndexOf(setToken,StringComparison.OrdinalIgnoreCase)>=0):null;
          var spdQuery=all.Where(r=>r.Slot==spdSearchSlot);
          if(matchedSet!=null)spdQuery=spdQuery.Where(r=>r.Set.Equals(matchedSet,StringComparison.OrdinalIgnoreCase));
          return spdQuery.OrderByDescending(r=>SpdBase(r));
        }
      }
      // "+9", "+12", "+0" : recherche exacte du niveau de la rune (+0 a +15) au lieu d'une
      // recherche texte substring — demande Jeremy pour filtrer par niveau precis.
      if(s.Length>0&&s[0]=='+'&&int.TryParse(s.Substring(1),out exactLevel))q=q.Where(r=>r.Level==exactLevel);
      else if(s.Length>0)q=q.Where(r=>(r.Rune+" "+r.Main+" "+r.Innate+" "+r.Stat1+" "+r.Stat2+" "+r.Stat3+" "+r.Stat4+" "+r.Marker).IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0);if(set.SelectedIndex>0)q=q.Where(r=>r.Set==(string)set.SelectedItem);if(slot.SelectedIndex>0)q=q.Where(r=>r.Slot==slot.SelectedIndex);if(action.SelectedIndex>0)q=q.Where(r=>r.Action==(string)action.SelectedItem);if(build.SelectedIndex>0)q=q.Where(r=>r.BestBuild==(string)build.SelectedItem);if(runeType.SelectedIndex==1)q=q.Where(r=>!r.Ancient);else if(runeType.SelectedIndex==2)q=q.Where(r=>r.Ancient);else if(runeType.SelectedIndex==3)q=q.Where(r=>(r.Marker??"").IndexOf("Deck",StringComparison.OrdinalIgnoreCase)>=0);if(!selling&&(viewMode=="potential"||viewMode=="upgrade"))q=q.Where(r=>r.Action!="Sell");if(viewMode=="potential")q=q.Where(r=>r.Level>=12);if(!selling&&viewMode=="upgrade")q=q.Where(r=>r.Potential>=RuneEngine.SellThreshold(r.Set,r.Slot)).Where(r=>r.Level>=12).Where(r=>!hiddenUpgradeIds.Contains(r.Id)).Where(HasAvailableImprovement);if(viewMode=="refinement"){IEnumerable<RuneRow> refs=RefinementTargetsInPriorityOrder();if(selling)refs=refs.Where(r=>r.Action=="Sell");return refs;}if(!selling&&viewMode=="reeval")return ReevalTargetsInPriorityOrder(q);return potentialDesc?q.OrderByDescending(r=>r.Potential):q.OrderBy(r=>r.Potential);}
    void RefreshGrid(){if(grid.Columns.Count==0||grid.IsDisposed)return;var perfRg=Perf.T("RefreshGrid");RefreshWorldBossSaleProtection();ConfigureGridForView();List<RuneRow> q;using(Perf.T("RefreshGrid: Filter"))q=Filter().ToList();grid.AutoGenerateColumns=false;using(Perf.T("RefreshGrid: BindRuneRows"))BindRuneRows(q);perfRg.Dispose();counters.Text=Loc.T("counters",all.Count.ToString("N0"),all.Count(x=>x.Action=="Keep").ToString("N0"),all.Count(x=>x.Action=="Pwr up").ToString("N0"),all.Count(x=>x.Action=="Sell").ToString("N0"),q.Count.ToString("N0"));PlaceFilterCounters();FitColumns();}
    void AssignGameSpots(){if(all==null)return;var order=all.OrderByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();for(int i=0;i<order.Count;i++){if(order[i]==null)continue;order[i].GameSpot=string.Format(CultureInfo.InvariantCulture,Loc.T("game_spot"),i/13+1,i%13+1);}}
    void BindRuneRows(object data){using(Perf.T("Bind: AssignGameSpots"))AssignGameSpots();grid.RowTemplate.Height=56;using(Perf.T("Bind: grid DataSource")){grid.DataSource=null;grid.DataSource=data;}using(Perf.T("Bind: ApplyRuneRowHeight"))ApplyRuneRowHeight();var list=data as List<RuneRow>;if(list==null){list=new List<RuneRow>();var en=data as System.Collections.IEnumerable;if(en!=null)foreach(object x in en){var r=x as RuneRow;if(r!=null)list.Add(r);}}using(Perf.T("Bind: cartes SetRows"))if(runeCards!=null)runeCards.SetRows(list);using(Perf.T("Bind: ApplyRuneCardMode"))ApplyRuneCardMode();}
    void ApplyRuneCardMode(){bool showGrid=!runeCardMode;bool wasHidden=grid!=null&&!grid.Visible;if(runeCards!=null)runeCards.Visible=runeCardMode;if(grid!=null)grid.Visible=showGrid;if(cardModeButton!=null)cardModeButton.Text=Loc.T(runeCardMode?"list_view":"card_view");if(runeCardMode&&runeCards!=null)runeCards.Invalidate();if(showGrid&&wasHidden)ScheduleFitColumns();if(hammerDecisionForm!=null&&!hammerDecisionForm.IsDisposed)RefreshOpenHammer();ApplyArtCardMode();}
    Image LoadCardIcon(RuneRow r){if(r==null)return null;return LoadCroquis3dPreview(r.Set,r.Slot,CroquisPaintGrade(r.Grade,r.Level),r.Ancient);}
    Image LoadCardFace(RuneRow r){if(r==null||r.EquippedMasterId<=0)return null;return WorldBossMonsterIcon(r.EquippedMasterId,"","");}
    string CardPreset(RuneRow r){if(r==null)return "";return viewMode=="refinement"?(r.RefinementPreset??""):(r.BestBuild??"");}
    void PaintCardStatLine(Graphics g,RuneRow r,SubStat s,Rectangle line,Font font,Color normal){
      if(r==null||s==null)return;
      string text=s.Display,first=text,grind="";
      int cut=text.LastIndexOf(" (+",StringComparison.Ordinal);
      if(cut>=0){first=text.Substring(0,cut);grind=text.Substring(cut);}
      Color firstColor=s.Gemmed?CraftValueColor(s.Value,MaxGemViolet(s.Stat,r.Ancient),MaxGemLegendary(s.Stat,r.Ancient)):normal;
      Color grindColor=s.Grind!=0?CraftValueColor(s.Grind,MaxGrindViolet(s.Stat,r.Ancient),MaxGrind(s.Stat,r.Ancient)):Color.FromArgb(45,210,115);
      using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
        fmt.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
        fmt.Alignment=StringAlignment.Near;
        fmt.LineAlignment=StringAlignment.Center;
        SizeF a=g.MeasureString(first,font,1000,fmt);
        SizeF b=grind.Length==0?SizeF.Empty:g.MeasureString(grind,font,1000,fmt);
        bool replaced=r.RecommendSource==s.Stat&&r.RecommendTarget!=s.Stat&&r.RecommendTarget.Length>0;
        float x=line.X;
        float y=line.Y+line.Height/2f;
        if(!replaced&&CanUseGrind(r,s)){
          int bw=Math.Min(line.Width+8,(int)Math.Ceiling(a.Width+b.Width)+10);
          var border=new Rectangle(line.X-5,line.Y+1,Math.Max(12,bw),Math.Max(8,line.Height-2));
          using(var p=new Pen(Color.FromArgb(34,211,238),1.5f))g.DrawRectangle(p,border);
        }
        using(var br=new SolidBrush(firstColor))g.DrawString(first,font,br,x,y,fmt);
        if(grind.Length>0)using(var br=new SolidBrush(grindColor))g.DrawString(grind,font,br,x+a.Width,y,fmt);
      }
    }
    void PaintCardRecommendation(Graphics g,RuneRow r,Rectangle line,Font font){
      if(r==null)return;
      string text=r.Recommendation??"";
      if(text.Length==0)return;
      Color normal=Color.FromArgb(236,228,210);
      var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
      int arrow=text.IndexOf(" → ",StringComparison.Ordinal);
      if(arrow<0){TextRenderer.DrawText(g,text,font,line,normal,flags|TextFormatFlags.EndEllipsis);return;}
      string left=text.Substring(0,arrow),middle=" → ",right=text.Substring(arrow+3);
      bool statChange=r.RecommendSource.Length>0&&r.RecommendTarget.Length>0&&r.RecommendSource!=r.RecommendTarget;
      string swap=statChange?"⇄ ":"";
      int swapW=swap.Length==0?0:TextRenderer.MeasureText(g,swap,font,new Size(int.MaxValue,line.Height),flags).Width;
      int leftW=TextRenderer.MeasureText(g,left,font,new Size(int.MaxValue,line.Height),flags).Width;
      int midW=TextRenderer.MeasureText(g,middle,font,new Size(int.MaxValue,line.Height),flags).Width;
      int rightW=TextRenderer.MeasureText(g,right,font,new Size(int.MaxValue,line.Height),flags).Width;
      int x=line.X;
      if(r.RecommendationInStock){
        int bw=Math.Min(line.Width,swapW+leftW+midW+rightW+12);
        var border=new Rectangle(line.X,line.Y+2,Math.Max(12,bw),Math.Max(8,line.Height-4));
        using(var p=new Pen(Color.FromArgb(239,68,68),1.5f))g.DrawRectangle(p,border);
        x=border.X+6;
      }
      int y=line.Y,w=Math.Max(1,line.Right-x),h=line.Height;
      if(swap.Length>0)DrawRecommendationPart(g,swap,font,Color.FromArgb(255,92,145),flags,ref x,y,ref w,h);
      var source=r.Subs==null?null:r.Subs.FirstOrDefault(s=>s.Stat==r.RecommendSource);
      Color leftColor=source!=null&&source.Gemmed?CraftValueColor(source.Value,MaxGemViolet(source.Stat,r.Ancient),MaxGemLegendary(source.Stat,r.Ancient)):Color.FromArgb(45,210,115);
      double targetValue=RecommendationValue(right);
      Color rightColor=r.RecommendTarget.Length>0?CraftValueColor(targetValue,MaxGemViolet(r.RecommendTarget,r.Ancient),MaxGemLegendary(r.RecommendTarget,r.Ancient)):normal;
      DrawRecommendationPart(g,left,font,leftColor,flags,ref x,y,ref w,h);
      DrawRecommendationPart(g,middle,font,normal,flags,ref x,y,ref w,h);
      DrawRecommendationPart(g,right,font,rightColor,flags|TextFormatFlags.EndEllipsis,ref x,y,ref w,h);
    }
    void ShowCardUpgradeMenu(RuneRow r){if(r==null||viewMode!="upgrade")return;var menu=new ContextMenuStrip{BackColor=Panel,ForeColor=Color.White,ShowImageMargin=false,Font=new Font("Segoe UI Semibold",10)};var item=new ToolStripMenuItem(Loc.T("hide_upgrade")){ForeColor=Color.FromArgb(255,120,120)};item.Click+=(s,a)=>{hiddenUpgradeIds.Add(r.Id);RefreshUpgradeBadge();RefreshGrid();status.Text=Loc.T("hide_upgrade_done");};menu.Items.Add(item);menu.Show(Cursor.Position);}
    // SharedRow : lire la hauteur sans "de-partager" chaque ligne (grid.Rows[i] cree un objet par ligne).
    void ApplyRuneRowHeight(){if(grid.IsDisposed)return;grid.RowTemplate.Height=56;for(int i=0;i<grid.Rows.Count;i++)if(grid.Rows.SharedRow(i).Height!=56)grid.Rows[i].Height=56;}
    void ConfigureGridForView(){bool refinement=viewMode=="refinement";var pot=grid.Columns["Potential"];pot.DataPropertyName="Potential";pot.HeaderText=Loc.T("col_potential");var gem=grid.Columns["Recommendation"];gem.DataPropertyName="Recommendation";gem.HeaderText=Loc.T("col_gem");var pre=grid.Columns["BestBuild"];pre.DataPropertyName=refinement?"RefinementPreset":"BestBuild";pre.HeaderText=refinement?Loc.T("col_refine_preset"):Loc.T("col_preset");}
    void SortObtained(){viewMode="obtained";potentialDesc=false;ConfigureGridForView();var q=Filter().OrderByDescending(r=>r.Obtained).ThenByDescending(r=>r.Id).ToList();BindRuneRows(q);counters.Text=Loc.T("counters",all.Count.ToString("N0"),all.Count(x=>x.Action=="Keep").ToString("N0"),all.Count(x=>x.Action=="Pwr up").ToString("N0"),all.Count(x=>x.Action=="Sell").ToString("N0"),q.Count.ToString("N0"));PlaceFilterCounters();FitColumns();status.Text=Loc.T("status_obtained",q.Count.ToString("N0"));}
    void SortReeval(){viewMode="reeval";potentialDesc=true;ConfigureGridForView();var q=Filter().ToList();BindRuneRows(q);counters.Text=Loc.T("counters_reeval",all.Count.ToString("N0"),q.Count.ToString("N0"),RuneEngine.ReappNormal,RuneEngine.ReappAncient,q.Count.ToString("N0"));PlaceFilterCounters();FitColumns();status.Text=Loc.T("status_reeval",q.Count.ToString("N0"));}
    bool HasAvailableImprovement(RuneRow r){if(r.RecommendationInStock)return true;foreach(var s in r.Subs){bool replaced=r.RecommendSource==s.Stat&&r.RecommendTarget!=s.Stat;if(!replaced&&CanUseGrind(r,s))return true;}return false;}
    void ScheduleFitColumns(){if(grid==null||grid.IsDisposed)return;if(grid.IsHandleCreated)grid.BeginInvoke(new Action(FitColumns));else FitColumns();}
    // "Keep • Deck", "Pwr up • WB", "Keep • Auto CtD%"... : la raison d'auto-keep a cote de l'action (comme les artefacts)
    string RuneActionText(RuneRow r){string tag=RuneEngine.ActionTag(r);if(tag.Length==0)return r.Action;string lbl;switch(tag){case "deck":lbl=Loc.T("tag_deck");break;case "wb":lbl=Loc.T("tag_wb");break;case "reeval":lbl=Loc.T("tag_reeval");break;case "spd":lbl=Loc.T("tag_spd");break;case "Flat46Spd":lbl=Loc.T("tag_flat46");break;case "rule":lbl=Loc.T("tag_rule");break;default:lbl=Loc.T("tag_auto",tag);break;}return r.Action+" • "+lbl;}
    // memes polices que la grille des artefacts : Action en semi-gras, Potential en semi-gras +0,5 (couleur or)
    readonly Dictionary<float,Font> runeBoldCache=new Dictionary<float,Font>();
    Font RuneBold(DataGridView v,float plus){float k=(v.DefaultCellStyle.Font??Font).Size+plus;Font f;if(!runeBoldCache.TryGetValue(k,out f))runeBoldCache[k]=f=new Font("Segoe UI Semibold",k);return f;}
    string RuneActionTextAt(int row){try{var rr=grid.Rows[row].DataBoundItem as RuneRow;return rr==null?Convert.ToString(grid.Rows[row].Cells["Action"].Value):RuneActionText(rr);}catch{return "";}}
    void FitColumns(){if(grid==null||grid.Columns.Count==0||grid.IsDisposed||!grid.Visible||grid.ClientSize.Width<80)return;int[] caps={150,90,145,105,100,245,245,245,245,170,125,390,155};int vis=0;try{vis=grid.DisplayedRowCount(false);}catch{}int limit=Math.Min(grid.Rows.Count,Math.Max(36,vis+12));Font body=grid.DefaultCellStyle.Font,head=grid.ColumnHeadersDefaultCellStyle.Font;for(int c=0;c<grid.Columns.Count;c++){grid.Columns[c].Visible=true;grid.Columns[c].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;if(grid.Columns[c].Name=="Rune"){grid.Columns[c].Width=90;continue;}if(grid.Columns[c].Name=="GameSpot"){grid.Columns[c].Width=150;continue;}int w=TextRenderer.MeasureText(grid.Columns[c].HeaderText,head).Width+18;bool actionCol=grid.Columns[c].Name=="Action";Font mf=actionCol?RuneBold(grid,0):grid.Columns[c].Name=="Potential"?RuneBold(grid,0.5f):body;for(int r=0;r<limit;r++){object v=actionCol?(object)RuneActionTextAt(r):grid.Rows[r].Cells[c].Value;if(v!=null)w=Math.Max(w,TextRenderer.MeasureText(Convert.ToString(v),mf).Width+12);}grid.Columns[c].Width=Math.Min(caps[c],Math.Max(62,w));}int total=grid.Columns.Cast<DataGridViewColumn>().Sum(x=>x.Width);int spare=grid.ClientSize.Width-4-total;if(spare>0){int[] grow={5,6,7,8,11};int each=spare/grow.Length;foreach(int c in grow)grid.Columns[c].Width+=each;}}
    void FormatCell(object sender,DataGridViewCellFormattingEventArgs e){DataGridView view=sender as DataGridView;if(view==null)view=grid;if(view==null||view.IsDisposed||e.RowIndex<0||e.RowIndex>=view.Rows.Count)return;RuneRow r;try{r=view.Rows[e.RowIndex].DataBoundItem as RuneRow;}catch{return;}if(r==null)return;e.CellStyle.Padding=new Padding(4);bool orange=CroquisPaintGrade(r.Grade,r.Level)>=5;string col=e.ColumnIndex>=0&&e.ColumnIndex<view.Columns.Count?view.Columns[e.ColumnIndex].Name:"";if(r.Action=="Sell"){e.CellStyle.BackColor=Color.FromArgb(82,20,22);if(col=="Rune")e.CellStyle.ForeColor=orange?Color.FromArgb(255,116,22):Color.FromArgb(176,58,255);}if(col=="Action"){e.CellStyle.ForeColor=r.Action=="Sell"?Color.FromArgb(255,110,110):Color.FromArgb(22,210,119);e.CellStyle.SelectionForeColor=e.CellStyle.ForeColor;e.CellStyle.Font=RuneBold(view,0);string at=RuneActionText(r);if(at!=r.Action){e.Value=at;e.FormattingApplied=true;}}if(col=="Potential"){e.CellStyle.ForeColor=Color.FromArgb(238,214,166);e.CellStyle.SelectionForeColor=e.CellStyle.ForeColor;e.CellStyle.Font=RuneBold(view,0.5f);}if(col=="Rune"&&r.Action!="Sell")e.CellStyle.ForeColor=orange?Color.FromArgb(255,126,20):Color.FromArgb(183,58,255);if(col=="Recommendation"&&r.RecommendationInStock)e.CellStyle.ForeColor=Color.FromArgb(255,105,105);}
    bool IsGrindable(string s){return s=="HP+"||s=="HP%"||s=="Atk+"||s=="Atk%"||s=="Def+"||s=="Def%"||s=="Spd";}
    double MaxGrind(string s,bool a){if(s=="HP+")return a?610:550;if(s=="Atk+"||s=="Def+")return a?34:30;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?12:10;if(s=="Spd")return a?6:5;return 0;}
    double MaxGrindViolet(string s,bool a){if(s=="HP+")return a?460:400;if(s=="Atk+"||s=="Def+")return a?22:18;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?9:7;if(s=="Spd")return a?5:4;return 0;}
    double MaxGemViolet(string s,bool a){if(s=="HP+")return a?440:380;if(s=="Atk+"||s=="Def+")return a?30:26;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?13:11;if(s=="Spd")return a?9:8;if(s=="CtR%")return a?8:7;if(s=="CtD%")return a?10:8;if(s=="Res%"||s=="Acc%")return a?11:9;return 0;}
    double MaxGemLegendary(string s,bool a){if(s=="HP+")return a?640:580;if(s=="Atk+"||s=="Def+")return a?44:40;if(s=="HP%"||s=="Atk%"||s=="Def%")return a?15:13;if(s=="Spd")return a?11:10;if(s=="CtR%")return a?10:9;if(s=="CtD%")return a?12:10;if(s=="Res%"||s=="Acc%")return a?13:11;return 0;}
    Color CraftValueColor(double value,double violetMax,double legendaryMax){const double eps=.0001;if(legendaryMax>0&&value>=legendaryMax-eps)return Color.FromArgb(255,126,20);if(violetMax>0&&value>=violetMax-eps)return Color.FromArgb(183,58,255);return Color.FromArgb(52,160,255);}
    bool HasCraftGrade(RuneRow r,string type,string stat,int grade){return RuneEngine.StockCountDetail(r,type,stat,false,grade)>0||(!r.Ancient&&RuneEngine.StockCountDetail(r,type,stat,true,grade)>0);}
    bool CanUseGrind(RuneRow r,SubStat s){if(!IsGrindable(s.Stat))return false;if(HasCraftGrade(r,"Meule",s.Stat,5)&&s.Grind<MaxGrind(s.Stat,r.Ancient))return true;if(HasCraftGrade(r,"Meule",s.Stat,4)&&s.Grind<MaxGrindViolet(s.Stat,r.Ancient))return true;return false;}
    void PaintCraftBorder(object sender,DataGridViewCellPaintingEventArgs e){DataGridView view=sender as DataGridView;if(view==null)view=grid;if(view==null||view.IsDisposed||e.RowIndex<0||e.RowIndex>=view.Rows.Count||e.ColumnIndex<0||e.ColumnIndex>=view.Columns.Count)return;RuneRow r;try{r=view.Rows[e.RowIndex].DataBoundItem as RuneRow;}catch(ObjectDisposedException){return;}catch(ArgumentOutOfRangeException){return;}if(r==null)return;string colName=view.Columns[e.ColumnIndex].Name;if(colName=="Rune"){PaintRuneIcon(view,e,r);return;}if(colName=="MoyReason"){PaintMoyReason(e,r);return;}Color? border=null;SubStat paintedStat=null;bool recommendationCell=colName=="Recommendation";int sub=colName=="Stat1"?0:colName=="Stat2"?1:colName=="Stat3"?2:colName=="Stat4"?3:-1;if(sub>=0&&sub<r.Subs.Count){var s=r.Subs[sub];paintedStat=s;bool replaced=r.RecommendSource==s.Stat&&r.RecommendTarget!=s.Stat;if(!replaced&&CanUseGrind(r,s))border=Color.FromArgb(34,211,238);}else if(recommendationCell&&r.RecommendationInStock)border=Color.FromArgb(239,68,68);if(paintedStat!=null)PaintCraftText(e,r,paintedStat);else if(recommendationCell)PaintRecommendationText(e,r);else if(border.HasValue)e.Paint(e.CellBounds,DataGridViewPaintParts.All);if(border.HasValue){using(var p=new Pen(border.Value,2))e.Graphics.DrawRectangle(p,e.CellBounds.X+1,e.CellBounds.Y+1,e.CellBounds.Width-3,e.CellBounds.Height-3);}if(paintedStat!=null||recommendationCell||border.HasValue)e.Handled=true;}
    void PaintCraftText(DataGridViewCellPaintingEventArgs e,RuneRow r,SubStat s){e.Paint(e.CellBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border|DataGridViewPaintParts.SelectionBackground|DataGridViewPaintParts.Focus);string text=s.Display,first=text,grind="";int cut=text.LastIndexOf(" (+",StringComparison.Ordinal);if(cut>=0){first=text.Substring(0,cut);grind=text.Substring(cut);}Color normal=e.State.HasFlag(DataGridViewElementStates.Selected)?e.CellStyle.SelectionForeColor:e.CellStyle.ForeColor;Color firstColor=s.Gemmed?CraftValueColor(s.Value,MaxGemViolet(s.Stat,r.Ancient),MaxGemLegendary(s.Stat,r.Ancient)):normal;Color grindColor=s.Grind!=0?CraftValueColor(s.Grind,MaxGrindViolet(s.Stat,r.Ancient),MaxGrind(s.Stat,r.Ancient)):Color.FromArgb(45,210,115);Font font=e.CellStyle.Font??grid.Font;var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;int x=e.CellBounds.X+Math.Max(4,e.CellStyle.Padding.Left),y=e.CellBounds.Y,w=Math.Max(1,e.CellBounds.Right-x-3),h=e.CellBounds.Height;TextRenderer.DrawText(e.Graphics,first,font,new Rectangle(x,y,w,h),firstColor,flags);int used=TextRenderer.MeasureText(e.Graphics,first,font,new Size(int.MaxValue,h),flags).Width;if(grind.Length>0&&used<w)TextRenderer.DrawText(e.Graphics,grind,font,new Rectangle(x+used,y,w-used,h),grindColor,flags);}
    void PaintRecommendationText(DataGridViewCellPaintingEventArgs e,RuneRow r){e.Paint(e.CellBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border|DataGridViewPaintParts.SelectionBackground|DataGridViewPaintParts.Focus);string text=r.Recommendation??"";Color normal=e.State.HasFlag(DataGridViewElementStates.Selected)?e.CellStyle.SelectionForeColor:e.CellStyle.ForeColor;Font font=e.CellStyle.Font??grid.Font;var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;int x=e.CellBounds.X+Math.Max(4,e.CellStyle.Padding.Left),y=e.CellBounds.Y,w=Math.Max(1,e.CellBounds.Right-x-3),h=e.CellBounds.Height;int arrow=text.IndexOf(" → ",StringComparison.Ordinal);if(arrow<0){TextRenderer.DrawText(e.Graphics,text,font,new Rectangle(x,y,w,h),normal,flags);return;}string left=text.Substring(0,arrow),middle=" → ",right=text.Substring(arrow+3);bool statChange=r.RecommendSource.Length>0&&r.RecommendTarget.Length>0&&r.RecommendSource!=r.RecommendTarget;if(statChange)DrawRecommendationPart(e.Graphics,"⇄ ",font,Color.FromArgb(255,92,145),flags,ref x,y,ref w,h);var source=r.Subs.FirstOrDefault(s=>s.Stat==r.RecommendSource);Color leftColor=source!=null&&source.Gemmed?CraftValueColor(source.Value,MaxGemViolet(source.Stat,r.Ancient),MaxGemLegendary(source.Stat,r.Ancient)):Color.FromArgb(45,210,115);double targetValue=RecommendationValue(right);Color rightColor=CraftValueColor(targetValue,MaxGemViolet(r.RecommendTarget,r.Ancient),MaxGemLegendary(r.RecommendTarget,r.Ancient));DrawRecommendationPart(e.Graphics,left,font,leftColor,flags,ref x,y,ref w,h);DrawRecommendationPart(e.Graphics,middle,font,normal,flags,ref x,y,ref w,h);DrawRecommendationPart(e.Graphics,right,font,rightColor,flags,ref x,y,ref w,h);}
    void DrawRecommendationPart(Graphics g,string text,Font font,Color color,TextFormatFlags flags,ref int x,int y,ref int w,int h){if(w<=0)return;TextRenderer.DrawText(g,text,font,new Rectangle(x,y,w,h),color,flags);int used=TextRenderer.MeasureText(g,text,font,new Size(int.MaxValue,h),flags).Width;x+=used;w=Math.Max(0,w-used);}
    double RecommendationValue(string text){int plus=text.LastIndexOf('+');if(plus<0)return 0;int end=plus+1;while(end<text.Length&&(char.IsDigit(text[end])||text[end]=='.'||text[end]==','))end++;double value;return double.TryParse(text.Substring(plus+1,end-plus-1).Replace(',','.'),NumberStyles.Any,CultureInfo.InvariantCulture,out value)?value:0;}
    static Color CroquisQualityColor(int grade){return RuneLogoColor(grade);}
    static int CroquisQualityKey(int grade){if(grade>=5)return 5;if(grade<=1)return 1;return grade;}
    static int CroquisPaintGrade(int grade,int level){int key=CroquisQualityKey(grade);if(level>=12&&key==4)return 5;return key;}
    Image LoadCroquis3dPreview(string setName,int slot,int grade){return LoadCroquis3dPreview(setName,slot,grade,false);}
    Image LoadCroquis3dPreview(string setName,int slot,int grade,bool ancient){
      slot=Math.Max(1,Math.Min(6,slot));
      string set=string.IsNullOrEmpty(setName)?"Despair":setName;
      int q=CroquisQualityKey(grade);
      string artKey=(ancient?"a|":"")+set+"|"+slot;
      string key=artKey+"|"+q;
      Image cached;if(croquis3dByKey.TryGetValue(key,out cached))return cached;
      if(ancient){
        Image gif=LoadAncientGif(set,slot);
        if(gif!=null){
          croquis3dByKey[key]=gif;
          RectangleF gob=new RectangleF(0,0,gif.Width,gif.Height);
          croquis3dOpaqueByKey[artKey]=gob;
          croquis3dOpaqueByKey[key]=gob;
          return gif;
        }
      }
      Bitmap baked;
      if(!croquis3dBaseByKey.TryGetValue(artKey,out baked)||baked==null){
        string setFile=set.ToLowerInvariant();
        string custom=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets",ancient?"croquis-rune-3d-ancient-"+setFile+"-slot"+slot+".png":"croquis-rune-3d-"+setFile+"-slot"+slot+".png");
        if(File.Exists(custom))baked=LoadPng32(custom);
        if(baked==null&&ancient){
          string fallback=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","croquis-rune-3d-"+setFile+"-slot"+slot+".png");
          if(File.Exists(fallback))baked=LoadPng32(fallback);
        }
        if(baked==null){
          if(!EnsureCroquisSlot(slot))return null;
          if(set.Equals("Despair",StringComparison.OrdinalIgnoreCase))baked=new Bitmap(croquis3dSlot[slot]);
          else baked=new Bitmap(EnsureBlankSlot(slot));
        }
        croquis3dBaseByKey[artKey]=baked;
        croquis3dOpaqueByKey[artKey]=MeasureOpaqueStone(baked);
      }
      Bitmap bmp=TintCroquisCreux(baked,RuneLogoColor(q));
      croquis3dByKey[key]=bmp;
      croquis3dOpaqueByKey[key]=croquis3dOpaqueByKey[artKey];
      return bmp;
    }
    string FindAncientGifPath(string set,int slot){
      string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","ancient-gif");
      if(!Directory.Exists(root))return null;
      string setDir=Path.Combine(root,set);
      if(!Directory.Exists(setDir)){
        string[] dirs=Directory.GetDirectories(root);
        for(int i=0;i<dirs.Length;i++)
          if(string.Equals(Path.GetFileName(dirs[i]),set,StringComparison.OrdinalIgnoreCase)){setDir=dirs[i];break;}
      }
      if(!Directory.Exists(setDir))return null;
      string want=set+"slot"+slot;
      string[] files=Directory.GetFiles(setDir,"*.gif");
      for(int i=0;i<files.Length;i++)
        if(string.Equals(Path.GetFileNameWithoutExtension(files[i]),want,StringComparison.OrdinalIgnoreCase))return files[i];
      return null;
    }
    Image LoadAncientGif(string set,int slot){
      string gifKey="gif|"+set+"|"+slot;
      Image cached;
      if(croquis3dGifByKey.TryGetValue(gifKey,out cached))return cached;
      string path=FindAncientGifPath(set,slot);
      if(path==null||!File.Exists(path))return null;
      try{
        var ms=new MemoryStream(File.ReadAllBytes(path));
        Image gif=Image.FromStream(ms);
        croquis3dGifByKey[gifKey]=gif;
        if(ImageAnimator.CanAnimate(gif)&&ancientGifAnimating.Add(gif)&&ancientGifHandler!=null)
          ImageAnimator.Animate(gif,ancientGifHandler);
        return gif;
      }catch{return null;}
    }
    void OnAncientGifFrame(object sender,EventArgs e){
      if(IsDisposed||grid==null||grid.IsDisposed||!grid.IsHandleCreated)return;
      if(grid.InvokeRequired){
        try{grid.BeginInvoke(ancientGifHandler,sender,e);}catch(ObjectDisposedException){}catch(InvalidOperationException){}
        return;
      }
      InvalidateVisibleAncientIcons();
    }
    void InvalidateVisibleAncientIcons(){
      InvalidateAncientIcons(grid);
      if(moyGrid!=null&&!moyGrid.IsDisposed)InvalidateAncientIcons(moyGrid);
    }
    void InvalidateAncientIcons(DataGridView view){
      if(view==null||view.IsDisposed||view.Columns.Count==0||view.Rows.Count==0)return;
      int first;
      try{first=view.FirstDisplayedScrollingRowIndex;}catch(ObjectDisposedException){return;}
      if(first<0)return;
      int n=0;
      try{n=view.DisplayedRowCount(true);}catch{return;}
      for(int i=0;i<n;i++){
        int idx=first+i;
        if(idx<0||idx>=view.Rows.Count)break;
        RuneRow r;
        try{r=view.Rows[idx].DataBoundItem as RuneRow;}catch(ObjectDisposedException){return;}catch(ArgumentOutOfRangeException){break;}
        if(r!=null&&r.Ancient){
          try{view.InvalidateCell(0,idx);}catch(ObjectDisposedException){return;}catch(ArgumentException){}
        }
      }
    }
    Bitmap EnsureBlankSlot(int slot){
      if(croquis3dBlankSlot[slot]==null)croquis3dBlankSlot[slot]=InpaintOrangeGlyph((Bitmap)croquis3dSlot[slot]);
      return (Bitmap)(croquis3dBlankSlot[slot]??croquis3dSlot[slot]);
    }
    Image AncientPulse(string artKey,Image preview){
      Image p;if(croquis3dPulseByKey.TryGetValue(artKey,out p))return p;
      var bmp=preview as Bitmap;
      p=bmp!=null?BuildAncientPulseMask(bmp):preview;
      croquis3dPulseByKey[artKey]=p;
      return p;
    }
    static Bitmap LoadPng32(string p){
      try{
        using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var src=Image.FromStream(fs,false,false)){
          var bmp=new Bitmap(src.Width,src.Height,PixelFormat.Format32bppArgb);
          using(var g=Graphics.FromImage(bmp)){
            g.Clear(Color.Transparent);
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImage(src,new Rectangle(0,0,bmp.Width,bmp.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
          }
          bmp.SetResolution(96f,96f);
          return bmp;
        }
      }catch{return null;}
    }
    static Bitmap BakeCroquisPng(string p){
      try{
        using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var src=Image.FromStream(fs,false,false))
          return BakeCroquisImage(src);
      }catch{return null;}
    }
    static bool IsCutoutBackdrop(int r,int g,int b,int a){
      if(a<8)return true;
      int d=Math.Abs(r-g),d2=Math.Abs(g-b),d3=Math.Abs(r-b);
      if(d2>d)d=d2;if(d3>d)d=d3;
      if(d>14)return false;
      int lum=(r+g+b)/3;
      return lum<=12||lum>=190;
    }
    static void PunchCutoutBackdrop(Bitmap bmp){
      if(bmp==null)return;
      int w=bmp.Width,h=bmp.Height;
      var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var buf=new byte[bytes];
      Marshal.Copy(data.Scan0,buf,0,bytes);
      for(int y=0;y<h;y++){
        int row=y*stride;
        for(int x=0;x<w;x++){
          int i=row+x*4;
          if(!IsCutoutBackdrop(buf[i+2],buf[i+1],buf[i],buf[i+3]))continue;
          buf[i]=0;buf[i+1]=0;buf[i+2]=0;buf[i+3]=0;
        }
      }
      Marshal.Copy(buf,0,data.Scan0,bytes);bmp.UnlockBits(data);
    }
    static bool HasRealAlpha(Bitmap bmp){
      if(bmp==null)return false;
      int w=bmp.Width,h=bmp.Height,clear=0,need=w*h/10;
      var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var buf=new byte[bytes];
      Marshal.Copy(data.Scan0,buf,0,bytes);bmp.UnlockBits(data);
      for(int y=0;y<h;y++){
        int row=y*stride;
        for(int x=0;x<w;x++){
          if(buf[row+x*4+3]>7)continue;
          clear++;
          if(clear>=need)return true;
        }
      }
      return false;
    }
    static Bitmap BakeCroquisImage(Image src){
      if(src==null)return null;
      var work=new Bitmap(src.Width,src.Height,PixelFormat.Format32bppArgb);
      using(var copy=Graphics.FromImage(work)){
        copy.CompositingMode=CompositingMode.SourceCopy;
        copy.DrawImage(src,new Rectangle(0,0,work.Width,work.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
      }
      bool alreadyCutout=HasRealAlpha(work);
      if(!alreadyCutout)PunchCutoutBackdrop(work);
      if(alreadyCutout&&work.Width<=140&&work.Height<=140){
        work.SetResolution(96f,96f);
        return work;
      }
      RectangleF ob=MeasureOpaqueStone(work);
      Rectangle crop=Rectangle.Round(ob);
      if(crop.Width<8||crop.Height<8)crop=new Rectangle(0,0,work.Width,work.Height);
      crop.Inflate(alreadyCutout?0:1,alreadyCutout?0:1);crop=Rectangle.Intersect(crop,new Rectangle(0,0,work.Width,work.Height));
      var tight=new Bitmap(Math.Max(1,crop.Width),Math.Max(1,crop.Height),PixelFormat.Format32bppArgb);
      using(var cg=Graphics.FromImage(tight)){
        cg.CompositingMode=CompositingMode.SourceCopy;
        cg.InterpolationMode=InterpolationMode.NearestNeighbor;
        cg.PixelOffsetMode=PixelOffsetMode.HighQuality;
        cg.DrawImage(work,new Rectangle(0,0,tight.Width,tight.Height),crop,GraphicsUnit.Pixel);
      }
      work.Dispose();
      if(alreadyCutout&&tight.Width<=140&&tight.Height<=140){
        tight.SetResolution(96f,96f);
        return tight;
      }
      int max=140,w,h;
      if(tight.Width<=max&&tight.Height<=max){w=tight.Width;h=tight.Height;}
      else if(tight.Width>=tight.Height){w=max;h=Math.Max(1,tight.Height*w/tight.Width);}
      else{h=max;w=Math.Max(1,tight.Width*h/tight.Height);}
      int pad=6;
      var baked=new Bitmap(w+pad*2,h+pad*2,PixelFormat.Format32bppArgb);
      using(var g=Graphics.FromImage(baked)){
        g.CompositingMode=CompositingMode.SourceOver;
        g.SmoothingMode=SmoothingMode.None;
        g.InterpolationMode=(tight.Width>max||tight.Height>max)?InterpolationMode.HighQualityBicubic:InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var dest=new Rectangle(pad,pad,w,h);
        using(var ia=new ImageAttributes()){
          ia.SetColorMatrix(new ColorMatrix(new float[][]{
            new float[]{0,0,0,0,0},
            new float[]{0,0,0,0,0},
            new float[]{0,0,0,0,0},
            new float[]{0,0,0,0.50f,0},
            new float[]{0,0,0,0,1}
          }));
          int[] ox={-2,2,0,0,-2,-2,2,2},oy={0,0,-2,2,-2,2,-2,2};
          for(int i=0;i<ox.Length;i++)
            g.DrawImage(tight,new Rectangle(dest.X+ox[i],dest.Y+oy[i],dest.Width,dest.Height),0,0,tight.Width,tight.Height,GraphicsUnit.Pixel,ia);
        }
        g.DrawImage(tight,dest,0,0,tight.Width,tight.Height,GraphicsUnit.Pixel);
      }
      tight.Dispose();
      baked.SetResolution(96f,96f);
      return baked;
    }
    static RectangleF MeasureOpaqueStone(Bitmap bmp){
      int w=bmp.Width,h=bmp.Height;
      var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var buf=new byte[bytes];
      Marshal.Copy(data.Scan0,buf,0,bytes);bmp.UnlockBits(data);
      int x0=w,y0=h,x1=-1,y1=-1;
      for(int y=0;y<h;y++){
        int row=y*stride;
        for(int x=0;x<w;x++){
          int i=row+x*4,a=buf[i+3];if(a<16)continue;
          int b=buf[i],gch=buf[i+1],r=buf[i+2];
          if(IsCutoutBackdrop(r,gch,b,a)&&a<180)continue;
          if(x<x0)x0=x;if(y<y0)y0=y;if(x>x1)x1=x;if(y>y1)y1=y;
        }
      }
      return x1<0?new RectangleF(0,0,w,h):new RectangleF(x0,y0,x1-x0+1,y1-y0+1);
    }
    static Bitmap TintCroquisCreux(Bitmap src,Color tint){
      var bmp=new Bitmap(src);
      int w=bmp.Width,h=bmp.Height;
      var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var buf=new byte[bytes];
      Marshal.Copy(data.Scan0,buf,0,bytes);
      int tr=tint.R,tg=tint.G,tb=tint.B;
      for(int y=0;y<h;y++){
        int row=y*stride;
        for(int x=0;x<w;x++){
          int i=row+x*4,a=buf[i+3];if(a<80)continue;
          int b=buf[i],gch=buf[i+1],r=buf[i+2];
          int mx=r;if(gch>mx)mx=gch;if(b>mx)mx=b;
          int mn=r;if(gch<mn)mn=gch;if(b<mn)mn=b;
          if(mx<55||mx-mn<50||mx<120)continue;
          int lum=(r*77+gch*150+b*29)>>8;
          if(lum<100)lum=100;if(lum>210)lum=210;
          int norm=162+(lum-100)*14/110;
          int nr=tr*norm/169,ng=tg*norm/169,nb=tb*norm/169;
          if(nr>255)nr=255;if(ng>255)ng=255;if(nb>255)nb=255;
          buf[i]=(byte)nb;buf[i+1]=(byte)ng;buf[i+2]=(byte)nr;
        }
      }
      Marshal.Copy(buf,0,data.Scan0,bytes);bmp.UnlockBits(data);
      return bmp;
    }
    bool EnsureCroquisSlot(int slot){
      if(croquis3dSlot[slot]!=null)return true;
      string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets");
      string p=Path.Combine(dir,"croquis-rune-3d-slot"+slot+".png");
      if(!File.Exists(p))p=Path.Combine(dir,"croquis-rune-3d.png");
      if(!File.Exists(p))return false;
      var baked=BakeCroquisPng(p);
      if(baked==null)return false;
      croquis3dSlot[slot]=baked;
      croquis3dOpaqueBounds[slot]=MeasureOpaqueStone(baked);
      croquis3dSetBounds[slot]=croquis3dOpaqueBounds[slot];
      return true;
    }
    void StampSetGlyph(Bitmap stone,string setName,int slot,Color tint){
      Image emblem=GetSetIcon(setName);if(emblem==null)return;
      RectangleF sb=croquis3dSetBounds[slot];
      if(sb.Width<2f||sb.Height<2f)sb=new RectangleF(stone.Width*0.28f,stone.Height*0.28f,stone.Width*0.44f,stone.Height*0.44f);
      using(var crop=CropOpaque(emblem))
      using(var gem=TintSetFill(crop,tint,Math.Max(8,(int)Math.Max(sb.Width,sb.Height)))){
        float scale=Math.Min(sb.Width/gem.Width,sb.Height/gem.Height);
        float dw=gem.Width*scale,dh=gem.Height*scale;
        var dest=new RectangleF(sb.X+(sb.Width-dw)*0.5f,sb.Y+(sb.Height-dh)*0.5f,dw,dh);
        using(var g=Graphics.FromImage(stone)){
          g.SmoothingMode=SmoothingMode.AntiAlias;
          g.InterpolationMode=InterpolationMode.HighQualityBicubic;
          g.PixelOffsetMode=PixelOffsetMode.HighQuality;
          g.DrawImage(gem,dest);
        }
      }
    }
    static Bitmap InpaintOrangeGlyph(Bitmap src){
      var bmp=new Bitmap(src);
      int w=bmp.Width,h=bmp.Height,n=w*h;
      var px=new Color[n];var orange=new bool[n];
      for(int y=0;y<h;y++)
        for(int x=0;x<w;x++){
          int i=y*w+x;var c=bmp.GetPixel(x,y);px[i]=c;
          orange[i]=c.A>=80&&c.R>=185&&c.R>=c.G+18&&c.B<=100&&c.R>=c.B+40;
        }
      var q=new Queue<int>();
      for(int i=0;i<n;i++){
        if(!orange[i])continue;
        int x=i%w,y=i/w;
        bool edge=false;
        if(x>0&&!orange[i-1]&&px[i-1].A>=40)edge=true;
        else if(x+1<w&&!orange[i+1]&&px[i+1].A>=40)edge=true;
        else if(y>0&&!orange[i-w]&&px[i-w].A>=40)edge=true;
        else if(y+1<h&&!orange[i+w]&&px[i+w].A>=40)edge=true;
        if(edge)q.Enqueue(i);
      }
      while(q.Count>0){
        int i=q.Dequeue();if(!orange[i])continue;
        int x=i%w,y=i/w,sr=0,sg=0,sb=0,sa=0,cnt=0;
        if(x>0&&!orange[i-1]&&px[i-1].A>=40){sr+=px[i-1].R;sg+=px[i-1].G;sb+=px[i-1].B;sa+=px[i-1].A;cnt++;}
        if(x+1<w&&!orange[i+1]&&px[i+1].A>=40){sr+=px[i+1].R;sg+=px[i+1].G;sb+=px[i+1].B;sa+=px[i+1].A;cnt++;}
        if(y>0&&!orange[i-w]&&px[i-w].A>=40){sr+=px[i-w].R;sg+=px[i-w].G;sb+=px[i-w].B;sa+=px[i-w].A;cnt++;}
        if(y+1<h&&!orange[i+w]&&px[i+w].A>=40){sr+=px[i+w].R;sg+=px[i+w].G;sb+=px[i+w].B;sa+=px[i+w].A;cnt++;}
        if(cnt==0)continue;
        px[i]=Color.FromArgb(sa/cnt,sr/cnt,sg/cnt,sb/cnt);orange[i]=false;
        if(x>0&&orange[i-1])q.Enqueue(i-1);
        if(x+1<w&&orange[i+1])q.Enqueue(i+1);
        if(y>0&&orange[i-w])q.Enqueue(i-w);
        if(y+1<h&&orange[i+w])q.Enqueue(i+w);
      }
      for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)bmp.SetPixel(x,y,px[y*w+x]);
      return bmp;
    }
    static void TintStonePreserveShade(Bitmap bmp,Color tint){
      int w=bmp.Width,h=bmp.Height;
      var rect=new Rectangle(0,0,w,h);
      var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int bytes=Math.Abs(data.Stride)*h;var buf=new byte[bytes];Marshal.Copy(data.Scan0,buf,0,bytes);
      int tr=tint.R,tg=tint.G,tb=tint.B;
      for(int i=0;i<buf.Length;i+=4){
        int a=buf[i+3];if(a<20)continue;
        int lum=(buf[i]*29+buf[i+1]*150+buf[i+2]*77)>>8;
        double shade=0.38+0.85*(lum/255.0);
        int r=(int)(tr*shade),g=(int)(tg*shade),b=(int)(tb*shade);
        if(r>255)r=255;if(g>255)g=255;if(b>255)b=255;
        buf[i]=(byte)b;buf[i+1]=(byte)g;buf[i+2]=(byte)r;
      }
      Marshal.Copy(buf,0,data.Scan0,bytes);bmp.UnlockBits(data);
    }
    Font RuneLvFont(){if(runeLvFont==null)runeLvFont=new Font("Segoe UI Semibold",7.5f);return runeLvFont;}
    static Size CroquisDestSize(RectangleF ob,int boxW,int boxH){
      float cap=Math.Min(boxW,boxH);
      float longest=Math.Max(ob.Width,ob.Height);
      if(longest<1f)longest=1f;
      float scale=cap/longest;
      int dw=Math.Max(24,(int)Math.Round(ob.Width*scale));
      int dh=Math.Max(24,(int)Math.Round(ob.Height*scale));
      if(dw>boxW)dw=boxW;
      if(dh>boxH)dh=boxH;
      return new Size(dw,dh);
    }
    static Size CroquisIconPaintSize(Image preview,Image sizeMatch,int boxW,int boxH){
      Image src=sizeMatch!=null?sizeMatch:preview;
      if(src==null)return new Size(Math.Max(24,boxW),Math.Max(24,boxH));
      return CroquisDestSize(new RectangleF(0,0,src.Width,src.Height),boxW,boxH);
    }
    static Bitmap BlitOpaqueToSquare(Image preview,RectangleF ob,int side){
      return BlitOpaqueToBox(preview,ob,side,side,Color.Transparent);
    }
    static Bitmap BlitOpaqueToBox(Image preview,RectangleF ob,int dw,int dh,Color back){
      if(preview==null||dw<8||dh<8)return null;
      Bitmap srcBmp=preview as Bitmap;
      Bitmap clone=null;
      if(srcBmp==null||srcBmp.PixelFormat!=PixelFormat.Format32bppArgb){
        clone=new Bitmap(preview.Width,preview.Height,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(clone)){
          g.CompositingMode=CompositingMode.SourceCopy;
          g.DrawImage(preview,new Rectangle(0,0,clone.Width,clone.Height),0,0,preview.Width,preview.Height,GraphicsUnit.Pixel);
        }
        srcBmp=clone;
      }
      Rectangle src=Rectangle.Round(ob);
      if(src.Width<8||src.Height<8)src=new Rectangle(0,0,srcBmp.Width,srcBmp.Height);
      src=Rectangle.Intersect(src,new Rectangle(0,0,srcBmp.Width,srcBmp.Height));
      if(src.Width<1||src.Height<1){if(clone!=null)clone.Dispose();return null;}
      var bmp=new Bitmap(dw,dh,PixelFormat.Format32bppArgb);
      bmp.SetResolution(96f,96f);
      int br=back.R,bgc=back.G,bb=back.B,ba=back.A>=255?255:0;
      var sd=srcBmp.LockBits(new Rectangle(0,0,srcBmp.Width,srcBmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int ss=sd.Stride,sbytes=Math.Abs(ss)*srcBmp.Height;var sbuf=new byte[sbytes];
      Marshal.Copy(sd.Scan0,sbuf,0,sbytes);srcBmp.UnlockBits(sd);
      var dd=bmp.LockBits(new Rectangle(0,0,dw,dh),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
      int ds=dd.Stride,dbytes=Math.Abs(ds)*dh;var dbuf=new byte[dbytes];
      for(int y=0;y<dh;y++){
        int sy=src.Y+y*src.Height/dh;
        if(sy<src.Y)sy=src.Y;if(sy>=src.Bottom)sy=src.Bottom-1;
        int drow=y*ds,srow=sy*ss;
        for(int x=0;x<dw;x++){
          int sx=src.X+x*src.Width/dw;
          if(sx<src.X)sx=src.X;if(sx>=src.Right)sx=src.Right-1;
          int si=srow+sx*4,di=drow+x*4,sa=sbuf[si+3];
          if(sa<8){dbuf[di]=(byte)bb;dbuf[di+1]=(byte)bgc;dbuf[di+2]=(byte)br;dbuf[di+3]=(byte)ba;continue;}
          int sr=sbuf[si+2],sg=sbuf[si+1],sb=sbuf[si];
          if(sa>=250){dbuf[di]=(byte)sb;dbuf[di+1]=(byte)sg;dbuf[di+2]=(byte)sr;dbuf[di+3]=255;continue;}
          int inv=255-sa;
          dbuf[di]=(byte)((sb*sa+bb*inv)/255);
          dbuf[di+1]=(byte)((sg*sa+bgc*inv)/255);
          dbuf[di+2]=(byte)((sr*sa+br*inv)/255);
          dbuf[di+3]=ba>=255?(byte)255:(byte)sa;
        }
      }
      Marshal.Copy(dbuf,0,dd.Scan0,dbytes);bmp.UnlockBits(dd);
      if(clone!=null)clone.Dispose();
      return bmp;
    }
    Bitmap FitCroquisToBox(string key,Image preview,RectangleF ob,int dw,int dh,Color back){
      string k=key+"|"+dw+"x"+dh+"|"+back.ToArgb();
      Bitmap cached;
      if(croquis3dFitByKey.TryGetValue(k,out cached)&&cached!=null)return cached;
      cached=BlitOpaqueToBox(preview,ob,dw,dh,back);
      if(cached!=null)croquis3dFitByKey[k]=cached;
      return cached;
    }
    Bitmap GridCroquis(string key,Image preview,int dw,int dh){
      if(preview==null||dw<8||dh<8)return null;
      string k="grid|"+key+"|"+dw.ToString(CultureInfo.InvariantCulture)+"x"+dh.ToString(CultureInfo.InvariantCulture);
      Bitmap cached;
      if(croquis3dFitByKey.TryGetValue(k,out cached)&&cached!=null)return cached;
      var bmp=new Bitmap(dw,dh,PixelFormat.Format32bppArgb);
      using(var g=Graphics.FromImage(bmp)){
        g.Clear(Color.Transparent);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.CompositingQuality=CompositingQuality.HighQuality;
        g.DrawImage(preview,new Rectangle(0,0,dw,dh),0,0,preview.Width,preview.Height,GraphicsUnit.Pixel);
      }
      croquis3dFitByKey[k]=bmp;
      return bmp;
    }
    static void DrawBitmapGdi(Graphics g,Bitmap bmp,Rectangle dest){
      if(g==null||bmp==null||dest.Width<1||dest.Height<1)return;
      IntPtr hdc=IntPtr.Zero,hdcSrc=IntPtr.Zero,hBmp=IntPtr.Zero,old=IntPtr.Zero;
      try{
        hdc=g.GetHdc();
        hdcSrc=CreateCompatibleDC(hdc);
        hBmp=bmp.GetHbitmap(Color.FromArgb(15,25,39));
        old=SelectObject(hdcSrc,hBmp);
        if(dest.Width==bmp.Width&&dest.Height==bmp.Height)BitBlt(hdc,dest.X,dest.Y,dest.Width,dest.Height,hdcSrc,0,0,0x00CC0020);
        else{SetStretchBltMode(hdc,3);StretchBlt(hdc,dest.X,dest.Y,dest.Width,dest.Height,hdcSrc,0,0,bmp.Width,bmp.Height,0x00CC0020);}
      }finally{
        if(old!=IntPtr.Zero)SelectObject(hdcSrc,old);
        if(hBmp!=IntPtr.Zero)DeleteObject(hBmp);
        if(hdcSrc!=IntPtr.Zero)DeleteDC(hdcSrc);
        if(hdc!=IntPtr.Zero)g.ReleaseHdc(hdc);
      }
    }
    private void PaintRuneIcon(DataGridView view, DataGridViewCellPaintingEventArgs e, RuneRow r)
		{
			if(view==null||view.IsDisposed){e.Handled=true;return;}
			try{
			e.PaintBackground(e.CellBounds, true);
			e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
			e.Graphics.CompositingMode = CompositingMode.SourceOver;
			e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			Image preview = LoadCroquis3dPreview(r.Set, r.Slot, CroquisPaintGrade(r.Grade,r.Level), r.Ancient);
			if (preview != null)
			{
				int cw=e.CellBounds.Width,ch=e.CellBounds.Height;
				if(cw<40)cw=view.Columns.Contains("Rune")?view.Columns["Rune"].Width:90;
				if(ch<40)ch=56;
				int pad=r.Ancient?2:6;
				int boxW=Math.Max(24,cw-pad),boxH=Math.Max(24,ch-pad);
				Image sizeMatch=null;
				if(r.Ancient)sizeMatch=LoadCroquis3dPreview(r.Set,r.Slot,CroquisPaintGrade(r.Grade,r.Level),false);
				Size destSize=CroquisIconPaintSize(preview,sizeMatch,boxW,boxH);
				int dw=destSize.Width,dh=destSize.Height;
				int dx=e.CellBounds.X+(e.CellBounds.Width-dw)/2;
				int dy=e.CellBounds.Y+(e.CellBounds.Height-dh)/2;
				var destPreview=new Rectangle(dx,dy,dw,dh);
				if(r.Ancient){
					ImageAnimator.UpdateFrames(preview);
					e.Graphics.DrawImage(preview,destPreview,0,0,preview.Width,preview.Height,GraphicsUnit.Pixel);
				}else{
					string iconKey="n|"+(r.Set??"")+"|"+r.Slot.ToString(CultureInfo.InvariantCulture)+"|"+CroquisPaintGrade(r.Grade,r.Level).ToString(CultureInfo.InvariantCulture);
					Bitmap fitted=GridCroquis(iconKey,preview,dw,dh);
					if(fitted!=null)e.Graphics.DrawImageUnscaled(fitted,dx,dy);
					else{
						using(var ia=new ImageAttributes()){
							ia.SetWrapMode(WrapMode.TileFlipXY);
							e.Graphics.DrawImage(preview,destPreview,0,0,preview.Width,preview.Height,GraphicsUnit.Pixel,ia);
						}
					}
				}
				DrawRuneCellOverlays(e.Graphics,e.CellBounds,r);
				e.Handled = true;
				return;
			}
			int num = Math.Max(1, Math.Min(6, r.Slot));
			double[] array = new double[7] { 0.0, -90.0, -30.0, 30.0, 90.0, 150.0, -150.0 };
			double num2 = array[num] * Math.PI / 180.0;
			double num3 = 16.0 - 8.0 * Math.Cos(num2);
			double num4 = 16.0 - 8.0 * Math.Sin(num2);
			PointF[] array2 = new PointF[5];
			for (int i = 0; i < 5; i++)
			{
				double num5 = num2 + (double)(2 * i) * Math.PI / 5.0;
				double num6;
				switch (i)
				{
				default:
					num6 = 16.0;
					break;
				case 2:
				case 3:
					num6 = 9.92;
					break;
				case 0:
					num6 = 30.4;
					break;
				}
				double num7 = num6;
				array2[i] = new PointF((float)(num3 + num7 * Math.Cos(num5)), (float)(num4 + num7 * Math.Sin(num5)));
			}
			float num8 = 48f;
			float num9 = (float)e.CellBounds.X + ((float)e.CellBounds.Width - num8) / 2f;
			float num10 = (float)e.CellBounds.Y + ((float)e.CellBounds.Height - num8) / 2f;
			float num11 = num8 / 64f;
			PointF[] array3 = new PointF[5];
			for (int i = 0; i < 5; i++)
			{
				array3[i] = new PointF(num9 + (array2[i].X + 16f) * num11, num10 + (array2[i].Y + 16f) * num11);
			}
			Color color = ((CroquisPaintGrade(r.Grade,r.Level) >= 5) ? Color.FromArgb(255, 126, 20) : ((r.Grade == 4) ? Color.FromArgb(178, 62, 255) : Color.FromArgb(52, 160, 255)));
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddPolygon(array3);
				if (r.Ancient)
				{
					using (Pen pen = new Pen(Color.FromArgb(70, color), 7f))
					{
						e.Graphics.DrawPath(pen, graphicsPath);
					}
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(150, color)))
					{
						e.Graphics.FillPath(brush, graphicsPath);
					}
				}
				else
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(20, 24, 29)))
					{
						e.Graphics.FillPath(brush, graphicsPath);
					}
				}
				using (Region clip = e.Graphics.Clip)
				{
					e.Graphics.SetClip(graphicsPath, CombineMode.Intersect);
					Image setIcon = GetSetIcon(r.Set);
					if (setIcon != null)
					{
						e.Graphics.DrawImage(setIcon, new RectangleF(num9 + 16f * num11, num10 + 16f * num11, 32f * num11, 32f * num11));
					}
					e.Graphics.Clip = clip;
				}
				using (Pen pen2 = new Pen(color, 2f))
				{
					e.Graphics.DrawPath(pen2, graphicsPath);
				}
			}
			DrawRuneCellOverlays(e.Graphics,e.CellBounds,r);
			e.Handled = true;
			}catch(ObjectDisposedException){try{e.Handled=true;}catch{}}
    }
    void DrawRuneCellOverlays(Graphics g,Rectangle cell,RuneRow r){
      string s="+"+r.Level;
      RectangleF lv=new RectangleF(cell.X+3,cell.Bottom-18,28f,15f);
      using(var b=new SolidBrush(Color.FromArgb(235,20,24,30)))g.FillRectangle(b,lv);
      using(var p=new Pen(Color.FromArgb(105,115,125)))g.DrawRectangle(p,lv.X,lv.Y,lv.Width,lv.Height);
      using(var b=new SolidBrush(Color.White)){
        var fmt=new StringFormat();fmt.Alignment=StringAlignment.Center;fmt.LineAlignment=StringAlignment.Center;
        g.DrawString(s,RuneLvFont(),b,lv,fmt);
      }
      if(r.EquippedMasterId<=0)return;
      Image face=WorldBossMonsterIcon(r.EquippedMasterId,"","");
      if(face==null)return;
      var rect=new Rectangle(cell.Right-27,cell.Bottom-27,25,25);
      g.DrawImage(face,rect);
      using(var p=new Pen(Color.FromArgb(235,255,255,255),1.5f))g.DrawRectangle(p,rect);
    }
    // Les icones sources (pierres, sets) sont de grandes images redimensionnees a la
    // volee vers de tres petites tailles (badges de bouton, puces de menu). Sans ce
    // redimensionnement en haute qualite, GDI+ utilise un mode rapide par defaut qui
    // donne des icones crenelees/floues a petite taille. Utilise partout ou une icone
    // est reduite pour un badge ou une puce.
    static Bitmap HighQualityScale(Image source,int width,int height){var result=new Bitmap(width,height);using(var g=Graphics.FromImage(result)){g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.CompositingQuality=CompositingQuality.HighQuality;g.DrawImage(source,new Rectangle(0,0,width,height));}return result;}
    Image GetSetIcon(string setName){Image img;if(setIcons.TryGetValue(setName,out img))return img;string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","sets",setName.ToLowerInvariant()+".png");if(!File.Exists(p))return null;try{using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read))using(var source=Image.FromStream(fs)){setIcons[setName]=new Bitmap(source);return setIcons[setName];}}catch{return null;}}
    static Color RuneLogoColor(int grade){return grade>=5?Color.FromArgb(232,168,56):grade==4?Color.FromArgb(239,135,251):grade==3?Color.FromArgb(72,196,236):grade==2?Color.FromArgb(64,210,110):Color.FromArgb(232,228,220);}
    static Bitmap TintSetFill(Image src,Color tint,int size){
      var bmp=HighQualityScale(src,size,size);
      var rect=new Rectangle(0,0,size,size);
      var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int bytes=Math.Abs(data.Stride)*size;var px=new byte[bytes];Marshal.Copy(data.Scan0,px,0,bytes);
      int tr=tint.R,tg=tint.G,tb=tint.B;
      for(int i=0;i<px.Length;i+=4){int a=px[i+3];if(a==0)continue;int lum=(px[i]*29+px[i+1]*150+px[i+2]*77)>>8;if(lum<125)continue;int r=tr*lum/210,g=tg*lum/210,b=tb*lum/210;if(r>255)r=255;if(g>255)g=255;if(b>255)b=255;px[i]=(byte)b;px[i+1]=(byte)g;px[i+2]=(byte)r;}
      Marshal.Copy(px,0,data.Scan0,bytes);bmp.UnlockBits(data);return bmp;
    }
    static GraphicsPath RoundRectPath(Rectangle r,float radius){return RoundRectPath(new RectangleF(r.X,r.Y,r.Width,r.Height),radius);}
    static GraphicsPath RoundRectPath(RectangleF r,float radius){
      var p=new GraphicsPath();float d=Math.Max(1f,Math.Min(radius*2f,Math.Min(r.Width,r.Height)));
      p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    static Color RuneStoneColor(bool ancient){return ancient?Color.FromArgb(214,168,78):Color.FromArgb(204,160,92);}
    static Bitmap PaintSlot(Image src,Color tint,int size,bool keepShade){return RecolorSlot(src,tint,size,size,keepShade);}
    static Bitmap RecolorSlot(Image src,Color tint,int w,int h,bool keepShade){
      var bmp=HighQualityScale(src,w,h);
      var rect=new Rectangle(0,0,w,h);
      var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int bytes=Math.Abs(data.Stride)*h;var px=new byte[bytes];Marshal.Copy(data.Scan0,px,0,bytes);
      int tr=tint.R,tg=tint.G,tb=tint.B;
      for(int i=0;i<px.Length;i+=4){int a=px[i+3];if(a==0)continue;if(!keepShade){px[i]=(byte)tb;px[i+1]=(byte)tg;px[i+2]=(byte)tr;continue;}int lum=(px[i]*29+px[i+1]*150+px[i+2]*77)>>8;double shade=0.52+0.70*(lum/255.0);int r=(int)(tr*shade),g=(int)(tg*shade),b=(int)(tb*shade);if(r>255)r=255;if(g>255)g=255;if(b>255)b=255;px[i]=(byte)b;px[i+1]=(byte)g;px[i+2]=(byte)r;}
      Marshal.Copy(px,0,data.Scan0,bytes);bmp.UnlockBits(data);return bmp;
    }
    static void ApplyAlphaMask(Bitmap dest,Bitmap mask){
      int w=dest.Width,h=dest.Height;if(mask.Width!=w||mask.Height!=h)return;
      var dr=dest.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      var mr=mask.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int db=Math.Abs(dr.Stride)*h,mb=Math.Abs(mr.Stride)*h;var dp=new byte[db];var mp=new byte[mb];
      Marshal.Copy(dr.Scan0,dp,0,db);Marshal.Copy(mr.Scan0,mp,0,mb);
      for(int y=0;y<h;y++){int di=y*dr.Stride,mi=y*mr.Stride;for(int x=0;x<w;x++){int a=dp[di+x*4+3]*mp[mi+x*4+3]/255;dp[di+x*4+3]=(byte)a;}}
      Marshal.Copy(dp,0,dr.Scan0,db);dest.UnlockBits(dr);mask.UnlockBits(mr);
    }
    static Bitmap TintEmblem(Image src,Color tint,int size){
      var bmp=HighQualityScale(src,size,size);
      var rect=new Rectangle(0,0,size,size);
      var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int bytes=Math.Abs(data.Stride)*size;var px=new byte[bytes];Marshal.Copy(data.Scan0,px,0,bytes);
      int tr=tint.R,tg=tint.G,tb=tint.B;
      for(int i=0;i<px.Length;i+=4){int a=px[i+3];if(a==0)continue;int lum=(px[i]*29+px[i+1]*150+px[i+2]*77)>>8;if(lum<70){px[i]=12;px[i+1]=10;px[i+2]=8;continue;}int r=tr*lum/190,g=tg*lum/190,b=tb*lum/190;if(r>255)r=255;if(g>255)g=255;if(b>255)b=255;px[i]=(byte)b;px[i+1]=(byte)g;px[i+2]=(byte)r;}
      Marshal.Copy(px,0,data.Scan0,bytes);bmp.UnlockBits(data);return bmp;
    }
    static Rectangle OpaqueBounds(Bitmap bmp,int minA){
      int w=bmp.Width,h=bmp.Height;var rect=new Rectangle(0,0,w,h);
      var data=bmp.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var px=new byte[bytes];Marshal.Copy(data.Scan0,px,0,bytes);bmp.UnlockBits(data);
      int minX=w,minY=h,maxX=-1,maxY=-1;
      for(int y=0;y<h;y++){int row=y*stride;for(int x=0;x<w;x++){if(px[row+x*4+3]<minA)continue;if(x<minX)minX=x;if(y<minY)minY=y;if(x>maxX)maxX=x;if(y>maxY)maxY=y;}}
      if(maxX<0)return rect;return new Rectangle(minX,minY,maxX-minX+1,maxY-minY+1);
    }
    static Bitmap CropOpaque(Image src){
      var bmp=src as Bitmap;bool own=false;if(bmp==null){bmp=new Bitmap(src);own=true;}
      var r=OpaqueBounds(bmp,16);r.Inflate(1,1);r=Rectangle.Intersect(r,new Rectangle(0,0,bmp.Width,bmp.Height));if(r.Width<1||r.Height<1)r=new Rectangle(0,0,bmp.Width,bmp.Height);
      var crop=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppArgb);
      using(var g=Graphics.FromImage(crop)){g.CompositingMode=CompositingMode.SourceOver;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(bmp,new Rectangle(0,0,r.Width,r.Height),r,GraphicsUnit.Pixel);}
      if(own)bmp.Dispose();return crop;
    }
    static PointF[] StarPoly(float cx,float cy,float r,float inner){
      var pts=new PointF[10];
      for(int i=0;i<10;i++){double a=-Math.PI/2+i*Math.PI/5;float rad=i%2==0?r:r*inner;pts[i]=new PointF(cx+(float)(rad*Math.Cos(a)),cy+(float)(rad*Math.Sin(a)));}
      return pts;
    }
    static void DrawGoldStar(Graphics g,float cx,float cy,float r){
      var pts=StarPoly(cx,cy,r,0.39f);
      PointF core=new PointF(cx,cy+r*0.04f);
      for(int i=0;i<5;i++){
        int t=i*2;
        var hi=new PointF[]{core,pts[(t+9)%10],pts[t]};
        var lo=new PointF[]{core,pts[t],pts[(t+1)%10]};
        Color cHi=i==0?Color.FromArgb(255,244,150):i==1||i==4?Color.FromArgb(255,214,70):Color.FromArgb(255,186,36);
        Color cLo=i==0?Color.FromArgb(255,200,48):Color.FromArgb(168,108,12);
        using(var b1=new SolidBrush(cHi))g.FillPolygon(b1,hi);
        using(var b2=new SolidBrush(cLo))g.FillPolygon(b2,lo);
      }
      using(var path=new GraphicsPath()){
        path.AddPolygon(pts);
        using(var p=new Pen(Color.FromArgb(62,36,6),Math.Max(1.4f,r*0.09f)){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawPath(p,path);
      }
    }
    static void DrawGoldStars(Graphics g,int count,int width,int bandH,int y0){
      count=Math.Max(1,Math.Min(6,count));float r=bandH*(count>=6?0.42f:0.47f);float spread=count>=5?width*0.88f:width*0.80f;float left=(width-spread)/2f;
      for(int i=0;i<count;i++){float t=count==1?0.5f:i/(float)(count-1);float cx=left+t*spread;float cy=y0+bandH*0.55f-(float)Math.Sin(t*Math.PI)*bandH*0.05f;DrawGoldStar(g,cx,cy,r);}
    }
    Image LoadPngFile(string path){if(string.IsNullOrEmpty(path)||!File.Exists(path))return null;try{using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))using(var img=Image.FromStream(fs))return new Bitmap(img);}catch{return null;}}
    static PointF[] SlotPentagon(int slot,float cx,float cy,float r){
      double[] tip={0,-90,180,140,90,40,0};
      double c=tip[Math.Max(1,Math.Min(6,slot))]*Math.PI/180.0;
      var pts=new PointF[5];float ax=0,ay=0;
      for(int i=0;i<5;i++){double t=c+2*i*Math.PI/5,n=i==0?r:((i==2||i==3)?r*0.42:r*0.68);pts[i]=new PointF(cx+(float)(n*Math.Cos(t)),cy+(float)(n*Math.Sin(t)));ax+=pts[i].X;ay+=pts[i].Y;}
      ax/=5f;ay/=5f;for(int i=0;i<5;i++)pts[i]=new PointF(pts[i].X-ax+cx,pts[i].Y-ay+cy);
      return pts;
    }
    static Bitmap PaintStoneFromMask(Image slotImg,int w,int h,bool ancient){
      var mask=HighQualityScale(slotImg,w,h);
      var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb);
      Color light=ancient?Color.FromArgb(198,162,96):Color.FromArgb(176,166,156);
      Color dark=ancient?Color.FromArgb(86,64,30):Color.FromArgb(58,52,48);
      var rect=new Rectangle(0,0,w,h);
      using(var g=Graphics.FromImage(bmp)){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        using(var br=new LinearGradientBrush(rect,light,dark,128f))g.FillRectangle(br,rect);
        using(var p=new Pen(Color.FromArgb(110,22,18,16),Math.Max(1.4f,w/42f))){
          g.DrawLine(p,w*0.20f,h*0.30f,w*0.52f,h*0.68f);
          g.DrawLine(p,w*0.58f,h*0.20f,w*0.82f,h*0.52f);
          g.DrawLine(p,w*0.28f,h*0.72f,w*0.64f,h*0.86f);
        }
        using(var p=new Pen(Color.FromArgb(50,230,220,210),Math.Max(1f,w/70f))){
          g.DrawLine(p,w*0.18f,h*0.22f,w*0.42f,h*0.18f);
          g.DrawLine(p,w*0.70f,h*0.28f,w*0.84f,h*0.48f);
        }
      }
      var mr=mask.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      var brp=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
      int mb=Math.Abs(mr.Stride)*h,bb=Math.Abs(brp.Stride)*h;var mp=new byte[mb];var bp=new byte[bb];
      Marshal.Copy(mr.Scan0,mp,0,mb);Marshal.Copy(brp.Scan0,bp,0,bb);
      for(int y=0;y<h;y++){
        int mi=y*mr.Stride,di=y*brp.Stride;
        for(int x=0;x<w;x++){
          int a=mp[mi+x*4+3];
          if(a<8){bp[di+x*4+3]=0;continue;}
          int lum=(mp[mi+x*4]*29+mp[mi+x*4+1]*150+mp[mi+x*4+2]*77)>>8;
          double shade=0.46+0.92*(lum/255.0);
          int n=((x*131)+(y*17))&15;shade*=0.96+(n-7)*0.006;
          int b=(int)(bp[di+x*4]*shade),gg=(int)(bp[di+x*4+1]*shade),rr=(int)(bp[di+x*4+2]*shade);
          if(rr>255)rr=255;if(gg>255)gg=255;if(b>255)b=255;
          if(rr<0)rr=0;if(gg<0)gg=0;if(b<0)b=0;
          bp[di+x*4]=(byte)b;bp[di+x*4+1]=(byte)gg;bp[di+x*4+2]=(byte)rr;bp[di+x*4+3]=(byte)a;
        }
      }
      Marshal.Copy(bp,0,brp.Scan0,bb);bmp.UnlockBits(brp);mask.UnlockBits(mr);mask.Dispose();
      return bmp;
    }
    static void DrawQualityGlow(Graphics g,Image slotImg,Color quality,int sx,int sy,int sw,int sh){
      int[] pad={10,6,3};float[] alpha={0.22f,0.38f,0.70f};
      for(int i=0;i<pad.Length;i++){
        int p=pad[i];
        using(var glow=RecolorSlot(slotImg,quality,sw+p*2,sh+p*2,false)){
          var cm=new ColorMatrix();cm.Matrix33=alpha[i];
          using(var ia=new ImageAttributes()){ia.SetColorMatrix(cm);g.DrawImage(glow,new Rectangle(sx-p,sy-p,sw+p*2,sh+p*2),0,0,sw+p*2,sh+p*2,GraphicsUnit.Pixel,ia);}
        }
      }
    }
    static void DrawPentagonStone(Graphics g,int slot,Color quality,bool ancient,int tile,out float cx,out float cy,out float radius,out GraphicsPath path){
      cx=tile/2f;cy=tile*0.58f;radius=tile*0.30f;
      var pts=SlotPentagon(slot,cx,cy,radius);
      path=new GraphicsPath();path.AddPolygon(pts);
      if(ancient){
        using(var glow=new Pen(Color.FromArgb(55,Color.White),tile*0.055f){LineJoin=LineJoin.Round})g.DrawPath(glow,path);
        using(var glow2=new Pen(Color.FromArgb(150,Color.White),tile*0.028f){LineJoin=LineJoin.Round})g.DrawPath(glow2,path);
      }
      Color light=ancient?Color.FromArgb(198,162,96):Color.FromArgb(168,158,148);
      Color dark=ancient?Color.FromArgb(78,56,26):Color.FromArgb(52,46,42);
      using(var pgb=new PathGradientBrush(path)){
        pgb.CenterColor=light;pgb.SurroundColors=new[]{dark};
        pgb.CenterPoint=new PointF(cx-radius*0.18f,cy-radius*0.22f);
        g.FillPath(pgb,path);
      }
      using(var p=new Pen(Color.FromArgb(90,18,16,14),1.8f)){
        g.SetClip(path);
        g.DrawLine(p,cx-radius*0.35f,cy-radius*0.1f,cx+radius*0.05f,cy+radius*0.35f);
        g.DrawLine(p,cx+radius*0.1f,cy-radius*0.28f,cx+radius*0.38f,cy+radius*0.08f);
        g.ResetClip();
      }
      using(var pen=new Pen(ancient?Color.White:Color.FromArgb(68,64,60),Math.Max(2.6f,tile*0.014f)){LineJoin=LineJoin.Round})g.DrawPath(pen,path);
    }
    Image GetGameRuneIcon(string setName,int slot,int grade,bool ancient,int stars,int level){
      slot=Math.Max(1,Math.Min(6,slot));if(stars<1)stars=1;if(stars>6)stars=6;if(level<0)level=0;
      string setKey=(setName??"").Trim().ToLowerInvariant();
      string key="normal-ancient-white-v1|"+setKey+"|"+slot+"|"+grade+"|"+(ancient?"1":"0")+"|"+stars+"|"+level;Image cached;if(runeIcons.TryGetValue(key,out cached))return cached;
      const int TILE=256;
      Color quality=RuneLogoColor(grade);
      var canvas=new Bitmap(TILE,TILE,PixelFormat.Format32bppArgb);
      using(var g=Graphics.FromImage(canvas)){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.CompositingQuality=CompositingQuality.HighQuality;g.Clear(Color.Transparent);
        DrawGoldStars(g,stars,TILE-6,52,1);
        Image slotImg=GetSlotLayer(slot);
        if(slotImg!=null){
          int stoneTop=68,stoneBox=TILE-stoneTop-4;
          float sc=Math.Min((TILE*0.82f)/slotImg.Width,stoneBox/(float)slotImg.Height);
          int sw=Math.Max(1,(int)Math.Round(slotImg.Width*sc)),sh=Math.Max(1,(int)Math.Round(slotImg.Height*sc));
          int sx=(TILE-sw)/2,sy=stoneTop+(stoneBox-sh)/2-6;
          if(ancient)DrawQualityGlow(g,slotImg,Color.White,sx,sy,sw,sh);
          using(var body=PaintStoneFromMask(slotImg,sw,sh,ancient))g.DrawImage(body,sx,sy,sw,sh);
          Image emblem=GetSetIcon(setKey);
          if(emblem!=null){
            int es=(int)(Math.Min(sw,sh)*0.56f);if(es<16)es=16;
            int ex=sx+(sw-es)/2,ey=sy+(sh-es)/2;
            using(var cropped=CropOpaque(emblem))
            using(var shade=TintEmblem(cropped,Color.FromArgb(18,14,12),es))
            using(var logo=TintEmblem(cropped,quality,es))
            using(var layer=new Bitmap(sw,sh,PixelFormat.Format32bppArgb))
            using(var mask=HighQualityScale(slotImg,sw,sh)){
              using(var lg=Graphics.FromImage(layer)){
                lg.Clear(Color.Transparent);lg.InterpolationMode=InterpolationMode.HighQualityBicubic;
                lg.DrawImage(shade,ex-sx+2,ey-sy+3,es,es);
                lg.DrawImage(logo,ex-sx,ey-sy,es,es);
              }
              ApplyAlphaMask(layer,mask);g.DrawImage(layer,sx,sy);
            }
          }
        }else{
          float cx,cy,radius;GraphicsPath path;
          DrawPentagonStone(g,slot,quality,ancient,TILE,out cx,out cy,out radius,out path);
          using(path){
            Image emblem=GetSetIcon(setKey);
            if(emblem!=null){
              int es=(int)(radius*1.12f);var st=g.Save();g.SetClip(path);
              using(var cropped=CropOpaque(emblem))
              using(var logo=TintEmblem(cropped,quality,es))
                g.DrawImage(logo,(int)(cx-es/2f),(int)(cy-es/2f),es,es);
              g.Restore(st);
            }
          }
        }
        DrawLevelPlus(g,level,quality,TILE);
      }
      runeIcons[key]=canvas;return canvas;
    }
    Image GetSlotLayer(int slot){
      slot=Math.Max(1,Math.Min(6,slot));
      if(slotLayers[slot]!=null)return slotLayers[slot];
      string[] roots={AppDomain.CurrentDomain.BaseDirectory,Application.StartupPath,Path.GetDirectoryName(Application.ExecutablePath)};
      for(int i=0;i<roots.Length;i++){
        if(string.IsNullOrEmpty(roots[i]))continue;
        var img=LoadPngFile(Path.Combine(roots[i],"assets","runes","_layers","slot"+slot+".png"));
        if(img!=null){slotLayers[slot]=img;return img;}
      }
      return null;
    }
    static void DrawLevelPlus(Graphics g,int level,Color quality,int tile){
      string lvl="+"+level;
      using(var gp=new GraphicsPath()){
        float em=tile*0.155f;
        var fmt=new StringFormat(StringFormat.GenericTypographic);
        try{gp.AddString(lvl,new FontFamily("Segoe UI"),(int)FontStyle.Bold,em,PointF.Empty,fmt);}
        catch{gp.AddString(lvl,FontFamily.GenericSansSerif,(int)FontStyle.Bold,em,PointF.Empty,fmt);}
        var b=gp.GetBounds();
        float x=tile*0.015f-b.X,y=tile-b.Height-tile*0.02f-b.Y;
        if(x+b.Width>tile-3)x=tile-3-b.Width-b.X;
        if(y<tile*0.62f)y=tile*0.62f-b.Y;
        using(var m=new Matrix()){m.Translate(x,y);gp.Transform(m);}
        float ow=Math.Max(3.8f,tile*0.018f);
        using(var q=new Pen(quality,ow+1.4f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawPath(q,gp);
        using(var k=new Pen(Color.FromArgb(18,14,10),Math.Max(1.6f,ow*0.32f)){LineJoin=LineJoin.Round})g.DrawPath(k,gp);
        using(var w=new SolidBrush(Color.FromArgb(248,250,255)))g.FillPath(w,gp);
      }
    }
    internal Image RtaSetIcon(string setName){return GetSetIcon(setName);}
    void GridMouseDown(object sender,DataGridViewCellMouseEventArgs e){
      if(e.Button!=MouseButtons.Right||e.RowIndex<0||viewMode!="upgrade")return;grid.CurrentCell=grid.Rows[e.RowIndex].Cells[Math.Max(0,e.ColumnIndex)];var r=grid.Rows[e.RowIndex].DataBoundItem as RuneRow;if(r==null)return;
      var menu=new ContextMenuStrip{BackColor=Panel,ForeColor=Color.White,ShowImageMargin=false,Font=new Font("Segoe UI Semibold",10)};var item=new ToolStripMenuItem(Loc.T("hide_upgrade")){ForeColor=Color.FromArgb(255,120,120)};item.Click+=(s,a)=>{hiddenUpgradeIds.Add(r.Id);RefreshUpgradeBadge();RefreshGrid();status.Text=Loc.T("hide_upgrade_done");};menu.Items.Add(item);menu.Show(grid,grid.PointToClient(Cursor.Position));
    }
    void GridKeyDown(object sender,KeyEventArgs e){if(e.Control&&e.KeyCode==Keys.J){e.SuppressKeyPress=true;e.Handled=true;OpenCraftMenu();}}
    void OpenCraftMenu(){if(grid.CurrentCell==null||grid.CurrentCell.RowIndex<0)return;var r=grid.Rows[grid.CurrentCell.RowIndex].DataBoundItem as RuneRow;if(r==null)return;string type="",stat="";string colName=grid.Columns[grid.CurrentCell.ColumnIndex].Name;int sub=colName=="Stat1"?0:colName=="Stat2"?1:colName=="Stat3"?2:colName=="Stat4"?3:-1;if(sub>=0&&sub<r.Subs.Count){type="Meule";stat=r.Subs[sub].Stat;}else if(colName=="Recommendation"&&r.RecommendTarget.Length>0){type="Gemme";stat=r.RecommendTarget;}if(type.Length==0||stat.Length==0){status.Text=Loc.L("Ctrl+J : sélectionnez une statistique ou la recommandation de gemme.","Ctrl+J: select a stat or the gem recommendation.");return;}if(type=="Meule"&&!IsGrindable(stat)){status.Text=stat+Loc.L(" ne peut pas être meulée."," cannot be ground.");return;}var menu=new ContextMenuStrip{BackColor=Panel,ForeColor=Color.White,ShowImageMargin=false,Font=new Font("Segoe UI Semibold",10)};menu.Items.Add(new ToolStripLabel(type.ToUpper()+"  •  "+r.Set+"  •  "+stat){ForeColor=Cyan});menu.Items.Add(new ToolStripSeparator());AddCraftItem(menu,r,type,stat,false,4,"SET VIOLET",Color.FromArgb(151,49,230));AddCraftItem(menu,r,type,stat,false,5,"SET LEGENDAIRE",Color.FromArgb(255,112,18));if(!r.Ancient){menu.Items.Add(new ToolStripSeparator());AddCraftItem(menu,r,type,stat,true,4,"IMM. VIOLET",Color.FromArgb(151,49,230));AddCraftItem(menu,r,type,stat,true,5,"IMM. LEGENDAIRE",Color.FromArgb(255,112,18));}Rectangle cell=grid.GetCellDisplayRectangle(grid.CurrentCell.ColumnIndex,grid.CurrentCell.RowIndex,true);menu.Show(grid,new Point(cell.Left,cell.Bottom));}
    void AddCraftItem(ContextMenuStrip menu,RuneRow r,string type,string stat,bool imm,int grade,string label,Color color){int count=RuneEngine.StockCountDetail(r,type,stat,imm,grade);var item=new ToolStripMenuItem(label+"  x"+count){ForeColor=color,Enabled=count>0};item.Click+=(s,e)=>{RuneEngine.ClearStock(r,type,stat,imm,grade);if(type=="Gemme")RuneEngine.Calculate(all);RefreshAfterStockChange();int remaining=RuneEngine.StockCount(r,type,stat);status.Text=label+" "+type.ToLowerInvariant()+" "+stat+Loc.L(" : stock vidé — restant utilisable x",": stock emptied — usable left x")+remaining+".";};menu.Items.Add(item);}
    void RefreshAfterStockChange(){RefreshUpgradeBadge();if(viewMode=="upgrade")RefreshGrid();else grid.Invalidate(true);}
    void ShowSkillUps(){ShowSkillUps(4);}
    // stars=4 : bouton SKILL-UP 4 etoiles (existant) ; stars=5 : bouton SKILL-UP 5 etoiles.
    void ShowSkillUps(int stars){
      Button tierButton=stars==5?skill5Button:skillButton;Func<List<SkillUpGroup>> source=()=>stars==5?skillGroups5:skillGroups;
      if(ToggleOffTool(tierButton))return;
      if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){MessageBox.Show(Loc.T("import_first"),Loc.T("skill_title"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
      string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog)){MessageBox.Show(Loc.T("catalog_missing"),Loc.T("skill_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);return;}
      List<SkillUpGroup> groups;try{UseWaitCursor=true;if(skillGroups.Count==0&&skillGroups5.Count==0)RefreshSkillUpSummary();groups=source().ToList();}catch(Exception ex){MessageBox.Show(Loc.T("skill_analyse_fail",ex.Message),Loc.T("skill_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);return;}finally{UseWaitCursor=false;}
      var f=new Form{Text=stars==5?Loc.T("skill5_title"):Loc.T("skill_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1280,820),MinimumSize=new Size(950,620),StartPosition=FormStartPosition.CenterParent};
      var head=new Panel{Dock=DockStyle.Top,Height=128,BackColor=Panel,Padding=new Padding(22,14,22,12)};f.Controls.Add(head);head.Controls.Add(new Label{Text=stars==5?"SKILL-UP 5★":"SKILL-UP 4★",ForeColor=Color.FromArgb(244,96,178),Font=new Font("Segoe UI Semibold",22),AutoSize=true,Location=new Point(20,12)});
      var summary=new Label{ForeColor=Color.Gainsboro,AutoSize=true,Location=new Point(230,25),Font=new Font("Segoe UI",11)};head.Controls.Add(summary);
      bool stockIncluded=RuneEngine.SkillUpStockIncluded(currentFile);var info=new Label{Text=stars==5?Loc.T("skill5_info"):stockIncluded?Loc.T("skill_protected"):Loc.T("skill_sealed"),ForeColor=stockIncluded?Color.FromArgb(175,188,203):Color.FromArgb(255,184,85),AutoSize=true,Location=new Point(22,92),Font=new Font("Segoe UI",9)};head.Controls.Add(info);
      var searchHint=new Label{Text=Loc.T("skill_search"),ForeColor=Color.FromArgb(140,155,170),AutoSize=true,Location=new Point(650,8),Font=new Font("Segoe UI",8)};head.Controls.Add(searchHint);
      var searchSkill=new TextBox{BackColor=Bg,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Location=new Point(650,24),Size=new Size(220,30),Font=new Font("Segoe UI",11)};head.Controls.Add(searchSkill);
      bool familyMode=false;
      var elemBar=new ElementFilterBar{Location=new Point(230,58),Size=new Size(640,30),BackColor=Panel,Label=k=>k==null?Loc.T("elem_all"):ElementName(k)};head.Controls.Add(elemBar);
      var familyButton=Button(Loc.T("skill_families"),880,22,175,Color.FromArgb(70,110,150));head.Controls.Add(familyButton);familyButton.Visible=stars!=5;
      var hiddenButton=Button(Loc.T("skill_hidden_show"),1065,22,190,Color.FromArgb(82,70,135));head.Controls.Add(hiddenButton);
      var flow=new BufferedFlow{Dock=DockStyle.Fill,BackColor=Bg,AutoScroll=true,Padding=new Padding(14),WrapContents=true};f.Controls.Add(flow);flow.BringToFront();
      var familyTip=new ToolTip();var familyCards=new List<Tuple<Control,SkillUpFamily,string>>();int familyBuiltRevision=-1;bool showingFamilies=false;
      var emptyFam=new Label{Text=Loc.T("skill_gap_none"),ForeColor=Color.Silver,AutoSize=true,Font=new Font("Segoe UI",13),Margin=new Padding(20),Visible=false};
      Action buildFamilyCards=()=>{if(familyBuiltRevision==skillGroupsRevision&&familyCards.Count==skillFamilies.Count)return;foreach(var old in familyCards){if(!old.Item1.IsDisposed)old.Item1.Dispose();}familyCards.Clear();showingFamilies=false;foreach(var fam in skillFamilies){var card=SkillFamilyCard(fam,familyTip);familyCards.Add(Tuple.Create(card,fam,string.IsNullOrEmpty(fam.Search)?(fam.Family+" "+string.Join(" ",fam.Elements.Select(e=>e.Name+" "+e.Element))):fam.Search));}familyBuiltRevision=skillGroupsRevision;};
      Action render=null;render=delegate{
        string find=searchSkill.Text.Trim();
        familyButton.Text=familyMode?Loc.T("skill_fodder"):Loc.T("skill_families");
        familyButton.BackColor=familyMode?Color.FromArgb(183,71,145):Color.FromArgb(70,110,150);
        if(familyMode){
          hiddenButton.Visible=false;elemBar.Visible=false;
          buildFamilyCards();
          flow.SuspendLayout();
          if(!showingFamilies){ClearDisposing(flow,familyCards.Select(x=>x.Item1).Concat(new Control[]{emptyFam}));foreach(var x in familyCards)flow.Controls.Add(x.Item1);flow.Controls.Add(emptyFam);showingFamilies=true;}
          int vis=0,gaps=0;foreach(var x in familyCards){bool show=find.Length==0||x.Item3.IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0;x.Item1.Visible=show;if(show){vis++;gaps+=x.Item2.Gaps;}}
          emptyFam.Visible=vis==0;flow.ResumeLayout();
          summary.Text=string.Format(Loc.T("skill_family_sum"),vis.ToString("N0"),gaps.ToString("N0"));
          info.Text=Loc.T("skill_family_hint");info.ForeColor=Color.FromArgb(175,188,203);
        }else{
          hiddenButton.Visible=true;elemBar.Visible=true;showingFamilies=false;
          flow.SuspendLayout();ClearDisposing(flow,familyCards.Select(x=>x.Item1).Concat(new Control[]{emptyFam}));
          var baseGroups=showHiddenSkillTargets?groups:WithoutHiddenFodder(groups);
          var matching=baseGroups.Where(x=>(showHiddenSkillTargets||!hiddenSkillTargetIds.Contains(x.Target.MasterId))&&(find.Length==0||(x.Target.Name+" "+x.Target.Family).IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
          elemBar.SetCounts(matching.GroupBy(x=>(x.Target.Element??"").ToLowerInvariant()).ToDictionary(x=>x.Key,x=>x.Count()),matching.Count);
          var visible=elemBar.Selected==null?matching:matching.Where(x=>string.Equals(x.Target.Element,elemBar.Selected,StringComparison.OrdinalIgnoreCase)).ToList();
          foreach(var group in visible)flow.Controls.Add(SkillCard(group,hiddenSkillTargetIds.Contains(group.Target.MasterId),render));
          int hidden=groups.Count(x=>hiddenSkillTargetIds.Contains(x.Target.MasterId));
          summary.Text=string.Format(Loc.T("skill_summary"),visible.Count.ToString("N0"),(stars==5?RuneEngine.SkillUp5UsableTotal(WithoutHiddenFodder(visible)):WithoutHiddenFodder(visible).Sum(x=>x.UsableUpgrades)).ToString("N0"),hidden.ToString("N0"),hidden>1?"s":"");
          hiddenButton.Text=showHiddenSkillTargets?Loc.T("skill_hidden_hide"):Loc.T("skill_hidden_show");
          info.Text=stars==5?Loc.T("skill5_info"):stockIncluded?Loc.T("skill_protected"):Loc.T("skill_sealed");
          info.ForeColor=stockIncluded?Color.FromArgb(175,188,203):Color.FromArgb(255,184,85);
          if(flow.Controls.Count==0)flow.Controls.Add(new Label{Text=hidden>0&&!showHiddenSkillTargets?Loc.T("skill_empty_hidden"):Loc.T("skill_empty_none"),ForeColor=Color.Silver,AutoSize=true,Font=new Font("Segoe UI",13),Margin=new Padding(20)});
          flow.ResumeLayout();
        }
      };
      hiddenButton.Click+=(s,e)=>{showHiddenSkillTargets=!showHiddenSkillTargets;render();};elemBar.SelectedChanged+=(s,e)=>render();
      familyButton.Click+=(s,e)=>{familyMode=!familyMode;if(familyMode)UseWaitCursor=true;render();UseWaitCursor=false;};
      var searchDebounce=new Timer{Interval=120};searchDebounce.Tick+=(s,e)=>{searchDebounce.Stop();render();};
      searchSkill.TextChanged+=(s,e)=>{searchDebounce.Stop();searchDebounce.Start();};render();
      int seenSkillRevision=skillGroupsRevision;var liveSkillTimer=new Timer{Interval=500};liveSkillTimer.Tick+=(s,e)=>{if(seenSkillRevision==skillGroupsRevision)return;seenSkillRevision=skillGroupsRevision;groups=source().ToList();stockIncluded=RuneEngine.SkillUpStockIncluded(currentFile);render();};f.Shown+=(s,e)=>liveSkillTimer.Start();f.FormClosed+=(s,e)=>{searchDebounce.Stop();searchDebounce.Dispose();liveSkillTimer.Stop();liveSkillTimer.Dispose();};OpenToolFrom(tierButton,f,1280,true);
    }
    // retire les controles d'un conteneur en detruisant ceux qui ne seront pas reutilises (sinon fuite de handles Windows)
    static void ClearDisposing(Control host,IEnumerable<Control> keep){
      var kept=new HashSet<Control>(keep);var old=host.Controls.Cast<Control>().ToList();host.Controls.Clear();
      foreach(var c in old)if(!kept.Contains(c)&&!c.IsDisposed)c.Dispose();
    }
    Control SkillCard(SkillUpGroup group,bool hidden,Action refresh){
      var card=new Panel{Width=575,Height=190,BackColor=hidden?Color.FromArgb(34,27,39):Color.FromArgb(13,23,36),Margin=new Padding(10),Padding=new Padding(12)};var accent=new Panel{BackColor=hidden?Color.FromArgb(115,90,125):Color.FromArgb(210,70,155),Dock=DockStyle.Left,Width=4};card.Controls.Add(accent);
      var portrait=MonsterPicture(group.Target,82);portrait.Location=new Point(18,18);card.Controls.Add(portrait);string skillName=group.Target.SkillUpsToMax>0?string.Format(Loc.T("skill_progress"),group.Target.Name,group.Target.SkillUpsUsed,group.Target.SkillUpsToMax):group.Target.Name;card.Controls.Add(new Label{Text=skillName,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",15),AutoSize=true,Location=new Point(112,18)});card.Controls.Add(new Label{Text=group.Target.Family+"  •  "+ElementName(group.Target.Element)+"  •  "+Loc.T("skill_native",group.Target.NaturalStars),ForeColor=Color.FromArgb(166,182,200),Font=new Font("Segoe UI",9),AutoSize=true,Location=new Point(113,50)});card.Controls.Add(new Label{Text=Loc.T("skill_usable",group.UsableUpgrades,group.UsableUpgrades>1?"s":""),ForeColor=group.UsableUpgrades>0?Color.FromArgb(80,225,160):Color.FromArgb(150,163,180),Font=new Font("Segoe UI Semibold",11),AutoSize=true,Location=new Point(113,76)});
      card.Controls.Add(new Label{Text=hidden?Loc.T("skill_hidden_card"):group.Fodders.Count>0?Loc.T("skill_fodder_ok"):Loc.T("skill_fodder_none"),ForeColor=hidden?Color.FromArgb(205,150,220):group.Fodders.Count>0?Color.FromArgb(20,184,210):Color.FromArgb(150,163,180),Font=new Font("Segoe UI Semibold",9),AutoSize=true,Location=new Point(18,113)});int x=170;var fodderPics=new List<Tuple<Control,SkillUpMonster>>();var stacks=group.Fodders.GroupBy(v=>v.MasterId).Select(v=>new{Monster=v.First(),Count=v.Count()}).OrderByDescending(v=>v.Count).ThenBy(v=>v.Monster.Name).ToList();foreach(var stack in stacks.Take(6)){var fodder=stack.Monster;bool fodderHidden=hiddenSkillFodderIds.Contains(fodder.MasterId);var pic=MonsterPicture(fodder,48);pic.Location=new Point(x,106);pic.Tag=fodder;if(fodderHidden){var hp=pic;hp.Paint+=(ps,pe)=>{using(var veil=new SolidBrush(Color.FromArgb(175,8,15,24)))pe.Graphics.FillRectangle(veil,hp.ClientRectangle);pe.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var pen=new Pen(Color.FromArgb(230,255,110,120),2.4f)){int m=hp.Width/4;pe.Graphics.DrawEllipse(pen,m,m,hp.Width-2*m-1,hp.Height-2*m-1);pe.Graphics.DrawLine(pen,m+3,hp.Height-m-4,hp.Width-m-4,m+3);}};}var tip=new ToolTip();card.Disposed+=(ds,de)=>tip.Dispose();tip.SetToolTip(pic,fodder.Name+" • "+ElementName(fodder.Element)+" • "+Loc.T("skill_native",fodder.NaturalStars)+" • ×"+stack.Count+(fodderHidden?" • "+Loc.T("skill_fodder_hidden_tip"):""));card.Controls.Add(pic);fodderPics.Add(Tuple.Create((Control)pic,fodder));card.Controls.Add(new Label{Text=fodderHidden?"—":"×"+stack.Count,ForeColor=fodderHidden?Color.FromArgb(120,130,145):Color.FromArgb(238,214,166),BackColor=Color.Transparent,Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleCenter,Location=new Point(x,155),Size=new Size(48,22)});x+=62;}if(stacks.Count>6)card.Controls.Add(new Label{Text="+"+(stacks.Count-6)+" types",ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),AutoSize=true,Location=new Point(x+2,128)});var menu=new ContextMenuStrip{BackColor=Panel,ForeColor=Color.White,ShowImageMargin=false,Font=new Font("Segoe UI Semibold",10)};var toggle=new ToolStripMenuItem(hidden?Loc.T("skill_unhide"):Loc.T("skill_hide")){ForeColor=hidden?Color.FromArgb(120,230,175):Color.FromArgb(255,125,135)};toggle.Click+=(s,e)=>{if(hidden)hiddenSkillTargetIds.Remove(group.Target.MasterId);else hiddenSkillTargetIds.Add(group.Target.MasterId);SaveEngineSettings();RefreshSkillUpBadge();refresh();};menu.Items.Add(toggle);      AttachContextMenu(card,menu);
      foreach(var fp in fodderPics){var fodder=fp.Item2;bool fh=hiddenSkillFodderIds.Contains(fodder.MasterId);var fm=new ContextMenuStrip{BackColor=Panel,ForeColor=Color.White,ShowImageMargin=false,Font=new Font("Segoe UI Semibold",10)};var item=new ToolStripMenuItem(Loc.T(fh?"skill_fodder_unhide":"skill_fodder_hide",fodder.Name)){ForeColor=fh?Color.FromArgb(120,230,175):Color.FromArgb(255,125,135)};int mid=fodder.MasterId;item.Click+=(s,e)=>ToggleHiddenFodder(mid,refresh);fm.Items.Add(item);fm.Items.Add(new ToolStripSeparator());var t2=new ToolStripMenuItem(toggle.Text){ForeColor=toggle.ForeColor};t2.Click+=(s,e)=>toggle.PerformClick();fm.Items.Add(t2);fp.Item1.ContextMenuStrip=fm;}
      return card;
    }
    Control SkillFamilyCard(SkillUpFamily fam,ToolTip tip){
      var rows=fam.Rows!=null&&fam.Rows.Count>0?fam.Rows:new List<SkillUpFamilyRow>{new SkillUpFamilyRow{Family=fam.Family,Elements=fam.Elements??new List<SkillUpElementGap>()}};
      int cols=Math.Max(1,rows.Max(r=>Math.Max(1,r.Elements.Count)));
      bool dual=rows.Count>1;
      int rowPitch=dual?132:110;
      var card=new Panel{Width=Math.Max(620,24+cols*118),Height=52+rows.Count*rowPitch,BackColor=Color.FromArgb(13,23,36),Margin=new Padding(10)};
      var accent=new Panel{BackColor=fam.Gaps>0?Color.FromArgb(255,170,40):Color.FromArgb(80,200,140),Dock=DockStyle.Left,Width=4};card.Controls.Add(accent);
      card.Controls.Add(new Label{Text=fam.Family,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",14),AutoSize=true,Location=new Point(18,8)});
      card.Controls.Add(new Label{Text=string.Format(Loc.T("skill_elem_gap"),fam.Gaps)+"  •  "+Loc.T("skill_native",4),ForeColor=Color.FromArgb(166,182,200),Font=new Font("Segoe UI",9),AutoSize=true,Location=new Point(18,32)});
      int y=dual?54:58;
      foreach(var row in rows){
        if(dual)card.Controls.Add(new Label{Text=row.Family+"  •  "+(row.Collab?Loc.T("skill_row_collab"):Loc.T("skill_row_sw")),ForeColor=row.Collab?Color.FromArgb(255,184,85):Color.FromArgb(140,190,220),Font=new Font("Segoe UI Semibold",8),AutoSize=true,Location=new Point(18,y)});
        int x=18;int picY=dual?y+16:y;
        foreach(var el in row.Elements){
          var pic=MonsterPicture(el.Display,52);pic.Location=new Point(x,picY);if(!el.Owned)pic.Enabled=false;card.Controls.Add(pic);
          string st=el.FullySkilled?Loc.T("skill_max"):(el.Owned?string.Format(Loc.T("skill_missing"),el.Need):Loc.T("skill_not_owned"));
          Color sc=el.FullySkilled?Color.FromArgb(80,225,160):(el.Owned?Color.FromArgb(255,170,40):Color.FromArgb(150,163,180));
          card.Controls.Add(new Label{Text=ElementName(el.Element),ForeColor=Color.Gainsboro,Font=new Font("Segoe UI",8),TextAlign=ContentAlignment.MiddleCenter,Location=new Point(x,picY+54),Size=new Size(52,16)});
          card.Controls.Add(new Label{Text=st,ForeColor=sc,Font=new Font("Segoe UI Semibold",8),TextAlign=ContentAlignment.MiddleCenter,Location=new Point(x-8,picY+70),Size=new Size(68,18)});
          if(tip!=null)tip.SetToolTip(pic,el.Name+" • "+ElementName(el.Element)+" • "+st+(el.Owned?" • "+el.Used+"/"+el.ToMax:""));
          x+=118;
        }
        y+=rowPitch;
      }
      return card;
    }
    void AttachContextMenu(Control control,ContextMenuStrip menu){control.ContextMenuStrip=menu;foreach(Control child in control.Controls)AttachContextMenu(child,menu);}
    void QueueWorldBossRealtimeCalculation(){worldBossRevision++;if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile))return;worldBossTimer.Stop();worldBossTimer.Start();}
    string WorldBossPlanPath(){string folder=WorldBossDataFolder(),path=Path.Combine(folder,"worldboss-plan.json"),legacy=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"worldboss-plan.json"),protectedPlan=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"worldboss-plan-optimise-protege.json"),marker=Path.Combine(folder,"worldboss-protection-v2.applied");try{Directory.CreateDirectory(folder);if(File.Exists(protectedPlan)&&!File.Exists(marker)){File.Copy(protectedPlan,path,true);File.WriteAllText(marker,DateTime.UtcNow.ToString("O"));}else if(!File.Exists(path)&&File.Exists(legacy))File.Copy(legacy,path,false);}catch{}return path;}
    WorldBossResult LoadWorldBossPlan(){try{string path=WorldBossPlanPath();if(!File.Exists(path))return null;var saved=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256}.Deserialize<WorldBossSavedPlan>(File.ReadAllText(path));var plan=saved==null?null:saved.ToResult();if(plan==null||plan.Rows==null||plan.Rows.Count==0)return null;
      // Les IDs d'équipement restent valides même si la formule ou son libellé
      // évolue. On recharge donc le verrou, puis les scores sont recalculés et le
      // plan est sauvegardé automatiquement sous la formule courante.
      plan.Formula=WorldBossResult.CurrentFormula;return plan;}catch{return null;}}
    void SaveWorldBossPlan(WorldBossResult result){if(result==null)return;try{var saved=WorldBossSavedPlan.From(result);string path=WorldBossPlanPath(),protectedPath=Path.Combine(Path.GetDirectoryName(path),"worldboss-plan-optimise-protege.json"),temporary=path+".tmp";if(File.Exists(path)&&!File.Exists(protectedPath))File.Copy(path,protectedPath,false);File.WriteAllText(temporary,new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=256}.Serialize(saved));if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);}catch(Exception ex){status.Text=Loc.L("Plan World Boss non sauvegardé : ","World Boss plan not saved: ")+ex.Message;}}
    void StartWorldBossRealtimeCalculation(){if(worldBossCalculating||string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile))return;int calculationRevision=worldBossRevision;string file=currentFile,catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog))return;string[] liveEvents=liveSavedEvents.ToArray();WorldBossResult previousPlan=worldBossLatest??LoadWorldBossPlan();worldBossCalculating=true;System.Threading.ThreadPool.QueueUserWorkItem(_=>{WorldBossResult calculated=null;Exception error=null;try{using(Perf.T("WorldBoss calcul (fond)"))calculated=WorldBossOptimizer.Analyze(file,catalog,liveEvents,previousPlan);}catch(Exception ex){error=ex;}try{BeginInvoke((MethodInvoker)delegate{worldBossCalculating=false;if(error!=null){status.Text=Loc.L("Mise à jour World Boss reportée : ","World Boss update postponed: ")+error.Message;return;}if(calculated==null)return;worldBossCalculatedFile=file;worldBossLatest=calculated;RefreshWorldBossSaleProtection();SaveWorldBossPlan(calculated);if(worldBossSeen==null){worldBossSeen=calculated;worldBossChanges.Clear();}else BuildWorldBossChanges(worldBossSeen,calculated);RefreshWorldBossUpdateBadge();long wbTopId=0;int wbTop=grid.FirstDisplayedScrollingRowIndex;if(wbTop>=0&&wbTop<grid.Rows.Count){var wbVisible=grid.Rows[wbTop].DataBoundItem as RuneRow;if(wbVisible!=null)wbTopId=wbVisible.Id;}
// RefreshWorldBossSaleProtection() met a jour rune.Action en memoire (protection WB) mais
// la grille liee au DataGridView n'est jamais repeinte : sans ce refresh, une rune WB
// protegee reste affichee "Sell" jusqu'au prochain tri/filtre manuel. On ne rappelle PAS
// RefreshCurrentView() ici (elle relance QueueWorldBossRealtimeCalculation() en fin de
// methode -> boucle infinie avec ce callback WB lui-meme).
if(viewMode=="obtained")SortObtained();else if(viewMode=="reeval")SortReeval();else RefreshGrid();
RestoreGridPosition(wbTopId,wbTop);
if(currentFile!=file||calculationRevision!=worldBossRevision)QueueWorldBossRealtimeCalculation();});}catch{worldBossCalculating=false;}});}
    void BuildWorldBossChanges(WorldBossResult before,WorldBossResult after){worldBossChanges.Clear();if(after.OptimizedTotal<=before.OptimizedTotal+0.01)return;var old=before.Rows.ToDictionary(x=>x.UnitId);var now=after.Rows.ToDictionary(x=>x.UnitId);foreach(var row in after.Rows){WorldBossRow previous;if(!old.TryGetValue(row.UnitId,out previous)){worldBossChanges.Add(new WorldBossChangeRow{Monster=row.Monster,Changement=Loc.L("Nouveau monstre dans les 60","New monster in the top 60"),Actuel=Loc.L("Hors classement","Unranked"),Nouveau=Loc.L("Équipe ","Team ")+row.Team+Loc.L(" • position "," • position ")+row.Position,Gain=row.OptimizedScore});continue;}double gain=row.OptimizedScore-previous.OptimizedScore;var oldRunes=previous.RuneDetails.ToDictionary(x=>x.Slot);foreach(var rune in row.RuneDetails){WorldBossRuneView oldRune;if(!oldRunes.TryGetValue(rune.Slot,out oldRune)||oldRune.Id!=rune.Id)worldBossChanges.Add(new WorldBossChangeRow{Monster=row.Monster,Changement="Rune slot "+rune.Slot,Actuel=oldRune==null?"Aucune":oldRune.Set+" #"+oldRune.Id,Nouveau=rune.Set+" #"+rune.Id,Gain=gain});}for(int i=0;i<row.ArtifactDetails.Count;i++){var artifact=row.ArtifactDetails[i];var oldArtifact=i<previous.ArtifactDetails.Count?previous.ArtifactDetails[i]:null;if(oldArtifact==null||oldArtifact.Id!=artifact.Id)worldBossChanges.Add(new WorldBossChangeRow{Monster=row.Monster,Changement=Loc.L("Artefact ","Artifact ")+artifact.Kind+" "+artifact.Restriction,Actuel=oldArtifact==null?"Aucun":oldArtifact.Kind+" "+oldArtifact.Restriction+" #"+oldArtifact.Id,Nouveau=artifact.Kind+" "+artifact.Restriction+" #"+artifact.Id,Gain=gain});}}foreach(var row in before.Rows.Where(x=>!now.ContainsKey(x.UnitId)))worldBossChanges.Add(new WorldBossChangeRow{Monster=row.Monster,Changement=Loc.L("Monstre remplacé","Monster replaced"),Actuel=Loc.L("Équipe ","Team ")+row.Team+Loc.L(" • position "," • position ")+row.Position,Nouveau=Loc.L("Hors des 60","Out of the top 60"),Gain=-row.OptimizedScore});}
    // Avant (design solid-color d'avant le style "fantome") : ecrasait BackColor en
    // plein rouge/bleu ET perdait le padding droit (Padding.Empty / (38,0,0,0)) —
    // bouton devenait plein et le texte collait au bord droit, faisant paraitre
    // l'ecart avec SKILL-UP plus petit qu'il ne l'est. Fix : garde le style fantome
    // (fond sombre + contour), seul le contour change de couleur pour signaler l'etat,
    // padding droit toujours 16 comme les autres boutons.
    void RefreshWorldBossUpdateBadge(){if(worldBossBadge!=null){int count=worldBossLatest==null?0:worldBossLatest.Rows.Count(x=>x.Gain>0.5);worldBossBadge.Text=count.ToString();worldBossBadge.Visible=count>0;if(worldBossButton!=null)worldBossButton.Padding=count>0?new Padding(38,0,16,0):new Padding(16,0,16,0);worldBossBadge.BringToFront();SetActionBorder(worldBossButton,worldBossBadge,count>0);if(count>0)new ToolTip().SetToolTip(worldBossBadge,count+Loc.L(" monstre(s) avec une amélioration World Boss"," monster(s) with a World Boss upgrade"));RelayoutRow2();}if(worldBossLatest!=null)RefreshOpenWorldBoss(worldBossLatest);}
    void RefreshOpenWorldBoss(WorldBossResult result){
      if(result==null)return;
      var main=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Text==Loc.L("World Boss — Maximum absolu","World Boss — Absolute maximum"));
      if(main!=null&&!main.IsDisposed){var head=main.Controls.OfType<Panel>().FirstOrDefault();var grid=main.Controls.OfType<BufferedGrid>().FirstOrDefault();if(grid!=null){grid.DataSource=null;var toggle=head==null?null:head.Controls.OfType<Button>().FirstOrDefault(x=>x.Name=="OptimizedToggle");bool showAll=toggle!=null&&Convert.ToBoolean(toggle.Tag);grid.DataSource=result.Rows.Where(x=>showAll||!string.Equals(x.RuneSets,Loc.L("Équipement actuel conservé","Current gear kept"),StringComparison.OrdinalIgnoreCase)).ToList();grid.Refresh();}if(head!=null){double gain=result.OptimizedTotal-result.CurrentTotal;var summary=head.Controls.OfType<Label>().FirstOrDefault(x=>x.Location.Y==48);if(summary!=null)summary.Text=result.TeamScores+"  •  "+result.WaterCount+Loc.L(" monstres Eau"," Water monsters");var changes=head.Controls.OfType<Button>().FirstOrDefault(x=>x.Text.StartsWith(Loc.L("CHANGEMENTS DÉTECTÉS","CHANGES DETECTED"),StringComparison.Ordinal));if(changes!=null){changes.Text=Loc.L("CHANGEMENTS DÉTECTÉS  ","CHANGES DETECTED  ")+worldBossChanges.Count;changes.BackColor=worldBossChanges.Count>0?Color.FromArgb(190,68,58):Color.FromArgb(53,94,116);}var skills=head.Controls.OfType<Button>().FirstOrDefault(x=>x.Text.StartsWith(Loc.L("MONTER 40 + SKILL-UP","LEVEL 40 + SKILL-UP"),StringComparison.Ordinal));if(skills!=null)skills.Text=Loc.L("MONTER 40 + SKILL-UP  ","LEVEL 40 + SKILL-UP  ")+result.SkillRecommendations.Count;}}
      var sigmarusTest=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Name=="SigmarusWorldBossTest");if(sigmarusTest!=null&&!sigmarusTest.IsDisposed)RefreshSigmarusTest(sigmarusTest,result);
      var advice=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Text==Loc.L("Monter niveau 40 + Skill-up — World Boss","Level 40 + Skill-up — World Boss"));
      if(advice!=null&&!advice.IsDisposed){var grid=advice.Controls.OfType<BufferedGrid>().FirstOrDefault();if(grid!=null){grid.DataSource=null;var hideButton=advice.Controls.OfType<Button>().FirstOrDefault(x=>x.Name=="HideFinishedToggle");bool hide=hideButton!=null&&Convert.ToBoolean(hideButton.Tag);grid.DataSource=result.SkillRecommendations.Where(x=>!hide||x.Missing>0||x.NeedsLevel40).ToList();grid.Refresh();}var title=advice.Controls.OfType<Label>().FirstOrDefault();if(title!=null)title.Text=result.SkillRecommendations.Count==0?Loc.L("MONTER 40 + SKILL-UP\nClassement pur hors équipements","LEVEL 40 + SKILL-UP\nPure ranking without gear"):Loc.L("MONTER 40 + SKILL-UP\nTous les exemplaires • classement pur hors équipements","LEVEL 40 + SKILL-UP\nAll copies • pure ranking without gear");}
      foreach(var equipment in Application.OpenForms.Cast<Form>().Where(x=>x.Name=="WorldBossEquipment"&&!x.IsDisposed).ToList()){long unitId=equipment.Tag is long?(long)equipment.Tag:0;var updated=result.Rows.FirstOrDefault(x=>x.UnitId==unitId);if(updated!=null)PopulateWorldBossEquipment(equipment,updated);}
    }
    void ShowWorldBossChanges(WorldBossResult result,Form owner){var f=new Form{Text=Loc.L("Changements World Boss détectés","World Boss changes detected"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1150,720),MinimumSize=new Size(850,520),StartPosition=FormStartPosition.CenterParent};var title=new Label{Text=Loc.L("AMÉLIORATIONS DÉTECTÉES EN TEMPS RÉEL\nMonstres, runes et artefacts à remplacer depuis ta dernière consultation","UPGRADES DETECTED IN REAL TIME\nMonsters, runes and artifacts to replace since your last visit"),Dock=DockStyle.Top,Height=76,BackColor=Panel,ForeColor=Color.FromArgb(255,178,55),Font=new Font("Segoe UI Semibold",16),Padding=new Padding(18,9,4,4)};var g=new BufferedGrid{Dock=DockStyle.Fill,BackgroundColor=Bg,BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,RowTemplate={Height=48},GridColor=Color.FromArgb(45,61,75)};g.EnableHeadersVisualStyles=false;g.ColumnHeadersHeight=44;g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(34,116,151),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),SelectionBackColor=Color.FromArgb(34,116,151)};g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,Font=new Font("Segoe UI",10),SelectionBackColor=Color.FromArgb(35,66,84),SelectionForeColor=Color.White};Action<string,string,int> col=(p,h,w)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=p,HeaderText=h,FillWeight=w,AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});col("Monster",Loc.L("Monstre","Monster"),160);col("Changement",Loc.L("À modifier","To change"),150);col("Actuel","Actuel",230);col("Nouveau",Loc.L("Nouveau conseillé","New advice"),250);col("Gain",Loc.L("Gain total du monstre","Monster total gain"),110);g.Columns[4].DefaultCellStyle.Format="+0;-0;0";g.Columns[4].DefaultCellStyle.ForeColor=Color.FromArgb(95,235,165);g.DataSource=worldBossChanges.ToList();if(worldBossChanges.Count==0)title.Text=Loc.L("WORLD BOSS À JOUR\nAucune meilleure attribution détectée","WORLD BOSS UP TO DATE\nNo better assignment found");f.Controls.Add(g);f.Controls.Add(title);f.FormClosed+=(s,e)=>{worldBossSeen=worldBossLatest??result;worldBossChanges.Clear();RefreshWorldBossUpdateBadge();};f.ShowDialog(owner);}
    void ShowWorldBoss(){
      if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){MessageBox.Show(Loc.L("Importe d'abord ton JSON Summoners War.","Import your Summoners War JSON first."),"World Boss",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");if(!File.Exists(catalog)){MessageBox.Show(Loc.L("Le catalogue des monstres est absent de l'application.","The monster catalog is missing from the app."),"World Boss",MessageBoxButtons.OK,MessageBoxIcon.Error);return;}WorldBossResult result=worldBossLatest!=null&&worldBossCalculatedFile==currentFile?worldBossLatest:null;if(result==null)try{UseWaitCursor=true;status.Text=Loc.L("Optimisation World Boss : calcul des 60 monstres, 360 runes et 120 artefacts…","World Boss optimization: computing 60 monsters, 360 runes and 120 artifacts…");Application.DoEvents();result=WorldBossOptimizer.Analyze(currentFile,catalog,liveSavedEvents.ToArray(),LoadWorldBossPlan());worldBossLatest=result;SaveWorldBossPlan(result);worldBossCalculatedFile=currentFile;if(worldBossSeen==null)worldBossSeen=result;}catch(Exception ex){MessageBox.Show(Loc.L("Optimisation impossible : ","Optimization failed: ")+ex.Message,"World Boss",MessageBoxButtons.OK,MessageBoxIcon.Error);return;}finally{UseWaitCursor=false;}
      var f=new Form{Text=Loc.L("World Boss — Maximum absolu","World Boss — Absolute maximum"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1500,850),MinimumSize=new Size(1100,650),StartPosition=FormStartPosition.CenterParent};var head=new Panel{Dock=DockStyle.Top,Height=122,BackColor=Panel,Padding=new Padding(18,12,18,10)};f.Controls.Add(head);head.Controls.Add(new Label{Text=Loc.L("WORLD BOSS  •  MAXIMUM ABSOLU","WORLD BOSS  •  ABSOLUTE MAXIMUM")+(result.UsesGameOrder?Loc.L("  •  CALIBRÉ SUR LE JEU","  •  CALIBRATED ON THE GAME"):""),ForeColor=Color.FromArgb(80,190,255),Font=new Font("Segoe UI Semibold",20),AutoSize=true,Location=new Point(18,10)});double gain=result.OptimizedTotal-result.CurrentTotal;head.Controls.Add(new Label{Text=result.TeamScores+"  •  "+result.WaterCount+Loc.L(" monstres Eau"," Water monsters"),ForeColor=Color.FromArgb(100,235,175),Font=new Font("Segoe UI Semibold",11),AutoSize=true,Location=new Point(18,48)});head.Controls.Add(new Label{Text=(result.UsesGameOrder?Loc.L("Les 60 positions du jeu étalonnent le calcul ; tous les autres monstres peuvent encore s'insérer. ","The game's 60 positions calibrate the calculation; every other monster can still get in. "):"")+Loc.L("Chaque équipement n'est attribué qu'une fois.","Each piece of gear is assigned only once."),ForeColor=Color.Silver,Font=new Font("Segoe UI",9),AutoSize=true,Location=new Point(18,76)});head.Controls.Add(new Label{Text=Loc.L("Clic droit sur un monstre : afficher ses 6 runes et ses 2 artefacts proposés.","Right-click a monster: show its 6 suggested runes and 2 artifacts."),ForeColor=Color.FromArgb(255,178,55),Font=new Font("Segoe UI Semibold",9),AutoSize=true,Location=new Point(18,96)});var sigmarus=Button("TEST SIGMARUS",595,17,165,Color.FromArgb(33,128,116));sigmarus.Anchor=AnchorStyles.Top|AnchorStyles.Right;sigmarus.Click+=(s,e)=>ShowSigmarusTest(result,f);
      // Round 7 : plus de moteur "Sigmarus" separe (pont v8 retire, meme moteur partout).
      // Ce bouton reste comme outil de verification (force equipement/ordre reels).
      sigmarus.Visible=true;
      head.Controls.Add(sigmarus);var detected=Button(Loc.L("CHANGEMENTS DÉTECTÉS  ","CHANGES DETECTED  ")+worldBossChanges.Count,775,17,260,worldBossChanges.Count>0?Color.FromArgb(190,68,58):Color.FromArgb(53,94,116));detected.Anchor=AnchorStyles.Top|AnchorStyles.Right;detected.Click+=(s,e)=>ShowWorldBossChanges(result,f);head.Controls.Add(detected);var skillAdvice=Button(Loc.L("MONTER 40 + SKILL-UP  ","LEVEL 40 + SKILL-UP  ")+result.SkillRecommendations.Count,1050,17,260,Color.FromArgb(183,71,145));skillAdvice.Anchor=AnchorStyles.Top|AnchorStyles.Right;skillAdvice.Click+=(s,e)=>ShowWorldBossSkillRecommendations(result,f);head.Controls.Add(skillAdvice);var optimizedToggle=Button(Loc.L("AFFICHER LES DÉJÀ OPTI","SHOW ALREADY OPTIMIZED"),1318,17,155,Color.FromArgb(65,84,105));optimizedToggle.Name="OptimizedToggle";optimizedToggle.Tag=false;optimizedToggle.Anchor=AnchorStyles.Top|AnchorStyles.Right;head.Controls.Add(optimizedToggle);
#if !WORLD_BOSS_STABLE
      // Mode verification (appli test Sigmarus uniquement) : force l'equipement REELLEMENT
      // porte en jeu (6 runes + 2 artefacts) sur les 60 monstres des 3 listes, relics inclus
      // dans le score, et trie par score actuel reel — pour comparer sans decalage avec le jeu.
      var forceCurrentToggle=Button(WorldBossOptimizer.ForceCurrentEquipment?Loc.L("MODE VÉRIF ACTIF (ÉQUIP. RÉEL)","CHECK MODE ON (REAL GEAR)"):Loc.L("MODE VÉRIF • ÉQUIP. RÉEL","CHECK MODE • REAL GEAR"),1108,54,265,WorldBossOptimizer.ForceCurrentEquipment?Color.FromArgb(190,68,58):Color.FromArgb(90,90,90));
      forceCurrentToggle.Name="ForceCurrentToggle";forceCurrentToggle.Anchor=AnchorStyles.Top|AnchorStyles.Right;
      head.Controls.Add(forceCurrentToggle);
      // Ordre EXACT du jeu colle manuellement : prime sur le tri par score en mode
      // verification (voir WorldBossOptimizer.RealOrderNames). Le score affiche reste
      // celui de l'appli, pour comparer avec le classement reel colle ici.
      var importOrderButton=Button(result.RealOrderApplied?Loc.L("ORDRE RÉEL ACTIF","REAL ORDER ON"):Loc.L("IMPORTER ORDRE RÉEL","IMPORT REAL ORDER"),828,54,270,result.RealOrderApplied?Color.FromArgb(58,140,90):Color.FromArgb(65,84,105));
      importOrderButton.Name="ImportRealOrderButton";importOrderButton.Anchor=AnchorStyles.Top|AnchorStyles.Right;
      head.Controls.Add(importOrderButton);
#endif
      var g=new BufferedGrid{Dock=DockStyle.Fill,BackgroundColor=Bg,BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,RowTemplate={Height=54},GridColor=Color.FromArgb(35,55,72)};
g.EnableHeadersVisualStyles=false;
g.ColumnHeadersHeight=44;
g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(23,118,155),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),SelectionBackColor=Color.FromArgb(23,118,155)};
g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,Font=new Font("Segoe UI",9),SelectionBackColor=Color.FromArgb(30,67,88),SelectionForeColor=Color.White,Padding=new Padding(3)};
Action<string,string,int> col=(p,h,w)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=p,HeaderText=h,Width=w,AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,SortMode=DataGridViewColumnSortMode.Automatic});
col("Team",Loc.L("Équipe","Team"),58);
col("Position","#",42);
g.Columns.Add(new DataGridViewImageColumn{Name="MonsterIcon",HeaderText=Loc.L("Monstre","Monster"),Width=68,MinimumWidth=64,AutoSizeMode=DataGridViewAutoSizeColumnMode.None,ImageLayout=DataGridViewImageCellLayout.Zoom,DefaultCellStyle=new DataGridViewCellStyle{NullValue=null,Padding=new Padding(5)}});
col("Element",Loc.L("Élément","Element"),75);
col("SkillUps","Skill-ups",72);
col("CurrentScore",Loc.L("Indice actuel","Current index"),90);
col("OptimizedScore",Loc.L("Valeur max totale","Total max value"),125);
col("Gain",Loc.L("Amélioration","Upgrade"),170);
col("SkillUpAdvice",Loc.L("Conseil skill-up 5★","5★ skill-up advice"),150);
col("RuneSets",Loc.L("Sets proposés","Suggested sets"),220);
col("Changes",Loc.L("Changements","Changes"),90);
g.Columns[0].FillWeight=55;
g.Columns[1].FillWeight=40;
g.Columns[3].FillWeight=70;
g.Columns[4].FillWeight=65;
g.Columns[5].FillWeight=85;
g.Columns[6].FillWeight=115;
g.Columns[7].FillWeight=80;
g.Columns[8].FillWeight=145;
g.Columns[9].FillWeight=220;
g.Columns[10].FillWeight=85;
g.Columns[5].DefaultCellStyle.Format="0";
g.Columns[6].DefaultCellStyle.Format="0";
g.Columns[7].DefaultCellStyle.Format="+0;-0;+0";
Action bindRows=()=>{bool showAll=Convert.ToBoolean(optimizedToggle.Tag);
g.DataSource=null;
g.DataSource=result.Rows.Where(x=>showAll||!string.Equals(x.RuneSets,Loc.L("Équipement actuel conservé","Current gear kept"),StringComparison.OrdinalIgnoreCase)).ToList();
optimizedToggle.Text=showAll?Loc.L("CACHER LES DÉJÀ OPTI","HIDE ALREADY OPTIMIZED"):Loc.L("AFFICHER LES DÉJÀ OPTI","SHOW ALREADY OPTIMIZED");
};
optimizedToggle.Click+=(s,e)=>{optimizedToggle.Tag=!Convert.ToBoolean(optimizedToggle.Tag);
bindRows();
};
#if !WORLD_BOSS_STABLE
forceCurrentToggle.Click+=(s,e)=>{
  WorldBossOptimizer.ForceCurrentEquipment=!WorldBossOptimizer.ForceCurrentEquipment;
  try{
    UseWaitCursor=true;string catalog2=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");
    result=WorldBossOptimizer.Analyze(currentFile,catalog2,liveSavedEvents.ToArray(),worldBossLatest);
    worldBossLatest=result;worldBossCalculatedFile=currentFile;
  }catch(Exception ex){
    WorldBossOptimizer.ForceCurrentEquipment=!WorldBossOptimizer.ForceCurrentEquipment;
    MessageBox.Show(Loc.L("Recalcul impossible : ","Recalculation failed: ")+ex.Message,"World Boss",MessageBoxButtons.OK,MessageBoxIcon.Error);
    return;
  }finally{UseWaitCursor=false;}
  forceCurrentToggle.Text=WorldBossOptimizer.ForceCurrentEquipment?Loc.L("MODE VÉRIF ACTIF (ÉQUIP. RÉEL)","CHECK MODE ON (REAL GEAR)"):Loc.L("MODE VÉRIF • ÉQUIP. RÉEL","CHECK MODE • REAL GEAR");
  forceCurrentToggle.BackColor=WorldBossOptimizer.ForceCurrentEquipment?Color.FromArgb(190,68,58):Color.FromArgb(90,90,90);
  bindRows();
  var summary2=head.Controls.OfType<Label>().FirstOrDefault(x=>x.Location.Y==48);if(summary2!=null)summary2.Text=result.TeamScores+"  •  "+result.WaterCount+Loc.L(" monstres Eau"," Water monsters");
  status.Text=WorldBossOptimizer.ForceCurrentEquipment?Loc.L("Mode vérification activé : équipement réel forcé sur les 60 monstres, trié par score actuel.","Check mode on: real gear forced on the 60 monsters, sorted by current score."):Loc.L("Mode vérification désactivé : retour aux builds optimisés proposés.","Check mode off: back to the suggested optimized builds.");
  RefreshWorldBossUpdateBadge();
};
importOrderButton.Click+=(s,e)=>{
  string initial=WorldBossOptimizer.RealOrderNames!=null?string.Join(Environment.NewLine,WorldBossOptimizer.RealOrderNames):"";
  string pasted=PromptMultilineText(Loc.L("Colle les 60 noms dans l'ordre EXACT du jeu (un par ligne ou séparés par virgule).\nÉquipe 1 = lignes 1-20, Équipe 2 = 21-40, Équipe 3 = 41-60.\nPour une variante élémentaire ajoute l'élément (\"eau\"/\"feu\"/\"vent\"/\"lumière\"/\"ténèbres\"), pour un doublon ajoute son numéro (\"Bastet 2\").","Paste the 60 names in the EXACT in-game order (one per line or comma-separated).\nTeam 1 = lines 1-20, Team 2 = 21-40, Team 3 = 41-60.\nFor an elemental variant add the element (\"water\"/\"fire\"/\"wind\"/\"light\"/\"dark\"), for a duplicate add its number (\"Bastet 2\")."),initial,f);
  if(pasted==null)return;
  var list=pasted.Split(new[]{',','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).ToList();
  if(list.Count!=60){MessageBox.Show(Loc.L("Il faut exactement 60 noms (trouvé : ","Exactly 60 names are needed (found: ")+list.Count+").",Loc.L("Ordre réel","Real order"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
  WorldBossOptimizer.RealOrderNames=list;SaveWorldBossRealOrder(list);
  try{
    UseWaitCursor=true;string catalog3=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");
    result=WorldBossOptimizer.Analyze(currentFile,catalog3,liveSavedEvents.ToArray(),worldBossLatest);
    worldBossLatest=result;worldBossCalculatedFile=currentFile;
  }catch(Exception ex){MessageBox.Show(Loc.L("Recalcul impossible : ","Recalculation failed: ")+ex.Message,"World Boss",MessageBoxButtons.OK,MessageBoxIcon.Error);return;}finally{UseWaitCursor=false;}
  bindRows();
  importOrderButton.Text=result.RealOrderApplied?Loc.L("ORDRE RÉEL ACTIF","REAL ORDER ON"):Loc.L("IMPORTER ORDRE RÉEL","IMPORT REAL ORDER");
  importOrderButton.BackColor=result.RealOrderApplied?Color.FromArgb(58,140,90):Color.FromArgb(65,84,105);
  if(!result.RealOrderApplied)MessageBox.Show(Loc.L("Ordre réel PAS appliqué (retour au tri par score). Noms non reconnus :\n","Real order NOT applied (back to score sort). Names not recognized:\n")+string.Join("\n",result.RealOrderUnresolved),Loc.L("Ordre réel","Real order"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
  else MessageBox.Show(Loc.L("Ordre réel appliqué : les 60 monstres suivent maintenant exactement l'ordre collé.","Real order applied: the 60 monsters now follow the pasted order exactly."),Loc.L("Ordre réel","Real order"),MessageBoxButtons.OK,MessageBoxIcon.Information);
  var summary3=head.Controls.OfType<Label>().FirstOrDefault(x=>x.Location.Y==48);if(summary3!=null)summary3.Text=result.TeamScores+"  •  "+result.WaterCount+Loc.L(" monstres Eau"," Water monsters");
  RefreshWorldBossUpdateBadge();
};
#endif
bindRows();
g.CellFormatting+=(s,e)=>{if(e.RowIndex<0)return;
var row=g.Rows[e.RowIndex].DataBoundItem as WorldBossRow;
if(row==null)return;
if(row.Team==1)e.CellStyle.BackColor=Color.FromArgb(11,31,48);
else if(row.Team==2)e.CellStyle.BackColor=Color.FromArgb(18,28,43);
else e.CellStyle.BackColor=Color.FromArgb(24,25,39);
if(e.ColumnIndex==3&&Loc.En){e.Value=Loc.FrElement(row.Element);e.FormattingApplied=true;}if(e.ColumnIndex==2){e.Value=WorldBossMonsterIcon(row.MasterId,row.Monster,row.Element);
e.FormattingApplied=true;
g.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText=row.Monster;
}if(e.ColumnIndex==6)e.CellStyle.ForeColor=Color.FromArgb(65,235,165);
if(e.ColumnIndex==7){e.CellStyle.ForeColor=row.Gain>0?Color.FromArgb(65,235,165):Color.Silver;if(row.Gain<=0){e.Value=Loc.L("Équipement actuel conservé","Current gear kept");e.FormattingApplied=true;}}
if(e.ColumnIndex==8&&row.SkillUpGain>0){e.CellStyle.ForeColor=Color.FromArgb(255,116,205);
e.CellStyle.Font=new Font("Segoe UI Semibold",9);
}};
g.CellMouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Right||e.RowIndex<0)return;
g.ClearSelection();
g.Rows[e.RowIndex].Selected=true;
var row=g.Rows[e.RowIndex].DataBoundItem as WorldBossRow;
if(row!=null)ShowWorldBossEquipment(row,f);
};
f.Controls.Add(g);
g.BringToFront();
status.Text=Loc.L("Optimisation World Boss terminée : gain d'indice estimé +","World Boss optimization done: estimated index gain +")+gain.ToString("N0");
f.ShowDialog(this);

    }
    void ShowSigmarusTest(WorldBossResult result,Form owner){var existing=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Name=="SigmarusWorldBossTest");if(existing!=null&&!existing.IsDisposed){existing.Activate();RefreshSigmarusTest(existing,result);return;}var f=new Form{Name="SigmarusWorldBossTest",Text=Loc.L("Test World Boss — Sigmarus","World Boss test — Sigmarus"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,ClientSize=new Size(720,430),MinimumSize=new Size(650,390),StartPosition=FormStartPosition.CenterParent};var title=new Label{Name="Title",Text=Loc.L("SIGMARUS  •  TEST DE CALIBRATION","SIGMARUS  •  CALIBRATION TEST"),Dock=DockStyle.Top,Height=72,BackColor=Panel,ForeColor=Color.FromArgb(80,190,255),Font=new Font("Segoe UI Semibold",20),Padding=new Padding(112,16,8,8)};var portrait=new PictureBox{Name="Portrait",Image=new Bitmap(WorldBossMonsterIcon(14511,"Sigmarus","Eau")),Location=new Point(24,12),Size=new Size(76,76),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(8,12,15),BorderStyle=BorderStyle.FixedSingle};var info=new Label{Name="Info",Location=new Point(28,102),Size=new Size(660,218),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",14),BackColor=Bg};var help=new Label{Name="Help",Text=Loc.L("Après avoir retiré une rune : exporte/importe le nouveau JSON, puis clique sur ACTUALISER. Compare la position ÉQUIPEMENT RÉEL avec celle du jeu.","After removing a rune: export/import the new JSON, then click REFRESH. Compare the REAL GEAR position with the game's."),Location=new Point(28,318),Size=new Size(445,78),ForeColor=Color.Silver,Font=new Font("Segoe UI",10)};var refresh=Button(Loc.L("ACTUALISER LE JSON","REFRESH THE JSON"),490,330,198,Color.FromArgb(34,133,164));refresh.Height=48;refresh.Click+=(s,e)=>{try{UseWaitCursor=true;string catalog=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters","catalog.json");var updated=WorldBossOptimizer.Analyze(currentFile,catalog,liveSavedEvents.ToArray(),LoadWorldBossPlan());worldBossLatest=updated;worldBossCalculatedFile=currentFile;RefreshSigmarusTest(f,updated);}catch(Exception ex){MessageBox.Show(Loc.L("Actualisation impossible : ","Refresh failed: ")+ex.Message,"Test Sigmarus",MessageBoxButtons.OK,MessageBoxIcon.Error);}finally{UseWaitCursor=false;}};f.Controls.Add(info);f.Controls.Add(help);f.Controls.Add(refresh);f.Controls.Add(portrait);f.Controls.Add(title);portrait.BringToFront();f.FormClosed+=(s,e)=>{if(portrait.Image!=null){portrait.Image.Dispose();portrait.Image=null;}};RefreshSigmarusTest(f,result);f.Show(owner);}
    void RefreshSigmarusTest(Form form,WorldBossResult result){if(form==null||form.IsDisposed||result==null)return;var info=form.Controls.Find("Info",true).FirstOrDefault() as Label;var row=result.Rows.FirstOrDefault(x=>x.MasterId==14511||x.Monster.StartsWith("Sigmarus",StringComparison.OrdinalIgnoreCase));if(info==null)return;if(row==null){info.Text=Loc.L("Sigmarus n'est pas présent dans les 60 monstres suivis.","Sigmarus is not among the 60 tracked monsters.");return;}int proposed=(row.Team-1)*20+row.Position,currentRank=result.CurrentEquipmentRanks.ContainsKey(row.UnitId)?result.CurrentEquipmentRanks[row.UnitId]:0,total=Math.Max(60,result.CurrentEquipmentCount);double currentScore=result.CurrentEquipmentScores.ContainsKey(row.UnitId)?result.CurrentEquipmentScores[row.UnitId]:row.CurrentScore;var previous=form.Tag as Tuple<int,double,int>;string variation=previous==null?Loc.L("MESURE DE RÉFÉRENCE ENREGISTRÉE","REFERENCE MEASURE SAVED"):Loc.L("DEPUIS LA MESURE PRÉCÉDENTE     rang ","SINCE THE PREVIOUS MEASURE     rank ")+(currentRank-previous.Item1).ToString("+0;-0;0")+"  •  score "+(currentScore-previous.Item2).ToString("+N0;-N0;0")+"  •  runes "+(row.CurrentRuneIds.Count-previous.Item3).ToString("+0;-0;0");info.Text=Loc.L("POSITION AVEC ÉQUIPEMENT RÉEL     ","POSITION WITH REAL GEAR     ")+(currentRank>0?currentRank.ToString()+" / "+total:"—")+Environment.NewLine+Loc.L("POSITION PROPOSÉE PAR L'OPTIMISEUR     ","POSITION SUGGESTED BY THE OPTIMIZER     ")+proposed+" / 60"+Environment.NewLine+Loc.L("ÉQUIPE / POSITION PROPOSÉE     ","SUGGESTED TEAM / POSITION     ")+row.Team+" / "+row.Position+Environment.NewLine+Loc.L("SCORE ACTUEL CALCULÉ     ","CURRENT COMPUTED SCORE     ")+currentScore.ToString("N0")+Environment.NewLine+Loc.L("ÉQUIPEMENT DÉTECTÉ     ","GEAR DETECTED     ")+row.CurrentRuneIds.Count+" rune(s)  •  "+row.CurrentArtifactIds.Count+Loc.L(" artefact(s)"," artifact(s)")+Environment.NewLine+variation+Environment.NewLine+Loc.L("IDENTIFIANT     #","ID     #")+(row.UnitId%1000000).ToString("000000");form.Tag=Tuple.Create(currentRank,currentScore,row.CurrentRuneIds.Count);}
    void ShowWorldBossSkillRecommendations(WorldBossResult result,Form owner){var f=new Form{Text=Loc.L("Monter niveau 40 + Skill-up — World Boss","Level 40 + Skill-up — World Boss"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1120,650),MinimumSize=new Size(850,450),StartPosition=FormStartPosition.CenterParent};
var title=new Label{Dock=DockStyle.Top,Height=112,BackColor=Panel,ForeColor=Color.FromArgb(255,102,195),Font=new Font("Segoe UI Semibold",18),Padding=new Padding(18,12,4,4),Text=Loc.L("MONTER 40 + SKILL-UP\nDans les 60 ou capables d'y entrer après amélioration","LEVEL 40 + SKILL-UP\nIn the top 60 or able to enter it after upgrades")};
f.Controls.Add(title);
var hideFinished=Button(Loc.L("CACHER LES TERMINÉS","HIDE FINISHED"),850,18,235,Color.FromArgb(105,70,135));
hideFinished.Name="HideFinishedToggle";
hideFinished.Anchor=AnchorStyles.Top|AnchorStyles.Right;
hideFinished.Tag=false;
f.Controls.Add(hideFinished);
var nativeFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(20,76),Size=new Size(150,28)};
nativeFilter.Items.AddRange(new object[]{Loc.L("Tous les natifs","All natural grades"),Loc.L("3★ nat seulement","3★ nat only"),Loc.L("4★ nat seulement","4★ nat only"),Loc.L("5★ nat seulement","5★ nat only")});
nativeFilter.SelectedIndex=0;
var reasonFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(185,76),Size=new Size(270,28)};
reasonFilter.Items.AddRange(new object[]{Loc.L("Tous les potentiels","All potentials"),Loc.L("Dans les 60 actuellement","In the top 60 now"),Loc.L("Peut entrer après amélioration","Can enter after upgrades"),Loc.L("Dans les 60 ou peut entrer","In the top 60 or can enter"),Loc.L("Maximum insuffisant","Max too low"),Loc.L("Terminés seulement","Finished only")});
reasonFilter.SelectedIndex=0;
f.Controls.Add(nativeFilter);
f.Controls.Add(reasonFilter);
var g=new BufferedGrid{Dock=DockStyle.Fill,BackgroundColor=Bg,BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,RowTemplate={Height=54},GridColor=Color.FromArgb(35,55,72)};
g.EnableHeadersVisualStyles=false;
g.ColumnHeadersHeight=42;
g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(140,48,112),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),SelectionBackColor=Color.FromArgb(140,48,112)};
g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,Font=new Font("Segoe UI",10),SelectionBackColor=Color.FromArgb(55,36,67),SelectionForeColor=Color.White};
Action<string,string,int> col=(p,h,w)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=p,HeaderText=h,Width=w,AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
g.Columns.Add(new DataGridViewImageColumn{Name="MonsterIcon",HeaderText=Loc.L("Monstre","Monster"),Width=68,MinimumWidth=64,AutoSizeMode=DataGridViewAutoSizeColumnMode.None,ImageLayout=DataGridViewImageCellLayout.Zoom,DefaultCellStyle=new DataGridViewCellStyle{NullValue=null,Padding=new Padding(5)}});
col("Copy",Loc.L("Exemplaire","Copy"),75);
col("Element",Loc.L("Élément","Element"),65);
col("NaturalGrade",Loc.L("Natif","Natural"),65);
col("LevelAdvice",Loc.L("Niveau","Level"),80);
col("Current",Loc.L("Skills actuels","Current skills"),70);
col("Maximum",Loc.L("Skills max","Max skills"),70);
col("Missing",Loc.L("Skill-ups à ajouter","Skill-ups to add"),80);
col("MaximumScore",Loc.L("Score pur max","Max pure score"),105);
col("Reason",Loc.L("Pourquoi","Why"),260);
g.Columns[8].DefaultCellStyle.Format="0";
g.Columns[8].DefaultCellStyle.ForeColor=Color.FromArgb(95,235,165);
Action bindAdvice=()=>{bool hide=Convert.ToBoolean(hideFinished.Tag);
IEnumerable<WorldBossSkillRecommendation> filtered=result.SkillRecommendations;
if(nativeFilter.SelectedIndex>0)filtered=filtered.Where(x=>x.NaturalStars==nativeFilter.SelectedIndex+2);
if(reasonFilter.SelectedIndex==1)filtered=filtered.Where(x=>x.InCurrentTeam);
else if(reasonFilter.SelectedIndex==2)filtered=filtered.Where(x=>!x.InCurrentTeam&&x.Reason.StartsWith(Loc.L("Entre dans les 60","Enters the top 60"),StringComparison.OrdinalIgnoreCase));
else if(reasonFilter.SelectedIndex==3)filtered=filtered.Where(x=>x.InCurrentTeam||x.Reason.StartsWith(Loc.L("Entre dans les 60","Enters the top 60"),StringComparison.OrdinalIgnoreCase));
else if(reasonFilter.SelectedIndex==4)filtered=filtered.Where(x=>x.Reason.IndexOf("insuffisant",StringComparison.OrdinalIgnoreCase)>=0);
else if(reasonFilter.SelectedIndex==5)filtered=filtered.Where(x=>x.Missing<=0&&!x.NeedsLevel40);
g.DataSource=null;
g.DataSource=filtered.Where(x=>!hide||x.Missing>0||x.NeedsLevel40).ToList();
hideFinished.Text=hide?Loc.L("AFFICHER LES TERMINÉS","SHOW FINISHED"):Loc.L("CACHER LES TERMINÉS","HIDE FINISHED");
};
hideFinished.Click+=(s,e)=>{hideFinished.Tag=!Convert.ToBoolean(hideFinished.Tag);
bindAdvice();
};
nativeFilter.SelectedIndexChanged+=(s,e)=>bindAdvice();
reasonFilter.SelectedIndexChanged+=(s,e)=>bindAdvice();
bindAdvice();
g.CellFormatting+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex!=0)return;
var recommendation=g.Rows[e.RowIndex].DataBoundItem as WorldBossSkillRecommendation;
if(recommendation==null)return;
e.Value=WorldBossMonsterIcon(recommendation.MasterId,recommendation.Monster,recommendation.Element);
e.FormattingApplied=true;
g.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText=recommendation.Monster+"  "+recommendation.Copy+"  •  "+recommendation.NaturalGrade;
};
if(result.SkillRecommendations.Count==0)title.Text=Loc.L("MONTER 40 + SKILL-UP\nClassement pur hors équipements","LEVEL 40 + SKILL-UP\nPure ranking without gear");
f.Controls.Add(g);
g.BringToFront();
hideFinished.BringToFront();
nativeFilter.BringToFront();
reasonFilter.BringToFront();
f.ShowDialog(owner);
}
    internal void ShowWorldBossEquipment(WorldBossRow row,Form owner){
      var f=new Form{Name="WorldBossEquipment",Tag=row.UnitId,Text=(row.Team>0?Loc.L("Équipement World Boss — ","World Boss gear — "):Loc.L("Équipement RTA — ","RTA gear — "))+row.Monster,Icon=Icon,BackColor=Color.FromArgb(14,18,22),ForeColor=Color.White,Size=new Size(1280,850),MinimumSize=new Size(980,700),StartPosition=FormStartPosition.Manual,AutoScroll=true};f.Location=new Point(owner.Left,owner.Top);PopulateWorldBossEquipment(f,row);f.ShowDialog(owner);
    }
    void PopulateWorldBossEquipment(Form f,WorldBossRow row){
      if(f==null||f.IsDisposed||row==null)return;f.SuspendLayout();foreach(Control old in f.Controls.Cast<Control>().ToArray())old.Dispose();f.Tag=row.UnitId;f.Text=(row.Team>0?Loc.L("Équipement World Boss — ","World Boss gear — "):Loc.L("Équipement RTA — ","RTA gear — "))+row.Monster;var runes=row.RuneDetails.OrderBy(r=>r.Slot==6?0:r.Slot==1?1:r.Slot==2?2:r.Slot==5?3:r.Slot==4?4:5).ToList();var root=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12),BackColor=Color.FromArgb(14,18,22)};f.Controls.Add(root);string equipmentContext=row.Team>0?Loc.L("Équipe ","Team ")+row.Team+Loc.L(" / position "," / position ")+row.Position+Loc.L("  •  valeur max totale ","  •  total max value ")+row.OptimizedScore.ToString("N0")+Loc.L("  •  amélioration ","  •  upgrade ")+row.Gain.ToString("+0;-0;+0"):Loc.L("Pool RTA • priorité ","RTA pool • priority ")+row.Position+" • "+row.RuneSets;var title=new Label{Text=row.Monster+"  •  "+equipmentContext,ForeColor=Color.FromArgb(255,174,38),Font=new Font("Segoe UI Semibold",18),Height=48,Width=1215,TextAlign=ContentAlignment.MiddleLeft};root.Controls.Add(title);root.Controls.Add(new Label{Text=Loc.L("RUNES PROPOSÉES","SUGGESTED RUNES"),ForeColor=Color.FromArgb(255,174,38),Font=new Font("Segoe UI Light",16),Height=42,Width=1215,TextAlign=ContentAlignment.MiddleLeft});var runeGrid=new TableLayoutPanel{Width=1215,Height=500,ColumnCount=3,RowCount=2,BackColor=Color.FromArgb(14,18,22),Margin=new Padding(0)};for(int i=0;i<3;i++)runeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333f));for(int i=0;i<2;i++)runeGrid.RowStyles.Add(new RowStyle(SizeType.Percent,50));for(int i=0;i<6;i++){Control c=i<runes.Count?WorldBossRuneCard(runes[i],!row.CurrentRuneIds.Contains(runes[i].Id)):WorldBossEmptyCard(Loc.L("Emplacement de rune vide","Empty rune slot"));runeGrid.Controls.Add(c,i%3,i/3);}root.Controls.Add(runeGrid);root.Controls.Add(new Label{Text=Loc.L("ARTEFACTS PROPOSÉS","SUGGESTED ARTIFACTS"),ForeColor=Color.FromArgb(255,174,38),Font=new Font("Segoe UI Light",16),Height=46,Width=1215,TextAlign=ContentAlignment.BottomLeft});var artifactGrid=new TableLayoutPanel{Width=1215,Height=215,ColumnCount=2,RowCount=1,BackColor=Color.FromArgb(14,18,22),Margin=new Padding(0)};artifactGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));artifactGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));for(int i=0;i<2;i++)artifactGrid.Controls.Add(i<row.ArtifactDetails.Count?WorldBossArtifactCard(row.ArtifactDetails[i],!row.CurrentArtifactIds.Contains(row.ArtifactDetails[i].Id)):WorldBossEmptyCard(Loc.L("Emplacement d'artefact vide","Empty artifact slot")),i,0);root.Controls.Add(artifactGrid);f.ResumeLayout(true);
    }
    Control WorldBossRuneCard(WorldBossRuneView rune,bool changed){int displayLevel=Math.Max(0,rune.CurrentLevel);string levelTitle=displayLevel<15?"+"+displayLevel+Loc.L(" → +15 simulé"," → +15 simulated"):"+15";string stars=new string('★',Math.Max(1,Math.Min(6,rune.Grade)));string body=Environment.NewLine+Environment.NewLine+Loc.L("PRINCIPALE  •  ","MAIN  •  ")+rune.Main+Environment.NewLine+Loc.L("INNÉE  •  ","INNATE  •  ")+rune.Innate+Environment.NewLine+Environment.NewLine+"SOUS-STATS"+Environment.NewLine+string.Join(Environment.NewLine,rune.Stats);string icon="rune|"+rune.Set+"|"+rune.Grade+"|"+displayLevel+"|"+rune.Slot+"|"+(rune.Ancient?"1":"0");var card=WorldBossEquipmentCard(stars+"     "+levelTitle+" "+rune.Set+"  (slot "+rune.Slot+")",body,"ID : "+rune.Id,Color.FromArgb(255,166,20),icon,rune.Slot.ToString(),changed);if(rune.EquippedMasterId>0){var ownerImage=new Bitmap(WorldBossMonsterIcon(rune.EquippedMasterId,"",""));var owner=new PictureBox{Image=ownerImage,Location=new Point(8,40),Size=new Size(34,34),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(8,12,15),BorderStyle=BorderStyle.FixedSingle};card.Controls.Add(owner);owner.BringToFront();new ToolTip().SetToolTip(owner,Loc.L("Monstre qui équipe actuellement cette rune","Monster currently wearing this rune"));card.Disposed+=(s,e)=>{if(owner.Image!=null){owner.Image.Dispose();owner.Image=null;}};}return card;}
    Control WorldBossArtifactCard(WorldBossArtifactView artifact,bool changed){string body=Environment.NewLine+Environment.NewLine+Loc.L("PRINCIPALE  •  ","MAIN  •  ")+artifact.Main+Environment.NewLine+string.Join(Environment.NewLine,artifact.Effects);string icon="artifact|"+artifact.IconKey+"|"+artifact.Rank+"|"+artifact.Level;var card=WorldBossEquipmentCard("+"+artifact.Level+Loc.L(" Artefact "," Artifact ")+artifact.Kind+" • "+artifact.Restriction,body,"ID : "+artifact.Id,Color.FromArgb(255,166,20),icon,artifact.Kind=="Élément"?"E":"T",changed);if(artifact.EquippedMasterId>0){var ownerImage=new Bitmap(WorldBossMonsterIcon(artifact.EquippedMasterId,"",""));var owner=new PictureBox{Image=ownerImage,Location=new Point(8,40),Size=new Size(34,34),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(8,12,15),BorderStyle=BorderStyle.FixedSingle};card.Controls.Add(owner);owner.BringToFront();new ToolTip().SetToolTip(owner,Loc.L("Monstre qui équipe actuellement cet artefact","Monster currently wearing this artifact"));card.Disposed+=(s,e)=>{if(owner.Image!=null){owner.Image.Dispose();owner.Image=null;}};}return card;}
    Control WorldBossEmptyCard(string text){return WorldBossEquipmentCard(text,Loc.L("Aucun équipement proposé","No gear suggested"),"",Color.FromArgb(95,105,112),"","",false);}
    Control WorldBossEquipmentCard(string header,string body,string footer,Color accent,string iconRelative,string badge,bool changed){Color card=changed?Color.FromArgb(82,20,22):Color.FromArgb(16,21,26),edge=changed?Color.FromArgb(62,13,16):Color.FromArgb(8,12,15);var p=new Panel{Dock=DockStyle.Fill,Margin=new Padding(7),BackColor=card,BorderStyle=BorderStyle.FixedSingle};var h=new Label{Text=header,Dock=DockStyle.Top,Height=36,BackColor=edge,ForeColor=accent,Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleCenter};var foot=new Label{Text=footer,Dock=DockStyle.Bottom,Height=35,BackColor=edge,ForeColor=Color.FromArgb(185,220,218),Font=new Font("Segoe UI",8),Padding=new Padding(14,5,4,2)};var b=new Label{Text=body,Dock=DockStyle.Fill,BackColor=card,ForeColor=Color.FromArgb(225,224,214),Font=new Font("Segoe UI",10),Padding=new Padding(84,12,12,8),AutoEllipsis=true};p.Controls.Add(b);PictureBox pic=null;Label mark=null;Image image=LoadWorldBossEquipmentIcon(iconRelative);if(image!=null){pic=new PictureBox{Image=image,Location=new Point(14,54),Size=new Size(56,56),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};p.Controls.Add(pic);p.Disposed+=(s,e)=>{if(pic.Image!=null){pic.Image.Dispose();pic.Image=null;}};if(badge.Length>0){mark=new Label{Text=badge,Location=new Point(50,91),Size=new Size(22,19),BackColor=Color.FromArgb(235,4,11,18),ForeColor=Color.White,Font=new Font("Segoe UI Semibold",8),TextAlign=ContentAlignment.MiddleCenter,BorderStyle=BorderStyle.FixedSingle};p.Controls.Add(mark);}}p.Controls.Add(foot);p.Controls.Add(h);if(pic!=null)pic.BringToFront();if(mark!=null)mark.BringToFront();h.BringToFront();foot.BringToFront();return p;}
    Image LoadWorldBossEquipmentIcon(string relative){if(string.IsNullOrWhiteSpace(relative))return null;try{var parts=relative.Split('|');if(parts.Length>=5&&parts[0]=="rune")return BuildWorldBossRuneIcon(parts[1],int.Parse(parts[2]),int.Parse(parts[3]),int.Parse(parts[4]),parts.Length>=6&&parts[5]=="1");if(parts.Length>=4&&parts[0]=="artifact")return BuildWorldBossArtifactIcon(parts[1],int.Parse(parts[2]),int.Parse(parts[3]));string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets",relative);if(File.Exists(path)){using(var source=Image.FromFile(path))return new Bitmap(source);}}catch{}return null;}
    private Image BuildWorldBossRuneIcon(string setName, int grade, int level, int slot, bool ancient)
		{
			Bitmap bitmap = new Bitmap(64, 64);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				slot = Math.Max(1, Math.Min(6, slot));
				double[] array = new double[7] { 0.0, -90.0, -30.0, 30.0, 90.0, 150.0, -150.0 };
				double num = array[slot] * Math.PI / 180.0;
				double num2 = 16.0 - 8.0 * Math.Cos(num);
				double num3 = 16.0 - 8.0 * Math.Sin(num);
				PointF[] array2 = new PointF[5];
				for (int i = 0; i < 5; i++)
				{
					double num4 = num + (double)(2 * i) * Math.PI / 5.0;
					double num5;
					switch (i)
					{
					default:
						num5 = 16.0;
						break;
					case 2:
					case 3:
						num5 = 9.92;
						break;
					case 0:
						num5 = 30.4;
						break;
					}
					double num6 = num5;
					array2[i] = new PointF((float)(16.0 + num2 + num6 * Math.Cos(num4)), (float)(16.0 + num3 + num6 * Math.Sin(num4)));
				}
				Color color = ((grade >= 5 || level >= 12) ? Color.FromArgb(255, 126, 20) : ((grade == 4) ? Color.FromArgb(178, 62, 255) : Color.FromArgb(52, 160, 255)));
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddPolygon(array2);
					if (ancient)
					{
						using (Pen pen = new Pen(Color.FromArgb(80, color), 7f))
						{
							graphics.DrawPath(pen, graphicsPath);
						}
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(185, color)))
						{
							graphics.FillPath(brush, graphicsPath);
						}
					}
					else
					{
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(20, 24, 29)))
						{
							graphics.FillPath(brush, graphicsPath);
						}
					}
					using (Region clip = graphics.Clip)
					{
						graphics.SetClip(graphicsPath, CombineMode.Intersect);
						Image setIcon = GetSetIcon(setName);
						if (setIcon != null)
						{
							graphics.DrawImage(setIcon, new RectangleF(16f, 16f, 32f, 32f));
						}
						graphics.Clip = clip;
					}
					using (Pen pen2 = new Pen(color, 2f))
					{
						graphics.DrawPath(pen2, graphicsPath);
					}
				}
				RectangleF rectangleF = new RectangleF(34f, 46f, 28f, 15f);
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, 20, 24, 30)))
				{
					graphics.FillRectangle(brush, rectangleF);
				}
				using (Pen pen2 = new Pen(Color.FromArgb(105, 115, 125)))
				{
					graphics.DrawRectangle(pen2, rectangleF.X, rectangleF.Y, rectangleF.Width, rectangleF.Height);
				}
				using (Font font = new Font("Segoe UI Semibold", 7.5f))
				{
					using (SolidBrush brush2 = new SolidBrush(Color.White))
					{
						StringFormat stringFormat = new StringFormat();
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						StringFormat format = stringFormat;
						graphics.DrawString("+" + level, font, brush2, rectangleF, format);
					}
				}
			}
			return bitmap;
		}
    Image BuildWorldBossArtifactIcon(string key,int rank,int level){var canvas=new Bitmap(64,64);using(var g=Graphics.FromImage(canvas)){g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;Color quality=rank>=5?Color.FromArgb(255,153,0):Color.FromArgb(170,68,221);var frame=new Rectangle(5,5,50,50);using(var fill=new SolidBrush(Color.FromArgb(25,quality)))g.FillRectangle(fill,frame);using(var pen=new Pen(quality,2))g.DrawRectangle(pen,frame);string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","artifacts",key+".png");if(File.Exists(path))using(var source=Image.FromFile(path))g.DrawImage(source,new Rectangle(14,14,32,32));else if(key.Equals("intangible",StringComparison.OrdinalIgnoreCase)){var intangible=GetSetIcon("Intangible");if(intangible!=null)g.DrawImage(intangible,new Rectangle(14,14,32,32));}var badge=new Rectangle(37,47,25,14);using(var fill=new SolidBrush(Color.FromArgb(245,5,14,24)))g.FillRectangle(fill,badge);using(var pen=new Pen(Color.FromArgb(100,120,138)))g.DrawRectangle(pen,badge);using(var font=new Font("Segoe UI Semibold",7))TextRenderer.DrawText(g,"+"+level,font,badge,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);}return canvas;}
    PictureBox MonsterPicture(SkillUpMonster monster,int size){int portraitId=monster.CatalogId>0?monster.CatalogId:monster.MasterId;Image cached;if(!monsterPortraits.TryGetValue(portraitId,out cached)||cached==null){string local=ResolveMonsterPortraitFile(portraitId);if(local!=null)try{using(var fs=new FileStream(local,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var src=Image.FromStream(fs))cached=new Bitmap(src);if(cached!=null)monsterPortraits[portraitId]=cached;}catch{}}var fallback=cached??MonsterPlaceholder(monster,size);var p=new PictureBox{Size=new Size(size,size),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(8,15,24),BorderStyle=BorderStyle.FixedSingle,Image=fallback,InitialImage=fallback,ErrorImage=fallback,WaitOnLoad=false};if(cached!=null)return p;string url=(monster.Icon??"").Replace("https://do9d4mpqk497d.cloudfront.net/common/images/monsters36/","https://swarfarm.com/static/herders/images/monsters/");if(url.Length>0){p.ImageLocation=url;try{p.LoadAsync();}catch{p.Image=fallback;}}return p;}
    Image MonsterPlaceholder(SkillUpMonster monster,int size){var b=new Bitmap(size,size);using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;Color c=monster.Element=="fire"?Color.FromArgb(184,64,51):monster.Element=="water"?Color.FromArgb(45,120,185):monster.Element=="wind"?Color.FromArgb(191,157,54):monster.Element=="light"?Color.FromArgb(214,195,105):Color.FromArgb(117,72,157);using(var bg=new SolidBrush(Color.FromArgb(18,28,42)))g.FillRectangle(bg,0,0,size,size);using(var fill=new SolidBrush(c))g.FillEllipse(fill,5,5,size-10,size-10);string t=string.IsNullOrWhiteSpace(monster.Name)?"?":monster.Name.Substring(0,1).ToUpperInvariant();using(var font=new Font("Segoe UI Semibold",Math.Max(11,size*.34f)))using(var textBrush=new SolidBrush(Color.White)){var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};g.DrawString(t,font,textBrush,new RectangleF(0,0,size,size),sf);}}return b;}
    // Recherche partagée d'un portrait local : exact d'abord, sinon le fichier de la même
    // famille (préfixe id/100, ex. formes éveillées/non-éveillées) le plus proche par id.
    // Utilisée par tous les boutons à icône de monstre pour éviter les icônes manquantes
    // quand seul un id de forme différente est présent sur le disque.
    // Le dernier chiffre de l'id du jeu code l'élément (1 eau, 2 feu, 3 vent, 4 lumière,
    // 5 ténèbres) et l'avant-dernier le palier d'éveil — même famille = mêmes chiffres sauf
    // ces deux-là (ex. Nine-tailed Fox Feu = 11202, sa forme éveillée = 11212). Avant, le
    // fallback "même famille" prenait juste le fichier numériquement le plus proche, ce qui
    // pouvait tomber sur un AUTRE élément de la même famille (11211 = Eau est plus proche de
    // 11202 que 11212 = Feu) : icône fausse mais affichée avec assurance. Corrigé pour
    // n'accepter qu'un fichier du MEME élément ; sinon on renvoie null (placeholder
    // générique) plutôt qu'une icône trompeuse.
    string ResolveMonsterPortraitFile(int id){
      string cachedPath;if(portraitPathById.TryGetValue(id,out cachedPath))return string.IsNullOrEmpty(cachedPath)?null:cachedPath;
      string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","monsters"),local=Path.Combine(directory,id+".png");
      if(File.Exists(local)){portraitPathById[id]=local;return local;}
      try{
        string alt=Path.Combine(directory,(id+10)+".png");if(File.Exists(alt)){portraitPathById[id]=alt;return alt;}
        alt=Path.Combine(directory,(id-10)+".png");if(File.Exists(alt)){portraitPathById[id]=alt;return alt;}
        int element=id%10;
        if(element>=1&&element<=5){
          string prefix=(id/100).ToString();
          string[] files;if(!portraitFilesByPrefix.TryGetValue(prefix,out files)){files=Directory.Exists(directory)?Directory.GetFiles(directory,prefix+"*.png"):new string[0];portraitFilesByPrefix[prefix]=files;}
          var match=files.Where(p=>ParsePortraitId(p)%10==element).OrderBy(p=>Math.Abs(ParsePortraitId(p)-id)).FirstOrDefault();
          if(match!=null){portraitPathById[id]=match;return match;}
        }
      }catch{}
      portraitPathById[id]="";return null;
    }
    Image WorldBossMonsterIcon(int masterId,string name,string element){Image cached;if(worldBossMonsterIcons.TryGetValue(masterId,out cached))return cached;string local=ResolveMonsterPortraitFile(masterId);if(local!=null)try{using(var fs=new FileStream(local,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var source=Image.FromStream(fs))cached=new Bitmap(source);}catch{}if(cached==null){var b=new Bitmap(44,44);using(var gr=Graphics.FromImage(b)){gr.SmoothingMode=SmoothingMode.AntiAlias;Color c=element=="Feu"?Color.FromArgb(184,64,51):element=="Eau"?Color.FromArgb(45,120,185):element=="Vent"?Color.FromArgb(191,157,54):element=="Lumière"?Color.FromArgb(214,195,105):Color.FromArgb(117,72,157);using(var fill=new SolidBrush(c))gr.FillEllipse(fill,2,2,40,40);using(var font=new Font("Segoe UI Semibold",16))using(var brush=new SolidBrush(Color.White)){var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};gr.DrawString(string.IsNullOrWhiteSpace(name)?"?":name.Substring(0,1).ToUpperInvariant(),font,brush,new RectangleF(0,0,44,44),sf);}}cached=b;}worldBossMonsterIcons[masterId]=cached;return cached;}
    int ParsePortraitId(string path){int id;return int.TryParse(Path.GetFileNameWithoutExtension(path),out id)?id:int.MaxValue/2;}
    string ElementName(string e){return Loc.Element(e);}
    void ShowStock(){
      var f=new Form{Text=Loc.T("stock_title"),BackColor=Bg,ForeColor=Color.White,Size=new Size(1180,780),MinimumSize=new Size(900,600),StartPosition=FormStartPosition.CenterParent};
      var head=new Panel{Dock=DockStyle.Top,Height=104,BackColor=Panel,Padding=new Padding(18,12,18,10)};f.Controls.Add(head);var title=new Label{Text=Loc.T("stock_head"),ForeColor=Cyan,Font=new Font("Segoe UI Semibold",20),AutoSize=true,Location=new Point(18,12)};head.Controls.Add(title);var summary=new Label{ForeColor=Color.Silver,AutoSize=true,Location=new Point(390,23),Font=new Font("Segoe UI",10)};head.Controls.Add(summary);
      var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Bg,ForeColor=Color.White,Location=new Point(18,58),Size=new Size(155,30)};mode.Items.AddRange(new object[]{Loc.T("stock_all_runes"),Loc.T("stock_normal"),Loc.T("stock_ancient")});mode.SelectedIndex=0;head.Controls.Add(mode);
      var kind=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Bg,ForeColor=Color.White,Location=new Point(183,58),Size=new Size(155,30)};kind.Items.AddRange(new object[]{Loc.T("stock_both"),Loc.T("stock_gems"),Loc.T("stock_grinds")});kind.SelectedIndex=0;head.Controls.Add(kind);
      var find=new TextBox{BackColor=Bg,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Location=new Point(348,58),Size=new Size(230,30),Font=new Font("Segoe UI",11)};head.Controls.Add(find);
      var g=new BufferedGrid{Dock=DockStyle.Fill,BackgroundColor=Bg,BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,RowTemplate={Height=66},GridColor=Color.FromArgb(24,40,54)};g.EnableHeadersVisualStyles=false;g.ColumnHeadersHeight=44;g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",11),SelectionBackColor=Teal};g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,Font=new Font("Segoe UI",11),SelectionBackColor=Color.FromArgb(26,70,83),SelectionForeColor=Color.White,Padding=new Padding(4)};g.AlternatingRowsDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(10,18,29),ForeColor=Color.White,SelectionBackColor=Color.FromArgb(26,70,83)};
      g.Columns.Add(new DataGridViewImageColumn{Name="IconeSet",HeaderText="Set",DataPropertyName="IconeSet",Width=64,ImageLayout=DataGridViewImageCellLayout.Zoom});g.Columns.Add(new DataGridViewTextBoxColumn{Name="Set",HeaderText=Loc.T("stock_set"),DataPropertyName="Set",Width=210});g.Columns.Add(new DataGridViewTextBoxColumn{Name="Type",HeaderText=Loc.T("stock_type"),DataPropertyName="Type",Width=125});g.Columns.Add(new DataGridViewTextBoxColumn{Name="Stat",HeaderText=Loc.T("stock_stat"),DataPropertyName="Stat",Width=145});g.Columns.Add(new DataGridViewTextBoxColumn{Name="Qualite",HeaderText=Loc.T("stock_quality"),DataPropertyName="Qualite",Width=145});g.Columns.Add(new DataGridViewTextBoxColumn{Name="Rune",HeaderText=Loc.T("stock_rune"),DataPropertyName="Rune",Width=125});g.Columns.Add(new DataGridViewButtonColumn{Name="Vider",HeaderText=Loc.T("stock_qty"),DataPropertyName="Vider",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=150,FlatStyle=FlatStyle.Flat,DefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(138,35,44),ForeColor=Color.White,SelectionBackColor=Color.FromArgb(180,45,55),SelectionForeColor=Color.White,Font=new Font("Segoe UI Semibold",11),Alignment=DataGridViewContentAlignment.MiddleCenter}});
      g.CellFormatting+=(s,e)=>{var row=g.Rows[e.RowIndex].DataBoundItem as StockViewRow;if(row==null)return;if(e.ColumnIndex==4)e.CellStyle.ForeColor=(row.Source!=null&&row.Source.Grade>=5)?Color.FromArgb(255,126,20):Color.FromArgb(178,62,255);};
      f.Controls.Add(g);g.BringToFront();Action refresh=()=>{IEnumerable<CraftStock> q=RuneEngine.Stocks.Where(x=>x.Amount>0);if(mode.SelectedIndex==1)q=q.Where(x=>!x.Ancient);else if(mode.SelectedIndex==2)q=q.Where(x=>x.Ancient);if(kind.SelectedIndex==1)q=q.Where(x=>x.Type=="Gemme");else if(kind.SelectedIndex==2)q=q.Where(x=>x.Type=="Meule");string txt=find.Text.Trim();if(txt.Length>0)q=q.Where(x=>(x.Set+" "+x.Type+" "+x.Stat+" "+x.Quality).IndexOf(txt,StringComparison.OrdinalIgnoreCase)>=0);var rows=q.OrderBy(x=>x.Ancient).ThenBy(x=>RuneEngine.SetOrder(x.Set)).ThenBy(x=>x.Type).ThenBy(x=>x.Stat).ThenByDescending(x=>x.Grade).Select(x=>new StockViewRow{IconeSet=GetSetIcon(x.Set),Set=x.Set+(x.Ancient?" "+Loc.T("rune_ancient"):""),Type=x.Type=="Gemme"?Loc.T("type_gem"):Loc.T("type_grind"),Stat=x.Stat,Qualite=x.Quality,Rune=x.RuneType,Quantite=x.Amount,Source=x}).ToList();g.DataSource=rows;summary.Text=Loc.T("stock_summary",rows.Sum(x=>x.Quantite).ToString("N0"),rows.Count.ToString("N0"));};g.CellContentClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex!=6)return;var row=g.Rows[e.RowIndex].DataBoundItem as StockViewRow;if(row==null||row.Source==null)return;var answer=MessageBox.Show(Loc.T("stock_clear_q",row.Quantite,row.Type,row.Stat,row.Set),Loc.T("stock_clear_t"),MessageBoxButtons.YesNo,MessageBoxIcon.Question);if(answer!=DialogResult.Yes)return;row.Source.Amount=0;if(row.Source!=null&&row.Source.Type=="Gemme")RuneEngine.Calculate(all);RefreshAfterStockChange();refresh();status.Text=Loc.T("stock_cleared",row.Set,row.Type,row.Stat);};mode.SelectedIndexChanged+=(s,e)=>refresh();kind.SelectedIndexChanged+=(s,e)=>refresh();find.TextChanged+=(s,e)=>refresh();refresh();liveStockRefresh=refresh;f.FormClosed+=(s,e)=>{if(liveStockRefresh==refresh)liveStockRefresh=null;};f.ShowDialog(this);
    }
    void ShowPresetsLegacy(){
      var f=new Form{Text=Loc.L("Paramètres des presets","Preset settings"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1500,560),MinimumSize=new Size(1100,480),StartPosition=FormStartPosition.CenterParent};
      var g=new BufferedGrid{Dock=DockStyle.Fill,BackgroundColor=Bg,BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=38},GridColor=Color.FromArgb(24,40,54)};g.EnableHeadersVisualStyles=false;g.ColumnHeadersHeight=42;g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Teal,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),SelectionBackColor=Teal};g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Color.White,SelectionBackColor=Color.FromArgb(26,70,83),SelectionForeColor=Color.White,Font=new Font("Segoe UI",10)};
      string[] stats={"HP%","Atk%","Def%","Spd","Res%","Acc%","CtR%","CtD%","HP+","Atk+","Def+"};g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Preset",ReadOnly=true,Width=100});foreach(string stat in stats){var c=new DataGridViewComboBoxColumn{HeaderText=stat,Width=62,FlatStyle=FlatStyle.Flat};c.Items.AddRange("Non","P1","P2","P3");g.Columns.Add(c);}foreach(var h in new[]{Loc.L("Sets préférés","Preferred sets"),Loc.L("Sets acceptables","Accepted sets"),"Slot 2","Slot 4","Slot 6"})g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=h,Width=h.StartsWith("Sets")?260:145});
      foreach(var p in RuneEngine.Presets){int row=g.Rows.Add();g.Rows[row].Cells[0].Value=p.Name;for(int i=0;i<stats.Length;i++)g.Rows[row].Cells[i+1].Value=PriorityLabel(p.W[stats[i]]);g.Rows[row].Cells[12].Value=string.Join(",",p.Preferred);g.Rows[row].Cells[13].Value=string.Join(",",p.Accepted);g.Rows[row].Cells[14].Value=string.Join(",",p.Main[2]);g.Rows[row].Cells[15].Value=string.Join(",",p.Main[4]);g.Rows[row].Cells[16].Value=string.Join(",",p.Main[6]);}
      var save=Button("ENREGISTRER ET RECALCULER",18,9,245,Cyan);var bottom=new Panel{Dock=DockStyle.Bottom,Height=52,BackColor=Panel};bottom.Controls.Add(save);f.Controls.Add(g);f.Controls.Add(bottom);save.Click+=(s,e)=>{for(int row=0;row<RuneEngine.Presets.Count;row++){var p=RuneEngine.Presets[row];for(int i=0;i<stats.Length;i++)p.W[stats[i]]=PriorityValue(Convert.ToString(g.Rows[row].Cells[i+1].Value));ReplaceSet(p.Preferred,Convert.ToString(g.Rows[row].Cells[12].Value));ReplaceSet(p.Accepted,Convert.ToString(g.Rows[row].Cells[13].Value));ReplaceSet(p.Main[2],Convert.ToString(g.Rows[row].Cells[14].Value));ReplaceSet(p.Main[4],Convert.ToString(g.Rows[row].Cells[15].Value));ReplaceSet(p.Main[6],Convert.ToString(g.Rows[row].Cells[16].Value));}ApplySettingsAndClose(f,Loc.T("presets_saved"));};f.ShowDialog(this);
    }
    void ShowCoefficients(){
      if(ToggleOffTool(coefficientButton))return;
      var f=new Form{Text=Loc.T("coeff_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,ClientSize=new Size(480,640),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
      var bar=new Panel{Dock=DockStyle.Bottom,Height=64,BackColor=Bg};f.Controls.Add(bar);
      var panel=new TableLayoutPanel{Dock=DockStyle.Top,Height=168,Padding=new Padding(18,12,18,4),ColumnCount=2,RowCount=3,BackColor=Bg,GrowStyle=TableLayoutPanelGrowStyle.FixedSize};
      panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,62));
      panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));
      string[] names={Loc.T("coeff_ok_set"),Loc.T("coeff_bad_set"),Loc.T("coeff_sim")};
      double[] values={RuneEngine.FacteurSetAcceptable,RuneEngine.FacteurMainAcceptable,RuneEngine.SeuilApres12};
      var boxes=new List<TextBox>();
      for(int i=0;i<names.Length;i++){
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100f/3f));
        panel.Controls.Add(new Label{Text=names[i],Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.Gainsboro,Font=new Font("Segoe UI",10),AutoSize=false,AutoEllipsis=true,Margin=new Padding(0,0,12,0)},0,i);
        var host=new Panel{Dock=DockStyle.Fill,BackColor=Panel,Margin=new Padding(0,6,0,6)};
        var box=new TextBox{Text=values[i].ToString("0.###",CultureInfo.InvariantCulture),BorderStyle=BorderStyle.None,BackColor=Panel,ForeColor=Color.White,Font=new Font("Segoe UI",11),TextAlign=HorizontalAlignment.Center,Height=20};
        Action place=()=>{box.Width=Math.Max(24,host.ClientSize.Width-16);box.Left=8;box.Top=Math.Max(0,(host.ClientSize.Height-box.Height)/2);};
        host.Resize+=(s,e)=>place();host.Click+=(s,e)=>box.Focus();
        host.Paint+=(s,e)=>{var r=host.ClientRectangle;r.Width--;r.Height--;using(var pen=new Pen(Color.FromArgb(70,95,115)))e.Graphics.DrawRectangle(pen,r);};
        host.Controls.Add(box);place();
        boxes.Add(box);panel.Controls.Add(host,1,i);
      }
      var head=new Label{Text=Loc.T("setboost_head"),Dock=DockStyle.Top,Height=28,ForeColor=Color.White,Font=new Font("Segoe UI Semibold",10),Padding=new Padding(18,6,8,0)};
      var boostGrid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=28}};
      boostGrid.DefaultCellStyle.BackColor=Panel;boostGrid.DefaultCellStyle.ForeColor=Color.White;boostGrid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);boostGrid.DefaultCellStyle.SelectionForeColor=Color.White;boostGrid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);boostGrid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
      boostGrid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Set",ReadOnly=true,FillWeight=70});
      boostGrid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("setboost_col"),FillWeight=40});
      foreach(string setName in RuneEngine.AllSetNames()){double pct;RuneEngine.SetPotentialBoost.TryGetValue(setName,out pct);boostGrid.Rows.Add(setName,Math.Abs(pct)<0.0001?"":pct.ToString("0.###",CultureInfo.InvariantCulture));}
      f.Controls.Add(panel);f.Controls.Add(head);f.Controls.Add(boostGrid);boostGrid.BringToFront();
      var save=Button(Loc.T("save_recalc"),18,14,0,Cyan,36);bar.Controls.Add(save);
      save.Click+=(s,e)=>{
        var parsed=new double[3];for(int i=0;i<3;i++)if(!TryDouble(boxes[i].Text,out parsed[i])||parsed[i]<0){MessageBox.Show(Loc.T("coeff_bad",names[i]),Loc.T("coefficient"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        var next=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
        foreach(DataGridViewRow row in boostGrid.Rows){string setName=Convert.ToString(row.Cells[0].Value);string text=Convert.ToString(row.Cells[1].Value);if(string.IsNullOrWhiteSpace(text))continue;double pct;if(!TryDouble(text,out pct)){MessageBox.Show(Loc.T("coeff_bad",setName),Loc.T("coefficient"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}next[setName]=pct;}
        RuneEngine.FacteurSetAcceptable=parsed[0];RuneEngine.FacteurMainAcceptable=parsed[1];RuneEngine.SeuilApres12=parsed[2];RuneEngine.SetPotentialBoost.Clear();foreach(var kv in next)RuneEngine.SetPotentialBoost[kv.Key]=kv.Value;ApplySettingsAndClose(f,Loc.T("coeff_saved"));
      };
      OpenToolFrom(coefficientButton,f,460,false);
    }
    // Auto-Keep : tableau set x stat. Une rune +12 est gardee (Keep) automatiquement des
    // qu'une de ses sous-stats atteint le seuil configure pour son set, meme si son
    // Potential est sous le seuil de vente. 0/vide = desactive. Remplace l'ancien
    // mecanisme fige (SPD 22/24 selon "set premium" en dur dans PremiumKeep) par une
    // grille editable par Jeremy, sur toutes les stats et tous les sets.
    static string[] AutoKeepStats{get{return RuneEngine.AutoKeepStats;}}
    static string AutoKeepHeader(string st){return st=="Flat46Spd"?Loc.T("autokeep_flat46"):st;}
    void ShowSlotQuota(){
      if(ToggleOffTool(quotaButton))return;
      var sets=RuneEngine.AllSetNames();
      var f=new Form{Text=Loc.T("quota_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1100,700),MinimumSize=new Size(860,420),StartPosition=FormStartPosition.CenterParent};
      var info=new Label{Text=Loc.T("quota_info"),AutoSize=false,Height=132,Dock=DockStyle.Top,ForeColor=Color.Silver,Font=new Font("Segoe UI",9.5f),Padding=new Padding(14,8,14,4)};
      var grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=40}};
      grid.DefaultCellStyle.BackColor=Panel;grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);
      var above=RuneEngine.CountAboveSell(all,null);
      string currentPreset="";
      var editedAll=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
      var editedPreset=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
      foreach(var kv in RuneEngine.SlotQuota)if(kv.Value>0)editedAll[kv.Key]=kv.Value.ToString(CultureInfo.InvariantCulture);
      foreach(var kv in RuneEngine.PresetSlotQuota){int bar=kv.Key.LastIndexOf('|');int bar2=bar>0?kv.Key.LastIndexOf('|',bar-1):-1;if(bar2<=0||kv.Value<=0)continue;string presetName=kv.Key.Substring(0,bar2);Dictionary<string,string> map;if(!editedPreset.TryGetValue(presetName,out map)){map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);editedPreset[presetName]=map;}map[kv.Key.Substring(bar2+1)]=kv.Value.ToString(CultureInfo.InvariantCulture);}
      Func<string,Dictionary<string,string>> mapFor=presetName=>{if(string.IsNullOrEmpty(presetName))return editedAll;Dictionary<string,string> map;if(!editedPreset.TryGetValue(presetName,out map)){map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);editedPreset[presetName]=map;}return map;};
      Action readGrid=null,writeGrid=null,paintPresetBtns=null;
      var presetBtns=new List<Button>();
      var presetBar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=136,AutoScroll=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,BackColor=Bg,Padding=new Padding(8,4,8,6)};
      var setCol=new DataGridViewImageColumn{HeaderText="Set",ReadOnly=true,FillWeight=70,ImageLayout=DataGridViewImageCellLayout.Zoom};grid.Columns.Add(setCol);
      for(int slot=1;slot<=6;slot++){var col=new DataGridViewTextBoxColumn{HeaderText="Slot "+slot.ToString(CultureInfo.InvariantCulture),FillWeight=55};col.DefaultCellStyle.Padding=new Padding(4,0,108,0);col.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleLeft;grid.Columns.Add(col);}
      foreach(string setName in sets){
        var icon=GetSetIcon(setName);
        var values=new object[7];values[0]=icon==null?(object)DBNull.Value:new Bitmap(icon);
        int rowIndex=grid.Rows.Add(values);grid.Rows[rowIndex].Tag=setName;grid.Rows[rowIndex].Cells[0].ToolTipText=setName;
      }
      readGrid=()=>{
        grid.EndEdit();
        var dest=mapFor(currentPreset);dest.Clear();
        foreach(DataGridViewRow row in grid.Rows){
          string setName=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(setName))continue;
          for(int slot=1;slot<=6;slot++){string text=(Convert.ToString(row.Cells[slot].Value)??"").Trim();if(text.Length>0)dest[setName+"|"+slot.ToString(CultureInfo.InvariantCulture)]=text;}
        }
      };
      Func<string,int,double> cellCut=(setName,slot)=>{double v;if(!string.IsNullOrEmpty(currentPreset)&&RuneEngine.SeuilEffectif.TryGetValue(RuneEngine.PresetQuotaKey(currentPreset,setName,slot),out v))return v;if(RuneEngine.SeuilEffectif.TryGetValue(RuneEngine.SlotThresholdKey(setName,slot),out v))return v;return RuneEngine.SeuilApres12;};
      Func<double,string> cutText=v=>{string t=v.ToString("0.000",CultureInfo.InvariantCulture);if(!Loc.En)t=t.Replace('.',',');return t;};
      writeGrid=()=>{
        above=string.IsNullOrEmpty(currentPreset)?RuneEngine.CountAboveSell(all,null):RuneEngine.CountAboveSell(all,currentPreset);
        var src=mapFor(currentPreset);
        foreach(DataGridViewRow row in grid.Rows){
          string setName=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(setName))continue;
          for(int slot=1;slot<=6;slot++){string key=setName+"|"+slot.ToString(CultureInfo.InvariantCulture);string text;if(!src.TryGetValue(key,out text)||text==null)text="";row.Cells[slot].Value=text;int n;above.TryGetValue(key,out n);row.Cells[slot].ToolTipText=Loc.T("quota_cell_tip",text.Length==0?"—":text,cutText(cellCut(setName,slot)),n.ToString(CultureInfo.InvariantCulture));}
        }
        grid.Invalidate();
      };
      paintPresetBtns=()=>{foreach(Button b in presetBtns){bool on=string.Equals(Convert.ToString(b.Tag)??"",currentPreset,StringComparison.Ordinal);b.FlatAppearance.BorderColor=on?CroquisOrange:Color.FromArgb(80,100,120);b.ForeColor=on?Color.White:Color.Gainsboro;}};
      var presetChoices=new List<string>();presetChoices.Add("");foreach(var p in RuneEngine.Presets)if(p!=null&&!string.IsNullOrEmpty(p.Name))presetChoices.Add(p.Name);
      foreach(string presetName in presetChoices){
        string captured=presetName;
        var b=Button(captured.Length==0?Loc.T("quota_all"):captured,0,0,0,Color.FromArgb(80,100,120),32);
        b.Tag=captured;b.Margin=new Padding(4,4,4,4);
        b.Click+=(s,e)=>{readGrid();currentPreset=captured;writeGrid();paintPresetBtns();};
        presetBar.Controls.Add(b);presetBtns.Add(b);
      }
      writeGrid();paintPresetBtns();
      grid.CellPainting+=(s,e)=>{
        if(e.RowIndex<0||e.ColumnIndex<1||e.ColumnIndex>6)return;
        if(grid.IsCurrentCellInEditMode&&grid.CurrentCellAddress.X==e.ColumnIndex&&grid.CurrentCellAddress.Y==e.RowIndex)return;
        e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border|DataGridViewPaintParts.SelectionBackground);
        string quota=Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value)??"";
        var quotaRect=new Rectangle(e.CellBounds.X+6,e.CellBounds.Y,36,e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics,quota.Trim(),grid.Font,quotaRect,Color.White,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        string setName=Convert.ToString(grid.Rows[e.RowIndex].Tag);int n=0;
        if(!string.IsNullOrEmpty(setName))above.TryGetValue(setName+"|"+e.ColumnIndex.ToString(CultureInfo.InvariantCulture),out n);
        string shown=string.IsNullOrEmpty(setName)?"":cutText(cellCut(setName,e.ColumnIndex));
        var cutRect=new Rectangle(e.CellBounds.Right-104,e.CellBounds.Y,52,e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics,shown,grid.Font,cutRect,Color.FromArgb(116,235,184),TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        var rect=new Rectangle(e.CellBounds.Right-46,e.CellBounds.Y,42,e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics,n.ToString(CultureInfo.InvariantCulture),grid.Font,rect,Color.FromArgb(140,165,180),TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        e.Handled=true;
      };
      var bottom=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Panel};
      var export=Button(Loc.T("seuil_export"),14,10,120,Color.FromArgb(80,90,105),34);
      var import=Button(Loc.T("seuil_import"),142,10,120,Color.FromArgb(80,90,105),34);
      var reset=Button(Loc.T("quota_reset"),270,10,110,Color.FromArgb(140,70,70),34);
      var ok=Button(Loc.T("save"),0,10,140,CroquisOrange,34);
      export.Click+=(s,e)=>{
        readGrid();
        using(var d=new SaveFileDialog{Filter=Loc.T("quota_filter"),Title=Loc.T("quota_export_title"),FileName="rune-manager-quota.txt",OverwritePrompt=true}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            var lines=new List<string>();
            foreach(var kv in editedAll){int bar=kv.Key.LastIndexOf('|');int n;if(bar<=0||!int.TryParse(kv.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<=0)continue;lines.Add("SLOTQUOTA\t"+kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+n.ToString(CultureInfo.InvariantCulture));}
            foreach(var presetKv in editedPreset)foreach(var kv in presetKv.Value){int bar=kv.Key.LastIndexOf('|');int n;if(bar<=0||!int.TryParse(kv.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<=0)continue;lines.Add("PRESETQUOTA\t"+presetKv.Key+"\t"+kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+n.ToString(CultureInfo.InvariantCulture));}
            File.WriteAllLines(d.FileName,lines.ToArray());
            status.Text=Loc.T("quota_export_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("quota_export_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      import.Click+=(s,e)=>{
        using(var d=new OpenFileDialog{Filter=Loc.T("quota_filter"),Title=Loc.T("quota_import_title")}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            string[] lines=File.ReadAllLines(d.FileName);
            var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(DataGridViewRow row in grid.Rows){string setName=Convert.ToString(row.Tag);if(!string.IsNullOrEmpty(setName))known.Add(setName);}
            var nextAll=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var nextPreset=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
            bool anyAll=false,anyPreset=false;
            foreach(string line in lines){
              string[] x=(line??"").Split('\t');
              if(x.Length>=4&&x[0]=="SLOTQUOTA"){
                int slot,n;if(!int.TryParse(x[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out slot)||slot<1||slot>6)continue;
                if(!int.TryParse(x[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0||!known.Contains(x[1]))continue;
                anyAll=true;if(n>0)nextAll[x[1]+"|"+slot.ToString(CultureInfo.InvariantCulture)]=n.ToString(CultureInfo.InvariantCulture);
              }else if(x.Length>=5&&x[0]=="PRESETQUOTA"){
                int slot,n;if(!int.TryParse(x[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out slot)||slot<1||slot>6)continue;
                if(!int.TryParse(x[4],NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0||x[1].Length==0||!known.Contains(x[2]))continue;
                anyPreset=true;if(n>0){Dictionary<string,string> map;if(!nextPreset.TryGetValue(x[1],out map)){map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);nextPreset[x[1]]=map;}map[x[2]+"|"+slot.ToString(CultureInfo.InvariantCulture)]=n.ToString(CultureInfo.InvariantCulture);}
              }
            }
            if(!anyAll&&!anyPreset){MessageBox.Show(Loc.T("quota_import_bad"),Loc.T("quota_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            if(anyAll){editedAll.Clear();foreach(var kv in nextAll)editedAll[kv.Key]=kv.Value;}
            if(anyPreset){editedPreset.Clear();foreach(var kv in nextPreset)editedPreset[kv.Key]=kv.Value;}
            writeGrid();
            status.Text=Loc.T("quota_import_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("quota_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      ok.Click+=(s,e)=>{
        readGrid();
        var nextAll=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var nextPreset=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach(var kv in editedAll){int bar=kv.Key.LastIndexOf('|');int n,slot;if(bar<=0||!int.TryParse(kv.Key.Substring(bar+1),out slot))continue;if(!int.TryParse(kv.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0){MessageBox.Show(Loc.T("quota_bad",kv.Key.Substring(0,bar),slot.ToString(CultureInfo.InvariantCulture)),Loc.T("quota_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}if(n>0)nextAll[kv.Key]=n;}
        foreach(var presetKv in editedPreset)foreach(var kv in presetKv.Value){int bar=kv.Key.LastIndexOf('|');int n,slot;if(bar<=0||!int.TryParse(kv.Key.Substring(bar+1),out slot))continue;if(!int.TryParse(kv.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0){MessageBox.Show(Loc.T("quota_bad",presetKv.Key+" "+kv.Key.Substring(0,bar),slot.ToString(CultureInfo.InvariantCulture)),Loc.T("quota_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}if(n>0)nextPreset[RuneEngine.PresetQuotaKey(presetKv.Key,kv.Key.Substring(0,bar),slot)]=n;}
        RuneEngine.SlotQuota.Clear();foreach(var kv in nextAll)RuneEngine.SlotQuota[kv.Key]=kv.Value;
        RuneEngine.PresetSlotQuota.Clear();foreach(var kv in nextPreset)RuneEngine.PresetSlotQuota[kv.Key]=kv.Value;
        ApplySettingsAndClose(f,Loc.T("quota_saved"));
      };
      reset.Click+=(s,e)=>{
        if(MessageBox.Show(Loc.T("quota_reset_q"),Loc.T("quota_title"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        grid.EndEdit();
        editedAll.Clear();editedPreset.Clear();
        RuneEngine.SlotQuota.Clear();RuneEngine.PresetSlotQuota.Clear();
        ApplySettingsAndClose(f,Loc.T("quota_reset_ok"));
      };
      bottom.Controls.Add(export);bottom.Controls.Add(import);bottom.Controls.Add(reset);bottom.Controls.Add(ok);
      f.Load+=(s,ev)=>{ok.Location=new Point(Math.Max(reset.Right+8,bottom.ClientSize.Width-ok.Width-14),10);ok.Anchor=AnchorStyles.Top|AnchorStyles.Right;};
      f.Controls.Add(grid);f.Controls.Add(bottom);f.Controls.Add(presetBar);f.Controls.Add(info);info.SendToBack();
      OpenToolFrom(quotaButton,f,1080,false);
    }
    bool TryParseReevalCell(string text,out string innate,out double min){
      innate="";min=0;
      if(string.IsNullOrWhiteSpace(text))return false;
      string[] parts=text.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
      if(parts.Length==0)return false;
      double value;
      if(parts.Length>1&&TryDouble(parts[parts.Length-1],out value)){
        min=Math.Max(0,value);
        innate=string.Join(" ",parts,0,parts.Length-1).Trim();
        return innate.Length>0;
      }
      innate=text.Trim();
      return true;
    }
    string FormatReevalCell(string innate,double min){if(string.IsNullOrEmpty(innate))return "";return min>0?innate+" "+min.ToString(CultureInfo.InvariantCulture):innate;}
    List<KeyValuePair<string,double>> ParseReevalCellList(string text){
      var list=new List<KeyValuePair<string,double>>();
      if(string.IsNullOrWhiteSpace(text))return list;
      string[] bits=text.Split(new[]{',','·'},StringSplitOptions.RemoveEmptyEntries);
      for(int i=0;i<bits.Length;i++){string innate;double min;if(TryParseReevalCell(bits[i],out innate,out min))list.Add(new KeyValuePair<string,double>(innate,min));}
      return list;
    }
    string JoinReevalCell(List<KeyValuePair<string,double>> items){
      var parts=new List<string>();
      for(int i=0;i<items.Count;i++)parts.Add(FormatReevalCell(items[i].Key,items[i].Value));
      return string.Join(", ",parts.ToArray());
    }
    string PickReevalInnates(int slot,string current,IWin32Window owner,bool ancient){
      List<string> choices=RuneEngine.InnatesForSlot(slot);
      var selected=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
      foreach(var kv in ParseReevalCellList(current))selected[kv.Key]=kv.Value;
      var dlg=new Form{Text=Loc.T("autoreeval_pick",slot),Size=new Size(420,560),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
      var list=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Bg};
      var checks=new CheckBox[choices.Count];
      var mins=new ComboBox[choices.Count];
      for(int i=0;i<choices.Count;i++){
        string stat=choices[i];
        double have;bool on=selected.TryGetValue(stat,out have);
        var row=new Panel{Width=380,Height=32,Location=new Point(8,8+i*34),BackColor=Bg};
        checks[i]=new CheckBox{Text=stat,ForeColor=Color.White,AutoSize=true,Location=new Point(0,6),Checked=on,BackColor=Bg};
        bool pct=stat.IndexOf('%')>=0;
        var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(150,3,100,24),BackColor=Panel,ForeColor=Color.White};
        box.Items.Add("");
        int pick=0;int[] vals=RuneEngine.InnateMinimums(stat,ancient);
        for(int n=0;n<vals.Length;n++){
          box.Items.Add(pct?vals[n].ToString(CultureInfo.InvariantCulture)+"%":vals[n].ToString(CultureInfo.InvariantCulture));
          if(on&&have>0&&Math.Abs(have-vals[n])<0.01)pick=n+1;
        }
        box.SelectedIndex=pick;
        mins[i]=box;
        row.Controls.Add(checks[i]);row.Controls.Add(mins[i]);list.Controls.Add(row);
      }
      var bar=new Panel{Dock=DockStyle.Bottom,Height=48,BackColor=Panel};
      var all=Button(Loc.T("autoreeval_all_innate"),12,8,90,Cyan,32);
      var none=Button(Loc.T("autoreeval_none"),108,8,90,Color.FromArgb(120,90,90),32);
      var ok=Button("OK",0,8,80,CroquisOrange,32);ok.DialogResult=DialogResult.OK;
      var cancel=Button(Loc.T("cancel_btn"),0,8,100,Color.FromArgb(120,90,90),32);cancel.DialogResult=DialogResult.Cancel;
      all.Click+=(s,e)=>{for(int i=0;i<checks.Length;i++)checks[i].Checked=true;};
      none.Click+=(s,e)=>{for(int i=0;i<checks.Length;i++)checks[i].Checked=false;};
      bar.Controls.Add(all);bar.Controls.Add(none);bar.Controls.Add(ok);bar.Controls.Add(cancel);
      dlg.Controls.Add(list);dlg.Controls.Add(bar);
      dlg.AcceptButton=ok;dlg.CancelButton=cancel;
      dlg.Load+=(s,e)=>{cancel.Location=new Point(bar.Width-cancel.Width-12,8);ok.Location=new Point(cancel.Left-ok.Width-8,8);};
      if(dlg.ShowDialog(owner)!=DialogResult.OK)return null;
      var picked=new List<KeyValuePair<string,double>>();
      for(int i=0;i<choices.Count;i++){
        if(!checks[i].Checked)continue;
        double min=0;string raw=(Convert.ToString(mins[i].SelectedItem)??"").Trim().TrimEnd('%');if(raw.Length>0)TryDouble(raw,out min);
        picked.Add(new KeyValuePair<string,double>(choices[i],Math.Max(0,min)));
      }
      return JoinReevalCell(picked);
    }
    void ShowAutoReevalSettings(){
      if(ToggleOffTool(autoReevalButton))return;
      var sets=RuneEngine.AutoKeepThresholds.Keys.Where(x=>!x.Equals("Intangible",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>RuneEngine.SetOrder(x)).ThenBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
      var f=new Form{Text=Loc.T("autoreeval_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1100,680),MinimumSize=new Size(820,420),StartPosition=FormStartPosition.CenterParent};
      var info=new Label{Text=Loc.T("autoreeval_info"),AutoSize=false,Height=72,Dock=DockStyle.Top,ForeColor=Color.Silver,Font=new Font("Segoe UI",9.5f),Padding=new Padding(14,8,14,4)};
      bool ancientMode=false;
      bool allMode=false;
      var parked=new List<RuneEngine.AutoReevalRule>();
      var normalBtn=Button(Loc.T("autoreeval_normal"),14,6,170,CroquisOrange,32);
      var ancientBtn=Button(Loc.T("autoreeval_ancient"),192,6,180,Color.FromArgb(120,140,155),32);
      var modeBar=new Panel{Dock=DockStyle.Bottom,Height=44,BackColor=Bg};
      modeBar.Controls.Add(normalBtn);modeBar.Controls.Add(ancientBtn);
      var head=new Panel{Dock=DockStyle.Top,Height=116,BackColor=Bg};
      head.Controls.Add(modeBar);head.Controls.Add(info);
      var allBtn=Button(Loc.T("autokeep_all"),14,10,0,CroquisOrange,34);
      var eachBtn=Button(Loc.T("autokeep_each"),0,10,0,Color.FromArgb(120,140,155),34);
      f.Controls.Add(head);
      var allPanel=new Panel{Dock=DockStyle.Top,Height=0,BackColor=Panel};
      var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoScroll=true,BackColor=Panel,Padding=new Padding(10,6,10,4)};
      var boxes=new TextBox[6];
      bool pushAll=false;
      var grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=40}};
      grid.DefaultCellStyle.BackColor=Panel;grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);
      var setCol=new DataGridViewImageColumn{HeaderText="Set",ReadOnly=true,FillWeight=70,ImageLayout=DataGridViewImageCellLayout.Zoom};grid.Columns.Add(setCol);
      for(int slot=1;slot<=6;slot++)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Slot "+slot.ToString(CultureInfo.InvariantCulture),FillWeight=80,ReadOnly=true});
      grid.CellClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex<1)return;string cur=Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);string next=PickReevalInnates(e.ColumnIndex,cur??"",f,ancientMode);if(next!=null)grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value=next;};
      var filled=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
      foreach(var rule in RuneEngine.AutoReevalRules){
        if(rule==null||string.IsNullOrEmpty(rule.Innate))continue;
        if(rule.Ancient){var kept=new RuneEngine.AutoReevalRule();kept.Set=rule.Set;kept.Slots=rule.Slots;kept.Innate=rule.Innate;kept.Min=rule.Min;kept.Ancient=true;parked.Add(kept);continue;}
        string shown=FormatReevalCell(rule.Innate.Trim(),rule.Min);
        string slotText=string.IsNullOrWhiteSpace(rule.Slots)?"1,2,3,4,5,6":rule.Slots;
        var names=string.IsNullOrWhiteSpace(rule.Set)?sets:new List<string>{rule.Set.Trim()};
        foreach(string setName in names)foreach(string part in slotText.Split(',')){int n;if(int.TryParse(part.Trim(),out n)&&n>=1&&n<=6){string key=setName+"|"+n.ToString(CultureInfo.InvariantCulture);string prev;filled[key]=filled.TryGetValue(key,out prev)&&prev.Length>0?prev+", "+shown:shown;}}
      }
      foreach(var setName in sets){
        var values=new object[7];var icon=GetSetIcon(setName);values[0]=(object)icon??DBNull.Value;
        for(int slot=1;slot<=6;slot++){string text;values[slot]=filled.TryGetValue(setName+"|"+slot.ToString(CultureInfo.InvariantCulture),out text)?text:"";}
        int rowIndex=grid.Rows.Add(values);grid.Rows[rowIndex].Tag=setName;grid.Rows[rowIndex].Cells[0].ToolTipText=setName;
      }
      for(int i=0;i<6;i++){
        int col=i+1;
        var host=new Panel{Width=120,Height=52,Margin=new Padding(4,2,4,2),BackColor=Panel};
        host.Controls.Add(new Label{Text="Slot "+(i+1).ToString(CultureInfo.InvariantCulture),AutoSize=false,Bounds=new Rectangle(0,0,112,16),ForeColor=Color.Silver,Font=new Font("Segoe UI",8f)});
        var box=new TextBox{Bounds=new Rectangle(0,20,108,24),BackColor=Bg,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,ReadOnly=true,Cursor=Cursors.Hand};
        int slotPick=i+1;
        box.Click+=(s,e)=>{string next=PickReevalInnates(slotPick,box.Text,f,ancientMode);if(next!=null)box.Text=next;};
        box.TextChanged+=(s,e)=>{if(!pushAll||!allMode)return;foreach(DataGridViewRow r in grid.Rows)r.Cells[col].Value=box.Text;};
        boxes[i]=box;host.Controls.Add(box);flow.Controls.Add(host);
      }
      allPanel.Controls.Add(flow);
      f.Controls.Add(allPanel);f.Controls.Add(grid);grid.BringToFront();
      Action loadAllBoxes=()=>{pushAll=false;for(int i=0;i<6;i++){string common=null;bool same=true;foreach(DataGridViewRow r in grid.Rows){string text=Convert.ToString(r.Cells[i+1].Value)??"";if(common==null)common=text;else if(!string.Equals(common,text,StringComparison.Ordinal)){same=false;break;}}boxes[i].Text=same?common??"":"";}pushAll=true;};
      Action paintMode=()=>{allBtn.FlatAppearance.BorderColor=allMode?CroquisOrange:Color.FromArgb(120,140,155);eachBtn.FlatAppearance.BorderColor=allMode?Color.FromArgb(120,140,155):CroquisOrange;allPanel.Height=allMode?78:0;if(allMode)loadAllBoxes();};
      Action<List<RuneEngine.AutoReevalRule>> showRules=rules=>{
        grid.Rows.Clear();
        var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var rule in rules){
          if(rule==null||string.IsNullOrEmpty(rule.Innate))continue;
          string shown=FormatReevalCell(rule.Innate.Trim(),rule.Min);
          string slotText=string.IsNullOrWhiteSpace(rule.Slots)?"1,2,3,4,5,6":rule.Slots;
          var names=string.IsNullOrWhiteSpace(rule.Set)?sets:new List<string>{rule.Set.Trim()};
          foreach(string setName in names)foreach(string part in slotText.Split(',')){int n;if(int.TryParse(part.Trim(),out n)&&n>=1&&n<=6){string key=setName+"|"+n.ToString(CultureInfo.InvariantCulture);string prev;map[key]=map.TryGetValue(key,out prev)&&prev.Length>0?prev+", "+shown:shown;}}
        }
        foreach(var setName in sets){
          var values=new object[7];var icon=GetSetIcon(setName);values[0]=(object)icon??DBNull.Value;
          for(int slot=1;slot<=6;slot++){string text;values[slot]=map.TryGetValue(setName+"|"+slot.ToString(CultureInfo.InvariantCulture),out text)?text:"";}
          int rowIndex=grid.Rows.Add(values);grid.Rows[rowIndex].Tag=setName;grid.Rows[rowIndex].Cells[0].ToolTipText=setName;
        }
      };
      Func<List<RuneEngine.AutoReevalRule>> readGrid=()=>{
        var rules=new List<RuneEngine.AutoReevalRule>();
        foreach(DataGridViewRow row in grid.Rows){
          string setName=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(setName))continue;
          for(int slot=1;slot<=6;slot++)foreach(var picked in ParseReevalCellList(Convert.ToString(row.Cells[slot].Value))){
            var rule=new RuneEngine.AutoReevalRule();
            rule.Set=setName;rule.Slots=slot.ToString(CultureInfo.InvariantCulture);rule.Innate=picked.Key;rule.Min=picked.Value;rule.Ancient=ancientMode;
            rules.Add(rule);
          }
        }
        return rules;
      };
      Action paintKind=()=>{normalBtn.FlatAppearance.BorderColor=ancientMode?Color.FromArgb(120,140,155):CroquisOrange;ancientBtn.FlatAppearance.BorderColor=ancientMode?CroquisOrange:Color.FromArgb(120,140,155);};
      Action<bool> useMode=wantAncient=>{
        if(wantAncient==ancientMode)return;
        var current=readGrid();
        var next=parked;
        parked=current;
        ancientMode=wantAncient;
        showRules(next);
        paintKind();
        if(allMode)loadAllBoxes();
      };
      normalBtn.Click+=(s,e)=>useMode(false);
      ancientBtn.Click+=(s,e)=>useMode(true);
      paintKind();
      allBtn.Click+=(s,e)=>{allMode=true;paintMode();};
      eachBtn.Click+=(s,e)=>{allMode=false;paintMode();};
      var bottom=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Panel};f.Controls.Add(bottom);
      var cancel=Button(Loc.T("cancel_btn"),0,10,120,Color.FromArgb(120,90,90),34);cancel.Click+=(s,e)=>f.Close();
      var export=Button(Loc.T("seuil_export"),0,10,120,Color.FromArgb(80,90,105),34);
      var import=Button(Loc.T("seuil_import"),0,10,120,Color.FromArgb(80,90,105),34);
      bottom.Controls.Add(allBtn);bottom.Controls.Add(eachBtn);bottom.Controls.Add(export);bottom.Controls.Add(import);bottom.Controls.Add(cancel);
      export.Click+=(s,e)=>{
        using(var d=new SaveFileDialog{Filter=Loc.T("autoreeval_filter"),Title=Loc.T("autoreeval_export_title"),FileName="rune-manager-autoreeval.txt",OverwritePrompt=true}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            var lines=new List<string>();
            foreach(var rule in readGrid())if(rule!=null&&!string.IsNullOrEmpty(rule.Innate)&&!rule.Set.Equals("Intangible",StringComparison.OrdinalIgnoreCase))lines.Add("AUTOREEVAL\t"+rule.Set+"\t"+rule.Slots+"\t"+rule.Innate+"\t"+rule.Min.ToString(CultureInfo.InvariantCulture)+"\t"+(rule.Ancient?"1":"0"));
            foreach(var rule in parked)if(rule!=null&&!string.IsNullOrEmpty(rule.Innate)&&!rule.Set.Equals("Intangible",StringComparison.OrdinalIgnoreCase))lines.Add("AUTOREEVAL\t"+rule.Set+"\t"+rule.Slots+"\t"+rule.Innate+"\t"+rule.Min.ToString(CultureInfo.InvariantCulture)+"\t"+(rule.Ancient?"1":"0"));
            File.WriteAllLines(d.FileName,lines.ToArray());
            status.Text=Loc.T("autoreeval_export_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("autoreeval_export_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      import.Click+=(s,e)=>{
        using(var d=new OpenFileDialog{Filter=Loc.T("autoreeval_filter"),Title=Loc.T("autoreeval_import_title")}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            string[] lines=File.ReadAllLines(d.FileName);
            var normal=new List<RuneEngine.AutoReevalRule>();
            var ancient=new List<RuneEngine.AutoReevalRule>();
            foreach(string line in lines){
              string[] x=(line??"").Split('\t');if(x.Length<5||x[0]!="AUTOREEVAL")continue;
              if(string.Equals(x[1],"Intangible",StringComparison.OrdinalIgnoreCase))continue;
              double min;if(!TryDouble(x[4],out min))min=0;
              var rule=new RuneEngine.AutoReevalRule();
              rule.Set=x[1]??"";rule.Slots=x[2]??"";rule.Innate=(x[3]??"").Trim();rule.Min=Math.Max(0,min);rule.Ancient=x.Length>=6&&x[5]=="1";
              if(rule.Innate.Length==0)continue;
              if(rule.Ancient)ancient.Add(rule);else normal.Add(rule);
            }
            if(normal.Count==0&&ancient.Count==0){MessageBox.Show(Loc.T("autoreeval_import_bad"),Loc.T("autoreeval_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            if(ancientMode){showRules(ancient);parked=normal;}else{showRules(normal);parked=ancient;}
            if(allMode)loadAllBoxes();
            status.Text=Loc.T("autoreeval_import_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("autoreeval_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      var save=Button(Loc.T("save"),0,10,150,Color.FromArgb(255,170,40),34);
      save.Click+=(s,e)=>{
        var rules=new List<RuneEngine.AutoReevalRule>();
        foreach(DataGridViewRow row in grid.Rows){
          string setName=Convert.ToString(row.Tag);if(string.IsNullOrEmpty(setName))continue;
          for(int slot=1;slot<=6;slot++){
            foreach(var picked in ParseReevalCellList(Convert.ToString(row.Cells[slot].Value))){
              var rule=new RuneEngine.AutoReevalRule();
              rule.Set=setName;rule.Slots=slot.ToString(CultureInfo.InvariantCulture);rule.Innate=picked.Key;rule.Min=picked.Value;rule.Ancient=ancientMode;
              rules.Add(rule);
            }
          }
        }
        rules.AddRange(parked);
        RuneEngine.AutoReevalRules.Clear();
        RuneEngine.AutoReevalRules.AddRange(rules);
        SaveEngineSettings();
        if(all.Count>0)RuneEngine.Calculate(all);
        RefreshGrid();
        status.Text=Loc.T("autoreeval_saved");
        f.Close();
      };
      bottom.Controls.Add(save);
      f.Load+=(s,e)=>{
        int x=14;allBtn.Location=new Point(x,10);x+=allBtn.Width+8;eachBtn.Location=new Point(x,10);x+=eachBtn.Width+8;export.Location=new Point(x,10);x+=export.Width+8;import.Location=new Point(x,10);
        cancel.Location=new Point(bottom.ClientSize.Width-cancel.Width-save.Width-28,10);cancel.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        save.Location=new Point(bottom.ClientSize.Width-save.Width-14,10);save.Anchor=AnchorStyles.Top|AnchorStyles.Right;
      };
      OpenToolFrom(autoReevalButton,f,1100,false);
    }
    void ShowAutoKeepSettings(){
      if(ToggleOffTool(autoKeepButton))return;
      var sets=RuneEngine.AutoKeepThresholds.Keys.OrderBy(x=>RuneEngine.SetOrder(x)).ThenBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
      var f=new Form{Text=Loc.T("autokeep_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(1180,680),MinimumSize=new Size(820,420),StartPosition=FormStartPosition.CenterParent};
      var info=new Label{Text=Loc.T("autokeep_info"),AutoSize=false,Height=96,Dock=DockStyle.Top,ForeColor=Color.Silver,Font=new Font("Segoe UI",9.5f),Padding=new Padding(14,8,14,4)};
      bool allMode=false;
      var allBtn=Button(Loc.T("autokeep_all"),14,10,0,CroquisOrange,34);
      var eachBtn=Button(Loc.T("autokeep_each"),0,10,0,Color.FromArgb(120,140,155),34);
      f.Controls.Add(info);
      var allPanel=new Panel{Dock=DockStyle.Top,Height=0,BackColor=Panel};
      var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoScroll=true,BackColor=Panel,Padding=new Padding(10,6,10,4)};
      var boxes=new TextBox[AutoKeepStats.Length];
      bool pushAll=false;
      var grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=40}};
      grid.DefaultCellStyle.BackColor=Panel;grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);
      // Icone du set (meme source que la grille principale : assets/sets/<set>.png) au lieu
      // du nom en texte — le nom du set reste accessible via le Tag de la ligne + tooltip.
      var setCol=new DataGridViewImageColumn{HeaderText="Set",ReadOnly=true,FillWeight=90,ImageLayout=DataGridViewImageCellLayout.Zoom};grid.Columns.Add(setCol);
      foreach(var st in AutoKeepStats)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=AutoKeepHeader(st),FillWeight=st=="Flat46Spd"?130:70});
      foreach(var setName in sets){
        var row=RuneEngine.AutoKeepThresholds[setName];
        var icon=GetSetIcon(setName);
        var values=new object[1+AutoKeepStats.Length];values[0]=(object)icon??DBNull.Value;
        for(int i=0;i<AutoKeepStats.Length;i++){double v;values[i+1]=row.TryGetValue(AutoKeepStats[i],out v)&&v>0?v.ToString(CultureInfo.InvariantCulture):"";}
        int rowIndex=grid.Rows.Add(values);grid.Rows[rowIndex].Tag=setName;grid.Rows[rowIndex].Cells[0].ToolTipText=setName;
      }
      for(int i=0;i<AutoKeepStats.Length;i++){
        int col=i;
        int boxW=AutoKeepStats[i]=="Flat46Spd"?118:78;
        var host=new Panel{Width=boxW,Height=52,Margin=new Padding(4,2,4,2),BackColor=Panel};
        host.Controls.Add(new Label{Text=AutoKeepHeader(AutoKeepStats[i]),AutoSize=false,Bounds=new Rectangle(0,0,boxW-4,16),ForeColor=Color.Silver,Font=new Font("Segoe UI",8f)});
        var box=new TextBox{Bounds=new Rectangle(0,20,boxW-8,24),BackColor=Bg,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
        box.TextChanged+=(s,e)=>{if(!pushAll||!allMode)return;foreach(DataGridViewRow r in grid.Rows)r.Cells[col+1].Value=box.Text;};
        boxes[i]=box;host.Controls.Add(box);flow.Controls.Add(host);
      }
      allPanel.Controls.Add(flow);
      f.Controls.Add(allPanel);f.Controls.Add(grid);grid.BringToFront();
      Action loadAllBoxes=()=>{pushAll=false;for(int i=0;i<AutoKeepStats.Length;i++){string common=null;bool same=true;foreach(DataGridViewRow r in grid.Rows){string text=Convert.ToString(r.Cells[i+1].Value)??"";if(common==null)common=text;else if(!string.Equals(common,text,StringComparison.Ordinal)){same=false;break;}}boxes[i].Text=same?common??"":"";}pushAll=true;};
      Action paintMode=()=>{allBtn.FlatAppearance.BorderColor=allMode?CroquisOrange:Color.FromArgb(120,140,155);eachBtn.FlatAppearance.BorderColor=allMode?Color.FromArgb(120,140,155):CroquisOrange;allPanel.Height=allMode?118:0;if(allMode)loadAllBoxes();f.PerformLayout();};
      allBtn.Click+=(s,e)=>{allMode=true;paintMode();};
      eachBtn.Click+=(s,e)=>{allMode=false;paintMode();};
      var bottom=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Panel};f.Controls.Add(bottom);
      var cancel=Button(Loc.T("cancel_btn"),0,10,120,Color.FromArgb(120,90,90),34);cancel.Click+=(s,e)=>f.Close();
      var export=Button(Loc.T("seuil_export"),0,10,120,Color.FromArgb(80,90,105),34);
      var import=Button(Loc.T("seuil_import"),0,10,120,Color.FromArgb(80,90,105),34);
      bottom.Controls.Add(allBtn);bottom.Controls.Add(eachBtn);bottom.Controls.Add(export);bottom.Controls.Add(import);bottom.Controls.Add(cancel);
      export.Click+=(s,e)=>{
        using(var d=new SaveFileDialog{Filter=Loc.T("autokeep_filter"),Title=Loc.T("autokeep_export_title"),FileName="rune-manager-autokeep.txt",OverwritePrompt=true}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            var lines=new List<string>();
            foreach(DataGridViewRow r in grid.Rows){
              string setName=Convert.ToString(r.Tag);if(string.IsNullOrEmpty(setName))continue;
              var parts=new string[AutoKeepStats.Length];
              for(int i=0;i<AutoKeepStats.Length;i++){string text=Convert.ToString(r.Cells[i+1].Value);double v;parts[i]=AutoKeepStats[i]+"="+((!string.IsNullOrWhiteSpace(text)&&TryDouble(text,out v))?v:0).ToString(CultureInfo.InvariantCulture);}
              lines.Add("AUTOKEEP\t"+setName+"\t"+string.Join(",",parts));
            }
            File.WriteAllLines(d.FileName,lines.ToArray());
            status.Text=Loc.T("autokeep_export_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("autokeep_export_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      import.Click+=(s,e)=>{
        using(var d=new OpenFileDialog{Filter=Loc.T("autokeep_filter"),Title=Loc.T("autokeep_import_title")}){
          if(d.ShowDialog(this)!=DialogResult.OK)return;
          try{
            string[] lines=File.ReadAllLines(d.FileName);int applied=0;
            var bySet=new Dictionary<string,DataGridViewRow>(StringComparer.OrdinalIgnoreCase);
            foreach(DataGridViewRow r in grid.Rows){string setName=Convert.ToString(r.Tag);if(!string.IsNullOrEmpty(setName)&&!bySet.ContainsKey(setName))bySet[setName]=r;}
            foreach(string line in lines){
              string[] x=(line??"").Split('\t');if(x.Length<3||x[0]!="AUTOKEEP")continue;
              DataGridViewRow r;if(!bySet.TryGetValue(x[1],out r))continue;
              foreach(string pair in x[2].Split(',')){int eq=pair.IndexOf('=');if(eq<=0)continue;string statName=pair.Substring(0,eq);int col=-1;for(int i=0;i<AutoKeepStats.Length;i++)if(string.Equals(AutoKeepStats[i],statName,StringComparison.OrdinalIgnoreCase)){col=i+1;break;}if(col<0)continue;double v;string text=pair.Substring(eq+1);r.Cells[col].Value=(!string.IsNullOrWhiteSpace(text)&&TryDouble(text,out v)&&v>0)?v.ToString(CultureInfo.InvariantCulture):"";}
              applied++;
            }
            if(applied==0){MessageBox.Show(Loc.T("autokeep_import_bad"),Loc.T("autokeep_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            if(allMode)loadAllBoxes();
            status.Text=Loc.T("autokeep_import_ok");
          }catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),Loc.T("autokeep_import_title"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
      };
      var save=Button(Loc.T("save"),0,10,150,Color.FromArgb(255,170,40),34);save.Click+=(s,e)=>{
        foreach(DataGridViewRow r in grid.Rows){string setName=Convert.ToString(r.Tag);Dictionary<string,double> row;if(!RuneEngine.AutoKeepThresholds.TryGetValue(setName,out row)){row=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);RuneEngine.AutoKeepThresholds[setName]=row;}for(int i=0;i<AutoKeepStats.Length;i++){string text=Convert.ToString(r.Cells[i+1].Value);double v;row[AutoKeepStats[i]]=(!string.IsNullOrWhiteSpace(text)&&TryDouble(text,out v))?v:0;}}
        SaveEngineSettings();if(all.Count>0)RuneEngine.Calculate(all);RefreshGrid();status.Text=Loc.T("autokeep_saved");f.Close();
      };bottom.Controls.Add(save);
      bool layingKeep=false;
      Func<Button,int> keepW=delegate(Button b){int w=TextRenderer.MeasureText(b.Text,b.Font).Width+b.Padding.Horizontal+8;if(w<b.MinimumSize.Width)w=b.MinimumSize.Width;return w;};
      Action<Button,int,int,int> placeKeep=delegate(Button b,int x,int y,int w){b.AutoSize=false;b.Anchor=AnchorStyles.Top|AnchorStyles.Left;b.SetBounds(x,y,w,34);};
      Action layoutKeep=delegate{
        if(layingKeep||bottom.IsDisposed)return;
        layingKeep=true;
        try{
          int iw=Math.Max(160,f.ClientSize.Width-info.Padding.Horizontal-4);
          Size isz=TextRenderer.MeasureText(info.Text,info.Font,new Size(iw,1000),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl);
          int ih=isz.Height+info.Padding.Vertical+6;if(ih<72)ih=72;if(ih>170)ih=170;if(info.Height!=ih)info.Height=ih;
          Button[] lefts=new Button[]{allBtn,eachBtn,export,import};
          Button[] rights=new Button[]{cancel,save};
          int gap=8,pad=12,rowH=34;
          int limit=bottom.ClientSize.Width-pad;if(limit<80)limit=80;
          int rightsW=0;for(int i=0;i<rights.Length;i++)rightsW+=keepW(rights[i])+gap;
          int leftW=0;for(int i=0;i<lefts.Length;i++)leftW+=keepW(lefts[i])+gap;
          bool one=pad+leftW+rightsW<=bottom.ClientSize.Width+gap;
          if(one){
            int x=pad;
            for(int i=0;i<lefts.Length;i++){int w=keepW(lefts[i]);placeKeep(lefts[i],x,10,w);x+=w+gap;}
            int rx=bottom.ClientSize.Width-pad;
            for(int i=rights.Length-1;i>=0;i--){int w=keepW(rights[i]);rx-=w;placeKeep(rights[i],rx,10,w);rx-=gap;}
            if(bottom.Height!=54)bottom.Height=54;
          }else{
            int x=pad,yy=10;
            for(int i=0;i<lefts.Length;i++){int w=keepW(lefts[i]);if(x>pad&&x+w>limit){x=pad;yy+=rowH+8;}placeKeep(lefts[i],x,yy,w);x+=w+gap;}
            yy+=rowH+8;x=pad;
            for(int i=0;i<rights.Length;i++){int w=keepW(rights[i]);if(x>pad&&x+w>limit){x=pad;yy+=rowH+8;}placeKeep(rights[i],x,yy,w);x+=w+gap;}
            int need=yy+rowH+12;if(need<54)need=54;
            if(bottom.Height!=need)bottom.Height=need;
          }
        }finally{layingKeep=false;}
      };
      bottom.Resize+=(s,e)=>layoutKeep();
      f.Load+=(s,e)=>{layoutKeep();paintMode();};
      OpenToolFrom(autoKeepButton,f,980,false);
    }
    static readonly string[] RefinementSetOrder={"Swift","Despair","Violent","Will"};
    static readonly int[] RefinementSlots={1,3,4,5,6};
    // Ordre de priorite GLOBAL (tous sets/slots confondus, pas le regroupement par set utilise
    // pour l'AFFICHAGE du Classement SPD) : du SPD max le plus faible au plus fort, et a
    // egalite priorise les slots 4 et 6. C'est cet ordre que la cible de refinement parcourt.
    // SPD max actuel par set+slot (cle "Set|Slot"), meme regle que la recherche "<set> slot <n>"
    // (aucune restriction). Reutilise par SpdPriorityOrder et par le badge de notification du
    // bouton CLASSEMENT SPD (detection d'un nouveau record apres montee de rune).
    Dictionary<string,double> CurrentSpdBestMap(){Dictionary<string,RuneRow> bestRune;return CurrentSpdBestMap(out bestRune);}
    Dictionary<string,double> CurrentSpdBestMap(out Dictionary<string,RuneRow> bestRune){
      var map=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
      bestRune=new Dictionary<string,RuneRow>(StringComparer.OrdinalIgnoreCase);
      foreach(var setName in RefinementSetOrder)foreach(int slot in RefinementSlots){
        double best=0;bool any=false;RuneRow bestR=null;
        foreach(var r in all){if(!r.Set.Equals(setName,StringComparison.OrdinalIgnoreCase)||r.Slot!=slot)continue;double v=SpdBase(r);if(!any||v>best){best=v;any=true;bestR=r;}}
        string key=setName+"|"+slot;map[key]=any?best:0;bestRune[key]=bestR;
      }
      return map;
    }
    // Ameliorations detectees depuis la derniere consultation du Classement SPD (montee de
    // rune qui bat le record SPD d'un slot+set). Vide si premiere ouverture (rien a comparer).
    List<Tuple<string,int,double,double,RuneRow>> ComputeSpdImprovements(){
      var result=new List<Tuple<string,int,double,double,RuneRow>>();
      if(spdSeenBest.Count==0)return result;
      Dictionary<string,RuneRow> bestRune;var current=CurrentSpdBestMap(out bestRune);
      foreach(var setName in RefinementSetOrder)foreach(int slotN in RefinementSlots){
        string key=setName+"|"+slotN;double prev;double now=current[key];
        if(spdSeenBest.TryGetValue(key,out prev)&&now>prev)result.Add(Tuple.Create(setName,slotN,prev,now,bestRune[key]));
      }
      return result;
    }
    // Popup listant les slot+set ameliores depuis la derniere consultation, avec la rune
    // responsable de la nouvelle meilleure SPD (demande Jeremy : "me dire quel slot a ete
    // augmenté avec la rune en question").
    void ShowSpdImprovements(List<Tuple<string,int,double,double,RuneRow>> improvements){
      var f=new Form{Text=Loc.T("spd_improved_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(820,80+70*Math.Min(improvements.Count,6)+120),MinimumSize=new Size(560,260),StartPosition=FormStartPosition.CenterParent};
      var title=new Label{Text=improvements.Count==1?Loc.T("spd_improved_one"):Loc.T("spd_improved_many",improvements.Count),Dock=DockStyle.Top,Height=70,BackColor=Panel,ForeColor=Color.FromArgb(255,178,55),Font=new Font("Segoe UI Semibold",15),Padding=new Padding(18,9,4,4)};
      var g=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=40}};
      g.DefaultCellStyle.BackColor=Panel;g.DefaultCellStyle.ForeColor=Color.White;g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);g.DefaultCellStyle.SelectionForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);
      g.Columns.Add(new DataGridViewImageColumn{HeaderText="Set",ReadOnly=true,FillWeight=45,ImageLayout=DataGridViewImageCellLayout.Zoom});
      g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Slot",FillWeight=40});
      g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_old"),FillWeight=55});
      g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_new"),FillWeight=55});
      g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_rune"),FillWeight=220});
      foreach(DataGridViewColumn c in g.Columns)c.SortMode=DataGridViewColumnSortMode.NotSortable;
      foreach(var imp in improvements.OrderBy(x=>Array.IndexOf(RefinementSetOrder,x.Item1)).ThenBy(x=>x.Item2)){
        var icon=GetSetIcon(imp.Item1);var r=imp.Item5;
        string subs=r!=null?"+"+r.Level+"  "+r.Grade+"★  "+string.Join(" | ",r.Subs.Select(x=>x.BaseDisplay)):"";
        int idx=g.Rows.Add((object)icon??DBNull.Value,"Slot "+imp.Item2,imp.Item3.ToString("0"),imp.Item4.ToString("0"),subs);
        g.Rows[idx].Cells[3].Style.ForeColor=Color.FromArgb(95,235,165);g.Rows[idx].Cells[0].ToolTipText=imp.Item1;
      }
      f.Controls.Add(g);f.Controls.Add(title);g.BringToFront();
      var bottom=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Panel};f.Controls.Add(bottom);
      var close=Button(Loc.T("close"),0,10,120,Color.FromArgb(120,90,90),34);close.Click+=(s,e)=>f.Close();bottom.Controls.Add(close);
      f.Load+=(s,e)=>{close.Location=new Point(bottom.ClientSize.Width-close.Width-14,10);close.Anchor=AnchorStyles.Top|AnchorStyles.Right;};
      f.ShowDialog(this);
    }
    List<Tuple<string,int>> SpdPriorityOrder(){
      var map=CurrentSpdBestMap();
      var combos=new List<Tuple<string,int,double>>();
      foreach(var setName in RefinementSetOrder)foreach(int slot in RefinementSlots)combos.Add(Tuple.Create(setName,slot,map[setName+"|"+slot]));
      return combos.OrderBy(c=>c.Item3).ThenBy(c=>(c.Item2==4||c.Item2==6)?0:1).Select(c=>Tuple.Create(c.Item1,c.Item2)).ToList();
    }
    // Seuil "top 10% meilleures runes" (Potential Value, meme metrique que partout ailleurs
    // dans l'appli) — une rune AU-DESSUS de ce seuil est deja excellente : on garde le
    // refinement pour une rune plus faible qui en a davantage besoin (demande Jeremy).
    double Top10PercentPotentialThreshold(){
      var scores=all.Select(r=>r.Potential).OrderByDescending(x=>x).ToList();
      if(scores.Count==0)return double.MaxValue;
      int cutoff=Math.Max(0,(int)Math.Ceiling(scores.Count*0.10)-1);
      return scores[Math.Min(scores.Count-1,cutoff)];
    }
    // Stats principales autorisees pour un slot, d'apres la config des presets (p.Main[2/4/6]
    // preferes + p.MainAccepted, tous presets confondus). Slot 1/3/5 ont une stat principale
    // fixee par le jeu (pas de config Main) donc pas de restriction ici.
    HashSet<string> AllowedMainStats(int slot){
      if(slot!=2&&slot!=4&&slot!=6)return null;
      var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach(var p in RuneEngine.Presets){HashSet<string> m;if(p.Main.TryGetValue(slot,out m))foreach(var stat in m)set.Add(stat);if(p.MainAccepted.TryGetValue(slot,out m))foreach(var stat in m)set.Add(stat);}
      return set;
    }
    // Candidats valables pour un slot+set donne (regles Jeremy) : LEGENDAIRE 6★ +12
    // (pas les violettes / pas les runes de base), SPD reelle (>0, sinon le refinement
    // ne garantit rien sur ce stat), pas de gemme active, pas de stat plate en sous-stat, pas deja dans le
    // top 10% de ses meilleures runes (Potential), et stat principale liee a celles
    // utilisees sur les presets pour ce slot (slot 1/3/5 : pas de restriction, stat
    // principale fixee par le jeu). excludeAncient : TRI REFINEMENT seulement
    // (Jeremy : antiques absentes du tri refinement, pas du tri reeval).
    IEnumerable<RuneRow> RefinementCandidates(string setName,int slot,double threshold,bool excludeAncient=false){
      var allowedMain=AllowedMainStats(slot);
      return all.Where(r=>r.Set.Equals(setName,StringComparison.OrdinalIgnoreCase)&&r.Slot==slot&&RuneEngine.IsLegendSixStarPlus12(r)&&(!excludeAncient||!r.Ancient)&&SpdBase(r)>0&&r.Potential<threshold&&!r.Subs.Any(x=>x.Gemmed)&&!r.Subs.Any(x=>x.Stat=="HP+"||x.Stat=="Atk+"||x.Stat=="Def+")&&(allowedMain==null||allowedMain.Count==0||allowedMain.Contains(r.Main)));
    }
    // Cible de refinement recommandee : parcourt les slots/sets du moins bon SPD au meilleur
    // (SpdPriorityOrder). Le premier slot/set avec au moins un candidat valable gagne ; sinon on
    // passe au suivant de la liste de priorite ("si je n'ai pas de cible bah après c'est une
    // violent en 5 etc").
    RuneRow FindRefinementTarget(out string chosenSet,out int chosenSlot){
      chosenSet=null;chosenSlot=0;
      double threshold=Top10PercentPotentialThreshold();
      foreach(var combo in SpdPriorityOrder()){
        var candidates=RefinementCandidates(combo.Item1,combo.Item2,threshold,true).ToList();
        if(candidates.Count>0){chosenSet=combo.Item1;chosenSlot=combo.Item2;return candidates.OrderBy(x=>x.Potential).First();}
      }
      return null;
    }
    // Liste complete des cibles de refinement valables, dans l'ordre de priorite (moins bon SPD
    // en premier, egalite -> slot 4/6 avant), pour le bouton TRI REFINEMENT. A l'interieur d'un
    // meme slot+set, la plus mauvaise Potential Value d'abord.
    IEnumerable<RuneRow> RefinementTargetsInPriorityOrder(bool excludeAncient=true){
      double threshold=Top10PercentPotentialThreshold();
      var result=new List<RuneRow>();
      foreach(var combo in SpdPriorityOrder())result.AddRange(RefinementCandidates(combo.Item1,combo.Item2,threshold,excludeAncient).OrderBy(x=>x.Potential));
      return result;
    }
    // Innate reevaluable : stat prefix presente et differente de SPD. Une innate SPD ne se
    // reevalue pas (perd la SPD) ; une rune sans innate n'a rien a reevaluer. L'innate ne
    // peut pas apparaitre en sous-stat, donc ce filtre est independant du pool refinement.
    static bool HasReevalableInnate(RuneRow r){
      return !string.IsNullOrEmpty(r.Innate)&&!r.Innate.Equals("Spd",StringComparison.OrdinalIgnoreCase);
    }
    // TRI REEVAL : si le compte a au moins un lock_type 1 (marqueur "Reeval"), pool inchange
    // (lock + Potential <= 10, priorite SPD). Sinon meme liste que TRI REFINEMENT, restreinte
    // aux runes avec innate non-SPD. Lock type 2 ("rune spd") n'est pas touche.
    IEnumerable<RuneRow> ReevalTargetsInPriorityOrder(IEnumerable<RuneRow> baseQuery){
      bool hasReevalLock=all.Any(r=>r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0)||RuneEngine.AutoReevalRules.Count>0;
      if(!hasReevalLock)return RefinementTargetsInPriorityOrder(false).Where(HasReevalableInnate);
      var priority=SpdPriorityOrder();
      var rank=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
      for(int i=0;i<priority.Count;i++){string key=priority[i].Item1+"|"+priority[i].Item2;if(!rank.ContainsKey(key))rank[key]=i;}
      Func<RuneRow,int> rankOf=r=>{int v;return rank.TryGetValue(r.Set+"|"+r.Slot,out v)?v:int.MaxValue;};
      return baseQuery.Where(r=>RuneEngine.MatchesAutoReeval(r)||(r.Marker.IndexOf("Reeval",StringComparison.OrdinalIgnoreCase)>=0&&r.Potential<=10&&RuneEngine.IsLegendSixStarPlus12(r))).OrderBy(rankOf).ThenBy(r=>r.Potential).ThenBy(r=>r.Obtained);
    }
    // Rapport en lecture seule, aucune modification de rune/action ici (demande explicite de
    // Jeremy : "avant de changer quoi que ce soit fait moi un classement"). Une seule ligne
    // par set+slot (le SPD MAX trouve dans ce slot pour ce set — pas la liste de toutes les
    // runes du slot, juste la meilleure), triee du SPD max le plus faible au plus fort : la
    // ligne du haut = le slot/set ou meme la meilleure rune actuelle a le moins de SPD, donc
    // le plus urgent a ameliorer via le refinement.
    void ShowSpdRanking(){
      if(ToggleOffTool(spdRankButton))return;
      // Meme regle que la recherche "<set> slot <n>" (aucune restriction de grade/niveau/
      // gemme/antique/flat) — demande explicite de Jeremy pour que ce bouton donne EXACTEMENT
      // le meme resultat que ce qu'il peut verifier lui-meme a la main via la recherche. Les
      // exclusions (gemme, antique, flat) venaient de IsRefinementEligible/IsSpdRankEligible
      // et ont chacune cache a tort la vraie meilleure rune au moins une fois.
      var combos=new List<Tuple<string,int,double,RuneRow>>();
      foreach(var setName in RefinementSetOrder){
        foreach(int slot in RefinementSlots){
          RuneRow best=null;double bestSpd=-1;
          foreach(var r in all){
            if(!r.Set.Equals(setName,StringComparison.OrdinalIgnoreCase)||r.Slot!=slot)continue;
            double v=SpdBase(r);if(best==null||v>bestSpd){best=r;bestSpd=v;}
          }
          combos.Add(Tuple.Create(setName,slot,best==null?0:bestSpd,best));
        }
      }
      // Regroupe par set (lignes du meme set consecutives) — a l'interieur d'un set,
      // slots dans l'ordre 1, 3, 4, 5, 6 (pas de slot 2 : SPD en stat principale).
      var ordered=combos.OrderBy(c=>Array.IndexOf(RefinementSetOrder,c.Item1)).ThenBy(c=>Array.IndexOf(RefinementSlots,c.Item2)).ToList();
      // Ouverture = notification consultee : avant de remettre a zero, on montre quel(s)
      // slot+set ont ete ameliores depuis la derniere fois (rune montee qui bat le record SPD),
      // avec la rune en question — puis le nouvel etat SPD devient la reference (badge a 0).
      var improvements=ComputeSpdImprovements();
      spdSeenBest=CurrentSpdBestMap();RefreshSpdRankBadge();SaveSpdSeenBest();
      if(improvements.Count>0)ShowSpdImprovements(improvements);
      var f=new Form{Text=Loc.T("spd_title"),Icon=Icon,BackColor=Bg,ForeColor=Color.White,Size=new Size(980,700),MinimumSize=new Size(720,420),StartPosition=FormStartPosition.CenterParent};
      var info=new Label{Text=Loc.T("spd_info"),AutoSize=false,Height=40,Dock=DockStyle.Top,ForeColor=Color.Silver,Font=new Font("Segoe UI",9.5f),Padding=new Padding(14,10,14,4)};
      f.Controls.Add(info);
      var grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Bg,ForeColor=Color.White,GridColor=Color.FromArgb(60,70,85),BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.CellSelect,RowTemplate={Height=36}};
      grid.DefaultCellStyle.BackColor=Panel;grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(60,90,120);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,42,58);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9.5f);
      grid.Columns.Add(new DataGridViewImageColumn{HeaderText="Set",ReadOnly=true,FillWeight=50,ImageLayout=DataGridViewImageCellLayout.Zoom});
      grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Slot",FillWeight=45});
      grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_base"),FillWeight=80});
      grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_grind"),FillWeight=90});
      grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=Loc.T("spd_subs"),FillWeight=240});
      // Rapport en lecture seule a ordre voulu (priorite croissante) — pas de tri par clic
      // d'en-tete qui casserait cet ordre (probleme deja rencontre : tri texte par defaut).
      foreach(DataGridViewColumn c in grid.Columns)c.SortMode=DataGridViewColumnSortMode.NotSortable;
      foreach(var c in ordered){
        var icon=GetSetIcon(c.Item1);
        var r=c.Item4;
        string subs=r!=null?string.Join(" | ",r.Subs.Select(x=>x.BaseDisplay)):Loc.T("spd_none");
        string grind=r==null?"0":SpdWithGrind(r).ToString("0");
        int idx=grid.Rows.Add((object)icon??DBNull.Value,"Slot "+c.Item2,c.Item3.ToString("0"),grind,subs);
        grid.Rows[idx].Cells[0].ToolTipText=c.Item1;
      }
      f.Controls.Add(grid);grid.BringToFront();
      var bottom=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Panel};f.Controls.Add(bottom);
      var close=Button(Loc.T("close"),0,10,120,Color.FromArgb(120,90,90),34);close.Click+=(s,e)=>f.Close();bottom.Controls.Add(close);
      f.Load+=(s,e)=>{close.Location=new Point(bottom.ClientSize.Width-close.Width-14,10);close.Anchor=AnchorStyles.Top|AnchorStyles.Right;};
      OpenToolFrom(spdRankButton,f,760,false);
    }
    string PriorityLabel(double v){return RuneEngine.FormatStatWeight(v);}string PriorityDisplay(double v){return RuneEngine.FormatStatWeight(v);}double PriorityValue(string s){return RuneEngine.ParseStatWeight(s,"");}double ParsePresetFactor(string text){if(string.IsNullOrWhiteSpace(text))return 1;string raw=text.Trim();bool pct=raw.EndsWith("%");if(pct)raw=raw.TrimEnd('%');double v;if(!TryDouble(raw,out v))return 1;if(pct||v>3)v=v/100.0;return Math.Max(0,Math.Min(3,v));}void ReplaceSet(HashSet<string> target,string text){target.Clear();foreach(string s in (text??"").Split(',')){string v=s.Trim();if(v.Length>0)target.Add(v);}}bool TryDouble(string s,out double v){return double.TryParse(s.Replace(',','.'),NumberStyles.Any,CultureInfo.InvariantCulture,out v);}
    void ApplySettingsAndClose(Form f,string message){SaveEngineSettings();upgradeCaps.Clear();craftPotentials.Clear();SaveLiveChanges();if(all.Count>0)RuneEngine.Calculate(all);RefreshUpgradeBadge();FillFilters();RefreshGrid();status.Text=message;f.DialogResult=DialogResult.OK;f.Close();}
    void SaveEngineSettings(){try{var lines=new List<string>();lines.Add("COEFF\t"+string.Join("\t",new[]{RuneEngine.PoidsP1,RuneEngine.PoidsP2,RuneEngine.PoidsP3,RuneEngine.BonusStatPrincipale,RuneEngine.FacteurSetAcceptable,RuneEngine.FacteurMainAcceptable,RuneEngine.SeuilApres12}.Select(x=>x.ToString(CultureInfo.InvariantCulture))));lines.Add("SKILLHIDDEN\t"+string.Join(",",hiddenSkillTargetIds.OrderBy(x=>x)));lines.Add("SKILLFODDERHIDDEN\t"+string.Join(",",hiddenSkillFodderIds.OrderBy(x=>x)));string[] stats={"HP%","Atk%","Def%","Spd","Res%","Acc%","CtR%","CtD%","HP+","Atk+","Def+"};foreach(var p in RuneEngine.Presets)lines.Add("PRESET\t"+p.Name+"\t"+string.Join(",",stats.Select(x=>PriorityLabel(p.W[x])))+"\t"+JoinOrderedNames(p.Preferred,PresetSetOrder)+"\t"+JoinOrderedNames(p.Accepted,PresetSetOrder)+"\t"+JoinOrderedNames(p.Main[2],Slot2Mains)+"\t"+JoinOrderedNames(p.Main[4],Slot4Mains)+"\t"+JoinOrderedNames(p.Main[6],Slot6Mains)+"\t"+JoinOrderedNames(p.MainAccepted[2],Slot2Mains)+"\t"+JoinOrderedNames(p.MainAccepted[4],Slot4Mains)+"\t"+JoinOrderedNames(p.MainAccepted[6],Slot6Mains)+"\t"+RuneEngine.FormatGemRanks(p));foreach(var kv in RuneEngine.AutoKeepThresholds)lines.Add("AUTOKEEP\t"+kv.Key+"\t"+string.Join(",",AutoKeepStats.Select(st=>{double v;return st+"="+(kv.Value.TryGetValue(st,out v)?v:0).ToString(CultureInfo.InvariantCulture);})));foreach(var sb in RuneEngine.SetPotentialBoost)if(Math.Abs(sb.Value)>0.0001)lines.Add("SETBOOST\t"+sb.Key+"\t"+sb.Value.ToString(CultureInfo.InvariantCulture));foreach(var sq in RuneEngine.SlotQuota)if(sq.Value>0){int bar=sq.Key.LastIndexOf('|');if(bar>0)lines.Add("SLOTQUOTA\t"+sq.Key.Substring(0,bar)+"\t"+sq.Key.Substring(bar+1)+"\t"+sq.Value.ToString(CultureInfo.InvariantCulture));}foreach(var pq in RuneEngine.PresetSlotQuota)if(pq.Value>0){int bar=pq.Key.LastIndexOf('|');int bar2=bar>0?pq.Key.LastIndexOf('|',bar-1):-1;if(bar2>0)lines.Add("PRESETQUOTA\t"+pq.Key.Substring(0,bar2)+"\t"+pq.Key.Substring(bar2+1,bar-bar2-1)+"\t"+pq.Key.Substring(bar+1)+"\t"+pq.Value.ToString(CultureInfo.InvariantCulture));}foreach(var rule in RuneEngine.AutoReevalRules)if(rule!=null&&!string.IsNullOrEmpty(rule.Innate))lines.Add("AUTOREEVAL\t"+rule.Set+"\t"+rule.Slots+"\t"+rule.Innate+"\t"+rule.Min.ToString(CultureInfo.InvariantCulture)+"\t"+(rule.Ancient?"1":"0"));lines.Add("LANG\t"+Loc.Lang);if(hammerPosSaved)lines.Add("HAMMERPOS\t"+hammerWindowPos.X+"\t"+hammerWindowPos.Y);lines.Add("NAVPIN\t"+(navPinned?"1":"0"));lines.Add("CARDMODE\t"+(runeCardMode?"1":"0"));File.WriteAllLines(SettingsSavePath,lines);}catch(Exception ex){MessageBox.Show(Loc.T("save_settings_fail",ex.Message),"Rune Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
    void LoadEngineSettings(){if(!File.Exists(SettingsSavePath))return;try{RuneEngine.SetPotentialBoost.Clear();RuneEngine.SlotQuota.Clear();RuneEngine.PresetSlotQuota.Clear();RuneEngine.AutoReevalRules.Clear();var loadedPresets=new List<Preset>();string[] stats={"HP%","Atk%","Def%","Spd","Res%","Acc%","CtR%","CtD%","HP+","Atk+","Def+"};foreach(string line in File.ReadAllLines(SettingsSavePath)){string[] x=line.Split('\t');if(x[0]=="COEFF"&&x.Length>=8){double[] v=new double[x.Length-1];bool ok=true;for(int i=0;i<v.Length;i++)ok&=TryDouble(x[i+1],out v[i]);if(ok){RuneEngine.PoidsP1=v[0];RuneEngine.PoidsP2=v[1];RuneEngine.PoidsP3=v[2];RuneEngine.BonusStatPrincipale=v[3];RuneEngine.FacteurSetAcceptable=v[4];RuneEngine.FacteurMainAcceptable=v[5];RuneEngine.SeuilApres12=v.Length>=8?v[7]:v[6];}}else if(x[0]=="SKILLHIDDEN"&&x.Length>1){foreach(string raw in x[1].Split(',')){int id;if(int.TryParse(raw,out id)&&id>0)hiddenSkillTargetIds.Add(id);}}else if(x[0]=="SKILLFODDERHIDDEN"&&x.Length>1){foreach(string raw in x[1].Split(',')){int id;if(int.TryParse(raw,out id)&&id>0)hiddenSkillFodderIds.Add(id);}}else if(x.Length>=8&&x[0]=="PRESET"){var loadedPreset=x.Length>=11?RuneEngine.MakePreset(x[1],x[2].Split(','),x[3],x[4],x[5],x[6],x[7],x[8],x[9],x[10]):RuneEngine.MakePreset(x[1],x[2].Split(','),x[3],x[4],x[5],x[6],x[7]);if(x.Length>=12)RuneEngine.ApplyGemRanks(loadedPreset,x[11]);loadedPresets.Add(loadedPreset);}else if(x[0]=="AUTOKEEP"&&x.Length>=3){Dictionary<string,double> row;if(!RuneEngine.AutoKeepThresholds.TryGetValue(x[1],out row)){row=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);RuneEngine.AutoKeepThresholds[x[1]]=row;}foreach(string pair in x[2].Split(',')){int eq=pair.IndexOf('=');if(eq<=0)continue;string statName=pair.Substring(0,eq);double v;if(TryDouble(pair.Substring(eq+1),out v))row[statName]=v;}}else if(x[0]=="SETBOOST"&&x.Length>=3){double boost;if(TryDouble(x[2],out boost))RuneEngine.SetPotentialBoost[x[1]]=boost;}else if(x[0]=="SLOTQUOTA"&&x.Length>=4){int slot,count;if(int.TryParse(x[2],out slot)&&int.TryParse(x[3],out count)&&slot>=1&&slot<=6&&count>0)RuneEngine.SlotQuota[x[1]+"|"+slot.ToString(CultureInfo.InvariantCulture)]=count;}else if(x[0]=="PRESETQUOTA"&&x.Length>=5){int slot,count;if(int.TryParse(x[3],out slot)&&int.TryParse(x[4],out count)&&slot>=1&&slot<=6&&count>0&&x[1].Length>0)RuneEngine.PresetSlotQuota[RuneEngine.PresetQuotaKey(x[1],x[2],slot)]=count;}else if(x[0]=="AUTOREEVAL"&&x.Length>=5){double min;if(!TryDouble(x[4],out min))min=0;var rule=new RuneEngine.AutoReevalRule();rule.Set=x[1]??"";rule.Slots=x[2]??"";rule.Innate=x[3]??"";rule.Min=min;if(x.Length>=6&&x[5]=="1")rule.Ancient=true;if(rule.Innate.Length>0)RuneEngine.AutoReevalRules.Add(rule);}else if(x[0]=="NAVPIN"&&x.Length>=2){navPinned=x[1]=="1";}else if(x[0]=="CARDMODE"&&x.Length>=2){runeCardMode=x[1]!="0";}else if(x[0]=="LANG"&&x.Length>=2){string l=(x[1]??"").Trim().ToLowerInvariant();if(l=="en"||l=="fr")Loc.Lang=l;}else if(x[0]=="HAMMERPOS"&&x.Length>=3){int hx,hy;if(int.TryParse(x[1],out hx)&&int.TryParse(x[2],out hy)){hammerWindowPos=new Point(hx,hy);hammerPosSaved=true;}}}if(loadedPresets.Count>0)RuneEngine.ReplacePresets(loadedPresets);}catch{}}
    void LoadRetentionSetting(){try{if(!File.Exists(RetentionSavePath))return;RuneEngine.SeuilAuto=false;RuneEngine.SeuilParSet=false;RuneEngine.SeuilFixeParSet.Clear();RuneEngine.LimiteParSet.Clear();RuneEngine.SeuilFixeParSlot.Clear();RuneEngine.LimiteParSlot.Clear();RuneEngine.AutoRiseMin.Clear();string[] lines=File.ReadAllLines(RetentionSavePath);if(lines.Length==0)return;string[] x=lines[0].Trim().Split('\t');int limit;double value;if(x.Length>=1&&x[0]=="AUTO"){RuneEngine.SeuilAuto=true;RuneEngine.SeuilVenteFixe=false;RuneEngine.SeuilParSet=true;if(x.Length>=2&&int.TryParse(x[1],out limit))RuneEngine.LimiteRunesConservees=Math.Max(10,Math.Min(10000,limit));if(x.Length>=3&&TryDouble(x[2],out value))RuneEngine.SeuilAutoBase=Math.Max(0,value);}else if(x.Length>=2&&x[0]=="FIXED"&&TryDouble(x[1],out value)){RuneEngine.SeuilVenteFixe=true;RuneEngine.ValeurSeuilVenteFixe=Math.Max(0,value);RuneEngine.SeuilApres12=RuneEngine.ValeurSeuilVenteFixe;}else if(x.Length>=2&&x[0]=="DYNAMIC"&&int.TryParse(x[1],out limit)){RuneEngine.SeuilVenteFixe=false;RuneEngine.LimiteRunesConservees=Math.Max(10,Math.Min(10000,limit));}else if(int.TryParse(lines[0].Trim(),out limit)){RuneEngine.SeuilVenteFixe=false;RuneEngine.LimiteRunesConservees=Math.Max(10,Math.Min(10000,limit));}
      int manaIdx=Array.IndexOf(x,"MANA");double margeVal;if(manaIdx>=0&&manaIdx+2<x.Length){RuneEngine.ManaSaverMode=x[manaIdx+1]=="1";if(TryDouble(x[manaIdx+2],out margeVal))RuneEngine.MargePwrUpStrict=Math.Max(0,margeVal);}
      for(int i=1;i<lines.Length;i++){string[] p=lines[i].Split('\t');if(p.Length>=2&&p[0]=="SCOPE")RuneEngine.SeuilParSet=p[1]=="SET";else if(p.Length>=5&&p[0]=="AUTOFLOOR"){int slot,n;if(int.TryParse(p[3],out slot)&&int.TryParse(p[4],out n)&&slot>=1&&slot<=6&&n>0&&p[1].Length>0)RuneEngine.AutoRiseMin[RuneEngine.PresetQuotaKey(p[1],p[2],slot)]=n;}else if(p.Length>=4&&p[0]=="AUTOFLOOR"){int slot,n;if(int.TryParse(p[2],out slot)&&int.TryParse(p[3],out n)&&slot>=1&&slot<=6&&n>0)RuneEngine.AutoRiseMin[RuneEngine.SlotThresholdKey(p[1],slot)]=n;}else if(p.Length>=4&&p[0]=="SETSLOTSCORE"){int slot;if(int.TryParse(p[2],out slot)&&slot>=1&&slot<=6&&TryDouble(p[3],out value))RuneEngine.SeuilFixeParSlot[RuneEngine.SlotThresholdKey(p[1],slot)]=Math.Max(0,value);}else if(p.Length>=4&&p[0]=="SETSLOTCOUNT"){int slot;if(int.TryParse(p[2],out slot)&&slot>=1&&slot<=6&&int.TryParse(p[3],out limit)&&limit>=0)RuneEngine.LimiteParSlot[RuneEngine.SlotThresholdKey(p[1],slot)]=limit;}else if(p.Length>=3&&p[0]=="SETSCORE"&&TryDouble(p[2],out value))RuneEngine.SeuilFixeParSet[p[1]]=Math.Max(0,value);else if(p.Length>=3&&p[0]=="SETCOUNT"&&int.TryParse(p[2],out limit)&&limit>=0)RuneEngine.LimiteParSet[p[1]]=limit;}
      foreach(var kv in RuneEngine.SeuilFixeParSet)for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(kv.Key,slot);if(!RuneEngine.SeuilFixeParSlot.ContainsKey(key))RuneEngine.SeuilFixeParSlot[key]=kv.Value;}
      foreach(var kv in RuneEngine.LimiteParSet)for(int slot=1;slot<=6;slot++){string key=RuneEngine.SlotThresholdKey(kv.Key,slot);if(!RuneEngine.LimiteParSlot.ContainsKey(key))RuneEngine.LimiteParSlot[key]=kv.Value;}}catch{}}
    void SaveRetentionSetting(){try{var lines=new List<string>();string head=RuneEngine.SeuilAuto?"AUTO\t"+RuneEngine.LimiteRunesConservees.ToString(CultureInfo.InvariantCulture)+"\t"+RuneEngine.SeuilAutoBase.ToString(CultureInfo.InvariantCulture):(RuneEngine.SeuilVenteFixe?"FIXED\t"+RuneEngine.ValeurSeuilVenteFixe.ToString(CultureInfo.InvariantCulture):"DYNAMIC\t"+RuneEngine.LimiteRunesConservees.ToString(CultureInfo.InvariantCulture));lines.Add(head+"\tMANA\t"+(RuneEngine.ManaSaverMode?"1":"0")+"\t"+RuneEngine.MargePwrUpStrict.ToString(CultureInfo.InvariantCulture));lines.Add("SCOPE\t"+(RuneEngine.SeuilAuto||RuneEngine.SeuilParSet?"SET":"ALL"));foreach(var kv in RuneEngine.SeuilFixeParSlot){int bar=kv.Key.LastIndexOf('|');if(bar>0)lines.Add("SETSLOTSCORE\t"+kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+kv.Value.ToString(CultureInfo.InvariantCulture));}foreach(var kv in RuneEngine.LimiteParSlot)if(kv.Value>=0){int bar=kv.Key.LastIndexOf('|');if(bar>0)lines.Add("SETSLOTCOUNT\t"+kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+kv.Value.ToString(CultureInfo.InvariantCulture));}foreach(var kv in RuneEngine.AutoRiseMin)if(kv.Value>0){int bar=kv.Key.LastIndexOf('|');int bar2=bar>0?kv.Key.LastIndexOf('|',bar-1):-1;if(bar2>0)lines.Add("AUTOFLOOR\t"+kv.Key.Substring(0,bar2)+"\t"+kv.Key.Substring(bar2+1,bar-bar2-1)+"\t"+kv.Key.Substring(bar+1)+"\t"+kv.Value.ToString(CultureInfo.InvariantCulture));else if(bar>0)lines.Add("AUTOFLOOR\t"+kv.Key.Substring(0,bar)+"\t"+kv.Key.Substring(bar+1)+"\t"+kv.Value.ToString(CultureInfo.InvariantCulture));}File.WriteAllLines(RetentionSavePath,lines);}catch{}}
    void BuildAncientShineEdges(Bitmap bmp){
      int w=bmp.Width,h=bmp.Height;
      shineMapW=w; shineMapH=h;
      var op=new bool[w,h]; var orange=new bool[w,h];
      int sx=0,sy=0,sn=0;
      for(int y=0;y<h;y++)
        for(int x=0;x<w;x++){
          Color c=bmp.GetPixel(x,y);
          if(c.A<40)continue;
          op[x,y]=true; sx+=x; sy+=y; sn++;
          orange[x,y]=c.R>=160&&c.R>=c.G+20&&c.B<=110;
        }
      float cx=sn>0?sx/(float)sn:w*0.5f, cy=sn>0?sy/(float)sn:h*0.46f;
      var outer=new List<Point>(); var inner=new List<Point>();
      var oAng=new List<float>(); var iAng=new List<float>();
      for(int y=1;y<h-1;y++)
        for(int x=1;x<w-1;x++){
          if(!op[x,y])continue;
          bool edge=!op[x-1,y]||!op[x+1,y]||!op[x,y-1]||!op[x,y+1];
          bool nearOrange=orange[x-1,y]||orange[x+1,y]||orange[x,y-1]||orange[x,y+1]
            ||orange[x-1,y-1]||orange[x+1,y-1]||orange[x-1,y+1]||orange[x+1,y+1];
          bool lip=!orange[x,y]&&nearOrange;
          float ang=(float)(Math.Atan2(y-cy,x-cx)*180.0/Math.PI); if(ang<0)ang+=360f;
          if(edge){outer.Add(new Point(x,y)); oAng.Add(ang);}
          else if(lip){inner.Add(new Point(x,y)); iAng.Add(ang);}
        }
      shineOuterPts=outer.ToArray(); shineOuterAng=oAng.ToArray();
      shineInnerPts=inner.ToArray(); shineInnerAng=iAng.ToArray();
    }
    static void MeasureCroquisIcons(Bitmap bmp,out RectangleF opaque,out RectangleF setIcon){
      int w=bmp.Width,h=bmp.Height;
      int ox0=w,oy0=h,ox1=-1,oy1=-1;
      var orange=new bool[w,h];
      for(int y=0;y<h;y++)
        for(int x=0;x<w;x++){
          Color c=bmp.GetPixel(x,y);
          bool glow=c.A>=40&&c.R<45&&c.G<45&&c.B<45;
          if(c.A>=40&&!glow){if(x<ox0)ox0=x;if(y<oy0)oy0=y;if(x>ox1)ox1=x;if(y>oy1)oy1=y;}
          orange[x,y]=c.A>=80&&c.R>=185&&c.R>=c.G+18&&c.B<=100&&c.R>=c.B+40;
        }
      opaque=ox1>=ox0?new RectangleF(ox0,oy0,ox1-ox0+1,oy1-oy0+1):new RectangleF(0,0,w,h);
      var seen=new bool[w,h];
      int bestN=0;
      var comps=new List<int[]>();
      int[] dx={1,-1,0,0},dy={0,0,1,-1};
      for(int y=0;y<h;y++)
        for(int x=0;x<w;x++){
          if(!orange[x,y]||seen[x,y])continue;
          int n=0,x0=x,y0=y,x1=x,y1=y;
          var st=new Stack<Point>();
          st.Push(new Point(x,y));seen[x,y]=true;
          while(st.Count>0){
            var p=st.Pop();n++;
            if(p.X<x0)x0=p.X;if(p.Y<y0)y0=p.Y;if(p.X>x1)x1=p.X;if(p.Y>y1)y1=p.Y;
            for(int k=0;k<4;k++){
              int nx=p.X+dx[k],ny=p.Y+dy[k];
              if(nx<0||ny<0||nx>=w||ny>=h||seen[nx,ny]||!orange[nx,ny])continue;
              seen[nx,ny]=true;st.Push(new Point(nx,ny));
            }
          }
          comps.Add(new[]{n,x0,y0,x1,y1});
          if(n>bestN)bestN=n;
        }
      int sx0=w,sy0=h,sx1=-1,sy1=-1;bool any=false;
      int minKeep=Math.Max(8,(int)(bestN*0.22));
      foreach(var c in comps){
        if(c[0]<minKeep)continue;
        any=true;
        if(c[1]<sx0)sx0=c[1];if(c[2]<sy0)sy0=c[2];if(c[3]>sx1)sx1=c[3];if(c[4]>sy1)sy1=c[4];
      }
      setIcon=any?new RectangleF(sx0,sy0,sx1-sx0+1,sy1-sy0+1):opaque;
    }
    static Bitmap BuildAncientPulseMask(Bitmap baked){
      int w=baked.Width,h=baked.Height,n=w*h;
      var data=baked.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      int stride=data.Stride,bytes=Math.Abs(stride)*h;var src=new byte[bytes];
      Marshal.Copy(data.Scan0,src,0,bytes);baked.UnlockBits(data);
      var stone=new bool[n];
      var glyph=new bool[n];
      for(int y=0;y<h;y++){
        int row=y*stride;
        for(int x=0;x<w;x++){
          int i=row+x*4,idx=y*w+x,a=src[i+3];
          if(a<40)continue;
          int b=src[i],g=src[i+1],r=src[i+2];
          if(r<45&&g<45&&b<45)continue;
          stone[idx]=true;
          int mx=Math.Max(r,Math.Max(g,b)),mn=Math.Min(r,Math.Min(g,b));
          if(mx-mn>=28&&mx>=90)glyph[idx]=true;
        }
      }
      var pulse=new Bitmap(w,h,PixelFormat.Format32bppArgb);
      var pd=pulse.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
      var dst=new byte[Math.Abs(pd.Stride)*h];
      for(int y=0;y<h;y++){
        int rs=y*stride,rd=y*pd.Stride;
        for(int x=0;x<w;x++){
          int idx=y*w+x;
          if(!stone[idx]||glyph[idx])continue;
          int si=rs+x*4;
          int di=rd+x*4;dst[di]=src[si];dst[di+1]=src[si+1];dst[di+2]=src[si+2];dst[di+3]=src[si+3];
        }
      }
      Marshal.Copy(dst,0,pd.Scan0,dst.Length);pulse.UnlockBits(pd);
      return pulse;
    }
    static float AncientPulseAmt(float t){
      if(t<0.22f)return t/0.22f;
      if(t<0.40f)return 1f;
      if(t<0.64f)return 1f-(t-0.40f)/0.24f;
      return 0f;
    }
    void TickAncientShine(){
      if(croquis3dGifByKey.Count==0)return;
      InvalidateVisibleAncientIcons();
    }
    void DrawAncientUnderGlow(Graphics g,Image preview,Rectangle dest){
      if(preview==null)return;
      g.SmoothingMode=SmoothingMode.None;
      g.InterpolationMode=InterpolationMode.NearestNeighbor;
      g.PixelOffsetMode=PixelOffsetMode.Half;
      const int px=1;
      using(var ia=new ImageAttributes()){
        ia.SetColorMatrix(new ColorMatrix(new float[][]{
          new float[]{0,0,0,0,0},
          new float[]{0,0,0,0,0},
          new float[]{0,0,0,0,0},
          new float[]{0,0,0,0.55f,0},
          new float[]{1,1,1,0,1}
        }));
        for(int oy=-px;oy<=px;oy++)
          for(int ox=-px;ox<=px;ox++){
            if(ox==0&&oy==0)continue;
            g.DrawImage(preview,new Rectangle(dest.X+ox,dest.Y+oy,dest.Width,dest.Height),0,0,preview.Width,preview.Height,GraphicsUnit.Pixel,ia);
          }
      }
      g.SmoothingMode=SmoothingMode.AntiAlias;
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    void DrawAncientShine(Graphics g,Image body,RectangleF dest){
      g.SmoothingMode=SmoothingMode.AntiAlias;
      float pulse=AncientPulseAmt(ancientPulseT);
      if(pulse<=0.02f||body==null)return;
      float a=0.32f*pulse;
      using(var ia=new ImageAttributes()){
        ia.SetColorMatrix(new ColorMatrix(new float[][]{
          new float[]{0.42f,0,0,0,0},
          new float[]{0,0.42f,0,0,0},
          new float[]{0,0,0.42f,0,0},
          new float[]{0,0,0,a,0},
          new float[]{0.58f,0.56f,0.50f,0,1}
        }));
        var d=Rectangle.Round(dest);
        g.DrawImage(body,d,0,0,body.Width,body.Height,GraphicsUnit.Pixel,ia);
      }
    }
    void ClosingWithSave(object sender,FormClosingEventArgs e){StopNavAutoHide();searchDebounce.Stop();ancientShineTimer.Stop();foreach(Image gif in croquis3dGifByKey.Values){try{if(ancientGifHandler!=null)ImageAnimator.StopAnimate(gif,ancientGifHandler);}catch{}}resizeDebounce.Stop();jsonPollTimer.Stop();updateCheckTimer.Stop();SaveRetentionSetting();SaveEngineSettings();SaveSpdSeenBest();SaveRuneChoiceSeen();if(!SaveStock()||!SaveLiveChanges())e.Cancel=true;}
    bool SaveStock(){try{var lines=RuneEngine.Stocks.Select(x=>(x.Ancient?"1":"0")+"\t"+x.Type+"\t"+x.Set+"\t"+x.Stat+"\t"+x.Grade+"\t"+x.Amount);File.WriteAllLines(StockSavePath,lines);return true;}catch(Exception ex){MessageBox.Show(Loc.T("save_stock_fail",ex.Message),"Rune Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);return false;}}
    void LoadSavedStock(string jsonPath){if(!File.Exists(StockSavePath))return;try{
      // Un export plus récent contient le stock réel du compte et ne doit jamais
      // être écrasé par une ancienne sauvegarde locale (notamment des zéros).
      if(File.Exists(jsonPath)&&File.GetLastWriteTimeUtc(StockSavePath)<=File.GetLastWriteTimeUtc(jsonPath))return;
      var saved=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);var extra=new List<string[]>();foreach(string line in File.ReadAllLines(StockSavePath)){string[] p=line.Split('\t');int grade,amount;if(p.Length==6&&int.TryParse(p[4],out grade)&&int.TryParse(p[5],out amount)){saved[p[0]+"|"+p[1]+"|"+p[2]+"|"+p[3]+"|"+grade]=amount;extra.Add(p);}}foreach(var x in RuneEngine.Stocks){string key=(x.Ancient?"1":"0")+"|"+x.Type+"|"+x.Set+"|"+x.Stat+"|"+x.Grade;int amount;if(saved.TryGetValue(key,out amount))x.Amount=amount;}var known=new HashSet<string>(RuneEngine.Stocks.Select(x=>(x.Ancient?"1":"0")+"|"+x.Type+"|"+x.Set+"|"+x.Stat+"|"+x.Grade),StringComparer.OrdinalIgnoreCase);foreach(var p in extra){string key=p[0]+"|"+p[1]+"|"+p[2]+"|"+p[3]+"|"+p[4];int grade,amount;if(known.Contains(key)||!int.TryParse(p[4],out grade)||!int.TryParse(p[5],out amount)||amount<=0)continue;RuneEngine.Stocks.Add(new CraftStock{Ancient=p[0]=="1",Type=p[1],Set=p[2],Stat=p[3],Grade=grade,Amount=amount});known.Add(key);}}catch(Exception ex){status.Text=Loc.L("Stock sauvegardé non chargé : ","Saved stock not loaded: ")+ex.Message;}}
    static long LastJsonLong(string line,string key){if(string.IsNullOrEmpty(line)||string.IsNullOrEmpty(key))return 0;int i=line.LastIndexOf("\""+key+"\"",StringComparison.Ordinal);if(i<0)return 0;i=line.IndexOf(':',i);if(i<0)return 0;i++;while(i<line.Length&&(line[i]==' '||line[i]=='\t'))i++;int s=i;while(i<line.Length&&line[i]>='0'&&line[i]<='9')i++;long v;return long.TryParse(line.Substring(s,i-s),NumberStyles.Integer,CultureInfo.InvariantCulture,out v)?v:0;}
    // tvalue est l'horloge du serveur. ts_val repart en arrière d'un combat à l'autre,
    // donc un vieux drop paraissait plus récent que le JSON et la rune vendue revenait.
    static long LiveEventTs(string line){long tv=LastJsonLong(line,"tvalue");return tv>0?tv:LastJsonLong(line,"ts_val");}
    // Le JSON SWEX est le compte au moment de l'export. On ne rejoue que les ventes et
    // les gains du live log strictement plus récents que ce tvalue. Un réimport ne
    // réinjecte plus une rune déjà absente du fichier.
    void LoadLiveChanges(string jsonPath,bool restoreLive){liveSavedEvents.Clear();if(!File.Exists(LiveSavePath))return;try{long snapshotTs=RuneEngine.SnapshotTs;foreach(string line in File.ReadAllLines(LiveSavePath)){if(string.IsNullOrWhiteSpace(line))continue;if(line.IndexOf("\"command\":\"HubUserLogin\"",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("\"command\":\"GuestLogin\"",StringComparison.OrdinalIgnoreCase)>=0)continue;bool worldBossOrder=line.IndexOf("\"command\":\"BattleWorldBossStart_v2\"",StringComparison.OrdinalIgnoreCase)>=0&&line.IndexOf("\"unit_id_list\"",StringComparison.OrdinalIgnoreCase)>=0;int protectedCount=RuneEngine.ApplyLiveDeckProtection(all,line);int markerCount=RuneEngine.ApplyLiveRuneMarker(all,line);long eventTs=LiveEventTs(line);bool afterSnapshot=snapshotTs>0&&eventTs>snapshotTs;bool applyInventory=afterSnapshot||(snapshotTs<=0&&restoreLive);if(!applyInventory&&!worldBossOrder){if(protectedCount>0||markerCount>0)liveSavedEvents.Add(line);continue;}string message=applyInventory?RuneEngine.ApplyLiveEvent(all,line,true):"";if(worldBossOrder||protectedCount>0||markerCount>0||message.Length>0||afterSnapshot)liveSavedEvents.Add(line);}}catch(Exception ex){status.Text=Loc.L("Changements automatiques non restaurés : ","Automatic changes not restored: ")+ex.Message;}}
    void LoadUpgradeCaps(string jsonPath){upgradeCaps.Clear();craftPotentials.Clear();try{if(File.Exists(CapsSavePath)&&File.GetLastWriteTimeUtc(CapsSavePath)>File.GetLastWriteTimeUtc(jsonPath))foreach(string line in File.ReadAllLines(CapsSavePath)){string[] p=line.Split('\t');long id;double cap;if(p.Length==2&&long.TryParse(p[0],out id)&&double.TryParse(p[1],NumberStyles.Any,CultureInfo.InvariantCulture,out cap))upgradeCaps[id]=cap;}if(File.Exists(CraftPotentialSavePath)&&File.GetLastWriteTimeUtc(CraftPotentialSavePath)>File.GetLastWriteTimeUtc(jsonPath))foreach(string line in File.ReadAllLines(CraftPotentialSavePath)){string[] p=line.Split('\t');long id;double value;if(p.Length==2&&long.TryParse(p[0],out id)&&double.TryParse(p[1],NumberStyles.Any,CultureInfo.InvariantCulture,out value))craftPotentials[id]=value;}upgradeCaps.Clear();craftPotentials.Clear();}catch(Exception ex){status.Text=Loc.L("Potential sauvegardé non restauré : ","Saved Potential not restored: ")+ex.Message;}}
    bool SaveLiveChanges(){return SaveLiveChanges(false);}
    bool SaveLiveChanges(bool quiet){try{File.WriteAllLines(LiveSavePath,liveSavedEvents);File.WriteAllLines(CapsSavePath,upgradeCaps.Select(x=>x.Key+"\t"+x.Value.ToString(CultureInfo.InvariantCulture)));File.WriteAllLines(CraftPotentialSavePath,craftPotentials.Select(x=>x.Key+"\t"+x.Value.ToString(CultureInfo.InvariantCulture)));return true;}catch(Exception ex){if(!quiet)MessageBox.Show(Loc.L("Sauvegarde des changements automatiques impossible : ","Could not save automatic changes: ")+ex.Message,"Rune Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);return false;}}
  }
}
