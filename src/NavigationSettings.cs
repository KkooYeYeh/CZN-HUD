using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Guide {
 // Priority IDs have the same meaning in the two route planners.
 internal static readonly int[] kinds={0,10,3,4,7,8,9,6,2};
 static int LegacyRank(string weights){
  int[] presetIds={1,2,5,1,8,3};
  for(int i=0;i<presetIds.Length;i++)if(weights==String.Join(",",Route.Presets[i]))return presetIds[i];
  return 1;
 }

 // Data/Navigation.txt: ranks, alternate route and goal flags on line 1,
 // navigation enabled on line 2. Keep the actual map and app settings local.
 static string NavPath {get{return Path.Combine(Home,"Navigation.txt");}}
 static string NormalizeRanks(string value,string weights){
  string[] parts=value.Split(',');
  int a,b,c,goals=0;
  if((parts.Length!=4&&parts.Length!=5)||
     !Int32.TryParse(parts[0],out a)||a<0||a>=kinds.Length||
     !Int32.TryParse(parts[1],out b)||b<0||b>=kinds.Length||
     !Int32.TryParse(parts[2],out c)||c<0||c>=kinds.Length||
     (parts[3]!="0"&&parts[3]!="1")||
     (parts.Length==5&&(!Int32.TryParse(parts[4],out goals)||goals<0||goals>127||Sortie.Mode(goals)>Sortie.Manual)))return null;
  if(a==0)a=LegacyRank(weights);
  return a+","+b+","+c+","+parts[3]+","+goals;
 }
 static IEnumerable<string> OldNavigationFiles(){
  var navi=Path.Combine(Home,"Options.txt");
  if(File.Exists(navi))yield return navi;
  var library=Path.Combine(Home,Storage.Library);
  if(!Directory.Exists(library)||(File.GetAttributes(library)&FileAttributes.ReparsePoint)!=0)yield break;
  foreach(var dir in Directory.GetDirectories(library).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
   if(Path.GetFileName(dir).StartsWith(".")||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
   var path=Path.Combine(dir,"Options.txt");
   if(File.Exists(path)&&File.Exists(Path.Combine(dir,Storage.Catalog)))yield return path;
  }
 }
 // Called before any edition, including Achv, can rewrite the legacy timestamps.
 static void MigrateNavigation(){
  if(File.Exists(NavPath))return;
  var files=OldNavigationFiles().ToList();
  if(files.Count==0)return;
  string best=null;
  DateTime latest=DateTime.MinValue;
  var backup=Path.Combine(Home,"Navigation Backups",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff"));
  foreach(string path in files){
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("설정 파일의 연결 경로를 확인하세요.");
   bool navi=Path.GetDirectoryName(path)==Home;
   string dest=navi?Path.Combine(backup,"Navi"):Path.Combine(backup,"HUD",Path.GetFileName(Path.GetDirectoryName(path)));
   Directory.CreateDirectory(dest);
   string copy=Path.Combine(dest,"Options.txt");
   File.Copy(path,copy);
   var lines=File.ReadAllLines(copy);
   int rank=navi?1:6,flag=navi?4:8;
   if(lines.Length<=rank)continue;
   string ranks=NormalizeRanks(lines[rank],lines[0]);
   string enabled=lines.Length>flag?lines[flag].Split(',')[0]:"1";
   if(ranks==null||(enabled!="0"&&enabled!="1"))continue;
   var saved=File.GetLastWriteTimeUtc(path);
   if(best==null||saved>=latest){
    best=ranks+"\r\n"+enabled;
    latest=saved;
   }
  }
  // A weights-only legacy format gets its first priority from the old preset.
  if(best==null){
   var lines=File.ReadAllLines(files.OrderByDescending(File.GetLastWriteTimeUtc).First());
   best=LegacyRank(lines.FirstOrDefault())+",0,0,1,0\r\n1";
  }
  Write(NavPath,best);
 }
#if !ACHV
 static string AnchorPath{get{return Path.Combine(Home,"Navigation Anchors.txt");}}
 void LoadNavigation(){
  if(File.Exists(AnchorPath)){
   int floor,total;var pair=File.ReadAllText(AnchorPath).Trim().Split(',');
   if(pair.Length==3&&pair[2]=="chaos")trip.RestoreAnchors(0,0,true);
   else if(pair.Length==2&&int.TryParse(pair[0],out floor)&&int.TryParse(pair[1],out total)&&floor>=0&&total>=floor)
    trip.RestoreAnchors(floor,total);
  }
  if(!File.Exists(NavPath)){Priorities();return;}
  var lines=File.ReadAllLines(NavPath);
  string ranks=lines.Length==2?NormalizeRanks(lines[0],legacyWeights):null;
  if(ranks==null||(lines[1]!="0"&&lines[1]!="1"))
   throw new InvalidDataException("Data\\Navigation.txt의 경로 설정을 확인하세요. 이전 설정은 Navigation Backups 폴더에서 확인할 수 있습니다.");
  LoadRanks(ranks);
  navOn.Checked=lines[1]=="1";
 }
 void SaveNavigation(){
  string marks=trip.FloorAnchors+","+trip.TotalAnchors+(trip.ChaosMode?",chaos":"");
  if(!File.Exists(AnchorPath)||File.ReadAllText(AnchorPath)!=marks)Write(AnchorPath,marks);
  string value=RankPrefs()+"\r\n"+(navOn.Checked?"1":"0");
  if(!File.Exists(NavPath)||File.ReadAllText(NavPath)!=value)Write(NavPath,value);
 }
#endif
}
