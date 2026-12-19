using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Xml.Serialization;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace PLCGuard {
public class Settings { public string Project=""; public string Allowed=""; public bool AutoSave=false; public int AutoSaveSeconds=180; public bool DarkMode=false; }
public class GlobalVarRow { public string Name{get;set;} public string VarType{get;set;} public string VarMap{get;set;} public string Range{get;set;} public string Comment{get;set;} public string Source{get;set;} }
public class MainForm:Form {
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
 Settings cfg=new Settings(); string configPath; Result result=new Result();bool busy=false,valid=false; string signature="";
  TextBox project=new TextBox(),filter=new TextBox();Label status=new Label(),coverage=new Label(); ToggleSwitch watch=new ToggleSwitch(),top=new ToggleSwitch();
  DataGridView findings=Grid(),symbols=Grid(),stats=Grid(),dmap=Grid(),hdmap=Grid(),cdmap=Grid(),tdmap=Grid(),cmap=Grid(),tmap=Grid(),mmap=Grid(),hmmap=Grid(),gvars=Grid();Timer timer=new Timer();
  Panel pageHost=new Panel();List<Panel> pages=new List<Panel>();Panel currentPage;
 Label addrInfo=new Label();
 Dictionary<DataGridView,List<AddressListRow>> addressRows=new Dictionary<DataGridView,List<AddressListRow>>();
 Dictionary<DataGridView,List<AddressListRow>> addressView=new Dictionary<DataGridView,List<AddressListRow>>();
  Dictionary<DataGridView,DarkDropdown> addressFilters=new Dictionary<DataGridView,DarkDropdown>();
  Dictionary<string,Label> addressSummaries=new Dictionary<string,Label>(StringComparer.OrdinalIgnoreCase);
  Dictionary<Panel,NavButton> navMap=new Dictionary<Panel,NavButton>();
  Panel gvarPanel=null; Label gvarHint=null; string selectedVarTableName=""; Timer gvarSubTimer=null; string gvarSubBuiltSig="";
  Dictionary<DataGridView,CellTextSelection> textSelections=new Dictionary<DataGridView,CellTextSelection>();
  class GridScrollState { public int Top; public int Row; public int Col; public string Key; }
  Timer imeGuard;
  Timer pageAnimTimer; Panel pageAnimTarget; PageFadeOverlay pageFadeOverlay;
  ToggleSwitch autoSave; Timer autoSaveTimer; bool autoSaving; NumericUpDown saveInterval;
  Rectangle normalBounds; bool compactMode; SidebarPanel sidebarPanel; HeroPanel headerPanel; Control pathHostControl;
  FlowLayoutPanel headerActions, navPanel;
  List<string> copiedComments=null; string copiedClipboardText="";
  readonly object xdpBatchLock=new object();
  readonly Dictionary<string,string> pendingXdpChanges=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  bool xdpWorkerRunning=false; string xdpPendingBaseStatus="";
 static DataGridView Grid(){
  var g=new FastGrid{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,BackgroundColor=Theme.Card,BorderStyle=BorderStyle.None,GridColor=Theme.BorderSoft,EnableHeadersVisualStyles=false,AllowUserToResizeRows=false,ScrollBars=ScrollBars.Vertical};
  g.ColumnHeadersDefaultCellStyle.BackColor=Theme.Stage(250,243,235,16,27,47);
  g.ColumnHeadersDefaultCellStyle.ForeColor=Theme.Stage(120,100,88,170,188,220);
  g.ColumnHeadersDefaultCellStyle.SelectionBackColor=Theme.Stage(250,243,235,16,27,47);
  g.ColumnHeadersDefaultCellStyle.SelectionForeColor=Theme.Stage(120,100,88,170,188,220);
  g.ColumnHeadersDefaultCellStyle.Font=new Font("Microsoft YaHei UI",9,FontStyle.Bold);
  g.ColumnHeadersDefaultCellStyle.Padding=new Padding(8,0,8,0);
  g.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.False;
  g.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
  g.ColumnHeadersHeight=38;g.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
  g.AlternatingRowsDefaultCellStyle.BackColor=Theme.Stage(253,249,243,11,18,34);
  g.AlternatingRowsDefaultCellStyle.ForeColor=Theme.IsDark?Color.White:Theme.Text;
  g.RowTemplate.Height=36;
  g.DefaultCellStyle.BackColor=Theme.Card;
  g.DefaultCellStyle.ForeColor=Theme.IsDark?Color.White:Theme.Text;
  g.DefaultCellStyle.Font=new Font("Microsoft YaHei UI",9.25f);
  g.DefaultCellStyle.Padding=new Padding(8,0,8,0);
  g.DefaultCellStyle.SelectionBackColor=Theme.Stage(247,224,211,24,53,89);
  g.DefaultCellStyle.SelectionForeColor=Theme.IsDark?Color.White:Theme.Text;
  g.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
  g.ShowCellToolTips=true;
  return g;
 }
 static Button Button(string text,Action action,bool primary=false){
  var b=new RoundedButton{Text=text,Primary=primary,Height=36,Margin=new Padding(6,3,6,3)};
  b.Width=TextRenderer.MeasureText(text,b.Font).Width+34;
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"PLC 地址助手",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
  return b;
 }
 static Label Label(string text){return new Label{Text=text,AutoSize=true,ForeColor=Theme.Muted,BackColor=Color.Transparent,Margin=new Padding(7,11,3,0)};}
 Panel Page(string name,Control content){
  var p=new BufferedPanel{Padding=new Padding(18,8,18,16),BackColor=Theme.Bg,Dock=DockStyle.Fill,Text=name};
  var heading=new Label{Text=name,Dock=DockStyle.Top,Height=38,ForeColor=Theme.Text,Font=new Font("Microsoft YaHei UI",14f,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,BackColor=Theme.Bg,Padding=new Padding(2,0,0,0)};
  p.Controls.Add(content);p.Controls.Add(heading);
  p.Visible=false;pages.Add(p);pageHost.Controls.Add(p);return p;
 }
 static int ToColorRef(Color c){return c.R|(c.G<<8)|(c.B<<16);}
 void ApplyWindowTheme(){
  try{
   // 标题栏跟随当前主题：浅色用暖白标题栏+深色文字，深色用深蓝黑标题栏+浅色文字。
   int dark=Theme.IsDark?1:0;int caption=ToColorRef(Theme.IsDark?Theme.Card:Theme.Bg);int text=ToColorRef(Theme.Text);int border=ToColorRef(Theme.Border);
   DwmSetWindowAttribute(Handle,20,ref dark,4); // DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 2004+/Win11)
   DwmSetWindowAttribute(Handle,19,ref dark,4); // 旧版 Win10
   DwmSetWindowAttribute(Handle,35,ref caption,4); // DWMWA_CAPTION_COLOR (Win11)
   DwmSetWindowAttribute(Handle,36,ref text,4);    // DWMWA_TEXT_COLOR (Win11)
   DwmSetWindowAttribute(Handle,34,ref border,4);  // DWMWA_BORDER_COLOR (Win11)
  }catch{}
 }
 public MainForm(){
  Text="信捷实时监控助手 v5.20.0 · XD5 / XDP";Width=1380;Height=880;MinimumSize=new Size(1180,720);Font=new Font("Microsoft YaHei UI",9);StartPosition=FormStartPosition.CenterScreen;BackColor=Theme.Bg;DoubleBuffered=true;
  SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
  configPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml");
  try{Icon=new Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app.ico"));}catch{}
  try{if(File.Exists(configPath))using(var s=File.OpenRead(configPath))cfg=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(s);}catch(Exception ex){MessageBox.Show("设置读取失败，将使用空配置："+ex.Message);}
  headerPanel=BuildHeader();var header=headerPanel;
  pageHost.Dock=DockStyle.Fill;pageHost.BackColor=Theme.Bg;
  var statusHost=BuildStatusHost();
  var mainArea=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Bg};
  mainArea.Controls.Add(pageHost);mainArea.Controls.Add(header);mainArea.Controls.Add(statusHost);
  var findingPanel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,12,16,14),Fill=Theme.Card,BorderColor=Theme.Border,Radius=18};
  var ft=new FlowLayoutPanel{Dock=DockStyle.Top,Height=46,BackColor=Theme.Card};
  ft.Controls.Add(Label("筛选"));ft.Controls.Add(InputHost(filter,330,36));
  filter.TextChanged+=(s,e)=>ShowFindings();
  ft.Controls.Add(Button("导出检查报告",()=>SaveReport()));
  ft.Controls.Add(Button("刷新",()=>Scan()));
  ft.Controls.Add(Label("双击结果查看完整位置与说明"));
  findingPanel.Controls.Add(findings);findingPanel.Controls.Add(ft);Page("检查结果",findingPanel);
  findings.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0){var f=findings.Rows[e.RowIndex].DataBoundItem as Finding;if(f!=null)MessageBox.Show(f.Address+"\r\n\r\n"+f.Location+"\r\n\r\n"+f.Detail,f.Kind);}};
  var symbolPanel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,12,16,14),Fill=Theme.Card,BorderColor=Theme.Border,Radius=18};
  symbolPanel.Controls.Add(symbols);Page("工程符号",symbolPanel);GlobalVarPage();
  AddressStatsPage();
  var dPage=AddressPage("D区地址表",dmap,"D");AddressPage("HD保持区地址表",hdmap,"HD");AddressPage("CD计数器值表",cdmap,"CD");AddressPage("TD定时器值表",tdmap,"TD");AddressPage("C计数器点表",cmap,"C");AddressPage("T定时器点表",tmap,"T");AddressPage("M点地址表",mmap,"M");AddressPage("HM保持点表",hmmap,"HM");
  sidebarPanel=BuildSidebar();var sidebar=sidebarPanel;
  Controls.Add(mainArea);Controls.Add(sidebar);
  ShowPage(dPage);
  project.Text=cfg.Project;timer.Interval=2000;timer.Tick+=(s,e)=>{if(watch.Checked&&!busy){string sig=Signature();if(sig!=signature)Scan();}};timer.Start();
  imeGuard=new Timer{Interval=250};imeGuard.Tick+=(s,e)=>{string im;if(ImeHalfWidthFixer.GuardTick(out im)&&!string.IsNullOrEmpty(im))status.Text=im;};imeGuard.Start();
  int saveSec=cfg.AutoSaveSeconds>0?Math.Min(86400,cfg.AutoSaveSeconds):180;
  autoSaveTimer=new Timer{Interval=Math.Max(1000,saveSec*1000)};autoSaveTimer.Tick+=(s,e)=>AutoSaveProject();autoSaveTimer.Start();Shown+=(s,e)=>Scan();
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  ApplyWindowTheme();
 }
 void SetCompactMode(bool on){
  if(on==compactMode)return;
  if(on){
   normalBounds=Bounds;compactMode=true;
   // 不隐藏任何控件：按钮栏由头部 Resize 自动换行并调整标题区高度。
   if(sidebarPanel!=null)sidebarPanel.Visible=true;
   if(pathHostControl!=null){pathHostControl.Visible=true;pathHostControl.Width=240;}
   if(navPanel!=null){navPanel.AutoScroll=true;navPanel.AutoScrollPosition=new Point(0,0);}
   MinimumSize=new Size(800,580);
   Size=new Size(980,720);
   var wa=Screen.FromControl(this).WorkingArea;
   Location=new Point(Math.Max(wa.Left+8,wa.Right-Width-16),Math.Max(wa.Top+8,wa.Top+(wa.Height-Height)/2));
   TopMost=true;
  }else{
   compactMode=false;TopMost=false;
   if(pathHostControl!=null)pathHostControl.Width=300;
   if(navPanel!=null){navPanel.AutoScrollPosition=new Point(0,0);}
   MinimumSize=new Size(1180,720);
   Bounds=normalBounds;
  }
 } void SwitchThemeAnimated(){
  Rectangle r=Bounds; string fadeFile=Path.Combine(Path.GetTempPath(),"xinje_theme_fade_"+Process.GetCurrentProcess().Id+".png");
  try{using(var bmp=new Bitmap(r.Width,r.Height)){using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(r.Location,Point.Empty,r.Size);bmp.Save(fadeFile,System.Drawing.Imaging.ImageFormat.Png);}}catch{fadeFile=null;}
  cfg.DarkMode=!Theme.IsDark;try{Save();}catch{}
  try{
   var psi=new ProcessStartInfo{FileName=Application.ExecutablePath,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,UseShellExecute=true};
   if(fadeFile!=null)psi.Arguments="--theme-fade \""+fadeFile+"\" "+r.X+" "+r.Y+" "+r.Width+" "+r.Height;
   Process.Start(psi);
  }catch{}
  if(fadeFile==null){Application.Exit();return;}
  try{
   var overlay=new Form{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,StartPosition=FormStartPosition.Manual,Location=r.Location,Size=r.Size,BackColor=Color.Black};
   overlay.BackgroundImage=Image.FromFile(fadeFile);overlay.BackgroundImageLayout=ImageLayout.Stretch;overlay.Opacity=1;
   this.Hide();
   var t=new Timer{Interval=15};int step=0;
   t.Tick+=(s,e)=>{step++;overlay.Opacity=Math.Max(0,1-step/18f);if(step>=18){t.Stop();t.Dispose();overlay.Close();try{File.Delete(fadeFile);}catch{}Application.Exit();}};
   overlay.Shown+=(s,e)=>t.Start();overlay.Show();
  }catch{Application.Exit();}
 }
 HeroPanel BuildHeader(){
  var header=new HeroPanel{Dock=DockStyle.Top,Height=156};
  var mark=new LogoMark{Location=new Point(24,20),Size=new Size(44,44)};
  var over=new Label{Text="XINJE · LIVE ADDRESS MONITOR",AutoSize=true,ForeColor=Theme.Stage(170,120,98,90,116,153),BackColor=Color.Transparent,Font=new Font("Segoe UI",7.5f,FontStyle.Bold),Location=new Point(82,8)};
  var title=new GradientLabel{Text="信捷实时监控助手",Font=new Font("Microsoft YaHei UI",21.5f,FontStyle.Bold),Location=new Point(80,20),Size=new Size(540,46),From=Theme.Stage(70,50,45,231,242,255),To=Theme.Cyan};
  coverage.Text="直接读取已保存的 XDP 工程，按 PLC 型号容量整段展示已用、未使用与匿名地址范围。";
  coverage.AutoEllipsis=true;coverage.BackColor=Color.Transparent;coverage.ForeColor=Theme.Muted;coverage.Font=new Font("Microsoft YaHei UI",9.2f);
  coverage.Location=new Point(84,64);coverage.Size=new Size(840,22);
  var actions=new FlowLayoutPanel{Location=new Point(24,98),Height=42,Width=980,BackColor=Color.Transparent,WrapContents=true};
  headerActions=actions;
  project.ReadOnly=true;project.BorderStyle=BorderStyle.None;project.BackColor=Theme.Input;project.ForeColor=Theme.IsDark?Color.White:Theme.Text;project.Font=new Font("Microsoft YaHei UI",9.2f);
  var pathHost=InputHost(project,300,36);pathHost.Margin=new Padding(0,3,4,3);pathHostControl=pathHost;actions.Controls.Add(pathHost);
  actions.Controls.Add(Button("选择 .xdp",ChooseProject,true));
  actions.Controls.Add(Button("立即复查",()=>Scan()));
  actions.Controls.Add(Button("修复半角",()=>{string msg=ImeHalfWidthFixer.Fix();status.Text=msg;}));
  autoSave=new ToggleSwitch{Text="自动保存",Checked=cfg.AutoSave,Width=122,Height=30,Margin=new Padding(6,4,0,4),Font=new Font("Microsoft YaHei UI",9f)};
  autoSave.CheckedChanged+=(s,e)=>{cfg.AutoSave=autoSave.Checked;try{Save();}catch{}};actions.Controls.Add(autoSave);
  actions.Controls.Add(Label("间隔"));
  var intervalHost=new RoundedPanel{Fill=Theme.Input,BorderColor=Theme.Border,Radius=10,Width=126,Height=34,Margin=new Padding(2,4,4,4)};
  saveInterval=new NumericUpDown{Minimum=1,Maximum=86400,Value=cfg.AutoSaveSeconds>0?Math.Min(86400,cfg.AutoSaveSeconds):180,Width=66,Height=28,Location=new Point(10,4),BackColor=Theme.Input,ForeColor=Theme.Text,BorderStyle=BorderStyle.None,Font=new Font("Microsoft YaHei UI",9.5f,FontStyle.Bold),TextAlign=HorizontalAlignment.Center};
  saveInterval.ValueChanged+=(s,e)=>{cfg.AutoSaveSeconds=(int)saveInterval.Value;try{Save();}catch{}if(autoSaveTimer!=null)autoSaveTimer.Interval=Math.Max(1000,cfg.AutoSaveSeconds*1000);};
  intervalHost.Controls.Add(saveInterval);
  intervalHost.Controls.Add(new Label{Text="秒",AutoSize=true,ForeColor=Theme.Muted,BackColor=Theme.Input,Font=new Font("Microsoft YaHei UI",9f),Location=new Point(84,8)});
  actions.Controls.Add(intervalHost);
  watch=new ToggleSwitch{Text="保存后自动复查",Checked=true,Width=160,Height=30,Margin=new Padding(10,4,0,4),Font=new Font("Microsoft YaHei UI",9f)};
  actions.Controls.Add(watch);
  top=new ToggleSwitch{Text="迷你置顶",Width=112,Height=30,Margin=new Padding(8,4,0,4),Font=new Font("Microsoft YaHei UI",9f)};
  top.CheckedChanged+=(s,e)=>SetCompactMode(top.Checked);actions.Controls.Add(top);
  var live=new Label{Text="●  本地只读分析",AutoSize=true,BackColor=Color.Transparent,ForeColor=Theme.Green,Font=new Font("Microsoft YaHei UI",8.6f,FontStyle.Bold)};
  header.Controls.Add(mark);header.Controls.Add(over);header.Controls.Add(title);header.Controls.Add(coverage);header.Controls.Add(actions);header.Controls.Add(live);
  bool headerLaying=false;
  header.Resize+=(s,e)=>{
   if(headerLaying)return;headerLaying=true;
   try{
    coverage.Width=Math.Max(220,header.ClientSize.Width-110);
    actions.Width=Math.Max(360,header.ClientSize.Width-48);
    actions.WrapContents=true;
    // 按钮栏随窗口宽度自动换行，标题区高度跟着行数变化，任何尺寸下所有控件都在可视区域内。
    int prefH=actions.GetPreferredSize(new Size(actions.Width,0)).Height;
    actions.Height=Math.Max(42,prefH);
    int want=98+actions.Height+12;
    if(header.Height!=want)header.Height=want;
    live.Location=new Point(Math.Max(84,header.ClientSize.Width-live.Width-28),24);
   }finally{headerLaying=false;}
  };
  header.HandleCreated+=(s,e)=>{try{header.PerformLayout();}catch{}};
  return header;
 }
 Panel BuildStatusHost(){
  var host=new Panel{Dock=DockStyle.Bottom,Height=54,Padding=new Padding(20,7,20,8),BackColor=Theme.Bg};
  var card=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,0,16,0),Fill=Theme.Card,BorderColor=Theme.Border,Radius=13};
  var dot=new Label{Text="●",Dock=DockStyle.Left,Width=22,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Theme.Green,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",9f)};
  status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.BackColor=Color.Transparent;status.ForeColor=Theme.Muted;status.Font=new Font("Microsoft YaHei UI",9.2f);status.AutoEllipsis=true;status.Text="正在读取…";
  card.Controls.Add(status);card.Controls.Add(dot);
  host.Controls.Add(card);return host;
 }
 SidebarPanel BuildSidebar(){
  var sb=new SidebarPanel{Dock=DockStyle.Left,Width=224};
  var brand=new Panel{Dock=DockStyle.Top,Height=92,BackColor=Color.Transparent};
  brand.Controls.Add(new LogoMark{Location=new Point(20,20),Size=new Size(42,42)});
  brand.Controls.Add(new Label{Text="信捷监控",AutoSize=true,ForeColor=Theme.Text,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",15f,FontStyle.Bold),Location=new Point(76,15)});
  brand.Controls.Add(new Label{Text="XINJE MONITOR",AutoSize=true,ForeColor=Theme.Dim,BackColor=Color.Transparent,Font=new Font("Segoe UI",7.5f,FontStyle.Bold),Location=new Point(78,45)});
  var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=Color.Transparent,Padding=new Padding(14,2,10,4)};
  navPanel=nav;
  var bottom=new Panel{Dock=DockStyle.Bottom,Height=52,BackColor=Color.Transparent};
  bottom.Controls.Add(new Label{Text="●",AutoSize=true,ForeColor=Theme.Green,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",8f),Location=new Point(20,17)});
  bottom.Controls.Add(new Label{Text="v5.20.0 · 本地只读",AutoSize=true,ForeColor=Theme.Dim,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",8.2f),Location=new Point(26,15)});
  var modeBtn=new RoundedButton{Text=Theme.IsDark?"浅色":"深色",Width=58,Height=30,Location=new Point(150,11),Font=new Font("Microsoft YaHei UI",8.4f,FontStyle.Bold)};
  modeBtn.Click+=(s,e)=>SwitchThemeAnimated();
  bottom.Controls.Add(modeBtn);
  sb.Controls.Add(nav);sb.Controls.Add(brand);sb.Controls.Add(bottom);
  for(int i=0;i<pages.Count;i++){
   var tp=pages[i];
   if(i==0)nav.Controls.Add(NavGroup("工作空间"));
   if(i==4)nav.Controls.Add(NavGroup("地址区"));
   var nb=new NavButton{Text=tp.Text,Badge=NavBadge(tp.Text),Width=190,Height=36,Margin=new Padding(0,3,0,3)};
   nb.Click+=(s,e)=>{ShowPage(tp);};
   nav.Controls.Add(nb);navMap[tp]=nb;
   if(tp.Text=="全局变量表"){
    var sub=new BufferedPanel{Width=174,Height=0,Visible=false,BackColor=Theme.Bg,Margin=new Padding(18,0,0,3)};
    nav.Controls.Add(sub);AttachVarTableHover(nb,sub);
   }
  }
  return sb;
 }
 // 鼠标悬停在“全局变量表”导航上时，在它正下方以带圆点“•”的缩进列表向下展开本项目创建的每张变量表，点击切换查看。
 void FillVarSubMenu(NavButton nb,Panel sub){
  var tables=result.GlobalVarTables;
  string sig=selectedVarTableName+"|"+string.Join("|",tables.Select(t=>t.Name+":"+t.Variables.Count).ToArray());
  if(sub.Controls.Count>0&&sig==gvarSubBuiltSig)return;
  gvarSubBuiltSig=sig;
  sub.SuspendLayout();sub.Controls.Clear();
  int y=2;
  if(tables.Count==0){sub.Controls.Add(new Label{Text="（暂无用户变量表）",Location=new Point(8,y),Size=new Size(160,26),ForeColor=Theme.Dim,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",8.8f),TextAlign=ContentAlignment.MiddleLeft});y+=28;}
  foreach(var t in tables){
   bool cur=string.Equals(t.Name,selectedVarTableName,StringComparison.OrdinalIgnoreCase);
   var item=new Label{Text="• "+t.Name+"  ("+t.Variables.Count+")",Location=new Point(6,y),Size=new Size(166,28),ForeColor=cur?Theme.Cyan:Theme.Stage(120,102,92,180,195,222),BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",8.8f,cur?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.Hand,AutoEllipsis=true};
   var tt=t;
   item.MouseEnter+=(ss,ee)=>{item.ForeColor=Theme.Cyan;if(gvarSubTimer!=null)gvarSubTimer.Stop();};
   item.MouseLeave+=(ss,ee)=>{if(!string.Equals(selectedVarTableName,tt.Name,StringComparison.OrdinalIgnoreCase))item.ForeColor=Theme.Stage(120,102,92,180,195,222);};
   item.Click+=(ss,ee)=>{selectedVarTableName=tt.Name;BindGlobalVars();if(gvarPanel!=null)ShowPage(gvarPanel);};
   sub.Controls.Add(item);y+=30;
  }
  sub.Height=y+2;sub.ResumeLayout();
 }
 void AttachVarTableHover(NavButton nb,Panel sub){
  if(gvarSubTimer==null){
   gvarSubTimer=new Timer{Interval=260};
   gvarSubTimer.Tick+=(ts,te)=>{
    gvarSubTimer.Stop();
    if(!sub.Visible)return;
    Point cp=Cursor.Position;
    bool inBtn=nb.RectangleToScreen(nb.ClientRectangle).Contains(cp);
    bool inSub=sub.RectangleToScreen(sub.ClientRectangle).Contains(cp);
    if(!inBtn&&!inSub)sub.Visible=false;
   };
  }
  nb.MouseEnter+=(s,e)=>{FillVarSubMenu(nb,sub);sub.Visible=true;if(gvarSubTimer!=null)gvarSubTimer.Stop();};
  nb.MouseLeave+=(s,e)=>{if(gvarSubTimer!=null){gvarSubTimer.Stop();gvarSubTimer.Start();}};
  sub.MouseEnter+=(s,e)=>{if(gvarSubTimer!=null)gvarSubTimer.Stop();};
  sub.MouseLeave+=(s,e)=>{if(gvarSubTimer!=null){gvarSubTimer.Stop();gvarSubTimer.Start();}};
 } static Label NavGroup(string text){
  return new Label{Text=text,AutoSize=false,Width=188,Height=25,ForeColor=Theme.Dim,BackColor=Color.Transparent,Font=new Font("Microsoft YaHei UI",8.4f,FontStyle.Bold),TextAlign=ContentAlignment.BottomLeft,Margin=new Padding(8,10,0,2)};
 }
 static string NavBadge(string name){
  if(name.StartsWith("D区"))return "D";
  if(name.StartsWith("HD"))return "HD";
  if(name.StartsWith("CD"))return "CD";
  if(name.StartsWith("TD"))return "TD";
  if(name.StartsWith("C计"))return "C";
  if(name.StartsWith("T定"))return "T";
  if(name.StartsWith("M点"))return "M";
  if(name.StartsWith("HM"))return "HM";
  if(name=="检查结果")return "检";
  if(name=="工程符号")return "符";
  if(name=="全局变量表")return "变";
  if(name=="地址管理")return "址";
  return "·";
 }
 void ShowPage(Panel p){
  if(p==null)return;
  if(currentPage==p&&p.Visible){p.BringToFront();UpdateNavSelection();return;}
  if(pageAnimTimer!=null){try{pageAnimTimer.Stop();pageAnimTimer.Dispose();}catch{}pageAnimTimer=null;}
  if(pageAnimTarget!=null){try{pageAnimTarget.Region=null;}catch{}pageAnimTarget=null;}
  // 必须让页面完成一次完整布局，之后再用 Region 从中心向外圆形揭示。
  for(int i=0;i<pages.Count;i++)pages[i].Visible=(pages[i]==p);
  currentPage=p;
  p.PerformLayout();
  p.BringToFront();
  UpdateNavSelection();
  if(!IsHandleCreated||p.ClientSize.Width<10||p.ClientSize.Height<10)return;
  pageAnimTarget=p;int step=0;int total=18;int w=p.ClientSize.Width,h=p.ClientSize.Height;
  var t=new Timer{Interval=15};pageAnimTimer=t;
  t.Tick+=(s,e)=>{
   if(pageAnimTarget!=p){t.Stop();t.Dispose();return;}
   step++;float k=Math.Min(1f,step/(float)total);
   float ease=1f-(float)Math.Pow(1f-k,3f);
   int rw=Math.Max(2,(int)(w*ease)),rh=Math.Max(2,(int)(h*ease));int x=(w-rw)/2,y=(h-rh)/2;
   try{using(var path=new System.Drawing.Drawing2D.GraphicsPath()){path.AddEllipse(x,y,rw,rh);var old=p.Region;var reg=new Region(path);p.Region=reg;if(old!=null)old.Dispose();}}catch{}
   if(k>=1f){t.Stop();t.Dispose();try{p.Region=null;}catch{};if(pageAnimTimer==t)pageAnimTimer=null;if(pageAnimTarget==p)pageAnimTarget=null;}
  };
  t.Start();
 } void UpdateNavSelection(){foreach(var kv in navMap)kv.Value.Selected=(currentPage==kv.Key);}
 RoundedPanel InputHost(TextBox tb,int width,int height){
  var host=new RoundedPanel{Width=width,Height=height,Fill=Theme.Input,BorderColor=Theme.Border,Radius=10,Margin=new Padding(5,3,5,3)};
  tb.BorderStyle=BorderStyle.None;tb.BackColor=Theme.Input;tb.ForeColor=Theme.IsDark?Color.White:Theme.Text;tb.Font=new Font("Microsoft YaHei UI",9.2f);
  int th=tb.PreferredHeight;tb.Location=new Point(11,Math.Max(0,(height-th)/2));tb.Width=Math.Max(20,width-22);tb.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
  host.Controls.Add(tb);
  host.Resize+=(s,e)=>{tb.Width=Math.Max(20,host.Width-22);};
  return host;
 }
 Panel AddressPage(string title,DataGridView grid,string area){
  var panel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,10,16,14),Fill=Theme.Card,BorderColor=Theme.Border,Radius=18};
  var hint=new Label{Dock=DockStyle.Top,Height=50,ForeColor=Theme.Muted,BackColor=Theme.Card,Font=new Font("Microsoft YaHei UI",9f),Text="按 PLC 型号容量逐地址展示（D/HD/CD/TD 按字，M/HM/C/T 按点）；已用只按程序指令读写和全局变量映射判断，地址注释不计入已用。\r\n“地址注释”可直接编辑；拖动或按住 Shift 多选 → Ctrl+C 复制所选地址注释，选中起始行 → Ctrl+V 向下粘贴并写回工程。"};
  var mode=new DarkDropdown{Width=130,Height=36,Margin=new Padding(5,3,5,3)};mode.SetItems("全部","仅已用","仅未使用","仅匿名");
  var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=44,BackColor=Theme.Card};
  bar.Controls.Add(Label("显示"));bar.Controls.Add(mode);
  bar.Controls.Add(Label("定位地址"));var target=new TextBox();bar.Controls.Add(InputHost(target,122,36));
  Action jump=()=>{int n;string v=target.Text.Trim().ToUpperInvariant();if(v.StartsWith(area))v=v.Substring(area.Length);int lim=Engine.EffectiveMax(result,area,0,10);if(!int.TryParse(v,out n)||n<0||n>lim)throw new Exception("请输入有效的 "+area+" 地址（当前范围 0~"+lim+"）。");JumpAddress(grid,n);};
  bar.Controls.Add(Button("定位",jump,true));target.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;try{jump();}catch(Exception ex){MessageBox.Show(ex.Message);}}};
  bar.Controls.Add(Button("导出当前表",()=>ExportAddressTable(grid,area)));
  var summary=new Label{Dock=DockStyle.Top,Height=28,ForeColor=Theme.Cyan,BackColor=Theme.Card,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",9.1f,FontStyle.Bold),Text="正在读取地址统计…"};
  addressRows[grid]=new List<AddressListRow>();addressFilters[grid]=mode;addressSummaries[area]=summary;
  grid.ReadOnly=false;grid.SelectionMode=DataGridViewSelectionMode.CellSelect;grid.EditMode=DataGridViewEditMode.EditOnKeystrokeOrF2;
  grid.MultiSelect=true;
  var fastGrid=grid as FastGrid;
  if(fastGrid!=null){
   var tsel=new CellTextSelection(grid,(r,c)=>GridCellText(grid,r,c));textSelections[grid]=tsel;
   fastGrid.CopySelectedTextRequested=()=>tsel.Copy();
   fastGrid.CopyCommentsRequested=()=>CopyAddressComments(grid);fastGrid.PasteCommentsRequested=()=>PasteAddressComments(grid);fastGrid.CopyTextRequested=()=>CopySelectedCells(grid);
  }
  grid.VirtualMode=true;grid.Columns.Clear();
  grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Address",HeaderText="地址",FillWeight=70,ReadOnly=true});
  grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Status",HeaderText="状态",FillWeight=55,ReadOnly=true});
  grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Usage",HeaderText="使用情况（只读）",FillWeight=180,ReadOnly=true});
  grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Comment",HeaderText="地址注释（可直接编辑）",FillWeight=260,ReadOnly=false});
  grid.Columns[0].DefaultCellStyle.ForeColor=Theme.Stage(60,88,135,191,219,254);grid.Columns[0].DefaultCellStyle.Font=new Font("Microsoft YaHei UI",9.25f,FontStyle.Bold);
  grid.Columns[1].DefaultCellStyle.Font=new Font("Microsoft YaHei UI",9.25f,FontStyle.Bold);grid.Columns[1].DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
  grid.Columns[2].DefaultCellStyle.ForeColor=Theme.Muted;
  grid.CellValueNeeded+=(s,e)=>{
   List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view)||e.RowIndex<0||e.RowIndex>=view.Count)return;
   var row=view[e.RowIndex];switch(e.ColumnIndex){case 0:e.Value=row.Address;break;case 1:e.Value=row.Status;break;case 2:e.Value=row.Usage;break;case 3:e.Value=row.Comment;break;}
  };
  grid.CellValuePushed+=(s,e)=>{
   if(e.ColumnIndex!=3)return;List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view)||e.RowIndex<0||e.RowIndex>=view.Count)return;
   var row=view[e.RowIndex];string value=(Convert.ToString(e.Value)??"").Trim();if(value==(row.Comment??""))return;
   if(SaveComment(cfg.Project,row.Address,value))row.Comment=value;grid.InvalidateCell(e.ColumnIndex,e.RowIndex);
  };
  grid.CellFormatting+=(s,e)=>{
   if(e.RowIndex<0)return;List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view)||e.RowIndex>=view.Count)return;
   var row=view[e.RowIndex];if(row.Status=="匿名")e.CellStyle.BackColor=Theme.Stage(250,241,236,18,20,38);
   if(e.ColumnIndex==1){if(row.Status=="已用")e.CellStyle.ForeColor=Theme.Stage(55,120,95,103,232,249);else if(row.Status=="匿名")e.CellStyle.ForeColor=Theme.Stage(125,95,165,167,139,250);else e.CellStyle.ForeColor=Theme.Stage(125,105,94,134,239,172);}
  };
  mode.SelectedIndexChanged+=(s,e)=>{if(addressRows.ContainsKey(grid))ApplyAddressFilter(grid);};
  panel.Controls.Add(grid);panel.Controls.Add(bar);panel.Controls.Add(summary);panel.Controls.Add(hint);var page=Page(title,panel);
  return page;
 }
 void BindMap(DataGridView grid,List<AddressListRow> rows){addressRows[grid]=rows;ApplyAddressFilter(grid);}
 void ApplyAddressFilter(DataGridView grid){
  List<AddressListRow> rows;if(!addressRows.TryGetValue(grid,out rows))return;
  string mode="全部";DarkDropdown combo;if(addressFilters.TryGetValue(grid,out combo)&&combo.SelectedItem!=null)mode=combo.SelectedItem.ToString();
  IEnumerable<AddressListRow> view=rows;
  if(mode=="仅已用")view=rows.Where(r=>r.Status=="已用");
  else if(mode=="仅未使用")view=rows.Where(r=>r.Status=="可用");
  else if(mode=="仅匿名")view=rows.Where(r=>r.Status=="匿名");
  CellTextSelection oldSel;if(textSelections.TryGetValue(grid,out oldSel))oldSel.Clear();
  var list=view.ToList();addressView[grid]=list;grid.Rows.Clear();grid.RowCount=list.Count;grid.Invalidate();var fg=grid as FastGrid;if(fg!=null)fg.UpdateScrollbar();
  if(grid.Columns.Count==4){grid.Columns[0].FillWeight=70;grid.Columns[1].FillWeight=55;grid.Columns[2].FillWeight=180;grid.Columns[3].FillWeight=260;}
  grid.ReadOnly=false;foreach(DataGridViewColumn col in grid.Columns)col.ReadOnly=col.Name!="Comment";
 }
 void JumpAddress(DataGridView grid,int n){
  List<AddressListRow> rows;if(!addressRows.TryGetValue(grid,out rows))return;int index=n;if(index<0||index>=rows.Count)return;
  List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view))return;
  int vi=view.IndexOf(rows[index]);
  if(vi<0){DarkDropdown combo;if(addressFilters.TryGetValue(grid,out combo))combo.SelectedItem="全部";if(!addressView.TryGetValue(grid,out view))return;vi=view.IndexOf(rows[index]);}
  if(vi<0||vi>=grid.RowCount)return;
  grid.ClearSelection();grid.CurrentCell=grid.Rows[vi].Cells[0];grid.Rows[vi].Selected=true;grid.FirstDisplayedScrollingRowIndex=vi;
 }
 bool CopyAddressComments(DataGridView grid){
  List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view))return false;
  var indexes=new SortedSet<int>();bool commentColumnSelected=false;
  foreach(DataGridViewCell cell in grid.SelectedCells){
   if(cell.RowIndex>=0&&cell.RowIndex<view.Count)indexes.Add(cell.RowIndex);
   if(cell.ColumnIndex==3)commentColumnSelected=true;
  }
  if(grid.CurrentCell!=null&&grid.CurrentCell.RowIndex>=0&&grid.CurrentCell.RowIndex<view.Count){
   if(indexes.Count==0)indexes.Add(grid.CurrentCell.RowIndex);
   if(grid.CurrentCell.ColumnIndex==3)commentColumnSelected=true;
  }
  if(indexes.Count==0)return false;
  if(!commentColumnSelected)return false; // 非注释列交给通用单元格复制（变量名/使用情况/地址/状态均可 Ctrl+C）
  var values=new List<string>();foreach(int ri in indexes)values.Add(view[ri].Comment??"");
  string text=string.Join("\r\n",values);
  try{Clipboard.SetText(text);}catch(Exception ex){MessageBox.Show(this,"复制到剪贴板失败："+ex.Message,"复制注释失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);return true;}
  copiedComments=values;copiedClipboardText=text;
  status.Text="已复制 "+values.Count+" 条地址注释；选中目标起始行后按 Ctrl+V 向下粘贴";
  return true;
 }
 string GridCellText(DataGridView grid,int ri,int ci){
  List<AddressListRow> view;
  if(addressView.TryGetValue(grid,out view)&&ri>=0&&ri<view.Count){var row=view[ri];switch(ci){case 0:return row.Address??"";case 1:return row.Status??"";case 2:return row.Usage??"";case 3:return row.Comment??"";}}
  try{return Convert.ToString(grid.Rows[ri].Cells[ci].Value)??"";}catch{return "";}
 }
 // 所有表格通用：选中一个/多个单元格后按 Ctrl+C，按行列顺序以制表符/换行复制文本（可直接粘到 Excel）。
 bool CopySelectedCells(DataGridView grid){
  var cells=new List<DataGridViewCell>();
  foreach(DataGridViewCell c in grid.SelectedCells){if(c.RowIndex>=0&&c.ColumnIndex>=0)cells.Add(c);}
  if(cells.Count==0&&grid.CurrentCell!=null&&grid.CurrentCell.RowIndex>=0&&grid.CurrentCell.ColumnIndex>=0)cells.Add(grid.CurrentCell);
  if(cells.Count==0)return false;
  var sorted=cells.OrderBy(c=>c.RowIndex).ThenBy(c=>c.ColumnIndex).ToList();
  var sb=new StringBuilder();int lastRow=-1;
  foreach(var c in sorted){
   if(lastRow!=-1){if(c.RowIndex!=lastRow)sb.Append("\r\n");else sb.Append("\t");}
   sb.Append(GridCellText(grid,c.RowIndex,c.ColumnIndex));lastRow=c.RowIndex;
  }
  try{Clipboard.SetText(sb.ToString());}catch(Exception ex){MessageBox.Show(this,"复制到剪贴板失败："+ex.Message,"复制失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);return true;}
  try{status.Text="已复制所选单元格文字（"+sorted.Count+" 格）";}catch{}
  return true;
 }
 bool PasteAddressComments(DataGridView grid){
  List<AddressListRow> view;if(!addressView.TryGetValue(grid,out view)||grid.CurrentCell==null)return false;
  int start=grid.CurrentCell.RowIndex;if(start<0||start>=view.Count)return false;
  string clip;try{clip=Clipboard.GetText();}catch(Exception ex){status.Text="读取剪贴板失败："+ex.Message;return true;}
  bool internalMatch=copiedComments!=null&&copiedComments.Count>0&&string.Equals(clip,copiedClipboardText,StringComparison.Ordinal);
  if(!internalMatch&&grid.CurrentCell.ColumnIndex!=3)return false;
  List<string> values=null;
  if(internalMatch)values=new List<string>(copiedComments);
  else if(!string.IsNullOrEmpty(clip)){
   string normalized=clip.Replace("\r\n","\n").Replace('\r','\n');if(normalized.EndsWith("\n"))normalized=normalized.Substring(0,normalized.Length-1);
   values=normalized.Split('\n').Select(x=>x.TrimEnd('\t')).ToList();
  }
  if(values==null||values.Count==0)return false;
  int count=Math.Min(values.Count,view.Count-start);if(count<=0)return false;
  var changes=new Dictionary<string,string>();var targets=new List<KeyValuePair<AddressListRow,string>>();
  for(int i=0;i<count;i++){
   var row=view[start+i];string v=(values[i]??"").Trim();if((row.Comment??"")==v)continue;
   changes[row.Address]=v;targets.Add(new KeyValuePair<AddressListRow,string>(row,v));
  }
  if(changes.Count==0){status.Text="目标位置已有相同的地址注释，无需粘贴。";return true;}
  string err;if(!Engine.UpdateRegComments(cfg.Project,changes,out err)){MessageBox.Show(this,err,"粘贴注释失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);return true;}
  signature=Signature(); // 本次写回由工具自己完成，内存中的地址表已同步更新，不再触发自动复查刷新屏幕
  foreach(var kv in targets){var row=kv.Key;string v=kv.Value;if(v=="")result.AddressComments.Remove(row.Address);else result.AddressComments[row.Address]=v;row.Comment=v;}
  grid.Invalidate();
  string baseStatus="已粘贴 "+changes.Count+" 条地址注释并写回工程";
  if(count<values.Count)baseStatus+="（表格末尾不足，已忽略 "+(values.Count-count)+" 条）";
  QueueXdpProSync(cfg.Project,changes,baseStatus);
  return true;
 }
 // 注释修改先立即写回 .xdp；XDPPro 界面同步进入后台队列，工具界面不再等待同步完成。
 // 连续修改多个单元格时按地址合并（同一地址保留最后一次修改），由单个后台线程顺序推送给 XDPPro。
 void QueueXdpProSync(string project,IDictionary<string,string> changes,string baseStatus){
  if(changes==null||changes.Count==0)return;
  bool startWorker=false;
  lock(xdpBatchLock){
   foreach(var kv in changes)pendingXdpChanges[kv.Key]=kv.Value??"";
   xdpPendingBaseStatus=baseStatus??"已写回工程";
   if(!xdpWorkerRunning){xdpWorkerRunning=true;startWorker=true;}
  }
  if(!startWorker){try{status.Text=(baseStatus??"已写回工程")+"；已加入同步队列，等待 XDPPro 同步…";}catch{}return;}
  var t=new System.Threading.Thread(XdpSyncWorkerLoop);t.IsBackground=true;t.Start();
 }
 void UpdateStatusSafe(string text){
  try{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>{if(!IsDisposed)status.Text=text;}));}catch{}
 }
 void XdpSyncWorkerLoop(){
  while(true){
   Dictionary<string,string> batch;string baseStatus;string project;
   lock(xdpBatchLock){
    if(pendingXdpChanges.Count==0){xdpWorkerRunning=false;return;}
    batch=new Dictionary<string,string>(pendingXdpChanges,StringComparer.OrdinalIgnoreCase);pendingXdpChanges.Clear();
    baseStatus=xdpPendingBaseStatus;project=cfg.Project;
   }
   string res;
   try{
    string helper=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"XdpCommentSync.exe");
    if(!File.Exists(helper))res="未找到 XdpCommentSync.exe，未实时同步 XDPPro";
    else{
     bool running=false;try{running=Process.GetProcessesByName("XDPPro").Length>0;}catch{}
     if(!running)res="XDPPro 未运行，未实时同步";
     else{
      string tmp=Path.Combine(Path.GetTempPath(),"xdpcomment_batch_"+Guid.NewGuid().ToString("N")+".txt");
      var lines=new List<string>();foreach(var kv in batch)lines.Add(kv.Key+"\t"+Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Value??"")));
      File.WriteAllLines(tmp,lines,new UTF8Encoding(false));
      UpdateStatusSafe(baseStatus+"；后台正在同步 XDPPro（"+batch.Count+" 条）…");
      try{res=RunXdpProBatch(helper,project,tmp,batch.Count);}finally{try{File.Delete(tmp);}catch{}}
     }
    }
   }catch(Exception ex){res="XDPPro 后台同步失败："+ex.Message;}
   UpdateStatusSafe(baseStatus+"；"+res);
  }
 }
 string RunXdpProBatch(string helper,string project,string batchFile,int count){
  try{
   string args="--project "+QuoteArg(project)+" --batch-file "+QuoteArg(batchFile);
   var psi=new ProcessStartInfo(helper,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var p=Process.Start(psi)){
    int timeout=Math.Min(300000,Math.Max(15000,count*2500+5000));
    if(!p.WaitForExit(timeout)){try{p.Kill();}catch{}return "XDPPro 实时同步超时";}
    string output="";try{output=(p.StandardOutput.ReadToEnd()+" "+p.StandardError.ReadToEnd()).Trim();}catch{}
    if(p.ExitCode==0)return "已实时同步到 XDPPro 注释窗口";
    if(p.ExitCode==2)return "XDPPro 未打开该工程，未实时同步";
    if(p.ExitCode==3)return "XDPPro 未打开软元件注释窗口，实时同步未完成"+(string.IsNullOrEmpty(output)?"":"（"+output+"）");
    if(p.ExitCode==4)return "未能自动切到 XDPPro 的软元件注释页签，实时同步未完成（"+output+"）";
    if(output.Length>180)output=output.Substring(0,180)+"…";
    return "XDPPro 实时同步失败"+(string.IsNullOrEmpty(output)?"":"："+output);
   }
  }catch(Exception ex){return "XDPPro 实时同步失败："+ex.Message;}
 }
 async void AutoSaveProject(){
  if(autoSaving||autoSave==null||!autoSave.Checked||string.IsNullOrWhiteSpace(cfg.Project))return;
  autoSaving=true;
  try{
   string helper=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"XdpCommentSync.exe");
   if(!File.Exists(helper)){status.Text="定时保存失败：未找到 XdpCommentSync.exe";return;}
   status.Text="正在定时保存 XDPPro 工程…";
   string project=cfg.Project;
   string res=await Task.Run(()=>RunSaveProject(helper,project));
   status.Text=res;
  }finally{autoSaving=false;}
 }
 string RunSaveProject(string helper,string project){
  try{
   string args="--save-project --project "+QuoteArg(project);
   var psi=new ProcessStartInfo(helper,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var p=Process.Start(psi)){
    if(!p.WaitForExit(15000)){try{p.Kill();}catch{}return "定时保存超时，请检查 XDPPro 是否有弹窗";}
    string output="";try{output=(p.StandardOutput.ReadToEnd()+" "+p.StandardError.ReadToEnd()).Trim();}catch{}
    if(p.ExitCode==0)return "已定时保存 XDPPro 工程 "+DateTime.Now.ToString("HH:mm:ss");
    return "定时保存失败："+(string.IsNullOrEmpty(output)?"退出码 "+p.ExitCode:output);
   }
  }catch(Exception ex){return "定时保存失败："+ex.Message;}
 }
 void ExportAddressTable(DataGridView grid,string area){
  EnsureValid();List<AddressListRow> rows;if(!addressView.TryGetValue(grid,out rows))return;
  var lines=new List<string[]>{new[]{"地址","状态","使用情况","地址注释"}};
  foreach(var row in rows)lines.Add(new[]{row.Address,row.Status,row.Usage,row.Comment});
  SaveTextAuto(area+"区地址表.csv",Engine.Csv(lines),area+" 区地址表");
 }
 bool SaveComment(string project,string address,string value){
  string err;var changes=new Dictionary<string,string>{{address,value}};
  if(!Engine.UpdateRegComments(project,changes,out err)){MessageBox.Show(this,err,"保存注释失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
  signature=Signature(); // 自己写回工程后不触发2秒轮询整表刷新，保持当前滚动位置和选中单元格
  if(value=="")result.AddressComments.Remove(address);else result.AddressComments[address]=value;
  QueueXdpProSync(project,changes,"已写回工程（"+address+"）");
  return true;
 }
 static string QuoteArg(string s){return "\""+(s??"").Replace("\"","\\\"")+"\"";}
 // 不再经过系统“另存为”对话框：系统对话框在无写权限的目录会直接弹出权限错误。
 // 改为自动选择可写目录直接写文件，并在程序目录、文档、临时目录之间回退。
 static bool CanWriteDirectory(string dir){
  string probe=null;
  try{probe=Path.Combine(dir,".plcguard_write_"+Guid.NewGuid().ToString("N")+".tmp");using(File.Create(probe)){}return true;}
  catch{return false;}
  finally{try{if(probe!=null&&File.Exists(probe))File.Delete(probe);}catch{}}
 }
 List<string> ExportDirectories(){
  var dirs=new List<string>();
  try{if(!string.IsNullOrWhiteSpace(cfg.Project)){string p=Path.GetDirectoryName(cfg.Project);if(!string.IsNullOrWhiteSpace(p))dirs.Add(p);}}catch{}
  dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
  dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
  dirs.Add(AppDomain.CurrentDomain.BaseDirectory);
  dirs.Add(Path.GetTempPath());
  return dirs.Where(d=>!string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }
 static string AlternateExportPath(string path){
  return Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+Path.GetExtension(path));
 }
 void SaveTextAuto(string fileName,string content,string what){
  var errors=new List<string>();
  foreach(string dir in ExportDirectories()){
   if(!Directory.Exists(dir)||!CanWriteDirectory(dir))continue;
   string first=Path.Combine(dir,fileName);
   foreach(string path in new[]{first,AlternateExportPath(first)}){
    try{File.WriteAllText(path,content,new UTF8Encoding(false));MessageBox.Show(what+" 已导出：\r\n"+path,"导出成功",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
    catch(Exception ex){errors.Add(path+"："+ex.Message);}
   }
  }
  throw new InvalidOperationException("导出失败，没有找到可写目录：\r\n"+string.Join("\r\n",errors.Distinct().ToArray()));
 }
 void SaveReportAuto(string fileName,string what){
  var errors=new List<string>();
  foreach(string dir in ExportDirectories()){
   if(!Directory.Exists(dir)||!CanWriteDirectory(dir))continue;
   string first=Path.Combine(dir,fileName);
   foreach(string path in new[]{first,AlternateExportPath(first)}){
    try{Engine.Report(result,path);MessageBox.Show(what+" 已导出：\r\n"+path,"导出成功",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
    catch(Exception ex){errors.Add(path+"："+ex.Message);}
   }
  }
  throw new InvalidOperationException("导出失败，没有找到可写目录：\r\n"+string.Join("\r\n",errors.Distinct().ToArray()));
 }
 void AddressStatsPage(){
  var panel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,12,16,14),Fill=Theme.Card,BorderColor=Theme.Border,Radius=18};
  var hint=new Label{Dock=DockStyle.Top,Height=44,ForeColor=Theme.Muted,BackColor=Theme.Card,Font=new Font("Microsoft YaHei UI",9f),Text="地址管理概览按 PLC 型号容量和地址管理匿名区间统计：已用 / 匿名 / 可用（未使用且非匿名）三类互斥。\r\n匿名地址是程序自动管理或保留的区间，不能当作空闲地址；“来源”列区分工程手动配置与 XDPPro 型号默认配置。"};
  addrInfo.Dock=DockStyle.Top;addrInfo.Height=30;addrInfo.ForeColor=Theme.Cyan;addrInfo.BackColor=Theme.Card;addrInfo.Font=new Font("Microsoft YaHei UI",9.1f,FontStyle.Bold);addrInfo.AutoEllipsis=true;addrInfo.TextAlign=ContentAlignment.MiddleLeft;addrInfo.Text="正在读取地址管理信息…";
  panel.Controls.Add(stats);panel.Controls.Add(hint);panel.Controls.Add(addrInfo);Page("地址管理",panel);
 }
 void BindStats(){
  var list=Engine.BuildStats(result);stats.DataSource=list;
  Translate(stats,new[]{"区域","总地址范围","总点数","已用","已用最高","可用","可用最高","匿名","匿名地址范围","匿名来源"});
  if(stats.Columns.Count==10){stats.Columns[0].FillWeight=42;stats.Columns[1].FillWeight=110;stats.Columns[2].FillWeight=50;stats.Columns[3].FillWeight=42;stats.Columns[4].FillWeight=58;stats.Columns[5].FillWeight=45;stats.Columns[6].FillWeight=58;stats.Columns[7].FillWeight=55;stats.Columns[8].FillWeight=125;stats.Columns[9].FillWeight=110;}
  var byArea=new Dictionary<string,AddressStat>(StringComparer.OrdinalIgnoreCase);foreach(var s in list)byArea[s.Area]=s;
  foreach(var kv in addressSummaries){AddressStat s;if(byArea.TryGetValue(kv.Key,out s))kv.Value.Text=AddressSummary(s);else kv.Value.Text=kv.Key+" 区：无统计";}
  addrInfo.Text="型号："+(string.IsNullOrWhiteSpace(result.PlcModel)?"—":result.PlcModel)+(string.IsNullOrWhiteSpace(result.PlcSerial)?"":"（"+result.PlcSerial+"）")+"  ｜  容量："+(string.IsNullOrWhiteSpace(result.CapacitySource)?"—":result.CapacitySource)+"  ｜  匿名地址："+(string.IsNullOrWhiteSpace(result.AnonSource)?"—":result.AnonSource);
 }
 static string AddressSummary(AddressStat s){
  var sb=new StringBuilder();sb.Append(s.Area).Append(" 区：总 ").Append(s.Total).Append(" 个（").Append(s.Range).Append("）｜已用 ").Append(s.UsedCount);
  if(s.HighestUsed!="—")sb.Append("（最高 ").Append(s.HighestUsed).Append("）");
  sb.Append("｜可用(未用) ").Append(s.FreeCount);
  if(s.HighestFree!="—")sb.Append("（最高 ").Append(s.HighestFree).Append("）");
  sb.Append("｜匿名 ").Append(s.AnonCount);
  if(s.AnonRanges!="—")sb.Append("（").Append(s.AnonRanges).Append("）");
  return sb.ToString();
 }
 void GlobalVarPage(){var panel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(16,12,16,14),Fill=Theme.Card,BorderColor=Theme.Border,Radius=18};var hint=new Label{Dock=DockStyle.Top,Height=42,Text="按工程中创建的各张变量表分别显示（鼠标移到左侧“全局变量表”上会弹出子菜单）；映射地址计入各地址表已用范围，双击行看来源。",ForeColor=Theme.Muted,BackColor=Theme.Card,Font=new Font("Microsoft YaHei UI",9f)};gvarHint=hint;panel.Controls.Add(gvars);panel.Controls.Add(hint);gvarPanel=Page("全局变量表",panel);
   gvars.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0)return;var row=gvars.Rows[e.RowIndex].DataBoundItem as GlobalVarRow;if(row==null)return;MessageBox.Show("变量名："+row.Name+"\r\n类型："+row.VarType+"\r\n映射地址："+row.VarMap+"\r\n占用范围："+row.Range+"\r\n注释："+row.Comment+"\r\n\r\n来源："+row.Source,"全局变量");};
   gvars.SelectionMode=DataGridViewSelectionMode.CellSelect;gvars.MultiSelect=true;gvars.ReadOnly=true;
   var gfg=gvars as FastGrid;if(gfg!=null){
    var gsel=new CellTextSelection(gvars,(r,c)=>GridCellText(gvars,r,c));textSelections[gvars]=gsel;
    gfg.CopySelectedTextRequested=()=>gsel.Copy();
    gfg.CopyTextRequested=()=>CopySelectedCells(gvars);
   }
 }
 void BindGlobalVars(){
  CellTextSelection gs;if(textSelections.TryGetValue(gvars,out gs))gs.Clear();
  gvars.SuspendLayout();
  var tables=result.GlobalVarTables;
  var sourceVars=result.GlobalVars;string currentTable="";
  if(tables!=null&&tables.Count>0){
   if(string.IsNullOrEmpty(selectedVarTableName)||!tables.Any(q=>string.Equals(q.Name,selectedVarTableName,StringComparison.OrdinalIgnoreCase)))selectedVarTableName=tables[0].Name;
   var tbl=tables.FirstOrDefault(x=>string.Equals(x.Name,selectedVarTableName,StringComparison.OrdinalIgnoreCase))??tables[0];
   currentTable=tbl.Name;sourceVars=tbl.Variables;
  }
  var rows=sourceVars.Select(g=>new GlobalVarRow{Name=g.Name,VarType=g.VarType,VarMap=string.IsNullOrWhiteSpace(g.VarMap)?"—":g.VarMap,Range=string.IsNullOrEmpty(g.Area)?"—":g.Range,Comment=g.Comment,Source=g.Source}).ToList();
  gvars.DataSource=rows;Translate(gvars,new[]{"变量名","类型","映射地址","占用范围","注释","来源"});
  if(gvars.Columns.Count==6){gvars.Columns[0].FillWeight=110;gvars.Columns[1].FillWeight=70;gvars.Columns[2].FillWeight=70;gvars.Columns[3].FillWeight=80;gvars.Columns[4].FillWeight=90;gvars.Columns[5].FillWeight=120;}
  if(gvarHint!=null)gvarHint.Text=currentTable==""?"未找到用户变量表。":"当前变量表："+currentTable+"（"+rows.Count+" 个变量，共 "+tables.Count+" 张表）；映射地址计入各地址表已用范围，双击行看来源。鼠标移到左侧“全局变量表”上可切换其它表。";
  gvars.ResumeLayout(false);
 }
 void EnsureValid(){if(!valid||busy||Signature()!=signature)throw new InvalidOperationException("请先复查当前工程，读取失败或内容变化时不能导出旧结果。");}
 void ChooseProject(){using(var d=new OpenFileDialog{Filter="信捷 XDP 工程|*.xdp",FileName=cfg.Project})if(d.ShowDialog()==DialogResult.OK){cfg.Project=d.FileName;project.Text=cfg.Project;Save();Scan();}}
 void Save(){var tmp=configPath+".tmp";using(var s=File.Create(tmp))new XmlSerializer(typeof(Settings)).Serialize(s,cfg);if(File.Exists(configPath))File.Replace(tmp,configPath,null);else File.Move(tmp,configPath);}
 string Signature(){if(string.IsNullOrWhiteSpace(cfg.Project))return "";try{var f=new FileInfo(cfg.Project);return cfg.Project+":"+f.Length+":"+f.LastWriteTimeUtc.Ticks;}catch{return cfg.Project+":missing";}}
 Dictionary<DataGridView,GridScrollState> CaptureGridStates(){
  var d=new Dictionary<DataGridView,GridScrollState>();
  foreach(var g in new[]{findings,symbols,gvars,dmap,hdmap,cdmap,tdmap,cmap,tmap,mmap,hmmap}){
   try{
    var st=new GridScrollState();st.Top=g.FirstDisplayedScrollingRowIndex;st.Row=g.CurrentCell==null?-1:g.CurrentCell.RowIndex;st.Col=g.CurrentCell==null?0:g.CurrentCell.ColumnIndex;
    if(st.Row>=0&&st.Row<g.RowCount){
     List<AddressListRow> view;
     if(addressView.TryGetValue(g,out view)){if(st.Row<view.Count)st.Key=view[st.Row].Address;}
     else{object item=g.Rows[st.Row].DataBoundItem;if(item is GlobalVarRow)st.Key=((GlobalVarRow)item).Name;else if(item is Symbol)st.Key=((Symbol)item).Name;}
    }
    d[g]=st;
   }catch{}
  }
  return d;
 }
 void RestoreGridStates(Dictionary<DataGridView,GridScrollState> states){
  foreach(var kv in states){var g=kv.Key;var st=kv.Value;if(st==null)continue;try{
   int target=-1;List<AddressListRow> view;
   if(addressView.TryGetValue(g,out view)&&!string.IsNullOrEmpty(st.Key)){for(int i=0;i<view.Count;i++)if(string.Equals(view[i].Address,st.Key,StringComparison.OrdinalIgnoreCase)){target=i;break;}}
   else if(!string.IsNullOrEmpty(st.Key)){for(int i=0;i<g.RowCount;i++){object item=g.Rows[i].DataBoundItem;string key=item is GlobalVarRow?((GlobalVarRow)item).Name:(item is Symbol?((Symbol)item).Name:null);if(string.Equals(key,st.Key,StringComparison.OrdinalIgnoreCase)){target=i;break;}}}
   if(target<0&&st.Row>=0&&g.RowCount>0)target=Math.Min(st.Row,g.RowCount-1);
   if(target>=0&&target<g.RowCount){int col=Math.Min(st.Col,Math.Max(0,g.ColumnCount-1));g.CurrentCell=g.Rows[target].Cells[col];}else g.CurrentCell=null;
   if(g.RowCount>0){int top=st.Top<0?0:Math.Min(st.Top,g.RowCount-1);g.FirstDisplayedScrollingRowIndex=top;}
  }catch{}}
 }
 async void Scan(){if(busy)return;busy=true;valid=false;status.Text="正在读取已保存内容…";
  try{
   Result next=null;string usedSig=null;string p=cfg.Project;
   // 立即复查时如果工程恰好在保存/被写入，重试几次稳定读取，不再直接放弃并保留旧表。
   for(int attempt=0;attempt<3;attempt++){
    string before=Signature();p=cfg.Project;
    var candidate=await Task.Run(()=>Engine.Analyze(p,new string[0],""));
    if(p==cfg.Project&&before==Signature()){next=candidate;usedSig=before;break;}
    await Task.Delay(150);
   }
   if(next==null){signature="";status.Text="工程文件正在变化，等待下一次稳定读取。";return;}
   var gridStates=CaptureGridStates();
   result=next;signature=usedSig;valid=true;ShowFindings();symbols.DataSource=result.Symbols;Translate(symbols,new[]{"符号","地址","注释","来源"});BindGlobalVars();BindMap(dmap,Engine.BuildAddressList(result,"D"));BindMap(hdmap,Engine.BuildAddressList(result,"HD"));BindMap(cdmap,Engine.BuildAddressList(result,"CD"));BindMap(tdmap,Engine.BuildAddressList(result,"TD"));BindMap(cmap,Engine.BuildAddressList(result,"C"));BindMap(tmap,Engine.BuildAddressList(result,"T"));BindMap(mmap,Engine.BuildAddressList(result,"M"));BindMap(hmmap,Engine.BuildAddressList(result,"HM"));RestoreGridStates(gridStates);BindStats();
   int gaps=result.Findings.Count(f=>f.Level=="未覆盖");coverage.Text=string.Format((string.IsNullOrWhiteSpace(result.PlcModel)?"":result.PlcModel+" · ")+"{0} 个符号 · {7} 个全局变量（{8} 个已映射地址）· 程序段 {1}/{2} 已解析 · 指令 {3}/{4} 已识别 · {5} 项待复核 · {6} 项未覆盖｜容量与匿名地址见“地址管理”页",result.Symbols.Count,result.DecodedBlocks,result.Blocks.Count,result.Known,result.Lines,result.Findings.Count(f=>f.Level!="未覆盖"),gaps,result.GlobalVars.Count,result.GlobalVars.Count(g=>!string.IsNullOrEmpty(g.Area)));coverage.ForeColor=gaps>0?Theme.Yellow:Theme.Muted;
   status.Text="已更新 "+DateTime.Now.ToString("HH:mm:ss")+"  |  "+(watch.Checked?"每2秒检查文件变化":"自动复查已暂停")+"  |  结果为静态候选，需人工核对执行条件。";
  }catch(Exception ex){signature="";status.Text="读取失败，旧结果已失效："+ex.Message;coverage.Text="读取失败 / 不得据此判断地址占用";coverage.ForeColor=Theme.Red;findings.DataSource=null;symbols.DataSource=null;gvars.DataSource=null;stats.DataSource=null;dmap.DataSource=null;hdmap.DataSource=null;cdmap.DataSource=null;tdmap.DataSource=null;cmap.DataSource=null;tmap.DataSource=null;mmap.DataSource=null;hmmap.DataSource=null;addressRows.Clear();addrInfo.Text="读取失败 / 不得据此判断地址容量";foreach(var label in addressSummaries.Values)label.Text="读取失败，地址统计不可用";}
  finally{busy=false;}
 } void ShowFindings(){string q=filter.Text.Trim();findings.DataSource=result.Findings.Where(f=>q==""||string.Join(" ",new[]{f.Level,f.Kind,f.Address,f.Location,f.Detail}).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();Translate(findings,new[]{"级别","类型","地址","位置","详情"});if(findings.Columns.Count==5){findings.Columns[0].FillWeight=35;findings.Columns[1].FillWeight=65;findings.Columns[2].FillWeight=65;findings.Columns[3].FillWeight=130;findings.Columns[4].FillWeight=180;}foreach(DataGridViewRow row in findings.Rows){var f=row.DataBoundItem as Finding;if(f!=null)row.DefaultCellStyle.ForeColor=f.Level=="高"?Theme.Red:f.Level=="未覆盖"?Theme.Yellow:Theme.Stage(75,62,54,205,220,242);}}
 static void Translate(DataGridView g,string[] names){for(int i=0;i<g.Columns.Count&&i<names.Length;i++)g.Columns[i].HeaderText=names[i];}
 void SaveReport(){
  EnsureValid();SaveReportAuto("地址检查报告.csv","检查报告");
 }
}
public static class Program {
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0]=="--self-test")return Tests.Run();
  if(args.Length>=3&&args[0]=="--report"){try{var r=Engine.Analyze(args[1],args.Skip(3),"");Engine.Report(r,args[2]);Console.WriteLine("Symbols="+r.Symbols.Count+" Blocks="+r.Blocks.Count+" Findings="+r.Findings.Count);return 0;}catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}}
  try{string cp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml");if(File.Exists(cp))using(var st=File.OpenRead(cp)){var s=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(st);Theme.SetMode(s.DarkMode);}}catch{Theme.SetMode(false);}
  bool themeFade=false;int fx=0,fy=0,fw=0,fh=0;
  if(args.Length>=6&&args[0]=="--theme-fade"){themeFade=true;int.TryParse(args[2],out fx);int.TryParse(args[3],out fy);int.TryParse(args[4],out fw);int.TryParse(args[5],out fh);}
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var form=new MainForm();if(themeFade&&fw>300&&fh>300){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(fx,fy);form.Size=new Size(fw,fh);}
  Application.Run(form);return 0;
 }
}
}
