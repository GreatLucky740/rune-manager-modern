using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Petits outils de dessin arrondi pour le style des boutons du menu.
  static class Theme {
    public static GraphicsPath Round(Rectangle r,int rad){
      var p=new GraphicsPath();int d=Math.Max(1,Math.Min(rad*2,Math.Min(r.Width,r.Height)));
      p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Fill(Graphics g,Rectangle r,int rad,Color c){using(var p=Round(r,rad))using(var b=new SolidBrush(c))g.FillPath(b,p);}
    public static void Stroke(Graphics g,Rectangle r,int rad,Color c,float w){using(var p=Round(r,rad))using(var pen=new Pen(c,w))g.DrawPath(pen,p);}
  }

  sealed partial class MainForm {
    // Boutons du menu en cartes arrondies : meme bouton qu'avant (clic, badges, selection),
    // seul le dessin change. Bouton actif surligne avec un petit indicateur cyan a gauche.
    void PaintModernNavItem(Button b,PaintEventArgs e){
      var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
      Color parentBg=b.Parent!=null?b.Parent.BackColor:NavBg;
      g.Clear(parentBg);
      bool selected=b==currentToolButton||(artifactMode?b==artSelectedButton&&currentToolButton==null:b==ViewModeButton());
      bool hover=b.ClientRectangle.Contains(b.PointToClient(Cursor.Position));
      bool pressed=hover&&(Control.MouseButtons&MouseButtons.Left)!=0;
      Color accent=b.FlatAppearance.BorderColor;if(accent.IsEmpty||accent.A==0)accent=Cyan;
      bool alert=accent.ToArgb()==RedAlertBorder.ToArgb();
      var card=new Rectangle(2,2,b.Width-5,b.Height-5);
      Color fill=selected||pressed?NavActive:hover?NavHover:NavIdle;
      Theme.Fill(g,card,10,fill);
      Color edge=alert?RedAlertBorder:selected?Color.FromArgb(150,Cyan):Color.FromArgb(30,42,58);
      Theme.Stroke(g,card,10,edge,alert?1.6f:1f);
      if(selected){
        // Fine pastille arrondie, decollee du bord, centree, avec un leger halo derriere.
        int ih=Math.Max(10,(int)(card.Height*0.46)),iy=card.Y+(card.Height-ih)/2;
        Theme.Fill(g,new Rectangle(card.X+4,iy-2,8,ih+4),4,Color.FromArgb(55,Cyan));
        Theme.Fill(g,new Rectangle(card.X+6,iy,4,ih),2,Cyan);
      }
      int textX=card.X+Math.Max(18,b.Padding.Left);
      int rightPad=Math.Max(8,b.Padding.Right);
      var textRect=new Rectangle(textX,card.Y,Math.Max(10,card.Right-textX-rightPad),card.Height);
      Color tc=selected||hover?Color.White:b.ForeColor;
      TextRenderer.DrawText(g,b.Text,b.Font,textRect,tc,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
  }
}
