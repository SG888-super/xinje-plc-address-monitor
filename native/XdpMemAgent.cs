using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
namespace XdpMemAgent {
public static class Program {
 static Dictionary<object,bool> seen=new Dictionary<object,bool>(); static object mgr=null;
 [STAThread] public static int Main(string[] args){
  string tmp=Path.GetTempPath(); string task=Path.Combine(tmp,"XdpMemTask.txt"); string result=Path.Combine(tmp,"XdpMemResult.txt");
  try{
   foreach(Form f in Application.OpenForms) FindMgr(f,0);
   if(mgr==null) { File.WriteAllText(result,"FAIL: ProjectManager not found"); return 1; }
   object plc=mgr.GetType().GetProperty("ActivePLC",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static).GetValue(mgr,null);
   object ctrl=FindType(plc,"HlIEPdBb0DsGPNNvbPW",0);
   if(ctrl==null) { File.WriteAllText(result,"FAIL: comment controller not found"); return 1; }
   Dictionary<string,string> changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(string raw in File.ReadAllLines(task,Encoding.UTF8)){
    if(raw.Length==0) continue; int tab=raw.IndexOf('\t'); if(tab<=0) continue;
    string key=raw.Substring(0,tab).Trim(); string b64=raw.Substring(tab+1).Trim();
    changes[key]=b64.Length==0?"":Encoding.UTF8.GetString(Convert.FromBase64String(b64));
   }
   Invoke(ctrl,"ulGEMiN1s26",new object[]{changes});
   // 读回校验
   object[] a=new object[]{null}; MethodInfo km=Find(ctrl,"kXuEM154nTi",1); if(km==null) throw new Exception("export method missing");
   km.Invoke(ctrl,a); Dictionary<string,string> now=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(object x in (IEnumerable)a[0]){ string n=Convert.ToString(F(x,"ShowRegName")); if(n!=null) now[n]=Convert.ToString(F(x,"Comment")); }
   List<string> bad=new List<string>();
   foreach(KeyValuePair<string,string> kv in changes){ string got; if(!now.TryGetValue(kv.Key,out got)||got!=kv.Value) bad.Add(kv.Key); }
   if(bad.Count>0) { File.WriteAllText(result,"FAIL: verify "+string.Join(",",bad.ToArray())); return 2; }
   File.WriteAllText(result,"OK "+changes.Count);
   return 0;
  }catch(Exception ex){ try{File.WriteAllText(result,"FAIL: "+ex.GetType().Name+": "+ex.Message);}catch{} return 3; }
 }
 static MethodInfo Find(object o,string n,int pc){foreach(MethodInfo m in o.GetType().GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static)) if(m.Name==n&&m.GetParameters().Length==pc) return m; return null;}
 static object Invoke(object o,string n,object[] a){MethodInfo m=Find(o,n,a.Length); if(m==null)throw new Exception("method missing "+n); return m.Invoke(o,a);}
 static object F(object o,string n){try{FieldInfo f=o.GetType().GetField(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);return f==null?null:f.GetValue(o);}catch{return null;}}
 static IEnumerable<FieldInfo> Fields(Type t){for(Type c=t;c!=null&&c!=typeof(object);c=c.BaseType) foreach(FieldInfo fi in c.GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly)) yield return fi;}
 static void FindMgr(object o,int depth){if(o==null||mgr!=null||depth>12)return;Type t=o.GetType();string tn=t.FullName??"";if(t.IsPrimitive||o is string||t.IsValueType)return;if(tn=="XinJe.App.Modules.ProjectManager"){mgr=o;return;}if(tn.StartsWith("System.Windows.Forms.")||tn.StartsWith("System.Drawing.")||tn.StartsWith("BrightIdeasSoftware.")||tn.StartsWith("System.Reflection.")||tn.StartsWith("System.Threading."))return;if(seen.ContainsKey(o))return;seen[o]=true;if(o is IDictionary){int i=0;foreach(DictionaryEntry e in (IDictionary)o){if(e.Value!=null&&!(e.Value is string))FindMgr(e.Value,depth+1);if(mgr!=null||++i>200)break;}return;}if(o is IEnumerable&&!(o is string)){int i=0;foreach(object x in (IEnumerable)o){if(x!=null&&!(x is string))FindMgr(x,depth+1);if(mgr!=null||++i>100)break;}return;}foreach(FieldInfo fi in Fields(t)){if(fi.IsStatic)continue;object v=null;try{v=fi.GetValue(o);}catch{continue;}if(v==null||v is string||v.GetType().IsPrimitive)continue;FindMgr(v,depth+1);if(mgr!=null)return;}}
 static object FindType(object o,string part,int depth){if(o==null||depth>2)return null;Type t=o.GetType();string tn=t.FullName??"";if(tn.IndexOf(part,StringComparison.Ordinal)>=0)return o;if(t.IsPrimitive||o is string||t.IsValueType)return null;if(tn.StartsWith("System.Windows.Forms.")||tn.StartsWith("System.Drawing."))return null;foreach(FieldInfo fi in Fields(t)){if(fi.IsStatic)continue;object v=null;try{v=fi.GetValue(o);}catch{continue;}if(v==null||v is string||v.GetType().IsPrimitive||v is IDictionary||v is IEnumerable)continue;object r=FindType(v,part,depth+1);if(r!=null)return r;}return null;}
}}
