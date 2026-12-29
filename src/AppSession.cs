using System;
using System.Threading;

// Acquire before constructing any forms or migrating data. Keep the original
// route lock so a previous Navi build cannot enter a new HUD or Achv session.
static class AppSession {
 static bool Enter(Mutex m){
  try{return m.WaitOne(0);}catch(AbandonedMutexException){return true;}
 }
 public static string Run(Action start) {
  using(var app=new Mutex(false,@"Local\CZNDistributionRoute")){
   if(!Enter(app))return "CZN HUD, CZN Navi, CZN Achv 중 하나가 이미 실행 중입니다.\r\n트레이에 있는 프로그램도 종료한 뒤 다시 실행하세요.";
   try{
#if FULL || ACHV
    // The standalone catalog updater still needs exclusive catalog access.
    using(var catalog=new Mutex(false,@"Local\CZNDistributionFull")){
     if(!Enter(catalog))return "CZN HUD, CZN Achv 또는 목록 업데이트 도구를 종료한 뒤 다시 실행하세요.";
     try{start();}finally{catalog.ReleaseMutex();}
    }
#else
    start();
#endif
   }finally{app.ReleaseMutex();}
  }
  return null;
 }
}
