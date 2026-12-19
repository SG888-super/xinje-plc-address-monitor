using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PLCGuard {
public static class Theme {
 // Venust-inspired warm light editorial palette: cream paper, charcoal ink, coral bloom, cobalt and iris accents.
 public static bool IsDark=false;
 public static Color Bg=Theme.Stage(247,242,234,9,15,28);
 public static Color BgSoft=Color.FromArgb(252,248,242);
 public static Color Card=Color.FromArgb(255,253,248);
 public static Color Card2=Theme.Stage(250,243,235,18,32,54);
 public static Color Input=Theme.Stage(255,250,244,16,26,46);
 public static Color Border=Theme.Stage(232,217,203,37,55,86);
 public static Color BorderSoft=Color.FromArgb(242,232,221);
 public static Color Text=Color.FromArgb(52,41,36);
 public static Color Muted=Color.FromArgb(125,105,94);
 public static Color Dim=Color.FromArgb(170,150,136);
 public static Color Cyan=Color.FromArgb(217,101,82);
 public static Color Blue=Color.FromArgb(74,111,165);
 public static Color Violet=Color.FromArgb(139,107,177);
 public static Color Green=Color.FromArgb(70,138,104);
 public static Color Yellow=Color.FromArgb(190,134,51);
 public static Color Red=Color.FromArgb(197,76,76);
 public static Color Hover=Color.FromArgb(247,232,220);
 // 取浅色/深色两套值：Spline 风格深色模式＝近黑蓝底、玻璃卡片、电光紫/蓝/青点缀。
 public static Color Stage(int lr,int lg,int lb,int dr,int dg,int db){return IsDark?Color.FromArgb(dr,dg,db):Color.FromArgb(lr,lg,lb);}
 public static void SetMode(bool dark){
  IsDark=dark;
  if(dark){
   Bg=Color.FromArgb(8,9,18);BgSoft=Color.FromArgb(11,13,26);Card=Color.FromArgb(17,19,34);Card2=Color.FromArgb(22,25,45);Input=Color.FromArgb(12,14,28);
   Border=Color.FromArgb(45,48,82);BorderSoft=Color.FromArgb(30,33,58);Text=Color.FromArgb(238,241,255);Muted=Color.FromArgb(160,170,205);Dim=Color.FromArgb(98,108,148);
   Cyan=Color.FromArgb(139,124,255);Blue=Color.FromArgb(86,134,255);Violet=Color.FromArgb(219,104,255);Green=Color.FromArgb(74,222,160);Yellow=Color.FromArgb(251,191,36);Red=Color.FromArgb(251,113,133);Hover=Color.FromArgb(26,30,56);
  }else{
   Bg=Theme.Stage(247,242,234,9,15,28);BgSoft=Color.FromArgb(252,248,242);Card=Color.FromArgb(255,253,248);Card2=Theme.Stage(250,243,235,18,32,54);Input=Theme.Stage(255,250,244,16,26,46);
   Border=Theme.Stage(232,217,203,37,55,86);BorderSoft=Color.FromArgb(242,232,221);Text=Color.FromArgb(52,41,36);Muted=Color.FromArgb(125,105,94);Dim=Color.FromArgb(170,150,136);
   Cyan=Color.FromArgb(217,101,82);Blue=Color.FromArgb(74,111,165);Violet=Color.FromArgb(139,107,177);Green=Color.FromArgb(70,138,104);Yellow=Color.FromArgb(190,134,51);Red=Color.FromArgb(197,76,76);Hover=Color.FromArgb(247,232,220);
  }
 } public static Color Alpha(Color c,int alpha){return Color.FromArgb(alpha,c.R,c.G,c.B);}
 public static Color Blend(Color a,Color b,float t){
  if(t<0)t=0;if(t>1)t=1;
  return Color.FromArgb((int)(a.A+(b.A-a.A)*t),(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
 }
 public static GraphicsPath RoundRect(RectangleF r,float radius){
  var p=new GraphicsPath();
  float d=Math.Min(radius*2f,Math.Min(r.Width,r.Height));
  if(d<1f)d=1f;
  p.AddArc(r.X,r.Y,d,d,180,90);
  p.AddArc(r.Right-d,r.Y,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
  p.AddArc(r.X,r.Bottom-d,d,d,90,90);
  p.CloseFigure();
  return p;
 }
 public static void Glow(Graphics g,float cx,float cy,float size,Color color){
  using(var gp=new GraphicsPath()){
   gp.AddEllipse(cx-size/2f,cy-size/2f,size,size);
   using(var br=new PathGradientBrush(gp)){
    br.CenterColor=color;
    br.SurroundColors=new[]{Color.FromArgb(0,color.R,color.G,color.B)};
    g.FillPath(br,gp);
   }
  }
 }
}

public class RoundedButton : Button {
 public bool Primary=false;
 public int Radius=11;
 public Color Accent1=Theme.Cyan,Accent2=Theme.Blue;
 float hover=0f,hoverTarget=0f;
 bool mouseDown=false;
 Timer anim;
 public RoundedButton(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.Transparent;ForeColor=Theme.Text;Cursor=Cursors.Hand;
  Font=new Font("Microsoft YaHei UI",9.2f,FontStyle.Bold);AutoSize=false;Height=36;
  anim=new Timer{Interval=15};
  anim.Tick+=(s,e)=>{
   float d=hoverTarget-hover;
   if(Math.Abs(d)<0.004f){hover=hoverTarget;anim.Stop();}
   else hover+=d*0.28f;
   Invalidate();
  };
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hoverTarget=1f;anim.Start();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hoverTarget=0f;mouseDown=false;anim.Start();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){mouseDown=true;Invalidate();}}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);mouseDown=false;Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Width<2||Height<2)return;
  var rect=new Rectangle(0,0,Width-1,Height-1);
  if(rect.Width<4||rect.Height<4)return;
  using(var path=Theme.RoundRect(rect,Radius)){
   if(Primary){
    Color a=Theme.Blend(Accent1,Color.White,0.10f*hover);
    Color b=Theme.Blend(Accent2,Color.White,0.08f*hover);
    using(var br=new LinearGradientBrush(new Rectangle(0,0,Math.Max(2,Width),Math.Max(2,Height)),a,b,0f))g.FillPath(br,path);
    using(var p=new Pen(Color.FromArgb((int)(120*hover),255,255,255),1f))g.DrawPath(p,path);
   }else{
    Color fill=Theme.Blend(Theme.Stage(255,250,244,16,26,46),Theme.Stage(249,235,223,23,39,66),hover);
    using(var br=new SolidBrush(fill))g.FillPath(br,path);
    using(var p=new Pen(Theme.Blend(Theme.Stage(232,217,203,37,55,86),Theme.Alpha(Theme.Cyan,150),hover),1.1f))g.DrawPath(p,path);
   }
   if(mouseDown){using(var br=new SolidBrush(Color.FromArgb(26,0,0,0)))g.FillPath(br,path);}
  }
  Color textColor=Primary?Color.White:Theme.Text;
  var textRect=new Rectangle(8,0,Math.Max(1,Width-16),Height);
  TextRenderer.DrawText(g,Text,Font,textRect,textColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 protected override void Dispose(bool disposing){if(disposing&&anim!=null)anim.Dispose();base.Dispose(disposing);}
}

public class RoundedPanel : Panel {
 public Color Fill=Theme.Card;
 public Color BorderColor=Theme.Border;
 public int Radius=16;
 public bool DrawBorder=true;
 public RoundedPanel(){
  SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Color.Transparent;
 }
 protected override void OnPaintBackground(PaintEventArgs e){
  base.OnPaintBackground(e);
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Width<4||Height<4)return;
  using(var path=Theme.RoundRect(new RectangleF(0.5f,0.5f,Width-1.1f,Height-1.1f),Radius)){
   using(var br=new SolidBrush(Fill))g.FillPath(br,path);
   if(DrawBorder)using(var pen=new Pen(BorderColor,1f))g.DrawPath(pen,path);
  }
 }
}
public class BufferedPanel : Panel {
 public BufferedPanel(){
  DoubleBuffered=true;
  SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
  UpdateStyles();
 }
}
// 页面切换时覆盖在 pageHost 上的旧页面快照，用透明度做交叉淡化，过渡更像现代桌面应用。
public class PageFadeOverlay : Control {
 public Image Picture; public float Opacity=1f;
 public PageFadeOverlay(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);
  BackColor=Color.Transparent;
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){
  if(Picture==null)return;
  try{
   using(var ia=new System.Drawing.Imaging.ImageAttributes()){
    var cm=new System.Drawing.Imaging.ColorMatrix();cm.Matrix33=Math.Max(0f,Math.Min(1f,Opacity));ia.SetColorMatrix(cm);
    e.Graphics.DrawImage(Picture,new Rectangle(0,0,Width,Height),0,0,Picture.Width,Picture.Height,GraphicsUnit.Pixel,ia);
   }
  }catch{}
 }
 protected override void Dispose(bool disposing){if(disposing&&Picture!=null){try{Picture.Dispose();}catch{}Picture=null;}base.Dispose(disposing);}
}

