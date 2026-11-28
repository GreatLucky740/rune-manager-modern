using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RuneManagerModern {
  sealed class TourStep {
    public Control Target;
    public string TitleKey;
    public string BodyKey;
    public int Scene;
    public int HoleMode;
  }

  sealed class TourOverlay : Control {
    public event EventHandler PrevClicked;
    public event EventHandler NextClicked;
    public event EventHandler CloseClicked;
    readonly Button prev, nextBtn, closeBtn;
    readonly Font titleFont, bodyFont, sceneFont, stepFont;
    string titleText="", bodyText="";
    int scene, index, count;
    Rectangle hole, card, sceneBox, bodyBox;
    Point arrowFrom, arrowTo;
    bool hasArrow;
    static readonly Color Cyan=Color.FromArgb(20,184,210);
    static readonly Color CardBg=Color.FromArgb(10,18,30);
    static readonly Color Gold=Color.FromArgb(255,196,60);

    public TourOverlay(){
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
      titleFont=new Font("Segoe UI Semibold",15f);
      bodyFont=new Font("Segoe UI",11f);
      sceneFont=new Font("Segoe UI Semibold",10f);
      stepFont=new Font("Segoe UI",9f);
      prev=MakeBtn();
      nextBtn=MakeBtn();
      closeBtn=MakeBtn();
      prev.Click+=(s,e)=>Raise(PrevClicked);
      nextBtn.Click+=(s,e)=>Raise(NextClicked);
      closeBtn.Click+=(s,e)=>Raise(CloseClicked);
      Controls.Add(prev);
      Controls.Add(nextBtn);
      Controls.Add(closeBtn);
      Region=new Region(Rectangle.Empty);
    }
    static Button MakeBtn(){
      var b=new Button{FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(18,56,74),Font=new Font("Segoe UI Semibold",9.5f),Cursor=Cursors.Hand,UseMnemonic=false};
      b.FlatAppearance.BorderSize=1;
      b.FlatAppearance.BorderColor=Cyan;
      return b;
    }
    static void Raise(EventHandler handler){if(handler!=null)handler(null,EventArgs.Empty);}
    public void ShowStep(string title,string body,int sceneId,Rectangle holeRect,int stepIndex,int stepCount){
      titleText=title??"";
      bodyText=body??"";
      scene=sceneId;
      hole=holeRect;
      index=stepIndex;
      count=stepCount;
      prev.Text=Loc.T("tutorial_prev");
      nextBtn.Text=stepIndex>=stepCount-1?Loc.T("tutorial_done"):Loc.T("tutorial_next");
      closeBtn.Text=Loc.T("tutorial_close");
      prev.Enabled=stepIndex>0;
      Place();
      Invalidate();
    }
    void Place(){
      int cw=scene>0?540:420;
      int sceneH=SceneHeight();
      Size measured=TextRenderer.MeasureText(bodyText,bodyFont,new Size(cw-36,400),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
      int ch=18+36+sceneH+(sceneH>0?8:0)+measured.Height+18+46;
      int maxH=Math.Max(220,Height-16);
      if(ch>maxH)ch=maxH;
      if(cw>Width-16)cw=Math.Max(280,Width-16);
      Rectangle spot=hole;
      if(spot.Width>0)spot.Intersect(ClientRectangle);
      if(spot.Width<8||spot.Height<8)spot=Rectangle.Empty;
      hole=spot;
      int x,y;
      if(spot.IsEmpty){
        x=Math.Max(8,(Width-cw)/2);
        y=Math.Max(8,(Height-ch)/2);
      }else{
        x=spot.Right+22;
        y=spot.Top;
        if(x+cw>Width-8)x=spot.Left-cw-22;
        if(x<8){x=Math.Max(8,(Width-cw)/2);y=spot.Bottom+18;}
        if(y+ch>Height-8)y=spot.Top-ch-16;
        if(y<8)y=8;
        if(x+cw>Width-8)x=Math.Max(8,Width-cw-8);
      }
      card=new Rectangle(x,y,cw,ch);
      int top=card.Top+16;
      sceneBox=new Rectangle(card.Left+16,top+34,card.Width-32,sceneH);
      int bodyTop=sceneH>0?sceneBox.Bottom+8:top+34;
      bodyBox=new Rectangle(card.Left+18,bodyTop,card.Width-36,Math.Max(24,card.Bottom-52-bodyTop));
      int by=card.Bottom-40;
      closeBtn.SetBounds(card.Right-108,by,96,30);
      nextBtn.SetBounds(closeBtn.Left-104,by,96,30);
      prev.SetBounds(nextBtn.Left-104,by,96,30);
      hasArrow=!spot.IsEmpty;
      if(hasArrow){
        Point target=new Point(spot.Left+spot.Width/2,spot.Top+spot.Height/2);
        if(card.Right<=spot.Left)arrowFrom=new Point(card.Right,card.Top+46);
        else if(card.Left>=spot.Right)arrowFrom=new Point(card.Left,card.Top+46);
        else if(card.Bottom<=spot.Top)arrowFrom=new Point(card.Left+card.Width/2,card.Bottom);
        else arrowFrom=new Point(card.Left+card.Width/2,card.Top);
        arrowTo=StopAtHole(arrowFrom,target,spot);
      }
      ApplyClip();
    }
    void ApplyClip(){
      using(var path=new GraphicsPath()){
        Rectangle board=card;
        board.Inflate(6,6);
        path.AddRectangle(board);
        if(hole.Width>0){
          int m=4;
          Rectangle outer=hole;
          outer.Inflate(m,m);
          path.AddRectangle(new Rectangle(outer.Left,outer.Top,Math.Max(1,outer.Width),m));
          path.AddRectangle(new Rectangle(outer.Left,outer.Bottom-m,Math.Max(1,outer.Width),m));
          path.AddRectangle(new Rectangle(outer.Left,outer.Top,m,Math.Max(1,outer.Height)));
          path.AddRectangle(new Rectangle(outer.Right-m,outer.Top,m,Math.Max(1,outer.Height)));
        }
        if(hasArrow){
          AddThickLine(path,arrowFrom,arrowTo,8);
          path.AddEllipse(arrowTo.X-14,arrowTo.Y-14,28,28);
          path.AddEllipse(arrowFrom.X-10,arrowFrom.Y-10,20,20);
        }
        Region old=Region;
        Region=new Region(path);
        if(old!=null)old.Dispose();
      }
    }
    static void AddThickLine(GraphicsPath path,Point a,Point b,int width){
      float dx=b.X-a.X, dy=b.Y-a.Y;
      float len=(float)Math.Sqrt(dx*dx+dy*dy);
      if(len<1f)return;
      float px=-dy/len*width, py=dx/len*width;
      path.AddPolygon(new Point[]{
        new Point((int)(a.X+px),(int)(a.Y+py)),
        new Point((int)(b.X+px),(int)(b.Y+py)),
        new Point((int)(b.X-px),(int)(b.Y-py)),
        new Point((int)(a.X-px),(int)(a.Y-py))
      });
    }
    static Point StopAtHole(Point from,Point to,Rectangle spot){
      if(from.X<=spot.Left)return new Point(spot.Left,Clamp(from.Y,spot.Top+8,spot.Bottom-8));
      if(from.X>=spot.Right)return new Point(spot.Right,Clamp(from.Y,spot.Top+8,spot.Bottom-8));
      if(from.Y>=spot.Bottom)return new Point(Clamp(from.X,spot.Left+8,spot.Right-8),spot.Bottom);
      return new Point(Clamp(to.X,spot.Left+8,spot.Right-8),spot.Top);
    }
    static int Clamp(int v,int a,int b){if(b<a)return a;if(v<a)return a;if(v>b)return b;return v;}
    int SceneHeight(){if(scene==1||scene==2)return 132;if(scene==3)return 92;if(scene==4)return 118;if(scene==5)return 74;return 0;}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
      Graphics g=e.Graphics;
      g.SmoothingMode=SmoothingMode.AntiAlias;
      if(hole.Width>0){
        using(var pen=new Pen(Gold,2f))g.DrawRectangle(pen,hole);
      }
      if(hasArrow){
        using(var pen=new Pen(Gold,3f)){
          pen.CustomEndCap=new AdjustableArrowCap(6,8);
          g.DrawLine(pen,arrowFrom,arrowTo);
        }
      }
      using(var bg=new SolidBrush(CardBg))g.FillRectangle(bg,card);
      using(var pen=new Pen(Cyan,1.5f))g.DrawRectangle(pen,card);
      TextRenderer.DrawText(g,titleText,titleFont,new Rectangle(card.Left+16,card.Top+12,card.Width-32,30),Gold,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
      if(scene>0)DrawScene(g,sceneBox,scene);
      TextRenderer.DrawText(g,bodyText,bodyFont,bodyBox,Color.White,TextFormatFlags.Left|TextFormatFlags.Top|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
      string step=Loc.T("tutorial_step",index+1,count);
      TextRenderer.DrawText(g,step,stepFont,new Rectangle(card.Left+16,card.Bottom-38,Math.Max(40,prev.Left-card.Left-20),28),Color.FromArgb(160,186,200),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
    void DrawScene(Graphics g,Rectangle r,int id){
      if(id==1)DrawChecks(g,r,true);
      else if(id==2)DrawChecks(g,r,false);
      else if(id==3)DrawFlow(g,r);
      else if(id==4)DrawHammer(g,r);
      else if(id==5)DrawLegend(g,r);
    }
    void DrawChecks(Graphics g,Rectangle r,bool plugins){
      using(var panel=new SolidBrush(Color.FromArgb(16,28,42)))g.FillRectangle(panel,r);
      using(var edge=new Pen(Color.FromArgb(40,70,90)))g.DrawRectangle(edge,r);
      string head=plugins?"SWEX   ·   Plugins":"SWEX   ·   FullLogger";
      TextRenderer.DrawText(g,head,sceneFont,new Rectangle(r.Left+12,r.Top+8,r.Width-20,22),Cyan,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
      if(plugins){
        DrawRow(g,r.Left+16,r.Top+40,true,"ProfileExport","JSON");
        DrawRow(g,r.Left+16,r.Top+84,true,"FullLogger","full_log.txt");
      }else{
        DrawRow(g,r.Left+16,r.Top+40,false,"Delete log file before quitting app",Loc.En?"leave empty":"laisse vide");
        DrawRow(g,r.Left+16,r.Top+84,true,"Merge sealed monster storage",Loc.En?"check":"coche");
      }
    }
    void DrawRow(Graphics g,int x,int y,bool on,string label,string note){
      var box=new Rectangle(x,y,16,16);
      using(var pen=new Pen(on?Color.FromArgb(30,235,155):Color.FromArgb(255,120,120),2f)){
        g.DrawRectangle(pen,box);
        if(on){
          g.DrawLine(pen,x+3,y+8,x+7,y+12);
          g.DrawLine(pen,x+7,y+12,x+13,y+4);
        }
      }
      TextRenderer.DrawText(g,label,sceneFont,new Rectangle(x+24,y-2,250,20),Color.White,TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
      int ax=x+280, ay=y+8;
      using(var pen=new Pen(Gold,2f)){
        pen.CustomEndCap=new AdjustableArrowCap(4,6);
        g.DrawLine(pen,ax,ay,ax+36,ay);
      }
      TextRenderer.DrawText(g,note,sceneFont,new Rectangle(ax+42,y-2,120,20),Gold,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
    }
    void DrawFlow(Graphics g,Rectangle r){
      string[] names=Loc.En?new[]{"Game","SWEX","full_log.txt","Rune Manager"}:new[]{"Jeu","SWEX","full_log.txt","Rune Manager"};
      int w=108,h=36,gap=28;
      int total=names.Length*w+(names.Length-1)*gap;
      int x=r.Left+Math.Max(8,(r.Width-total)/2);
      int y=r.Top+(r.Height-h)/2;
      for(int i=0;i<names.Length;i++){
        var box=new Rectangle(x,y,w,h);
        using(var bg=new SolidBrush(Color.FromArgb(16,40,52)))g.FillRectangle(bg,box);
        using(var pen=new Pen(Cyan,1.5f))g.DrawRectangle(pen,box);
        TextRenderer.DrawText(g,names[i],sceneFont,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        if(i<names.Length-1){
          using(var pen=new Pen(Gold,2.5f)){
            pen.CustomEndCap=new AdjustableArrowCap(4,6);
            g.DrawLine(pen,box.Right+4,y+h/2,box.Right+gap-4,y+h/2);
          }
        }
        x+=w+gap;
      }
    }
    void DrawHammer(Graphics g,Rectangle r){
      int y=r.Top+16;
      var menu=new Rectangle(r.Left+16,y,28,r.Height-28);
      var panel=new Rectangle(menu.Right+8,y,150,r.Height-28);
      var page=new Rectangle(panel.Right+16,y,r.Right-panel.Right-32,r.Height-28);
      using(var bg=new SolidBrush(Color.FromArgb(14,22,34)))g.FillRectangle(bg,menu);
      using(var bg=new SolidBrush(Color.FromArgb(18,48,58)))g.FillRectangle(bg,panel);
      using(var bg=new SolidBrush(Color.FromArgb(15,25,39)))g.FillRectangle(bg,page);
      using(var pen=new Pen(Cyan,1.5f)){g.DrawRectangle(pen,menu);g.DrawRectangle(pen,panel);g.DrawRectangle(pen,page);}
      TextRenderer.DrawText(g,Loc.En?"menu":"menu",stepFont,menu,Cyan,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
      TextRenderer.DrawText(g,Loc.En?"hammer":"marteau",sceneFont,panel,Gold,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
      TextRenderer.DrawText(g,Loc.En?"list stays put":"liste en place",sceneFont,page,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
      using(var pen=new Pen(Gold,2.5f)){
        pen.CustomEndCap=new AdjustableArrowCap(4,6);
        g.DrawLine(pen,menu.Right-2,menu.Top+18,panel.Left+8,panel.Top+18);
      }
    }
    void DrawLegend(Graphics g,Rectangle r){
      DrawSwatch(g,new Rectangle(r.Left,r.Top+8,18,18),Color.FromArgb(82,20,22),Loc.En?"Sell":"Vente");
      DrawSwatch(g,new Rectangle(r.Left,r.Top+40,18,18),Color.FromArgb(16,92,58),Loc.En?"Keep / power up":"Keep / power-up");
    }
    void DrawSwatch(Graphics g,Rectangle box,Color color,string label){
      using(var bg=new SolidBrush(color))g.FillRectangle(bg,box);
      using(var pen=new Pen(Gold,2f)){
        pen.CustomEndCap=new AdjustableArrowCap(4,5);
        g.DrawLine(pen,box.Right+6,box.Top+box.Height/2,box.Right+34,box.Top+box.Height/2);
      }
      TextRenderer.DrawText(g,label,sceneFont,new Rectangle(box.Right+40,box.Top-2,220,22),Color.White,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
    }
    protected override void Dispose(bool disposing){
      if(disposing){titleFont.Dispose();bodyFont.Dispose();sceneFont.Dispose();stepFont.Dispose();}
      base.Dispose(disposing);
    }
  }

  sealed partial class MainForm {
    TourOverlay tourOverlay;
    List<TourStep> tourSteps;
    int tourIndex;
    bool tourBusy;
    bool tourLockNav;
    bool tourHideNav;

    void FrontTour(){if(tourOverlay!=null&&!tourOverlay.IsDisposed&&tourOverlay.Visible)tourOverlay.BringToFront();}
    void ShowTutorial(){
      tourLockNav=true;
      navOpen=true;
      ApplyNavChrome();
      tourSteps=BuildTour();
      tourIndex=0;
      if(tourOverlay==null||tourOverlay.IsDisposed){
        tourOverlay=new TourOverlay();
        tourOverlay.PrevClicked+=(s,e)=>TourPrev();
        tourOverlay.NextClicked+=(s,e)=>TourNext();
        tourOverlay.CloseClicked+=(s,e)=>CloseTutorial();
        tourOverlay.Resize+=(s,e)=>ShowTourStep();
        Controls.Add(tourOverlay);
      }
      tourOverlay.Visible=true;
      tourOverlay.BringToFront();
      ShowTourStep();
    }
    void CloseTutorial(){tourLockNav=false;tourHideNav=false;ApplyNavChrome();if(tourOverlay!=null&&!tourOverlay.IsDisposed)tourOverlay.Visible=false;}
    void TourPrev(){if(tourIndex<=0)return;tourIndex--;ShowTourStep();}
    void TourNext(){if(tourSteps==null)return;if(tourIndex>=tourSteps.Count-1){CloseTutorial();return;}tourIndex++;ShowTourStep();}
    void RefreshOpenTour(){if(tourOverlay!=null&&tourOverlay.Visible)ShowTourStep();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
      if(tourOverlay!=null&&tourOverlay.Visible){
        if(keyData==Keys.Escape){CloseTutorial();return true;}
        if(keyData==Keys.Right){TourNext();return true;}
        if(keyData==Keys.Left){TourPrev();return true;}
      }
      return base.ProcessCmdKey(ref msg,keyData);
    }
    void ShowTourStep(){
      if(tourBusy||tourOverlay==null||tourOverlay.IsDisposed||!tourOverlay.Visible||tourSteps==null||tourSteps.Count==0)return;
      if(tourIndex<0)tourIndex=0;
      if(tourIndex>=tourSteps.Count)tourIndex=tourSteps.Count-1;
      tourBusy=true;
      try{
        TourStep step=tourSteps[tourIndex];
        tourLockNav=true;
        tourHideNav=step.TitleKey=="tut_menu_title";
        navOpen=!tourHideNav;
        if(tourHideNav){if(navShowTimer!=null)navShowTimer.Stop();if(navHideTimer!=null)navHideTimer.Stop();}
        ApplyNavChrome();
        if(tourHideNav)PerformLayout();
        if(NeedsRuneList(step.Target))ShowRuneList();
        ScrollTourTarget(step.Target);
        if(tourOverlay.Bounds!=ClientRectangle)tourOverlay.Bounds=ClientRectangle;
        tourOverlay.ShowStep(Loc.T(step.TitleKey),Loc.T(step.BodyKey),step.Scene,TourHole(step),tourIndex,tourSteps.Count);
        tourOverlay.BringToFront();
      }finally{tourBusy=false;}
    }
    bool NeedsRuneList(Control target){
      return target==grid||target==search||target==set||target==slot||target==action||target==build||target==runeType||target==counters||target==cardModeButton||target==status||target==filterBar;
    }
    void ScrollTourTarget(Control target){
      Control p=target==null?null:target.Parent;
      while(p!=null){
        var scroll=p as ScrollableControl;
        if(scroll!=null&&scroll.AutoScroll)scroll.ScrollControlIntoView(target);
        p=p.Parent;
      }
    }
    Rectangle TourHole(TourStep step){
      Control t=step.Target;
      if(t==null||t.IsDisposed)return Rectangle.Empty;
      for(Control p=t;p!=null;p=p.Parent)if(!p.Visible)return Rectangle.Empty;
      Rectangle hole;
      try{hole=tourOverlay.RectangleToClient(t.RectangleToScreen(t.ClientRectangle));}
      catch{return Rectangle.Empty;}
      if(step.HoleMode==1)hole.Height=Math.Min(52,hole.Height);
      hole.Inflate(6,6);
      return hole;
    }
    List<TourStep> BuildTour(){
      var list=new List<TourStep>();
      AddTour(list,null,"tut_live_title","tut_live_body",1,0);
      AddTour(list,null,"tut_log_title","tut_log_body",2,0);
      AddTour(list,null,"tut_play_title","tut_play_body",3,0);
      AddTour(list,status,"tut_status_title","tut_status_body",0,0);
      AddTour(list,importButton,"tut_import_title","tut_import_body",0,0);
      AddTour(list,navRail,"tut_menu_title","tut_menu_body",0,0);
      AddTour(list,navPinButton,"tut_pin_title","tut_pin_body",0,0);
      AddTour(list,langCombo,"tut_lang_title","tut_lang_body",0,0);
      AddTour(list,potButton,"tut_pot_title","tut_pot_body",0,0);
      AddTour(list,obtButton,"tut_obt_title","tut_obt_body",0,0);
      AddTour(list,improveButton,"tut_up_title","tut_up_body",0,0);
      AddTour(list,reevalButton,"tut_reeval_title","tut_reeval_body",0,0);
      AddTour(list,refinementButton,"tut_ref_title","tut_ref_body",0,0);
      AddTour(list,presetButton,"tut_preset_title","tut_preset_body",0,0);
      AddTour(list,coefficientButton,"tut_coef_title","tut_coef_body",0,0);
      AddTour(list,autoKeepButton,"tut_keep_title","tut_keep_body",0,0);
      AddTour(list,quotaButton,"tut_quota_title","tut_quota_body",0,0);
      AddTour(list,spdRankButton,"tut_spd_title","tut_spd_body",0,0);
      AddTour(list,moyButton,"tut_moy_title","tut_moy_body",0,0);
      AddTour(list,skillButton,"tut_skill_title","tut_skill_body",0,0);
      AddTour(list,rtaButton,"tut_rta_title","tut_rta_body",0,0);
      AddTour(list,pvpButton,"tut_pvp_title","tut_pvp_body",0,0);
      AddTour(list,cairosButton,"tut_cairos_title","tut_cairos_body",0,0);
      AddTour(list,codesButton,"tut_codes_title","tut_codes_body",0,0);
      AddTour(list,retentionButton,"tut_seuil_title","tut_seuil_body",0,0);
      AddTour(list,search,"tut_search_title","tut_search_body",0,0);
      AddTour(list,set,"tut_set_title","tut_set_body",0,0);
      AddTour(list,slot,"tut_slot_title","tut_slot_body",0,0);
      AddTour(list,action,"tut_action_title","tut_action_body",0,0);
      AddTour(list,build,"tut_build_title","tut_build_body",0,0);
      AddTour(list,runeType,"tut_type_title","tut_type_body",0,0);
      AddTour(list,counters,"tut_count_title","tut_count_body",0,0);
      AddTour(list,cardModeButton,"tut_card_title","tut_card_body",0,0);
      AddTour(list,grid,"tut_grid_title","tut_grid_body",5,1);
      AddTour(list,paypalButton,"tut_pay_title","tut_pay_body",0,0);
      AddTour(list,discordButton,"tut_disc_title","tut_disc_body",0,0);
      AddTour(list,twitchButton,"tut_twitch_title","tut_twitch_body",0,0);
      AddTour(list,updateButton,"tut_update_title","tut_update_body",0,0);
      AddTour(list,versionLabel,"tut_ver_title","tut_ver_body",0,0);
      AddTour(list,null,"tut_hammer_title","tut_hammer_body",4,0);
      return list;
    }
    static void AddTour(List<TourStep> list,Control target,string title,string body,int scene,int hole){
      if(target==null&&scene==0)return;
      var step=new TourStep();
      step.Target=target;
      step.TitleKey=title;
      step.BodyKey=body;
      step.Scene=scene;
      step.HoleMode=hole;
      list.Add(step);
    }
  }
}
