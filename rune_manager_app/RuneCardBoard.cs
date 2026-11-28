using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RuneManagerModern {
  public delegate void RuneCardStatPaint(Graphics g,RuneRow row,SubStat stat,Rectangle line,Font font,Color normal);
  public sealed class RuneCardBoard : Panel {
    const int CardW=268, CardH=276, Gap=8, Pad=8;
    public List<RuneRow> Rows=new List<RuneRow>();
    public Func<RuneRow,Image> IconOf;
    public Func<RuneRow,Image> FaceOf;
    public Action<RuneRow> RightPicked;
    public RuneCardStatPaint PaintStat;
    public Action<Graphics,RuneRow,Rectangle,Font> PaintRecommend;
    public Func<RuneRow,string> PresetOf;
    int selected=-1;
    long selectedId;
    int cols=1;
    readonly Font titleFont=new Font("Segoe UI Semibold",9.5f);
    readonly Font mainFont=new Font("Segoe UI Semibold",14f);
    readonly Font innateFont=new Font("Segoe UI Semibold",10f);
    readonly Font bodyFont=new Font("Segoe UI",9f);
    readonly Font statFont=new Font("Segoe UI Semibold",12f);
    readonly Font smallFont=new Font("Segoe UI",7.5f);
    readonly Font potLabelFont=new Font("Segoe UI Semibold",9.5f);
    readonly Font numFont=new Font("Segoe UI Semibold",13f);
    readonly Font pillFont=new Font("Segoe UI Semibold",8f);
    public RuneCardBoard(){
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
      UpdateStyles();
      AutoScroll=true;
      TabStop=true;
      BackColor=Color.FromArgb(7,13,22);
    }
    public void SetRows(List<RuneRow> rows){
      Rows=rows??new List<RuneRow>();
      selected=-1;
      for(int i=0;i<Rows.Count;i++)if(Rows[i]!=null&&Rows[i].Id==selectedId){selected=i;break;}
      if(selected<0)selectedId=0;
      LayoutCards();
      Invalidate();
    }
    void LayoutCards(){
      cols=Math.Max(1,(Math.Max(ClientSize.Width,CardW+Pad*2)-Pad*2+Gap)/(CardW+Gap));
      int n=Rows==null?0:Rows.Count;
      int lines=n==0?0:(n+cols-1)/cols;
      AutoScrollMinSize=new Size(0,Pad+lines*(CardH+Gap));
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);LayoutCards();}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);if(!Focused)Focus();}
    protected override void OnMouseDown(MouseEventArgs e){
      base.OnMouseDown(e);
      Focus();
      int i=Hit(e.Location);
      if(i<0||Rows==null||i>=Rows.Count)return;
      selected=i;selectedId=Rows[i].Id;Invalidate();
      if(e.Button==MouseButtons.Right&&RightPicked!=null)RightPicked(Rows[i]);
    }
    int Hit(Point p){
      if(Rows==null||Rows.Count==0)return -1;
      int x=p.X;
      int y=p.Y-AutoScrollPosition.Y;
      if(x<Pad||y<Pad)return -1;
      int col=(x-Pad)/(CardW+Gap);
      int row=(y-Pad)/(CardH+Gap);
      if(col<0||col>=cols)return -1;
      if((x-Pad)%(CardW+Gap)>=CardW)return -1;
      if((y-Pad)%(CardH+Gap)>=CardH)return -1;
      int i=row*cols+col;
      return i>=0&&i<Rows.Count?i:-1;
    }
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;
      Rectangle rc=ClientRectangle;
      g.Clear(BackColor);
      if(Rows==null||Rows.Count==0){TextRenderer.DrawText(g,Loc.T("card_empty"),bodyFont,new Rectangle(16,16,400,24),Color.Gainsboro,TextFormatFlags.Left);return;}
      g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
      for(int i=0;i<Rows.Count;i++){
        Rectangle rect=CardRect(i);
        if(!e.ClipRectangle.IntersectsWith(rect))continue;
        DrawCard(g,Rows[i],rect,i==selected);
      }
    }
    Rectangle CardRect(int i){
      int col=i%cols,row=i/cols;
      return new Rectangle(Pad+col*(CardW+Gap),Pad+row*(CardH+Gap)+AutoScrollPosition.Y,CardW,CardH);
    }
    void DrawCard(Graphics g,RuneRow r,Rectangle box,bool on){
      if(r==null)return;
      bool sell=r.Action=="Sell";
      using(var bg=new SolidBrush(sell?Color.FromArgb(82,20,22):Color.FromArgb(43,33,24)))g.FillRectangle(bg,box);
      Color edge=on?Color.FromArgb(255,224,138):sell?Color.FromArgb(176,64,68):Color.FromArgb(198,161,90);
      using(var pen=new Pen(edge,on?2f:1f))g.DrawRectangle(pen,box.X,box.Y,box.Width-1,box.Height-1);
      string title=r.Set+" Rune ("+r.Slot+")";
      if(r.Ancient)title+=" "+Loc.T("rune_ancient");
      TextRenderer.DrawText(g,title,titleFont,new Rectangle(box.X+8,box.Y+6,box.Width-96,20),Color.FromArgb(238,122,216),TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
      int paintGrade=r.Level>=12&&r.Grade==4?5:r.Grade;
      string pill=Loc.Quality(paintGrade);
      Color pillBg=paintGrade>=5?Color.FromArgb(92,62,18):paintGrade==4?Color.FromArgb(72,42,92):paintGrade==3?Color.FromArgb(24,58,110):Color.FromArgb(28,72,42);
      Color pillFg=paintGrade>=5?Color.FromArgb(255,214,130):paintGrade==4?Color.FromArgb(230,190,255):Color.White;
      var pillBox=new Rectangle(box.Right-86,box.Y+7,78,18);
      using(var b=new SolidBrush(pillBg))g.FillRectangle(b,pillBox);
      TextRenderer.DrawText(g,pill,pillFont,pillBox,pillFg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
      var iconBox=new Rectangle(box.X+6,box.Y+22,76,82);
      Image icon=IconOf==null?null:IconOf(r);
      Rectangle drawn=iconBox;
      if(icon!=null){
        drawn=FitImage(icon,iconBox);
        var old=g.InterpolationMode;
        var oldOff=g.PixelOffsetMode;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.DrawImage(icon,drawn);
        g.InterpolationMode=old;
        g.PixelOffsetMode=oldOff;
      }
      Image face=FaceOf==null?null:FaceOf(r);
      if(face!=null){
        const int fs=32;
        var fr=new Rectangle(drawn.X-1,drawn.Bottom-fs,fs,fs);
        g.DrawImage(face,fr);
        using(var pen=new Pen(Color.White,1.4f))g.DrawRectangle(pen,fr);
      }
      string lv="+"+r.Level;
      var lvBox=new Rectangle(drawn.Right-36,drawn.Bottom-22,36,20);
      TextRenderer.DrawText(g,lv,statFont,new Rectangle(lvBox.X+1,lvBox.Y+1,lvBox.Width,lvBox.Height),Color.FromArgb(180,0,0,0),TextFormatFlags.Right|TextFormatFlags.Bottom|TextFormatFlags.NoPadding);
      TextRenderer.DrawText(g,lv,statFont,lvBox,Color.White,TextFormatFlags.Right|TextFormatFlags.Bottom|TextFormatFlags.NoPadding);
      TextRenderer.DrawText(g,r.MainDisplay,mainFont,new Rectangle(box.X+86,box.Y+26,box.Width-96,24),Color.FromArgb(255,176,214),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
      string pot=r.Potential.ToString("0.000");
      string potLabel=Loc.T("card_potential");
      var measure=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
      int numW=TextRenderer.MeasureText(g,pot,numFont,new Size(int.MaxValue,22),measure).Width;
      int labW=TextRenderer.MeasureText(g,potLabel,potLabelFont,new Size(int.MaxValue,18),measure).Width;
      int blockW=Math.Max(numW,labW);
      int right=box.Right-8;
      int left=right-blockW;
      int innateW=Math.Max(36,left-(box.X+86)-8);
      if(r.Innate!=null&&r.Innate.Length>0)TextRenderer.DrawText(g,StatLine(r.Innate,r.InnateValue),innateFont,new Rectangle(box.X+86,box.Y+54,innateW,22),Color.FromArgb(236,220,190),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
      var numRect=new Rectangle(left,box.Y+50,blockW,22);
      var labRect=new Rectangle(left,numRect.Bottom-1,blockW,18);
      var rightFlags=measure|TextFormatFlags.Right;
      TextRenderer.DrawText(g,pot,numFont,numRect,Color.FromArgb(255,236,196),rightFlags|TextFormatFlags.Bottom);
      TextRenderer.DrawText(g,potLabel,potLabelFont,labRect,Color.FromArgb(210,190,160),rightFlags|TextFormatFlags.Top);
      string preset=PresetOf!=null?PresetOf(r):(r.BestBuild??"");
      if(preset!=null&&preset.Length>0)TextRenderer.DrawText(g,preset,titleFont,new Rectangle(left,labRect.Bottom,blockW,16),Color.FromArgb(255,214,140),rightFlags|TextFormatFlags.Top|TextFormatFlags.EndEllipsis);
      int sy=box.Y+116;
      const int lineH=24;
      int shown=0;
      Color statColor=Color.FromArgb(236,228,210);
      if(r.Subs!=null)for(int i=0;i<r.Subs.Count&&shown<4;i++){
        var line=new Rectangle(box.X+10,sy,box.Width-20,lineH);
        if(PaintStat!=null)PaintStat(g,r,r.Subs[i],line,statFont,statColor);
        else TextRenderer.DrawText(g,r.Subs[i].BaseDisplay,statFont,line,statColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        sy+=lineH;shown++;
      }
      string bonus=SetBonus(r.Set);
      if(PaintRecommend!=null&&r.Recommendation!=null&&r.Recommendation.Length>0)PaintRecommend(g,r,new Rectangle(box.X+10,box.Bottom-56,box.Width-20,26),statFont);
      if(bonus.Length>0)TextRenderer.DrawText(g,bonus,bodyFont,new Rectangle(box.X+10,box.Bottom-24,150,18),Color.FromArgb(150,210,90),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
      Color act=r.Action=="Sell"?Color.FromArgb(255,120,120):r.Action=="Keep"?Color.FromArgb(255,214,120):Color.FromArgb(130,230,160);
      TextRenderer.DrawText(g,r.Action??"",titleFont,new Rectangle(box.Right-90,box.Bottom-24,80,18),act,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
    static void DrawStatText(Graphics g,string text,Font font,Color color,float x,int y,int h){
      using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
        fmt.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
        fmt.Alignment=StringAlignment.Near;
        fmt.LineAlignment=StringAlignment.Center;
        using(var br=new SolidBrush(color))g.DrawString(text,font,br,x,y+h/2f,fmt);
      }
    }
    static Rectangle FitImage(Image img,Rectangle box){
      float scale=Math.Min((float)box.Width/Math.Max(1,img.Width),(float)box.Height/Math.Max(1,img.Height));
      int dw=Math.Max(1,(int)Math.Round(img.Width*scale));
      int dh=Math.Max(1,(int)Math.Round(img.Height*scale));
      return new Rectangle(box.X+(box.Width-dw)/2,box.Y+(box.Height-dh)/2,dw,dh);
    }
    static string StatLine(string stat,double value){string n=stat=="Atk%"||stat=="Atk+"?"Atk":stat=="Def%"||stat=="Def+"?"Def":stat=="HP%"||stat=="HP+"?"HP":stat;return n+" +"+value.ToString("0")+(stat.EndsWith("%")?"%":"");}
    static string SetBonus(string set){
      switch(set){
        case "Energy": return "2 Set : HP +15%";
        case "Guard": return "2 Set : DEF +15%";
        case "Swift": return "4 Set : SPD +25%";
        case "Blade": return "2 Set : CRI +12%";
        case "Rage": return "4 Set : CD +40%";
        case "Focus": return "2 Set : ACC +20%";
        case "Endure": return "2 Set : RES +20%";
        case "Fatal": return "4 Set : ATK +35%";
        case "Despair": return "4 Set : Stun +25%";
        case "Vampire": return "4 Set : Drain +35%";
        case "Violent": return "4 Set : Tour +22%";
        case "Nemesis": return "2 Set : ATB";
        case "Will": return "2 Set : Immunity";
        case "Shield": return "2 Set : Shield 15%";
        case "Revenge": return "2 Set : Counter 15%";
        case "Destroy": return "2 Set : Destroy";
        case "Fight": return "2 Set : ATK +8%";
        case "Determination": return "2 Set : DEF +8%";
        case "Enhance": return "2 Set : HP +8%";
        case "Accuracy": return "2 Set : ACC +10%";
        case "Tolerance": return "2 Set : RES +10%";
        case "Seal": return "2 Set : Seal";
        default: return "";
      }
    }
    protected override void Dispose(bool disposing){
      if(disposing){titleFont.Dispose();mainFont.Dispose();innateFont.Dispose();bodyFont.Dispose();statFont.Dispose();smallFont.Dispose();potLabelFont.Dispose();numFont.Dispose();pillFont.Dispose();}
      base.Dispose(disposing);
    }
  }
}