public class GradientLabel : Label {
 public Color From=Color.FromArgb(231,238,252);
 public Color To=Theme.Cyan;
 public GradientLabel(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
  BackColor=Color.Transparent;AutoSize=false;UseCompatibleTextRendering=true;
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  if(Width<2||Height<2||string.IsNullOrEmpty(Text))return;
  using(var br=new LinearGradientBrush(new Rectangle(0,0,Width,Height),From,To,0f))
  using(var fmt=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
   g.DrawString(Text,Font,br,new RectangleF(0,0,Width,Height),fmt);
  }
 }
}

public class LogoMark : Control {
 public LogoMark(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor|ControlStyles.ResizeRedraw,true);
  BackColor=Color.Transparent;Size=new Size(46,46);TabStop=false;
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  var rect=new Rectangle(0,0,Width-1,Height-1);
  using(var path=Theme.RoundRect(rect,Width*0.28f)){
   using(var br=new LinearGradientBrush(new Rectangle(0,0,Math.Max(2,Width),Math.Max(2,Height)),Theme.Cyan,Theme.Blue,45f))g.FillPath(br,path);
   using(var hi=new Pen(Color.FromArgb(90,255,255,255),1f))g.DrawPath(hi,path);
  }
  float w=Width,h=Height;
  var pts=new[]{new PointF(w*0.17f,h*0.53f),new PointF(w*0.33f,h*0.53f),new PointF(w*0.42f,h*0.34f),new PointF(w*0.52f,h*0.68f),new PointF(w*0.61f,h*0.43f),new PointF(w*0.68f,h*0.53f),new PointF(w*0.83f,h*0.53f)};
  using(var pen=new Pen(Color.White,Math.Max(1.8f,w*0.055f))){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;g.DrawLines(pen,pts);}
 }
}

