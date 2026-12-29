using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text;
using System.Reflection;
using System.Globalization;
partial class Guide {
 Size fitChecked;DateTime nextFit;
#if !ACHV
 // Rank IDs remain one-based on disk and in the overlay. Only ranks 2 and 3 allow zero.
 int PrimaryId{get{return primary.SelectedIndex+1;}}
 readonly CheckBox sortieGoal=Option("출격 모드"),eliteGoal=Option("엘리트 전투 3회 이상"),unknownGoal=Option("미확인 구역 3회 이상");
 readonly CheckBox showSecond=Option("차선 표시");
 readonly ComboBox sortieMode=Combo(new[]{"기본","앵커 우선","수동 설정"},134,0);
 readonly ComboBox sortieCount=Combo(new[]{"0개","1개","2개","3개"},76,1);
 // The controls keep the preferred sortie settings while Chaos temporarily locks them.
 int PreferredGoals(){
  int flags=(sortieGoal.Checked?Route.SortieGoal:0)|(eliteGoal.Checked?1:0)|(unknownGoal.Checked?2:0);
  return sortieGoal.Checked?Sortie.Pack(flags,sortieMode.SelectedIndex,sortieMode.SelectedIndex==Sortie.Manual?sortieCount.SelectedIndex:0):flags;
 }
 void EnableGoals(){
  bool on=sortieGoal.Checked&&!trip.ChaosMode;
  ((OptionBox)sortieGoal).Locked=trip.ChaosMode;
  sortieGoal.Enabled=navOn.Checked&&!trip.ChaosMode;
  ((OptionBox)eliteGoal).Locked=((OptionBox)unknownGoal).Locked=on;
  eliteGoal.Enabled=unknownGoal.Enabled=navOn.Checked&&!on;
  sortieMode.Enabled=navOn.Checked&&on;
  sortieCount.Enabled=sortieMode.Enabled&&sortieMode.SelectedIndex==Sortie.Manual;
  third.Enabled=navOn.Checked&&secondary.SelectedIndex>0;
 }
 void Priorities(){
  if(setting)return;
  setting=true;
  try{
   if(secondary.SelectedIndex==PrimaryId)secondary.SelectedIndex=0;
   if(secondary.SelectedIndex==0||third.SelectedIndex==PrimaryId||third.SelectedIndex==secondary.SelectedIndex)third.SelectedIndex=0;
   EnableGoals();
   route.SeasonMeals=tiles!=null&&tiles.SeasonMeals;
   route.Goals=trip.ActiveGoals(PreferredGoals());
   route.ShowSecond=showSecond.Checked;
   route.Weight=Route.Priority(kinds[PrimaryId],kinds[secondary.SelectedIndex],kinds[third.SelectedIndex]);
  }finally{setting=false;}
  Calculate();
 }
 // Retain the old first settings line for compatibility without exposing a score editor.
 string legacyWeights=String.Join(",",Route.Presets[0]);
 string RankPrefs(){return PrimaryId+","+secondary.SelectedIndex+","+third.SelectedIndex+","+(showSecond.Checked?"1":"0")+","+PreferredGoals();}
 void LoadRanks(string value){
  string[] parts=value.Split(',');int a,b,c,goals=0;
  if(parts.Length==5&&(!Int32.TryParse(parts[4],out goals)||goals<0||goals>127||Sortie.Mode(goals)>Sortie.Manual))return;
  if((parts.Length!=4&&parts.Length!=5)||!Int32.TryParse(parts[2],out c)||c<0||c>=kinds.Length||!Int32.TryParse(parts[0],out a)||!Int32.TryParse(parts[1],out b)||a<0||b<0||a>=kinds.Length||b>=kinds.Length)return;
  setting=true;
  try{primary.SelectedIndex=(a==0?LegacyRank(legacyWeights):a)-1;secondary.SelectedIndex=b;third.SelectedIndex=c;showSecond.Checked=parts[3]!="0";sortieGoal.Checked=Sortie.On(goals);
   sortieMode.SelectedIndex=Sortie.Mode(goals);
   sortieCount.SelectedIndex=Sortie.Mode(goals)==Sortie.Manual?Sortie.Target(goals):1;
   eliteGoal.Checked=(goals&1)!=0;unknownGoal.Checked=(goals&2)!=0;}finally{setting=false;}
  Priorities();
 }
 readonly Route route=new Route();
 readonly Stack<string> history=new Stack<string>();
 readonly PriorityPanel priorityPanel=new PriorityPanel();
 int[] CurrentRanks(){return new[]{PrimaryId,secondary.SelectedIndex,third.SelectedIndex,route.Goals};}
 bool CommitRanks(int[] ranks){
  if(!navOn.Checked)return false;
  string prior=RankPrefs();
  try{
   int goals=trip.ChaosMode?(PreferredGoals()&~3)|(ranks[3]&3):ranks[3];
   LoadRanks(String.Join(",",ranks.Take(3))+","+(showSecond.Checked?"1":"0")+","+goals);
   SavePrefs();
  }catch(Exception ex){LoadRanks(prior);status.Text="순위 저장 실패  ·  "+ex.Message;return false;}
  epoch++;next=DateTime.MinValue;
  status.Text="순위 저장 완료  ·  경로 다시 계산 중";
  return true;
 }
 readonly RouteWait routeWait=new RouteWait();
 Control MapPanel(){
  map.Map=route;map.Cursor=Cursors.Cross;map.MinimumSize=new Size(0,155);
  third.Enabled=false;
  third.SelectedIndexChanged+=delegate{Priorities();};
  primary.SelectedIndexChanged+=delegate{Priorities();};
  secondary.SelectedIndexChanged+=delegate{Priorities();};
  sortieGoal.Checked=eliteGoal.Checked=unknownGoal.Checked=false;
  sortieGoal.CheckedChanged+=delegate{
   if(!setting&&!sortieGoal.Checked)sortieMode.SelectedIndex=Sortie.Basic;
   Priorities();
  };
  sortieMode.SelectedIndexChanged+=delegate{Priorities();};
  sortieCount.SelectedIndexChanged+=delegate{Priorities();};
  eliteGoal.CheckedChanged+=delegate{Priorities();};
  unknownGoal.CheckedChanged+=delegate{Priorities();};
  showSecond.CheckedChanged+=delegate{Priorities();};
  map.MouseDown+=delegate(object s,MouseEventArgs e){
   if(!map.Fit.Contains(e.Location))return;
   var near=Near(e.Location);from=null;
   if(e.Button==MouseButtons.Right){if(near!=null){Remember();route.Remove(near);map.Pick=null;Calculate();}return;}
   if(near!=null){
    if(map.Pick==near && (ModifierKeys&Keys.Shift)==0){map.Pick=null;map.Invalidate();return;}
    if((ModifierKeys&(Keys.Shift|Keys.Control))!=0){
     Remember();int assign=(ModifierKeys&Keys.Shift)!=0?0:kind.SelectedIndex;
     if(assign<2)foreach(var n in route.Nodes)if(n.Kind==assign)n.Kind=7;
     near.Cutlery=near.Ingredient=false;near.Kind=assign;map.Pick=null;Calculate();return;
    }
    if(map.Pick!=null&&map.Pick!=near){Toggle(map.Pick,near);return;}
    from=near;map.Pick=near;map.Invalidate();return;
   }
   if(route.Nodes.Count>=250){status.Text="지도당 최대 250개입니다.";return;}
   int type=kind.SelectedIndex;var fit=map.Fit;Remember();
   if(type<2)foreach(var n in route.Nodes)if(n.Kind==type)n.Kind=7;
   var node=new Node((float)(e.X-fit.X)/fit.Width,(float)(e.Y-fit.Y)/fit.Height,type);
   route.Nodes.Add(node);map.Pick=null;if(type==0)kind.SelectedIndex=2;Calculate();
  };
  map.MouseUp+=delegate(object s,MouseEventArgs e){var n=Near(e.Location);if(from!=null&&n!=null&&n!=from)Toggle(from,n);from=null;};
  summary.Dock=DockStyle.Fill;summary.ForeColor=Teal;
  Priorities();
  return Rows(4,Toolbar(Bar(B("지도 열기",()=>{var im=OpenImage();if(im==null)return;LoadMap(im);},true),
    B("지도 연결",MergeMaps),B("예제 지도",DemoMap),kind,B("한 단계 취소",()=>{if(history.Count>0){route.Read(history.Pop());map.Pick=null;Calculate();}}),
    B("초기화",()=>{Remember();route.Nodes.Clear();route.Mini=route.Auto=false;map.Pick=null;Calculate();}),B("게임에 20초 표시",ShowRoute,true)),navOn),
    Bar(L("최우선 조건",126),sortieGoal,sortieMode,sortieCount,eliteGoal,unknownGoal,showSecond),
    Bar(L("1순위",68),primary,L("2순위",68),secondary,L("3순위",68),third),
    new Label{Text="클릭 추가  ·  두 점 연결/해제  ·  우클릭 삭제  ·  Shift 현재 위치  ·  Ctrl 유형 변경",AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(5,3,4,6)},map,summary);
 }

