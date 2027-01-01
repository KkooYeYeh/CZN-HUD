using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 static Label AutoLabel(string name){
  return new Label{Text=name,AutoSize=true,Margin=new Padding(5,9,5,3),TextAlign=ContentAlignment.MiddleLeft};
 }
 static Label Caption(string text){
  var c=L(text,144);c.TextAlign=ContentAlignment.MiddleCenter;c.BackColor=Palette.B13.C("bg");c.ForeColor=Palette.B13.C("text");
  c.EnabledChanged+=delegate{c.BackColor=c.Enabled?Palette.B13.C("bg"):InactiveHeading;};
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
   BorderStyle=BorderStyle.None,GridColor=Palette.B15.C("grid")};
  list.DefaultCellStyle.Padding=new Padding(6);
  list.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
  list.ColumnHeadersDefaultCellStyle.BackColor=Mint;list.ColumnHeadersDefaultCellStyle.ForeColor=DarkMint;
  list.DefaultCellStyle.SelectionBackColor=Palette.B15.C("active");list.DefaultCellStyle.SelectionForeColor=Navy;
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
#region CZN-Achievements
 void ManageSeasons(){
  using(var form=Popup(Assets.T("Guide341"),920,650)){
   var list=ReadOnlyGrid(Assets.T("Core209"),Assets.T("Sections647"),Assets.T("Sections648"),Assets.T("Choices092"),Assets.T("Modern522"),Assets.T("Sections649"));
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
      var data=DisplayRows(name);
      int done=data.Count(a=>a[0]=="1"),n=data.Count;
      int row=list.Rows.Add(name+(active==name?Assets.T("Sections650"):""),SeasonLabel(name).Substring(name.Length).Trim(),n,done,n-done,(n==0?0:Math.Round(100.0*done/n))+"%");
      list.Rows[row].Tag=name;
      if(active==name)list.CurrentCell=list.Rows[row].Cells[0];
     }catch(Exception){list.Rows.Add(name,Assets.T("Sections651"));}
    }
    update();
   };
   list.CurrentCellChanged+=delegate{update();};
   select=B(Assets.T("Sections652"),()=>{SwitchSeason(selected());refresh();});
   delete=B(Assets.T("Sections653"),()=>{DeleteSeason(selected(),Ask);refresh();});
   var create=B(Assets.T("Sections654"),()=>{
    using(var add=Popup(Assets.T("Sections655"),460,138)){
     var name=new TextBox{Width=Px(235),MaxLength=36};
     var ok=B(Assets.T("Sections656"),()=>{string old=active;CreateSeason(name.Text.Trim());if(active!=old)add.DialogResult=DialogResult.OK;},true);
     add.Controls.Add(Rows(-1,Bar(Caption(Assets.T("Sections657")),name),Bar(ok,B(Assets.T("AdminDialog010"),add.Close))));
     add.AcceptButton=ok;add.ShowDialog(form);refresh();
    }
   },true);
   var titleBar=Fields(Caption(Assets.T("Sections658")),new Panel{Height=1},create);
   var actions=Bar(select,delete,AutoLabel(Assets.T("Sections659")));
   var nameRow=Fields(Caption(Assets.T("Sections657")),seasonName,B(Assets.T("Sections660"),()=>{RenameSeason(seasonName.Text.Trim());refresh();},true));
   var chaosRow=Fields(Caption(Assets.T("Sections661")),chaosNames,B(Assets.T("Choices128"),()=>{SaveChaos();refresh();},true));
   var tilesRow=Bar(AutoLabel(Assets.T("Sections662")),badgePick,AutoLabel(Assets.T("Sections663")),mealPick,AutoLabel(Assets.T("Sections664")),diamondPick,B(Assets.T("Sections665"),SaveTiles,true));
   tilesRow.Visible=false;
   Button more=null;more=B(Assets.T("Sections668"),()=>{
    bool open=!tilesRow.Visible;
    tilesRow.Visible=open;more.Text=open?Assets.T("Sections669"):Assets.T("Sections668");
   },true);
   var close=B(Assets.T("Choices169"),form.Close);
   more.Dock=DockStyle.Fill;more.TextAlign=ContentAlignment.MiddleLeft;
   var footer=Bar(close);footer.FlowDirection=FlowDirection.RightToLeft;
   var body=Rows(1,titleBar,list,actions,nameRow,chaosRow,more,tilesRow,footer);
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
#endregion