public class SidebarPanel : Panel {
 public SidebarPanel(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Theme.Bg;
 }
 protected override void OnPaintBackground(PaintEventArgs e){
  // 窗口最小化、锁屏/切换桌面或布局瞬间可能以 0 尺寸触发擦背景，LinearGradientBrush 不接受 0 宽或 0 高的矩形。
  if(Width<=0||Height<=0)return;
  var g=e.Graphics;
  var rect=ClientRectangle;
  if(rect.Width<=0||rect.Height<=0)return;
  using(var br=new LinearGradientBrush(rect,Theme.Stage(253,248,241,11,18,35),Theme.Stage(244,235,225,5,9,18),90f))g.FillRectangle(br,rect);
  Theme.Glow(g,Width*0.32f,62,300,Theme.Alpha(Theme.Cyan,34));
  Theme.Glow(g,Width*0.9f,Height*0.78f,420,Theme.Alpha(Theme.Violet,26));
  using(var pen=new Pen(Theme.Border,1f))g.DrawLine(pen,Width-1,0,Width-1,Height);
 }
}

public class HeroPanel : Panel {
 public HeroPanel(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Theme.Bg;
 }
 protected override void OnPaintBackground(PaintEventArgs e){
  if(Width<=0||Height<=0)return;
  var g=e.Graphics;
  var rect=ClientRectangle;
  if(rect.Width<=0||rect.Height<=0)return;
  using(var br=new LinearGradientBrush(rect,Theme.Stage(255,251,244,14,24,46),Theme.Stage(247,238,228,8,14,27),0f))g.FillRectangle(br,rect);
  Theme.Glow(g,Width-130,6,420,Theme.Alpha(Theme.Cyan,46));
  Theme.Glow(g,240,Height+70,460,Theme.Alpha(Theme.Violet,36));
  using(var dot=new SolidBrush((Theme.IsDark?Theme.Alpha(Color.White,12):Theme.Alpha(Color.FromArgb(120,90,70),24)))){
   for(int y=18;y<Height;y+=28)for(int x=22;x<Width;x+=28)g.FillEllipse(dot,x,y,1.3f,1.3f);
  }
  using(var line=new LinearGradientBrush(new Rectangle(0,0,Math.Max(2,Width),3),Theme.Alpha(Theme.Cyan,120),Theme.Alpha(Theme.Violet,90),0f)){
   g.FillRectangle(line,0,Height-1,Width,1);
  }
 }
}

public class ToggleSwitch : Control {
 bool checkedState=false;
 float slide=0f,slideTarget=0f;
 Timer anim;
 bool over=false;
 public event EventHandler CheckedChanged;
 public bool Checked{
  get{return checkedState;}
  set{
   if(checkedState==value)return;
   checkedState=value;slideTarget=value?1f:0f;anim.Start();Invalidate();
   var h=CheckedChanged;if(h!=null)h(this,EventArgs.Empty);
  }
 }
 public ToggleSwitch(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor|ControlStyles.StandardClick|ControlStyles.Selectable,true);
  BackColor=Color.Transparent;ForeColor=Theme.Muted;Cursor=Cursors.Hand;Height=28;
  Font=new Font("Microsoft YaHei UI",9f);TabStop=true;
  anim=new Timer{Interval=15};
  anim.Tick+=(s,e)=>{
   float d=slideTarget-slide;
   if(Math.Abs(d)<0.01f){slide=slideTarget;anim.Stop();}
   else slide+=d*0.28f;
   Invalidate();
  };
 }
 protected override void OnClick(EventArgs e){Checked=!Checked;base.OnClick(e);}
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){Checked=!Checked;e.Handled=true;}
  base.OnKeyDown(e);
 }
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  var track=new Rectangle(0,4,40,20);
  using(var path=Theme.RoundRect(track,10f)){
   Color a=Theme.Blend(Theme.Stage(221,207,193,32,45,70),Theme.Cyan,slide);
   Color b=Theme.Blend(Theme.Stage(221,207,193,32,45,70),Theme.Blue,slide);
   using(var br=new LinearGradientBrush(track,a,b,0f))g.FillPath(br,path);
   if(over)using(var pen=new Pen(Theme.Alpha(Theme.Cyan,110),1f))g.DrawPath(pen,path);
  }
  float kx=2f+slide*20f;
  using(var shadow=new SolidBrush(Color.FromArgb(50,0,0,0)))g.FillEllipse(shadow,kx+1,7f,16,16);
  using(var knob=new SolidBrush(Color.White))g.FillEllipse(knob,kx,6f,16,16);
  TextRenderer.DrawText(g,Text,Font,new Rectangle(50,0,Math.Max(1,Width-50),Height),Checked?Theme.Text:Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
 }
 protected override void Dispose(bool disposing){if(disposing&&anim!=null)anim.Dispose();base.Dispose(disposing);}
}

