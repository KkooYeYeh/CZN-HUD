using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Guide {
 sealed partial class TaskGrid {
  // The corner normally selects every row on mouse-down. Keep Ctrl+A intact.
  internal Action ResetFilters;
  bool resetPressed;
  bool IsResetCorner(MouseEventArgs e){
   return HitTest(e.X,e.Y).Type==DataGridViewHitTestType.TopLeftHeader;
  }
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button==MouseButtons.Left&&ResetFilters!=null&&IsResetCorner(e)){
    resetPressed=true;Capture=true;return;
   }
   base.OnMouseDown(e);
  }
  protected override void OnMouseUp(MouseEventArgs e){
   if(e.Button==MouseButtons.Left&&resetPressed){
    resetPressed=false;Capture=false;
    if(Enabled&&IsResetCorner(e)&&ResetFilters!=null)ResetFilters();
    return;
   }
   base.OnMouseUp(e);
  }
  protected override void OnMouseCaptureChanged(EventArgs e){
   if(!Capture)resetPressed=false;
   base.OnMouseCaptureChanged(e);
  }

  // Framework's grid checkbox uses the system DPI even in a per-monitor window.
  // Keep the standard cell for editing, keyboard and accessibility. Ask Windows
  // for the BUTTON theme at this grid's monitor DPI for layout and painting.
  const int CheckPart=3;
  [DllImport("uxtheme.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern IntPtr OpenThemeDataForDpi(IntPtr window,string classes,uint dpi);
  [DllImport("uxtheme.dll")]
  static extern int CloseThemeData(IntPtr theme);
  [DllImport("uxtheme.dll")]
  static extern int GetThemePartSize(IntPtr theme,IntPtr dc,int part,int state,IntPtr rect,int mode,out Size size);
  [DllImport("uxtheme.dll")]
  static extern int DrawThemeBackground(IntPtr theme,IntPtr dc,int part,int state,ref NativeRect bounds,ref NativeRect clip);
  [StructLayout(LayoutKind.Sequential)]
  struct NativeRect {
   public int left,top,right,bottom;
   public NativeRect(Rectangle r){left=r.Left;top=r.Top;right=r.Right;bottom=r.Bottom;}
  }
  IntPtr checkTheme;
  int checkDpi;
  Size checkSize=new Size(13,13);
  void CloseCheckTheme(){
   if(checkTheme!=IntPtr.Zero){CloseThemeData(checkTheme);checkTheme=IntPtr.Zero;}
   checkDpi=0;
  }
  internal void RefreshCheckDpi(int dpi){
   if(dpi<=0||checkDpi==dpi||!IsHandleCreated||Disposing||IsDisposed)return;
   CloseCheckTheme();
   checkDpi=dpi;
   int side=(13*dpi+48)/96;
   checkSize=new Size(side,side);
   if(Application.RenderWithVisualStyles){
    checkTheme=OpenThemeDataForDpi(Handle,"BUTTON",(uint)dpi);
    Size size;
    if(checkTheme!=IntPtr.Zero&&GetThemePartSize(checkTheme,IntPtr.Zero,CheckPart,1,IntPtr.Zero,1,out size)==0&&size.Width>0&&size.Height>0)
     checkSize=size;
   }
   if(AutoSizeRowsMode==DataGridViewAutoSizeRowsMode.AllCells&&Rows.Count>0){
    if(Visible)AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
    else AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;
   }
   Invalidate();
  }
  protected override void OnHandleCreated(EventArgs e){
   base.OnHandleCreated(e);
   RefreshCheckDpi((int)GetDpiForWindow(Handle));
  }
  protected override void OnHandleDestroyed(EventArgs e){
   CloseCheckTheme();base.OnHandleDestroyed(e);
  }
  protected override void WndProc(ref Message m){
   const int WM_THEMECHANGED=0x031A;
   if(m.Msg==WM_THEMECHANGED)CloseCheckTheme();
   base.WndProc(ref m);
   if(m.Msg==WM_THEMECHANGED&&IsHandleCreated)RefreshCheckDpi((int)GetDpiForWindow(Handle));
  }
  internal sealed class StatusCell:DataGridViewCheckBoxCell {
   public StatusCell(){FlatStyle=FlatStyle.System;}
   TaskGrid Table{get{return (TaskGrid)DataGridView;}}
   protected override Size GetPreferredSize(Graphics g,DataGridViewCellStyle style,int row,Size constraint){
    if(DataGridView==null)return base.GetPreferredSize(g,style,row,constraint);
    var size=Table.checkSize;
    var border=BorderWidths(DataGridView.AdvancedCellBorderStyle);
    return new Size(constraint.Width>0?0:size.Width+style.Padding.Horizontal+border.X+border.Width+4,
     constraint.Height>0?0:size.Height+style.Padding.Vertical+border.Y+border.Height+4);
   }
   Rectangle Box(Size cell){
    var size=Table.checkSize;
    return new Rectangle((cell.Width-size.Width)/2,(cell.Height-size.Height)/2,size.Width,size.Height);
   }
   protected override Rectangle GetContentBounds(Graphics g,DataGridViewCellStyle style,int row){
    return DataGridView==null||row<0?Rectangle.Empty:Box(GetSize(row));
   }
   bool hot;
   protected override void OnMouseMove(DataGridViewCellMouseEventArgs e){
    base.OnMouseMove(e);
    bool over=Box(GetSize(e.RowIndex)).Contains(e.X,e.Y);
    if(hot!=over){hot=over;DataGridView.InvalidateCell(ColumnIndex,e.RowIndex);}
   }
   protected override void OnMouseLeave(int row){
    if(hot){hot=false;DataGridView.InvalidateCell(ColumnIndex,row);}
    base.OnMouseLeave(row);
   }
   protected override void Paint(Graphics g,Rectangle clip,Rectangle bounds,int row,DataGridViewElementStates state,
    object value,object formatted,string error,DataGridViewCellStyle style,DataGridViewAdvancedBorderStyle border,DataGridViewPaintParts parts){
    base.Paint(g,clip,bounds,row,state,value,formatted,error,style,border,parts&~DataGridViewPaintParts.ContentForeground);
    if((parts&DataGridViewPaintParts.ContentForeground)==0)return;
    var area=Rectangle.Intersect(clip,DataGridView.GetCellDisplayRectangle(ColumnIndex,row,true));
    if(area.Width<=0||area.Height<=0)return;
    var box=Box(bounds.Size);box.Offset(bounds.Location);
    var grid=Table;
    bool marked=Object.Equals(formatted,true);
    bool down=hot&&grid.Capture&&(Control.MouseButtons&MouseButtons.Left)!=0;
    if(grid.checkTheme!=IntPtr.Zero){
     var dest=new NativeRect(box);var cut=new NativeRect(area);
     int mode=(marked?4:0)+(!grid.Enabled?4:down?3:hot?2:1);
     IntPtr dc=g.GetHdc();
     try{if(DrawThemeBackground(grid.checkTheme,dc,CheckPart,mode,ref dest,ref cut)==0)return;}
     finally{g.ReleaseHdc(dc);}
    }
    var saved=g.Save();
    try{
     g.SetClip(area,System.Drawing.Drawing2D.CombineMode.Intersect);
     ControlPaint.DrawCheckBox(g,box,(marked?ButtonState.Checked:ButtonState.Normal)|
      (!grid.Enabled?ButtonState.Inactive:down?ButtonState.Pushed:ButtonState.Normal));
    }finally{g.Restore(saved);}
   }
  }
 }
 // Column indices are data indices, independent of the displayed category order.
 readonly Dictionary<int,HashSet<string>> taskFilters=new Dictionary<int,HashSet<string>>();
 bool HasTaskFilters{get{return taskFilters.Count!=0||unfinishedOnly.Checked||taskQuery.Text.Trim().Length!=0;}}
 bool resettingTaskFilters;
 bool ClearTaskFilters(){
  if(!grid.EndEdit())return false;
  resettingTaskFilters=true;
  try{taskFilters.Clear();taskQuery.Clear();unfinishedOnly.Checked=false;}
  finally{resettingTaskFilters=false;}
  FilterTasks();
  return true;
 }
 void UpdateTaskRowBackground(){
  grid.AlternatingRowsDefaultCellStyle.BackColor=HasTaskFilters?Color.Empty:
   grid.Enabled?Palette.B06.C("alt"):InactiveSurface;
 }
 static string FilterValue(DataGridViewCell cell){
  if(cell.ColumnIndex==0)return Assets.T(Object.Equals(cell.Value,true)?"Choices092":"Modern522");
  return Convert.ToString(cell.Value).Trim();
 }
 bool TaskMatches(DataGridViewRow row,string term,int except=-1){
  if(row.IsNewRow||unfinishedOnly.Checked&&Object.Equals(row.Cells[0].Value,true))return false;
  foreach(var pair in taskFilters)
   if(pair.Key!=except&&!pair.Value.Contains(FilterValue(row.Cells[pair.Key])))return false;
  return term.Length==0||row.Cells.Cast<DataGridViewCell>().Any(c=>Matches(c,term));
 }
 sealed class FilterItem {
  internal string Value;
  public override string ToString(){return Value.Length==0?Assets.T("GridEmpty"):Value.Replace('\r',' ').Replace('\n',' ');}
 }
 void PaintFilterReset(DataGridViewCellPaintingEventArgs e){
  var g=e.Graphics;
  var bounds=e.CellBounds;
  bool active=grid.Enabled&&HasTaskFilters;
  e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border);
  bounds.Inflate(-1,-1);
  float unit=Math.Min(bounds.Width,bounds.Height)/30f;
  if(unit<=0)return;
  var saved=g.Save();
  try{
   g.SetClip(bounds,System.Drawing.Drawing2D.CombineMode.Intersect);
   using(var fill=new SolidBrush(active?Teal:grid.ColumnHeadersDefaultCellStyle.BackColor))
    g.FillRectangle(fill,bounds);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.TranslateTransform(bounds.Left+bounds.Width/2f-10*unit,bounds.Top+bounds.Height/2f-10*unit);
   g.ScaleTransform(unit,unit);
   using(var pen=new Pen(active?Color.White:SystemColors.GrayText,1.65f)){
    pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    g.DrawPolygon(pen,new[]{new Point(1,2),new Point(19,2),new Point(11,10),
     new Point(11,16),new Point(8,18),new Point(8,10)});
    g.DrawLine(pen,14,13,19,18);g.DrawLine(pen,19,13,14,18);
   }
  }finally{g.Restore(saved);}
 }
 void FilterHeading(object sender,DataGridViewCellPaintingEventArgs e){
  if(e.RowIndex!=-1)return;
  if(e.ColumnIndex==-1){PaintFilterReset(e);e.Handled=true;return;}
  e.Paint(e.ClipBounds,e.PaintParts);
  bool active=grid.Enabled&&taskFilters.ContainsKey(e.ColumnIndex);
  int w=Px(19);
  var box=new Rectangle(e.CellBounds.Right-w-Px(3),e.CellBounds.Top+(e.CellBounds.Height-w)/2,w,w);
  var old=e.Graphics.Save();
  try{
   e.Graphics.SetClip(grid.GetCellDisplayRectangle(e.ColumnIndex,-1,true),System.Drawing.Drawing2D.CombineMode.Intersect);
   if(active)using(var brush=new SolidBrush(Teal))e.Graphics.FillRectangle(brush,box);
   TextRenderer.DrawText(e.Graphics,"▾",e.CellStyle.Font,box,active?Color.White:e.CellStyle.ForeColor,
    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.PreserveGraphicsClipping);
  }finally{e.Graphics.Restore(old);}
  e.Handled=true;
 }
 void OpenTaskFilter(object sender,DataGridViewCellMouseEventArgs e){
  if(e.Button!=MouseButtons.Left||e.ColumnIndex<0||!grid.Enabled||!grid.EndEdit())return;
  int col=e.ColumnIndex;
  string term=taskQuery.Text.Trim();
  HashSet<string> current;
  var selected=taskFilters.TryGetValue(col,out current)?new HashSet<string>(current):new HashSet<string>();
  var values=new HashSet<string>(selected);
  foreach(DataGridViewRow row in grid.Rows)
   if(TaskMatches(row,term,col))values.Add(FilterValue(row.Cells[col]));
  var items=values.OrderBy(s=>s,StringComparer.CurrentCulture).Select(s=>new FilterItem{Value=s}).ToArray();
  var header=grid.GetCellDisplayRectangle(col,-1,true);
  var screen=Screen.FromControl(grid).WorkingArea;
  int gap=Px(6),pad=Px(10),buttonH=Math.Max(Px(34),uiFont.Height+gap);
  int width=Math.Min(screen.Width-2*pad,Math.Max(Px(350),Math.Min(Px(510),header.Width)));
  var content=new Panel{Font=uiFont,BackColor=Color.White,ForeColor=Navy,Size=new Size(width,1)};
  var title=new Label{Text=grid.Columns[col].HeaderText+Assets.T("GridMulti"),UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
  var find=new TextBox{AccessibleName=Assets.T("GridFind"),BorderStyle=BorderStyle.FixedSingle};
  var list=new ListBox{SelectionMode=SelectionMode.MultiSimple,IntegralHeight=false,HorizontalScrollbar=true,
   BorderStyle=BorderStyle.FixedSingle,AccessibleName=grid.Columns[col].HeaderText};
  var apply=new Button{Text=Assets.T("ReviewUI561"),UseVisualStyleBackColor=true};
  var clear=new Button{Text=Assets.T("GridClear"),Enabled=current!=null,UseVisualStyleBackColor=true};
  content.Controls.AddRange(new Control[]{title,find,list,clear,apply});
  int inner=width-pad*2;
  title.SetBounds(pad,gap,inner,uiFont.Height+gap);
  find.SetBounds(pad,title.Bottom+gap,inner,find.PreferredHeight);
  int rows=Math.Max(2,Math.Min(10,items.Length));
  // ItemHeight uses a fixed fallback until the native list has its font.
  list.CreateControl();
  int itemHeight=list.ItemHeight;
  int maxH=Math.Max(itemHeight*2,screen.Height-find.Bottom-buttonH-6*pad);
  list.SetBounds(pad,find.Bottom+gap,inner,Math.Min(maxH,rows*itemHeight+SystemInformation.HorizontalScrollBarHeight+4));
  int y=list.Bottom+pad,bw=(inner-gap)/2;
  clear.SetBounds(pad,y,bw,buttonH);
  apply.SetBounds(clear.Right+gap,y,inner-bw-gap,buttonH);
  content.Height=apply.Bottom+pad;
  var host=new ToolStripControlHost(content){AutoSize=false,Size=content.Size,Margin=Padding.Empty,Padding=Padding.Empty};
  var popup=new ToolStripDropDown{Padding=new Padding(1),Font=uiFont};
  popup.Items.Add(host);
  bool filling=false;
  Action fill=()=>{
   filling=true;list.BeginUpdate();
   try{
    list.Items.Clear();
    string search=find.Text.Trim();
    foreach(var item in items){
     if(search.Length!=0&&item.ToString().IndexOf(search,StringComparison.OrdinalIgnoreCase)<0)continue;
     int index=list.Items.Add(item);
     if(selected.Contains(item.Value))list.SetSelected(index,true);
    }
    if(list.Items.Count>0)list.TopIndex=0;
   }finally{list.EndUpdate();filling=false;}
  };
  Action update=()=>{
   apply.Enabled=selected.Count>0;
   apply.Text=Assets.T("ReviewUI561")+(selected.Count>0?" ("+selected.Count+")":"");
  };
  list.SelectedIndexChanged+=delegate{
   if(filling)return;
   foreach(FilterItem item in list.Items)selected.Remove(item.Value);
   foreach(FilterItem item in list.SelectedItems)selected.Add(item.Value);
   update();
  };
  find.TextChanged+=delegate{fill();};
  find.KeyDown+=(s,k)=>{if(k.KeyCode==Keys.Down){k.SuppressKeyPress=true;list.Focus();}};
  Action finish=()=>{
   popup.Close();
   FilterTasks();
  };
  apply.Click+=delegate{taskFilters[col]=new HashSet<string>(selected);finish();};
  clear.Click+=delegate{taskFilters.Remove(col);finish();};
  list.KeyDown+=(s,k)=>{if(k.KeyCode==Keys.Enter&&apply.Enabled){k.SuppressKeyPress=true;apply.PerformClick();}};
  // WinForms still accesses the drop-down after raising Closed. Release it
  // on the next UI turn, including dismissal by Escape or an outside click.
  popup.Closed+=delegate{
   filling=true;
   if(IsHandleCreated&&!Disposing&&!IsDisposed)BeginInvoke((Action)popup.Dispose);
  };
  fill();update();
  popup.Show(grid,new Point(header.Left,header.Bottom));
  if(popup.Visible&&!filling)find.Focus();
 }
}

