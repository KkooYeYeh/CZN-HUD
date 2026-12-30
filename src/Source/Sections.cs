using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 static Label AutoLabel(string name){
  return new Label{Text=name,AutoSize=true,Margin=new Padding(5,9,5,3),TextAlign=ContentAlignment.MiddleLeft};
 }
 static Label Caption(string text){
  var c=L(text,144);c.TextAlign=ContentAlignment.MiddleCenter;c.BackColor=Mint;c.ForeColor=DarkMint;
  return c;
 }
 Control Groups(string[] labels,params Control[][] lines){return new OptionsPanel(this,labels,lines);}
 Form Popup(string name,int width,int height){
  var work=Screen.FromControl(this).WorkingArea;
  return new Form{Text=name,Font=uiFont,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false,
   BackColor=Light,ForeColor=Navy,AutoScroll=true,AutoScaleMode=AutoScaleMode.None,Padding=new Padding(Px(12)),
   ClientSize=new Size(Math.Min(work.Width-Px(54),Px(width)),Math.Min(work.Height-Px(90),Px(height)))};
 }
 static DataGridView ReadOnlyGrid(params string[] fields){
  var list=new DataGridView{AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,ReadOnly=true,
   MultiSelect=false,RowHeadersVisible=false,EnableHeadersVisualStyles=false,BackgroundColor=Color.White,Dock=DockStyle.Fill,
   SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
   AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,
   BorderStyle=BorderStyle.None,GridColor=Color.FromArgb(186,205,211)};
  list.DefaultCellStyle.Padding=new Padding(6);
  list.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
  list.ColumnHeadersDefaultCellStyle.BackColor=Mint;list.ColumnHeadersDefaultCellStyle.ForeColor=DarkMint;
  list.DefaultCellStyle.SelectionBackColor=Color.FromArgb(211,235,249);list.DefaultCellStyle.SelectionForeColor=Navy;
  foreach(string field in fields)list.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=field,SortMode=DataGridViewColumnSortMode.NotSortable});
  return list;
 }
 TableLayoutPanel Fields(Control label,Control field,Control action){
  var row=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,AutoSize=true,Margin=new Padding(Px(3))};
  row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(158)));
  row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(149)));
  label.Dock=DockStyle.Fill;field.Anchor=AnchorStyles.Left|AnchorStyles.Right;action.Dock=DockStyle.Fill;
  row.Controls.Add(label,0,0);row.Controls.Add(field,1,0);row.Controls.Add(action,2,0);
  return row;
 }
 void ManageSeasons(){
  using(var form=Popup("시즌 관리",920,650)){
   var list=ReadOnlyGrid("시즌","카오스","전체","완료","미완료","진행률");
   list.Columns[0].FillWeight=210;list.Columns[1].FillWeight=220;list.Columns[5].FillWeight=176;
   list.CellPainting+=(sender,e)=>{
    if(e.RowIndex<0||e.ColumnIndex!=5||e.Value==null)return;
    var rect=e.CellBounds;int percent;
    if(!Int32.TryParse(e.Value.ToString().TrimEnd('%'),out percent))return;
    e.PaintBackground(rect,true);
    int tw=TextRenderer.MeasureText("100%",list.Font).Width+Px(6);
    var bar=new Rectangle(rect.X+Px(6),rect.Y+rect.Height/2-Px(4),Math.Max(0,rect.Width-tw-Px(8)),Px(8));
    e.Graphics.FillRectangle(Brushes.Gainsboro,bar);
    bar.Width=bar.Width*percent/100;
    using(var fill=new SolidBrush(Teal))e.Graphics.FillRectangle(fill,bar);
    TextRenderer.DrawText(e.Graphics,e.Value.ToString(),list.Font,new Rectangle(rect.Right-tw,rect.Top,tw,rect.Height),DarkMint,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
    e.Handled=true;
   };
   Button select=null,delete=null;
   Func<string> selected=()=>list.CurrentRow==null?null:(string)list.CurrentRow.Tag;
   Action update=()=>select.Enabled=delete.Enabled=selected()!=null&&selected()!=active;
   Action refresh=()=>{
    ShowSeason();list.Rows.Clear();
    foreach(string name in Seasons()){
     try{
      var data=(name==active?season:new SeasonBook(SeasonDir(name))).Data;
      int done=data.Count(a=>a[0]=="1"),n=data.Count;
      int row=list.Rows.Add(name+(active==name?"  ·  사용 중":""),SeasonLabel(name).Substring(name.Length).Trim(),n,done,n-done,(n==0?0:Math.Round(100.0*done/n))+"%");
      list.Rows[row].Tag=name;
      if(active==name)list.CurrentCell=list.Rows[row].Cells[0];
     }catch(Exception){list.Rows.Add(name,"목록 확인 필요");}
    }
    update();
   };
   list.CurrentCellChanged+=delegate{update();};
   select=B("시즌 전환",()=>{SwitchSeason(selected());refresh();});
   delete=B("선택 시즌 삭제",()=>{DeleteSeason(selected(),Ask);refresh();});
   var create=B("＋ 새 시즌 만들기",()=>{
    using(var add=Popup("새 시즌 만들기",460,138)){
     var name=new TextBox{Width=Px(235),MaxLength=36};
     var ok=B("만들기",()=>{string old=active;CreateSeason(name.Text.Trim());if(active!=old)add.DialogResult=DialogResult.OK;},true);
     add.Controls.Add(Rows(-1,Bar(Caption("시즌 이름"),name),Bar(ok,B("취소",add.Close))));
     add.AcceptButton=ok;add.ShowDialog(form);refresh();
    }
   },true);
   var titleBar=Fields(Caption("시즌별 진행 현황"),new Panel{Height=1},create);
   var actions=Bar(select,delete,AutoLabel("사용 중인 시즌은 삭제할 수 없습니다."));
   var nameRow=Fields(Caption("시즌 이름"),seasonName,B("이름 변경",()=>{RenameSeason(seasonName.Text.Trim());refresh();},true));
   var chaosRow=Fields(Caption("카오스 이름"),chaosNames,B("저장",()=>{SaveChaos();refresh();},true));
   var tilesRow=Bar(AutoLabel("노란 느낌표"),badgePick,AutoLabel("식기"),mealPick,AutoLabel("주황 마름모"),diamondPick,B("타일 저장",SaveTiles,true));
   var prompt=Bar(Caption("과제 목록"),B("프롬프트 생성",()=>{SavePrompt();MessageBox.Show(form,status.Text);}));
   tilesRow.Visible=prompt.Visible=false;
   Button more=null;more=B("∨ 고급 설정",()=>{
    bool open=!tilesRow.Visible;
    tilesRow.Visible=prompt.Visible=open;more.Text=open?"∧ 고급 설정":"∨ 고급 설정";
   },true);
   var close=B("닫기",form.Close);
   more.Dock=DockStyle.Fill;more.TextAlign=ContentAlignment.MiddleLeft;
   var footer=Bar(close);footer.FlowDirection=FlowDirection.RightToLeft;
   var body=Rows(1,titleBar,list,actions,nameRow,chaosRow,more,tilesRow,prompt,footer);
   form.Controls.Add(body);form.CancelButton=close;
   body.MinimumSize=new Size(Px(690),Px(575));
   try{
    refresh();StyleControls(form);
    foreach(var c in new Control[]{badgePick,mealPick,diamondPick})c.Width=Math.Max(Px(140),c.Width);
    form.ShowDialog(this);
   }
   finally{
    foreach(var c in new Control[]{seasonName,chaosNames,badgePick,mealPick,diamondPick})c.Parent=null;
   }
  }
 }
}