public class NavButton : Control {
 public string Badge="";
 bool selected=false;float hover=0f,hoverTarget=0f;Timer anim;
 public NavButton(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor|ControlStyles.StandardClick|ControlStyles.Selectable,true);
  BackColor=Color.Transparent;Cursor=Cursors.Hand;Font=new Font("Microsoft YaHei UI",9.3f,FontStyle.Bold);Height=36;TabStop=true;
  anim=new Timer{Interval=15};
  anim.Tick+=(s,e)=>{
   float d=hoverTarget-hover;
   if(Math.Abs(d)<0.004f){hover=hoverTarget;anim.Stop();}
   else hover+=d*0.28f;
   Invalidate();
  };
 }
 public bool Selected{get{return selected;}set{if(selected==value)return;selected=value;Invalidate();}}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hoverTarget=1f;anim.Start();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hoverTarget=0f;anim.Start();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  var rect=new Rectangle(1,1,Width-3,Height-3);
  if(rect.Width<6||rect.Height<6)return;
  using(var path=Theme.RoundRect(rect,11f)){
   if(selected){
    using(var br=new SolidBrush(Theme.Stage(250,230,220,18,40,66)))g.FillPath(br,path);
    using(var pen=new Pen(Theme.Stage(238,191,176,44,93,128),1f))g.DrawPath(pen,path);
   }else if(hover>0.01f){
    using(var br=new SolidBrush(Theme.Blend(Theme.Stage(247,242,234,9,15,28),Theme.Stage(249,233,221,19,32,56),hover)))g.FillPath(br,path);
   }
  }
  if(selected)using(var bar=new SolidBrush(Theme.Cyan))using(var bp=Theme.RoundRect(new RectangleF(1,9,3,Height-18),1.5f))g.FillPath(bar,bp);
  var badgeRect=new Rectangle(9,(Height-26)/2,26,26);
  using(var bp=Theme.RoundRect(badgeRect,8f)){
   if(selected)using(var br=new LinearGradientBrush(badgeRect,Theme.Cyan,Theme.Blue,45f))g.FillPath(br,bp);
   else using(var br=new SolidBrush(Theme.Stage(250,243,235,18,32,54)))g.FillPath(br,bp);
   if(!selected)using(var pen=new Pen(Theme.Border,1f))g.DrawPath(pen,bp);
  }
  using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
   var f=new Font("Microsoft YaHei UI",Badge.Length>1?7.2f:8.6f,FontStyle.Bold);
   using(var br=new SolidBrush(selected?Color.White:Theme.Muted))g.DrawString(Badge,f,br,badgeRect,sf);
   f.Dispose();
  }
  TextRenderer.DrawText(g,Text,Font,new Rectangle(44,0,Math.Max(1,Width-50),Height),selected?(Theme.IsDark?Color.White:Theme.Cyan):(hover>0.5f?Theme.Text:Theme.Muted),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;}
  base.OnKeyDown(e);
 }
 protected override void Dispose(bool disposing){if(disposing&&anim!=null)anim.Dispose();base.Dispose(disposing);}
}

public class DarkMenuColors : ProfessionalColorTable {
 public override Color ToolStripDropDownBackground{get{return Theme.Card;}}
 public override Color ImageMarginGradientBegin{get{return Theme.Card;}}
 public override Color ImageMarginGradientMiddle{get{return Theme.Card;}}
 public override Color ImageMarginGradientEnd{get{return Theme.Card;}}
 public override Color MenuItemSelected{get{return Theme.Stage(250,230,220,18,40,66);}}
 public override Color MenuItemSelectedGradientBegin{get{return Theme.Stage(250,230,220,18,40,66);}}
 public override Color MenuItemSelectedGradientEnd{get{return Theme.Stage(250,230,220,18,40,66);}}
 public override Color MenuItemBorder{get{return Theme.Stage(232,217,203,37,55,86);}}
 public override Color MenuBorder{get{return Theme.Border;}}
 public override Color SeparatorDark{get{return Theme.BorderSoft;}}
 public override Color SeparatorLight{get{return Theme.BorderSoft;}}
 public override Color ToolStripBorder{get{return Theme.Border;}}
}

public class DarkMenuRenderer : ToolStripProfessionalRenderer {
 public DarkMenuRenderer():base(new DarkMenuColors()){RoundedEdges=false;}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
  e.TextColor=Theme.Text;base.OnRenderItemText(e);
 }
}

public class DarkDropdown : Control {
 public event EventHandler SelectedIndexChanged;
 List<string> options=new List<string>();
 int selectedIndex=-1;bool hover=false,opened=false;
 ContextMenuStrip menu;
 public DarkDropdown(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor|ControlStyles.StandardClick|ControlStyles.Selectable,true);
  BackColor=Color.Transparent;Cursor=Cursors.Hand;Font=new Font("Microsoft YaHei UI",9.2f,FontStyle.Bold);Height=36;Width=128;TabStop=true;
 }
 public void SetItems(params string[] items){
  options.Clear();if(items!=null)options.AddRange(items);selectedIndex=options.Count>0?0:-1;Invalidate();
 }
 public int SelectedIndex{
  get{return selectedIndex;}
  set{
   if(value<-1||value>=options.Count)return;if(selectedIndex==value)return;
   selectedIndex=value;Invalidate();var h=SelectedIndexChanged;if(h!=null)h(this,EventArgs.Empty);
  }
 }
 public object SelectedItem{
  get{return selectedIndex>=0&&selectedIndex<options.Count?(object)options[selectedIndex]:null;}
  set{
   if(value==null){SelectedIndex=-1;return;}
   int idx=options.IndexOf(value.ToString());if(idx>=0)SelectedIndex=idx;
  }
 }
 void EnsureMenu(){
  if(menu!=null)return;
  menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,BackColor=Theme.Card,ForeColor=Theme.Text,Font=Font,Padding=new Padding(4,4,4,4)};
  menu.Renderer=new DarkMenuRenderer();
  menu.Closed+=(s,e)=>{opened=false;Invalidate();};
 }
 void OpenMenu(){
  EnsureMenu();menu.Items.Clear();
  for(int i=0;i<options.Count;i++){
   int idx=i;var item=new ToolStripMenuItem(options[i]){ForeColor=Theme.Text,Font=Font,Padding=new Padding(4,6,4,6)};
   item.Click+=(s,e)=>{SelectedIndex=idx;};
   menu.Items.Add(item);
  }
  menu.MinimumSize=new Size(Width,0);
  opened=true;Invalidate();
  menu.Show(this,new Point(0,Height+4));
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();
  if(menu!=null&&menu.Visible){menu.Close();return;}
  OpenMenu();
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Down||e.KeyCode==Keys.Enter){
   if(menu==null||!menu.Visible)OpenMenu();else menu.Focus();e.Handled=true;
  }else if(e.KeyCode==Keys.Escape&&menu!=null&&menu.Visible){menu.Close();e.Handled=true;}
  base.OnKeyDown(e);
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Width<2||Height<2)return;
  var rect=new Rectangle(0,0,Width-1,Height-1);
  using(var path=Theme.RoundRect(rect,10f)){
   using(var br=new SolidBrush(Theme.Input))g.FillPath(br,path);
   Color bc=opened?Theme.Alpha(Theme.Cyan,180):(hover?Theme.Alpha(Theme.Cyan,110):Theme.Border);
   using(var pen=new Pen(bc,1f))g.DrawPath(pen,path);
  }
  string text=SelectedItem==null?"":SelectedItem.ToString();
  TextRenderer.DrawText(g,text,Font,new Rectangle(12,0,Math.Max(1,Width-38),Height),Theme.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  int cx=Width-21,cy=Height/2;
  Color cc=opened?Theme.Cyan:Theme.Muted;
  using(var pen=new Pen(cc,1.8f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;g.DrawLines(pen,new[]{new PointF(cx-4,cy-2),new PointF(cx,cy+2),new PointF(cx+4,cy-2)});}
 }
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void Dispose(bool disposing){if(disposing&&menu!=null)menu.Dispose();base.Dispose(disposing);}
}

