using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
namespace PLCGuard {
public static class Tests {
 static int count; static void Check(bool yes,string name){if(!yes)throw new Exception("FAIL "+name);count++;Console.WriteLine("PASS "+name);}
 static Result Parse(string s){var r=new Result();Engine.Instructions(r,s,"test");Engine.FinalizeResult(r);return r;}
 static bool Kind(Result r,string s){return r.Findings.Any(f=>f.Kind==s);}
 static void Int(Stream s,int n){s.WriteByte((byte)(n>>24));s.WriteByte((byte)(n>>16));s.WriteByte((byte)(n>>8));s.WriteByte((byte)n);}
 static void Str(Stream s,string t){byte[] b=Encoding.BigEndianUnicode.GetBytes(t);Int(s,b.Length);s.Write(b,0,b.Length);}
 // 构造一个带全局变量表的 XDP（zip）用于解析测试
 static byte[] XdpWithGlobals(params string[] varDefs){
  using(var ms=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(ms,System.IO.Compression.ZipArchiveMode.Create,true)){
    var sb=new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?><SerialGlobalVarTable><GlobalVarTableList><GVT><GVTName>全局变量表</GVTName><GlobalVars>");
    foreach(var d in varDefs)sb.Append(d);
    sb.Append("</GlobalVars></GVT></GlobalVarTableList></SerialGlobalVarTable>");
    var en=zip.CreateEntry("plc1/globalvartablelist.xmd");using(var sw=new StreamWriter(en.Open(),new UTF8Encoding(false)))sw.Write(sb.ToString());
    var la=zip.CreateEntry("plc1/ladmodules.xmd");using(var sw=new StreamWriter(la.Open()))sw.Write("<SeriableLadModules><LadModuleInfos><LadModuleInfo><Caption>T</Caption><LadNodes><CompressLadNodes>0:0,2,2,LD\tM7,</CompressLadNodes></LadNodes></LadModuleInfo></LadModuleInfos></SeriableLadModules>");
   }
   return ms.ToArray();
  }
 }
 static string Var(string name,string type,string map){return "<VarDataInfo><BaseInfo><VarName>"+name+"</VarName><VarType>"+type+"</VarType><VarMap>"+map+"</VarMap><VarComment>注释</VarComment></BaseInfo></VarDataInfo>";}
 // 构造仅含 PLC 型号与地址管理配置的 XDP，用于容量/匿名地址测试
 static byte[] XdpWithPlc(string model,string plcanon){
  using(var ms=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(ms,System.IO.Compression.ZipArchiveMode.Create,true)){
    if(model!=null){
     var pi=zip.CreateEntry("plc1/plcinfo.xmd");using(var sw=new StreamWriter(pi.Open(),new UTF8Encoding(false)))sw.Write("<SeriablePLCInfo><VerInfo><SelInfo><SerialName>"+model+"</SerialName><ModelName>"+model+"</ModelName></SelInfo></VerInfo></SeriablePLCInfo>");
    }
    if(plcanon!=null){
     var pe=zip.CreateEntry("plc1/plcanon.xmd");using(var sw=new StreamWriter(pe.Open(),new UTF8Encoding(false)))sw.Write(plcanon);
    }
   }
   return ms.ToArray();
  }
 }
 public static int Run(){try{
  // ---- 基础地址解析 ----
  Check(Engine.Addr("Y10",1,true,true,"","").Start==8,"octal IO");
  Check(Engine.Addr("Y8",1,true,true,"","")==null,"invalid octal rejected");
  Check(!Kind(Parse("DMOV D0 D40000"),"地址越界"),"large address not false-flagged as overflow");
  Check(Parse("DMOV D0 D100").Accesses.First(a=>a.Write).Range=="D100..D101","human word range");
  Check(Parse("MOV K1 D100.0").Accesses.First(a=>a.Write).Range=="D100.0","human bit position");
  Check(Parse("BMOV M0 M20 K8").Accesses.First(a=>a.Write).Range=="M20..M27","human bit range");
  Check(Parse("DMOV D0 D100").Accesses.First(a=>a.Write).RawRange.Contains("bit-offset"),"raw range retained for diagnostics");
  Check(Kind(Parse("MOV D0Z0 D100"),"操作数"),"indexed operand coverage gap");
  Check(Kind(Parse("MYSTERY D1 D2"),"未知指令"),"unknown instruction coverage gap");
  Check(Parse("// OUT M1\nLD M1 // OUT M1").Accesses.Count(a=>a.Write)==0,"comments excluded");
  Check(Parse("SFTL M340 M341 K7 K1").Accesses.Any(a=>a.Area=="M"&&a.Start==340)&&Parse("SFTL M340 M341 K7 K1").Accesses.Any(a=>a.Area=="M"&&a.Start==341&&a.End==347),"M table expands shift range");
  var occupied=Parse("DMOV D0 D100");Check(Engine.FindFree(occupied,"D",100,110,2,new Access[0])==102,"allocator avoids full wide range");
  Check(Engine.FindFree(occupied,"D",100,101,2,new Access[0])==-1,"allocator refuses insufficient space");
  Check(Engine.FindFree(occupied,"D",102,110,2,new[]{new Access{Area="D",Start=102*16,End=104*16-1}})==104,"allocator avoids reservations");
  bool rejected=false;try{Engine.FindFree(occupied,"D",69995,70000,1,new Access[0]);}catch(ArgumentException){rejected=true;}Check(rejected,"allocator bounds");
  Check(Engine.Csv(new[]{new[]{"=1+1","quote\"中文"}}).Contains("'=1+1"),"CSV formula escaping");
  Check(Parse("SignalProgram\nProgram Title\nA\nModeType:0\nrowCount:1\nNetwork Stl Start\nOUT M1\nNetwork Stl End\nOUT M2").Accesses.Count==1,"PGM text section only");
  Check(Engine.Decode(Encoding.GetEncoding(936).GetBytes("// 中文注释\r\nLD M1")).Contains("中文"),"GBK text decoding");
  var hd=Parse("DMOV D0 HD600");Check(hd.Accesses.Any(a=>a.Area=="HD"&&a.Write&&a.Range=="HD600..HD601"),"HD retentive register is parsed");
  var compare=Parse("DLD<= HD600 HD700");Check(compare.Unknown==0&&compare.Accesses.Any(a=>a.Range=="HD600..HD601"),"XDP double word comparison");
  Check(Parse("LD>= D6 K10").Accesses.First(a=>a.Token=="D6").Range=="D6","word comparison does not reserve D7");
  Check(Parse("DLD>= D6 K10").Accesses.First(a=>a.Token=="D6").Range=="D6..D7","double word comparison reserves D7");
  Check(Parse("DEDIV D1530 D1526 D1532").Accesses.First(a=>a.Write).Range=="D1532..D1535","DEDIV quotient and remainder four words");
  // ---- 通讯指令 ----
  var rreg=Parse("REGR K1 K-7856 K2 D4000 K2");
  Check(rreg.Unknown==0&&rreg.Accesses.Any(a=>a.Area=="D"&&a.Start==4000*16&&a.End==4001*16+15&&a.Write),"REGR local write range");
  Check(Parse("REGW K1 H216 HD50 K2").Unknown==0&&Parse("REGW K1 H216 HD50 K2").Accesses.Any(a=>a.Area=="HD"&&a.Start==50*16&&a.End==50*16+15&&!a.Write),"REGW local source");
  var mrgw=Parse("MRGW K1 H714 K2 D15028 K2");
  Check(mrgw.Unknown==0&&mrgw.Accesses.Any(a=>a.Area=="D"&&a.Start==15028*16&&a.End==15029*16+15&&!a.Write),"MRGW local source range");
  var colr=Parse("COLR K1 K500 K3 M1 K2");
  Check(colr.Unknown==0&&colr.Accesses.Any(a=>a.Area=="M"&&a.Start==1&&a.End==3&&a.Write),"COLR local coil range");
  var colw=Parse("COLW K1 K500 Y0 K2");
  Check(colw.Unknown==0&&colw.Accesses.Any(a=>a.Area=="Y"&&a.Start==0&&a.End==0&&!a.Write),"COLW local coil");
  var mclw=Parse("MCLW K1 K500 K3 M1 K2");
  Check(mclw.Unknown==0&&mclw.Accesses.Any(a=>a.Area=="M"&&a.Start==1&&a.End==3&&!a.Write),"MCLW local coil range");
  var send=Parse("SEND D10 K4 K2");
  Check(send.Unknown==0&&send.Accesses.Any(a=>a.Area=="D"&&a.Start==10*16&&a.End==13*16+15&&!a.Write),"SEND local buffer");
  var rcv=Parse("RCV D20 K4 K2");
  Check(rcv.Unknown==0&&rcv.Accesses.Any(a=>a.Area=="D"&&a.Start==20*16&&a.End==23*16+15&&a.Write),"RCV local buffer");
  var cfgcr=Parse("CFGCR HD0 K8 K2");
  Check(cfgcr.Unknown==0&&cfgcr.Accesses.Any(a=>a.Area=="HD"&&a.Start==0&&a.End==7*16+15&&a.Write),"CFGCR local params");
  var cfgcw=Parse("CFGCW HD0 K8 K2");
  Check(cfgcw.Unknown==0&&cfgcw.Accesses.Any(a=>a.Area=="HD"&&a.Start==0&&a.End==7*16+15&&!a.Write),"CFGCW local params");
  var sopen=Parse("S_OPEN K1 K1 K0 HD100 M100");
  Check(sopen.Unknown==0&&sopen.Accesses.Any(a=>a.Area=="HD"&&a.Start==100*16&&a.End==108*16+15)&&sopen.Accesses.Any(a=>a.Area=="M"&&a.Start==100&&a.End==109),"S_OPEN parameter and flag blocks");
  var ssend=Parse("S_SEND K1 D1000 K550");
  Check(ssend.Unknown==0&&ssend.Accesses.Any(a=>a.Area=="D"&&a.Start==1000*16&&a.End==1549*16+15&&!a.Write),"S_SEND local buffer");
  var srcv=Parse("S_RCV K1 D1600 K400");
  Check(srcv.Unknown==0&&srcv.Accesses.Any(a=>a.Area=="D"&&a.Start==1600*16&&a.End==1999*16+15&&a.Write),"S_RCV local buffer");
  var mtcp=Parse("M_TCP K1 K1 K0 K3 M10 K1");
  Check(mtcp.Unknown==0&&mtcp.Accesses.Any(a=>a.Area=="M"&&a.Start==10&&a.End==12&&a.Write),"M_TCP read coils local range");
  var mtcpw=Parse("M_TCP K1 K16 K0 K2 D300 K1");
  Check(mtcpw.Unknown==0&&mtcpw.Accesses.Any(a=>a.Area=="D"&&a.Start==300*16&&a.End==301*16+15&&!a.Write),"M_TCP write registers local range");
  var dyncomm=Parse("REGR K1 K0 D100 D200 K2");
  Check(dyncomm.Unknown==1&&Kind(dyncomm,"通讯长度"),"dynamic communication length flagged");
  foreach(string area in new[]{"D","HD","M"}){
   var rr=Parse("MYSTERY "+area+"5");var table=Engine.BuildAddressTable(rr,area,19,10);
   Check(table[0].Used.Contains(area+"5")&&table[0].Available.Contains(area+"0")&&!table[0].Available.Contains("待核实")&&table[1].Block==area+"10–"+area+"19","unknown instruction no longer shows pending suffix "+area);
  }
  // ---- 符号（UNS/SMB）----
  var sym=new Result();sym.Symbols.Add(new Symbol{Name="speed",Address="D1",Note="a",Source="A"});sym.Symbols.Add(new Symbol{Name="speed",Address="D2",Note="b",Source="B"});Engine.FinalizeResult(sym);Check(Kind(sym,"同名不同地址"),"symbol duplicate names");
  var alias=new Result();alias.Symbols.Add(new Symbol{Name="",Address="D01",Note="a",Source="A"});alias.Symbols.Add(new Symbol{Name="",Address="D1",Note="b",Source="B"});Engine.FinalizeResult(alias);Check(Kind(alias,"同址多用途"),"normalized address aliases");
  using(var data=new MemoryStream())using(var uns=new MemoryStream()){
   Int(data,unchecked((int)0xACA12385));Str(data,"SymbolTable");Int(data,1);Str(data,"测试");Str(data,"D100");Str(data,"速度");Str(uns,"表格.smb");Int(uns,(int)data.Length);byte[] payload=data.ToArray();uns.Write(payload,0,payload.Length);var r=new Result();Engine.Uns(r,uns.ToArray(),"fixture");Check(r.Symbols.Count==1&&r.Symbols[0].Name=="测试"&&r.Symbols[0].Note=="速度","real Qt big-endian record format");
   rejected=false;try{Engine.Uns(new Result(),uns.ToArray().Take((int)uns.Length-1).ToArray(),"broken");}catch(InvalidDataException){rejected=true;}Check(rejected,"truncated archive rejected");
  }
  // ---- XDP 梯形图 ----
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var en=zip.CreateEntry("plc1/ladmodules.xmd");using(var sw=new StreamWriter(en.Open()))sw.Write("<SeriableLadModules><LadModuleInfos><LadModuleInfo><Caption>Test</Caption><LadNodes><CompressLadNodes>0:0,2,2,LD\tM7,11,2,21,DMOV\tK1\tHD600,\n1:11,2,21,MOV\tK2\tHD601,\n2:0,2,2,DLD&amp;lt;=\tHD600\tHD700,</CompressLadNodes></LadNodes></LadModuleInfo></LadModuleInfos></SeriableLadModules>".Replace("&amp;lt;","&lt;"));
   }
   var rr=new Result();Engine.Xdp(rr,archive.ToArray(),"fixture");Engine.FinalizeResult(rr);
   Check(rr.Lines==4&&rr.Accesses.Any(a=>a.Token=="M7")&&rr.Accesses.Any(a=>a.Token=="HD700"),"XDP first and subsequent nodes with XML decoding");
  }
  // ---- 全局变量表：解析 + 占用 + 变量名指令 ----
  var gx=new Result();Engine.GlobalVars(gx,XdpWithGlobals(Var("速度设定","DINT","D9000"),Var("工件原点","DINT","HD1020"),Var("页码","INT","D800"),Var("展示数组","DINT[20]","[D720,D799]"),Var("未映射","BOOL","")),"fixture.xdp");
  Check(gx.GlobalVars.Count==5,"global var count parsed");
  Check(gx.VarByName["速度设定"].Area=="D"&&gx.VarByName["速度设定"].Start==9000&&gx.VarByName["速度设定"].End==9001,"DINT global var occupies two words");
  Check(gx.VarByName["工件原点"].Area=="HD"&&gx.VarByName["工件原点"].Start==1020&&gx.VarByName["工件原点"].End==1021,"HD global var parsed");
  Check(gx.VarByName["展示数组"].Start==720&&gx.VarByName["展示数组"].End==799,"array global var range parsed");
  Check(!gx.VarByName.ContainsKey("未映射")&&gx.GlobalVars.Any(g=>g.Name=="未映射"&&string.IsNullOrEmpty(g.Area)),"unmapped BOOL var stays in list without area");
  Engine.FinalizeResult(gx);
  Check(gx.Accesses.Any(a=>a.Area=="D"&&a.Start==9000*16&&a.End==9001*16+15),"global var mapped address counted as access");
  Check(Engine.BuildDTable(gx,9100,10)[900].Used.Contains("D9000")&&Engine.BuildDTable(gx,9100,10)[900].Used.Contains("D9001"),"global var shows in D table used");
  Check(Engine.BuildHDTable(gx,1100,10)[102].Used.Contains("HD1020"),"global var shows in HD table used");
  var gi=new Result();Engine.GlobalVars(gi,XdpWithGlobals(Var("脉冲数","DINT","D300")),"fixture.xdp");Engine.Xdp(gi,XdpWithGlobals(Var("脉冲数","DINT","D300")),"fixture.xdp");Engine.Instructions(gi,"LD SM0\n计算脉冲数 ( 距离 :=脉冲数 )","test");Engine.FinalizeResult(gi);
  Check(gi.Accesses.Any(a=>a.Area=="D"&&a.Start==300*16&&a.Location.Contains("test")),"global var name in FB argument resolves to address");
  Check(gi.Accesses.Any(a=>a.Area=="D"&&a.Token.Contains("脉冲数")&&a.Location.Contains("test")),"resolved var access keeps var name in token");
  // ---- 地址管理寄存器注释 + 按工程实际范围绘制地址表 ----
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var en=zip.CreateEntry("plc1/regcomment.xmd");using(var sw=new StreamWriter(en.Open()))sw.Write("<SeriableRegComment><RegComments /><CompressRegComments>D3168:Z轴移动量\nD48044:原点脉冲数\nHD4500:牙距\nX20:进料报警\nT0:上电延时\n</CompressRegComments></SeriableRegComment>");
   }
   var rr=new Result();Engine.RegComments(rr,archive.ToArray(),"fixture.xdp");Engine.FinalizeResult(rr);
   Check(rr.CommentAddresses.Any(a=>a.Area=="D"&&a.Start==3168*16),"regcomment compressed text D address parsed");
   Check(rr.CommentAddresses.Any(a=>a.Area=="HD"&&a.Start==4500*16),"regcomment HD address parsed");
   Check(rr.CommentAddresses.Any(a=>a.Area=="X"&&a.Start==16),"regcomment X octal address parsed");
   Check(rr.AreaMax["D"]>=48044&&rr.AreaMax["HD"]>=4500,"area max reflects register comment addresses");
   Check(Engine.EffectiveMax(rr,"D",0,10)==48049,"effective max rounds up to block boundary");
    Check(!Engine.BuildDTable(rr)[4804].Used.Contains("D48044"),"regcomment address is not counted as used");
   Check(!rr.Findings.Any(f=>f.Kind=="地址越界"),"regcomment addresses not flagged overflow");
   Check(rr.AddressComments["D3168"]=="Z轴移动量"&&rr.AddressComments["HD4500"]=="牙距","compressed address comments keep note text");
   Check(Engine.BuildDTable(rr)[316].Comment.Contains("D3168 Z轴移动量"),"address table comment column shows live note");
  }
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var en=zip.CreateEntry("plc1/regcomment.xmd");using(var sw=new StreamWriter(en.Open()))sw.Write("<SeriableRegComment><RegComments><RegComment><RegName>D500</RegName><Comment>当前脉冲数</Comment></RegComment><RegComment><Address>D501</Address><Comment>旧格式注释</Comment></RegComment></RegComments><CompressRegComments /></SeriableRegComment>");
   }
   var rr=new Result();Engine.RegComments(rr,archive.ToArray(),"fixture.xdp");
   Check(rr.AddressComments["D500"]=="当前脉冲数"&&rr.AddressComments["D501"]=="旧格式注释","structured regcomment uses RegName/Address and comment text");
  }
  var cr=new Result();cr.AddressComments["D500"]="当前脉冲数";
  cr.CommentAddresses.Add(new Access{Area="D",Start=500*16,End=500*16+15,Token="D500",Location="test",Op="地址管理"});
  cr.GlobalVars.Add(new GlobalVar{Name="当前脉冲数",VarType="LINT",Area="D",Start=500,End=503,Source="test"});
  Engine.FinalizeResult(cr);
  var crow=Engine.BuildDTable(cr).First(r=>r.Block.StartsWith("D500–"));
  Check(crow.Comment.Contains("当前脉冲数")&&crow.Comment.Contains("D500–D503")&&crow.Comment.Contains("64 位"),"comment column shows multiword type width");
  var br=new Result();br.AddressComments["D500"]="当前脉冲数";
  br.CommentAddresses.Add(new Access{Area="D",Start=500*16,End=500*16+15,Token="D500",Location="test",Op="地址管理"});
  br.Accesses.Add(new Access{Area="D",Start=500*16,End=500*16+3,Token="D500.0",Location="test",Op="MOV"});
  Engine.FinalizeResult(br);
  var brow=Engine.BuildDTable(br).First(r=>r.Block.StartsWith("D500–"));
  Check(brow.Comment.Contains("4/16")&&brow.Comment.Contains(".0–.3"),"comment column shows used bit count and spans");
  var flat=Engine.BuildAddressList(cr,"D");
  var f500=flat.First(r=>r.Address=="D500");
  Check(f500.Status=="已用"&&f500.Usage.Contains("D500–D503")&&f500.Usage.Contains("64 位")&&f500.Comment=="当前脉冲数","flat address row shows status usage and editable comment");
  var flatBits=Engine.BuildAddressList(br,"D").First(r=>r.Address=="D500");
  Check(flatBits.Usage.Contains("4/16")&&flatBits.Usage.Contains(".0–.3")&&flatBits.Comment=="当前脉冲数","flat address row shows bit usage separately from comment");
  Check(flat.First(r=>r.Address=="D0").Status=="可用"&&flat.First(r=>r.Address=="D0").Comment=="","flat address row shows free status and empty comment");
  var co=new Result();co.AddressComments["D10"]="仅注释";
  co.CommentAddresses.Add(new Access{Area="D",Start=10*16,End=10*16+15,Token="D10",Location="test",Op="地址管理"});
  Engine.FinalizeResult(co);
  var coFlat=Engine.BuildAddressList(co,"D").First(r=>r.Address=="D10");
  Check(coFlat.Status=="可用"&&coFlat.Comment=="仅注释"&&coFlat.Usage=="","comment alone does not mark an address used");
  Check(Engine.BuildDTable(co).First(r=>r.Block.StartsWith("D10–")).Used=="—","grouped table also ignores comment-only address");
  string tmpXdp=Path.Combine(Path.GetTempPath(),"plcguard_comment_"+Guid.NewGuid().ToString("N")+".xdp");
  try{
   using(var fs=File.Create(tmpXdp))using(var zip=new System.IO.Compression.ZipArchive(fs,System.IO.Compression.ZipArchiveMode.Create)){
    var en=zip.CreateEntry("plc1/regcomment.xmd");using(var sw=new StreamWriter(en.Open()))sw.Write("<SeriableRegComment><Version>1</Version><RegComments /><CompressRegComments>D500:旧注释\nD501:保留注释\n</CompressRegComments></SeriableRegComment>");
    var en2=zip.CreateEntry("plc1/other.txt");using(var sw=new StreamWriter(en2.Open()))sw.Write("keep");
   }
   var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"D500","当前脉冲数"},{"D501",""},{"D502","新增注释"}};
   string err;bool ok=Engine.UpdateRegComments(tmpXdp,changes,out err);
   Check(ok&&string.IsNullOrEmpty(err),"update regcomment returns success");
   byte[] changed=File.ReadAllBytes(tmpXdp);var wr=new Result();Engine.RegComments(wr,changed,"temp.xdp");
   Check(wr.AddressComments["D500"]=="当前脉冲数"&&!wr.AddressComments.ContainsKey("D501")&&wr.AddressComments["D502"]=="新增注释","regcomment writeback updates deletes and adds compressed notes");
   using(var z=new System.IO.Compression.ZipArchive(new MemoryStream(changed),System.IO.Compression.ZipArchiveMode.Read)){
    var oe=z.GetEntry("plc1/other.txt");using(var sr=new StreamReader(oe.Open()))Check(sr.ReadToEnd()=="keep","regcomment writeback preserves other zip entries");
   }
   using(var fs=File.Create(tmpXdp))using(var zip=new System.IO.Compression.ZipArchive(fs,System.IO.Compression.ZipArchiveMode.Create)){
    var en=zip.CreateEntry("plc1/regcomment.xmd");using(var sw=new StreamWriter(en.Open()))sw.Write("<SeriableRegComment><RegComments><RegComment><RegName>D600</RegName><Comment>旧结构注释</Comment></RegComment></RegComments><CompressRegComments /></SeriableRegComment>");
   }
   ok=Engine.UpdateRegComments(tmpXdp,new Dictionary<string,string>{{"D600","结构化更新"}},out err);
   var ws=new Result();Engine.RegComments(ws,File.ReadAllBytes(tmpXdp),"temp.xdp");
   Check(ok&&ws.AddressComments["D600"]=="结构化更新","regcomment writeback updates structured notes");
  }finally{try{File.Delete(tmpXdp);}catch{}}
  var dyn=Parse("DMOV D0 D42004");Check(dyn.AreaMax["D"]>=42005,"area max from instruction wide write");
  // ---- 容量整段展示：型号容量 + 地址管理配置 ----
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var pi=zip.CreateEntry("plc1/plcinfo.xmd");using(var sw=new StreamWriter(pi.Open()))sw.Write("<SeriablePLCInfo><VerInfo><SelInfo><ModelName>XD5E-60T10</ModelName></SelInfo></VerInfo></SeriablePLCInfo>");
    var pe=zip.CreateEntry("plc1/plcanon.xmd");using(var sw=new StreamWriter(pe.Open()))sw.Write("<AnonNodeSave><regAddr><RegAnonAddr><sRegAddr>D</sRegAddr><regGroup><string>D60000-D69999</string></regGroup></RegAnonAddr><RegAnonAddr><sRegAddr>HD</sRegAddr><regGroup><string>HD15000-HD24999</string></regGroup></RegAnonAddr></regAddr></AnonNodeSave>");
   }
   var rr=new Result();Engine.PlcCapacity(rr,archive.ToArray(),"fixture.xdp");Engine.FinalizeResult(rr);
   Check(rr.PlcModel=="XD5E-60T10","PLC model read from plcinfo");
   Check(rr.Capacity["D"]==69999,"XD5E model capacity sets D69999");
   Check(rr.Capacity["HD"]==24999,"XD5E model capacity sets HD24999");
   Check(rr.Capacity["M"]==69999&&rr.Capacity["HM"]==11999,"XD5E model capacity sets M/HM");
   Check(Engine.EffectiveMax(rr,"D",0,10)==69999,"D table draws full capacity range to 69999");
   Check(Engine.BuildDTable(rr).Count==7000,"D table has all 7000 groups across full capacity");
  }
  // 未配 plcanon 的 XD5E 工程仍按型号表给出容量
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var pi=zip.CreateEntry("plc1/plcinfo.xmd");using(var sw=new StreamWriter(pi.Open()))sw.Write("<SeriablePLCInfo><VerInfo><SelInfo><ModelName>XD2-32</ModelName></SelInfo></VerInfo></SeriablePLCInfo>");
   }
   var rr=new Result();Engine.PlcCapacity(rr,archive.ToArray(),"fixture.xdp");
   Check(rr.Capacity["M"]==7999&&rr.Capacity["D"]==7999,"XD2 model fallback capacity");
  }
  // ---- XD5 / XDM 型号容量 + 地址管理默认匿名区间 ----
  string autoPlcanon="<AnonNodeSave><bAuto>true</bAuto><regAddr><RegAnonAddr><sRegAddr>D</sRegAddr><regGroup /></RegAnonAddr></regAddr></AnonNodeSave>";
  var xdm=new Result();Engine.PlcCapacity(xdm,XdpWithPlc("XDM-32T4",autoPlcanon),"fixture.xdp");
  Check(xdm.PlcModel=="XDM-32T4"&&xdm.Capacity["D"]==69999&&xdm.Capacity["HD"]==24999&&xdm.Capacity["CD"]==4999&&xdm.Capacity["TD"]==4999&&xdm.Capacity["M"]==69999&&xdm.Capacity["HM"]==11999,"XDM-32T4 full physical capacity");
  Check(xdm.Anonymous["D"].Any(s=>s.Start==35000&&s.End==69999),"XDM default D anonymous range D35000-D69999");
  Check(xdm.Anonymous["HD"].Any(s=>s.Start==15000&&s.End==24999)&&xdm.Anonymous["M"].Any(s=>s.Start==35000&&s.End==69999),"XDM default HD/M anonymous ranges");
  Check(xdm.Anonymous["C"].Any(s=>s.Start==3000&&s.End==4999)&&xdm.Anonymous["T"].Any(s=>s.Start==3000&&s.End==4999),"C/T anonymous ranges follow CD/TD");
  var xdmRows=Engine.BuildDTable(xdm);
  Check(xdmRows.Count==7000,"XDM D table covers D0-D69999");
  Check(xdmRows[0].Anon=="—"&&xdmRows[0].Available.Contains("D0"),"D0 is user-available in default mode");
  Check(xdmRows[3500].Anon.Contains("D35000")&&xdmRows[3500].Available=="—","D35000-D35009 is anonymous, not available");
  Check(xdmRows[6999].Anon.Contains("D69990")&&xdmRows[6999].Available=="—","D69990-D69999 is anonymous");
  var xd5=new Result();Engine.PlcCapacity(xd5,XdpWithPlc("XD5-32T4",autoPlcanon),"fixture.xdp");
  Check(xd5.Capacity["D"]==69999&&xd5.Capacity["C"]==4999&&xd5.Capacity["T"]==4999,"XD5-32T4 uses D69999 / C4999 / T4999");
  // 手动模式空表：没有匿名地址，不能回退到型号默认值
  string manualEmpty="<AnonNodeSave><bAuto>false</bAuto><regAddr><RegAnonAddr><sRegAddr>D</sRegAddr><regGroup /></RegAnonAddr></regAddr></AnonNodeSave>";
  var me=new Result();Engine.PlcCapacity(me,XdpWithPlc("XDM-32T4",manualEmpty),"fixture.xdp");
  Check(me.Anonymous["D"].Count==0&&me.AnonSource.Contains("手动"),"manual empty anonymous table stays empty");
  var meRows=Engine.BuildDTable(me);
  Check(meRows[3500].Anon=="—"&&meRows[3500].Available.Contains("D35000"),"manual empty table makes D35000 available");
  // 手动模式配置区间：容量不因匿名区间变窄
  string manualRange="<AnonNodeSave><bAuto>false</bAuto><regAddr><RegAnonAddr><sRegAddr>D</sRegAddr><regGroup><string>D50000-D59999</string></regGroup></RegAnonAddr></regAddr></AnonNodeSave>";
  var mr=new Result();Engine.PlcCapacity(mr,XdpWithPlc("XDM-32T4",manualRange),"fixture.xdp");
  Check(mr.Anonymous["D"].Count==1&&mr.Anonymous["D"][0].Start==50000&&mr.Anonymous["D"][0].End==59999,"manual anonymous range parsed");
  Check(mr.Capacity["D"]==69999&&mr.AnonSource.Contains("手动"),"manual anonymous range keeps full capacity");
  // 自动模式以型号默认表为准，忽略保存的旧区间
  string autoWithSaved="<AnonNodeSave><bAuto>true</bAuto><regAddr><RegAnonAddr><sRegAddr>D</sRegAddr><regGroup><string>D1000-D2000</string></regGroup></RegAnonAddr></regAddr></AnonNodeSave>";
  var aw=new Result();Engine.PlcCapacity(aw,XdpWithPlc("XDM-32T4",autoWithSaved),"fixture.xdp");
  Check(aw.Anonymous["D"].Any(s=>s.Start==35000&&s.End==69999),"auto mode uses model defaults instead of saved group");
  // 地址管理统计
  var statR=new Result();statR.Capacity["D"]=69999;statR.Anonymous["D"]=new List<AddrSpan>{new AddrSpan(35000,69999)};Engine.Instructions(statR,"DMOV D0 D100","test");Engine.FinalizeResult(statR);
  var st=Engine.BuildStat(statR,"D");
  Check(st.Total==70000&&st.UsedCount+st.FreeCount+st.AnonCount==st.Total,"D statistics categories add up");
  Check(st.UsedCount==4&&st.HighestUsed=="D101","D statistics used count and highest address");
  Check(st.AnonCount==35000&&st.AnonRanges.Contains("D35000")&&st.FreeCount==34996,"D statistics anonymous count and free count");
  Check(st.HighestFree=="D34999","D statistics highest free address stops before anonymous region");
  Check(Engine.BuildStats(statR).Count==8,"address management overview has 8 areas");
  var ffr=new Result();ffr.Capacity["D"]=69999;ffr.Anonymous["D"]=new List<AddrSpan>{new AddrSpan(35000,69999)};
  Check(Engine.FindFree(ffr,"D",34999,36000,1,new Access[0])==34999,"allocator can use last user address D34999");
  Check(Engine.FindFree(ffr,"D",35000,36000,1,new Access[0])==-1,"allocator skips anonymous addresses");
  // ---- FB/POU 引脚直接填写寄存器：按引脚类型计算占用宽度 ----
  string pouXml="<?xml version=\"1.0\" encoding=\"utf-8\"?><SerialPOU><POUList><POUInfo><Name>FB_LAD</Name><ParamVars>"
   +"<VarDataInfo><BaseInfo><VarName>VAR2</VarName><VarClassify>VAR_INPUT</VarClassify><VarType>INT</VarType></BaseInfo></VarDataInfo>"
   +"<VarDataInfo><BaseInfo><VarName>VAR1</VarName><VarClassify>VAR_OUTPUT</VarClassify><VarType>INT</VarType></BaseInfo></VarDataInfo>"
   +"</ParamVars><Type>FunctionBlock</Type><Language>LAD</Language></POUInfo></POUList>"
   +"<STPOUList><POUInfo><Name>FB_WIDE</Name><ParamVars>"
   +"<VarDataInfo><BaseInfo><VarName>inArr</VarName><VarClassify>VAR_INPUT</VarClassify><VarType>DINT[20]</VarType></BaseInfo></VarDataInfo>"
   +"<VarDataInfo><BaseInfo><VarName>outStr</VarName><VarClassify>VAR_OUTPUT</VarClassify><VarType>STRING(21)</VarType></BaseInfo></VarDataInfo>"
   +"</ParamVars><Type>FunctionBlock</Type><Language>ST</Language></POUInfo></STPOUList></SerialPOU>";
  string gvXml="<SerialGlobalVarTable><GlobalVarTableList><GVT><GlobalVars>"
   +"<VarDataInfo><BaseInfo><VarName>FB_LAD_1</VarName><VarClassify>VAR_GLOBAL</VarClassify><VarType>FB_LAD</VarType><VarMap /></BaseInfo></VarDataInfo>"
   +"<VarDataInfo><BaseInfo><VarName>FB_WIDE_1</VarName><VarClassify>VAR_GLOBAL</VarClassify><VarType>FB_WIDE</VarType><VarMap /></BaseInfo></VarDataInfo>"
   +"</GlobalVars></GVT></GlobalVarTableList></SerialGlobalVarTable>";
  string ladXml="<SeriableLadModules><LadModuleInfos><LadModuleInfo><Caption>T</Caption><LadNodes><CompressLadNodes>"
   +"0:0,0,2,LD\tSM0,11,0,45,FB_LAD_1\t(\tVAR2 :=D560\t|VAR1 =&gt;D60\t),\n"
   +"1:0,0,2,LD\tSM0,11,0,45,FB_WIDE_1\t(\tinArr :=D1000\t|outStr =&gt;D2000\t),\n"
   +"</CompressLadNodes></LadNodes></LadModuleInfo></LadModuleInfos></SeriableLadModules>";
  using(var archive=new MemoryStream()){
   using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){
    var e1=zip.CreateEntry("plc1/poulist.xmd");using(var sw=new StreamWriter(e1.Open()))sw.Write(pouXml);
    var e2=zip.CreateEntry("plc1/globalvartablelist.xmd");using(var sw=new StreamWriter(e2.Open()))sw.Write(gvXml);
    var e3=zip.CreateEntry("plc1/ladmodules.xmd");using(var sw=new StreamWriter(e3.Open()))sw.Write(ladXml);
   }
   var pr=new Result();Engine.GlobalVars(pr,archive.ToArray(),"fixture.xdp");Engine.Xdp(pr,archive.ToArray(),"fixture.xdp");Engine.FinalizeResult(pr);
   Check(!pr.Findings.Any(f=>f.Kind=="未知指令"),"FB calls recognized by POU definitions");
   Check(pr.Accesses.Any(a=>a.Area=="D"&&a.Start==560*16&&a.End==560*16+15&&!a.Write),"POU INT input pin D560 occupies one word");
   Check(pr.Accesses.Any(a=>a.Area=="D"&&a.Start==60*16&&a.End==60*16+15&&a.Write),"POU INT output pin D60 occupies one word");
   Check(pr.Accesses.Any(a=>a.Area=="D"&&a.Start==1000*16&&a.End==1039*16+15&&!a.Write),"POU DINT[20] input occupies 40 words");
   Check(pr.Accesses.Any(a=>a.Area=="D"&&a.Start==2000*16&&a.End==2010*16+15&&a.Write),"POU STRING(21) output occupies 11 words");
  }
  // ---- FB/POU 中文引脚名、实例名与数组元素实参 ----
  var cn=new Result();
  var fn=new PouDef{Name="伺服当前位置",Type="Function",Language="ST"};
  fn.Params["当前脉冲数"]=new PouParam("当前脉冲数","VAR_INPUT","DINT");
  fn.Params["单圈脉冲数"]=new PouParam("单圈脉冲数","VAR_INPUT","DINT");
  fn.Params["单圈距离"]=new PouParam("单圈距离","VAR_INPUT","DINT");
  fn.Params["当前位置"]=new PouParam("当前位置","VAR_OUTPUT","DINT");
  cn.Pous.Add("伺服当前位置",fn);
  Engine.Instructions(cn,"伺服当前位置\t(\t当前脉冲数 :=D30\t|单圈脉冲数 :=D31\t|单圈距离 :=D32\t|当前位置 =>D33\t)","test");
  Engine.FinalizeResult(cn);
  Check(cn.Accesses.Count(a=>a.Op.Contains("引脚"))==4,"Chinese pin names are recognized");
  Check(cn.Accesses.Any(a=>a.Token=="D30"&&a.Area=="D"&&a.Start==30*16&&a.End==31*16+15&&!a.Write),"Chinese pin input D30 resolves as DINT");
  Check(cn.Accesses.Any(a=>a.Token=="D33"&&a.Area=="D"&&a.Start==33*16&&a.End==34*16+15&&a.Write),"Chinese pin output D33 resolves as DINT write");
  Check(!cn.Findings.Any(f=>f.Kind=="操作数"||f.Kind=="未知指令"),"Chinese pin call adds no uncovered findings");
  var fb=new PouDef{Name="计算多个打孔频率",Type="FunctionBlock",Language="ST"};
  fb.Params["一圈脉冲数"]=new PouParam("一圈脉冲数","VAR_INPUT","DINT");
  fb.Params["RPM"]=new PouParam("RPM","VAR_INPUT","DINT[10]");
  fb.Params["HZ"]=new PouParam("HZ","VAR_OUTPUT","DINT[10]");
  fb.Params["index"]=new PouParam("index","VAR","INT");
  var fbr=new Result();fbr.Pous.Add("计算多个打孔频率",fb);
  fbr.AllGlobalVars.Add("计算多个频率_1",new GlobalVar{Name="计算多个频率_1",VarType="计算多个打孔频率"});
  fbr.VarByName.Add("脉冲数",new GlobalVar{Name="脉冲数",VarType="DINT",Area="D",Start=200,End=201});
  fbr.VarByName.Add("电机RPM",new GlobalVar{Name="电机RPM",VarType="DINT[10]",Area="HD",Start=100,End=119});
  Engine.Instructions(fbr,"计算多个频率_1\t(\t一圈脉冲数 :=脉冲数\t|RPM :=电机RPM\t|HZ =>D300\t)","test");
  Engine.FinalizeResult(fbr);
  Check(fbr.Accesses.Any(a=>a.Op.Contains("引脚 一圈脉冲数")&&a.Area=="D"&&a.Start==200*16&&a.End==201*16+15&&!a.Write),"mixed Chinese/ASCII FB pins resolve global DINT variable");
  Check(fbr.Accesses.Any(a=>a.Op.Contains("引脚 RPM")&&a.Area=="HD"&&a.Start==100*16&&a.End==119*16+15&&!a.Write),"FB array pin resolves mapped array variable");
  Check(fbr.Accesses.Any(a=>a.Op.Contains("引脚 HZ")&&a.Area=="D"&&a.Start==300*16&&a.End==319*16+15&&a.Write),"Chinese FB output array pin D300 occupies D300-D319");
  Check(!fbr.Findings.Any(f=>f.Kind=="操作数"||f.Kind=="未知指令"),"FB instance pins add no uncovered findings");
  var bare=new Result();bare.Pous.Add("测试FB",fb);
  Engine.Instructions(bare,"测试FB_7\t(\t一圈脉冲数 :=D10\t|RPM :=D20\t|HZ =>D40\t)","test");
  Check(bare.Accesses.Count(a=>a.Op.Contains("引脚"))==3,"FB instance suffix _N resolves definition by base name");
  var arr=new Result();arr.Pous.Add("伺服当前位置",fn);
  arr.VarByName.Add("位置组",new GlobalVar{Name="位置组",VarType="DINT[4]",Area="D",Start=100,End=107});
  Engine.Instructions(arr,"伺服当前位置\t(\t当前脉冲数 :=位置组[1]\t|单圈脉冲数 :=D1\t|单圈距离 :=D2\t|当前位置 =>D3\t)","test");
  Engine.FinalizeResult(arr);
  Check(arr.Accesses.Any(a=>a.Token=="位置组[1]"&&a.Area=="D"&&a.Start==102*16&&a.End==103*16+15&&!a.Write),"indexed array element pin actual resolves to its element range");
  Check(!arr.Findings.Any(f=>f.Kind=="操作数"),"indexed array element pin actual adds no uncovered finding");
  // ---- 绘制零尺寸防崩溃回归 ----
  using(var zbmp=new System.Drawing.Bitmap(8,8))using(var zg=System.Drawing.Graphics.FromImage(zbmp)){
   var zargs=new System.Windows.Forms.PaintEventArgs(zg,new System.Drawing.Rectangle(0,0,0,0));
   var sp=new SidebarPanel();sp.Size=new System.Drawing.Size(224,0);
   var sm=typeof(SidebarPanel).GetMethod("OnPaintBackground",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   bool zeroOk=true;try{sm.Invoke(sp,new object[]{zargs});}catch(System.Reflection.TargetInvocationException){zeroOk=false;}
   Check(zeroOk,"sidebar paint handles zero height without exception");
   var hp=new HeroPanel();hp.Size=new System.Drawing.Size(0,0);
   var hm=typeof(HeroPanel).GetMethod("OnPaintBackground",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   zeroOk=true;try{hm.Invoke(hp,new object[]{zargs});}catch(System.Reflection.TargetInvocationException){zeroOk=false;}
   Check(zeroOk,"hero panel paint handles zero size without exception");
   sp.Dispose();hp.Dispose();
  }
  Console.WriteLine("TOTAL "+count+" passed");return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}}
}
}
