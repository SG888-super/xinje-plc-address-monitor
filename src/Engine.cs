using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.IO.Compression;

namespace PLCGuard {
public class Finding {
 public string Level {get;set;} public string Kind {get;set;} public string Address {get;set;} public string Location {get;set;} public string Detail {get;set;}
 public Finding(string level,string kind,string address,string loc,string detail){Level=level;Kind=kind;Address=address;Location=loc;Detail=detail;}
}
public class Symbol { public string Name{get;set;} public string Address{get;set;} public string Note{get;set;} public string Source{get;set;} }
// 全局变量表中的一个变量：变量名 + 类型 + 映射地址（来自 globalvartablelist.xmd）
public class GlobalVar {
 public string Name{get;set;} public string VarType{get;set;} public string VarMap{get;set;} public string Comment{get;set;} public string Source{get;set;}
 public string TableName{get;set;}
 public string Area{get;set;} public int Start{get;set;} public int End{get;set;} public bool Bit{get;set;}
 public string Range{get{ if(string.IsNullOrEmpty(Area))return VarMap??"—";return Start==End?Area+Start:Area+Start+".."+Area+End; }}
 public Access ToAccess(string loc){int w=Bit?1:16;return new Access{Area=Area,Start=Start*w,End=End*w+(w-1),Write=false,Token=Name,Location=loc,Op="全局变量"};}
}
public class GlobalVarTable { public string Name{get;set;} public string Classify{get;set;} public List<GlobalVar> Variables=new List<GlobalVar>(); }
public class PouParam { public string Name,Classify,VarType; public PouParam(string name,string classify,string type){Name=name;Classify=classify;VarType=type;} }
public class PouDef { public string Name,Type,Language; public Dictionary<string,PouParam> Params=new Dictionary<string,PouParam>(StringComparer.OrdinalIgnoreCase); }
public class UserMember { public string Name,Type; public UserMember(string name,string type){Name=name;Type=type;} }
// 一个软元件地址区间（字地址按“字”计，位元件按“点”计）。
public class AddrSpan {
 public int Start,End;
 public AddrSpan(){} public AddrSpan(int start,int end){Start=start;End=end;}
 public bool Contains(int n){return n>=Start&&n<=End;}
}
public class Access {
 public string Area; public int Start,End; public bool Write; public string Token,Location,Op,SourceToken;
 public bool Overlaps(Access b){return Area==b.Area && Start<=b.End && b.Start<=End;}
 public string Range {
  get {
   string baseArea=Area.Split('.')[0];
   bool explicitBit=Token.IndexOf('.')>=0;
   bool bitArea=new[]{"X","Y","M","S","SM"}.Contains(baseArea)||Area.Contains(".contact")||explicitBit;
   if(explicitBit && Start==End)return Token;
   if(Area.Contains(".contact"))return Token;
   if(bitArea){
    int a=Start,b=End; if(baseArea=="X"||baseArea=="Y"){string sa=Convert.ToString(a,8), sb=Convert.ToString(b,8);return a==b?baseArea+sa:baseArea+sa+".."+baseArea+sb;}
    return a==b?baseArea+a:baseArea+a+".."+baseArea+b;
   }
   int ws=Start/16,we=End/16;
   return ws==we?baseArea+ws:baseArea+ws+".."+baseArea+we;
  }
 }
 public string RawRange {get{return Area+"["+Start+".."+End+" bit-offset]";}}
}
public class Result {
 public List<Finding> Findings=new List<Finding>(); public List<Symbol> Symbols=new List<Symbol>(); public List<Access> Accesses=new List<Access>();
 public List<GlobalVar> GlobalVars=new List<GlobalVar>(); public Dictionary<string,GlobalVar> VarByName=new Dictionary<string,GlobalVar>(StringComparer.OrdinalIgnoreCase);
  public List<GlobalVarTable> GlobalVarTables=new List<GlobalVarTable>();
  public Dictionary<string,GlobalVar> AllGlobalVars=new Dictionary<string,GlobalVar>(StringComparer.OrdinalIgnoreCase);
  public Dictionary<string,PouDef> Pous=new Dictionary<string,PouDef>(StringComparer.OrdinalIgnoreCase);
  public Dictionary<string,List<UserMember>> UserStructs=new Dictionary<string,List<UserMember>>(StringComparer.OrdinalIgnoreCase);
  // 寄存器注释（地址管理）里出现过的地址：用于判断项目实际地址范围，但不算作“已用占用”。
  public List<Access> CommentAddresses=new List<Access>();
  // 工程“软元件注释”中保存的地址 -> 注释文本（随工程保存实时刷新）。
  public Dictionary<string,string> AddressComments=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 // 各软元件区的项目实际最大地址（字地址按“字”计，位元件按“点”计）。由 FinalizeResult 综合计算。
 public Dictionary<string,int> AreaMax=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 // 各软元件区按本工程型号/地址管理配置确定的容量上限（整段展示用）。由 PlcCapacity 计算。
 public Dictionary<string,int> Capacity=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 // 地址管理中的“匿名地址”区间：程序自动管理/保留，不能当成用户可用的未使用地址。
 public Dictionary<string,List<AddrSpan>> Anonymous=new Dictionary<string,List<AddrSpan>>(StringComparer.OrdinalIgnoreCase);
 public string PlcModel="";
 public string PlcSerial="";
 // 容量和匿名地址的来源说明，用于界面与导出报告。
 public string CapacitySource=""; public string AnonSource="";
 public List<string> Blocks=new List<string>(); public int DecodedBlocks,UnparsedBlocks; public int Lines,Known,Unknown; public bool HasUns; public HashSet<string> UncertainAreas=new HashSet<string>();
 public void Add(string level,string kind,string addr,string loc,string detail){Findings.Add(new Finding(level,kind,addr,loc,detail));}
}
public class DRangeRow { public string Block{get;set;} public string Used{get;set;} public string Anon{get;set;} public string Available{get;set;} public string Source{get;set;} public string Comment{get;set;} }
// 地址表逐地址行：地址 / 状态 / 使用情况 / 可编辑的软元件注释。
public class AddressListRow { public string Address{get;set;} public string Status{get;set;} public string Usage{get;set;} public string Comment{get;set;} }
// “地址管理”概览中的一行统计。Used/Anon/Free 三类互斥，合计等于 Total。
public class AddressStat {
 public string Area{get;set;} public string Range{get;set;} public int Total{get;set;}
 public int UsedCount{get;set;} public string HighestUsed{get;set;}
 public int FreeCount{get;set;} public string HighestFree{get;set;}
 public int AnonCount{get;set;}
 public string AnonRanges{get;set;} public string Source{get;set;}
}
public class QtReader {
 byte[] b; public int P; public QtReader(byte[] data){b=data;}
 public int Int(){if(P+4>b.Length)throw new InvalidDataException("记录被截断"); int v=(b[P]<<24)|(b[P+1]<<16)|(b[P+2]<<8)|b[P+3]; P+=4;return v;}
 public string Str(){int n=Int();if(n==-1)return "";if(n<0 || n%2!=0 || n>b.Length-P)throw new InvalidDataException("无效字符串长度");string s=Encoding.BigEndianUnicode.GetString(b,P,n);P+=n;return s;}
 public byte[] Bytes(){int n=Int();if(n<0||n>b.Length-P)throw new InvalidDataException("无效记录长度");byte[] v=new byte[n];Buffer.BlockCopy(b,P,v,0,n);P+=n;return v;}
 public bool End{get{return P==b.Length;}}
}
public static class Engine {
 static Regex address=new Regex(@"^(?:K([1-8]))?(SM|SD|HD|CD|TD|HM|X|Y|M|S|C|T|D|R|V|Z)(\d+)(?:\.([0-9A-F]))?$",RegexOptions.IgnoreCase);
 // 未知型号时的保守兜底（XD5 / XL5 系列的物理容量）。已知型号由 PlcCapacity 按 ModelCatalog 赋值。
 static Dictionary<string,int> limits=new Dictionary<string,int>{{"X",255},{"Y",255},{"M",69999},{"HM",11999},{"S",4095},{"SM",8511},{"SD",8511},{"HD",24999},{"D",69999},{"CD",4999},{"TD",4999},{"R",32767},{"T",4999},{"C",4999},{"V",7},{"Z",7}};
 public static Access Addr(string text,int words,bool bit,bool write,string loc,string op){
  var m=address.Match(text);if(!m.Success)return null;string area=m.Groups[2].Value.ToUpperInvariant();int n;
  try{n=Convert.ToInt32(m.Groups[3].Value,area=="X"||area=="Y"?8:10);}catch{return null;}
  bool bits= new[]{"X","Y","M","HM","S","SM","C","T"}.Contains(area); int width=bits?1:16;
  if((m.Groups[1].Success&&!bits)||(m.Groups[4].Success&&area!="D"&&area!="HD"))return null;
  int start=n*width, len=bits?Math.Max(1,words):words*16;
  if(m.Groups[1].Success)len=int.Parse(m.Groups[1].Value)*4;
  else if(m.Groups[4].Success){start+=Convert.ToInt32(m.Groups[4].Value,16);len=1;}
  else if((area=="T"||area=="C")&&bit){len=1;start=n;}
  return new Access{Area=area,Start=start,End=start+len-1,Write=write,Token=text.ToUpperInvariant(),Location=loc,Op=op};
 }
 // 在全局变量表中查找变量名（容忍 :=、=>、|、(、) 等功能块参数前缀）。
 static GlobalVar LookupVar(Result r,string token){
  if(string.IsNullOrEmpty(token))return null;GlobalVar gv;
  if(r.VarByName.TryGetValue(token,out gv))return gv;
  string t=token.TrimStart(':','=','>','<','|','(',')',';',',').Trim();
  return r.VarByName.TryGetValue(t,out gv)?gv:null;
 }
 static Access VarAccess(GlobalVar gv,bool write,string loc,string op,string token){int w=gv.Bit?1:16;return new Access{Area=gv.Area,Start=gv.Start*w,End=gv.End*w+(w-1),Write=write,Token=token,Location=loc,Op=op};}
 // 解析数组变量的单个元素，例如“钻孔1位置组[1]”：按元素类型宽度换算为映射区间内的子区间。
 // 元素宽度取自变量声明的元素类型（DINT[20] 的元素是 DINT，占 2 字），下标从 0 开始。
 static Access IndexedVarAccess(Result r,string token,bool write,string loc,string op){
  var im=Regex.Match(token??"",@"^(?<name>[^\[\]]+)\[(?<idx>\d+)\]$");
  if(!im.Success)return null;
  GlobalVar b;
  if(!r.VarByName.TryGetValue(im.Groups["name"].Value.Trim(),out b)||string.IsNullOrEmpty(b.Area))return null;
  int idx; if(!int.TryParse(im.Groups["idx"].Value,out idx)||idx<0)return null;
  var am=Regex.Match((b.VarType??"").Trim(),@"^(?<elem>.+?)\[(?<cnt>\d+)\]$");
  if(!am.Success||b.Bit)return null;
  int count; if(!int.TryParse(am.Groups["cnt"].Value,out count)||count<=0)return null;
  int ew=Math.Max(1,TypeWords(r,am.Groups["elem"].Value));
  int total=b.End-b.Start+1;
  if(total!=ew*count&&b.Start==b.End)total=ew*count;
  if(idx*ew+ew>total)return null;
  int startWord=b.Start+idx*ew,endWord=startWord+ew-1;
  return new Access{Area=b.Area,Start=startWord*16,End=endWord*16+15,Write=write,Token=token,Location=loc,Op=op};
 }
 static void AddAccess(Result r,string token,int words,bool bit,bool write,string loc,string op){
  if(Regex.IsMatch(token,@"^(?:K-?\d+|H(?!D\d)[0-9A-F]+|E[+-]?[\d.]+(?:E[+-]?\d+)?)$",RegexOptions.IgnoreCase))return;
  Access a;GlobalVar gv=LookupVar(r,token);
  if(gv!=null){a=VarAccess(gv,write,loc,op,token+"("+gv.Range+")");}
  else{a=IndexedVarAccess(r,token,write,loc,op);if(a==null)a=Addr(token,words,bit,write,loc,op);}
  if(a==null){
   // 同一个未映射符号（例如未映射地址的全局 BOOL 变量）可能在 OUT 指令和 FB 引脚里各出现一次，只登记一次未覆盖。
   if(!r.Findings.Any(f=>f.Kind=="操作数"&&string.Equals(f.Address,token,StringComparison.OrdinalIgnoreCase))){Uncertain(r,new[]{token});r.Add("未覆盖","操作数",token,loc,"符号、变址或不支持的地址形式；未推断读写范围。");}
   return;
  }
  r.Accesses.Add(a);string area=a.Area.Split('.')[0];bool bitArea=new[]{"X","Y","M","HM","S","SM","C","T"}.Contains(area);
  int end=a.End/(bitArea||a.Area.Contains(".contact")?1:16);
  // 已移除固定型号上限的“地址越界”报警，避免把 D40000、D48044 这类真实使用地址误报为越界；
  // 地址范围由型号容量（PlcCapacity）决定，实际地址超过容量时 BuildAddressTable 会自动扩展。
  if((area=="C"||area=="CD")&&end>=200&&!a.Area.Contains(".contact"))r.Add("未覆盖","32位计数器",token,loc,"C200~C255 的宽度及相邻布局需按具体指令核对。");
 }
 public static string Decode(byte[] b){
  if(b.Length>1&&b[0]==255&&b[1]==254)return Encoding.Unicode.GetString(b,2,b.Length-2);
  if(b.Length>1&&b[0]==254&&b[1]==255)return Encoding.BigEndianUnicode.GetString(b,2,b.Length-2);
  try{return new UTF8Encoding(false,true).GetString(b).TrimStart('\uFEFF');}catch{return Encoding.GetEncoding(936).GetString(b);}
 }
 static byte[] Rc4(byte[] data,byte[] key){var s=Enumerable.Range(0,256).ToArray();int j=0;for(int i=0;i<256;i++){j=(j+s[i]+key[i%key.Length])&255;int t=s[i];s[i]^=s[j];s[j]^=s[i];s[i]^=s[j];}int x=0; j=0;var o=new byte[data.Length];for(int n=0;n<data.Length;n++){x=(x+1)&255;j=(j+s[x])&255;int t=s[x];s[x]^=s[j];s[j]^=s[x];s[x]^=s[j];o[n]=(byte)(data[n]^s[(s[x]+s[j])&255]);}return o;}
 // Read contiguous Qt strings per ladder instruction; never skip an opcode by whitelist.
 static bool QtString(byte[] b,int pos,out string value,out int end){
  value=null;end=pos;if(pos<0||pos+4>b.Length)return false;
  int n=(b[pos]<<24)|(b[pos+1]<<16)|(b[pos+2]<<8)|b[pos+3];
  if(n<=0||n>65536||(n&1)!=0||pos+4+n>b.Length)return false;
  value=Encoding.BigEndianUnicode.GetString(b,pos+4,n);end=pos+4+n;
  return value.All(c=>c>=32||c=='\t');
 }
 public static string DecodeProgram(byte[] b){
  var q=new QtReader(b);int magic=q.Int();q.Str();int mode=q.Int();int count=q.Int();
  if(count<0||count>100000)throw new InvalidDataException("程序记录数无效");
  var lines=new List<string>();
  if(magic==unchecked((int)0xACA12385)){
   for(int i=0;i<count;i++)lines.Add(q.Str());
   if(!q.End)throw new InvalidDataException("指令程序尾部未识别");
   return string.Join("\r\n",lines);
  }
  if(magic!=0x0ACA1785)throw new InvalidDataException("未知程序格式");
  for(int i=q.P;i+4<=b.Length;){
   string op;int end;
   if(!QtString(b,i,out op,out end)||!Regex.IsMatch(op,@"^[A-Z][A-Z=<>]*$")){i++;continue;}
   var args=new List<string>();string arg;int next;
   while(QtString(b,end,out arg,out next)){args.Add(arg);end=next;}
   lines.Add(op+(args.Count>0?" "+string.Join(" ",args):""));i=end;
  }
  if(lines.Count==0&&count>0)throw new InvalidDataException("未提取到梯形图指令");
  return string.Join("\r\n",lines);
 }
 static string DecodePgm(byte[] payload){
  try{return DecodeProgram(Convert.FromBase64String(Encoding.ASCII.GetString(Rc4(payload,Encoding.ASCII.GetBytes("unisys")))));}catch{return null;}
 }
 public static byte[] ReadStable(string path){using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
  if(f.Length>64*1024*1024)throw new InvalidDataException("文件超过64MB限制");byte[] b=new byte[(int)f.Length];int p=0,n;while(p<b.Length&&(n=f.Read(b,p,b.Length-p))>0)p+=n;if(p!=b.Length)throw new IOException("文件正在保存，请稍后复查");return b;}}
 // 变量类型 -> 占用的字数（字元件按 16 位字计）；未列出但有映射的按 1 字。
 static int VarWords(string type){
  if(string.IsNullOrWhiteSpace(type))return 1;
  string t=Regex.Replace(type,@"\[.*\]$","").Trim().ToUpperInvariant();
  if(t=="DINT"||t=="UDINT"||t=="REAL"||t=="DWORD"||t=="LINT"||t=="ULINT"||t=="LREAL"||t=="QWORD")return 2;
  if(t=="INT"||t=="UINT"||t=="WORD"||t=="BYTE"||t=="BOOL"||t=="BIT")return 1;
  if(t.StartsWith("STRING"))return 1;
  return 1;
 }
 // 基础类型、数组、STRING 和结构体类型占用的字数（位元件按点计）。
 static bool TypeIsBit(string type){string t=(type??"").Trim();return string.Equals(t,"BIT",StringComparison.OrdinalIgnoreCase)||string.Equals(t,"BOOL",StringComparison.OrdinalIgnoreCase);}
 static int TypeWords(Result r,string type){return TypeWords(r,type,0);}
 static int TypeWords(Result r,string type,int depth){
  if(string.IsNullOrWhiteSpace(type)||depth>8)return 1;
  string t=Regex.Replace(type.Trim(),@"\s+","");
  var am=Regex.Match(t,@"^(.+?)\[(\d+)\]$");
  if(am.Success){int n;if(int.TryParse(am.Groups[2].Value,out n)&&n>0)return TypeWords(r,am.Groups[1].Value,depth+1)*n;}
  var sm=Regex.Match(t.ToUpperInvariant(),@"^STRING(?:\((\d*)\))?$");
  if(sm.Success){int len=80;if(sm.Groups[1].Success&&sm.Groups[1].Value!=""){int v;if(int.TryParse(sm.Groups[1].Value,out v))len=v;}return Math.Max(1,(len+1)/2);}
  string u=t.ToUpperInvariant();
  if(u=="BIT"||u=="BOOL"||u=="SINT"||u=="USINT"||u=="BYTE"||u=="INT"||u=="UINT"||u=="WORD")return 1;
  if(u=="DINT"||u=="UDINT"||u=="REAL"||u=="DWORD")return 2;
  if(u=="LINT"||u=="ULINT"||u=="LREAL"||u=="LWORD"||u=="QWORD")return 4;
  List<UserMember> members;
  if(r.UserStructs.TryGetValue(t,out members)){int total=0;foreach(var m in members)total+=TypeWords(r,m.Type,depth+1);return Math.Max(1,total);}
  return 1;
 }
 // 把 VarMap（D9000 / HD1020 / [D720,D799]）解析为区域、起止字地址。返回是否解析成功。
 static bool ParseVarMap(string map,out string area,out int start,out int end){
  area="";start=0;end=0;if(string.IsNullOrWhiteSpace(map))return false;
  string t=map.Trim().ToUpperInvariant();
  var range=Regex.Match(t,@"^\[\s*([A-Z]+)(\d+)\s*,\s*([A-Z]*)(\d+)\s*\]$",RegexOptions.IgnoreCase);
  if(range.Success){
   area=range.Groups[1].Value.ToUpperInvariant();
   bool oct=area=="X"||area=="Y";
   int a=oct?Convert.ToInt32(range.Groups[2].Value,8):int.Parse(range.Groups[2].Value);
   int b=oct?Convert.ToInt32(range.Groups[4].Value,8):int.Parse(range.Groups[4].Value);
   start=Math.Min(a,b);end=Math.Max(a,b);return true;
  }
  var one=Regex.Match(t,@"^(HD|CD|TD|HCD|D|M|HM|X|Y|S|SM|T|C|R|V|Z)(\d+)$",RegexOptions.IgnoreCase);
  if(one.Success){area=one.Groups[1].Value.ToUpperInvariant();int v=(area=="X"||area=="Y")?Convert.ToInt32(one.Groups[2].Value,8):int.Parse(one.Groups[2].Value);start=end=v;return true;}
  return false;
 }
 static readonly string[] AnonAreas=new[]{"D","HD","CD","TD","M","HM","C","T"};
 static Dictionary<string,List<AddrSpan>> NewAnonMap(){
  var map=new Dictionary<string,List<AddrSpan>>(StringComparer.OrdinalIgnoreCase);
  foreach(string area in AnonAreas)map[area]=new List<AddrSpan>();
  return map;
 }
 static void AddAnon(Dictionary<string,List<AddrSpan>> map,string area,int start,int end){
  area=(area??"").ToUpperInvariant(); if(!AnonAreas.Contains(area))return;
  if(start>end){int t=start;start=end;end=t;} if(end<0)return; if(start<0)start=0;
  List<AddrSpan> list; if(!map.TryGetValue(area,out list)){list=new List<AddrSpan>();map[area]=list;}
  list.Add(new AddrSpan(start,end));
 }
 // 地址管理中 T 与 TD、C 与 CD 是成对设置的，任一侧有匿名区间时另一侧同步显示。
 static void MirrorCT(Dictionary<string,List<AddrSpan>> map){
  foreach(string[] pair in new[]{new[]{"CD","C"},new[]{"TD","T"}}){
   string src=pair[0],dst=pair[1];
   if((!map.ContainsKey(dst)||map[dst].Count==0)&&map.ContainsKey(src)&&map[src].Count>0)map[dst]=new List<AddrSpan>(map[src]);
   if((!map.ContainsKey(src)||map[src].Count==0)&&map.ContainsKey(dst)&&map[dst].Count>0)map[src]=new List<AddrSpan>(map[dst]);
  }
 }
 static void NormalizeAnon(Dictionary<string,List<AddrSpan>> map){
  MirrorCT(map);
  foreach(string area in map.Keys.ToList()){
   var list=map[area].Where(s=>s.End>=0).OrderBy(s=>s.Start).ThenBy(s=>s.End).ToList();
   var merged=new List<AddrSpan>();
   foreach(var s in list){
    int start=Math.Max(0,s.Start),end=s.End;
    if(merged.Count>0&&start<=merged[merged.Count-1].End+1){if(end>merged[merged.Count-1].End)merged[merged.Count-1].End=end;}
    else merged.Add(new AddrSpan(start,end));
   }
   map[area]=merged;
  }
 }
 static Dictionary<string,List<AddrSpan>> ParseAnonSpecs(IEnumerable<string> specs){
  var map=NewAnonMap();
  foreach(string spec in specs){
   if(string.IsNullOrWhiteSpace(spec))continue;
   var m=Regex.Match(spec.Trim(),@"^([A-Za-z]+)\s*(\d+)\s*[-–—~]\s*(?:([A-Za-z]+)\s*)?(\d+)$");
   if(!m.Success)continue;
   string area=m.Groups[1].Value.ToUpperInvariant();
   if(!AnonAreas.Contains(area))continue;
   if(m.Groups[3].Success&&!string.Equals(m.Groups[3].Value,area,StringComparison.OrdinalIgnoreCase))continue;
   int start,end; if(!int.TryParse(m.Groups[2].Value,out start)||!int.TryParse(m.Groups[4].Value,out end))continue;
   AddAnon(map,area,start,end);
  }
  NormalizeAnon(map); return map;
 }
 // 读取工程 plcanon.xmd：bAuto 表示地址管理是否处于“自动”模式；自动模式按型号默认匿名区间，
 // 手动模式使用工程保存的区间（手动表为空表示没有匿名地址，不等于使用默认值）。
 static Dictionary<string,List<AddrSpan>> ReadAnonXml(System.Xml.XmlDocument doc,out bool hasMode,out bool auto){
  var map=NewAnonMap(); hasMode=false; auto=false;
  var modeNode=doc.SelectSingleNode("//bAuto");
  if(modeNode!=null){hasMode=true;string v=(modeNode.InnerText??"").Trim();auto=string.Equals(v,"true",StringComparison.OrdinalIgnoreCase)||v=="1";}
  foreach(System.Xml.XmlNode ra in doc.SelectNodes("//RegAnonAddr")){
   var an=ra.SelectSingleNode("sRegAddr"); if(an==null)continue;
   string area=an.InnerText.Trim().ToUpperInvariant(); if(!AnonAreas.Contains(area))continue;
   foreach(System.Xml.XmlNode sn in ra.SelectNodes("regGroup/string")){
    string spec=(sn.InnerText??"").Trim(); if(spec=="")continue;
    var m=Regex.Match(spec,@"(?:([A-Za-z]+)\s*)?(\d+)\s*[-–—~]\s*(?:([A-Za-z]+)\s*)?(\d+)$");
    if(!m.Success)continue;
    if(m.Groups[1].Success&&!string.Equals(m.Groups[1].Value,area,StringComparison.OrdinalIgnoreCase))continue;
    if(m.Groups[3].Success&&!string.Equals(m.Groups[3].Value,area,StringComparison.OrdinalIgnoreCase))continue;
    int start,end; if(!int.TryParse(m.Groups[2].Value,out start)||!int.TryParse(m.Groups[4].Value,out end))continue;
    AddAnon(map,area,start,end);
   }
  }
  NormalizeAnon(map); return map;
 }
 static bool HasAnyAnon(Dictionary<string,List<AddrSpan>> map){return map.Values.Any(v=>v.Count>0);}
 // 读取本工程的寄存器容量与匿名地址：容量按 PLC 型号的物理规格（XDPPro 型号数据）确定，
 // 匿名地址按地址管理配置（自动模式取型号默认区间，手动模式取工程 plcanon.xmd）。
 public static void PlcCapacity(Result r,byte[] bytes,string source){
  string model="",serial="";
  var manual=NewAnonMap(); bool hasMode=false,auto=false;
  using(var ms=new MemoryStream(bytes))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
   // 型号
   var pi=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/').EndsWith("/plcinfo.xmd",StringComparison.OrdinalIgnoreCase));
   if(pi!=null){var d=new System.Xml.XmlDocument();d.XmlResolver=null;using(var st=pi.Open())d.Load(st);var mn=d.SelectSingleNode("//ModelName");if(mn!=null)model=mn.InnerText.Trim();var sn=d.SelectSingleNode("//SerialName");if(sn!=null)serial=sn.InnerText.Trim();}
   // 地址管理匿名区间
   var pe=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/').EndsWith("/plcanon.xmd",StringComparison.OrdinalIgnoreCase));
   if(pe!=null){
    var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var st=pe.Open())doc.Load(st);
    manual=ReadAnonXml(doc,out hasMode,out auto);
   }
  }
  r.PlcModel=model; r.PlcSerial=serial;
  bool exact; ModelGroup group=ModelCatalog.Find(model,out exact);
  r.Capacity["D"]=group.D; r.Capacity["HD"]=group.HD; r.Capacity["CD"]=group.CD; r.Capacity["TD"]=group.TD; r.Capacity["M"]=group.M; r.Capacity["HM"]=group.HM;
  r.Capacity["C"]=group.CD; r.Capacity["T"]=group.TD; // 计数器/定时器点容量跟随其值寄存器
  r.CapacitySource=(string.IsNullOrWhiteSpace(model)?"未知型号":model)+"（"+group.Name+(exact?"":"，按系列兜底")+"）";
  // 自动模式以软件默认匿名表为准；手动模式即使为空也不回退到默认表。
  Dictionary<string,List<AddrSpan>> anon;
  if((hasMode&&!auto)||(!hasMode&&HasAnyAnon(manual))){
   anon=manual; r.AnonSource="工程地址管理（手动）";
  }else{
   anon=ParseAnonSpecs(group.Anon); r.AnonSource="XDPPro 型号默认地址管理（自动）";
  }
  // 手动配置端点超出型号容量时以实际配置为准，避免表格截断。
  foreach(var kv in anon)if(kv.Value.Count>0&&r.Capacity.ContainsKey(kv.Key)){
   int hi=kv.Value.Max(s=>s.End); if(hi>r.Capacity[kv.Key])r.Capacity[kv.Key]=hi;
  }
  r.Anonymous=anon;
 }
 // 读取 XDP 的“地址管理”寄存器注释（regcomment.xmd）。这里记录了用户为地址写入的注释，
 // 例如 D40000:头1单圈距离。它们不代表程序读写，但代表本项目实际用到的地址上界。
 public static void RegComments(Result r,byte[] bytes,string source){
  using(var ms=new MemoryStream(bytes))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
   var entry=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/').EndsWith("/regcomment.xmd",StringComparison.OrdinalIgnoreCase));
   if(entry==null)return;
   var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var stream=entry.Open())doc.Load(stream);
   // 结构化注释节点
   foreach(System.Xml.XmlNode n in doc.SelectNodes("//RegComments/RegComment")){
    System.Xml.XmlNode an=n.SelectSingleNode("RegName")??n.SelectSingleNode("Address");
    string a=an==null?"":an.InnerText;
    if(string.IsNullOrWhiteSpace(a))continue;
    string token=a.Trim();
    string note=n.SelectSingleNode("Comment")==null?"":n.SelectSingleNode("Comment").InnerText.Trim();
    var acc=Addr(token,1,false,false,source+" / 地址管理注释","地址管理");
    if(acc!=null){r.CommentAddresses.Add(acc);r.AddressComments[token.ToUpperInvariant()]=note;}
   }
   // 压缩文本注释：每行 "地址:注释"
   var cnode=doc.SelectSingleNode("//CompressRegComments");
   if(cnode!=null)foreach(var line in cnode.InnerText.Replace("\r","").Split('\n')){
    int colon=line.IndexOf(':');if(colon<=0)continue;
    string token=line.Substring(0,colon).Trim();if(token=="")continue;
    string note=line.Substring(colon+1).Trim();
    var acc=Addr(token,1,false,false,source+" / 地址管理注释","地址管理");
    if(acc!=null){r.CommentAddresses.Add(acc);r.AddressComments[token.ToUpperInvariant()]=note;}
   }
  }
 }
 // 把工具里编辑的注释写回工程的 regcomment.xmd；先写临时 zip，校验后原子替换原工程。
 public static bool UpdateRegComments(string projectPath,IDictionary<string,string> changes,out string error){
  error="";string tmp=null,backup=null;
  try{
   if(string.IsNullOrWhiteSpace(projectPath)||!File.Exists(projectPath)){error="工程文件不存在。";return false;}
   if(!Path.GetExtension(projectPath).Equals(".xdp",StringComparison.OrdinalIgnoreCase)){error="只有 .xdp 工程支持写回软元件注释。";return false;}
   if(changes==null||changes.Count==0)return true;
   byte[] original=File.ReadAllBytes(projectPath),regBytes=null;string targetName=null;
   using(var ms=new MemoryStream(original))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
    var entry=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/').EndsWith("/regcomment.xmd",StringComparison.OrdinalIgnoreCase));
    if(entry==null){error="工程中没有 regcomment.xmd。";return false;}
    targetName=entry.FullName;
    using(var es=entry.Open())using(var buf=new MemoryStream()){es.CopyTo(buf);regBytes=buf.ToArray();}
   }
   byte[] updated=UpdateRegCommentXml(regBytes,changes);
   tmp=projectPath+".plcguard_tmp_"+Guid.NewGuid().ToString("N");
   using(var ms=new MemoryStream(original))using(var src=new ZipArchive(ms,ZipArchiveMode.Read,false))
   using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var dst=new ZipArchive(fs,ZipArchiveMode.Create)){
    foreach(var e in src.Entries){
     var ne=dst.CreateEntry(e.FullName,CompressionLevel.Optimal);
     using(var d=ne.Open()){
      if(string.Equals(e.FullName,targetName,StringComparison.OrdinalIgnoreCase))d.Write(updated,0,updated.Length);
      else using(var s=e.Open())s.CopyTo(d);
     }
    }
   }
   using(var fs=File.OpenRead(tmp))using(var check=new ZipArchive(fs,ZipArchiveMode.Read)){
    var e=check.Entries.FirstOrDefault(x=>x.FullName.Replace('\\','/').EndsWith("/regcomment.xmd",StringComparison.OrdinalIgnoreCase));
    if(e==null)throw new InvalidDataException("写入后的工程缺少 regcomment.xmd。");
    using(var s=e.Open()){var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;doc.Load(s);}
   }
   backup=projectPath+".plcguard_bak_"+Guid.NewGuid().ToString("N");
   File.Replace(tmp,projectPath,backup,true);
   try{File.Delete(backup);}catch{}
   backup=null;tmp=null;
   return true;
  }catch(UnauthorizedAccessException){
   error="保存注释失败：没有写入工程文件的权限。请把本程序放到普通文件夹（如 D:\\gethub\\release）运行，不要从低完整性沙盒目录运行；同时确认工程文件不是只读。";
   return false;
  }catch(IOException ex){
   error="保存注释失败："+ex.Message+"\r\n请确认 XDPPro 当前没有正在保存该工程，稍后重试。";
   return false;
  }catch(Exception ex){
   error="保存注释失败："+ex.Message;
   return false;
  }finally{
   try{if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);}catch{}
   try{if(backup!=null&&File.Exists(backup))File.Delete(backup);}catch{}
  }
 }
 static byte[] UpdateRegCommentXml(byte[] xmlBytes,IDictionary<string,string> changes){
  var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var ms=new MemoryStream(xmlBytes))doc.Load(ms);
  var structNodes=new List<System.Xml.XmlNode>();
  foreach(System.Xml.XmlNode n in doc.SelectNodes("//RegComments/RegComment"))structNodes.Add(n);
  var cnode=doc.SelectSingleNode("//CompressRegComments");
  var lines=new List<string>();
  if(cnode!=null)lines.AddRange((cnode.InnerText??"").Replace("\r","").Split('\n').Where(l=>l.Trim()!=""));
  foreach(var kv in changes){
   string token=(kv.Key??"").Trim();if(token=="")continue;
   string value=kv.Value??"";bool found=false;
   for(int i=structNodes.Count-1;i>=0;i--){
    var n=structNodes[i];var nameNode=n.SelectSingleNode("RegName")??n.SelectSingleNode("Address");
    if(nameNode==null||!string.Equals(nameNode.InnerText.Trim(),token,StringComparison.OrdinalIgnoreCase))continue;
    found=true;
    if(value==""){if(n.ParentNode!=null)n.ParentNode.RemoveChild(n);structNodes.RemoveAt(i);}
    else{
     var c=n.SelectSingleNode("Comment");if(c==null){c=doc.CreateElement("Comment");n.AppendChild(c);}
     c.InnerText=value;
    }
   }
   for(int i=lines.Count-1;i>=0;i--){
    int colon=lines[i].IndexOf(':');if(colon<=0)continue;
    string lineToken=lines[i].Substring(0,colon).Trim();
    if(!string.Equals(lineToken,token,StringComparison.OrdinalIgnoreCase))continue;
    found=true;
    if(value=="")lines.RemoveAt(i);else lines[i]=lineToken+":"+value;
   }
   if(!found&&value!="")lines.Add(token.ToUpperInvariant()+":"+value);
  }
  if(cnode!=null)cnode.InnerText=string.Join("\n",lines);
  else if(lines.Count>0){cnode=doc.CreateElement("CompressRegComments");cnode.InnerText=string.Join("\n",lines);doc.DocumentElement.AppendChild(cnode);}
  using(var outMs=new MemoryStream()){doc.Save(outMs);return outMs.ToArray();}
 }
 // 读取 XDP 中的全局变量表：变量名/类型/映射地址 -> 地址占用与变量名解析表。
 public static void GlobalVars(Result r,byte[] bytes,string source){
  using(var ms=new MemoryStream(bytes))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
   var entry=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/').EndsWith("/globalvartablelist.xmd",StringComparison.OrdinalIgnoreCase));
   if(entry==null)return;
   var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var stream=entry.Open())doc.Load(stream);
   // 按工程 globalvartablelist.xmd 里用户创建的表（GVT）分表读取，不再把所有表混成一张。
   // _SYS_AXIS / _SYS_PID 等系统表（GVTClassify=GTV_SYS）不显示在用户变量表菜单里。
   var tables=doc.SelectNodes("//GlobalVarTableList/GVT");
   if(tables!=null){
    foreach(System.Xml.XmlNode gvt in tables){
     string tn=gvt.SelectSingleNode("GVTName")==null?"":gvt.SelectSingleNode("GVTName").InnerText.Trim();
     string cls=gvt.SelectSingleNode("GVTClassify")==null?"":gvt.SelectSingleNode("GVTClassify").InnerText.Trim();
     if(tn.StartsWith("_SYS_",StringComparison.OrdinalIgnoreCase)||string.Equals(cls,"GTV_SYS",StringComparison.OrdinalIgnoreCase))continue;
     var table=new GlobalVarTable{Name=string.IsNullOrEmpty(tn)?"(未命名变量表)":tn,Classify=cls};
     foreach(System.Xml.XmlNode bi in gvt.SelectNodes("GlobalVars/VarDataInfo/BaseInfo")){
      string name=bi.SelectSingleNode("VarName")==null?"":bi.SelectSingleNode("VarName").InnerText;
      string type=bi.SelectSingleNode("VarType")==null?"":bi.SelectSingleNode("VarType").InnerText;
      string map=bi.SelectSingleNode("VarMap")==null?"":bi.SelectSingleNode("VarMap").InnerText;
      string note=bi.SelectSingleNode("VarComment")==null?"":bi.SelectSingleNode("VarComment").InnerText;
      if(string.IsNullOrWhiteSpace(name))continue;
      var gv=new GlobalVar{Name=name,VarType=type,VarMap=map,Comment=note,TableName=table.Name,Source=source+" / 全局变量表 / "+table.Name};
      r.AllGlobalVars[name]=gv;
      string area;int st,en;
      if(ParseVarMap(map,out area,out st,out en)){
       gv.Area=area;gv.Start=st;bool bit=new[]{"X","Y","M","HM","S","SM","C","T"}.Contains(area);
       gv.Bit=bit;
       if(st==en)gv.End=st+VarWords(type)-1; else gv.End=en; // 单点变量按类型宽度延伸；显式范围直接用
       r.VarByName[name]=gv;
      }
      table.Variables.Add(gv);
      r.GlobalVars.Add(gv);
     }
     r.GlobalVarTables.Add(table);
    }
   }
  }
 }
 // 读取工程中的 POU 定义（引脚参数类型）和用户结构体类型，用于解析 FB/POU 引脚上的直接寄存器。
 public static void PouDefs(Result r,byte[] bytes,string source){
  using(var ms=new MemoryStream(bytes))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
   foreach(var entry in zip.Entries.Where(e=>e.FullName.Replace('\\','/').EndsWith("/poulist.xmd",StringComparison.OrdinalIgnoreCase))){
    var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var stream=entry.Open())doc.Load(stream);
    foreach(System.Xml.XmlNode pi in doc.SelectNodes("//POUInfo")){
     string name=pi.SelectSingleNode("Name")==null?"":pi.SelectSingleNode("Name").InnerText;
     if(string.IsNullOrWhiteSpace(name)||r.Pous.ContainsKey(name))continue;
     var def=new PouDef{Name=name,Type=pi.SelectSingleNode("Type")==null?"":pi.SelectSingleNode("Type").InnerText,Language=pi.SelectSingleNode("Language")==null?"":pi.SelectSingleNode("Language").InnerText};
     foreach(System.Xml.XmlNode bi in pi.SelectNodes(".//ParamVars/VarDataInfo/BaseInfo")){
      string pn=bi.SelectSingleNode("VarName")==null?"":bi.SelectSingleNode("VarName").InnerText;
      string pc=bi.SelectSingleNode("VarClassify")==null?"":bi.SelectSingleNode("VarClassify").InnerText;
      string pt=bi.SelectSingleNode("VarType")==null?"":bi.SelectSingleNode("VarType").InnerText;
      if(!string.IsNullOrWhiteSpace(pn))def.Params[pn]=new PouParam(pn,pc,pt);
     }
     r.Pous[name]=def;
    }
   }
   foreach(var entry in zip.Entries.Where(e=>e.FullName.Replace('\\','/').EndsWith("/usertypelist.xmd",StringComparison.OrdinalIgnoreCase))){
    var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var stream=entry.Open())doc.Load(stream);
    foreach(System.Xml.XmlNode ti in doc.SelectNodes("//UserStructTypeInfo/TypeInfo")){
     string tn=ti.SelectSingleNode("TypeName")==null?"":ti.SelectSingleNode("TypeName").InnerText;
     if(string.IsNullOrWhiteSpace(tn)||r.UserStructs.ContainsKey(tn))continue;
     var members=new List<UserMember>();
     foreach(System.Xml.XmlNode mi in ti.SelectNodes("Members/MemberInfoStruct")){
      string mn=mi.SelectSingleNode("MemberName")==null?"":mi.SelectSingleNode("MemberName").InnerText;
      string mt=mi.SelectSingleNode("MemberType")==null?"":mi.SelectSingleNode("MemberType").InnerText;
      if(!string.IsNullOrWhiteSpace(mn)&&!string.IsNullOrWhiteSpace(mt))members.Add(new UserMember(mn,mt));
     }
     r.UserStructs[tn]=members;
    }
   }
  }
 }
 public static void Xdp(Result r,byte[] bytes,string source){
  PouDefs(r,bytes,source);
  using(var ms=new MemoryStream(bytes))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read,false)){
   var entries=zip.Entries.Where(e=>e.FullName.Replace('\\','/').EndsWith("/ladmodules.xmd",StringComparison.OrdinalIgnoreCase)).ToList();
   if(entries.Count==0)throw new InvalidDataException("XDP 工程中未找到梯形图数据。");
   foreach(var entry in entries){
    var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;using(var stream=entry.Open())doc.Load(stream);
    var modules=doc.SelectNodes("//LadModuleInfo");
    foreach(System.Xml.XmlNode module in modules){
     string name=source+" / "+entry.FullName+" / "+(module.SelectSingleNode("Caption")==null?"梯形图":module.SelectSingleNode("Caption").InnerText);
     r.Blocks.Add(name);var nodes=module.SelectNodes(".//CompressLadNodes");
     if(nodes.Count==0){r.UnparsedBlocks++;r.Add("未覆盖","工程程序段","",name,"未找到压缩梯形图节点，需核对程序格式。");continue;}
     r.DecodedBlocks++;
     foreach(System.Xml.XmlNode node in nodes)foreach(var raw in node.InnerText.Replace("\r","").Split('\n')){
      if(string.IsNullOrWhiteSpace(raw))continue;
      var row=Regex.Match(raw.Trim(),@"^(\d+):(.*)$");
      if(!row.Success){r.UnparsedBlocks++;continue;}
      var fields=row.Groups[2].Value.Split(',');
      for(int i=0;i+3<fields.Length;i+=4){
       string ins=fields[i+3].Trim();
       if(ins==""||ins.StartsWith(";")||Regex.IsMatch(ins,@"^GROUP(?:E|;\d+)?$"))continue;
       Instructions(r,ins,name+" / 梯形图行"+row.Groups[1].Value+" / 列"+fields[i]);
      }
     }
    }
   }
  }
 }
 public static void Uns(Result r,byte[] b,string source){
  var q=new QtReader(b);r.HasUns=true;int records=0,decoded=0,unparsed=0;
  while(!q.End){if(++records>10000)throw new InvalidDataException("记录数量异常");string name=q.Str();byte[] data=q.Bytes();
   if(name.EndsWith(".pgm",StringComparison.OrdinalIgnoreCase)){r.Blocks.Add(name);var text=DecodePgm(data);if(text==null){unparsed++;r.UnparsedBlocks++;}else{decoded++;r.DecodedBlocks++;Instructions(r,text,name);}continue;}
   if(!name.EndsWith(".smb",StringComparison.OrdinalIgnoreCase))continue;
   var s=new QtReader(data);if(s.Int()!=unchecked((int)0xACA12385)||s.Str()!="SymbolTable")throw new InvalidDataException("不支持的符号表版本: "+name);
   int count=s.Int();if(count<0||count>100000)throw new InvalidDataException("符号数量异常");
   for(int i=0;i<count;i++){string symbol=s.Str(),addr=s.Str(),note=s.Str();if(addr!=""||symbol!="")r.Symbols.Add(new Symbol{Name=symbol,Address=addr,Note=note,Source=source+" / "+name+" #"+(i+1)});}
   if(!s.End)r.Add("未覆盖","符号表尾部","",name,"存在未识别的附加数据。");
  }
  if(unparsed>0)r.Add("未覆盖","工程程序段","",source,"读取了符号表；"+decoded+" 个程序段已直接解析，"+unparsed+" 个程序段编码或结构未识别。未覆盖部分不能当作空闲。");
 }
 static HashSet<string> readonlyOps=new HashSet<string>(("LD LDI LDP LDF AND ANI ANDP ANDF OR ORI ORP ORF MPS MRD MPP ANB ORB INV MEF MEP END FEND SRET IRET EI DI NOP LBL CALL CJ FOR NEXT STL RET MC MCR").Split(' '));
 static void Uncertain(Result r,IEnumerable<string> tokens){
  bool found=false;foreach(var token in tokens){var m=Regex.Match(token,@"^(?:K[1-8])?(HD|D|M)\d",RegexOptions.IgnoreCase);if(m.Success){r.UncertainAreas.Add(m.Groups[1].Value.ToUpperInvariant());found=true;}}
  if(!found){foreach(var a in new[]{"D","HD","CD","TD","M","HM","C","T"})r.UncertainAreas.Add(a);}
 }
  static bool Constant(string token,out int n){n=0;try{if(token.StartsWith("K")){return int.TryParse(token.Substring(1),out n);}if(token.StartsWith("H")){n=Convert.ToInt32(token.Substring(1),16);return true;}}catch{}return false;}
  static bool CommCount(Result r,string op,string token,int min,int max,string loc,string line,out int n){
   n=0;
   if(Constant(token,out n)&&n>=min&&n<=max)return true;
   r.Unknown++;Uncertain(r,new[]{token});
   r.Add("未覆盖","通讯长度",op,loc,line+"；通讯数量不是有效常数（"+min+"~"+max+"），无法确定完整占用范围。");
   return false;
  }
  // 查找 FB/POU 定义：支持直接按名称、按 FB 实例的全局变量类型（VarType），
  // 以及实例名带“_数字”后缀（如 计算多个频率_1 → 计算多个打孔频率 由变量类型给出；没有变量定义时去掉后缀再查）。
  static PouDef FindPouDef(Result r,string name){
   PouDef def=null;
   if(r.Pous.TryGetValue(name,out def))return def;
   GlobalVar gv;
   if(r.AllGlobalVars.TryGetValue(name,out gv)&&!string.IsNullOrWhiteSpace(gv.VarType)){
    if(r.Pous.TryGetValue(gv.VarType.Trim(),out def))return def;
    string vt=Regex.Replace(gv.VarType.Trim(),@"\s*\[.*\]$","");
    if(r.Pous.TryGetValue(vt,out def))return def;
   }
   var inst=Regex.Match(name,@"^(?<base>.+?)_\d+$");
   if(inst.Success&&r.Pous.TryGetValue(inst.Groups["base"].Value,out def))return def;
   return null;
  }
  // FB/POU 调用：按 POU 定义中的引脚类型计算直接填写寄存器（或全局变量、数组元素）的占用范围。
  static bool TryPouCall(Result r,string line,string loc){
   var call=Regex.Match(line,@"^\s*(?<name>[^\s(]+)\s*\((?<args>.*)\)\s*;?\s*$");
   if(!call.Success)return false;
   string name=call.Groups["name"].Value.Trim();
   PouDef def=FindPouDef(r,name);
   if(def==null)return false;
   r.Known++;
   string args=call.Groups["args"].Value;
   // 引脚名允许中文/Unicode 字母（信捷库函数的引脚绝大多数是中文，如 一圈脉冲数、目标位置组、当前位置）。
   foreach(Match m in Regex.Matches(args,@"(?<n>[\p{L}_][\p{L}\p{Nd}_]*)\s*(?<d>:=|=>)\s*(?<a>[^|,]*)")){
    string pn=m.Groups["n"].Value.Trim();
    string dir=m.Groups["d"].Value;
    string actual=m.Groups["a"].Value.Trim();
    if(actual=="")continue;
    PouParam p;bool has=def.Params.TryGetValue(pn,out p);
    int words=has?Math.Max(1,TypeWords(r,p.VarType)):1;
    bool bit=has&&TypeIsBit(p.VarType);
    bool write=dir=="=>";
    if(has&&(p.Classify.IndexOf("OUTPUT",StringComparison.OrdinalIgnoreCase)>=0||p.Classify.IndexOf("IN_OUT",StringComparison.OrdinalIgnoreCase)>=0))write=true;
    if(actual.StartsWith("'")||string.Equals(actual,"TRUE",StringComparison.OrdinalIgnoreCase)||string.Equals(actual,"FALSE",StringComparison.OrdinalIgnoreCase))continue;
    AddAccess(r,actual,words,bit,write,loc,name+" 引脚 "+pn);
   }
   return true;
  }
  public static void Instructions(Result r,string text,string source){
  if(text.IndexOf('\0')>=0)throw new InvalidDataException("不是可读指令文本，请在 UniSYS 指令列表视图复制或导出。");
  bool wrapped=text.StartsWith("SignalProgram");bool inside=!wrapped;int network=0;
  string[] lines=text.Replace("\r","").Split('\n');
  for(int i=0;i<lines.Length;i++){
   string line=lines[i].Trim();if(line=="Network Stl Start"){inside=true;continue;}if(line=="Network Stl End"){inside=false;continue;}if(!inside)continue;
   if(line.StartsWith("//")){network++;continue;}int comment=line.IndexOf("//");if(comment>=0)line=line.Substring(0,comment).Trim();if(line==""||line.StartsWith(";"))continue;
   line=Regex.Replace(line,@"^\d+\s+","");var t=Regex.Split(line.ToUpperInvariant(),@"[\s,]+");string op=t[0],baseOp=op.EndsWith("P")?op.Substring(0,op.Length-1):op;
   string loc=source+" / 行"+(i+1)+" / 网络"+network;r.Lines++;
   if(TryPouCall(r,line,loc))continue;
   Action<int,int,bool,bool> add=(index,width,bit,write)=>{if(index<t.Length)AddAccess(r,t[index],width,bit,write,loc,op);};
   if(new[]{"CALL","CJ","JMP","LBL"}.Contains(op)){r.Known++;continue;}
   if(readonlyOps.Contains(op)||Regex.IsMatch(op,@"^D?(LD|AND|OR)(D)?(=|<>|>=|<=|>|<)$")){
    r.Known++;for(int j=1;j<t.Length;j++){if(Regex.IsMatch(t[j],@"^[PIN]\d+$"))continue;add(j,op.StartsWith("D")?2:1,!Regex.IsMatch(op,@"[=<>]"),false);}continue;
   }
   if(new[]{"OUT","SET","RST","ALT","PLS","PLF"}.Contains(baseOp)&&t.Length>=2){r.Known++;bool tc=Regex.IsMatch(t[1],@"^[TC]\d+$");add(1,1,!tc,true);if(tc){var a=Addr(t[1],1,true,true,loc,op);if(a!=null)r.Accesses.Add(a);}if(t.Length>2)add(2,1,false,false);continue;}
   if(new[]{"MOV","DMOV","EMOV","INC","DINC","DEC","DDEC","ADD","DADD","SUB","DSUB","MUL","DMUL","DIV","DDIV","EADD","ESUB","EMUL","EDIV","DEADD","DESUB","DEMUL","DEDIV","DEMOV","WAND","WOR","WXOR","DWAND","DWOR","DWXOR","NEG","DNEG"}.Contains(baseOp)){
    int args=new[]{"INC","DINC","DEC","DDEC"}.Contains(baseOp)?1:new[]{"MOV","DMOV","EMOV","DEMOV","NEG","DNEG"}.Contains(baseOp)?2:3;
    if(t.Length!=args+1){r.Unknown++;Uncertain(r,t.Skip(1));r.Add("未覆盖","指令参数",op,loc,line);continue;}
    r.Known++;int w=baseOp.StartsWith("D")&&baseOp!="DEC"&&baseOp!="DIV"||baseOp.StartsWith("E")?2:1;
    int destW=new[]{"MUL","DIV"}.Contains(baseOp)?2:new[]{"DMUL","DDIV","DEMUL","DEDIV"}.Contains(baseOp)?4:w;
    for(int j=1;j<t.Length-1;j++)add(j,w,false,false);if(args==1)add(1,w,false,false);add(t.Length-1,destW,false,true);continue;
   }
   if(new[]{"INT","DINT","FLT","DFLT"}.Contains(baseOp)&&t.Length==3){
    r.Known++;bool toInt=baseOp.EndsWith("INT");int iw=toInt?2:(baseOp=="DFLT"?2:1),ow=toInt?(baseOp=="DINT"?2:1):2;
    add(1,iw,false,false);add(2,ow,false,true);continue;
   }
   if(new[]{"SFTL","SFTR","WSFL","WSFR"}.Contains(baseOp)&&t.Length==5){
    int n1,n2;bool bitShift=baseOp.StartsWith("SFT");
    if(Constant(t[3],out n1)&&Constant(t[4],out n2)&&n2>=1&&n1>=n2&&n1<=(bitShift?1024:512)){
     r.Known++;add(1,n2,bitShift,false);add(2,n1,bitShift,false);add(2,n1,bitShift,true);
    }else{r.Unknown++;Uncertain(r,t.Skip(1));for(int j=1;j<t.Length;j++)add(j,1,bitShift,false);r.Add("未覆盖","动态移位范围",op,loc,line+"；长度不确定，相关空闲地址不能作为可用地址。");}continue;
   }
   if(new[]{"ROL","ROR","RCL","RCR","DROL","DROR","DRCL","DRCR"}.Contains(baseOp)&&t.Length==3){r.Known++;int w=baseOp.StartsWith("D")?2:1;add(1,w,false,false);add(1,w,false,true);add(2,w,false,false);continue;}
   if(new[]{"SFWR","SFRD"}.Contains(baseOp)&&t.Length==4){
    int n;if(Constant(t[3],out n)&&n>=2&&n<=512){r.Known++;bool write=baseOp=="SFWR";add(1,write?1:n,false,false);add(2,write?n:1,false,true);if(!write)add(1,n,false,true);continue;}
   }
   if(baseOp=="ZRST"&&t.Length==3){
    var first=Addr(t[1],1,false,true,loc,op);var last=Addr(t[2],1,false,true,loc,op);
    if(first!=null&&last!=null&&first.Area==last.Area){r.Known++;first.End=Math.Max(first.End,last.End);r.Accesses.Add(first);continue;}
   }
   if(new[]{"DRVA","DDRVA","DRVI","DDRVI","PLSV","DPLSV"}.Contains(baseOp)){
    bool speed=baseOp.EndsWith("PLSV");int nargs=speed?3:4;
    if(t.Length==nargs+1){r.Known++;int w=baseOp.StartsWith("DD")||baseOp=="DPLSV"?2:1;add(1,w,false,false);if(!speed)add(2,w,false,false);add(nargs-1,1,true,true);add(nargs,1,true,true);continue;}
   }
   // ---- 通讯指令（Modbus / 自由格式 / 串口参数 / 以太网） ----
   if(new[]{"COLR","INPR"}.Contains(baseOp)&&t.Length==6){
    int n;bool ok=CommCount(r,op,t[3],1,2000,loc,line,out n);
    if(ok)r.Known++;
    add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(5,1,false,false);
    add(4,ok?n:1,true,true);continue;
   }
   if(baseOp=="COLW"&&t.Length==5){
    r.Known++;add(1,1,false,false);add(2,1,false,false);add(3,1,true,false);add(4,1,false,false);continue;
   }
   if(baseOp=="MCLW"&&t.Length==6){
    int n;bool ok=CommCount(r,op,t[3],1,1976,loc,line,out n);
    if(ok)r.Known++;
    add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(5,1,false,false);
    add(4,ok?n:1,true,false);continue;
   }
   if(new[]{"REGR","INRR"}.Contains(baseOp)&&t.Length==6){
    int n;bool ok=CommCount(r,op,t[3],1,125,loc,line,out n);
    if(ok)r.Known++;
    add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(5,1,false,false);
    add(4,ok?n:1,false,true);continue;
   }
   if(baseOp=="REGW"&&t.Length==5){
    r.Known++;add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(4,1,false,false);continue;
   }
   if(baseOp=="MRGW"&&t.Length==6){
    int n;bool ok=CommCount(r,op,t[3],1,123,loc,line,out n);
    if(ok)r.Known++;
    add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(5,1,false,false);
    add(4,ok?n:1,false,false);continue;
   }
   if(new[]{"SEND","RCV"}.Contains(baseOp)&&t.Length==4){
    int n;bool ok=CommCount(r,op,t[2],1,1000,loc,line,out n);
    if(ok){r.Known++;if(n>1)r.Add("复核","通讯缓冲",t[1],loc,"按8位缓冲（1字节/寄存器）预留 "+n+" 个字；若串口设为16位缓冲，实际占用约 "+((n+1)/2)+" 个字，请按实际缓冲方式复核。");}
    add(1,ok?n:1,false,baseOp=="RCV");add(2,1,false,false);add(3,1,false,false);continue;
   }
   if(baseOp=="RCVST"&&t.Length==2){r.Known++;add(1,1,false,false);continue;}
   if(new[]{"CFGCR","CFGCW"}.Contains(baseOp)&&t.Length==4){
    int n;bool ok=CommCount(r,op,t[2],1,32,loc,line,out n);
    if(ok)r.Known++;
    add(1,ok?n:1,false,baseOp=="CFGCR");add(2,1,false,false);add(3,1,false,false);continue;
   }
   if(baseOp=="S_OPEN"&&t.Length==6){
    r.Known++;add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);
    add(4,9,false,false);add(5,10,true,true);continue;
   }
   if(baseOp=="S_CLOSE"&&t.Length==2){r.Known++;add(1,1,false,false);continue;}
   if(new[]{"S_SEND","S_RCV"}.Contains(baseOp)&&t.Length==4){
    int n;bool ok=CommCount(r,op,t[3],1,1000,loc,line,out n);
    if(ok){r.Known++;if(n>1)r.Add("复核","通讯缓冲",t[2],loc,"按8位缓冲（1字节/寄存器）预留 "+n+" 个字；若套接字配置为16位缓冲，实际占用约 "+((n+1)/2)+" 个字，请按实际缓冲方式复核。");}
    add(1,1,false,false);add(2,ok?n:1,false,baseOp=="S_RCV");add(3,1,false,false);continue;
   }
   if(op=="M_TCP"&&t.Length==7){
    int fn=0,n=0;bool okFn=Constant(t[2],out fn)&&new[]{1,2,3,4,5,6,15,16}.Contains(fn);
    bool okN=false;
    if(okFn){int max=fn==1||fn==2?2000:fn==3||fn==4?125:fn==5||fn==6?1:fn==15?1976:123;okN=Constant(t[4],out n)&&n>=1&&n<=max;}
    if(okFn&&okN){r.Known++;bool bits=fn==1||fn==2||fn==5||fn==15;add(5,n,bits,fn<=4);}
    else{r.Unknown++;Uncertain(r,new[]{t[4],t[5]});r.Add("未覆盖","通讯长度",op,loc,line+"；功能码或数量不能确定。");add(5,1,false,false);}
    add(1,1,false,false);add(2,1,false,false);add(3,1,false,false);add(4,1,false,false);add(6,1,false,false);continue;
   }
   if(baseOp=="ADPRW"&&t.Length==6){
    add(1,2,false,false);add(2,1,false,false);add(3,1,false,false);add(4,1,false,false);
    int fn,n;if(Constant(t[2],out fn)&&Constant(t[4],out n)&&new[]{1,2,3,4,5,6,15,16}.Contains(fn)){
     if(fn==5||fn==6)n=1;
     if(n>0&&n<=2000){r.Known++;bool bits=fn==1||fn==2||fn==5||fn==15;var a=Addr(t[5],1,false,false,loc,op);
      int width=n;if(bits&&a!=null&&!new[]{"M","S","X","Y","SM"}.Contains(a.Area))width=(n+15)/16;
      if(!bits&&a!=null&&new[]{"M","S","X","Y","SM"}.Contains(a.Area))width=n*16;
      add(5,width,bits,fn<=4);continue;
     }
    }
    Uncertain(r,new[]{t[5]});r.Unknown++;r.Add("未覆盖","通讯缓冲区",op,loc,line+"；功能码或长度不能确定。");continue;
   }
   if(new[]{"BMOV","FMOV"}.Contains(baseOp)&&t.Length==4){
    int n;if(!t[3].StartsWith("K")||!int.TryParse(t[3].Substring(1),out n)||n<1||n>512){r.Unknown++;Uncertain(r,t.Skip(1));r.Add("未覆盖","动态批量范围",t[2],loc,"批量长度不是1~512的常数；无法确定完整范围。");continue;}
    r.Known++;add(1,baseOp=="FMOV"?1:n,false,false);add(2,n,false,true);
    if(baseOp=="BMOV"){r.Add("复核","BMOV方向",t[1]+" ↔ "+t[2],loc,"按默认 S→D 分析；SM8024=ON 时方向相反，源区也可能被写入。");add(1,n,false,true);}
    if(t[1].StartsWith("K")||t[2].StartsWith("K"))r.Add("未覆盖","组合位批量",t[1]+" / "+t[2],loc,"组合位批量跨度需人工核对，仅登记起始组合位。");continue;
   }
   r.Unknown++;Uncertain(r,t.Skip(1));r.Add("未覆盖","未知指令",op,loc,line);
   foreach(string token in t.Skip(1)){GlobalVar gv=LookupVar(r,token);var a=gv!=null?VarAccess(gv,false,loc,op,token+"("+gv.Range+")"):Addr(token,1,false,false,loc,op);if(a!=null)r.Accesses.Add(a);}
  }
 }
 public static void FinalizeResult(Result r){
  // 全局变量表映射的地址本身即视为占用，纳入各地址表的“已用地址”。
  foreach(var g in r.GlobalVars.Where(g=>!string.IsNullOrEmpty(g.Area)))r.Accesses.Add(g.ToAccess("全局变量表 / "+g.Name));
  // 地址管理注释只是说明文字，不代表程序使用该地址；已用状态只由指令读写、全局变量映射等程序引用决定。
  foreach(var s in r.Symbols){var a=Addr(s.Address,1,false,false,s.Source,"符号");if(a!=null)r.Accesses.Add(a);}
  foreach(var g in r.Symbols.Where(s=>!string.IsNullOrWhiteSpace(s.Name)).GroupBy(s=>s.Name,StringComparer.OrdinalIgnoreCase))if(g.Select(s=>s.Address.ToUpperInvariant()).Distinct().Count()>1)r.Add("高","同名不同地址",g.Key,string.Join("; ",g.Select(s=>s.Source)),string.Join(" / ",g.Select(s=>s.Address).Distinct()));
  foreach(var g in r.Symbols.Where(s=>Addr(s.Address,1,false,false,"","")!=null).GroupBy(s=>{var a=Addr(s.Address,1,false,false,"","");return a.Area+":"+a.Start+":"+a.End;})){
   var meanings=g.Select(s=>(s.Name+" "+s.Note).Trim()).Where(s=>s!="").Distinct().ToList();if(meanings.Count>1)r.Add("复核","同址多用途",g.First().Address,string.Join("; ",g.Select(s=>s.Source)),string.Join(" / ",meanings)+"。可能是别名，也可能复用了变量。");
  }
  // 计算每个区在本项目中实际出现的最大地址（字地址按“字”计，位元件按“点”计），
  // 作为地址表绘制范围与定位上限的依据。综合：指令/符号 Access、全局变量映射、地址管理注释。
  foreach(string area in new[]{"D","HD","CD","TD","M","HM","C","T","X","Y","S","SM","SD","R"}){
   bool bit=new[]{"X","Y","M","HM","S","SM","SD","C","T"}.Contains(area);int unit=bit?1:16;
   int max=-1;
   foreach(var a in r.Accesses.Where(a=>a.Area==area))if(a.End/unit>max)max=a.End/unit;
   foreach(var a in r.CommentAddresses.Where(a=>a.Area==area))if(a.End/unit>max)max=a.End/unit;
   if(max>=0)r.AreaMax[area]=max;
  }
 }
 public static Result Analyze(string project,IEnumerable<string> texts,string pasted){
  var r=new Result();if(!string.IsNullOrWhiteSpace(project)){var bytes=ReadStable(project);if(Path.GetExtension(project).Equals(".xdp",StringComparison.OrdinalIgnoreCase)){GlobalVars(r,bytes,Path.GetFileName(project));RegComments(r,bytes,Path.GetFileName(project));PlcCapacity(r,bytes,Path.GetFileName(project));Xdp(r,bytes,Path.GetFileName(project));}else Uns(r,bytes,Path.GetFileName(project));}
  foreach(var file in texts.Distinct(StringComparer.OrdinalIgnoreCase))Instructions(r,Decode(ReadStable(file)),Path.GetFileName(file));
  if(!string.IsNullOrWhiteSpace(pasted))Instructions(r,pasted,"粘贴指令");FinalizeResult(r);return r;
 }
 // max<=0 表示按当前型号容量画满整段（实际出现更大地址时自动扩展，向上取整到 block 边界）。
 public static List<DRangeRow> BuildDTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"D",max,block);}
 public static List<DRangeRow> BuildHDTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"HD",max,block);}
 public static List<DRangeRow> BuildCDTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"CD",max,block);}
 public static List<DRangeRow> BuildTDTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"TD",max,block);}
 public static List<DRangeRow> BuildMTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"M",max,block);}
 public static List<DRangeRow> BuildHMTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"HM",max,block);}
 public static List<DRangeRow> BuildCTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"C",max,block);}
 public static List<DRangeRow> BuildTTable(Result r,int max=0,int block=10){return BuildAddressTable(r,"T",max,block);}
 // 返回某区用于整段展示的最大地址：按型号物理容量画满整段，
 // 并取实际出现地址的最大值兜底（防止注释/指令地址超出型号容量时被截断）。向上取整到整块。
 public static int EffectiveMax(Result r,string area,int max,int block){
  if(max>0)return max;
  int actual=-1,cap=-1;
  if(r.AreaMax.TryGetValue(area,out actual)&&actual<0)actual=-1;
  if(r.Capacity.TryGetValue(area,out cap)&&cap<0)cap=-1;
  int hi=Math.Max(actual,cap);
  if(hi<0)return block-1; // 既无容量也无实际地址：至少留一组
  return ((hi/block)+1)*block-1;
 }
 static int UnitWidth(string area){return new[]{"D","HD","CD","TD"}.Contains(area)?16:1;}
 static bool[] UsedMask(Result r,string area,int max){
  var mask=new bool[max+1]; int unit=UnitWidth(area);
  // A symbol is a name, not proof that the program references an address.
  foreach(var a in r.Accesses.Where(a=>a.Area==area&&a.Op!="符号"&&a.Op!="地址管理注释")){
   int s=Math.Max(0,a.Start/unit),e=Math.Min(max,a.End/unit);
   for(int n=s;n<=e;n++)mask[n]=true;
  }
  return mask;
 }
 static bool[] AnonMask(Result r,string area,int max){
  var mask=new bool[max+1]; List<AddrSpan> spans;
  if(r.Anonymous.TryGetValue(area,out spans))foreach(var anon in spans){
   int s=Math.Max(0,anon.Start),e=Math.Min(max,anon.End);
   for(int n=s;n<=e;n++)mask[n]=true;
  }
  return mask;
 }
 static bool IsUncertain(Result r,string area){return r.UnparsedBlocks>0||r.UncertainAreas.Contains(area);}
 static string SpanList(IEnumerable<AddrSpan> spans,string area){
  var list=spans.OrderBy(s=>s.Start).ThenBy(s=>s.End).ToList();
  return list.Count==0?"—":string.Join(", ",list.Select(s=>s.Start==s.End?area+s.Start:area+s.Start+"–"+area+s.End));
 }
 static string BitSpans(bool[] mask){
  var parts=new List<string>();int i=0;
  while(i<mask.Length){
   if(!mask[i]){i++;continue;}
   int first=i;while(i+1<mask.Length&&mask[i+1])i++;
   parts.Add(first==i?"."+first:"."+first+"–."+i);i++;
  }
  return string.Join(",",parts);
 }
 // 把一条软元件注释和实际使用情况合并成简短说明：
 // 多字变量显示“占用 D500–D503，64 位”，单字显示“已用 x/16 位：位段”。
 static string CommentLabel(Result r,string token,string note){
  string label=(token+" "+(note??"")).Trim();
  var a=Addr(token,1,false,false,"","");
  if(a==null)return label;
  string area=a.Area.Split('.')[0];
  if(UnitWidth(area)!=16||token.IndexOf('.')>=0||a.Start%16!=0)return label;
  int word=a.Start/16;
  GlobalVar gv=r.GlobalVars.FirstOrDefault(g=>g.Area==area&&!g.Bit&&g.Start==word&&g.End>word);
  if(gv!=null)return label+"（占用 "+area+gv.Start+"–"+area+gv.End+"，"+(gv.End-gv.Start+1)*16+" 位）";
  Access best=null;
  foreach(var ac in r.Accesses){
   if(ac.Area!=area||ac.Op=="地址管理注释"||ac.Op=="符号")continue;
   if(ac.End<word*16||ac.Start>word*16+15)continue;
   if(best==null||(ac.End-ac.Start)>(best.End-best.Start))best=ac;
  }
  if(best!=null&&best.End-best.Start+1>16){
   return label+"（占用 "+area+(best.Start/16)+"–"+area+(best.End/16)+"，"+(best.End-best.Start+1)+" 位）";
  }
  bool[] mask=new bool[16];
  foreach(var ac in r.Accesses){
   if(ac.Area!=area||ac.Op=="地址管理注释"||ac.Op=="符号")continue;
   int s=Math.Max(ac.Start,word*16),e=Math.Min(ac.End,word*16+15);
   for(int b=s;b<=e;b++)mask[b-word*16]=true;
  }
  int used=0;foreach(bool bit in mask)if(bit)used++;
  if(used==16)return label+"（已用 16/16 位）";
  if(used>0)return label+"（已用 "+used+"/16 位："+BitSpans(mask)+"）";
  return label;
 }
 static string BlockComments(Result r,string area,int first,int last){
  if(r.AddressComments.Count==0)return "—";
  var items=new List<KeyValuePair<int,string>>();int unit=UnitWidth(area);
  foreach(var kv in r.AddressComments){
   if(string.IsNullOrWhiteSpace(kv.Value))continue;
   var a=Addr(kv.Key,1,false,false,"","");if(a==null)continue;
   if(!string.Equals(a.Area.Split('.')[0],area,StringComparison.OrdinalIgnoreCase))continue;
   int idx=a.Start/unit;if(idx<first||idx>last)continue;
   items.Add(new KeyValuePair<int,string>(idx,CommentLabel(r,kv.Key,kv.Value)));
  }
  if(items.Count==0)return "—";
  return string.Join("；",items.OrderBy(x=>x.Key).ThenBy(x=>x.Value).Select(x=>x.Value));
 }
 public static string CommentSummary(Result r,string area,int first,int last){return BlockComments(r,area,first,last);}
 public static List<DRangeRow> BuildAddressTable(Result r,string area,int max,int block){
  if(block<1||max<0)throw new ArgumentException("地址表范围无效");
  max=EffectiveMax(r,area,max,block);
  var usedMask=UsedMask(r,area,max); var anonMask=AnonMask(r,area,max);
  var used=new SortedDictionary<int,List<string>>();int unit=UnitWidth(area);
  foreach(var a in r.Accesses.Where(a=>a.Area==area&&a.Op!="符号"&&a.Op!="地址管理注释"))for(int n=Math.Max(0,a.Start/unit);n<=Math.Min(max,a.End/unit);n++){
   if(!used.ContainsKey(n))used[n]=new List<string>();string src=a.Op+" "+a.Token+" → "+a.Range+" @ "+a.Location;if(!used[n].Contains(src))used[n].Add(src);
  }
  var rows=new List<DRangeRow>();
  for(int first=0;first<=max;first+=block){
   int last=Math.Min(max,first+block-1);
   var busy=new List<int>();var anon=new List<int>();var free=new List<int>();
   for(int n=first;n<=last;n++){
    if(usedMask[n])busy.Add(n);
    if(anonMask[n])anon.Add(n);
    if(!usedMask[n]&&!anonMask[n])free.Add(n);
   }
   rows.Add(new DRangeRow{Block=area+first+"–"+area+last,Used=Spans(busy,area),Anon=Spans(anon,area),Available=Spans(free,area),Source=string.Join("; ",busy.SelectMany(n=>used[n]).Distinct()),Comment=BlockComments(r,area,first,last)});
  }
  return rows;
 }
 static int PopCount(int v){int n=0;while(v!=0){v&=v-1;n++;}return n;}
 // 逐地址生成表格行（Excel 样式的地址、状态、使用情况、注释），注释为纯文本、可直接编辑。
 public static List<AddressListRow> BuildAddressList(Result r,string area,int max=0){
  int limit=EffectiveMax(r,area,max,1);
  var used=UsedMask(r,area,limit);var anon=AnonMask(r,area,limit);
  int unit=UnitWidth(area);bool word=unit==16;
  ushort[] bits=word?new ushort[limit+1]:null;
  int[] spanStart=word?new int[limit+1]:null,spanEnd=word?new int[limit+1]:null,spanBits=word?new int[limit+1]:null;
  if(word)for(int n=0;n<=limit;n++){spanStart[n]=spanEnd[n]=-1;}
  var commentByIndex=new Dictionary<int,string>();
  foreach(var kv in r.AddressComments){
   if(string.IsNullOrWhiteSpace(kv.Value)||kv.Key.IndexOf('.')>=0)continue;
   var a=Addr(kv.Key,1,false,false,"","");if(a==null)continue;
   if(!string.Equals(a.Area.Split('.')[0],area,StringComparison.OrdinalIgnoreCase))continue;
   int idx=a.Start/unit;if(idx<0||idx>limit)continue;
   string prev;if(commentByIndex.TryGetValue(idx,out prev)&&!string.IsNullOrEmpty(prev))commentByIndex[idx]=prev+"；"+kv.Value;else commentByIndex[idx]=kv.Value;
  }
  if(word)foreach(var a in r.Accesses){
   if(a.Area!=area||a.Op=="符号"||a.Op=="地址管理注释")continue;
   int ws=Math.Max(0,a.Start/16),we=Math.Min(limit,a.End/16),total=a.End-a.Start+1;
   if(we>ws)for(int w=ws;w<=we;w++)if(total>spanBits[w]){spanStart[w]=ws;spanEnd[w]=we;spanBits[w]=total;}
   int bs=Math.Max(0,a.Start),be=Math.Min(limit*16+15,a.End);
   for(int b=bs;b<=be;b++)bits[b/16]|=(ushort)(1<<(b%16));
  }
  var rows=new List<AddressListRow>(limit+1);
  for(int n=0;n<=limit;n++){
   string status=used[n]?"已用":anon[n]?"匿名":"可用",usage="",comment;
   if(used[n]&&word){
    if(spanBits[n]>0)usage="占用 "+area+spanStart[n]+"–"+area+spanEnd[n]+"，"+spanBits[n]+" 位";
    else{
     int count=PopCount(bits[n]);
     if(count==16)usage="已用 16/16 位";
     else if(count>0){bool[] mask=new bool[16];for(int i=0;i<16;i++)mask[i]=(bits[n]&(1<<i))!=0;usage="已用 "+count+"/16 位："+BitSpans(mask);}
    }
   }
   commentByIndex.TryGetValue(n,out comment);if(comment==null)comment="";
   rows.Add(new AddressListRow{Address=area+n,Status=status,Usage=usage,Comment=comment});
  }
  return rows;
 }
 // 地址管理概览：总容量、已用、可用（未使用且非匿名）、匿名。
 // 已用/匿名/可用三类互斥；匿名地址列会完整显示配置的匿名区间。
 public static AddressStat BuildStat(Result r,string area){
  int max=EffectiveMax(r,area,0,10);
  var used=UsedMask(r,area,max); var anon=AnonMask(r,area,max);
  int usedCount=0,anonCount=0,freeCount=0,highest=-1,highestFree=-1;
  for(int n=0;n<=max;n++){
   if(used[n]){usedCount++;if(n>highest)highest=n;}
   else if(anon[n])anonCount++;
   else {freeCount++;if(n>highestFree)highestFree=n;}
  }
  List<AddrSpan> spans; if(!r.Anonymous.TryGetValue(area,out spans))spans=new List<AddrSpan>();
  var visible=spans.Where(s=>s.Start<=max).Select(s=>new AddrSpan(Math.Max(0,s.Start),Math.Min(max,s.End))).Where(s=>s.Start<=s.End).ToList();
  return new AddressStat{Area=area,Range=area+"0–"+area+max,Total=max+1,UsedCount=usedCount,HighestUsed=highest>=0?area+highest:"—",FreeCount=freeCount,HighestFree=highestFree>=0?area+highestFree:"—",AnonCount=anonCount,AnonRanges=SpanList(visible,area),Source=r.AnonSource};
 }
 public static List<AddressStat> BuildStats(Result r){
  return new[]{"D","HD","CD","TD","C","T","M","HM"}.Select(area=>BuildStat(r,area)).ToList();
 }
 static string Spans(IEnumerable<int> ns,string area){var a=ns.ToList();if(a.Count==0)return "—";var output=new List<string>();int st=a[0],pr=st;for(int i=1;i<a.Count;i++){if(a[i]==pr+1){pr=a[i];continue;}output.Add(st==pr?area+st:area+st+"–"+area+pr);st=pr=a[i];}output.Add(st==pr?area+st:area+st+"–"+area+pr);return string.Join(", ",output);}
 public static int FindFree(Result r,string area,int from,int to,int length,IEnumerable<Access> reserved){
  int bound=r.Capacity.ContainsKey(area)?r.Capacity[area]:(limits.ContainsKey(area)?limits[area]:int.MaxValue);
  if(!new[]{"D","HD","CD","TD","R","M","HM","C","T","S"}.Contains(area)||from<0||to>bound||length<1||to<from)throw new ArgumentException("地址范围无效或超出本工程容量");
  var used=r.Accesses.Concat(reserved).Where(a=>a.Area==area).ToList();int unit=new[]{"D","HD","CD","TD","R"}.Contains(area)?16:1;
  List<AddrSpan> anon; if(!r.Anonymous.TryGetValue(area,out anon))anon=new List<AddrSpan>();
  for(int n=from;n<=to-length+1;n++){
   if(anon.Any(s=>s.Start<=n+length-1&&n<=s.End))continue;
   int start=n*unit,end=(n+length)*unit-1;if(!used.Any(a=>a.Start<=end&&start<=a.End))return n;
  }return -1;
 }
 public static string Csv(IEnumerable<string[]> rows){return "\uFEFF"+string.Join("\r\n",rows.Select(row=>string.Join(",",row.Select(v=>"\""+((v??"").Length>0&&"=+-@".Contains((v??"")[0])?"'":"")+(v??"").Replace("\"","\"\"")+"\""))));}
 public static void Report(Result r,string path){File.WriteAllText(path,Csv(new[]{new[]{"级别","类型","地址","位置","详情"}}.Concat(r.Findings.Select(f=>new[]{f.Level,f.Kind,f.Address,f.Location,f.Detail}))),new UTF8Encoding(false));}
}
}
