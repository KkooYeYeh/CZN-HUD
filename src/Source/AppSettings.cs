using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Web.Script.Serialization;

// Shared, non-season preferences belong here. Keep unknown keys written by newer apps.
static class AppSettings {
 static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
 static readonly string FileName=Path.Combine(Root,"Settings.json");
 static readonly string[] Legacy={"RunAsAdmin","StartInTray","AllowOverlayCapture","Selected"};
 static Dictionary<string,object> Read(){
  var d=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FileName)) as Dictionary<string,object>;
  if(d==null)throw new InvalidDataException("Settings.json 형식 오류");
  if(d.ContainsKey("AutoUpdateCheck")&&!(d["AutoUpdateCheck"] is bool))throw new InvalidDataException("자동 업데이트 확인 설정 오류");
  foreach(string k in Legacy)if(d.ContainsKey(k)&&!(k=="Selected"?d[k] is string:d[k] is bool))
   throw new InvalidDataException("Settings.json 값 오류 · "+k);
  return d;
 }
 static Dictionary<string,object> Update(string key=null,object value=null){
  using(var gate=new Mutex(false,@"Local\CZN-HUD-Settings")){
   try{if(!gate.WaitOne(5000))throw new IOException("설정 파일이 사용 중입니다.");}catch(AbandonedMutexException){}
   try{
    Updater.Local(Updater.Root,"Data/Settings.json");
    var d=File.Exists(FileName)?Read():new Dictionary<string,object>();
    bool changed=key!=null&&(!d.ContainsKey(key)||!Equals(d[key],value));
    if(changed){if(value==null)d.Remove(key);else d[key]=value;}
    if(changed){
     Directory.CreateDirectory(Root);
     var json=new JavaScriptSerializer();
     string serialized=json.Serialize(d);
     Guide.Write(FileName,serialized);
     if(json.Serialize(Read())!=serialized)throw new IOException("설정 저장 확인 실패");
    }
    return d;
   }finally{gate.ReleaseMutex();}
  }
 }
 internal static bool Has(string key){return Update().ContainsKey(key);}
 internal static bool Flag(string key){object o;return Update().TryGetValue(key,out o)&&o is bool&&(bool)o;}
 internal static string Get(string key){object o;return Update().TryGetValue(key,out o)?o as string:null;}
 internal static void Set(string key,object value){Update(key,value);}
}