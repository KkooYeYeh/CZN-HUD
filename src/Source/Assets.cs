using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

internal static class Assets {
 internal sealed class GameInfo {
  public Dictionary<string,string> terms{get;set;}
  public int[] arrowCyan{get;set;}
  public int[] pinCyan{get;set;}
  public int[] toastBounds{get;set;}
  public int[] toastViolet{get;set;}
  public int[] toastText{get;set;}
  public int[] flameMinimum{get;set;}
  public int[] sortieMinimum{get;set;}
  public string process{get;set;}
  public int[] bounds{get;set;}
  public double[] storyRegion{get;set;}
  public string[] continueText{get;set;}
  public string[] successInk{get;set;}
  public string[] diceSuccess{get;set;}
  public string[] diceFailure{get;set;}
  public int[] tileKinds{get;set;}
  public int[] tileDefaults{get;set;}
  public string[] Names{get;set;}
  public string[] ShortNames{get;set;}
  public int[][] Presets{get;set;}
 }
 internal static readonly string[] Paths={"DB/GameData.json","DB/Language.json"};
 // Probes load the real binary from its own installation. Apply.exe runs one level below it.
 static T Read<T>(string rel){
  byte[] restored;
  if(Prepared!=null&&Prepared.TryGetValue(rel,out restored))
   return new JavaScriptSerializer().Deserialize<T>(Updater.Utf.GetString(restored).TrimStart('\uFEFF'));
  string path=typeof(Assets).Assembly.Location;
  string dir=Path.GetDirectoryName(path);
  if(Path.GetFileName(path)=="Apply.exe"&&Path.GetFileName(dir).StartsWith(".czn-update-"))dir=Path.GetDirectoryName(dir);
  string file=Path.Combine(dir,rel);
  foreach(string entry in new[]{dir,Path.GetDirectoryName(file),file})
   if((File.GetAttributes(entry)&FileAttributes.ReparsePoint)!=0)throw new IOException(entry);
  if(new FileInfo(file).Length>2097152)throw new InvalidDataException(file);
  return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(file));
 }
 [ThreadStatic] internal static bool Bootstrap;
 [ThreadStatic] internal static Dictionary<string,byte[]> Prepared;
 static class Texts {static Texts(){}internal static readonly Dictionary<string,string> Items=Read<Dictionary<string,string>>(Paths[1]);}
 internal static string G(string id){return Game.terms[id];}
 internal static string T(string id){return Bootstrap?"복구 자료를 확인할 수 없습니다. "+id:Texts.Items[id];}
 static class Rules {static Rules(){}internal static readonly GameInfo Value=Read<GameInfo>(Paths[0]);}
 internal static GameInfo Game{get{return Rules.Value;}}
 internal static void Validate(){
  var g=Game;
  if(g.pinCyan.Length!=5||g.arrowCyan.Length!=5||g.flameMinimum.Length!=3||g.sortieMinimum.Length!=7||g.toastBounds.Length!=4||g.toastViolet.Length!=5||g.toastText.Length!=4||g.bounds.Length!=4||g.storyRegion.Length!=8||g.Names.Length!=10||g.ShortNames.Length!=10||g.Presets.Length<6||g.Presets.Any(a=>a.Length!=10)||
    g.tileDefaults.Length!=3||g.tileDefaults.Any(x=>!g.tileKinds.Contains(x))||g.continueText.Length==0||g.successInk.Length==0||
    String.IsNullOrWhiteSpace(g.process)||
    Texts.Items.Count==0)throw new InvalidDataException("DB");
 }
}

