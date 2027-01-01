using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Web.Script.Serialization;

// Shared, non-season preferences belong here. Keep unknown keys written by newer apps.
static class AppSettings {
 static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string FileName=Path.Combine(Root,"Settings.json");
 static readonly string[] TypedKeys={"CommonSaved","TrackRoute","TrackAchievements","AutoSaveResults","SkipLiveWarning","LiveEnabled","RunAsAdmin","StartInTray","CloseToTray","AllowOverlayCapture","Selected"};
 static Dictionary<string,object> Read(){
  return Parse(File.ReadAllText(FileName));
 }
 internal static Dictionary<string,object> Parse(string text){
  var d=new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string,object>;
  if(d==null)throw new InvalidDataException(Assets.T("AppSettings011"));
  if(d.ContainsKey("AutoUpdateCheck")&&!(d["AutoUpdateCheck"] is bool))throw new InvalidDataException(Assets.T("AppSettings012"));
  foreach(string k in TypedKeys)if(d.ContainsKey(k)&&!(k=="Selected"?d[k] is string:d[k] is bool))
   throw new InvalidDataException(Assets.T("AppSettings013")+k);
  if(d.ContainsKey("AutoSaveSeconds")&&(!(d["AutoSaveSeconds"] is int)||(int)d["AutoSaveSeconds"]<1||(int)d["AutoSaveSeconds"]>86400))
   throw new InvalidDataException(Assets.T("AppSettings013")+"AutoSaveSeconds");
  return d;
 }
 static Dictionary<string,object> Update(string key=null,object value=null,bool live=false,Dictionary<string,object> fields=null){
  using(var gate=new Mutex(false,@"Local\CZN-HUD-Settings")){
   try{if(!gate.WaitOne(5000))throw new IOException(Assets.T("AppSettings014"));}catch(AbandonedMutexException){}
   try{
    Updater.Local(Updater.Root,"Settings.json");
    var d=File.Exists(FileName)?Read():new Dictionary<string,object>();
    bool changed=key!=null&&(!d.ContainsKey(key)||!Equals(d[key],value));
    if(key=="SkipLiveWarning"){
     bool restore=Equals(value,true)&&live;
     if(!d.ContainsKey("LiveEnabled")||!Equals(d["LiveEnabled"],restore)){
      d["LiveEnabled"]=restore;changed=true;
     }
    }
    if(key=="CloseToTray"&&Equals(value,false)&&d.ContainsKey("StartInTray")&&Equals(d["StartInTray"],true)){
     d["StartInTray"]=false;changed=true;
    }
    if(fields!=null)foreach(var pair in fields){
     object old;
     if(d.TryGetValue(pair.Key,out old)&&Equals(old,pair.Value))continue;
     d[pair.Key]=pair.Value;changed=true;
    }
    if(changed&&key!=null){if(value==null)d.Remove(key);else d[key]=value;}
    if(changed){
     Directory.CreateDirectory(Root);
     var json=new JavaScriptSerializer();
     string serialized=json.Serialize(d);
     Parse(serialized);Guide.Write(FileName,serialized);
     if(json.Serialize(Read())!=serialized)throw new IOException(Assets.T("AppSettings016"));
    }
    return d;
   }finally{gate.ReleaseMutex();}
  }
 }
 internal static Dictionary<string,object> Snapshot(){return Update();}
 internal static bool Flag(string key){object o;return Snapshot().TryGetValue(key,out o)&&o is bool&&(bool)o;}
 internal static string Get(string key){object o;return Snapshot().TryGetValue(key,out o)?o as string:null;}
 internal static void SaveFields(Dictionary<string,object> fields){Update(fields:fields);}
 internal static void SaveLive(bool skip,bool live){Update("SkipLiveWarning",skip,live);}
 internal static void Set(string key,object value){Update(key,value);}
}