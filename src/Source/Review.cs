using System;
using System.IO;
using System.Xml.Linq;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

sealed partial class ChoiceLog {
 // Called inside the same archive transaction as the catalog update.
 internal void Remap(Dictionary<string,string> mapping,Dictionary<string,string[]> rows){
  if(Error!="")throw new InvalidDataException(Error);
  AttachKeys();
  foreach(var scene in Events){
   var references=new List<string[]>();
   foreach(var t in scene.Elements("try")){
    string key=(string)t.Attribute("taskId")??"",next;string[] row;
    if(mapping.TryGetValue(key,out next))key=next;
    if(!rows.TryGetValue(key,out row))continue;
    t.SetAttributeValue("taskId",key);t.SetAttributeValue("goal",row[3]);references.Add(row);
   }
   if(references.Count!=0&&references.All(r=>Goal.Local(r)&&r[1]==references[0][1]&&r[2]==references[0][2])){
    scene.SetAttributeValue("chaos",references[0][1]);scene.SetAttributeValue("room",references[0][2]);
   }
  }
  if(original!=null&&!XNode.DeepEquals(XElement.Parse(original),root))Change(()=>{});
 }
}

sealed partial class SeasonBook {
 internal enum Resolution{Later,Separate,Merge}
 internal sealed class Candidate{
  internal string Id,Season;
  internal string[] Official;
  internal KeyValuePair<string,string[]>[] Options;
  internal int Selected;
  internal Resolution Decision;
 }
 static bool Similar(string[] a,string[] b){
  return (a[6]==b[6]||Goal.Id(a)==Goal.Id(b))&&a[1].Trim()==b[1].Trim()&&a[2].Trim()==b[2].Trim()&&
   (a[3].Trim()==b[3].Trim()||!String.IsNullOrWhiteSpace(a[4])&&a[4].Trim()==b[4].Trim());
 }
 sealed class Reviews{
  internal readonly HashSet<string> Pending=new HashSet<string>();
  internal readonly Dictionary<string,HashSet<string>> Separate=new Dictionary<string,HashSet<string>>();
  internal Reviews Copy(){
   var copy=new Reviews();copy.Pending.UnionWith(Pending);
   foreach(var pair in Separate)copy.Separate.Add(pair.Key,new HashSet<string>(pair.Value));
   return copy;
  }
  internal bool Kept(string id,string key){return Separate.ContainsKey(id)&&Separate[id].Contains(key);}
  internal void Keep(string id,string key){
   if(!Separate.ContainsKey(id))Separate.Add(id,new HashSet<string>());
   Separate[id].Add(key);
  }
  internal void Save(XElement doc,List<string> keys){
   var ids=new HashSet<string>(keys);
   var body=new XElement("review");
   foreach(string id in Pending.Where(id=>!ids.Contains(id)))body.Add(new XElement("pending",new XAttribute("id",id)));
   foreach(var p in Separate.Where(p=>ids.Contains(p.Key)))foreach(string local in p.Value.Where(ids.Contains))
    body.Add(new XElement("separate",new XAttribute("id",p.Key),new XAttribute("local",local)));
   if(body.HasElements)doc.Add(body);
  }
 }
 Reviews reviews=new Reviews();
 void ReadReviews(XElement doc){
  foreach(var e in doc.Elements("review").Elements()){
   string id=(string)e.Attribute("id"),key=(string)e.Attribute("local");
   if(String.IsNullOrEmpty(id))throw new InvalidDataException("병합 기록의 과제 번호가 없습니다.");
   if(e.Name=="pending")reviews.Pending.Add(id);
   if(e.Name=="separate"&&!String.IsNullOrEmpty(key))reviews.Keep(id,key);
  }
 }
 internal bool Revisit(Action<List<Candidate>> review){
  if(stock==null)return false;
  var plan=Plan(stock,new List<string>(),review,true);
  if(plan==null)return false;
  SeasonArchive.Review(Dir,plan);return true;
 }
}

