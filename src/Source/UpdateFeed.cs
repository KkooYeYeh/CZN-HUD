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
  public string minVersion{get;set;}
  public string path{get;set;} public string installPath{get;set;} public string sha256{get;set;}
  public string season{get;set;} public string version{get;set;}
 }
 internal sealed class Past {
  public string version{get;set;} public string sha256{get;set;}
 }
 internal sealed class App {
  public string build{get;set;}
  public Past[] history{get;set;}
  public string layoutSha256{get;set;}
  public string version{get;set;}
  public Item[] files{get;set;}
 }
 internal sealed class Feed {
  internal string Proof;
  public string releaseVersion{get;set;}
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
 static Version ReleaseNumber(string value){
  Version v;
  Require(Version.TryParse(value,out v)&&v.Build>=0&&v.Revision<0&&v.ToString()==value,Assets.T("UpdateFeed670"));
  return v;
 }
 static void Relative(string path){
  Require(!String.IsNullOrEmpty(path)&&path.Length<222,Assets.T("UpdateFeed671"));
  foreach(string part in path.Split('/')){
   Require(Regex.IsMatch(part,@"\A[A-Za-z가-힣0-9_-][A-Za-z가-힣0-9._ -]*\z")&&part==part.TrimEnd(' ','.')&&
    !Regex.IsMatch(part,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9]) *(\.|$)",RegexOptions.IgnoreCase),Assets.T("UpdateFeed672")+path);
  }
 }
 internal static string Local(string root,string path){
  Relative(path);
  string p=root;
  if(Directory.Exists(root))Require((File.GetAttributes(root)&FileAttributes.ReparsePoint)==0,Assets.T("UpdateFeed673"));
  foreach(string s in path.Split('/')){
   p=Path.Combine(p,s);
   if(File.Exists(p)||Directory.Exists(p))Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,Assets.T("UpdateFeed674")+p);
  }
  return p;
 }
 static bool AllowedTarget(string target,string exe){
  try{Relative(target);}catch(InvalidDataException){return false;}
  return target==exe||Assets.Paths.Contains(target);
 }
 static void CheckItem(Item item){
  Relative(item.path);
  Require(Regex.IsMatch(item.sha256??"",@"\A[0-9a-fA-F]{64}\z"),Assets.T("UpdateFeed675"));
  item.sha256=item.sha256.ToLowerInvariant();
 }
 static void Validate(Feed f){
  Require(f!=null&&f.apps!=null&&f.apps.ContainsKey(Edition.Key)&&f.layoutVersion==LayoutVersion&&f.seasons!=null,Assets.T("UpdateFeed676"));
  Require(f.apps.Count==1,Assets.T("UpdateFeed677"));
  Version release=ReleaseNumber(f.releaseVersion);
  var targets=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  var remote=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in f.apps){
   string key=entry.Key;var app=entry.Value;
   Require(app!=null&&app.files!=null,Assets.T("UpdateFeed679"));
   var v=ReleaseNumber(app.version);
   Require(v==release,Assets.T("UpdateFeed680")+key);
   string exe="CZN "+key+".exe";
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in app.files){
    CheckItem(file);Relative(file.installPath);
    string target=file.installPath;
    Require(names.Add(target)&&AllowedTarget(target,exe),Assets.T("UpdateFeed681")+target);
    Require(file.path=="dist/"+target,Assets.T("UpdateFeed682")+key);
    Item other;
    if(targets.TryGetValue(target,out other))Require(target==other.installPath&&file.path==other.path&&file.sha256==other.sha256,Assets.T("UpdateFeed683"));
    targets[target]=file;
    if(remote.TryGetValue(file.path,out other))Require(file.path==other.path&&file.sha256==other.sha256,Assets.T("UpdateFeed684"));
    remote[file.path]=file;
   }
   Require(app.files.Count(i=>i.installPath==exe)==1,Assets.T("UpdateFeed685"));
   Version dev;
   Require(Version.TryParse(app.build,out dev)&&dev.Revision>=0,Assets.T("UpdateFeed686"));
   var known=new HashSet<string>{Executable(f,key).sha256};
   foreach(var past in app.history??new Past[0]){
    Version prior;
    Require(past!=null&&Version.TryParse(past.version,out prior)&&prior.Build>=0&&prior.Revision<0&&prior.ToString()==past.version&&prior<v&&
     Regex.IsMatch(past.sha256??"",@"\A[a-f0-9]{64}\z")&&known.Add(past.sha256),Assets.T("UpdateFeed687"));
   }
   Require(Assets.Paths.All(x=>names.Contains(x)),Assets.T("UpdateFeed689"));
  }
  foreach(string name in targets.Keys)
   for(int pos=name.IndexOf('/');pos>=0;pos=name.IndexOf('/',pos+1))Require(!targets.ContainsKey(name.Substring(0,pos)),Assets.T("UpdateFeed690"));
  var ids=new HashSet<string>();
  foreach(var item in f.seasons){
   CheckItem(item);Version v;
   Require(Regex.IsMatch(item.season??"",@"\AS[0-9]{2,}\z")&&ids.Add(item.season)&&Version.TryParse(item.version,out v)
    &&item.path=="dist/DB/Archv/Season"+Int32.Parse(item.season.Substring(1))+".cnlist"&&!remote.ContainsKey(item.path),Assets.T("UpdateFeed691"));
   ReleaseNumber(item.version);
   Require(ReleaseNumber(item.minVersion)<=release,Assets.T("UpdateFeed692"));
   Require(item.season=="S"+Int32.Parse(item.season.Substring(1)).ToString("D2"),Assets.T("UpdateFeed693"));
   remote.Add(item.path,item);
  }
  var current=f.apps[Edition.Key];
  Require(f.seasons.Length>0&&current.layoutSha256==Fingerprint(current.files,f.seasons.Select(x=>x.path.Substring(5))),Assets.T("UpdateFeed694"));
 }
 // The signature is the last field. Verify the exact UTF-8 body before deserializing it.
 internal static Feed Verify(byte[] bytes){
  Require(bytes.Length<=2097152,Assets.T("UpdateFeed695"));
  string json=Utf.GetString(bytes);
  var m=Regex.Match(json,@",""signature"":""([A-Za-z0-9+/=]+)""}\z");
  Require(m.Success,Assets.T("UpdateFeed696"));
  string body=json.Substring(0,m.Index)+"}";
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
   using(var sr=new StreamReader(typeof(Updater).Assembly.GetManifestResourceStream("UpdateKey.xml")))rsa.FromXmlString(sr.ReadToEnd());
   Require(rsa.VerifyData(Utf.GetBytes(body),"SHA256",Convert.FromBase64String(m.Groups[1].Value)),Assets.T("UpdateFeed697"));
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
   Require(response.StatusCode==HttpStatusCode.OK&&response.ContentLength<=limit,Assets.T("UpdateFeed698"));
   byte[] tmp=new byte[65536];int n;
   while((n=stream.Read(tmp,0,tmp.Length))>0){
    Require(data.Length+n<=limit,Assets.T("UpdateFeed699"));data.Write(tmp,0,n);
   }
   return data.ToArray();
  }
 }
 internal static byte[] Download(string commit,string path,int limit){
  Require(ValidCommit(commit),Assets.T("UpdateFeed700"));Relative(path);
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
  internal List<Item> Lists=new List<Item>();
  internal bool AppChange{get{return Changes.Count>0;}}
 }
 internal static Offer Compare(Feed feed,string root,bool quick=false){
  var offer=new Offer{Data=feed};
  var saved=ReadIndex(root);
  Version installedVersion=null;
  foreach(string key in Keys){
   var local=Resolve(root,key,saved,feed,quick);
   if(local==null){if(File.Exists(Local(root,NameOf(key))))offer.Warnings.Add(key+Assets.T("UpdateFeed701"));continue;}
   if(local.version!=null)installedVersion=new Version(local.version);
   App app;
   if(!feed.apps.TryGetValue(key,out app)){offer.Warnings.Add(key+Assets.T("UpdateFeed702"));continue;}
   if(local.version==null){offer.Warnings.Add(key+Assets.T("UpdateFeed703"));continue;}
   int diff=new Version(app.version).CompareTo(new Version(local.version));
   if(diff<0)continue;
   if(diff==0){
    LocalApp cached;
    if(quick&&saved!=null&&saved.format==LocalFormat&&saved.layoutVersion==LayoutVersion&&saved.apps.TryGetValue(key,out cached)&&cached!=null&&QuickMatch(root,key,cached)&&app.files.All(f=>cached.files.Any(c=>c.installPath==f.installPath&&c.sha256==f.sha256)))continue;
    if(!Matches(root,Executable(feed,key))){offer.Warnings.Add(key+Assets.T("UpdateFeed704"));continue;}
    if(app.files.All(x=>Matches(root,x)))continue;
   }
   offer.Changes.Add(new Change{Key=key,From=local.version,To=app.version});
  }
  if(installedVersion!=null){
   ILookup<string,SeasonStamp> local;
   try{local=SeasonsAt(root,quick?saved:null).ToLookup(x=>x.season);}catch(Exception ex){offer.Warnings.Add(Assets.T("UpdateFeed705")+ex.Message);return offer;}
   foreach(var item in feed.seasons){
    var existing=local[item.season].ToList();
    if(existing.Count>1){offer.Warnings.Add(item.season+Assets.T("UpdateFeed706"));continue;}
    if(existing.Count==1){
     var prior=existing[0];
     int cmp=new Version(prior.version).CompareTo(new Version(item.version));
     if(cmp>=0){
      if(cmp==0&&!String.IsNullOrEmpty(prior.listSha256)&&prior.listSha256!=item.sha256)
       offer.Warnings.Add(item.season+Assets.T("UpdateFeed707"));
      continue;
     }
    }
    if(installedVersion<ReleaseNumber(item.minVersion)){
     offer.Warnings.Add(item.season+Assets.T("UpdateFeed708")+item.minVersion+Assets.T("UpdateFeed709"));continue;
    }
    offer.Lists.Add(item);
   }
  }
  return offer;
 }
 internal static bool Matches(string root,Item file){
  string path=Local(root,file.installPath);
  return File.Exists(path)&&Digest(path)==file.sha256;
 }
 static string LatestCommit(){
  var meta=Get("https://api.github.com/repos/"+Repo+"/git/ref/heads/main",4194304);
  var head=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Dictionary<string,object>>(Utf.GetString(meta))["object"] as Dictionary<string,object>;
  return head["sha"] as string;
 }
 internal static Offer Find(bool manual){
  string commit=LatestCommit();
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
   if(fast&&cache!=null&&QuickMatch(Root,key,cache)&&!offer.AppChange)continue;
   if(local.Source!=null&&local.Source!=feed&&(local.Source.apps[key].layoutSha256!=app.layoutSha256||app.files.Any(x=>x.installPath!=NameOf(key)&&!Matches(Root,x)))&&Owns(local.Source,Root,key)){
    offer.Previous[key]=Utf.GetBytes(local.Source.Proof);
    if(!offer.Changes.Any(c=>c.Key==key)&&Owns(feed,Root,key)&&Retired(Root,feed,local.Source,key,new[]{key}).Any())
     offer.Changes.Add(new Change{Key=key,From=local.version,To=app.version});
    continue;
   }
   if(local.Source!=null&&local.Source.apps[key].layoutSha256==app.layoutSha256&&Owns(feed,Root,key))continue;
   string prior=cache==null?null:cache.commit;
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
     offer.Changes.RemoveAll(c=>c.Key==key);offer.Warnings.Add(key+Assets.T("UpdateFeed710"));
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
