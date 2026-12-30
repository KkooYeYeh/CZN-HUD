using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Invoked under the desktop singleton lock, before opening or seeding a season.
// A layout revision is independent of the three application versions.
sealed class LegacyInstall {
 internal const int Revision=1;
 const string Marker="LayoutRevision",Request="ReviewLegacy";
 static string At(string name){return Updater.Local(Updater.Root,name);}
 static bool Due(){
  int done;
  return !Int32.TryParse(AppSettings.Get(Marker),out done)||done<Revision||AppSettings.Flag(Request);
 }
 internal static bool AdminRequested(string key){
  if(!Due()||AppSettings.Has(key))return AppSettings.Flag(key);
  foreach(string path in Paths(key))if(File.Exists(path))return File.ReadAllText(path).Trim()=="1";
  return false;
 }
 internal static string Notice="";
 internal static bool Ran;
 internal static void Ensure(){
  if(!Due())return;
  var run=new LegacyInstall();
  run.Import();Ran=true;
  int prior;Int32.TryParse(AppSettings.Get(Marker),out prior);
  AppSettings.Set(Marker,Math.Max(prior,Revision).ToString());
  if(AppSettings.Flag(Request)){
   AppSettings.Set(Request,null);
   Notice="구버전 자료 정리 완료  ·  격리 "+run.saved.Count+"건";
  }
  if(run.skipped.Count>0)Notice="구버전 자료 확인 필요  ·  원본 유지 "+run.skipped.Count+"건  ·  "+run.skipped[0];
 }
 readonly string backup="Data/Backup/Legacy-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff");
 readonly List<string> saved=new List<string>(),skipped=new List<string>();
 void Keep(string path){skipped.Add(path);}
 void Retire(string path){
  string rel=path.Substring(Updater.Root.Length+1);
  string dest=At(backup);
  Directory.CreateDirectory(dest);
  foreach(string name in rel.Split('\\')){
   dest=Path.Combine(dest,name);
   if(Directory.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException(dest);
  }
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  if(Directory.Exists(path))Directory.Move(path,dest);else File.Move(path,dest);
  saved.Add(rel);
 }
 static readonly string[] Libraries={"Data/Seasons","Data/Season","Achievements","Seasons","Season","Data/Achievements"};
 static IEnumerable<string> Paths(string key){
  yield return At("Data/"+key+".txt");
  if(key=="Selected")foreach(string folder in Libraries)yield return At(folder+"/Selected.txt");
  else yield return At("Achievements/"+key+".txt");
  if(key=="StartInTray"){
   yield return At(Edition.Tasks?"Data/AchievementsTray.txt":"Data/NavigationTray.txt");
   yield return At(Edition.Tasks?"Data/NavigationTray.txt":"Data/AchievementsTray.txt");
  }
  yield return At(key+".txt");
 }
 void Preferences(){
  foreach(string key in new[]{"RunAsAdmin","StartInTray","AllowOverlayCapture","Selected"}){
   foreach(string path in Paths(key).Where(File.Exists)){
    string text=File.ReadAllText(path).Trim();
    if(key=="Selected"){
     string value=Storage.Folder(Storage.Display(text));
     string file;
     try{file=Guide.SeasonDir(Storage.Display(value));}catch(InvalidDataException){Keep(path);continue;}
     if(!File.Exists(file)){Keep(path);continue;}
     if(!AppSettings.Has(key))AppSettings.Set(key,value);
     if(AppSettings.Get(key)!=value){Keep(path);continue;}
    }else{
     if(text!="1"&&text!="0"){Keep(path);continue;}
     if(!AppSettings.Has(key))AppSettings.Set(key,text=="1");
     if(AppSettings.Flag(key)!=(text=="1")){Keep(path);continue;}
    }
    Retire(path);
   }
  }
 }
 static bool Plain(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;}
 static readonly string[] Known={"Catalog.xml","Choices.xml","Options.txt","Tiles.txt","Chaos.txt","ExcelSync.xml","Achievements.xlsx"};
 readonly HashSet<string> imported=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 void Season(string folder,bool direct){
  if(!Plain(folder)){Keep(folder);return;}
  string name=Path.GetFileName(folder);
  if(name.StartsWith("."))return;
  if(!File.Exists(Path.Combine(folder,"Catalog.xml"))){
   if(File.Exists(Path.Combine(folder,"Rules.tsv"))||File.Exists(Path.Combine(folder,"Achievements.xlsx")))Keep(folder);
   return;
  }
  if(direct){
   string cat=Path.Combine(folder,"Catalog.xml");
   if(!Plain(cat)){Keep(folder);return;}
   string code=new SeasonBook(folder).Code;
   int id;
   if(!Regex.IsMatch(code,@"^S[0-9]+$")||!Int32.TryParse(code.Substring(1),out id)){Keep(folder);return;}
   name="Season"+id;
  }
  string target=Guide.SeasonDir(Storage.Display(name));
  if(!SeasonArchive.ImportFolder(folder,target)){Keep(folder);return;}
  imported.Add(target);
  string[] entries=Directory.GetFileSystemEntries(folder);
  if(!direct&&entries.All(p=>File.Exists(p)&&Plain(p)&&Known.Contains(Path.GetFileName(p))))Retire(folder);
  else foreach(string p in entries.Where(p=>File.Exists(p)&&Plain(p)&&Known.Contains(Path.GetFileName(p))))Retire(p);
 }
 void Navigation(){
  string v1=At("Data/Options.txt"),v2=At("Data/Navigation.txt"),anchors=At("Data/Navigation Anchors.txt");
  var sources=new List<string>();
  string file=Guide.SeasonDir(Storage.Display(AppSettings.Get("Selected")??"Season6"));
  string prefs=Path.Combine(file,"Options.txt");
  string old=File.Exists(file)?SeasonArchive.Read(prefs):AppSettings.Get("Navigation");
  string[] lines=String.IsNullOrEmpty(old)?new string[0]:old.Replace("\r","").Split('\n');
  bool existing=lines.Length>0&&!imported.Contains(file);
  var output=lines.ToList();
  while(output.Count<12)output.Add("");
  if(output[8]=="")output[8]="1,1";
  if(File.Exists(v1)){
   string[] a=File.ReadAllLines(v1);
   if(a.Length==6&&Regex.IsMatch(a[1],@"^\d+(,\d+){2,4}$")&&Regex.IsMatch(a[4]+a[5],"^[01]{2}$")){
    output[0]=a[0];output[6]=a[1];output[2]=a[2];output[3]=a[3];output[8]=a[4]+(output[8].EndsWith(",0")?",0":",1");output[9]=a[5];sources.Add(v1);
   }else Keep(v1);
  }
  if(File.Exists(v2)){
   var a=File.ReadAllLines(v2);
   if(a.Length==2&&Regex.IsMatch(a[0],@"^\d+(,\d+){2,4}$")&&Regex.IsMatch(a[1],"^[01]$")){
    output[6]=a[0];output[8]=a[1]+(output[8].EndsWith(",0")?",0":",1");sources.Add(v2);
   }else Keep(v2);
  }
  if(File.Exists(anchors)){
   string x=File.ReadAllText(anchors).Trim();
   if(Regex.IsMatch(x,@"^\d+,\d+(,chaos)?$")){
    output[10]=x.Replace(",chaos","");output[11]=x.EndsWith(",chaos")?"chaos":"";sources.Add(anchors);
   }else Keep(anchors);
  }
  if(sources.Count==0)return;
  string text=String.Join("\r\n",output);
  if(existing&&old.Replace("\r","")!=text.Replace("\r","")){skipped.AddRange(sources);return;}
  if(File.Exists(file)){
   SeasonArchive.Write(prefs,text);
   if(SeasonArchive.Read(prefs)!=text)throw new IOException("경로 설정 확인 실패");
  }else{
   AppSettings.Set("Navigation",text);
   if(AppSettings.Get("Navigation")!=text)throw new IOException("경로 설정 확인 실패");
  }
  foreach(string path in sources)Retire(path);
 }
 void Obsolete(string name,params string[] hashes){
  string file=At(name);
  if(File.Exists(file)&&hashes.Contains(Updater.Digest(file)))Retire(file);
 }
 static bool NavBackup(string dir,int level){
  if(level>2)return false;
  var entries=Directory.GetFileSystemEntries(dir);
  return entries.Length>0&&entries.All(p=>Plain(p)&&(Directory.Exists(p)?
   (level>0||Path.GetFileName(p)=="HUD"||Path.GetFileName(p)=="Navi")&&NavBackup(p,level+1):
   level>0&&Path.GetFileName(p)=="Options.txt"));
 }
 void Import(){
  string data=At("Data");
  Storage.Upgrade(data);
  foreach(string name in new[]{"통합판 데이터","전용판 데이터"})if(Directory.Exists(At(name)))Keep(At(name));
  Directory.CreateDirectory(data);
  foreach(string key in Libraries){
   string path=At(key);
   if(!Directory.Exists(path))continue;
   if(File.Exists(Path.Combine(path,"Catalog.xml")))Season(path,true);
   foreach(string season in Directory.GetDirectories(path))Season(season,false);
  }
  foreach(var dir in Directory.GetDirectories(data,"Season*"))
   if(Regex.IsMatch(Path.GetFileName(dir),@"^Season\d+$",RegexOptions.IgnoreCase))Season(dir,false);
  Preferences();
  Navigation();
  string history=At("Data/Navigation Backups");
  if(Directory.Exists(history)){
   foreach(string backupDir in Directory.GetDirectories(history)){
    if(!Plain(backupDir)||!Regex.IsMatch(Path.GetFileName(backupDir),@"^\d{8}-\d{6}-\d{7}$"))continue;
    if(NavBackup(backupDir,0))Retire(backupDir);
   }
   if(!Directory.EnumerateFileSystemEntries(history).Any()&&saved.Any(x=>x.StartsWith(@"Data\Navigation Backups\")))Directory.Delete(history,false);
  }
  foreach(string key in Libraries){
   string path=At(key);
   if(Directory.Exists(path)&&saved.Any(x=>x.StartsWith(key.Replace('/','\\')+"\\",StringComparison.OrdinalIgnoreCase))&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path,false);
  }
  string ocr=At("Data/KoreanOCR.txt");
  if(File.Exists(ocr)&&File.ReadAllText(ocr).Trim()=="ko-ok")Retire(ocr);
  string archive=At("Data/Catalog Backups");
  if(Directory.Exists(archive)&&Directory.EnumerateFileSystemEntries(archive).Any()&&Directory.GetFileSystemEntries(archive).All(x=>Plain(x)&&File.Exists(x)&&Regex.IsMatch(Path.GetFileName(x),@"^.+_\d{8}_\d{6}_\d{3,7}\.xml$")))Retire(archive);
  // Retire only unchanged legacy assets on the migration pass.
  foreach(var file in Directory.GetFiles(Updater.Root,"CZN *.html").Where(Plain))
   Obsolete(Path.GetFileName(file),"bfd2d2b38c9fb53c7869f6d2db262c86cb5b58b56db533699d4c4d3fc070c9d1","9b03ce43b5e01499443b09989a82e53926446d76102e8149c6d988c0dffb4146","ba4052b13e5a617e59cb66e481ec939e44fe3d657f16ad5c7cff813f37fe32c4","89dff32f5336f4f138648c4d29fde13c2ceece7f89142303f4467d627df1c270","1d814a5d479f1f3dc424917ca203cc87d41cd9a191f3a79b8f6c7750fc2b1a42","1f2aad6fc185ecc20351cda5c424ed6a0ba63783218194d9f9628f4a9b95170d");
  Obsolete("Achievements Update.exe","7844e40ba1aa4a04d967d510f74e9267534d933c4430b5b989f0e5baa98fa1b2","0d772b014da2585da5a33360fcaa48ea6516cce0f4ceb5a49b38fdb9baa1d02e");
 }
}