partial class Guide {
 void ReviewTasks(){
  if(!ReadyForUpdate())throw new InvalidOperationException("실시간 인식을 끄고 편집 중인 과제와 결과를 먼저 저장하세요.");
  bool shown=false;
  if(season.Revisit(items=>{shown=true;ReviewCandidates(items);})){
   LoadChoiceLog();ReloadLists();ShowSeason();Configure(panel);status.Text="병합 검토 완료  ·  "+SyncState();
  }else status.Text=shown?"병합 검토를 보류했습니다.":"검토할 병합 후보가 없습니다.";
 }
 void ReviewCandidates(List<SeasonBook.Candidate> items){
  using(var form=Popup("도전과제 병합 확인",860,564)){
   var titleRow=new Label{AutoSize=true,Font=heading,ForeColor=Navy,Padding=new Padding(6)};
   var reason=new Label{AutoSize=true,Padding=new Padding(6)};
   var choose=Combo(new string[0],Px(552),-1);choose.AccessibleName="사용자 과제 선택";
   var selector=Bar(Caption("사용자 과제"),choose);
   var table=ReadOnlyGrid("항목","사용자 추가 과제","공식 과제");
   table.Columns[0].FillWeight=48;
   var note=new Label{AutoSize=true,Padding=new Padding(8),BackColor=Mint,ForeColor=DarkMint,Dock=DockStyle.Fill};
   int index=0;
   Action display=null;
   Action<SeasonBook.Resolution> decide=decision=>{
    var candidate=items[index];int choice=choose.SelectedIndex;
    if(decision==SeasonBook.Resolution.Merge&&items.Take(index).Any(c=>c.Decision==decision&&c.Options[c.Selected].Key==candidate.Options[choice].Key))
     throw new InvalidOperationException("앞에서 선택한 과제입니다. 다른 과제를 선택하거나 나중에 결정하세요.");
    candidate.Selected=choice;candidate.Decision=decision;
    if(index+1==items.Count){form.DialogResult=DialogResult.OK;return;}
    index++;display();
   };
   var prev=B("이전",()=>{index--;display();});
   var later=B("나중에 결정",()=>decide(SeasonBook.Resolution.Later));
   var keep=B("별도 유지",()=>decide(SeasonBook.Resolution.Separate));
   var merge=B("공식 과제로 병합",()=>decide(SeasonBook.Resolution.Merge),true);
   choose.SelectedIndexChanged+=delegate{
    if(choose.SelectedIndex<0)return;
    var candidate=items[index];var user=candidate.Options[choose.SelectedIndex].Value;var official=candidate.Official;
    reason.Text=user[3].Trim()==official[3].Trim()?"카오스, 구역, 과제명이 같습니다.":
     user[4].Trim()==official[4].Trim()?"카오스, 구역, 달성 조건이 같습니다.":"이전에 별도로 유지한 과제입니다.";
    table.Rows.Clear();
    foreach(int i in new[]{1,2,3,4,5,6,7}){
     if(i>4&&user[i]==official[i])continue;
     int n=table.Rows.Add(i==4?"달성 조건":TaskBook.Header[i],user[i],official[i]);
     if(user[i]!=official[i])foreach(int k in new[]{1,2})
      table.Rows[n].Cells[k].Style.BackColor=table.Rows[n].Cells[k].Style.SelectionBackColor=Color.FromArgb(255,245,199);
    }
    table.ClearSelection();
    note.Text="병합 시 공식 과제 내용을 적용하고 완료 상태와 선택지 기록을 유지합니다.\r\n"+
      (candidate.Options.Any(p=>Goal.Id(p.Value)==Goal.Id(official))?"이름이 겹쳐 별도로 남는 사용자 과제에는 ‘(사용자)’를 붙입니다.":"별도 유지한 과제는 다음 업데이트에서 다시 묻지 않습니다.")+
      (candidate.Options.Length>1?" 선택하지 않은 과제는 유지합니다.":"");
   };
   display=()=>{
    var candidate=items[index];
    prev.Enabled=index>0;
    titleRow.Text="두 과제를 하나로 병합할까요?    "+(index+1)+" / "+items.Count;
    form.Text=candidate.Season+"  ·  도전과제 병합 확인";
    choose.Items.Clear();
    foreach(var pair in candidate.Options)choose.Items.Add(pair.Value[3]+"  ·  "+pair.Value[4]+(pair.Value[0]=="1"?"  (완료)":""));
    selector.Visible=choose.Items.Count>1;choose.SelectedIndex=candidate.Selected;
   };
   var buttons=Bar(merge,keep,later,prev);buttons.FlowDirection=FlowDirection.RightToLeft;
   var body=Rows(3,titleRow,reason,selector,table,note,buttons);
   body.MinimumSize=new Size(Px(590),Px(462));
   form.Controls.Add(body);StyleControls(form);display();
   if(form.ShowDialog(this)!=DialogResult.OK)foreach(var item in items)item.Decision=SeasonBook.Resolution.Later;
  }
 }
}