 void SetMap(Bitmap frame,Route result){
  StopLive();request++;map.Replace(frame);history.Clear();map.Pick=from=null;
  route.Auto=result!=null;route.Mini=result!=null&&result.Mini;
  route.Nodes=result==null?new List<Node>():result.Nodes;Calculate();
  status.Text=result==null?"자동 인식이 어려운 지도입니다. 현재 위치와 목적지부터 직접 표시하세요.":
   (frame==null?"연결 지도":result.Mini?"미니맵":"확대 지도")+"  ·  지점 "+route.Nodes.Count+"개  ·  연결 "+route.Nodes.Sum(n=>n.Next.Count)+"개  ·  잘못 읽은 지점과 선은 수정하세요.";
 }
 Size fileSize;Rectangle fileContent;
 void LoadMap(Bitmap frame){
  Route result;
  var original=frame.Size;
  Rectangle selection;
  try{
   selection=GameFit.Content(frame);
   if(selection.Size!=original){
    var fitted=GameFit.Crop(frame,selection);frame.Dispose();frame=fitted;
   }
   if(GameFit.Standard(frame.Size))result=MapReader.Scan(frame,tiles);
   else using(var v=new GameViews(frame,frame.Height)){
    result=v.Scan(tiles,true);
    if(result!=null){
     selection=result.MapArea;
     var image=GameFit.Crop(frame,selection);result.MapArea=Rectangle.Empty;
     frame.Dispose();frame=image;
    }
   }
  }catch{frame.Dispose();throw;}
  SetMap(frame,result);fileSize=original;fileContent=selection;
 }
 void MergeMaps(){
  using(var dialog=new OpenFileDialog{Title="같은 판의 확대 지도 2~10장 선택 · 열이 겹쳐야 합니다",Filter="확대 지도|*.png;*.jpg;*.jpeg;*.bmp",RestoreDirectory=true,Multiselect=true}){
   if(dialog.ShowDialog()!=DialogResult.OK)return;
   if(dialog.FileNames.Length<2||dialog.FileNames.Length>10)throw new Exception("확대 지도 2~10장을 선택하세요.");
   var parts=new List<Route>();
   foreach(string file in dialog.FileNames)using(var b=new Bitmap(file)){
    if((long)b.Width*b.Height>40000000)throw new Exception("이미지가 너무 큽니다.");
    using(var loaded=GameFit.FileContent((Bitmap)b.Clone())){
     if(GameFit.Standard(loaded.Size))parts.Add(MapReader.Scan(loaded,tiles));
     else using(var v=new GameViews(loaded,loaded.Height))parts.Add(v.Scan(tiles,true));
    }
   }
   SetMap(null,MapReader.Join(parts));
  }
 }
 void Toggle(Node a,Node b){
  Remember();if(!a.Next.Remove(b))a.Next.Add(b);map.Pick=null;from=null;Calculate();
 }
 void Remember(){history.Push(route.Save());}
 Node Near(Point p){var r=map.Fit;return route.Nodes.Find(n=>Math.Abs(n.At(r).X-p.X)<Px(16)&&Math.Abs(n.At(r).Y-p.Y)<Px(16));}
 void Calculate(){
  var s=route.Solve(0,trip.TotalAnchors);
  if(route.Best.Count>0)s=route.ScoreText()+"  ·  "+(route.Best.Count-1)+"회 이동";
  summary.Text="  "+s;map.Invalidate();
 }

