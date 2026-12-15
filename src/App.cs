using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace PLCGuard {
public class Settings { public string Project=""; public string Allowed=""; }
public class GlobalVarRow { public string Name{get;set;} public string VarType{get;set;} public string VarMap{get;set;} public string Range{get;set;} public string Comment{get;set;} public string Source{get;set;} }
public class RoundedButton : Button {
 public RoundedButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.FromArgb(35,104,160);ForeColor=Color.White;Cursor=Cursors.Hand;Padding=new Padding(12,2,12,2);}
 protected override void OnResize(EventArgs e){base.OnResize(e);using(var p=new System.Drawing.Drawing2D.GraphicsPath()){int r=10; p.AddArc(0,0,r,r,180,90);p.AddArc(Width-r,0,r,r,270,90);p.AddArc(Width-r,Height-r,r,r,0,90);p.AddArc(0,Height-r,r,r,90,90);p.CloseFigure();Region=new Region(p);}}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);BackColor=Color.FromArgb(23,126,190);}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);BackColor=Color.FromArgb(35,104,160);}
}
public class RoundedPanel : Panel {
 public Color Fill=Color.White; public int Radius=14;
 protected override void OnPaintBackground(PaintEventArgs e){using(var p=new System.Drawing.Drawing2D.GraphicsPath()){int r=Radius;p.AddArc(0,0,r,r,180,90);p.AddArc(Width-r,0,r,r,270,90);p.AddArc(Width-r,Height-r,r,r,0,90);p.AddArc(0,Height-r,r,r,90,90);p.CloseFigure();using(var b=new SolidBrush(Fill))e.Graphics.FillPath(b,p);}}
}
public class FastGrid : DataGridView {
 public FastGrid(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);}
}
public class MainForm:Form {
 Settings cfg=new Settings(); string configPath; Result result=new Result();bool busy=false,valid=false; string signature="";
 TextBox project=new TextBox(),filter=new TextBox();Label status=new Label(),coverage=new Label(); CheckBox watch=new CheckBox(),top=new CheckBox();
 DataGridView findings=Grid(),symbols=Grid(),stats=Grid(),dmap=Grid(),hdmap=Grid(),cdmap=Grid(),tdmap=Grid(),cmap=Grid(),tmap=Grid(),mmap=Grid(),hmmap=Grid(),gvars=Grid();TabControl tabs=new TabControl();Timer timer=new Timer();
 Label addrInfo=new Label();
 Dictionary<DataGridView,List<DRangeRow>> addressRows=new Dictionary<DataGridView,List<DRangeRow>>();
 Dictionary<DataGridView,ComboBox> addressFilters=new Dictionary<DataGridView,ComboBox>();
 Dictionary<string,Label> addressSummaries=new Dictionary<string,Label>(StringComparer.OrdinalIgnoreCase);
 static DataGridView Grid(){var g=new FastGrid{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,GridColor=Color.FromArgb(232,237,243),EnableHeadersVisualStyles=false};g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(238,244,249);g.ColumnHeadersDefaultCellStyle.ForeColor=Color.FromArgb(35,58,78);g.ColumnHeadersDefaultCellStyle.Font=new Font("Microsoft YaHei UI",9,FontStyle.Bold);g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(249,251,253);g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(211,232,247);g.DefaultCellStyle.SelectionForeColor=Color.FromArgb(20,45,70);return g;}
 static Button Button(string text,Action action){var b=new RoundedButton{Text=text,AutoSize=true,Height=34,Margin=new Padding(5)};b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"PLC 地址助手",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;}
 static Label Label(string text){return new Label{Text=text,AutoSize=true,Margin=new Padding(7,9,3,0)};}
 TabPage Page(string name,Control content){var p=new TabPage(name){Padding=new Padding(8)};p.Controls.Add(content);tabs.TabPages.Add(p);return p;}
 public MainForm(){
  Text="信捷实时监控助手 v5 · XD5 / XDP";Width=1360;Height=860;MinimumSize=new Size(1040,660);Font=new Font("Microsoft YaHei UI",9);StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(245,247,251);
  configPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml");
  try{Icon=new Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app.ico"));}catch{}
  try{if(File.Exists(configPath))using(var s=File.OpenRead(configPath))cfg=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(s);}catch(Exception ex){MessageBox.Show("设置读取失败，将使用空配置："+ex.Message);}
  var header=new Panel{Dock=DockStyle.Top,Height=134,Padding=new Padding(12)};
  var title=new Label{Text="信捷实时监控助手",Font=new Font(Font.FontFamily,20,FontStyle.Bold),Location=new Point(16,8),AutoSize=true};header.Controls.Add(title);
  coverage.Text="直接读取已保存的 XDP 工程，按 PLC 型号容量整段展示已用、未使用与匿名地址范围。";coverage.SetBounds(18,48,1280,24);coverage.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;coverage.AutoEllipsis=true;header.Controls.Add(coverage);
  var actions=new FlowLayoutPanel{Location=new Point(12,78),Height=45,Width=1310,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
  project.Width=680;project.ReadOnly=true;project.BorderStyle=BorderStyle.FixedSingle;project.BackColor=Color.White;project.Margin=new Padding(5,10,5,5);actions.Controls.Add(project);actions.Controls.Add(Button("选择 .xdp",ChooseProject));actions.Controls.Add(Button("立即复查",()=>Scan()));
  watch.Text="保存后自动复查";watch.Checked=true;watch.AutoSize=true;watch.Margin=new Padding(8,12,0,0);actions.Controls.Add(watch);
  top.Text="窗口置顶";top.AutoSize=true;top.Margin=new Padding(8,12,0,0);top.CheckedChanged+=(s,e)=>TopMost=top.Checked;actions.Controls.Add(top);header.Controls.Add(actions);
  tabs.Dock=DockStyle.Fill;Controls.Add(tabs);Controls.Add(header);
  status.Dock=DockStyle.Bottom;status.Height=44;status.Padding=new Padding(12,8,8,4);status.BackColor=Color.FromArgb(229,236,244);Controls.Add(status);
  var findingPanel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(8),Fill=Color.White};var ft=new FlowLayoutPanel{Dock=DockStyle.Top,Height=48};ft.Controls.Add(Label("筛选"));filter.Width=330;filter.Margin=new Padding(4,9,8,0);filter.TextChanged+=(s,e)=>ShowFindings();ft.Controls.Add(filter);ft.Controls.Add(Button("导出检查报告",()=>SaveReport()));ft.Controls.Add(Button("刷新",()=>Scan()));ft.Controls.Add(Label("双击结果查看完整位置与说明"));findingPanel.Controls.Add(findings);findingPanel.Controls.Add(ft);Page("检查结果",findingPanel);
  findings.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0){var f=findings.Rows[e.RowIndex].DataBoundItem as Finding;if(f!=null)MessageBox.Show(f.Address+"\r\n\r\n"+f.Location+"\r\n\r\n"+f.Detail,f.Kind);}};
  Page("工程符号",symbols);GlobalVarPage();
  AddressStatsPage();
  var dPage=AddressPage("D区地址表",dmap,"D");AddressPage("HD保持区地址表",hdmap,"HD");AddressPage("CD计数器值表",cdmap,"CD");AddressPage("TD定时器值表",tdmap,"TD");AddressPage("C计数器点表",cmap,"C");AddressPage("T定时器点表",tmap,"T");AddressPage("M点地址表",mmap,"M");AddressPage("HM保持点表",hmmap,"HM");tabs.SelectedTab=dPage;
  project.Text=cfg.Project;timer.Interval=2000;timer.Tick+=(s,e)=>{if(watch.Checked&&!busy){string sig=Signature();if(sig!=signature)Scan();}};timer.Start();Shown+=(s,e)=>Scan();
 }
 TabPage AddressPage(string title,DataGridView grid,string area){
  var panel=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8),BackColor=Color.White};
  var hint=new Label{Dock=DockStyle.Top,Height=54,ForeColor=Color.FromArgb(80,80,80),Text="地址范围按 PLC 型号容量整段展开（D/HD/CD/TD 按字，M/HM/C/T 按点），每10个地址一组；指令读写、全局变量映射与地址管理注释均计入已用。\r\n可用＝未被引用、未被映射，且不在匿名地址范围内的地址；匿名地址是地址管理中由程序自动管理或保留的区间，不能当作空闲地址。带“待核实”的可用地址受未知指令影响。"};
  var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=115,Margin=new Padding(5,9,5,0)};mode.Items.AddRange(new object[]{"全部","仅已用","仅未使用","仅匿名","待核实"});mode.SelectedIndex=0;
  var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=44};bar.Controls.Add(Label("显示"));bar.Controls.Add(mode);
  bar.Controls.Add(Label("定位地址"));var target=new TextBox{Width=110,Margin=new Padding(5,9,5,0)};bar.Controls.Add(target);
  Action jump=()=>{int n;string v=target.Text.Trim().ToUpperInvariant();if(v.StartsWith(area))v=v.Substring(area.Length);int lim=Engine.EffectiveMax(result,area,0,10);if(!int.TryParse(v,out n)||n<0||n>lim)throw new Exception("请输入有效的 "+area+" 地址（当前范围 0~"+lim+"）。");JumpAddress(grid,n);};
  bar.Controls.Add(Button("定位",jump));target.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;try{jump();}catch(Exception ex){MessageBox.Show(ex.Message);}}};
  bar.Controls.Add(Button("导出当前表",()=>ExportAddressTable(grid,area)));
  var summary=new Label{Dock=DockStyle.Top,Height=28,ForeColor=Color.FromArgb(25,72,102),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Text="正在读取地址统计…"};
  addressRows[grid]=new List<DRangeRow>();addressFilters[grid]=mode;addressSummaries[area]=summary;
  mode.SelectedIndexChanged+=(s,e)=>{if(addressRows.ContainsKey(grid))ApplyAddressFilter(grid);};
  panel.Controls.Add(grid);panel.Controls.Add(bar);panel.Controls.Add(summary);panel.Controls.Add(hint);var page=Page(title,panel);
  grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0)return;var row=grid.Rows[e.RowIndex].DataBoundItem as DRangeRow;if(row==null)return;
   using(var dialog=new Form{Text=row.Block+" 占用依据",Width=900,Height=620,StartPosition=FormStartPosition.CenterParent}){
    string detail="已用："+row.Used+"\r\n匿名地址："+row.Anon+"\r\n可用："+row.Available+"\r\n待核实："+row.Pending+"\r\n\r\n占用依据：\r\n"+(string.IsNullOrWhiteSpace(row.Source)?"—":row.Source.Replace("; ","\r\n"));
    dialog.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Font=Font,Text=detail});dialog.ShowDialog(this);
   }
  };
  return page;
 }
 void BindMap(DataGridView grid,List<DRangeRow> rows){addressRows[grid]=rows;ApplyAddressFilter(grid);}
 void ApplyAddressFilter(DataGridView grid){
  List<DRangeRow> rows;if(!addressRows.TryGetValue(grid,out rows))return;
  string mode="全部";ComboBox combo;if(addressFilters.TryGetValue(grid,out combo)&&combo.SelectedItem!=null)mode=combo.SelectedItem.ToString();
  IEnumerable<DRangeRow> view=rows;
  if(mode=="仅已用")view=rows.Where(r=>r.Used!="—");
  else if(mode=="仅未使用")view=rows.Where(r=>r.Available!="—");
  else if(mode=="仅匿名")view=rows.Where(r=>r.Anon!="—");
  else if(mode=="待核实")view=rows.Where(r=>r.Pending!="—");
  grid.DataSource=view.ToList();
  Translate(grid,new[]{"地址区间","已用地址","匿名地址","可用地址","占用指令与范围（双击展开）","待核实地址"});
  if(grid.Columns.Count==6){grid.Columns[0].FillWeight=45;grid.Columns[1].FillWeight=70;grid.Columns[2].FillWeight=70;grid.Columns[3].FillWeight=70;grid.Columns[4].FillWeight=150;grid.Columns[5].FillWeight=60;}
  foreach(DataGridViewRow row in grid.Rows){var r=row.DataBoundItem as DRangeRow;if(r==null)continue;if(r.Anon!="—")row.DefaultCellStyle.BackColor=Color.FromArgb(242,242,247);if(r.Used!="—")row.DefaultCellStyle.ForeColor=Color.FromArgb(25,50,75);else if(r.Anon!="—")row.DefaultCellStyle.ForeColor=Color.FromArgb(95,95,105);}
 }
 void JumpAddress(DataGridView grid,int n){
  List<DRangeRow> rows;if(!addressRows.TryGetValue(grid,out rows))return;int index=n/10;if(index<0||index>=rows.Count)return;
  DataGridViewRow visible=FindVisibleRow(grid,rows[index]);
  if(visible==null){ComboBox combo;if(addressFilters.TryGetValue(grid,out combo)){combo.SelectedItem="全部";visible=FindVisibleRow(grid,rows[index]);}}
  if(visible==null)return;grid.ClearSelection();visible.Selected=true;grid.FirstDisplayedScrollingRowIndex=visible.Index;grid.CurrentCell=visible.Cells[0];
 }
 static DataGridViewRow FindVisibleRow(DataGridView grid,DRangeRow target){
  foreach(DataGridViewRow row in grid.Rows)if(object.ReferenceEquals(row.DataBoundItem,target))return row;return null;
 }
 void ExportAddressTable(DataGridView grid,string area){
  EnsureValid();IEnumerable<DRangeRow> rows=grid.Rows.Cast<DataGridViewRow>().Select(r=>r.DataBoundItem as DRangeRow).Where(r=>r!=null).ToList();
  using(var d=ExportDialog("CSV 地址表|*.csv",area+"区地址表.csv","导出 "+area+" 区地址表"))if(d.ShowDialog()==DialogResult.OK){
   var lines=new List<string[]>{new[]{"地址区间","已用地址","匿名地址","可用地址","待核实地址","占用依据"}};
   foreach(var row in rows)lines.Add(new[]{row.Block,row.Used,row.Anon,row.Available,row.Pending,row.Source});
   WriteExport(d.FileName,Engine.Csv(lines),area+" 区地址表");
  }
 }
 // 默认打开到工程目录（通常是桌面上的工程文件夹），不再让 Windows 先落到可能无写权限的“文档”根目录。
 // 若工程目录不可写，依次回退到桌面、程序目录、临时目录，并通过写探测确认目录可写。
 static bool CanWriteDirectory(string dir){
  string probe=null;
  try{probe=Path.Combine(dir,".plcguard_write_"+Guid.NewGuid().ToString("N")+".tmp");using(File.Create(probe)){}return true;}
  catch{return false;}
  finally{try{if(probe!=null&&File.Exists(probe))File.Delete(probe);}catch{}}
 }
 string ExportDirectory(){
  var dirs=new List<string>();
  try{if(!string.IsNullOrWhiteSpace(cfg.Project)){string p=Path.GetDirectoryName(cfg.Project);if(!string.IsNullOrWhiteSpace(p))dirs.Add(p);}}catch{}
  dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
  dirs.Add(AppDomain.CurrentDomain.BaseDirectory);
  dirs.Add(Path.GetTempPath());
  foreach(string dir in dirs)if(!string.IsNullOrWhiteSpace(dir)&&Directory.Exists(dir)&&CanWriteDirectory(dir))return dir;
  return Path.GetTempPath();
 }
 SaveFileDialog ExportDialog(string filter,string fileName,string title){
  return new SaveFileDialog{Filter=filter,FileName=fileName,InitialDirectory=ExportDirectory(),Title=title,DefaultExt="csv",AddExtension=true,OverwritePrompt=true,RestoreDirectory=true};
 }
 void WriteExport(string path,string content,string what){
  try{File.WriteAllText(path,content,new UTF8Encoding(false));}
  catch(UnauthorizedAccessException){throw new InvalidOperationException("没有写入权限："+path+"\r\n请另选桌面、工程目录或其他可写文件夹。");}
  catch(IOException ex){throw new InvalidOperationException("写入失败："+path+"\r\n"+ex.Message);}
  MessageBox.Show(what+" 已导出：\r\n"+path,"导出成功",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void AddressStatsPage(){
  var panel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(8),Fill=Color.White};
  var hint=new Label{Dock=DockStyle.Top,Height=44,ForeColor=Color.FromArgb(80,80,80),Text="地址管理概览按 PLC 型号容量和地址管理匿名区间统计：已用 / 匿名 / 可用（未使用且非匿名）三类互斥。\r\n匿名地址是程序自动管理或保留的区间，不能当作空闲地址；“来源”列区分工程手动配置与 XDPPro 型号默认配置。"};
  addrInfo.Dock=DockStyle.Top;addrInfo.Height=30;addrInfo.ForeColor=Color.FromArgb(25,72,102);addrInfo.AutoEllipsis=true;addrInfo.TextAlign=ContentAlignment.MiddleLeft;addrInfo.Text="正在读取地址管理信息…";
  panel.Controls.Add(stats);panel.Controls.Add(hint);panel.Controls.Add(addrInfo);Page("地址管理",panel);
 }
 void BindStats(){
  var list=Engine.BuildStats(result);stats.DataSource=list;
  Translate(stats,new[]{"区域","总地址范围","总点数","已用数","已用最高","可用(未用)","可用最高","匿名","待核实","匿名地址范围","匿名来源"});
  if(stats.Columns.Count==11){stats.Columns[0].FillWeight=32;stats.Columns[1].FillWeight=75;stats.Columns[2].FillWeight=45;stats.Columns[3].FillWeight=42;stats.Columns[4].FillWeight=58;stats.Columns[5].FillWeight=55;stats.Columns[6].FillWeight=60;stats.Columns[7].FillWeight=40;stats.Columns[8].FillWeight=45;stats.Columns[9].FillWeight=155;stats.Columns[10].FillWeight=150;}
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
  sb.Append("｜待核实 ").Append(s.PendingCount);return sb.ToString();
 }
 void GlobalVarPage(){var panel=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(8),Fill=Color.White};var hint=new Label{Dock=DockStyle.Top,Height=42,Text="全局变量表中映射的地址会实时读取并计入各地址表的已用范围；双击一行查看来源。未在表中映射、仅在指令里出现的变量也会按变量名解析到对应地址。",ForeColor=Color.FromArgb(80,80,80)};panel.Controls.Add(gvars);panel.Controls.Add(hint);Page("全局变量表",panel);
  gvars.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0)return;var row=gvars.Rows[e.RowIndex].DataBoundItem as GlobalVarRow;if(row==null)return;MessageBox.Show("变量名："+row.Name+"\r\n类型："+row.VarType+"\r\n映射地址："+row.VarMap+"\r\n占用范围："+row.Range+"\r\n注释："+row.Comment+"\r\n\r\n来源："+row.Source,"全局变量");};
 }
 void BindGlobalVars(){var rows=result.GlobalVars.Select(g=>new GlobalVarRow{Name=g.Name,VarType=g.VarType,VarMap=string.IsNullOrWhiteSpace(g.VarMap)?"—":g.VarMap,Range=string.IsNullOrEmpty(g.Area)?"—":g.Range,Comment=g.Comment,Source=g.Source}).ToList();gvars.DataSource=rows;Translate(gvars,new[]{"变量名","类型","映射地址","占用范围","注释","来源"});if(gvars.Columns.Count==6){gvars.Columns[0].FillWeight=110;gvars.Columns[1].FillWeight=70;gvars.Columns[2].FillWeight=70;gvars.Columns[3].FillWeight=80;gvars.Columns[4].FillWeight=90;gvars.Columns[5].FillWeight=120;}}
 void EnsureValid(){if(!valid||busy||Signature()!=signature)throw new InvalidOperationException("请先复查当前工程，读取失败或内容变化时不能导出旧结果。");}
 void ChooseProject(){using(var d=new OpenFileDialog{Filter="信捷 XDP 工程|*.xdp",FileName=cfg.Project})if(d.ShowDialog()==DialogResult.OK){cfg.Project=d.FileName;project.Text=cfg.Project;Save();Scan();}}
 void Save(){var tmp=configPath+".tmp";using(var s=File.Create(tmp))new XmlSerializer(typeof(Settings)).Serialize(s,cfg);if(File.Exists(configPath))File.Replace(tmp,configPath,null);else File.Move(tmp,configPath);}
 string Signature(){if(string.IsNullOrWhiteSpace(cfg.Project))return "";try{var f=new FileInfo(cfg.Project);return cfg.Project+":"+f.Length+":"+f.LastWriteTimeUtc.Ticks;}catch{return cfg.Project+":missing";}}
 async void Scan(){if(busy)return;busy=true;valid=false;status.Text="正在读取已保存内容…";string before=Signature();string p=cfg.Project;
  try{var next=await Task.Run(()=>Engine.Analyze(p,new string[0],""));if(before!=Signature()||p!=cfg.Project){signature="";status.Text="工程文件正在变化，等待下一次稳定读取。";return;}
   result=next;signature=before;valid=true;ShowFindings();symbols.DataSource=result.Symbols;Translate(symbols,new[]{"符号","地址","注释","来源"});BindGlobalVars();BindMap(dmap,Engine.BuildDTable(result));BindMap(hdmap,Engine.BuildHDTable(result));BindMap(cdmap,Engine.BuildCDTable(result));BindMap(tdmap,Engine.BuildTDTable(result));BindMap(cmap,Engine.BuildCTable(result));BindMap(tmap,Engine.BuildTTable(result));BindMap(mmap,Engine.BuildMTable(result));BindMap(hmmap,Engine.BuildHMTable(result));BindStats();
   int gaps=result.Findings.Count(f=>f.Level=="未覆盖");coverage.Text=string.Format((string.IsNullOrWhiteSpace(result.PlcModel)?"":result.PlcModel+" · ")+"{0} 个符号 · {7} 个全局变量（{8} 个已映射地址）· 程序段 {1}/{2} 已解析 · 指令 {3}/{4} 已识别 · {5} 项待复核 · {6} 项未覆盖｜容量与匿名地址见“地址管理”页",result.Symbols.Count,result.DecodedBlocks,result.Blocks.Count,result.Known,result.Lines,result.Findings.Count(f=>f.Level!="未覆盖"),gaps,result.GlobalVars.Count,result.GlobalVars.Count(g=>!string.IsNullOrEmpty(g.Area)));coverage.ForeColor=gaps>0?Color.FromArgb(157,86,0):Color.FromArgb(25,72,102);
   status.Text="已更新 "+DateTime.Now.ToString("HH:mm:ss")+"  |  "+(watch.Checked?"每2秒检查文件变化":"自动复查已暂停")+"  |  结果为静态候选，需人工核对执行条件。";
   }catch(Exception ex){signature="";status.Text="读取失败，旧结果已失效："+ex.Message;coverage.Text="读取失败 / 不得据此判断地址占用";coverage.ForeColor=Color.Firebrick;findings.DataSource=null;symbols.DataSource=null;gvars.DataSource=null;stats.DataSource=null;dmap.DataSource=null;hdmap.DataSource=null;cdmap.DataSource=null;tdmap.DataSource=null;cmap.DataSource=null;tmap.DataSource=null;mmap.DataSource=null;hmmap.DataSource=null;addressRows.Clear();addrInfo.Text="读取失败 / 不得据此判断地址容量";foreach(var label in addressSummaries.Values)label.Text="读取失败，地址统计不可用";}
  finally{busy=false;}
 }
 void ShowFindings(){string q=filter.Text.Trim();findings.DataSource=result.Findings.Where(f=>q==""||string.Join(" ",new[]{f.Level,f.Kind,f.Address,f.Location,f.Detail}).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();Translate(findings,new[]{"级别","类型","地址","位置","详情"});if(findings.Columns.Count==5){findings.Columns[0].FillWeight=35;findings.Columns[1].FillWeight=65;findings.Columns[2].FillWeight=65;findings.Columns[3].FillWeight=130;findings.Columns[4].FillWeight=180;}foreach(DataGridViewRow row in findings.Rows){var f=row.DataBoundItem as Finding;if(f!=null)row.DefaultCellStyle.ForeColor=f.Level=="高"?Color.Firebrick:f.Level=="未覆盖"?Color.FromArgb(150,85,20):Color.FromArgb(25,50,75);}}
 static void Translate(DataGridView g,string[] names){for(int i=0;i<g.Columns.Count&&i<names.Length;i++)g.Columns[i].HeaderText=names[i];}
 void SaveReport(){
  EnsureValid();using(var d=ExportDialog("CSV 报告|*.csv","地址检查报告.csv","导出检查报告"))if(d.ShowDialog()==DialogResult.OK){
   try{Engine.Report(result,d.FileName);}
   catch(UnauthorizedAccessException){throw new InvalidOperationException("没有写入权限："+d.FileName+"\r\n请另选桌面、工程目录或其他可写文件夹。");}
   catch(IOException ex){throw new InvalidOperationException("写入失败："+d.FileName+"\r\n"+ex.Message);}
   MessageBox.Show("检查报告已导出：\r\n"+d.FileName,"导出成功",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
 }
}
public static class Program {
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0]=="--self-test")return Tests.Run();
  if(args.Length>=3&&args[0]=="--report"){try{var r=Engine.Analyze(args[1],args.Skip(3),"");Engine.Report(r,args[2]);Console.WriteLine("Symbols="+r.Symbols.Count+" Blocks="+r.Blocks.Count+" Findings="+r.Findings.Count);return 0;}catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}}
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());return 0;
 }
}
}
