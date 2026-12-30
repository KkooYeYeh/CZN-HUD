using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Diagnostics;

static partial class Updater {
 // Local inventory is derived from installed files, never trusted as a signed download plan.
 internal sealed class LocalApp {
  internal Feed Source;
  public string build{get;set;}
  public string version{get;set;}
  public string navi{get;set;}
  public string achv{get;set;}
  public string commit{get;set;}
  public string stamp{get;set;}
  public string layoutSha256{get;set;}
  public Item[] files{get;set;}
 }
 sealed class Inventory {
  internal List<Feed> Sources=new List<Feed>();
  public string[] proofs{get;set;}
  public int layoutVersion{get;set;}
  public string format{get;set;}
  public Dictionary<string,LocalApp> apps{get;set;}
  public SeasonStamp[] seasons{get;set;}
 }
 sealed class SeasonStamp {
  public string season{get;set;}
  public string version{get;set;}
  public string file{get;set;}
  public string stamp{get;set;}
 }
 const string LocalFormat="CZN.Install/3";
 static readonly object IndexGate=new object();
 static readonly string[] Keys={"HUD","Navi","Achv"};
 static string NameOf(string key){return "CZN "+key+".exe";}
 static string Stamp(string path){
  var f=new FileInfo(path);
  return f.Length+"-"+f.LastWriteTimeUtc.Ticks;
 }
 const int MaxIndex=16777216;
 static JavaScriptSerializer IndexJson(){return new JavaScriptSerializer{MaxJsonLength=MaxIndex};}
 static Inventory ReadIndex(string root){
  try{
   string file=Local(root,"update.json");
   if(!File.Exists(file)||new FileInfo(file).Length>MaxIndex)return null;
   string text=File.ReadAllText(file,Utf);
   var saved=IndexJson().Deserialize<Inventory>(text);
   if(saved==null||saved.apps==null)return null;
   if(saved.format==null){
    var seed=Verify(Utf.GetBytes(text));
    saved=new Inventory{apps=new Dictionary<string,LocalApp>()};
    saved.Sources.Add(seed);
   }else if(saved.format==LocalFormat){
    foreach(var proof in (saved.proofs??new string[0]).Take(Keys.Length)){
     try{saved.Sources.Add(Verify(Utf.GetBytes(proof)));}catch(Exception e){Trace.WriteLine(e.Message);}
    }
   }else if(saved.format!="CZN.Install/1"&&saved.format!="CZN.Install/2")return null;
   return saved;
  }catch(Exception ex){Trace.WriteLine(ex.Message);}
  return null;
 }
 // Only a signed entry bound to the actual executable can supply a public version.
 static LocalApp Resolve(string root,string key,Inventory index,Feed candidate,bool quick){
  string name=NameOf(key),path=Local(root,name);
  if(!File.Exists(path))return null;
  var v=FileVersionInfo.GetVersionInfo(path);
  if(v.ProductName!="CZN "+key)return null;
  string prefix=v.ProductName+" Dev ";
  string build=(v.ProductVersion??"").StartsWith(prefix,StringComparison.Ordinal)?v.ProductVersion.Substring(prefix.Length):null;
  var local=new LocalApp{build=build,stamp=Stamp(path)};
  LocalApp cache=null;
  if(index!=null)index.apps.TryGetValue(key,out cache);
  bool reuse=quick&&cache!=null&&cache.stamp==local.stamp&&QuickMatch(root,key,cache);
  string digest=reuse?cache.files.Single(f=>f.installPath==name).sha256:Digest(path);
  local.files=new[]{new Item{path=key+"/"+name,installPath=name,sha256=digest,stamp=local.stamp}};
  var sources=index==null?new List<Feed>():new List<Feed>(index.Sources);
  if(candidate!=null)sources.Add(candidate);
  foreach(var src in sources){
   App a;if(!src.apps.TryGetValue(key,out a))continue;
   if(Executable(src,key).sha256==digest){
    if(a.build!=local.build)continue;
    local.version=a.version;local.navi=a.navi;local.achv=a.achv;local.Source=src;
    break;
   }
   var prior=(a.history??new Past[0]).FirstOrDefault(x=>x.sha256==digest);
   if(prior!=null&&local.version==null){
    local.version=prior.version;local.navi=prior.navi;local.achv=prior.achv;local.Source=src;
   }
  }
  if(local.version!=null&&cache!=null&&cache.version==local.version&&ValidCommit(cache.commit)&&cache.files!=null&&
    cache.files.Any(x=>x!=null&&x.installPath==name&&x.sha256==digest))local.commit=cache.commit;
  return local;
 }
 static LocalApp Installed(string root,string key,Feed feed=null){
  return Resolve(root,key,ReadIndex(root),feed,false);
 }
 static string DescribeApp(string key,LocalApp app){
  string text="CZN "+key+"  "+(app.version==null?"정식 버전 미확인":app.version=="0.0.0.0"?"구버전 (버전 미기재)":"V"+app.version);
  if(key=="HUD"&&!String.IsNullOrEmpty(app.navi)&&!String.IsNullOrEmpty(app.achv))text+="  ·  NAVI V"+app.navi+"  ·  ACHV V"+app.achv;
  if(app.build!=null)text+="  ·  개발 "+app.build;
  return text;
 }
 internal static string PublicLabel(){
  try{
   var app=Resolve(Root,Edition.Key,ReadIndex(Root),null,true);
   if(app!=null&&app.build==Edition.Build&&!String.IsNullOrEmpty(app.version)&&app.version!="0.0.0.0")return "v"+app.version;
  }catch(Exception e){Trace.WriteLine(e.Message);}
  return "";
 }
 internal static string ProgramInfo(){
  try{
   var app=Resolve(Root,Edition.Key,ReadIndex(Root),null,true);
   if(app!=null&&app.build==Edition.Build)return DescribeApp(Edition.Key,app);
  }catch(Exception e){Trace.WriteLine(e.Message);}
  return Edition.Name+"  ·  개발 "+Edition.Build;
 }
 static IEnumerable<SeasonStamp> SeasonsAt(string root,Inventory saved){
  string data=Local(root,"Data");
  if(!Directory.Exists(data))yield break;
  foreach(string f in Directory.GetFiles(data,"*.czn").OrderBy(x=>x,StringComparer.Ordinal)){
   string name=Path.GetFileName(f);
   if(name.StartsWith("."))continue;
   var old=saved==null||saved.seasons==null?null:saved.seasons.FirstOrDefault(x=>x!=null&&x.file==name);
   Version version;
   if(old!=null&&old.stamp==Stamp(f)&&old.season!=null&&Version.TryParse(old.version,out version))yield return old;
   else{
    var meta=SeasonArchive.Inspect(f);
    yield return new SeasonStamp{season=meta.season,version=meta.version,file=name,stamp=Stamp(f)};
   }
  }
 }
 static void WriteVersions(Inventory index){
  var lines=new List<string>();
  foreach(string key in Keys.Where(index.apps.ContainsKey)){
   var app=index.apps[key];
   lines.Add(DescribeApp(key,app));
  }
  foreach(var s in index.seasons)lines.Add(Storage.Display(Path.GetFileNameWithoutExtension(s.file))+"  V"+s.version);
  string path=Local(Root,"Version.txt"),text=String.Join("\r\n",lines)+"\r\n";
  if(File.Exists(path)){
   try{if(new FileInfo(path).Length<=2097152&&File.ReadAllText(path,Utf)==text)return;}
   catch(System.Text.DecoderFallbackException){}
  }
  Guide.Write(path,text);
 }
 internal static void NoteInstall(bool force=true){
  try{UpdateIndex(null,null,!force);}catch(Exception ex){Trace.WriteLine(ex.Message);}
 }
 internal static LocalApp RefreshLocal(Feed verified=null,string commit=null){
  return UpdateIndex(verified,commit,false);
 }
 static LocalApp UpdateIndex(Feed verified,string commit,bool quick){
  lock(IndexGate){
   string file=Local(Root,"update.json");
   var previous=ReadIndex(Root);
   quick=quick&&previous!=null&&previous.format==LocalFormat&&previous.layoutVersion==LayoutVersion;
   var next=new Inventory{format=LocalFormat,layoutVersion=LayoutVersion,apps=new Dictionary<string,LocalApp>()};
   foreach(string key in Keys){
    string name=NameOf(key),path=Local(Root,name);
    var entry=Resolve(Root,key,previous,verified,quick);
    if(entry==null)continue;
    string digest=entry.files[0].sha256;
    Item[] files=entry.files;
    if(entry.Source!=null&&Executable(entry.Source,key).sha256==digest)files=entry.Source.apps[key].files;
    App target;
    if(verified!=null&&ValidCommit(commit)&&verified.apps.TryGetValue(key,out target)&&target.version==entry.version&&
       target.files.All(i=>Matches(Root,i))){
     entry.Source=verified;entry.commit=commit;files=target.files;
    }
    LocalApp old;
    if(quick&&previous.apps.TryGetValue(key,out old)&&old!=null&&QuickMatch(Root,key,old)&&old.layoutSha256==Fingerprint(files)){
     entry.files=old.files;entry.layoutSha256=old.layoutSha256;
     next.apps.Add(key,entry);continue;
    }
    var rows=new List<Item>();
    foreach(var i in files.Where(i=>i!=null&&AllowedTarget(i.installPath,name))){
     string local=Local(Root,i.installPath);
     if(File.Exists(local))rows.Add(new Item{path=i.path,installPath=i.installPath,stamp=Stamp(local),
      sha256=i.installPath==name?digest:Digest(local)});
    }
    entry.files=rows.ToArray();entry.layoutSha256=Fingerprint(rows);
    next.apps.Add(key,entry);
   }
   Require(next.apps.ContainsKey(Edition.Key),"설치 폴더에서 "+ExeName+"을 확인하세요.");
   try{next.seasons=SeasonsAt(Root,quick?previous:null).ToArray();}
   catch(Exception e){Trace.WriteLine(e.Message);next.seasons=new SeasonStamp[0];}
   next.proofs=next.apps.Values.Where(x=>x.Source!=null).Select(x=>x.Source.Proof).Distinct().ToArray();
   string text=IndexJson().Serialize(next);
   if(previous==null&&File.Exists(file)){
    string backup=Local(Root,"Data/Backup/Index-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(backup);File.Copy(file,Path.Combine(backup,"update.json"));
   }
   if(previous==null||File.ReadAllText(file,Utf)!=text)Guide.Write(file,text);
   WriteVersions(next);RetireCache();
   return next.apps[Edition.Key];
  }
 }
}
