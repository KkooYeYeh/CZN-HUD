using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using System.Drawing;
using System.Windows.Forms;

// Store recognized text, never the game image. A scene is scoped by season directory,
// chaos, room and the set of option titles. The story only helps resolve OCR noise.
sealed class ChoiceScene {
 public string Chaos,Room,Story,Id="",Alias="";
 public bool NewEvent;
 public string Sequence{get{return String.Join("|",Names.Select(Recognizer.Key));}}
 public string[] Names,Effects;
 // Use the recognized label for display, but keep historical keys for storage.
 public string[] ScreenNames;
 public string Label(int index){return (ScreenNames??Names)[index];}
 public string Key {get{return Chaos+"\t"+Room+"\t"+
  String.Join("|",Names.Select(Recognizer.Key).OrderBy(v=>v,StringComparer.Ordinal));}}
 // A stray card edge is often read as an opening bracket. It is not a roll.
 public static string CleanTitle(string title){
  if(String.IsNullOrEmpty(title))return title;
  // OCR can read the card edge as a vertical stroke. These marks are
  // already ignored by Recognizer.Key, so saved attempts retain their keys.
  title=title.TrimStart(' ','Ⅰ','ⅰ','|','｜','│','┃');
  return title.Contains("]")?title:title.TrimStart(' ','[');
 }
 // Only normalize new OCR input. An ASCII I can be part of a legacy attempt key.
 static string ReadTitle(string title){
  title=CleanTitle(title.TrimStart(' ', ',', '!', (char)39));
  return System.Text.RegularExpressions.Regex.Replace(title,@"^[Il]\s*(?=[가-힣])","");
 }
 public bool Dice(int i){
  string effect=Recognizer.Key(Effects[i]);
  if(effect.Contains("굴림")||effect.StartsWith("주사위"))return true;
  // Allow a complete skill tag as a fallback only if the effect was lost or shows a check.
  string title=Names[i].TrimStart();
  return title.StartsWith("[")&&title.IndexOf(']')>1&&
   (effect==""||effect.Contains("성공시")||effect.Contains("실패시"));
 }
 public static ChoiceScene From(string chaos,string room,List<Line> lines,Size size,string[] names,string[] effects){
  if(chaos==""||room==""||names==null||names.Length<2||names.Length>3||effects==null||effects.Length!=names.Length||
     names.Any(String.IsNullOrWhiteSpace))return null;
  names=names.Select(ReadTitle).ToArray();
  if(names.Any(x=>Recognizer.Key(x).Length<2)||names.Select(Recognizer.Key).Distinct().Count()!=names.Length)return null;
  var body=lines.Where(l=>l.Box.Top>=size.Height*.17&&l.Box.Top<size.Height*.29&&l.Box.Left>=size.Width*.23&&l.Box.Left<size.Width*.82&&Recognizer.Key(l.Text).Length>=4).ToList();
  if(body.Count==0)body=lines.Where(l=>l.Box.Top>=size.Height*.29&&l.Box.Top<size.Height*.72&&l.Box.Left>=size.Width*.035&&l.Box.Left<size.Width*.395&&Recognizer.Key(l.Text).Length>=6).ToList();
  var parts=new List<Line>();
  foreach(var l in body.OrderBy(a=>a.Box.Top))if(!parts.Any(a=>Math.Abs(a.Box.Top-l.Box.Top)<size.Height*.014))parts.Add(l);
  string story=String.Join(" ",parts.Select(l=>l.Text.Trim()));
  if(Recognizer.Key(story).Length<6)story="";
  return new ChoiceScene{Chaos=chaos,Room=room,Story=story,Names=names,Effects=effects};
 }
 public XElement Xml(){
  if(Id=="")Id=Guid.NewGuid().ToString("N");
  return new XElement("event",new XAttribute("id",Id),new XAttribute("visits",0),new XAttribute("label",Alias),new XAttribute("chaos",Chaos),new XAttribute("room",Room),new XAttribute("story",Story),
   Names.Select((s,i)=>new XElement("option",new XAttribute("title",s),new XAttribute("effect",Effects[i]))));
 }
 public static ChoiceScene Parse(XElement e){
  return new ChoiceScene{Id=(string)e.Attribute("id")??"",Alias=(string)e.Attribute("label")??"",Chaos=(string)e.Attribute("chaos"),Room=(string)e.Attribute("room"),Story=(string)e.Attribute("story"),
   Names=e.Elements("option").Select(o=>CleanTitle((string)o.Attribute("title"))).ToArray(),
   Effects=e.Elements("option").Select(o=>(string)o.Attribute("effect")).ToArray()};
 }
}
sealed partial class ChoiceLog {
 public const string FileName="Choices.xml";
 public static readonly string[] DiceLabels={"일반","성공","실패","판정 대기"};
 // Keep the first click on a pending roll as success; allow correction back to normal.
 public static int NextDice(int value){return value==3?1:value==1?2:value==2?0:3;}
 public static readonly string[] Outcomes={"판단 보류","해당 없음","달성"};
 readonly string path;
 XElement root;
 string original;
 public string Error="";
 readonly SeasonBook book;
 public void ResolveReferences(){
  if(book==null||Error!="")return;
  var current=book.Keys.Select((s,i)=>new {s,i}).ToDictionary(p=>p.s,p=>book.Data[p.i]);
  foreach(var ev in Events){
   var found=new List<string[]>();
   foreach(var trial in ev.Elements("try")){
    string[] row;
    if(!current.TryGetValue((string)trial.Attribute("taskId")??"",out row))continue;
    trial.SetAttributeValue("goal",row[3]);found.Add(row);
   }
   if(found.Count>0&&found.All(r=>Goal.Local(r)&&r[1]==found[0][1]&&r[2]==found[0][2])){
    ev.SetAttributeValue("chaos",found[0][1]);ev.SetAttributeValue("room",found[0][2]);
   }
  }
 }
 void AttachKeys(){
  if(book==null)return;
  foreach(var ev in Events)foreach(var t in ev.Elements("try").Where(t=>t.Attribute("taskId")==null)){
   int i=book.Data.FindIndex(r=>r[1]==(string)ev.Attribute("chaos")&&r[2]==(string)ev.Attribute("room")&&r[3]==(string)t.Attribute("goal"));
   if(i>=0)t.SetAttributeValue("taskId",book.Keys[i]);
  }
 }
 public ChoiceLog(string dir,SeasonBook source=null){
  book=source;

  path=Path.Combine(dir,FileName);
  try{
   original=SeasonArchive.Read(path);
   if(original==null)root=new XElement("choices");else{
    using(var sr=new StringReader(original))using(var xr=XmlReader.Create(sr,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32000000}))root=XElement.Load(xr);
    if(root.Name!="choices")throw new InvalidDataException();
    foreach(var ev in Events)if(ev.Attribute("id")==null)ev.SetAttributeValue("id",Guid.NewGuid().ToString("N"));
    if(Events.Select(e=>(string)e.Attribute("id")).Distinct().Count()!=Events.Count())throw new InvalidDataException();
    foreach(var ev in root.Elements("event")){
     var scene=ChoiceScene.Parse(ev);
     if(scene.Names.Length<2||scene.Names.Length>3||scene.Names.Any(String.IsNullOrEmpty)||scene.Effects.Any(s=>s==null)||scene.Story==null||scene.Id==""||scene.Names.Select(Recognizer.Key).Distinct().Count()!=scene.Names.Length||((int?)ev.Attribute("visits")??0)<0)throw new InvalidDataException();
     foreach(var a in ev.Elements("try"))if(!scene.Names.Select(Recognizer.Key).Contains((string)a.Attribute("key"))||(int)a.Attribute("dice")<0||(int)a.Attribute("dice")>3||(int)a.Attribute("result")<0||(int)a.Attribute("result")>2)throw new InvalidDataException();
    }
   }
   ResolveReferences();
  }catch(Exception){Error="선택지 기록을 읽지 못했습니다. 원본을 보존합니다.";root=new XElement("choices");}
 }
 public void SyncReferences(){
  if(book==null||Error!="")return;
  AttachKeys();ResolveReferences();
  if(original==null||!XNode.DeepEquals(XElement.Parse(original),root))Change(()=>{});
 }
 public IEnumerable<XElement> Events{get{return root.Elements("event");}}
 Dictionary<string,XElement> index;
 public XElement Find(ChoiceScene scene){
  if(index==null)index=Events.ToDictionary(e=>(string)e.Attribute("id"));
  if(scene.Id!=""){XElement found;index.TryGetValue(scene.Id,out found);return found;}
  var matches=Events.Where(e=>ChoiceScene.Parse(e).Key==scene.Key).Take(2).ToList();
  return matches.Count==1?matches[0]:null;
 }
 void Change(Action action,Action commitTasks=null){
  if(Error!="")throw new InvalidDataException(Error);
  if((SeasonArchive.Read(path))!=original)throw new IOException("선택지 기록이 외부에서 바뀌었습니다. 프로그램을 다시 열어 주세요.");
  var old=new XElement(root);
  try{
   index=null;action();AttachKeys();string next=root.ToString();
   if(next.Length>31000000)throw new IOException("선택지 기록이 너무 큽니다.");
   SeasonArchive.Write(path,next,commitTasks);
   original=next;
  }catch{root=old;index=null;throw;}
 }
 public static int SafeResult(int dice,int result){
  if(dice<0||dice>3||result<0||result>2)throw new InvalidDataException();
  // An unresolved roll never suggests exclusion. Explicit exclusions remain valid.
  return result==1&&dice==2?0:result;
 }
 public void Record(ChoiceScene scene,string goal,int index,int dice,int result){
  if(String.IsNullOrWhiteSpace(goal)||index<0||index>=scene.Names.Length)throw new InvalidDataException();
  result=SafeResult(dice,result);
  var ev=Find(scene);
  if(ev==null)ev=scene.Xml();
  var trial=new XElement("try",new XAttribute("time",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
   new XAttribute("goal",goal),new XAttribute("key",Recognizer.Key(scene.Names[index])),new XAttribute("slot",index+1),
   new XAttribute("dice",dice),new XAttribute("result",result));
  Change(()=>{if(ev.Parent==null)root.Add(ev);ev.Add(trial);});
 }
 public void Review(ChoiceScene scene,int i,int dice,Dictionary<string,int> results,Action commitTasks=null){
  if(i<0||i>=scene.Names.Length||results.Count==0)throw new InvalidDataException("선택지와 과제를 다시 확인하세요.");
  var ev=Find(scene);if(ev==null||ChoiceScene.Parse(ev).Key!=scene.Key)throw new IOException("이벤트가 변경되었습니다. 다시 확인하세요.");
  Change(()=>{
   string batch=Guid.NewGuid().ToString("N");
   foreach(var item in results)ev.Add(new XElement("try",new XAttribute("batch",batch),new XAttribute("time",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
    new XAttribute("goal",item.Key),new XAttribute("key",Recognizer.Key(scene.Names[i])),new XAttribute("slot",i+1),
    new XAttribute("dice",dice),new XAttribute("result",SafeResult(dice,item.Value))));
  },commitTasks);
 }
 public int Attempts(XElement ev,string title){
  var rows=ev.Elements("try").Where(t=>(string)t.Attribute("key")==Recognizer.Key(title));
  return rows.Count(t=>t.Attribute("batch")==null)+rows.Select(t=>(string)t.Attribute("batch")).Where(b=>b!=null).Distinct().Count();
 }
 public void Edit(XElement row,int dice,int result){
  if(row==null||row.Parent==null||row.Parent.Parent!=root)throw new InvalidDataException("기록을 다시 선택하세요.");
  int safe=SafeResult(dice,result);
  Change(()=>{row.SetAttributeValue("dice",dice);row.SetAttributeValue("result",safe);});
 }
 public void Remove(XElement row){
  if(row==null||row.Ancestors().LastOrDefault()!=root)throw new InvalidDataException("기록을 다시 선택하세요.");
  Change(()=>row.Remove());
 }
 public void Reset(){Change(()=>root.RemoveNodes());}
 public Action RenameGoal(string[] row,string name){
  if(!Goal.Local(row))return ()=>{};
  if(Error!="")throw new InvalidDataException(Error);
  var affected=Events.Where(e=>(string)e.Attribute("chaos")==row[1]&&(string)e.Attribute("room")==row[2])
    .SelectMany(e=>e.Elements("try")).Where(t=>(string)t.Attribute("goal")==row[3]).ToList();
  if(affected.Count==0)return ()=>{};
  Action<string> set=n=>Change(()=>affected.ForEach(t=>t.SetAttributeValue("goal",n)));
  set(name);return ()=>set(row[3]);
 }
 public string[] Labels(ChoiceScene scene,string goal){
  var ev=Find(scene);
  string[] labels=scene.Names.Select(n=>{
   if(ev==null)return "미시도";
   var attempts=ev.Elements("try").Where(a=>(string)a.Attribute("goal")==goal&&(string)a.Attribute("key")==Recognizer.Key(n)).ToList();
   if(attempts.Any(a=>(int)a.Attribute("result")==2))return attempts.Any(a=>(int)a.Attribute("result")==1)?"충돌 확인":"달성 경로";
   if(attempts.Any(a=>SafeResult((int)a.Attribute("dice"),(int)a.Attribute("result"))==1))return "해당 없음";
   if(attempts.Count==0)return "미시도";
   return (int)attempts.Last().Attribute("dice")==2?"실패·재시도":"보류";
  }).ToArray();
  if(labels.Count(s=>s=="해당 없음")==labels.Length-1&&!labels.Contains("달성 경로")&&!labels.Contains("충돌 확인")){
   int i=Array.FindIndex(labels,s=>s!="해당 없음");labels[i]="유일 후보";
  }
  return labels;
 }
}

partial class TaskPanel {
 public ChoiceLog Log;
 string message="";
 public string[] Targets{get{return Items.Where(a=>!a.Done).Select(a=>a.Name).ToArray();}}
 public bool WithMenu{get{return Log!=null&&Visit.Scene!=null&&Visit.Scene.Room==Visit.Name&&Visit.Scene.Chaos==Chaos&&Items.Any(a=>!a.Done);}}
 public string TargetGoal{
  get{
   var t=Targets;
   if(!t.Contains(Visit.GoalName)){Visit.GoalName=t.FirstOrDefault()??"";Visit.Picking=-1;}
   return Visit.GoalName;
  }
 }
 void MenuAction(string id){
  if(!WithMenu)return;
  if(Reviewing){ReviewAction(id);return;}
  string goal=TargetGoal;
  var s=Visit.Scene;
  message="";
  if(id=="goal"){
   var t=Targets;Visit.GoalName=t[(Array.IndexOf(t,goal)+1)%t.Length];Visit.Picking=-1;return;
  }
  if(id=="cancel"){Visit.Picking=-1;return;}
  if(id.StartsWith("opt")){
   int slot=Int32.Parse(id.Substring(3));
   if(slot<0||slot>=s.Names.Length)return;
   Visit.Picking=slot;Visit.Roll=s.Dice(slot)?3:0;return;
  }
  int i=Visit.Picking;if(i<0||i>=s.Names.Length)return;
  if(id=="roll"){
   Visit.Roll=ChoiceLog.NextDice(Visit.Roll);
   return;
  }
  if(id!="miss"&&id!="defer"&&id!="win")return;
  if(id=="miss"&&Visit.Roll==2){message="실패 시 재시도";return;}
  try{
   Log.Record(s,goal,i,Visit.Roll,id=="win"?2:id=="miss"?1:0);
   Visit.Picking=-1;
  }catch(Exception){message="기록 실패 · 파일 확인";return;}
 }
 void DrawMenu(Graphics g,Rectangle r,Font font){
  if(Reviewing){DrawReview(g,r,font);return;}
  var s=Visit.Scene;string goal=TargetGoal;
  var gold=Palette.A04.C("wait");var gray=Palette.A04.C("text");
  var mint=Palette.A04.C("done");var red=Palette.A04.C("no");
  var back=Palette.A04.C("bg");
  int left=r.Left+5,right=r.Right-5;
  Action<string,string,int,Color,bool> box=(id,label,width,color,locked)=>{
   var rect=new Rectangle(left,r.Bottom-unit-3,width-Palette.A04.I("gap"),unit-Palette.A04.I("gap"));
   using(var fill=new SolidBrush(locked?Palette.A03.Fill(Palette.A04.C("idle"),"lockedTransparency"):Palette.A04.Fill(id==""?Palette.A04.C("idle"):back)))OverlayInk.Fill(g,fill,rect);
   if(id!=""){
    using(var edge=new Pen(Palette.A03.C("edge")))g.DrawRectangle(edge,rect.X,rect.Y,rect.Width-1,rect.Height-1);
    buttons[rect]="menu:"+id;
   }
   if(locked)LockedLabel(g,rect,font,label);else LabelAt(g,label,font,rect,color,true);
   left+=width;
  };
  int n=Visit.Picking;
  if(n<0){
   var labels=Log.Labels(s,goal);
   bool multiple=Targets.Length>1;
   int first=(right-left)*(multiple?27:22)/100;
   box(multiple?"goal":"",(multiple?"목표 변경 › ":"목표  ")+goal,first,mint,false);
   for(int j=0;j<s.Names.Length;j++){
    var label=labels[j];
    Color color=label=="해당 없음"?red:label=="유일 후보"?gold:label.StartsWith("달성")?mint:gray;
    box("opt"+j,(j+1)+"번 "+label+" · "+s.Label(j),(right-left)/(s.Names.Length-j),color,false);
   }
  }else{
   int w=right-left;bool blocked=Visit.Roll==2;
   box("cancel",message!=""?message:"‹ "+(n+1)+"번 · "+goal,w*30/100,gray,false);
   box("roll","주사위 "+ChoiceLog.DiceLabels[Visit.Roll]+" ›",w*23/100,gold,false);
   box(blocked?"":"miss",blocked?"제외 불가":"해당 없음",w*17/100,blocked?gray:red,blocked);
   box("win","경로 기록",w*17/100,mint,false);
   box("defer","보류",right-left,gray,false);
  }
 }
}

partial class Guide {
 readonly CheckBox collectChoices=Option("선택지 기록");
 ChoiceLog choiceLog;
 string[] choiceTitles;
 static void CheckChoiceSave(string folder){
  var dir=Directory.CreateDirectory(Path.Combine(folder,"review-"+Guid.NewGuid().ToString("N")));
  var log=new ChoiceLog(dir.FullName);
  var scene=new ChoiceScene{Chaos="테스트",Room="구역",Story="저장 검사",
   Names=new[]{"선택 하나","선택 둘"},Effects=new[]{"효과 하나","효과 둘"}};
  log.Arrive(scene);
  var results=new Dictionary<string,int>{{"과제",2},{"다른 과제",1}};
  bool failed=false;
  try{log.Review(scene,1,0,results,()=>{throw new IOException();});}
  catch(IOException){failed=true;}
  Assert(failed&&log.Error==""&&log.Recent().Count==0&&new ChoiceLog(dir.FullName).Recent().Count==0,"선택지 저장 취소");
  log.Review(scene,1,0,results);
  var saved=new ChoiceLog(dir.FullName);
  Assert(saved.Recent().Count==1&&saved.Attempts(saved.Find(scene),scene.Names[1])==1,"선택지 재시도 중복 방지");
 }
 void LoadChoiceLog(){
  choiceLog=new ChoiceLog(season.Dir,season);
  choiceLog.SyncReferences();
  if(choiceLog.Error!="")startupNote=choiceLog.Error;
 }
 void CaptureMenu(string region,string scope,List<Line> text,Size size){
  Visit visit=hold.Checked?inbox.Current:panel.Visit;
  if(visit==null||visit.Closed&&(!hold.Checked||visit.Scene==null)||visit.Name==""||visit.AtMap||visit.Picking>=0||choiceTitles==null)return;
  string chaosName=hold.Checked?visit.Scope:panel.Chaos;
  if(region!=""&&(region!=visit.Name||scope!=chaosName))return;
  var scan=visit.Scan;
  var raw=ChoiceScene.From(chaosName,visit.Name,text,size,choiceTitles,choiceKeys);
  if(!MenuScan.Readable(raw)){scan.Reject();return;}
  try{
   // Vote on the saved titles, in screen order. OCR spelling variations
   // must not turn a settled selection into a different event.
   var scene=choiceLog.Resolve(raw);
   if(scene==null){scan.Changed=true;scan.Reject();return;}
   if(!scan.Accept(scene))return;
   if(visit.Scene!=null&&scan.Stable==scene.Sequence&&visit.Scene.Id==scene.Id)return;
   scan.Failures=0;
   if(visit.Scene!=null&&visit.Scene.Id==scene.Id){
    if(!visit.Review.Manual){
     scene.NewEvent=visit.Scene.NewEvent;
     if(visit.Scene.Sequence!=scene.Sequence)visit.Review=new ChoiceReview();
     visit.Scene=scene;
    }
    scan.Confirm(scene.Sequence);return;
   }
   choiceLog.Arrive(scene);
   if(visit.Scene!=null){
    if(hold.Checked){
     visit=inbox.Advance();BindHead();
    }else{
     visit.Touched.Clear();visit.ClearSuggestions();visit.OpenedManually=visit.Ask=false;visit.ClearMenu();panel.ResetView();
    }
   }
   visit.Scene=scene;visit.Picking=-1;visit.Review=new ChoiceReview();
   visit.Scan.Confirm(scene.Sequence);
  }catch(Exception){choiceLog.Error="선택지 기록 저장 실패 · 시즌 폴더를 확인하세요.";panel.Notice=choiceLog.Error;}
 }
 void ShowChoices(){
  if(choiceLog.Error!="")throw new IOException(choiceLog.Error);
  using(var f=new Form{Text=active+"  ·  선택지 기록",StartPosition=FormStartPosition.CenterParent,Font=uiFont,ShowInTaskbar=false,MinimizeBox=false,Padding=new Padding(Px(10)),BackColor=Light}){
   var screen=Screen.FromControl(this).WorkingArea;
   f.Size=new Size(Math.Min(screen.Width-20,Px(1060)),Math.Min(screen.Height-30,Px(680)));
   var query=new TextBox{Width=Px(305),BorderStyle=BorderStyle.FixedSingle};
   var events=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
   var text=Info();text.Height=Px(128);
   var historyList=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
   var goals=Combo(new string[0],Px(260),-1);var choices=Combo(new string[0],Px(375),-1);
   var dice=Combo(ChoiceLog.DiceLabels,Px(140),0);var result=Combo(ChoiceLog.Outcomes,Px(147),0);
   var note=L("방문은 새 버전에서 확인한 횟수입니다. 같은 선택에서 여러 업적을 검토해도 시도는 한 번으로 셉니다.",Px(960));
   XElement ev=null;ChoiceScene scene=null;
   var items=new List<XElement>();var attempts=new List<XElement>();
   Action refresh=()=>{
    if(ev==null)return;
    text.Text=choiceLog.Caption(scene)+"\r\n"+scene.Story+"\r\n"+String.Join("\r\n",scene.Names.Select((n,i)=>(i+1)+"번   "+n+(scene.Dice(i)?"  ·  주사위":"")+"    /    시도 "+choiceLog.Attempts(ev,n)+"회"));
    attempts=ev.Elements("try").Reverse().ToList();historyList.Items.Clear();
    foreach(var row in attempts){
     int idx=Array.FindIndex(scene.Names,a=>Recognizer.Key(a)==(string)row.Attribute("key"));
     historyList.Items.Add((string)row.Attribute("time")+"   "+(string)row.Attribute("goal")+"   ·   "+(string)row.Attribute("slot")+"번 "+scene.Names[idx]+"   ·   "+ChoiceLog.DiceLabels[(int)row.Attribute("dice")]+"   ·   "+ChoiceLog.Outcomes[(int)row.Attribute("result")]);
    }
   };
   Action select=()=>{
    if(events.SelectedIndex<0)return;
    ev=items[events.SelectedIndex];scene=ChoiceScene.Parse(ev);
    goals.Items.Clear();choices.Items.Clear();
    goals.Items.AddRange(rules.Where(r=>Goal.Local(r)&&r[1]==scene.Chaos&&r[2]==scene.Room).OrderBy(r=>r[0]).Select(r=>r[3]).ToArray());
    choices.Items.AddRange(scene.Names.Select((n,i)=>(i+1)+"번  "+n).ToArray());
    if(goals.Items.Count>0)goals.SelectedIndex=0;
    choices.SelectedIndex=0;result.SelectedIndex=0;refresh();
   };
   events.SelectedIndexChanged+=delegate{select();};
   choices.SelectedIndexChanged+=delegate{if(choices.SelectedIndex>=0)dice.SelectedIndex=scene.Dice(choices.SelectedIndex)?3:0;};
   historyList.SelectedIndexChanged+=delegate{
    if(historyList.SelectedIndex<0)return;
    var a=attempts[historyList.SelectedIndex];goals.SelectedIndex=goals.Items.IndexOf((string)a.Attribute("goal"));
    choices.SelectedIndex=Array.FindIndex(scene.Names,n=>Recognizer.Key(n)==(string)a.Attribute("key"));
    dice.SelectedIndex=(int)a.Attribute("dice");result.SelectedIndex=(int)a.Attribute("result");
   };
   Action reload=()=>{
    string find=SearchText(query.Text);
    var keep=ev;
    items=choiceLog.Events.Reverse().Where(e=>find==""||SearchText(String.Join(" ",new[]{EventName(e),(string)e.Attribute("chaos"),(string)e.Attribute("story"),String.Join(" ",e.Elements("option").Select(x=>(string)x.Attribute("title"))),String.Join(" ",e.Elements("try").Select(x=>(string)x.Attribute("goal")))})).Contains(find)).ToList();
    events.Items.Clear();historyList.Items.Clear();
    ev=null;scene=null;goals.Items.Clear();choices.Items.Clear();
    foreach(var e in items)events.Items.Add((string)e.Attribute("chaos")+"  /  "+EventName(e));
    if(items.Count>0)events.SelectedIndex=Math.Max(0,items.IndexOf(keep));
    else if(find!="")text.Text="일치하는 이벤트가 없습니다.";
    else text.Text="실시간 인식 중 미확인 구역에서 본문과 선택지가 함께 읽히면 여기에 저장됩니다.\r\n게임에서 고른 번호와 과제별 결과를 상단에서 확인하세요.";
   };
   Action<bool> save=edit=>{
    if(ev==null||choices.SelectedIndex<0||goals.SelectedIndex<0)throw new InvalidOperationException("장면과 목표, 선택지를 확인하세요.");
    int i=choices.SelectedIndex,d=dice.SelectedIndex,o=result.SelectedIndex;
    if(o==1&&d==2)throw new InvalidOperationException("주사위 실패는 ‘판단 보류’로 기록하세요.");
    if(edit){
     if(historyList.SelectedIndex<0)throw new InvalidOperationException("수정할 기록을 선택하세요.");
     var a=attempts[historyList.SelectedIndex];
     if((string)a.Attribute("goal")!=goals.Text||(string)a.Attribute("key")!=Recognizer.Key(scene.Names[i]))throw new InvalidOperationException("다른 목표나 선택지는 기존 기록을 삭제하고 추가해 주세요.");
     choiceLog.Edit(a,d,o);
    }else choiceLog.Record(scene,goals.Text,i,d,o);
    refresh();note.Text="선택지 기록 저장 완료  ·  도전과제 완료 기록은 유지됩니다.";
   };
   var actions=Bar(B("기록 추가",()=>save(false),true),B("결과 수정",()=>save(true)),B("기록 삭제",()=>{
    if(historyList.SelectedIndex>=0&&Ask("선택한 시도 한 건을 삭제할까요?")){choiceLog.Remove(attempts[historyList.SelectedIndex]);refresh();}
   }),B("장면 삭제",()=>{if(ev!=null&&Ask("이 장면의 본문, 선택지와 시도 기록을 삭제할까요?")){choiceLog.Remove(ev);reload();}}),
    B("시즌 기록 초기화",()=>{if(Ask(active+"의 선택지 기록을 모두 지울까요? 도전과제 완료 내역은 유지됩니다.")){choiceLog.Reset();reload();}}));
   var bodyPanel=new Panel{Dock=DockStyle.Fill,Height=Px(155)};bodyPanel.Controls.Add(text);
   var eventPanel=new Panel{Dock=DockStyle.Fill,Height=Px(38)};eventPanel.Controls.Add(events);
   query.TextChanged+=delegate{reload();};
   var tools=Bar(L("검색",Px(50)),query,B("이벤트 수정",()=>ManageEvent(ev,0,reload)),B("통합",()=>ManageEvent(ev,1,reload)),B("분리",()=>ManageEvent(ev,2,reload)));
   f.Controls.Add(Rows(3,tools,eventPanel,bodyPanel,historyList,Bar(L("목표",Px(56)),goals,L("선택지",Px(80)),choices),Bar(L("주사위",Px(80)),dice,L("결과",Px(62)),result),actions,Bar(note)));
   reload();f.ShowDialog(this);
  }
 }
}

// Recognition only prepares the current visit. No outcomes are written on transition.
sealed class ChoiceReview {
 public bool Left,Manual,Paused,Continued,ChoosingAgain;
 public bool Ready{get{return Left||Continued;}}
 public int Index=-1,Dice;
 public bool DiceManual{get;private set;}
 public bool DiceAutomatic{get;private set;}
 int vote;
 DateTime lastVote,lastPanel;
 public int PickRevision{get;private set;}
 void ResetRoll(){
  PickRevision++;vote=0;lastVote=lastPanel=DateTime.MinValue;
  Dice=0;DiceManual=DiceAutomatic=false;
 }
 internal bool MonitorRoll{get{return Index>=0&&Dice==3&&!DiceManual&&!Ready&&!ChoosingAgain;}}
 internal bool RecentPanel(DateTime now){
  return MonitorRoll&&now>=lastPanel&&(now-lastPanel).TotalSeconds<2;
 }
 internal void ReadRoll(int revision,DateTime at,bool panel,int result){
  if(revision!=PickRevision||!MonitorRoll||at<Stamp||at<=lastVote)return;
  if(panel)lastPanel=at;
  if(!RecentPanel(at)||result<1||result>2){vote=0;return;}
  if(vote==result&&(at-lastVote).TotalMilliseconds<=1300){
   Dice=result;DiceAutomatic=true;
   if(Dice==2)Miss.Clear();
  }
  vote=result;lastVote=at;
 }
 internal void ChooseRoll(int result){
  if(Index<0||result<1||result>3)return;
  ResetRoll();Dice=result;Manual=DiceManual=true;
  if(Dice==2)Miss.Clear();
 }
 public DateTime Stamp;
 public readonly HashSet<string> Miss=new HashSet<string>();
 public void Sample(ChoiceScene scene,int index,int count,DateTime time){
  if(Ready||Manual||time<Stamp||scene==null||count==0)return;
  Stamp=time;
  if(count!=scene.Names.Length||index>=count)index=-1;
  if(Index!=index)Set(scene,index,false);
 }
 public void Set(ChoiceScene scene,int index,bool manual){
  ResetRoll();ChoosingAgain=false;Manual=manual;Index=index;Dice=index>=0&&scene.Dice(index)?3:0;
  Miss.Clear();
 }
 public void Invalidate(){
  if(!Ready&&!Manual&&!Paused){ResetRoll();Index=-1;Miss.Clear();}
 }
}
partial class TaskPanel {
 public bool AutoNotice;
 public bool Reviewing{get{return WithMenu&&Prompt;}}
 public bool ChoosingAgain{get{return Reviewing&&Visit.Review.ChoosingAgain;}}
 public bool NeedsChoiceCheck{
  get{
   var d=Visit.Review;var scan=Visit.Scan;
   // Only carry a confirmed slot past a transient OCR dropout at the end.
   return scan.Unsure&&!((d.Ready||Visit.Suggested.Count>0)&&d.Index>=0&&scan.Stable!=""&&!scan.Changed);
  }
 }
 public bool HasPick{get{return Reviewing&&Visit.Review.Index>=0&&(!NeedsChoiceCheck||Visit.Review.Manual);}}
 public bool Excluded(string goal){
  var d=Visit.Review;
  if(!HasPick||Selected.Contains(goal)||d.Dice==2)return false;
  if(Visit.Touched.Contains(goal))return d.Miss.Contains(goal);
  return d.Dice!=3&&d.Ready&&AutoNotice&&!NeedsChoiceCheck&&!Visit.Suggested.Contains(goal)&&!Log.Labels(Visit.Scene,goal).Contains("충돌 확인");
 }
 public bool Awaiting(string name){
  return HasPick&&AutoNotice&&!Visit.Review.Ready&&Visit.Review.Dice<2&&!NeedsChoiceCheck&&
    !Selected.Contains(name)&&!Visit.Touched.Contains(name)&&!Log.Labels(Visit.Scene,name).Contains("충돌 확인");
 }
 public void Decide(string name,int value){
  if(!Reviewing||!Asking||!Targets.Contains(name))return;
  var d=Visit.Review;
  if(value==1&&(!HasPick||d.Dice==2))return;
  Visit.OverrideSuggestion(name);
  if(value==2)Selected.Add(name);else Selected.Remove(name);
  if(value==1)d.Miss.Add(name);else d.Miss.Remove(name);
 }
 void ReviewAction(string id){
  var d=Visit.Review;
  int i;
  if(id.StartsWith("opt")&&Int32.TryParse(id.Substring(3),out i)&&i>=0&&i<Visit.Scene.Names.Length){
   d.Set(Visit.Scene,i,true);Visit.Scan.Unsure=false;Visit.Ask=true;ApplySuggestions();return;
  }
  if(id=="back"&&Asking){
   // A pending save belongs to the previous draft, even if the same slot is picked again.
   Visit.Review=new ChoiceReview{ChoosingAgain=true,Manual=true,Paused=true,Left=d.Left,Continued=d.Continued};
   Visit.Touched.Clear();
   ResetView(); // Reapply real completion notices from Visit.Suggested on the new pick.
   return;
  }
  if(HasPick&&Asking&&(id=="success"||id=="failure"||id=="pending")){
   d.ChooseRoll(id=="success"?1:id=="failure"?2:3);return;
  }
  if(id.StartsWith("yes:"))Decide(id.Substring(4),2);
  if(id.StartsWith("no:"))Decide(id.Substring(3),1);
  if(id.StartsWith("wait:"))Decide(id.Substring(5),0);
 }
 void ReviewButton(Graphics g,Rectangle r,Font font,string label,string id,Color color,bool lit,bool choice=false){
  var s=Palette.A03;
  r.Inflate(-ReviewGap,-ReviewGap);
  bool locked=id=="";
  using(var bg=new SolidBrush(locked?s.Fill(s.C("locked"),"lockedTransparency"):s.Fill(lit?color:s.C("bg"))))OverlayInk.Fill(g,bg,r);
  if(!lit||locked)using(var edge=new Pen(locked?Color.FromArgb(100,s.C("muted")):color))
   g.DrawRectangle(edge,r.X,r.Y,r.Width-1,r.Height-1);
  if(locked){LockedLabel(g,r,font,label);return;}
  LabelAt(g,label,font,r,lit?s.C("active"):choice?Palette.A01.C("text"):color,true);
  buttons[r]="menu:"+id;
 }
 // The two, three and four button rows share the same outer edges.
 // Widths include the space on either side of the painted borders.
 int ReviewInset{get{return Math.Max(5,unit*10/46)-ReviewGap;}}
 int ReviewGap{get{return Math.Min(unit/10,Palette.A03.I("gap"));}}
 int ReviewWidth(int width){
  return Math.Min(width*3/5,(unit*380+23)/46+2*ReviewGap);
 }
 Rectangle ReviewBox(Rectangle row,int width,int start,int end){
  int left=row.Right-ReviewInset-width;
  int x=left+width*start/384;
  return new Rectangle(x,row.Top,left+width*end/384-x,unit);
 }
 int ReviewRow(Graphics g,Rectangle r,Font font,string name){
  var d=Visit.Review;
  var gray=Palette.A04.C("text");var red=Palette.A03.C("no");
  var gold=Palette.A03.C("wait");var mint=Palette.A03.C("done");
  int width=Math.Min(r.Width*42/100,unit*11),x=r.Right-width;
  if(!Asking){
   var labels=Log.Labels(Visit.Scene,name);
   // History is a readout. Only the separate choice row accepts input.
   int step=width/Math.Max(1,labels.Length);
   for(int i=0;i<labels.Length;i++){
    string s=labels[i];Color color=s=="해당 없음"?red:s=="유일 후보"?gold:s=="달성 경로"?mint:gray;
    string shortText=s=="해당 없음"?"제외":s=="유일 후보"?"후보":s=="실패·재시도"?"재시도":s=="달성 경로"?"달성":s;
    int left=x+i*step;
    if(i>0)Rule(g,left,r.Top+unit/4,left,r.Bottom-unit/4);
    LabelAt(g,(i+1)+" "+shortText,font,new Rectangle(left+1,r.Top,step-2,unit),color,true);
   }
  }else{
   bool yes=Selected.Contains(name),no=Excluded(name),allow=HasPick&&d.Dice!=2;
   r.Inflate(4,0); // The task text row is inset by four pixels on each side.
   width=ReviewWidth(r.Width);
   ReviewButton(g,ReviewBox(r,width,0,111),font,"완료","yes:"+name,mint,yes);
   ReviewButton(g,ReviewBox(r,width,111,273),font,"해당 없음",allow?"no:"+name:"",allow?red:Palette.A03.C("muted"),no);
   ReviewButton(g,ReviewBox(r,width,273,384),font,"보류","wait:"+name,gold,!yes&&!no&&!Awaiting(name));
  }
  return width+3;
 }
 void DrawReview(Graphics g,Rectangle r,Font font){
  var d=Visit.Review;var s=Visit.Scene;
  var gray=Palette.A03.C("edge");var gold=Palette.A03.C("wait");
  int inset=Math.Max(6,unit/5);
  int y=r.Bottom-unit-4,x=r.Left+inset,w=r.Width-2*inset;
  if(!Asking||!HasPick){
   if(Asking){
    // Keep Back in the same corner when the number still needs confirmation.
    int back=Math.Min(w*23/100,unit*6);
    ReviewButton(g,new Rectangle(x+w-back,y,back,unit),font,"뒤로가기","back",gray,false,true);
    w-=back;
   }
   int n=s.Names.Length;
   for(int j=0;j<n;j++)ReviewButton(g,new Rectangle(x+j*w/n,y,w/n,unit),font,
    (j+1)+"번  "+s.Label(j),"opt"+j,j==d.Index?gold:gray,j==d.Index,true);
   return;
  }
  int width=ReviewWidth(r.Width);
  var row=new Rectangle(r.X,y,r.Width,unit);
  int labelX=r.Left+unit*2/3;
  LabelAt(g,"선택 "+(d.Index+1)+"번  ·  "+s.Label(d.Index),font,
   new Rectangle(labelX,y,Math.Max(1,r.Right-ReviewInset-width-labelX-unit/3),unit),Palette.A01.C("text"),false);
  ReviewButton(g,ReviewBox(row,width,0,139),font,"주사위 성공","success",Palette.A03.C("done"),d.Dice==1);
  ReviewButton(g,ReviewBox(row,width,139,206),font,"실패","failure",Palette.A03.C("no"),d.Dice==2);
  ReviewButton(g,ReviewBox(row,width,206,273),font,"대기","pending",gold,d.Dice==3);
  ReviewButton(g,ReviewBox(row,width,273,384),font,"뒤로가기","back",gray,false,true);
 }
}

// Votes are taken only from separate settled frames. A cached OCR result never votes.
sealed class MenuScan {
 public string Candidate="";
 public int Hits,Failures;
 public bool Unsure;
 public string Stable="";
 // A fading card is not a different menu. A competing set or order of
 // titles must be resolved before any automatic negative can be recorded.
 public bool Changed;
 public void Confirm(string sig){first=null;Stable=Candidate=sig;Hits=3;Failures=0;Unsure=Changed=false;}
 ChoiceScene first;
 public void Reject(){first=null;Candidate="";Hits=0;Unsure=true;Failures=Math.Min(8,Failures+1);}
 public void Moving(){
  if(Stable==""||Unsure||++Failures>=3)Reject();
 }
 public static bool Readable(ChoiceScene read){
  return !(read==null||read.Names.Any(n=>n.Length>96||System.Text.RegularExpressions.Regex.IsMatch(Recognizer.Key(n),@"^(시무작위|주사위굴림|성공시|실패시|크레딧\d|체력\d|획득아군|무작위카드\d)")));
 }
 public bool Accept(ChoiceScene read){
  if(!Readable(read)){Reject();return false;}
  string sig=read.Sequence;
  // Before a new event is stored, compare every read with the first,
  // never with the previous approximation. This prevents cumulative drift.
  if(read.Id==""&&first!=null&&Candidate==first.Sequence&&first.Names.Length==read.Names.Length&&
     sig!=Candidate&&ChoiceLog.SameNewMenu(first,read))sig=Candidate;
  if(Stable==sig){Confirm(sig);return true;}
  if(Stable!="")Changed=true;
  if(Candidate!=sig){if(Hits>0)Failures=Math.Min(8,Failures+1);Candidate=sig;first=read.Id==""?read:null;Hits=0;}
  Hits=Math.Min(3,Hits+1);
  Unsure=Hits<3;
  return !Unsure;
 }
}
sealed partial class ChoiceLog {
 static readonly int[][] permutations={new[]{0,1},new[]{1,0},new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
 static int Distance(string a,string b){
  a=Recognizer.Key(a);b=Recognizer.Key(b);
  if(a.Length==0||b.Length==0||Math.Max(a.Length,b.Length)>512)return Int32.MaxValue;
  if(a==b)return 0;
  int[] row=Enumerable.Range(0,b.Length+1).ToArray();
  for(int i=1;i<=a.Length;i++){
   int diag=row[0];row[0]=i;
   for(int j=1;j<=b.Length;j++){
    int last=row[j];row[j]=Math.Min(1+Math.Min(row[j-1],last),diag+(a[i-1]==b[j-1]?0:1));diag=last;
   }
  }
  return row[b.Length];
 }
 static double Similarity(string a,string b){
  int distance=Distance(a,b);
  if(distance==Int32.MaxValue)return 0;
  return 1.0-(double)distance/Math.Max(Recognizer.Key(a).Length,Recognizer.Key(b).Length);
 }
 // Two edits total, not two edits per option. Short lookalike titles
 // and uncertain assignments must not inherit another option's history.
 static bool NearTitles(ChoiceScene a,ChoiceScene b,int[] map,double[] scores){
  int edits=0;
  for(int i=0;i<map.Length;i++){
   if(scores[i]==1)continue;
   int j=map[i];
   if(scores[i]<.70||b.Names.Where((n,k)=>k!=j).Any(n=>Similarity(a.Names[i],n)>=scores[i])||
      a.Names.Where((n,k)=>k!=i).Any(n=>Similarity(b.Names[j],n)>=scores[i]))return false;
   int change=Distance(a.Names[i],b.Names[j]);
   if(change>2-edits)return false;
   edits+=change;
  }
  return edits>0&&Similarity(a.Story,b.Story)>=.90;
 }
 // Recover one damaged caption only when the story and distinct effects agree.
 // Map by effect, never by slot. A contradictory title or incomplete evidence
 // leaves the menu unresolved instead of writing a duplicate event.
 static int[] EffectMap(ChoiceScene a,ChoiceScene b,ref bool uncertain){
  if(a.Effects==null||b.Effects==null||a.Effects.Length!=a.Names.Length||b.Effects.Length!=b.Names.Length)return null;
  bool missing=Recognizer.Key(a.Story??"").Length<12||Recognizer.Key(b.Story??"").Length<12;
  if(!missing&&Similarity(a.Story,b.Story)<.94)return null;
  var read=a.Effects.Select(v=>Recognizer.Key(v??"")).ToArray();
  var saved=b.Effects.Select(v=>Recognizer.Key(v??"")).ToArray();
  int[] map=read.Select(v=>v.Length<4?-1:Array.IndexOf(saved,v)).ToArray();
  int n=map.Length;
  if(map.Count(j=>j>=0)<n-1)return null;
  if(missing||map.Contains(-1)||map.Distinct().Count()!=n){
   if(a.Names.Count(x=>b.Names.Any(y=>Similarity(x,y)>=.70))>=n-1)uncertain=true;
   return null;
  }
  int damaged=0;
  for(int i=0;i<n;i++){
   int j=map[i];double score=Similarity(a.Names[i],b.Names[j]);
   if(score<.25||b.Names.Where((v,k)=>k!=j).Any(v=>Similarity(a.Names[i],v)>=Math.Max(.70,score))||
      a.Names.Where((v,k)=>k!=i).Any(v=>Similarity(b.Names[j],v)>=Math.Max(.70,score))){
    uncertain=true;return null;
   }
   if(score<.70||Distance(a.Names[i],b.Names[j])>2)damaged++;
  }
  if(damaged>1){uncertain=true;return null;}
  return map;
 }
 public static bool SameNewMenu(ChoiceScene a,ChoiceScene b){
  if(a.Chaos!=b.Chaos||a.Room!=b.Room||a.Names.Length!=b.Names.Length)return false;
  double[] scores;var map=MapTitles(a.Names,b.Names,out scores);
  if(!NearTitles(a,b,map,scores)){
   bool uncertain=false;map=EffectMap(a,b,ref uncertain);
  }
  return map!=null&&!map.Where((j,i)=>i!=j).Any();
 }
 public static int[] MapTitles(string[] read,string[] saved,out double[] scores){
  double[,] table=new double[read.Length,saved.Length];
  for(int i=0;i<read.Length;i++)for(int j=0;j<saved.Length;j++)table[i,j]=Similarity(read[i],saved[j]);
  double best=-1;int[] map=null;scores=null;
  foreach(var p in permutations.Where(m=>m.Length==read.Length)){
   var trial=p.Select((j,i)=>table[i,j]).ToArray();
   if(trial.Sum()>best){best=trial.Sum();scores=trial;map=p;}
  }
  return map;
 }
 public IEnumerable<XElement> Room(ChoiceScene s){
  return Events.Where(e=>(string)e.Attribute("room")==s.Room&&(string)e.Attribute("chaos")==s.Chaos);
 }
 // Match in screen order but use the saved title in each slot when updating a goal.
 public ChoiceScene Resolve(ChoiceScene input){
  var matches=new List<ChoiceScene>();bool uncertain=false;
  foreach(var ev in Room(input)){
   var s=ChoiceScene.Parse(ev);
   if(s.Names.Length!=input.Names.Length)continue;
   double[] scores;var map=MapTitles(input.Names,s.Names,out scores);
   bool exact=scores.All(n=>n==1);
   if(!exact&&!NearTitles(input,s,map,scores))map=EffectMap(input,s,ref uncertain);
   if(map==null){
    // Similar text without corroborating story or a unique mapping:
    // don't fork a duplicate or attach results to the wrong event.
    if(scores.Min()>=.70||scores.Count(n=>n==1)>=scores.Length-1&&scores.Min()>=.45&&Similarity(input.Story,s.Story)>=.90)uncertain=true;
    continue;
   }
   var resolved=new ChoiceScene{Id=s.Id,Chaos=s.Chaos,Room=s.Room,Story=s.Story,Alias=s.Alias,
    Names=map.Select(j=>s.Names[j]).ToArray(),ScreenNames=map.Select((j,i)=>Similarity(input.Names[i],s.Names[j])<.70?s.Names[j]:input.Names[i]).ToArray(),Effects=input.Effects.ToArray()};
   if(exact)matches.Insert(0,resolved);else matches.Add(resolved);
  }
  var perfect=matches.Where(m=>m.Key==input.Key).ToList();
  if(perfect.Count>0)return perfect.Count==1?perfect[0]:null;
  if(matches.Count==1&&!uncertain)return matches[0];
  if(matches.Count>0||uncertain)return null;
  return input;
 }
 public void Arrive(ChoiceScene s){
  var ev=Find(s);bool fresh=ev==null;
  if(fresh)ev=s.Xml();
  Change(()=>{
   if(fresh)root.Add(ev);
   ev.SetAttributeValue("visits",checked(((int?)ev.Attribute("visits")??0)+1));
  });
  s.Id=(string)ev.Attribute("id");s.NewEvent=fresh;
 }
 public static int Visits(XElement ev){
  return ((int?)ev.Attribute("visits")??0)+ev.Elements("part").Sum(p=>(int?)p.Attribute("visits")??0);
 }
 public string Caption(ChoiceScene scene){
  var all=Room(scene).ToList();var ev=Find(scene);
  if(ev==null)return "이벤트 확인 필요";
  return (scene.NewEvent?"신규 이벤트 ":"이벤트 ")+(all.IndexOf(ev)+1)+"/"+all.Count+" · 방문 "+Visits(ev)+"회"+(scene.Alias==""?"":" · "+scene.Alias);
 }
 public void UpdateEvent(XElement ev,string alias,string story,string[] names){
  if(ev==null||ev.Parent!=root)throw new InvalidDataException("이벤트를 다시 선택하세요.");
  var corrected=CorrectOptions(ev,names);
  corrected.SetAttributeValue("label",alias.Trim());corrected.SetAttributeValue("story",story.Trim());
  Change(()=>{ev.ReplaceAttributes(corrected.Attributes());ev.ReplaceNodes(corrected.Nodes());});
 }
 XElement CorrectOptions(XElement ev,string[] names){
  var s=ChoiceScene.Parse(ev);
  if(names.Length!=s.Names.Length||names.Any(n=>Recognizer.Key(n).Length<2||n.Length>96)||names.Select(Recognizer.Key).Distinct().Count()!=names.Length)throw new InvalidDataException("선택지마다 서로 다른 제목을 두 글자 이상 입력하세요.");
  var old=s.Names;s.Names=names;
  if(Room(s).Any(e=>e!=ev&&ChoiceScene.Parse(e).Key==s.Key))throw new InvalidDataException("같은 선택지의 이벤트가 있습니다. 통합을 이용하세요.");
  var keys=old.Select(Recognizer.Key).ToArray();
  var copy=new XElement(ev);
  foreach(var row in copy.Elements("try")){
   int j=Array.IndexOf(keys,(string)row.Attribute("key"));row.SetAttributeValue("key",Recognizer.Key(names[j]));
  }
  int i=0;foreach(var o in copy.Elements("option")){
   if(old[i]!=names[i])o.SetAttributeValue("title",names[i].Trim());
   i++;
  }
  return copy;
 }
}

sealed partial class ChoiceLog {
 // Each merged group retains its source options and visit counter, even after a rename.
 public string Combine(XElement dest,XElement source,int[] map,bool commit){
  if(source==null||dest==null||source.Parent!=root||dest.Parent!=root||dest==source)throw new InvalidDataException("서로 다른 두 이벤트를 고르세요.");
  var a=ChoiceScene.Parse(dest);var b=ChoiceScene.Parse(source);
  if(a.Room!=b.Room||a.Chaos!=b.Chaos||a.Names.Length!=b.Names.Length||map.Length!=b.Names.Length||
    map.Any(i=>i<0||i>=map.Length)||map.Distinct().Count()!=map.Length)throw new InvalidDataException("각 선택지를 한 번씩 연결해 주세요.");
  var keys=b.Names.Select(Recognizer.Key).ToList();
  var conflicts=new HashSet<string>();
  var moved=new List<XElement>();
  foreach(var old in source.Elements("try")){
   int from=keys.IndexOf((string)old.Attribute("key"));
   var row=new XElement(old);
   if(row.Attribute("origin")==null){row.SetAttributeValue("origin",b.Id);row.SetAttributeValue("from",from);}
   string key=Recognizer.Key(a.Names[map[from]]);
   row.SetAttributeValue("key",key);
   string goal=(string)row.Attribute("goal");int r=(int)row.Attribute("result");
   if(r!=0&&dest.Elements("try").Any(t=>(string)t.Attribute("key")==key&&(string)t.Attribute("goal")==goal&&(int)t.Attribute("result")!=0&&(int)t.Attribute("result")!=r))
    conflicts.Add(goal+" · "+a.Names[map[from]]);
   moved.Add(row);
  }
  string warning=conflicts.Count==0?"":"\r\n결과 충돌 "+conflicts.Count+"건  "+String.Join(", ",conflicts.Take(4))+"\r\n두 결과를 보존하고 ‘충돌 확인’으로 표시합니다.";
  if(commit)Change(()=>{
   dest.Add(new XElement("part",source.Attributes(),source.Elements("option")));
   foreach(var part in source.Elements("part"))dest.Add(new XElement(part));
   dest.Add(moved);source.Remove();
  });
  return warning;
 }
 public void Split(XElement ev,XElement part){
  if(ev==null||ev.Parent!=root||part==null||part.Parent!=ev||part.Name!="part")throw new InvalidDataException("분리 대상을 선택하세요.");
  var s=ChoiceScene.Parse(part);
  if(Room(s).Any(e=>ChoiceScene.Parse(e).Key==s.Key))throw new InvalidDataException("같은 선택지의 이벤트가 있습니다. 현재 이벤트 제목을 먼저 구분하세요.");
  Change(()=>{
   var fresh=new XElement("event",part.Attributes(),part.Elements("option"));
   foreach(var row in ev.Elements("try").Where(t=>(string)t.Attribute("origin")==s.Id).ToList()){
    row.SetAttributeValue("key",Recognizer.Key(s.Names[(int)row.Attribute("from")]));
    row.SetAttributeValue("from",null);row.SetAttributeValue("origin",null);
    row.Remove();fresh.Add(row);
   }
   root.Add(fresh);part.Remove();
  });
 }
}
partial class Guide {
 string EventName(XElement e){
  var scene=ChoiceScene.Parse(e);
  return scene.Room+"  /  "+(scene.Alias==""?String.Join(" · ",scene.Names):scene.Alias)+"  /  방문 "+ChoiceLog.Visits(e)+"회";
 }
 void CheckEventIdle(XElement e){
  if(inbox.Open.Concat(new[]{panel.Visit}).Any(v=>!v.Closed&&v.Scene!=null&&v.Scene.Id==(string)e.Attribute("id")))
   throw new InvalidOperationException("이 이벤트의 오버레이에서 결과를 저장하거나 건너뛴 뒤 편집해 주세요.");
 }
 void ManageEvent(XElement current,int mode,Action reload){
  if(current==null)throw new InvalidOperationException("이벤트를 선택하세요.");
  Action<XElement> verify=CheckEventIdle;
  var scene=ChoiceScene.Parse(current);
  var options=(mode==1?choiceLog.Room(scene).Where(e=>e!=current&&e.Elements("option").Count()==scene.Names.Length):current.Elements("part")).ToList();
  if(mode!=0&&options.Count==0)throw new InvalidOperationException(mode==1?"같은 구역에서 선택지 수가 같은 다른 이벤트가 없습니다.":"이 이벤트에 통합한 원본이 없습니다.");
  using(var form=new Form{Text=new[]{"이벤트 수정","중복 이벤트 통합","통합한 이벤트 분리"}[mode],StartPosition=FormStartPosition.CenterParent,Font=uiFont,ShowInTaskbar=false,MinimizeBox=false,Padding=new Padding(Px(12)),BackColor=Light}){
   var screen=Screen.FromControl(this).WorkingArea;
   form.Size=new Size(Math.Min(screen.Width-18,Px(840)),Math.Min(screen.Height-20,Px(535)));
   var fields=new List<Control>();
   var alias=new TextBox{Width=Px(440),MaxLength=36,Text=scene.Alias};
   var story=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Width=Px(590),Height=Px(92),Text=scene.Story,MaxLength=850};
   var labels=scene.Names.Select(n=>new TextBox{Text=n,Width=Px(590),MaxLength=96}).ToArray();
   var source=Combo(options.Select(EventName).ToArray(),Px(590),-1);
   var targets=scene.Names.Select(n=>Combo(scene.Names,Px(340),-1)).ToArray();
   var originals=scene.Names.Select(n=>L("",Px(325))).ToArray();
   fields.Add(Bar(L((mode==1?"유지할 이벤트   ":"현재 이벤트   ")+EventName(current),Px(745))));
   if(mode==0){
    fields.Add(Bar(L("표시 이름",Px(115)),alias));fields.Add(Bar(L("본문",Px(115)),story));
    for(int i=0;i<labels.Length;i++)fields.Add(Bar(L("선택지 "+(i+1),Px(115)),labels[i]));
   }else{
    fields.Add(Bar(L(mode==1?"합칠 이벤트":"분리할 원본",Px(120)),source));
    fields.Add(Bar(L(mode==1?"왼쪽 원본 제목과 일치하는 오른쪽 선택지를 지정하세요.":"원본의 방문 횟수와 통합 전 시도 기록을 분리합니다. 이후 기록은 현재 이벤트에 남습니다.",Px(750))));
    for(int i=0;i<labels.Length;i++)fields.Add(mode==1?Bar(originals[i],L("→",Px(36)),targets[i]):Bar(originals[i]));
    source.SelectedIndexChanged+=delegate{
     if(source.SelectedIndex<0)return;
     var other=ChoiceScene.Parse(options[source.SelectedIndex]);double[] scores;
     var map=ChoiceLog.MapTitles(other.Names,scene.Names,out scores);
     for(int i=0;i<labels.Length;i++){originals[i].Text=other.Names[i];targets[i].SelectedIndex=scores[i]>=.75?map[i]:-1;}
    };
    source.SelectedIndex=0;
   }
   var buttons=Bar(B(new[]{"저장","통합 검토","분리"}[mode],()=>{
    verify(current);
    if(mode==0)choiceLog.UpdateEvent(current,alias.Text,story.Text,labels.Select(l=>l.Text.Trim()).ToArray());
    else if(mode==1){
     var other=options[source.SelectedIndex];verify(other);var map=targets.Select(t=>t.SelectedIndex).ToArray();
     string conflict=choiceLog.Combine(current,other,map,false);
     if(!Ask("선택한 이벤트의 기록을 현재 이벤트로 합칠까요?\r\n"+String.Join("\r\n",map.Select((j,i)=>originals[i].Text+" → "+scene.Names[j]))+conflict))return;
     choiceLog.Combine(current,other,map,true);
    }else{
     if(!Ask("통합한 원본과 연결된 기록을 분리할까요?"))return;
     choiceLog.Split(current,options[source.SelectedIndex]);
    }
    reload();form.Close();
   },true),B("취소",form.Close));
   fields.Add(new Panel());fields.Add(buttons);
   var body=Rows(fields.Count-2,fields.ToArray());body.AutoScroll=true;form.Controls.Add(body);form.ShowDialog(this);
  }
 }
}

sealed partial class ChoiceLog {
 // A time stamp is not a visit identifier. Legacy and manually added rows stay separate.
 public sealed class Attempt {
  public XElement Snapshot;
  public int[] Indices;
  public string Id,Time,Title,Slot,Caption;
  public int Option;
  public XElement[] Rows;
  public override string ToString(){return Caption;}
 }
 public List<Attempt> Recent(){
  var list=new List<Attempt>();
  foreach(var ev in Events.Where(e=>e.Element("try")!=null)){
   var copy=new XElement(ev);var scene=ChoiceScene.Parse(copy);
   var rows=copy.Elements("try").ToArray();
   var groups=Enumerable.Range(0,rows.Length).GroupBy(i=>{
    string batch=(string)rows[i].Attribute("batch");
    return String.IsNullOrWhiteSpace(batch)?"single:"+i:"batch:"+batch;
   });
   foreach(var group in groups){
    var r=rows[group.First()];string key=(string)r.Attribute("key"),slot=(string)r.Attribute("slot");
    int j=Array.FindIndex(scene.Names,n=>Recognizer.Key(n)==key);
    string time=(string)r.Attribute("time")??"시각 미상";
    var a=new Attempt{Snapshot=copy,Indices=group.ToArray(),Rows=group.Select(i=>rows[i]).ToArray(),
     Id=scene.Id+":"+group.Key,Time=time,Option=j,Title=scene.Names[j],Slot=slot};
    a.Caption=time+"    "+scene.Chaos+" / "+scene.Room+(scene.Alias==""?"":" · "+scene.Alias)+"    "+slot+"번  "+a.Title+"    ("+a.Rows.Length+"개)";
    list.Add(a);
   }
  }
  list.Reverse();
  return list.OrderByDescending(a=>a.Time,StringComparer.Ordinal).ToList();
 }
 public sealed class Correction {
  public XElement Before,After;
  public string Id,Summary;
 }
 Correction lastCorrection;
 public Correction UndoChoice {
  get{
   if(lastCorrection!=null&&!Events.Any(e=>XNode.DeepEquals(e,lastCorrection.After)))lastCorrection=null;
   return lastCorrection;
  }
  private set{lastCorrection=value;}
 }
 XElement Current(XElement snapshot){
  var ev=Events.FirstOrDefault(e=>(string)e.Attribute("id")==(string)snapshot.Attribute("id"));
  if(!XNode.DeepEquals(snapshot,ev))throw new InvalidOperationException("이벤트 기록이 바뀌었습니다. 창을 다시 열고 확인하세요.");
  return ev;
 }
 public Correction Preview(Attempt a,string title,int dice,int[] results){
  var ev=Current(a.Snapshot);var scene=ChoiceScene.Parse(ev);
  if(results.Length!=a.Rows.Length||dice<0||dice>4)throw new InvalidDataException("주사위와 업적별 결과를 선택하세요.");
  if(a.Rows.Any(r=>(string)r.Attribute("key")!=Recognizer.Key(a.Title)||(string)r.Attribute("slot")!=a.Slot))
   throw new InvalidDataException("같이 저장된 선택지가 서로 다릅니다. ‘선택지 기록’에서 개별 기록을 확인하세요.");
  title=title.Trim();
  if(title!=ChoiceScene.CleanTitle(title))throw new InvalidDataException("선택지 제목 앞의 잘못된 괄호를 확인하세요.");
  var notes=new List<string>();
  XElement after;
  if(a.Title!=title){
   scene.Names[a.Option]=title;after=CorrectOptions(ev,scene.Names);
   notes.Add("선택지 제목    "+a.Title+"  →  "+title+"\r\n이 이벤트에서 같은 선택지를 고른 모든 기록에 제목을 반영합니다.");
  }else after=new XElement(ev);
  var rows=after.Elements("try").ToArray();
  for(int i=0;i<a.Rows.Length;i++){
   var row=rows[a.Indices[i]];
   int d=(int)row.Attribute("dice"),r=(int)row.Attribute("result"),next=dice==4?d:dice;
   if(d==next&&r==results[i])continue;
   string goal=(string)row.Attribute("goal");
   if(SafeResult(next,results[i])!=results[i])throw new InvalidOperationException("‘"+goal+"’은 주사위 실패 시 ‘해당 없음’으로 저장할 수 없습니다. ‘판단 보류’나 실제 주사위 상태를 선택하세요.");
   notes.Add(goal+"    "+DiceLabels[d]+" / "+Outcomes[r]+"  →  "+DiceLabels[next]+" / "+Outcomes[results[i]]);
   row.SetAttributeValue("dice",next);row.SetAttributeValue("result",results[i]);
  }
  if(notes.Count==0)throw new InvalidOperationException("수정한 내용이 없습니다.");
  return new Correction{Before=a.Snapshot,After=after,Id=a.Id,Summary=a.Caption+"\r\n\r\n"+String.Join("\r\n\r\n",notes)};
 }
 public void ApplyCorrection(Correction edit,bool undo){
  if(edit==null||undo&&edit!=UndoChoice)throw new InvalidOperationException("되돌릴 수 있는 최근 수정이 없습니다.");
  var ev=Current(undo?edit.After:edit.Before);
  var next=undo?edit.Before:edit.After;
  var scene=ChoiceScene.Parse(next);
  if(scene.Key!=ChoiceScene.Parse(ev).Key&&Room(scene).Any(e=>e!=ev&&ChoiceScene.Parse(e).Key==scene.Key))
   throw new InvalidOperationException("같은 선택지의 이벤트가 있습니다. 제목을 확인하세요.");
  Change(()=>ev.ReplaceWith(new XElement(next)));
  UndoChoice=undo?null:edit;
 }
}

partial class Guide {
 const string HistoryOnly="선택지 기록만 수정합니다. 도전과제 목록의 완료 상태는 유지됩니다.";
 Label RecordLine(string text,bool strong=false){
  return new Label{Text=text,AutoSize=true,Dock=DockStyle.Fill,UseMnemonic=false,Font=strong?bold:uiFont,
   TextAlign=ContentAlignment.MiddleLeft,Margin=Scaled(new Padding(3,4,3,4)),Padding=new Padding(0,Px(2),0,Px(2))};
 }
 bool ConfirmCorrection(Form owner,ChoiceLog.Correction change,bool undo){
  using(var f=CorrectionForm(owner,change,undo))return f.ShowDialog(owner)==DialogResult.OK;
 }
 Form CorrectionForm(Form owner,ChoiceLog.Correction change,bool undo){
  var f=new Form{Text=undo?"마지막 수정 되돌리기":"변경 전후 비교",Font=uiFont,StartPosition=FormStartPosition.CenterParent,
   ShowInTaskbar=false,MinimizeBox=false,Padding=new Padding(Px(12)),BackColor=Light,AutoScaleMode=AutoScaleMode.None};
  f.Size=new Size(Math.Min(owner.Width,Px(850)),Math.Min(owner.Height,Px(440)));
  f.MinimumSize=new Size(Math.Min(f.Width,Px(620)),Math.Min(f.Height,Px(355)));
  var info=Info();info.Text=change.Summary;
  var cancel=B("취소",()=>f.DialogResult=DialogResult.Cancel);
  var ok=B(undo?"되돌리기":"수정 저장",()=>f.DialogResult=DialogResult.OK,true);
  f.CancelButton=cancel;
  f.Controls.Add(Rows(1,RecordLine(undo?"마지막 수정을 취소하고 왼쪽 값으로 되돌립니다.":"왼쪽은 저장된 값, 오른쪽은 수정할 값입니다."),info,
   RecordLine(HistoryOnly),Bar(ok,cancel)));
  return f;
 }
 void ShowRecent(){
  if(choiceLog.Error!="")throw new IOException(choiceLog.Error);
  if(!choiceLog.Events.Any(e=>e.Element("try")!=null))throw new InvalidOperationException("이 시즌에는 저장된 선택지 기록이 없습니다.");
  using(var f=RecentForm(ConfirmCorrection))f.ShowDialog(this);
 }
 Form RecentForm(Func<Form,ChoiceLog.Correction,bool,bool> confirm){
  var log=choiceLog;var screen=Screen.FromControl(this).WorkingArea;
  var f=new Form{Text=active+"  ·  최근 선택지 기록 수정",StartPosition=FormStartPosition.CenterParent,Font=uiFont,
   ShowInTaskbar=false,MinimizeBox=false,Padding=new Padding(Px(12)),BackColor=Light,AutoScaleMode=AutoScaleMode.None};
  f.MinimumSize=new Size(Math.Min(screen.Width-20,Px(850)),Math.Min(screen.Height-25,Px(540)));
  f.Size=new Size(Math.Min(screen.Width-20,Px(1000)),Math.Min(screen.Height-25,Px(610)));
  var recent=Combo(new string[0],Px(820),-1);recent.Dock=DockStyle.Top;recent.Name="recent";
  var headingRow=RecordLine("",true);
  var slot=RecordLine("",true);slot.ForeColor=Teal;
  var titleBox=new TextBox{Name="title",Dock=DockStyle.Fill,MaxLength=96,Margin=Scaled(new Padding(4,5,3,5))};
  var dice=Combo(ChoiceLog.DiceLabels.Concat(new[]{"개별 유지"}).ToArray(),Px(155),0);dice.Name="dice";
  var note=RecordLine("");note.ForeColor=Teal;
  recent.Margin=dice.Margin=Scaled(new Padding(4,5,3,5));
  var fields=new TableLayoutPanel{ColumnCount=3,RowCount=2,Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  slot.MinimumSize=new Size(Px(120),0);
  fields.Controls.Add(slot,0,0);fields.Controls.Add(titleBox,1,0);fields.SetColumnSpan(titleBox,2);
  fields.Controls.Add(RecordLine("공통 주사위"),0,1);fields.Controls.Add(dice,1,1);
  fields.Controls.Add(RecordLine("‘개별 유지’는 기존 주사위 상태를 바꾸지 않습니다."),2,1);
  var table=new DataGridView{Name="results",Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
   AllowUserToResizeRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,
   EditMode=DataGridViewEditMode.EditOnEnter,MultiSelect=false,BackgroundColor=Color.White,GridColor=Color.Gainsboro,
   BorderStyle=BorderStyle.FixedSingle,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize};
  table.RowTemplate.MinimumHeight=Math.Max(Px(40),uiFont.Height+Px(10));
  table.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
  table.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
  table.DefaultCellStyle.Padding=Scaled(new Padding(3,3,3,3));
  table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="업적",ReadOnly=true,FillWeight=44});
  table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="저장된 주사위 / 결과",ReadOnly=true,FillWeight=31});
  var result=new DataGridViewComboBoxColumn{HeaderText="수정할 결과",FillWeight=25,FlatStyle=FlatStyle.Flat};
  result.Items.AddRange(ChoiceLog.Outcomes);table.Columns.Add(result);
  foreach(DataGridViewColumn c in table.Columns)c.SortMode=DataGridViewColumnSortMode.NotSortable;
  table.CurrentCellDirtyStateChanged+=delegate{if(table.IsCurrentCellDirty)table.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  ChoiceLog.Attempt current=null;
  bool loading=false;
  Func<int[]> results=()=>table.Rows.Cast<DataGridViewRow>().Select(r=>Array.IndexOf(ChoiceLog.Outcomes,(string)r.Cells[2].Value)).ToArray();
  Func<bool> dirty=()=>current!=null&&(current.Title!=titleBox.Text.Trim()||
   (dice.SelectedIndex!=4&&current.Rows.Any(r=>(int)r.Attribute("dice")!=dice.SelectedIndex))||
   !results().SequenceEqual(current.Rows.Select(r=>(int)r.Attribute("result"))));
  Action load=()=>{
   current=(ChoiceLog.Attempt)recent.SelectedItem;
   headingRow.Text=(string)current.Snapshot.Attribute("room")+"   ·   "+log.Caption(ChoiceScene.Parse(current.Snapshot))+"    /    최근 기록 순";
   slot.Text=current.Slot+"번 선택지";titleBox.Text=current.Title;
   int first=(int)current.Rows[0].Attribute("dice");
   dice.SelectedIndex=current.Rows.All(r=>(int)r.Attribute("dice")==first)?first:4;
   table.Rows.Clear();
   foreach(var row in current.Rows){
    string saved=ChoiceLog.Outcomes[(int)row.Attribute("result")];
    table.Rows.Add((string)row.Attribute("goal"),ChoiceLog.DiceLabels[(int)row.Attribute("dice")]+" / "+saved,saved);
   }
   table.ClearSelection();
   note.Text=current.Rows.Length+"개 업적  ·  주사위는 함께 바뀌고 결과는 업적별로 저장됩니다.";
  };
  recent.SelectedIndexChanged+=delegate{
   if(loading||recent.SelectedIndex<0)return;
   if(dirty()&&!Ask("저장하지 않은 수정을 버리고 다른 기록을 열까요?")){
    loading=true;recent.SelectedItem=current;loading=false;return;
   }
   load();
  };
  Button undo=null;
  Action<string> reload=id=>{
   loading=true;
   var items=log.Recent();
   recent.BeginUpdate();recent.Items.Clear();recent.Items.AddRange(items.ToArray());
   recent.DropDownWidth=Math.Min(screen.Width-Px(24),items.Select(i=>TextRenderer.MeasureText(i.Caption,uiFont).Width+Px(36)).DefaultIfEmpty(Px(820)).Max());
   recent.SelectedIndex=Math.Max(0,items.FindIndex(a=>a.Id==id));recent.EndUpdate();
   loading=false;load();undo.Enabled=log.UndoChoice!=null;
  };
  Action<bool> apply=restore=>{
   table.EndEdit();
   if(restore&&dirty())throw new InvalidOperationException("먼저 수정 중인 내용을 저장하거나 ‘입력 취소’를 누르세요.");
   var change=restore?log.UndoChoice:log.Preview(current,titleBox.Text,dice.SelectedIndex,results());
   if(change==null){undo.Enabled=false;throw new InvalidOperationException("그 이벤트의 기록이 바뀌어 되돌릴 수 없습니다.");}
   CheckEventIdle(change.Before);
   if(!confirm(f,change,restore))return;
   CheckEventIdle(change.Before);
   log.ApplyCorrection(change,restore);
   reload(change.Id);
   note.Text=restore?"마지막 수정 전의 기록으로 되돌렸습니다.":"저장했습니다. 같은 이벤트 기록이 바뀌기 전까지 마지막 수정을 되돌릴 수 있습니다.";
  };
  undo=B("마지막 수정 되돌리기",()=>apply(true));
  var bar=Bar(B("변경 확인",()=>apply(false),true),B("입력 취소",load),undo,B("닫기",f.Close));
  f.FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(e.CloseReason==CloseReason.UserClosing&&dirty()&&!Ask("저장하지 않은 수정을 버리고 닫을까요?"))e.Cancel=true;
  };
  var picker=new Panel{Dock=DockStyle.Fill,Margin=recent.Margin,Height=uiFont.Height+Px(12)};
  picker.Controls.Add(recent);
  f.Controls.Add(Rows(3,headingRow,picker,fields,table,note,RecordLine(HistoryOnly),bar));
  reload(null);
  return f;
 }
}
