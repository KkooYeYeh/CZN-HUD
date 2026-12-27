using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
static class Recognizer{
 public static string Key(string text){return Regex.Replace(text.ToLowerInvariant(),"[^가-힣a-z0-9]","");}
}
static class Goal{
 public static bool Area(string[] r){return r.Length<7||r[6]=="미확인 구역";}
 public static bool Local(string[] r){return Area(r)&&r[2]!="공통"&&r[2]!="묶음";}
 public static string Id(string[] r){return String.Join("\t",r.Skip(1).Take(3));}
}
static class Bundle{
 public static bool Has(string[] r){return r.Length>7&&!String.IsNullOrWhiteSpace(r[7]);}
 public static string[] Names(string[] r){return r[7].Split('|').Select(s=>s.Trim()).ToArray();}
 public static bool Locked(string s){return Regex.IsMatch(s,@"^미공개(?:\(\d+일\))?$");}
}
static class Guide{
 internal static void Write(string file,string value){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(tmp,value,new UTF8Encoding(true));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }

}
