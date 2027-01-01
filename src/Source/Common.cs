using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// This archive is independent of the selected achievement catalog.
static partial class SeasonArchive {
 internal const string CommonPath="DB/common.czn";
 const string TileKey="Tiles.txt",Navigation="Route.json",Guidance="Guidance.json";
 internal const int CommonLimit=2097152;
 static string CommonFile{get{return Updater.Local(Updater.Root,CommonPath);}}
 static Dictionary<string,string> common;
 static string commonDigest;
 internal static string CommonTiles{get{return common[TileKey];}}
 internal sealed class RouteData {
  public string Map="";
  public int First=1,Second=0,Third=0;
  public bool ShowSecond=true,EliteGoal=false,UnknownGoal=false,SortieEnabled=false;
  public int SortieMode=0,Remaining=0;
  internal void SetRanks(string text){
   var a=text.Split(',').Select(Int32.Parse).ToArray();
   if(a.Length!=5||a[4]<0||a[4]>127)throw new InvalidDataException(CommonPath);
   First=a[0];Second=a[1];Third=a[2];ShowSecond=a[3]!=0;
   EliteGoal=(a[4]&1)!=0;UnknownGoal=(a[4]&2)!=0;SortieEnabled=Sortie.On(a[4]);
   SortieMode=Sortie.Mode(a[4]);Remaining=Sortie.Target(a[4]);
  }
  internal string Ranks(){
   int flags=(EliteGoal?1:0)|(UnknownGoal?2:0)|(SortieEnabled?Route.SortieGoal:0);
   return First+","+Second+","+Third+","+(ShowSecond?"1":"0")+","+Sortie.Pack(flags,SortieMode,Remaining);
  }
  public int FloorAnchors=0,TotalAnchors=0,ManualPreset=1;
 }
 internal sealed class GuidanceData {
  public bool ShowText=true,ConfirmDone=true,ShowDone=true,Counts=true,Hold=true,AutoCheck=true,
   AllTasks=true,WarnDone=true,Rewards=true,Related=true,CollectChoices=true;
  public int CompletedSeconds=0;
  internal bool[] Flags(){return new[]{ShowText,ConfirmDone,ShowDone,Counts,Hold,AutoCheck,AllTasks,WarnDone,Rewards,Related,CollectChoices};}
  internal void Set(bool[] a){
   ShowText=a[0];ConfirmDone=a[1];ShowDone=a[2];Counts=a[3];Hold=a[4];AutoCheck=a[5];
   AllTasks=a[6];WarnDone=a[7];Rewards=a[8];Related=a[9];CollectChoices=a[10];
  }
 }
 static JavaScriptSerializer Json(){return new JavaScriptSerializer();}
 internal static RouteData SavedRoute(){return Json().Deserialize<RouteData>(common[Navigation]);}
 internal static GuidanceData SavedGuidance(){return Json().Deserialize<GuidanceData>(common[Guidance]);}
 static Dictionary<string,string> Entries(string tiles,RouteData route,GuidanceData guidance){
  return new Dictionary<string,string>{{TileKey,tiles},{Navigation,Json().Serialize(route)},{Guidance,Json().Serialize(guidance)}};
 }
 internal static Dictionary<string,string> CheckCommon(byte[] bytes){
  var parts=Unzip(bytes,new[]{TileKey,Navigation,Guidance},CommonLimit);
  var t=parts[TileKey].Trim().Split(',').Select(Int32.Parse).ToArray();
  if(t.Length!=3||!t.All(TileProfile.Kinds.Contains))throw new InvalidDataException(CommonPath);
  var r=Json().Deserialize<RouteData>(parts[Navigation]);
  var g=Json().Deserialize<GuidanceData>(parts[Guidance]);
  if(r==null||g==null||r.Map==null||r.ManualPreset<0||r.ManualPreset>3||r.FloorAnchors<0||
     r.TotalAnchors<r.FloorAnchors||g.CompletedSeconds<0||g.CompletedSeconds>86400)throw new InvalidDataException(CommonPath);
  if(r.First<1||new[]{r.First,r.Second,r.Third}.Any(n=>n<0||n>=Guide.kinds.Length)||
     r.Remaining<0||r.Remaining>3||r.SortieMode<0||r.SortieMode>Sortie.Manual)throw new InvalidDataException(CommonPath);
  new Route().Read(r.Map);
  return parts;
 }
 static byte[] ReadCommon(string path){
  Plain(path);
  if(new FileInfo(path).Length>CommonLimit)throw new InvalidDataException(CommonPath);
  return File.ReadAllBytes(path);
 }
 static void CommitCommon(Dictionary<string,string> parts){
  if(common!=null&&parts.All(p=>common[p.Key]==p.Value))return;
  string file=CommonFile,tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   WriteZip(tmp,parts);
   var bytes=ReadCommon(tmp);var check=CheckCommon(bytes);
   if(parts.Any(p=>check[p.Key]!=p.Value))throw new InvalidDataException(CommonPath);
   if(commonDigest==null)File.Move(tmp,file);
   else{
    var backup=Updater.Local(Updater.Root,"DB/Backup/Common/common.czn");
    Directory.CreateDirectory(Path.GetDirectoryName(backup));
    if(Digest(ReadCommon(file))!=commonDigest)throw new IOException(Assets.T("CommonConflict"));
    File.Replace(tmp,file,backup);
   }
   common=check;commonDigest=Digest(bytes);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static void SaveCommon(RouteData route,GuidanceData guidance){
  CommitCommon(Entries(CommonTiles,route,guidance));
 }
 internal static void SetTiles(string value){
  var parts=new Dictionary<string,string>(common);parts[TileKey]=value;CommitCommon(parts);
 }
 internal static void OpenCommon(string selected){
  var file=CommonFile;
  if(File.Exists(file)){
   var bytes=ReadCommon(file);
   common=CheckCommon(bytes);commonDigest=Digest(bytes);
  }else{
   if(AppSettings.Flag("CommonSaved"))throw new FileNotFoundException(CommonPath);
   var pack=Package.FromArchive(selected);
   var tiles=String.Join(",",pack==null?Assets.Game.tileDefaults:pack.Tiles);
   common=null;commonDigest=null;
   CommitCommon(Entries(tiles,new RouteData(),new GuidanceData()));
  }
  if(!AppSettings.Flag("CommonSaved"))AppSettings.Set("CommonSaved",true);
 }
}

partial class Guide {
 static bool OptionFlag(Dictionary<string,object> settings,string key,bool fallback=false){
  object value;return settings.TryGetValue(key,out value)?(bool)value:fallback;
 }
 void LoadPrefs(){
  loadingOptions=true;
  try{
   var s=AppSettings.Snapshot();
   navOn.Checked=OptionFlag(s,"TrackRoute",true);tasksOn.Checked=OptionFlag(s,"TrackAchievements",true);
   skipLiveWarning.Checked=OptionFlag(s,"SkipLiveWarning");
   resumeLive=skipLiveWarning.Checked&&OptionFlag(s,"LiveEnabled");
   delay.Value=s.ContainsKey("AutoSaveSeconds")?(int)s["AutoSaveSeconds"]:5;
   autoSave.Checked=OptionFlag(s,"AutoSaveResults");
   var g=SeasonArchive.SavedGuidance();var flags=g.Flags();var options=TaskOptions();
   for(int i=0;i<options.Length;i++)options[i].Checked=flags[i];
   doneTime.Value=g.CompletedSeconds;
   var r=SeasonArchive.SavedRoute();
   trip.RestoreAnchors(r.FloorAnchors,r.TotalAnchors);
   manualPreset=r.ManualPreset;
   route.Read(r.Map);LoadRanks(r.Ranks());
  }finally{loadingOptions=false;SyncFeatures();if(live&&!liveButton.Enabled)StopLive();}
 }
 void SaveHeaderOptions(){
  AppSettings.SaveFields(new Dictionary<string,object>{
   {"TrackRoute",navOn.Checked},{"TrackAchievements",tasksOn.Checked},
   {"AutoSaveResults",autoSave.Checked},{"AutoSaveSeconds",(int)delay.Value}});
 }
 void SaveCommon(){
  var g=new SeasonArchive.GuidanceData{CompletedSeconds=DoneSeconds};
  g.Set(TaskOptions().Select(x=>x.Checked).ToArray());
  var r=new SeasonArchive.RouteData{Map=route.Save(),
    FloorAnchors=trip.FloorAnchors,TotalAnchors=trip.TotalAnchors,ManualPreset=manualPreset};
  r.SetRanks(RankPrefs());SeasonArchive.SaveCommon(r,g);
 }
 void SavePrefs(){SaveHeaderOptions();SaveCommon();}
}