public class DarkScrollBar : Control {
 public event EventHandler ValueChanged;
 int minimum=0,maximum=0,large=1,value=0;
 bool dragging=false;int dragOffset=0;bool over=false;
 public int Minimum{get{return minimum;}}
 public int Maximum{get{return maximum;}}
 public int LargeChange{get{return large;}}
 public int Value{get{return value;}}
 public DarkScrollBar(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Theme.Stage(247,238,228,8,14,27);TabStop=false;Width=SystemInformation.VerticalScrollBarWidth;
 }
 public void SetState(int min,int max,int largeChange,int current){
  if(min<0)min=0;if(max<min)max=min;if(largeChange<1)largeChange=1;if(current<min)current=min;if(current>max)current=max;
  if(minimum==min&&maximum==max&&large==largeChange&&value==current)return;
  minimum=min;maximum=max;large=largeChange;value=current;Invalidate();
 }
 Rectangle TrackRect{get{return new Rectangle(4,6,Math.Max(6,Width-8),Math.Max(1,Height-12));}}
 int ThumbHeight{
  get{
   if(maximum<=minimum)return Math.Max(1,Height-12);
   int total=maximum+large;if(total<=0)return Math.Max(1,Height-12);
   int track=Math.Max(1,TrackRect.Height);
   return Math.Max(26,Math.Min(track,(int)Math.Round(track*(double)large/total)));
  }
 }
 Rectangle ThumbRect{
  get{
   int track=TrackRect.Height;int th=ThumbHeight;
   if(maximum<=minimum)return new Rectangle(TrackRect.X,TrackRect.Y,TrackRect.Width,th);
   double ratio=(double)(value-minimum)/(maximum-minimum);
   int top=TrackRect.Y+(int)Math.Round((track-th)*ratio);
   return new Rectangle(TrackRect.X,top,TrackRect.Width,th);
  }
 }
 void SetValue(int v,bool notify){
  if(v<minimum)v=minimum;if(v>maximum)v=maximum;if(v==value)return;
  value=v;Invalidate();if(notify){var h=ValueChanged;if(h!=null)h(this,EventArgs.Empty);}
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var bg=new SolidBrush(Theme.Stage(247,238,228,8,14,27)))g.FillRectangle(bg,ClientRectangle);
  var track=TrackRect;
  using(var tp=Theme.RoundRect(track,4f))using(var br=new SolidBrush(Theme.Stage(238,228,217,18,29,50)))g.FillPath(br,tp);
  if(maximum<=minimum)return;
  var thumb=ThumbRect;
  using(var path=Theme.RoundRect(thumb,4f)){
   Color a=over||dragging?Theme.Cyan:Theme.Stage(206,187,170,50,80,112);
   Color b=over||dragging?Theme.Blue:Theme.Stage(183,160,144,38,62,94);
   using(var br=new LinearGradientBrush(thumb,a,b,90f))g.FillPath(br,path);
  }
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||maximum<=minimum)return;
  var thumb=ThumbRect;
  if(e.Y>=thumb.Top&&e.Y<=thumb.Bottom){dragging=true;dragOffset=e.Y-thumb.Top;Capture=true;}
  else if(e.Y<thumb.Top)SetValue(value-large,true);
  else SetValue(value+large,true);
  Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);if(!dragging)return;
  int track=TrackRect.Height;int th=ThumbHeight;int top=e.Y-dragOffset-TrackRect.Y;
  int maxTop=Math.Max(1,track-th);if(top<0)top=0;if(top>maxTop)top=maxTop;
  int v=minimum+(int)Math.Round((double)top/maxTop*(maximum-minimum));
  SetValue(v,true);
 }
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){
  base.OnMouseWheel(e);if(maximum<=minimum)return;
  SetValue(value+(e.Delta>0?-Math.Max(1,large/4):Math.Max(1,large/4)),true);
 }
}

