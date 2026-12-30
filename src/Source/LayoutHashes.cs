using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

static partial class Updater {
 internal const int LayoutVersion=1;
 internal static string Fingerprint(IEnumerable<Item> entries){
  string text=String.Join("\n",entries.OrderBy(x=>x.installPath,StringComparer.Ordinal).Select(x=>x.installPath+"\t"+x.sha256));
  using(var stream=new MemoryStream(Utf.GetBytes(text)))return Hash(stream);
 }
 static bool QuickMatch(string root,string key,LocalApp entry){
  string name=NameOf(key);
  if(entry==null||entry.files==null||entry.files.Any(i=>i==null||!AllowedTarget(i.installPath,name))||
   entry.files.Count(x=>x.installPath==name)!=1||entry.layoutSha256!=Fingerprint(entry.files))return false;
  foreach(var item in entry.files){
   string path=Local(root,item.installPath);
   if(!File.Exists(path)||item.stamp!=Stamp(path))return false;
  }
  return true;
 }
 // Only move the obsolete CZN cache, after its replacement is written.
 static void RetireCache(){
  string file=Local(Root,"hashes.json");
  if(!File.Exists(file)||new FileInfo(file).Length>2097152)return;
  try{
   var raw=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(file,Utf));
   if(raw==null||!raw.ContainsKey("format")||!Object.Equals(raw["format"],"CZN.Layout/1")||!raw.ContainsKey("apps"))return;
   string folder=Local(Root,"Data/Backup/Legacy-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(folder);
   File.Move(file,Path.Combine(folder,"hashes.json"));
  }catch(Exception e){System.Diagnostics.Trace.WriteLine(e.Message);}
 }
}
