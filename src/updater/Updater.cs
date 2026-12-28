using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Windows.Forms;
using System.Threading;

[assembly:System.Reflection.AssemblyTitle("도전과제 목록 업데이트")]
[assembly:System.Reflection.AssemblyVersion("1.0.3.0")]

sealed class Package {
 public string Code,Name;
 public Dictionary<string,string[]> Items=new Dictionary<string,string[]>();
 static void CheckName(string name){
  if(String.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.StartsWith(".")||name.EndsWith(".")||
    !Regex.IsMatch(name,@"\A[가-힣A-Za-z0-9_. -]{1,36}\z")||Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
   throw new InvalidDataException("시즌 이름이 올바르지 않습니다.");
 }
 public static void Export(SeasonBook book,string file){
  string name=Storage.Display(Path.GetFileName(book.Dir));CheckName(name);book.CheckDisk();
  if(book.Data.Count==0)throw new InvalidDataException("빈 목록은 배포할 수 없습니다.");
  if(!String.Equals(Path.GetExtension(file),".cnlist",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("목록 파일 확장자는 .cnlist입니다.");
  var xml=new XElement("catalog",new XAttribute("format",1),new XAttribute("season",book.Code),new XAttribute("name",name));
  for(int i=0;i<book.Data.Count;i++)xml.Add(new XElement("task",new XAttribute("id",book.Keys[i]),String.Join("\t",book.Data[i].Skip(1))));
  Guide.Write(file,xml.ToString());
 }
 public static Package Open(string file){
  XElement doc;
  using(var reader=XmlReader.Create(File.OpenRead(file),new XmlReaderSettings{CloseInput=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32000000}))
   doc=XElement.Load(reader);
  var p=new Package{Code=(string)doc.Attribute("season"),Name=(string)doc.Attribute("name")};
  if(doc.Name!="catalog"||(string)doc.Attribute("format")!="1"||!Regex.IsMatch(p.Code??"",@"\A(S06|[a-f0-9]{32})\z"))throw new InvalidDataException("지원하지 않는 목록 파일입니다.");
  CheckName(p.Name);
  foreach(var row in doc.Elements()){
   if(row.Name!="task"||row.HasElements)throw new InvalidDataException("과제 형식을 확인하세요.");
   p.Items.Add((string)row.Attribute("id"),("0\t"+row.Value).Split('\t'));
  }
  if(p.Items.Count==0)throw new InvalidDataException("목록이 비어 있습니다.");
  SeasonBook.Validate(p.Items.Values.ToList(),p.Items.Keys.ToList());
  return p;
 }
}

sealed class UpdatePlan {
 public string Summary,Detail,Backup="";
 public Action Commit;
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("연결된 데이터 경로는 사용할 수 없습니다.");
 }
 public static List<SeasonBook> Library(string home){
  Storage.Upgrade(home);
  string root=Path.Combine(home,Storage.Library);
  if(!Directory.Exists(root)||!File.Exists(Path.Combine(root,Storage.Selection)))throw new IOException("같은 폴더의 CZN HUD 또는 CZN Achv를 한 번 실행한 뒤 종료해 주세요.");
  Plain(home);Plain(root);
  var books=new List<SeasonBook>();
  foreach(string dir in Directory.GetDirectories(root)){
   if(Path.GetFileName(dir).StartsWith("."))continue;
   Plain(dir);
   string file=Path.Combine(dir,SeasonBook.FileName);
   if(!File.Exists(file))continue;
   Plain(file);books.Add(new SeasonBook(dir));
  }
  if(books.Count==0||books.Select(b=>b.Code).Distinct().Count()!=books.Count)throw new InvalidDataException("시즌 목록이 없거나 고유 번호가 겹칩니다.");
  return books;
 }
 public static UpdatePlan Inspect(string home,Package p){
  var plan=new UpdatePlan();
  var book=Library(home).SingleOrDefault(b=>b.Code==p.Code);
  if(book==null){
   string root=Path.Combine(home,Storage.Library),dir=Path.Combine(root,Storage.Folder(p.Name));
   if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("같은 이름의 다른 시즌이 있습니다. CZN HUD 또는 CZN Achv에서 기존 시즌의 이름을 변경해 주세요.");
   plan.Summary="새 시즌 추가  ·  "+p.Name+"  ·  "+p.Items.Count+"개";
   plan.Detail="모두 미완료로 추가합니다. 적용 후 CZN HUD 또는 CZN Achv의 ‘시즌 관리’에서 전환하세요.\r\n\r\n"+String.Join("\r\n",p.Items.Values.Select(a=>"추가   "+a[3]));
   plan.Commit=()=>{
    if(Library(home).Any(b=>b.Code==p.Code))throw new IOException("시즌이 이미 있습니다. 다시 확인하세요.");
    string temp=Path.Combine(root,".new-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(temp);
    try{SeasonBook.Create(temp,p.Items,p.Code);Directory.Move(temp,dir);}
    finally{if(Directory.Exists(temp)){File.Delete(Path.Combine(temp,SeasonBook.FileName));Directory.Delete(temp);}}
   };
  }else{
   var notes=new List<string>();Action apply=book.Plan(p.Items,notes);
   plan.Summary=Storage.Display(Path.GetFileName(book.Dir))+"  ·  기존 완료 "+book.Data.Count(r=>r[0]=="1")+"개 유지";
   if(apply==null){plan.Detail="이미 같은 목록입니다. 적용할 변경이 없습니다.";return plan;}
   plan.Summary+="  ·  수정 "+notes.Count(n=>n.StartsWith("수정"))+"개  ·  추가 "+notes.Count(n=>n.StartsWith("추가"))+"개";
   plan.Detail=String.Join("\r\n\r\n",notes);
   plan.Commit=()=>{
    book.CheckDisk();string folder=Path.Combine(home,Storage.Backups);
    Directory.CreateDirectory(folder);Plain(folder);
    plan.Backup=Path.Combine(folder,Path.GetFileName(book.Dir)+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fffffff")+".xml");
    File.Copy(Path.Combine(book.Dir,SeasonBook.FileName),plan.Backup,false);
    apply();
   };
  }
  return plan;
 }
}

sealed class Updater:Form{
 static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string home=Path.Combine(root,Storage.Home);
 Label status=new Label{AutoSize=true,MaximumSize=new Size(680,0),Margin=new Padding(4,12,4,12)};
 TextBox diff=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=Color.White};
 Button apply;
 UpdatePlan plan;
 ComboBox seasons=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=170};
 Button Btn(string label,Action go){
  var b=new Button{Text=label,AutoSize=true,Padding=new Padding(8,4,8,4),BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
  b.Click+=delegate{Run(go);};return b;
 }
 void Run(Action go){
  try{go();}catch(Exception e){plan=null;apply.Enabled=false;status.Text="적용하지 않았습니다.";diff.Text=e.Message;}
 }
 void SelectList(){
  using(var d=new OpenFileDialog{InitialDirectory=root,RestoreDirectory=true,Filter="과제 목록 (*.cnlist)|*.cnlist",Title="배포받은 목록 파일 선택"}){
   if(d.ShowDialog(this)==DialogResult.OK)Preview(d.FileName);
  }
 }
 void Preview(string file){
  plan=UpdatePlan.Inspect(home,Package.Open(file));status.Text=plan.Summary;
  diff.Text=Path.GetFileName(file)+"\r\n\r\n"+plan.Detail;
  apply.Enabled=plan.Commit!=null;
 }
 void Apply(){
  if(plan==null||plan.Commit==null)return;
  if(MessageBox.Show(this,plan.Summary+"\r\n\r\n위 변경을 적용할까요?","도전과제 목록 업데이트",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  apply.Enabled=false;plan.Commit();
  diff.Text="적용했습니다. CZN HUD 또는 CZN Achv를 다시 실행하세요."+(plan.Backup==""?"\r\n새 시즌은 ‘시즌 관리’에서 전환하세요.":"\r\n기존 목록 백업\r\n"+plan.Backup);
  plan=null;status.Text="업데이트 완료";LoadSeasons();
 }
 void LoadSeasons(){
  var names=UpdatePlan.Library(home).Select(b=>Storage.Display(Path.GetFileName(b.Dir))).ToArray();
  seasons.Items.Clear();seasons.Items.AddRange(names);seasons.SelectedIndex=0;
  string current=File.ReadAllText(Path.Combine(home,Storage.Library,Storage.Selection)).Trim();
  current=Storage.Display(current);
  if(seasons.Items.Contains(current))seasons.SelectedItem=current;
 }
 void Export(){
  var book=UpdatePlan.Library(home).Single(b=>Storage.Display(Path.GetFileName(b.Dir))==seasons.Text);
  using(var d=new SaveFileDialog{InitialDirectory=root,RestoreDirectory=true,Filter="배포용 과제 목록 (*.cnlist)|*.cnlist",DefaultExt="cnlist",FileName=Storage.Folder(seasons.Text)+".cnlist"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   Package.Export(book,d.FileName);plan=null;apply.Enabled=false;status.Text="배포용 목록 만들기 완료";
   diff.Text="이 파일만 공유하세요. 완료 상태와 선택지 기록, 설정은 들어 있지 않습니다.\r\n"+d.FileName;
  }
 }
 public Updater(){
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Updater).Assembly.Location);
  Text="도전과제 목록 업데이트  1.0.3";StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("맑은 고딕",11);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  BackColor=Color.FromArgb(237,243,247);ForeColor=Color.FromArgb(20,36,57);ClientSize=new Size(770,540);MinimumSize=new Size(550,420);
  var table=new TableLayoutPanel{RowCount=5,ColumnCount=1,Padding=new Padding(16),Dock=DockStyle.Fill};
  table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  for(int i=0;i<5;i++)table.RowStyles.Add(i==2?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
  var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
  apply=Btn("업데이트 적용",Apply);apply.Enabled=false;
  actions.Controls.Add(Btn("목록 파일 열기",SelectList));actions.Controls.Add(apply);actions.Controls.Add(Btn("닫기",Close));
  var author=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,Visible=false};
  author.Controls.Add(seasons);author.Controls.Add(Btn("배포용 목록 저장",Export));
  var toggle=new CheckBox{Text="배포자용  ·  시즌 목록 만들기",AutoSize=true,Margin=new Padding(4,12,4,8)};
  toggle.CheckedChanged+=delegate{author.Visible=toggle.Checked;};
  table.Controls.Add(actions,0,0);table.Controls.Add(status,0,1);table.Controls.Add(diff,0,2);table.Controls.Add(toggle,0,3);table.Controls.Add(author,0,4);
  Controls.Add(table);
  Run(()=>{
   LoadSeasons();
   var files=Directory.GetFiles(root,"*.cnlist");
   if(files.Length==1)Preview(files[0]);
   else{status.Text="도전과제 데이터 확인 완료";diff.Text="‘목록 파일 열기’에서 적용할 .cnlist 파일을 고르세요.";}
  });
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
 [STAThread]static void Main(){
  SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var guard=new Mutex(false,@"Local\CZNDistributionFull")){
   try{if(!guard.WaitOne(0)){MessageBox.Show("CZN HUD, CZN Achv 또는 다른 목록 업데이트 창을 종료하고 다시 실행하세요.");return;}}catch(AbandonedMutexException){}
   try{Application.Run(new Updater());}finally{guard.ReleaseMutex();}
  }
 }
}
