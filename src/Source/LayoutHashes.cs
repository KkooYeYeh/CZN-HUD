using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static partial class Updater {
 internal const int LayoutVersion=3;
 internal static string Fingerprint(IEnumerable<Item> entries,IEnumerable<string> lists=null){
  var rows=new SortedSet<string>(StringComparer.Ordinal){"F\tupdate.json"};
  foreach(string item in entries.Select(x=>x.installPath).Concat(lists??new string[0])){
   string path=item;
   rows.Add("F\t"+path);
   for(int i=path.IndexOf('/');i>0;i=path.IndexOf('/',i+1))rows.Add("D\t"+path.Substring(0,i));
  }
  using(var stream=new MemoryStream(Utf.GetBytes(String.Join("\n",rows))))return Hash(stream);
 }
 static bool QuickMatch(string root,string key,LocalApp entry){
  string name=NameOf(key);
  if(entry==null||entry.files==null||entry.files.Any(i=>i==null||!AllowedTarget(i.installPath,name))||
   entry.files.Count(x=>x.installPath==name)!=1)return false;
  foreach(var item in entry.files){
   string path=Local(root,item.installPath);
   if(!File.Exists(path)||item.stamp!=Stamp(path))return false;
  }
  return true;
 }
}