 static string demo="850,5000,0,1.2;3000,2700,2,3;3000,7300,3,4;5150,2700,2,5;5150,7300,3,5;7130,5000,5,6;9200,5000,1,";
 void DemoMap(){StopLive();request++;map.Replace(null);history.Clear();route.Read(demo);map.Pick=null;Calculate();status.Text="예제 지도  ·  우선순위를 바꿔 추천 경로를 비교하세요.";}
 void ShowRoute(){
  if(!navOn.Checked)return;
  if(route.Best.Count<2||map.Frame==null)throw new Exception("실제 지도 파일을 열고 연결된 경로를 먼저 만드세요.");
  if(!Ask("게임이 앞에 있을 때 20초 동안 파일에서 계산한 경로를 투명 창으로 표시합니다. 현재 지도와 파일의 화면 비율 및 위치가 같아야 합니다. 운영사 허용 여부를 확인하셨나요?"))return;
  StopLive();expiry=DateTime.UtcNow.AddSeconds(20);status.Text="지도 표시 대기  ·  20초 후 해제됩니다.";WindowState=FormWindowState.Minimized;
 }
 bool ItemReceipt(Bitmap strip,Rectangle rect,Point origin=default(Point)){
  if(!Recognizer.ReceiptPrompt(strip,rect.Height))return false;
  var area=Recognizer.ReceiptArea(rect.Size);
  if(strip.Size==rect.Size)return Recognizer.ReceiptHeading(strip,area);
  area.Offset(origin);
  // Desktop mode normally reads only the bottom strip. Check this tiny
  // additional region only on a matching close prompt.
  using(var title=new Bitmap(area.Width,area.Height)){
   using(var g=Graphics.FromImage(title))g.CopyFromScreen(rect.X+area.X,rect.Y+area.Y,0,0,title.Size);
   return Recognizer.ReceiptHeading(title,new Rectangle(Point.Empty,title.Size));
  }
 }
#endif
#if !ACHV
 void ApplyFormation(FormationKind formation){
  if(formation==FormationKind.None)return;
  bool team=formation==FormationKind.Chaos;
  if(!trip.HasRunState&&trip.ChaosMode==team)return;
  trip.NewRun(team);routeWait.Reset();priorityPanel.Dismiss();overlay.Hide();
#if FULL
  ClearRewards();roomPanel.Forget();panel.Hide();
#endif
  Priorities();
  status.Text=team?"카오스 팀 편성 · 앵커 초기화 및 출격 모드 잠금":"전투원 편성 · 앵커 누적 초기화";
  try{SavePrefs();}catch(Exception ex){status.Text="앵커 초기화 저장 실패 · "+ex.Message;}
 }
#endif
 void TickLive(){
  var rect=TargetWindow.Active();
#if FULL || ACHV
  corner.Place(rect,live,navOn.Checked,tasksOn.Checked);
#else
  corner.Place(rect,live,navOn.Checked,false);
#endif
  if(!live&&expiry==DateTime.MinValue){
   if(timer.Interval!=250)timer.Interval=250;
   return;
  }
#if FULL || ACHV
  if(!navOn.Checked&&(!live||!Tracking)){StopLive();return;}
#else
  if(!navOn.Checked){StopLive();return;}
#endif
  var now=DateTime.UtcNow;
#if !ACHV
  if(!live){
   if(now>=expiry){StopLive();return;}
   if(rect.IsEmpty||map.Frame==null){overlay.Hide();return;}
   route.MapArea=Rectangle.Empty;
   double ratio=(double)rect.Width/rect.Height;
   if(fileContent.Size!=fileSize&&Math.Abs(ratio-(double)fileSize.Width/fileSize.Height)<=.035){
    route.MapArea=new Rectangle(fileContent.X*rect.Width/fileSize.Width,fileContent.Y*rect.Height/fileSize.Height,
     fileContent.Width*rect.Width/fileSize.Width,fileContent.Height*rect.Height/fileSize.Height);
   }else if(Math.Abs(ratio-(double)map.Frame.Width/map.Frame.Height)>.035){overlay.Hide();return;}
   overlay.Place(rect,route);return;
  }
  routeWait.Advance(rect,navOn.Checked);
  // Observe the button before any slow OCR or map work, including between
  // full scans and while an earlier frame is being processed.
  // A reward or settlement can be the next stop after Continue. On a pending
  // transition reuse the next normal scan to hand off to the new exit cue.
  bool checkExit=navOn.Checked&&!rect.IsEmpty&&(routeWait.Waiting?(!busy&&now>=next):(routeWait.Armed||!overlay.Visible));
#else
  bool checkExit=false;
#endif
#if FULL || ACHV
  if(keyNotice.Visible)keyNotice.Display(rect,CenterBusy);
  Visit watchVisit=Tracking?(hold.Checked?inbox.Current:panel.Visit):null;
  if(pendingSave!=null&&(rect.IsEmpty||pendingSave.Epoch!=epoch))FinishAnswer(false);
  bool watchResult=collectChoices.Checked&&panel.Prompt&&watchVisit!=null&&!watchVisit.Closed&&watchVisit.Scene!=null&&!watchVisit.CompletedOnly&&!watchVisit.Review.Ready;
  bool sampling=watchResult&&!watchVisit.Review.Manual&&!watchVisit.Review.Paused;
  if(rect.IsEmpty){RoomEvidence("","");ClearToasts();if(sampling)watchVisit.Review.Invalidate();}
  else if(watchResult||checkExit){
#else
  if(checkExit){
#endif
   try{
    int top=Recognizer.ChoiceTop(rect.Height);
    using(var strip=new Bitmap(rect.Width,rect.Height-top)){
     using(var brush=Graphics.FromImage(strip))brush.CopyFromScreen(rect.X,rect.Y+top,0,0,strip.Size);
     using(var views=GameFit.Standard(rect.Size)?null:new GameViews(strip,rect.Height,true)){
     var options=views==null?strip:views.Main;
     var action=views==null?strip:views.Exit;
     int height=views==null?rect.Height:views.Center.Height;
     bool orange=Recognizer.ContinueSurface(action,height);
     if(action!=options&&!orange&&Recognizer.ContinueSurface(options,height)){action=options;orange=true;}
#if FULL || ACHV
     bool confirmed=orange&&watchResult&&Recognizer.ContinueButton(action,height);
#else
     bool confirmed=false;
#endif
#if !ACHV
     bool forward=confirmed||orange&&checkExit&&!routeWait.Armed&&Recognizer.ContinueButton(action,height,true);
     if(forward&&Recognizer.Cards(options,height))forward=confirmed=false;
     bool exitPanel=false;
     if(checkExit&&!forward){
      bool travel=orange||Recognizer.TravelSurface(action,height,routeWait.Armed);
      if(routeWait.Armed&&travel)exitPanel=true;
      else if(travel&&Recognizer.TravelCaption(action,height)&&!Recognizer.Cards(options,height))exitPanel=true;
      else exitPanel=Recognizer.SettlementExit(action,height)||(views==null?ItemReceipt(strip,rect):
       ItemReceipt(options,new Rectangle(rect.Location,views.Choices.Size),views.Choices.Location));
      if(!exitPanel&&routeWait.Active&&Recognizer.StoreOpen(action,height))routeWait.Reset();
     }
     if(checkExit&&routeWait.Observe(rect,forward||exitPanel,orange||exitPanel)){
      next=DateTime.MinValue;
#if FULL || ACHV
      RoomEvidence("","");
      if(panel.DonePlate){panel.Hide();roomPanel.Hide();}
#endif
     }
#else
     if(confirmed&&Recognizer.Cards(options,height))confirmed=false;
#endif
#if FULL || ACHV
     if(confirmed&&TargetWindow.Active()==rect){
      watchVisit.SeeContinue();next=DateTime.MinValue;ShowTasks(rect);
     }else if(sampling){
      int count;int mark=Recognizer.ChoiceMark(options,height,out count);
      if(TargetWindow.Active()==rect)watchVisit.SampleChoice(mark,count,now);
      else watchVisit.Review.Invalidate();
     }
#endif
     }
    }
#if FULL || ACHV
   }catch{if(watchResult)watchVisit.Review.Invalidate();}
#else
   }catch{}
#endif
  }
#if FULL || ACHV
  if(rect.IsEmpty||rewardPanel.Visible&&rewardPanel.Game!=rect||acquisitions.Any(p=>p.Visible&&p.Game!=rect))ClearRewards();
#endif
#if !ACHV
  if(rect.IsEmpty||overlay.Visible&&overlay.Bounds!=rect){overlay.Hide();priorityPanel.Dismiss();}
  bool fastMap=checkExit||routeWait.Active||overlay.Visible;
#else
  bool fastMap=false;
#endif
#if FULL || ACHV
  bool toastBurst=toastSamples.Values.Any(t=>(now-t.Last).TotalMilliseconds<1100);
  int refresh=sampling&&!rect.IsEmpty?65:fastMap?80:HasAcquisition?90:toastBurst&&!rect.IsEmpty?80:watchVisit!=null&&watchVisit.Scan.Unsure&&!watchVisit.Ask&&!rect.IsEmpty?100:250;
  if(timer.Interval!=refresh)timer.Interval=refresh;
  if(rect.IsEmpty||panel.Game!=rect)panel.Hide();
  if(rect.IsEmpty||roomPanel.Game!=rect)roomPanel.Hide();
  if(roomPanel.Visible&&(!roomPanel.Matches(panel)||panel.Visit.Closed||!Tracking))roomPanel.Forget();
  PlaceAlerts(rect);
  if(Tracking&&!rect.IsEmpty&&(panel.CompletedExpired||roomPanel.Visible&&roomPanel.CompletedExpired||hold.Checked&&inbox.Head!=null&&!panel.Visible&&!roomPanel.Visible&&CanShowRoom()))ShowTasks(rect);
#else
  timer.Interval=fastMap?80:250;
#endif
  if(now<next||busy)return;next=now.AddSeconds(2);
  if(!TargetWindow.Running()){
#if FULL || ACHV
   if(pendingSave!=null)FinishAnswer(false);
#endif
   if((wasRunning&&(now-missingSince).TotalSeconds>9)||(!wasRunning&&now>deadline)){
    StopLive();
   }
   return;
  }
  wasRunning=true;missingSince=now;
#if FULL || ACHV
  if(!rect.IsEmpty&&(navOn.Checked||Tracking))LiveFrame(rect);
#else
  if(!rect.IsEmpty&&navOn.Checked)LiveFrame(rect);
#endif
 }
 async void LiveFrame(Rectangle rect){
  int id=epoch;busy=true;bool processed=false;
  Bitmap frame=null;
  try{
   // Keep the current frame visible until a complete replacement is ready.
#if FULL || ACHV
   bool navigate=navOn.Checked,track=Tracking;
   bool ocrError=false;
#else
   bool navigate=navOn.Checked;
#endif
#if !ACHV
   bool grace=navigate&&overlay.Visible&&(DateTime.UtcNow-lastMap).TotalMilliseconds<300;
#else
   bool grace=false;
#endif
   if(!live||epoch!=id)return;
   DateTime captured=DateTime.UtcNow;
   frame=TargetWindow.Frame(rect);if(frame==null)return;
   bool native=!GameFit.Standard(rect.Size);
   if(native&&(fitChecked!=rect.Size||captured>=nextFit)){
    // Retry a negative result after fades, never re-read a confirmed inset.
    fitChecked=rect.Size;nextFit=captured.AddMilliseconds(800);
    var content=GameFit.Content(frame);
    if(content.Size!=frame.Size){
     // All subsequent desktop, window-capture and hit-test coordinates use
     // the same inset client. Reuse this frame instead of waiting for a new one.
     if(!TargetWindow.SetFit(rect,content)){next=DateTime.MinValue;return;}
     var cropped=GameFit.Crop(frame,content);frame.Dispose();frame=cropped;
     content.Offset(rect.Location);rect=content;native=false;
#if FULL || ACHV
     corner.Place(rect,live,navOn.Checked,tasksOn.Checked);
#else
     corner.Place(rect,live,navOn.Checked,false);
#endif
#if !ACHV
     routeWait.Advance(rect,navOn.Checked);
#endif
    }
   }
#if FULL || ACHV
   var recognitionSize=native?GameFit.Center(rect.Size).Size:rect.Size;
#endif
#if !ACHV
   FormationKind formation=FormationKind.None;
#endif
#if FULL || ACHV
   Route scanned=null;bool cards=false;int mark=-1,slots=0;
   bool watchRewards=track&&(rewards.Checked||related.Checked)&&rules.Any(r=>RewardHint.CanShow(r,rewards.Checked,related.Checked));
   if(track&&!watchRewards&&related.Checked&&!rewards.Checked)
    watchRewards=Bundle.Read(rules).Any(b=>b.Parent[0]=="0"&&b.Members.Any(a=>a!=null&&RewardHint.CanShow(a,true,false)));
   bool collect=track&&collectChoices.Checked&&choiceLog.Error==""&&rules.Any(Goal.Local);
   var reading=hold.Checked?inbox.Current:panel.Visit;
#else
   Route scanned=null;bool cards=false;
#endif
   bool button=false,sceneVisible=false;
#if !ACHV
   int transition=routeWait.Revision;
   bool awaitingMap=routeWait.Waiting;
#else
   bool awaitingMap=false;
#endif
#if FULL || ACHV
   bool continued=false,watchContinue=panel.Prompt&&reading!=null&&(reading.Seen||reading.Scene!=null)&&!reading.Closed&&!reading.CompletedOnly;
   // Capture the draft identity before leaving the UI thread. A different
   // visit, a revised selection or an explicit correction cancels this read.
   var rolling=collect&&watchContinue&&reading.Scene!=null&&!reading.Scan.Changed&&reading.Review.MonitorRoll?reading.Review:null;
   int rollRevision=rolling==null?-1:rolling.PickRevision,rollResult=0;
   bool rollPanel=false,recentRoll=rolling!=null&&rolling.RecentPanel(captured);
   bool retryMenu=collect&&reading!=null&&(!reading.Closed||reading.Scene!=null)&&(reading.Scene==null||reading.Scan.Unsure);
   bool menuRead=false;
   Point[] tops=null;
   var names=choiceTitles;
   var keys=choiceKeys;int stamp=choiceStamp;var due=nextChoiceRead;
   bool watchToast=WatchToast;string title="";
   bool events=track&&rules.Any(Goal.Local)&&(panel.ShowText||panel.ShowDone||panel.Prompt);
   // A quick toast poll between room reads should not double the cost of header OCR.
   bool checkRoom=panel.Visit.Name!=""||!watchToast||captured>=nextRoomScan;
   bool detect=events&&checkRoom&&(hold.Checked||panel.AllDone||panel.Visit.Name==""||panel.Visit.AtMap||!panel.Visit.Seen&&!panel.Visit.Ask&&!panel.Visit.Closed);
   if(collect&&events&&!hold.Checked&&panel.Visit.Name!=""&&!panel.Visit.Closed&&!panel.Visit.Ask&&panel.Visit.Scene==null)detect=true;
   bool watch=events&&panel.Prompt&&!panel.Visit.Closed;
   bool pinned=events&&visibleRoom!="",stillHere=false;
   foreach(var mask in new TaskPanel[]{panel,roomPanel,alerts,rewardPanel}.Concat(acquisitions))if(mask.Visible){
    var area=mask.Bounds;area.Offset(-rect.X,-rect.Y);
    using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Black,area);
   }
   var activeRules=detect&&!pinned?RecognitionRules():null;
   var text=await Task.Run(()=>{
#else
   await Task.Run(()=>{
#endif
    using(var views=native?new GameViews(frame,frame.Height):null){
    var image=native?views.Main:frame;
#if !ACHV
    try{formation=Recognizer.Formation(frame);}catch(Exception){formation=FormationKind.None;}
#if FULL
    if(formation!=FormationKind.None)return new List<Line>();
#else
    if(formation!=FormationKind.None)return;
#endif
#endif
#if FULL || ACHV
    if(watchToast){
     try{title=Recognizer.Toast(image);}catch(OcrReadException){ocrError=true;}catch(Exception){title="";} // Optional OCR must not stop manual confirmation.
    }
    // A map can end an encounter even if route calculation is disabled.
    if(navigate||events&&reading!=null&&!reading.Closed&&reading.Name!="")
#endif
     scanned=native?views.Scan(tiles,navigate):MapReader.Scan(image,tiles,navigate);
#if FULL || ACHV
    if(scanned==null&&grace)return new List<Line>();
    bool checkedCards=pinned||watch||watchRewards||collect&&events||awaitingMap;
    if(checkedCards)cards=Recognizer.Cards(image);
    bool checkedMark=cards&&(watchRewards||collect||scanned!=null&&watchContinue);
    if(checkedMark)mark=Recognizer.ChoiceMark(image,image.Height,out slots);
    if(collect&&watchContinue&&scanned==null&&slots==0&&(cards||rolling!=null)){
     try{
      rollPanel=Recognizer.DicePanel(image);
      // The dismissal line below a settled roll also looks like a card edge.
      // Keep filtering it even after a result has been accepted.
      if(rollPanel)cards=false;
      if(rolling!=null&&(rollPanel||recentRoll&&!cards))rollResult=Recognizer.DiceResult(image);
     }catch(Exception){rollResult=0;} // OCR unavailable: leave manual buttons usable.
    }
    if(cards&&scanned!=null&&watchContinue){
     if(slots>=2)scanned=null;
    }
#else
    if(scanned==null&&grace)return;
    bool checkedCards=awaitingMap;
    if(checkedCards)cards=Recognizer.Cards(image);
#endif
    if(awaitingMap&&scanned==null)sceneVisible=Recognizer.VisibleScene(image);
    if(!cards&&scanned==null&&(navigate
#if FULL || ACHV
      ||watchContinue
#endif
     )){
     button=Recognizer.ContinueButton(image,image.Height)||native&&Recognizer.ContinueButton(views.Exit,image.Height);
     if(button&&!checkedCards&&Recognizer.Cards(image))button=false;
#if FULL || ACHV
     continued=watchContinue&&button;
#endif
    }
#if FULL || ACHV
    if(cards&&(watchRewards||collect&&events)&&title==""){
     try{
      int current=Recognizer.ChoiceStamp(image);
      if(watchRewards){
       tops=Recognizer.CardTops(image,slots);
       foreach(var p in tops)current=unchecked(current*31+p.X+4099*p.Y);
      }
      if(keys==null||current!=stamp||captured>=due||retryMenu){
       menuRead=collect&&slots>=2;
       if(!checkedMark)mark=Recognizer.ChoiceMark(image,image.Height,out slots);
       keys=Recognizer.ReadChoices(image,menuRead,out names,mark,slots,tops);stamp=current;due=captured.AddSeconds(5);
      }
     }catch(OcrReadException){ocrError=true;keys=null;}catch(Exception){keys=null;} // Optional hints must never interrupt the confirmation flow.
    }
    if(native){
     views.RestorePoints(tops);
     if(scanned==null&&(pinned||detect))views.PrepareHeader();
    }
    if(pinned&&scanned==null){
     stillHere=Recognizer.RoomScreen(image,cards,button);
     // Retain story OCR for choice history, never use it to rename a locked room.
     return stillHere&&menuRead?Recognizer.Header(image,null,true):new List<Line>();
    }
    return !continued&&scanned==null&&detect&&title==""?Recognizer.Header(image,activeRules,checkedCards?(bool?)cards:null):new List<Line>();
#endif
    }
   });
   if(!live||epoch!=id||IsDisposed||rect!=TargetWindow.Active())return;
#if FULL || ACHV
   if(ocrError){OcrFailed();if(epoch!=id)return;}
#endif
#if !ACHV
   if(formation!=FormationKind.None){
    ApplyFormation(formation);
    next=DateTime.UtcNow.AddMilliseconds(250);processed=true;return;
   }
   // A newer exit cue supersedes a map scan still in flight. Do not feed
   // the old map to the journey or draw it over the next screen.
   if(navigate&&scanned!=null&&transition!=routeWait.Revision){
#if FULL || ACHV
    if(CheckToast(title,captured))ShowTasks(rect);
#endif
    next=DateTime.MinValue;return;
   }
#endif
#if FULL || ACHV
   if(!cards||scanned!=null||grace||!(watchRewards||collect)||title!=""||keys==null)ClearRewards();
   else{choiceTitles=names;choiceKeys=keys;choiceStamp=stamp;nextChoiceRead=due;}
   if(scanned!=null)nextRoomScan=DateTime.MinValue;
   else if(detect&&!grace&&title=="")nextRoomScan=captured.AddMilliseconds(850);
   UpdateRoom(stillHere,!events||scanned!=null||grace||pinned&&!stillHere,text,recognitionSize);
   string region=visibleRoom,scope=visibleScope;
#else
   string region="";
#endif
#if !ACHV
   // A reply from a frame captured before a button transition cannot
   // re-arm, cancel or finish the new loading animation.
   if(transition==routeWait.Revision&&navigate){
    if(button)routeWait.Observe(rect,true,true);
    else if(scanned!=null&&routeWait.Armed)routeWait.Reset();
    else routeWait.OnScene(scanned!=null&&scanned.Mini,scanned!=null||cards||region!="",sceneVisible);
   }
#endif
#if FULL || ACHV
   if(CheckToast(title,captured))ShowTasks(rect);
#endif
   if(scanned!=null){
#if FULL || ACHV
    if(!navigate){
     Observe("",false,true);ShowTasks(rect);processed=true;
     next=DateTime.UtcNow.AddMilliseconds(300);return;
    }
#endif
#if !ACHV
    int beforeFloor=trip.FloorAnchors,beforeTotal=trip.TotalAnchors;
    var guidance=trip.Push(scanned,route.Weight,showSecond.Checked,route.Goals);
    if(beforeFloor!=trip.FloorAnchors||beforeTotal!=trip.TotalAnchors){
     try{SavePrefs();}catch(Exception ex){guidance.Hint+=" · 앵커 저장 실패 "+ex.Message;}
    }
    status.Text=guidance.Hint;
    lastMap=DateTime.UtcNow;
    next=lastMap.AddMilliseconds(65);
    bool transient=guidance.Best.Count==0&&!scanned.Fresh&&overlay.Visible&&
     overlay.PathMap!=null&&overlay.PathMap.Mini==scanned.Mini&&
     (lastMap-lastLine).TotalMilliseconds<300&&
     (guidance.Hint.Contains("확인 중")||guidance.Hint.Contains("현재 위치를 확인")||guidance.Hint.Contains("미니맵에서 위치 대조"));
    if(guidance.Best.Count>0)lastLine=lastMap;
    if(!transient)overlay.Place(rect,guidance);
    if(transition==routeWait.Revision)
     routeWait.OnPresented(guidance,!transient&&overlay.Visible&&overlay.Bounds==rect);
    if(scanned.Mini)priorityPanel.Dismiss();else priorityPanel.Place(rect,CurrentRanks());
#if FULL || ACHV
    if(track&&(scanned.Mini||hold.Checked||panel.AllDone)){Observe("",false,true);ShowTasks(rect);}else{panel.Hide();roomPanel.Hide();}
#endif
    processed=true;
    return;
#endif
   }
   if(grace){processed=true;next=DateTime.UtcNow.AddMilliseconds(65);return;}
#if !ACHV
   priorityPanel.Dismiss();
   if(overlay.Visible)overlay.Hide();
#endif
#if FULL || ACHV
   if(events){
    Observe(region,watch&&cards,false,scope);
    if(collect&&cards&&menuRead&&choiceTitles!=null&&slots==choiceTitles.Length)CaptureMenu(region,scope,text,recognitionSize);
    else if(collect&&cards&&title==""&&(slots==0||choiceTitles==null)){
     var transientVisit=hold.Checked?inbox.Current:panel.Visit;
     if(transientVisit!=null&&!transientVisit.Closed)transientVisit.Scan.Moving();
    }
    var currentVisit=hold.Checked?inbox.Current:panel.Visit;
    if(rolling!=null&&currentVisit==reading&&!reading.Closed&&reading.Review==rolling)
     rolling.ReadRoll(rollRevision,captured,rollPanel,rollResult);
    if(continued&&currentVisit!=null&&currentVisit==reading)currentVisit.SeeContinue();
    if(collect&&panel.Prompt&&currentVisit!=null&&!currentVisit.Closed&&currentVisit.Scene!=null){
     var draft=currentVisit.Review;
     if(cards)currentVisit.SampleChoice(mark,slots,captured);
     draft.Paused=draft.Ready||currentVisit.Suggested.Count>0||!cards&&currentVisit.Ask;
    }
    if(panel.Asking&&panel.Visit.Suggested.Count>0)panel.ApplySuggestions();
    ShowTasks(rect);processed=true;
   }
   else{panel.Hide();roomPanel.Hide();}
   if(watchRewards&&choiceKeys!=null){
    var room=hold.Checked?inbox.Current:panel.Visit;
    string context=chaos.SelectedIndex>0?chaos.Text:scope!=""?scope:room==null?"":hold.Checked?room.Scope:panel.Chaos;
    int below=alerts.Visible?alerts.Bottom-rect.Y+5:panel.TopSpace(rect);
    var hints=RewardHint.Match(choiceKeys,rules,context,rewards.Checked,related.Checked);
    DisplayAcquisitions(rect,hints,tops);
    var other=hints.Where(h=>String.IsNullOrEmpty(h.Item)).ToList();
    if(panel.DonePlate)other.Clear();
    rewardPanel.Display(rect,other,below);
   }else{
    HideAcquisitions();if(rewardPanel.Visible)rewardPanel.Hide();
   }
   if(HasAcquisition){
    if(timer.Interval>90)timer.Interval=90;
    next=DateTime.UtcNow.AddMilliseconds(75);return;
   }
   if(!events){next=DateTime.UtcNow.AddMilliseconds(title!=""?100:watchToast?400:navigate?250:850);return;}
   status.Text=panel.Visit.Name==""?"실시간 인식  ·  구역 대기":panel.Visit.Name+(panel.Asking?"  ·  직접 완료 확인":"  ·  등록 과제 "+panel.Items.Count+"개");
   var waitingVisit=hold.Checked?inbox.Current:panel.Visit;
   bool needVote=cards&&collect&&waitingVisit!=null&&!waitingVisit.Closed&&waitingVisit.Scan.Unsure;
   bool slow=needVote&&waitingVisit.Scan.Failures>=3;
   bool pollRoll=rolling!=null&&rolling.RecentPanel(captured)&&!reading.Closed;
   if(needVote&&!slow&&timer.Interval>90)timer.Interval=90;
   next=DateTime.UtcNow.AddMilliseconds(pollRoll?80:title!=""?100:slow?500:needVote?75:panel.Visit.Seen&&!panel.Visit.Ask&&!panel.Visit.Closed?310:watchToast?400:panel.Visit.Name==""?850:600);

  }catch(OcrReadException){if(!IsDisposed&&epoch==id){OcrFailed();next=DateTime.UtcNow.AddSeconds(1);}
#else
   if(!processed)next=DateTime.UtcNow.AddMilliseconds(250);
#endif
  }catch(Exception ex){if(!IsDisposed&&live&&epoch==id){StopLive();status.Text="실시간 중지  ·  "+ex.GetBaseException().Message;}}
  finally{
   try{
    if(frame!=null)frame.Dispose();
#if FULL || ACHV
    if(pendingSave!=null&&!IsDisposed){
     FinishAnswer(processed&&live&&epoch==id);
     if(live&&epoch==id&&rect==TargetWindow.Active())ShowTasks(rect);
    }
    if(processed&&live&&epoch==id&&toastSamples.Values.Any(t=>(DateTime.UtcNow-t.Last).TotalMilliseconds<1100)){
     var poll=DateTime.UtcNow.AddMilliseconds(70);
     if(next>poll)next=poll;
    }
#endif
#if !ACHV
    if(live&&epoch==id&&routeWait.Waiting){
     var poll=DateTime.UtcNow.AddMilliseconds(65);
     if(next>poll)next=poll;
    }
#endif
   }finally{busy=false;}
  }
 }
}