public class FastGrid : DataGridView {
 [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd,string subApp,string subId);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder sb,int n);
 public Func<bool> CopyCommentsRequested,PasteCommentsRequested,CopyTextRequested,CopySelectedTextRequested;
 int hoverRow=-1;
 DarkScrollBar vbar;bool silentScroll=false;
 public FastGrid(){
  SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
  vbar=new DarkScrollBar();Controls.Add(vbar);
  vbar.ValueChanged+=(s,e)=>{
   if(silentScroll)return;
   try{
    int visible=Math.Max(1,DisplayedRowCount(true));int max=Math.Max(0,RowCount-visible);
    int v=Math.Min(max,Math.Max(0,vbar.Value));FirstDisplayedScrollingRowIndex=v;
   }catch{}
   UpdateScrollbar();
  };
  CellMouseEnter+=(s,e)=>{
   if(e.RowIndex==hoverRow)return;int old=hoverRow;hoverRow=e.RowIndex;
   if(old>=0&&old<RowCount)InvalidateRow(old);
   if(hoverRow>=0&&hoverRow<RowCount)InvalidateRow(hoverRow);
  };
  MouseLeave+=(s,e)=>{if(hoverRow>=0&&hoverRow<RowCount)InvalidateRow(hoverRow);hoverRow=-1;};
  Scroll+=(s,e)=>UpdateScrollbar();
  DataBindingComplete+=(s,e)=>UpdateScrollbar();
  Resize+=(s,e)=>UpdateScrollbar();
  VisibleChanged+=(s,e)=>{if(Visible)UpdateScrollbar();};
  DataSourceChanged+=(s,e)=>UpdateScrollbar();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
  if(!IsCurrentCellInEditMode){
   if(keyData==(Keys.Control|Keys.C)){var selt=CopySelectedTextRequested;if(selt!=null&&selt())return true;var h=CopyCommentsRequested;if(h!=null&&h())return true;var t=CopyTextRequested;if(t!=null&&t())return true;}
   else if(keyData==(Keys.Control|Keys.V)){var h=PasteCommentsRequested;if(h!=null&&h())return true;}
  }
  return base.ProcessCmdKey(ref msg,keyData);
 }
 protected override void OnLayout(LayoutEventArgs e){
  base.OnLayout(e);
  if(vbar!=null){
   int w=SystemInformation.VerticalScrollBarWidth;
   vbar.Bounds=new Rectangle(Math.Max(0,ClientSize.Width-w),0,w,ClientSize.Height);
   vbar.BringToFront();
  }
 }
 public void UpdateScrollbar(){
  if(vbar==null||!IsHandleCreated)return;
  try{
   int total=RowCount;int visible=DisplayedRowCount(true);int max=Math.Max(0,total-Math.Max(1,visible));
   if(total<=0||visible<=0||max<=0){vbar.Visible=false;return;}
   int value=FirstDisplayedScrollingRowIndex;if(value<0)value=0;if(value>max)value=max;
   silentScroll=true;vbar.SetState(0,max,Math.Max(1,visible),value);silentScroll=false;vbar.Visible=true;vbar.BringToFront();vbar.Invalidate();
  }catch{silentScroll=false;}
 }
 public void ThemeScrollbars(){
  if(!IsHandleCreated)return;
  try{
   EnumChildWindows(Handle,(h,l)=>{
    var sb=new System.Text.StringBuilder(256);GetClassName(h,sb,sb.Capacity);
    if(sb.ToString().IndexOf("SCROLLBAR",StringComparison.OrdinalIgnoreCase)>=0)SetWindowTheme(h,"DarkMode_Explorer",null);
    return true;
   },IntPtr.Zero);
  }catch{}
 }
 delegate bool EnumProc(IntPtr hwnd,IntPtr lparam);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc proc,IntPtr lparam);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  ThemeScrollbars();
  UpdateScrollbar();
  try{BeginInvoke(new Action(ThemeScrollbars));}catch{}
 }
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(Visible)ThemeScrollbars();}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);ThemeScrollbars();}
 protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e){
  base.OnCellFormatting(e);
  if(e.RowIndex>=0&&e.RowIndex==hoverRow)e.CellStyle.BackColor=Theme.Stage(250,238,228,19,32,57);
 }
}
// 表格只读文字局部选择：用原生只读 TextBox 覆盖单元格，拖选、蓝色高亮、Ctrl+C 全部由 Windows 原生文本控件完成（和浏览器/记事本选中文字一致）。
public class CellTextSelection {
 readonly DataGridView grid; readonly Func<int,int,string> provider; readonly TextBox box;
 int row=-1,col=-1;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
 const int WM_LBUTTONDOWN=0x0201;
 public CellTextSelection(DataGridView g,Func<int,int,string> textProvider){
  grid=g;provider=textProvider;
  box=new TextBox{Visible=false,ReadOnly=true,BorderStyle=BorderStyle.None,Multiline=false,ShortcutsEnabled=true,TabStop=false,AutoSize=false,Cursor=Cursors.IBeam,BackColor=g.BackColor};
  g.Controls.Add(box);
  g.CellMouseDown+=OnDown;
  g.Scroll+=(s,e)=>Hide();
  g.MouseWheel+=(s,e)=>Hide();
  g.SizeChanged+=(s,e)=>Hide();
  box.Leave+=(s,e)=>Hide();
  box.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){Hide();g.Focus();}};
 }
 int LeftPad(int c){return grid.DefaultCellStyle.Padding.Left+grid.Columns[c].DefaultCellStyle.Padding.Left;}
 int RightPad(int c){return grid.DefaultCellStyle.Padding.Right+grid.Columns[c].DefaultCellStyle.Padding.Right;}
 void OnDown(object s,DataGridViewCellMouseEventArgs e){
  if(e.Button!=MouseButtons.Left||e.RowIndex<0||e.ColumnIndex<0){Hide();return;}
  if(!grid.Columns[e.ColumnIndex].ReadOnly){Hide();return;}
  string text=provider(e.RowIndex,e.ColumnIndex)??"";if(text.Length==0){Hide();return;}
  row=e.RowIndex;col=e.ColumnIndex;
  DataGridViewCell cell=grid.Rows[row].Cells[col];DataGridViewCellStyle style=cell.InheritedStyle;
  box.Font=style.Font??grid.Font;
  Color bc=style.BackColor;if(bc.IsEmpty||bc==Color.Transparent)bc=grid.DefaultCellStyle.BackColor;if(bc.IsEmpty||bc==Color.Transparent)bc=grid.BackColor;
  Color fc=style.ForeColor;if(fc.IsEmpty)fc=grid.ForeColor;
  box.BackColor=bc;box.ForeColor=fc;
  var align=style.Alignment;if(align==DataGridViewContentAlignment.NotSet)align=grid.DefaultCellStyle.Alignment;
  bool center=align==DataGridViewContentAlignment.MiddleCenter||align==DataGridViewContentAlignment.TopCenter||align==DataGridViewContentAlignment.BottomCenter;
  bool right=align==DataGridViewContentAlignment.MiddleRight||align==DataGridViewContentAlignment.TopRight||align==DataGridViewContentAlignment.BottomRight;
  Rectangle rect=grid.GetCellDisplayRectangle(col,row,false);
  int leftOff=LeftPad(col)+2,rightOff=RightPad(col);
  if(center){box.TextAlign=HorizontalAlignment.Center;box.Bounds=new Rectangle(rect.Left,rect.Top,rect.Width,rect.Height);}
  else if(right){box.TextAlign=HorizontalAlignment.Right;box.Bounds=new Rectangle(rect.Left,rect.Top,Math.Max(20,rect.Width-rightOff-2),rect.Height);}
  else{box.TextAlign=HorizontalAlignment.Left;box.Bounds=new Rectangle(rect.Left+leftOff,rect.Top,Math.Max(20,rect.Width-leftOff-rightOff),rect.Height);}
  box.Text=text;box.Visible=true;box.BringToFront();
  box.Focus();
  Point sp=grid.PointToScreen(new Point(rect.Left+e.X,rect.Top+e.Y));
  Point lp=box.PointToClient(sp);
  lp.X=Math.Max(0,Math.Min(lp.X,box.ClientSize.Width-1));lp.Y=Math.Max(0,Math.Min(lp.Y,box.ClientSize.Height-1));
  IntPtr lparam=(IntPtr)((lp.Y<<16)|(lp.X&0xFFFF));
  SendMessage(box.Handle,WM_LBUTTONDOWN,(IntPtr)1,lparam); // 把按下事件交给原生 Edit，之后真实拖动的移动/抬起消息由 Edit 自己捕获处理
 }
 public void Hide(){
  row=-1;col=-1;
  try{if(box.Visible)box.Visible=false;}catch{}
 }
 public void Clear(){Hide();}
 public bool Copy(){return false;} // 原生 TextBox 获得焦点时 Ctrl+C 由 ShortcutsEnabled 原生处理；未激活时走整格复制
}
// 修复 XDPPro 输入控件被微软拼音切到“全角”后数字变成 １２３ 的问题：
// 只清掉 XDPPro 当前编辑控件的 IME_CMODE_FULLSHAPE 位，不改系统其他程序的输入法状态。
public static class ImeHalfWidthFixer {
 [StructLayout(LayoutKind.Sequential)] struct RECT{public int L,T,R,B;}
 [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO{public int cbSize;public uint flags;public IntPtr hwndActive,hwndFocus,hwndCapture,hwndMenuOwner,hwndMoveSize,hwndCaret;public RECT rcCaret;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref GUITHREADINFO gi);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder sb,int n);
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc proc,IntPtr l);
 [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr h);
 [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr h,IntPtr himc);
 [DllImport("imm32.dll")] static extern bool ImmGetConversionStatus(IntPtr himc,out uint conv,out uint sentence);
 [DllImport("imm32.dll")] static extern bool ImmSetConversionStatus(IntPtr himc,uint conv,uint sentence);
 [DllImport("user32.dll")] static extern void keybd_event(byte vk,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadKeyboardLayoutW(string id,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessageW(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint tid);
 const uint IME_CMODE_FULLSHAPE=0x0008;
 static void LogFix(string s){try{System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ImeFix.log"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+s+"\r\n",Encoding.UTF8);}catch{}}
 static string Cls(IntPtr h){var sb=new StringBuilder(160);try{GetClassName(h,sb,160);}catch{}return sb.ToString();}
 static bool ClearFull(IntPtr h){
  if(h==IntPtr.Zero)return false;
  IntPtr imc=ImmGetContext(h);if(imc==IntPtr.Zero)return false;
  try{
   uint conv,sent;if(!ImmGetConversionStatus(imc,out conv,out sent))return false;
   if((conv&IME_CMODE_FULLSHAPE)==0)return true;
   return ImmSetConversionStatus(imc,conv&~IME_CMODE_FULLSHAPE,sent);
  }finally{ImmReleaseContext(h,imc);}
 }
 // 常驻守护：只检查“当前前台正是 XDPPro 且焦点在可使用 IMM 的编辑控件”时，若发现全角位已置位就清掉。
 // 这样在用户仍停留于 XDPPro 输入框（临时单元格编辑器还没关闭）时就能恢复，而不是等切回小工具后才补救。
 public static bool GuardTick(out string message){
  message="";
  IntPtr fg=GetForegroundWindow();if(fg==IntPtr.Zero)return false;
  uint pid;uint tid=GetWindowThreadProcessId(fg,out pid);if(pid==0)return false;
  try{var p=Process.GetProcessById((int)pid);if(!string.Equals(p.ProcessName,"XDPPro",StringComparison.OrdinalIgnoreCase))return false;}catch{return false;}
  var gi=new GUITHREADINFO();gi.cbSize=Marshal.SizeOf(typeof(GUITHREADINFO));GetGUIThreadInfo(tid,ref gi);
  IntPtr h=gi.hwndFocus;if(h==IntPtr.Zero)return false;
  IntPtr imc=ImmGetContext(h);if(imc==IntPtr.Zero)return false;
  uint conv,sent;bool ok=ImmGetConversionStatus(imc,out conv,out sent);
  if(!ok||(conv&IME_CMODE_FULLSHAPE)==0){ImmReleaseContext(h,imc);return false;}
  bool set=ImmSetConversionStatus(imc,conv&~IME_CMODE_FULLSHAPE,sent);
  ImmReleaseContext(h,imc);
  if(set){message="已自动恢复半角输入";LogFix("guard cleared focus="+h+" cls="+Cls(h));}
  return set;
 }
 public static string Fix(){
  Process[] ps=Process.GetProcessesByName("XDPPro");if(ps.Length==0){LogFix("no XDPPro");return "未找到 XDPPro 进程";}
  IntPtr prev=GetForegroundWindow();bool any=false;int changed=0;string detail="";
  foreach(var p in ps){
   if(p.MainWindowHandle==IntPtr.Zero)continue;any=true;
   // 只有 XDPPro 在前台时微软拼音才会给它当前焦点控件一个可写的 IME 上下文。
   bool sf=SetForegroundWindow(p.MainWindowHandle);System.Threading.Thread.Sleep(180);
   uint pid;uint tid=GetWindowThreadProcessId(p.MainWindowHandle,out pid);
   var gi=new GUITHREADINFO();gi.cbSize=Marshal.SizeOf(typeof(GUITHREADINFO));
   GetGUIThreadInfo(tid,ref gi);
   IntPtr fg0=GetForegroundWindow();uint fgpid0=0;if(fg0!=IntPtr.Zero)GetWindowThreadProcessId(fg0,out fgpid0);
   LogFix("pid="+p.Id+" main="+p.MainWindowHandle+" sf="+sf+" fg="+fg0+" fgpid="+fgpid0+" tid="+tid+" active="+gi.hwndActive+" focus="+gi.hwndFocus+" focusCls="+Cls(gi.hwndFocus));
   if(gi.hwndFocus!=IntPtr.Zero&&ClearFull(gi.hwndFocus)){changed++;detail="焦点控件";}
   if(changed==0){
    // 某些自绘/停靠编辑框焦点句柄不在 GUITHREADINFO 里，遍历 XDPPro 的 Edit/RichEdit 控件逐个清全角位。
    EnumChildWindows(p.MainWindowHandle,(h,l)=>{
     var sb=new StringBuilder(160);GetClassName(h,sb,160);string c=sb.ToString();
     if(c.IndexOf("EDIT",StringComparison.OrdinalIgnoreCase)>=0||c.IndexOf("RichEdit",StringComparison.OrdinalIgnoreCase)>=0){if(ClearFull(h)){changed++;detail="编辑控件";}}
     return true;
    },IntPtr.Zero);
   }
   if(changed==0){
    // 对没有 IMM 上下文的 XDPPro 编辑窗口，Shift+Space 往往被控件自己吞掉。
    // 只临时把 XDPPro 线程切到英文键盘 0.5 秒，用一次语言切换把微软拼音的全角状态重置掉，然后自动切回原来的中文输入法。
    // 如果 XDPPro 当前已经停在英文键盘（之前按钮留下的状态），这次直接切回中文输入法并停在那里。
    IntPtr target=p.MainWindowHandle; // WM_INPUTLANGCHANGEREQUEST 必须投递给顶层窗口，DataGridView 等子控件不会处理
    IntPtr original=GetKeyboardLayout(tid);
    IntPtr hklUS=LoadKeyboardLayoutW("00000409",1);
    IntPtr hklCN=LoadKeyboardLayoutW("00000804",1);
    bool wasUS=((original.ToInt64()&0xFFFF)==0x0409);
    if(wasUS){
     if(hklCN!=IntPtr.Zero&&PostMessageW(target,0x0050,IntPtr.Zero,hklCN)){
      System.Threading.Thread.Sleep(350);IntPtr cur=GetKeyboardLayout(tid);
      LogFix("restore XDPPro from en-US to zh-CN nowHkl=0x"+cur.ToInt64().ToString("X"));
      if((cur.ToInt64()&0xFFFF)==0x0804){changed++;detail="已切回中文输入法";}
     }
    }else if(hklUS!=IntPtr.Zero&&PostMessageW(target,0x0050,IntPtr.Zero,hklUS)){
     System.Threading.Thread.Sleep(200);IntPtr cur=GetKeyboardLayout(tid);
     LogFix("temporary en-US hkl="+hklUS+" nowHkl=0x"+cur.ToInt64().ToString("X"));
     if((cur.ToInt64()&0xFFFF)==0x0409){
      System.Threading.Thread.Sleep(1500); // 给输入法足够时间真正切换并刷新全/半角状态；太快会出现要点两次才生效
      IntPtr restore=original!=IntPtr.Zero?original:hklCN;
      if(restore!=IntPtr.Zero&&PostMessageW(target,0x0050,IntPtr.Zero,restore)){
       System.Threading.Thread.Sleep(350);IntPtr back=GetKeyboardLayout(tid);
       LogFix("restored original hkl=0x"+back.ToInt64().ToString("X"));
       if((back.ToInt64()&0xFFFF)==(restore.ToInt64()&0xFFFF)){changed++;detail="已临时切英文约 1.7 秒并切回中文输入法";}
      }
     }
    }
   }
  }
  if(prev!=IntPtr.Zero&&prev!=GetForegroundWindow())SetForegroundWindow(prev);
  if(!any)return "未找到 XDPPro 主窗口";
  return changed>0?"已恢复半角输入（"+detail+"）":"未找到可用的输入法上下文，请先在 XDPPro 输入框点一下再按按钮";
 }
}
}
