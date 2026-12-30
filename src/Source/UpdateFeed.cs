using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static partial class Updater {
 internal const string Repo="KkooYeYeh/CZN-HUD";
 internal sealed class Item{
  public string stamp{get;set;}
  public string path{get;set;} public string installPath{get;set;} public string sha256{get;set;}
  public string season{get;set;} public string version{get;set;}
 }
 internal sealed class Past {
  public string version{get;set;} public string sha256{get;set;}
  public string navi{get;set;} public string achv{get;set;}
 }
 internal sealed class App {
  public string build{get;set;}
  public Past[] history{get;set;}
  public string layoutSha256{get;set;}
  public string version{get;set;} public string navi{get;set;} public string achv{get;set;}
  public Item[] files{get;set;}
 }
 internal sealed class Feed {
  internal string Proof;
  public int layoutVersion{get;set;}
  public Dictionary<string,App> apps{get;set;} public Item[] seasons{get;set;}
 }
 static Item Executable(Feed f,string key){return f.apps[key].files.Single(i=>i.installPath==NameOf(key));}
 internal static readonly string ExeName=Edition.Name+".exe";
 internal static readonly string Root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
 internal static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
 internal static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 internal static string Hash(Stream stream){
  using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
 }
 internal static string Digest(string path){using(var stream=File.OpenRead(path))return Hash(stream);}
 static bool ValidCommit(string s){return Regex.IsMatch(s??"",@"\A[a-f0-9]{40}\z");}
 static Version Parse(string s,bool hud){
  Require(Regex.IsMatch(s??"",hud?@"\A[0-9]+\.[0-9]{2}\.[0-9]{2}\.[0-9]+\z":@"\A[0-9]+\.[0-9]\.[0-9]\z"),"앱 버전 형식 오류");
  return new Version(s);
 }
 static void Relative(string path){
  Require(!String.IsNullOrEmpty(path)&&path.Length<222,"파일 경로 오류");
  foreach(string part in path.Split('/')){
   Require(Regex.IsMatch(part,@"\A[A-Za-z가-힣0-9_-][A-Za-z가-힣0-9._ -]*\z")&&part==part.TrimEnd(' ','.')&&
    !Regex.IsMatch(part,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9]) *(\.|$)",RegexOptions.IgnoreCase),"사용할 수 없는 경로 · "+path);
  }
 }
 internal static string Local(string root,string path){
  Relative(path);
  string p=root;
  if(Directory.Exists(root))Require((File.GetAttributes(root)&FileAttributes.ReparsePoint)==0,"연결된 루트 경로");
  foreach(string s in path.Split('/')){
   p=Path.Combine(p,s);
   if(File.Exists(p)||Directory.Exists(p))Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"연결된 경로 · "+p);
  }
  return p;
 }
 static bool AllowedTarget(string target,string exe){
  try{Relative(target);}catch(InvalidDataException){return false;}
  return !target.Split('/').Any(t=>new[]{"data","source","releases","backup","settings.json","update.json","hashes.json","version.txt","_dev","season","seasons","achievements"}.Contains(t.ToLowerInvariant())||
    (!target.Contains("/")&&t.EndsWith(".json",StringComparison.OrdinalIgnoreCase))||t.EndsWith(".czn",StringComparison.OrdinalIgnoreCase)||
    (Regex.IsMatch(t,@"^CZN (HUD|Achv|Navi)\.exe$",RegexOptions.IgnoreCase)&&target!=exe));
 }
 static void CheckItem(Item item){
  Relative(item.path);
  Require(Regex.IsMatch(item.sha256??"",@"\A[0-9a-fA-F]{64}\z"),"해시 형식 오류");
  item.sha256=item.sha256.ToLowerInvariant();
 }
 static void Validate(Feed f){
  Require(f!=null&&f.apps!=null&&f.apps.Count>0&&f.layoutVersion==LayoutVersion&&f.seasons!=null,"업데이트 목록 구성 오류");
  var targets=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  var remote=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in f.apps){
   string key=entry.Key;var app=entry.Value;
   Require(new[]{"HUD","Navi","Achv"}.Contains(key),"지원하지 않는 앱");
   var v=Parse(app.version,key=="HUD");
   if(key=="HUD"){
    var n=Parse(app.navi,false);var a=Parse(app.achv,false);
    Require(v.Major==n.Major&&v.Major==a.Major&&v.Minor==n.Minor*10+n.Build&&v.Build==a.Minor*10+a.Build,"HUD 구성 버전 불일치");
   }
   string exe="CZN "+key+".exe";
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in app.files){
    CheckItem(file);Relative(file.installPath);
    string target=file.installPath;
    Require(names.Add(target)&&AllowedTarget(target,exe),"설치 경로 충돌 · "+target);
    Require(file.path.StartsWith(key+"/",StringComparison.Ordinal)||target!=exe&&file.path.StartsWith("Common/",StringComparison.Ordinal),"다른 앱 파일 경로");
    Item other;
    if(targets.TryGetValue(target,out other))Require(target==other.installPath&&file.path==other.path&&file.sha256==other.sha256,"앱 간 설치 경로 충돌");
    targets[target]=file;
    if(remote.TryGetValue(file.path,out other))Require(file.path==other.path&&file.sha256==other.sha256,"공용 파일 충돌");
    remote[file.path]=file;
   }
   Require(app.files.Count(i=>i.installPath==exe)==1,"실행 파일 누락");
   Version dev;
   Require(Version.TryParse(app.build,out dev)&&dev.Revision>=0,"개발 빌드 식별 정보 오류");
   var known=new HashSet<string>{Executable(f,key).sha256};
   foreach(var past in app.history??new Past[0]){
    Version prior;
    Require(past!=null&&Version.TryParse(past.version,out prior)&&prior<v&&
     Regex.IsMatch(past.sha256??"",@"\A[a-f0-9]{64}\z")&&known.Add(past.sha256),"이전 공개 버전 정보 오류");
   }
   Require(app.layoutSha256==Fingerprint(app.files),"앱 구조 해시 불일치 · "+key);
  }
  foreach(string name in targets.Keys)
   for(int pos=name.IndexOf('/');pos>=0;pos=name.IndexOf('/',pos+1))Require(!targets.ContainsKey(name.Substring(0,pos)),"파일과 폴더 이름 충돌");
  var ids=new HashSet<string>();
  foreach(var item in f.seasons){
   CheckItem(item);Version v;
   Require(Regex.IsMatch(item.season??"",@"\AS[0-9]{2,}\z")&&ids.Add(item.season)&&Version.TryParse(item.version,out v)
    &&Regex.IsMatch(item.path,@"\ASeasons/Season[0-9]+\.cnlist\z")&&!remote.ContainsKey(item.path),"시즌 목록 오류");
   remote.Add(item.path,item);
  }
 }
 // The signature is the last field. Verify the exact UTF-8 body before deserializing it.
 internal static Feed Verify(byte[] bytes){
  Require(bytes.Length<=2097152,"업데이트 목록 크기 초과");
  string json=Utf.GetString(bytes);
  var m=Regex.Match(json,@",""signature"":""([A-Za-z0-9+/=]+)""}\z");
  Require(m.Success,"업데이트 서명이 없습니다.");
  string body=json.Substring(0,m.Index)+"}";
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
   using(var sr=new StreamReader(typeof(Updater).Assembly.GetManifestResourceStream("UpdateKey.xml")))rsa.FromXmlString(sr.ReadToEnd());
   Require(rsa.VerifyData(Utf.GetBytes(body),"SHA256",Convert.FromBase64String(m.Groups[1].Value)),"업데이트 서명 확인 실패");
  }
  var feed=new JavaScriptSerializer().Deserialize<Feed>(body);Validate(feed);feed.Proof=json;return feed;
 }
 static byte[] Get(string url,int limit){
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  var req=(HttpWebRequest)WebRequest.Create(url);
  req.UserAgent="CZN-"+Edition.Key+"/"+Edition.Build;req.Timeout=req.ReadWriteTimeout=12000;
  req.AllowAutoRedirect=false;
  using(var response=(HttpWebResponse)req.GetResponse())
  using(var stream=response.GetResponseStream())
  using(var data=new MemoryStream()){
   Require(response.StatusCode==HttpStatusCode.OK&&response.ContentLength<=limit,"다운로드 응답 오류");
   byte[] tmp=new byte[65536];int n;
   while((n=stream.Read(tmp,0,tmp.Length))>0){
    Require(data.Length+n<=limit,"다운로드 용량 초과");data.Write(tmp,0,n);
   }
   return data.ToArray();
  }
 }
 internal static byte[] Download(string commit,string path,int limit){
  Require(ValidCommit(commit),"저장소 버전 오류");Relative(path);
  return Get("https://raw.githubusercontent.com/"+Repo+"/"+commit+"/"+String.Join("/",path.Split('/').Select(Uri.EscapeDataString)),limit);
 }
 internal sealed class Change {
  internal string Key,From,To;
  internal bool Repair{get{return From==To;}}
 }
 internal sealed class Offer{
  internal string Commit;internal byte[] Bytes;internal Feed Data;
  internal Dictionary<string,byte[]> Previous=new Dictionary<string,byte[]>();
  internal List<Change> Changes=new List<Change>();
  internal List<string> Warnings=new List<string>();
  internal bool Upgrade{get{return Changes.Any(c=>!c.Repair);}}
  internal bool Repair{get{return Changes.Any(c=>c.Repair);}}
  internal List<Item> Lists=new List<Item>();
  internal bool AppChange{get{return Changes.Count>0;}}
 }
 internal static Offer Compare(Feed feed,string root,bool quick=false){
  var offer=new Offer{Data=feed};
  var saved=ReadIndex(root);
  bool tasks=false;
  foreach(string key in Keys){
   var local=Resolve(root,key,saved,feed,quick);
   if(local==null){if(File.Exists(Local(root,NameOf(key))))offer.Warnings.Add(key+" 설치 정보 확인 실패");continue;}
   tasks|=key!="Navi";
   App app;
   if(!feed.apps.TryGetValue(key,out app)){offer.Warnings.Add(key+" 공개 정보 없음");continue;}
   if(local.version==null){offer.Warnings.Add(key+" 개발 빌드 또는 미확인 파일 · 교체 제외");continue;}
   int diff=new Version(app.version).CompareTo(new Version(local.version));
   if(diff<0)continue;
   if(diff==0){
    LocalApp cached;
    if(quick&&saved!=null&&saved.format==LocalFormat&&saved.layoutVersion==LayoutVersion&&saved.apps.TryGetValue(key,out cached)&&cached!=null&&cached.layoutSha256==app.layoutSha256&&QuickMatch(root,key,cached))continue;
    if(!Matches(root,Executable(feed,key))){offer.Warnings.Add(key+" 동일 버전 실행 파일 불일치");continue;}
    if(app.files.All(x=>Matches(root,x)))continue;
   }
   offer.Changes.Add(new Change{Key=key,From=local.version,To=app.version});
  }
  if(tasks){
   ILookup<string,SeasonStamp> local;
   try{local=SeasonsAt(root,quick?saved:null).ToLookup(x=>x.season);}catch(Exception ex){offer.Warnings.Add("시즌 확인 실패 · "+ex.Message);return offer;}
   foreach(var item in feed.seasons){
    var existing=local[item.season].ToList();
    if(existing.Count==0||existing.Count==1&&new Version(existing[0].version)<new Version(item.version))offer.Lists.Add(item);
   }
  }
  return offer;
 }
 internal static bool Matches(string root,Item file){
  string path=Local(root,file.installPath);
  return File.Exists(path)&&Digest(path)==file.sha256;
 }
 internal static Offer Find(bool manual){
  var meta=Get("https://api.github.com/repos/"+Repo+"/git/ref/heads/main",4194304);
  var head=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Dictionary<string,object>>(Utf.GetString(meta))["object"] as Dictionary<string,object>;
  string commit=head["sha"] as string;
  byte[] raw=Download(commit,"update.json",2097152);
  var feed=Verify(raw);
  var saved=ReadIndex(Root);
  bool fast=!manual&&saved!=null&&saved.apps.Values.All(x=>x!=null&&x.commit==commit);
  var offer=Compare(feed,Root,fast);
  offer.Bytes=raw;offer.Commit=commit;
  var history=new Dictionary<string,byte[]>();
  foreach(string key in Keys){
   var local=Resolve(Root,key,saved,feed,fast);App app;
   if(local==null||local.version==null||!feed.apps.TryGetValue(key,out app)||new Version(app.version)<new Version(local.version))continue;
   LocalApp cache=null;
   if(saved!=null)saved.apps.TryGetValue(key,out cache);
   if(local.Source!=null&&local.Source!=feed&&local.Source.apps[key].layoutSha256!=app.layoutSha256&&Owns(local.Source,Root,key)){
    offer.Previous[key]=Utf.GetBytes(local.Source.Proof);
    if(!offer.Changes.Any(c=>c.Key==key)&&Owns(feed,Root,key)&&Retired(Root,feed,local.Source,key,new[]{key}).Any())
     offer.Changes.Add(new Change{Key=key,From=local.version,To=app.version});
    continue;
   }
   string prior=cache==null?AppSettings.Get("InstalledCommit"+key):cache.commit;
   if(!ValidCommit(prior)||prior==commit)continue;
   try{
    byte[] previous;
    if(!history.TryGetValue(prior,out previous))history[prior]=previous=Download(prior,"update.json",2097152);
    var old=Verify(previous);
    if(Owns(old,Root,key)){
     offer.Previous[key]=previous;
     if(!offer.Changes.Any(c=>c.Key==key)&&Owns(feed,Root,key)&&Retired(Root,feed,old,key,new[]{key}).Any())
      offer.Changes.Add(new Change{Key=key,From=local.version,To=app.version});
    }
   }catch(Exception){
    if(cache!=null&&cache.files!=null&&cache.files.Any(x=>x!=null&&x.installPath!=NameOf(key))){
     offer.Changes.RemoveAll(c=>c.Key==key);offer.Warnings.Add(key+" 이전 파일 목록 확인 실패");
    }
   }
  }
  if(!fast&&!offer.AppChange)RefreshLocal(feed,commit);
  else if(!fast)UpdateIndex(feed,null,false);
  return offer;
 }
 internal static bool Owns(Feed old,string root,string key){
  return old.apps.ContainsKey(key)&&Matches(root,Executable(old,key));
 }
}
