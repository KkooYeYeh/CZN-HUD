using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Candidate=SeasonBook.Candidate;
using Resolution=SeasonBook.Resolution;

partial class Guide {
 const string ReviewGlyph="\uE8AB";
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 static Icon ReviewIcon(){
  using(var image=new Bitmap(48,48))
  using(var g=Graphics.FromImage(image))
  using(var font=new Font("Segoe MDL2 Assets",41,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(Teal)){
   g.DrawString(ReviewGlyph,font,brush,new RectangleF(2,1,46,47),StringFormat.GenericTypographic);
   var handle=image.GetHicon();
   try{return (Icon)Icon.FromHandle(handle).Clone();}finally{DestroyIcon(handle);}
  }
 }
 sealed class ReviewCard:RadioButton {
  readonly Guide owner;
  readonly int pad;
  string[] data,other;
  static readonly Color muted=Palette.B16.C("muted");
  const TextFormatFlags wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
  public ReviewCard(Guide guide,string title){
   owner=guide;pad=guide.Px(15);Text=title;AccessibleName=title;AutoSize=false;
   Cursor=SystemPointer.Hand;DoubleBuffered=true;SetStyle(ControlStyles.UserPaint,true);
  }
  public int Measure(string[] row,string[] compare,int width){
   data=row;other=compare;
   AccessibleDescription=String.Join("  ",row.Skip(1));
   Invalidate();return Content(null,width);
  }
  int Content(Graphics g,int width){
   int line=Font.Height,y=line+pad*2;
   int label=Math.Max(owner.Px(106),TextRenderer.MeasureText(Assets.T("Core188"),Font).Width+pad);
   if(g!=null){
    int d=line-2;
    var circle=new Rectangle(pad,pad+1,d,d);
    using(var pen=new Pen(Checked?Teal:Edge,Math.Max(1,owner.Px(2))))g.DrawEllipse(pen,circle);
    if(Checked)using(var brush=new SolidBrush(Teal))g.FillEllipse(brush,Rectangle.Inflate(circle,-d/4,-d/4));
    TextRenderer.DrawText(g,Text,owner.bold,new Rectangle(2*pad+d,0,width-d-3*pad,y),Checked?Teal:Navy,LineFlags);
    using(var pen=new Pen(Edge))g.DrawLine(pen,pad,y,width-pad,y);
   }
   y+=pad/2;
   for(int j=1;j<data.Length;j++){
    bool diff=data[j]!=other[j];
    if(j>4&&!diff)continue;
    bool block=j>=4;
    int inset=diff?pad+owner.Px(8):pad;
    string value=data[j]==""?"—":data[j];
    string field=j==4?Assets.T("ReviewUI546"):TaskBook.Header[j];
    int start=inset+(block?0:label),space=Math.Max(1,width-inset-start);
    int h=Math.Max(line,TextRenderer.MeasureText(value,Font,new Size(space,Int32.MaxValue),wrap).Height);
    int total=h+pad+(block?line+pad/3:0);
    if(g!=null){
     if(diff)using(var brush=new SolidBrush(Palette.B16.C("diff")))g.FillRectangle(brush,pad,y,width-pad*2,total);
     TextRenderer.DrawText(g,field,Font,new Point(inset,y+pad/2),muted,TextFormatFlags.NoPadding);
     TextRenderer.DrawText(g,value,Font,new Rectangle(start,y+total-pad/2-h,space,h),Navy,wrap);
    }
    y+=total;
   }
   return y+pad;
  }
  protected override void OnPaint(PaintEventArgs e){
   if(data==null||Width<10)return;
   var g=e.Graphics;g.Clear(Palette.B16.C("bg"));g.SmoothingMode=SmoothingMode.AntiAlias;
   int inset=Math.Max(2,owner.Px(2));
   using(var shape=Round(Rectangle.Inflate(ClientRectangle,-inset,-inset),owner.Px(8)))
   using(var back=new SolidBrush(Checked?Palette.B16.C("selected"):Palette.B16.C("bg")))
   using(var pen=new Pen(Checked?Teal:Edge,Math.Max(1,owner.Px(Checked?2:1)))){
    g.FillPath(back,shape);g.DrawPath(pen,shape);
   }
   Content(g,Width);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-inset*3,-inset*3));
  }
 }

 Form ReviewDialog(List<Candidate> items){
  var form=Popup(items[0].Season+Assets.T("ReviewUI547"),922,Math.Max(520,496+(BodyPixels-14)*15));
  var icon=ReviewIcon();form.Icon=icon;form.Disposed+=delegate{icon.Dispose();};
  form.BackColor=Palette.B16.C("bg");
  var body=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(Px(692),Px(426))};
  form.Controls.Add(body);
  Func<string,Label> label=s=>new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
  var titleRow=label("");titleRow.Font=heading;
  var reason=label("");var choose=Combo(new string[0],Px(550),-1);choose.AccessibleName=Assets.T("ReviewUI548");
  var scroll=new Panel{AutoScroll=true,TabIndex=1};
  var user=new ReviewCard(this,Assets.T("ReviewUI549"));var updated=new ReviewCard(this,Assets.T("ReviewUI550"));
  scroll.Controls.AddRange(new Control[]{user,updated});
  var note=label(Assets.T("ReviewUI551"));note.BackColor=Mint;note.ForeColor=DarkMint;
  var counter=label("");var hint=label(Assets.T("ReviewUI552"));
  hint.TextAlign=ContentAlignment.MiddleRight;hint.ForeColor=Palette.B16.C("hint");
  var list=ReadOnlyGrid(Assets.T("ReviewUI553"),Assets.T("ReviewUI554"),Assets.T("ReviewUI555"));list.Dock=DockStyle.None;
  var cards=new Control[]{reason,scroll,note};
  int index=0,option=0;bool showingList=false,fromList=false,loading=false,layout=false;
  Action showList=null,showCard=null,arrange=null;
  Action<Resolution> decide=resolution=>{
   var item=items[index];
   if(items.Any(c=>c!=item&&c.Touched&&c.Options[c.Selected].Key==item.Options[option].Key))
    throw new InvalidOperationException(Assets.T("ReviewUI556"));
   item.Choose(resolution,option);
   if(!fromList){
    int next=items.FindIndex(c=>!c.Touched&&c.Decision==Resolution.Later);
    if(next>=0){index=next;showCard();return;}
   }
   showList();
  };
  var prev=B("◀",()=>{index--;showCard();});prev.AccessibleName=Assets.T("ReviewUI557");
  var menu=B("☰",()=>showList());menu.AccessibleName=Assets.T("ReviewUI558");
  var nextButton=B("▶",()=>{index++;showCard();});nextButton.AccessibleName=Assets.T("ReviewUI559");
  var later=B(Assets.T("ReviewUI560"),()=>decide(Resolution.Later));
  var apply=B(Assets.T("ReviewUI561"),()=>decide(user.Checked?Resolution.User:Resolution.Official),true);
  ((StyledButton)apply).TopBar=true;
  var close=B(Assets.T("Choices169"),form.Close);
  body.Controls.AddRange(new Control[]{titleRow,reason,choose,scroll,note,prev,menu,nextButton,later,apply,counter,hint,list,close});
  StyleControls(form);
  foreach(var b in body.Controls.OfType<Button>())b.AutoSize=false;
  Action enable=()=>apply.Enabled=user.Checked||updated.Checked;
  user.CheckedChanged+=delegate{enable();};updated.CheckedChanged+=delegate{enable();};
  arrange=()=>{
   if(layout||body.IsDisposed)return;
   layout=true;
   try{
    int w=body.ClientSize.Width,h=body.ClientSize.Height,unit=uiFont.Height,gap=Px(10),bh=Math.Max(Px(40),unit+Px(12));
    int bottom=h-unit-gap,by=bottom-bh-gap,top=heading.Height+gap;
    titleRow.SetBounds(0,0,w,top);
    int split=Math.Max(w/4,w-TextRenderer.MeasureText(hint.Text,hint.Font).Width-gap);
    counter.SetBounds(0,bottom,split,h-bottom);hint.SetBounds(split,bottom,w-split,h-bottom);
    if(showingList){
     list.SetBounds(0,top+gap,w,by-top-2*gap);
     close.SetBounds(w-Px(115),by,Px(115),bh);return;
    }
    reason.SetBounds(0,top,w,unit+gap);top+=unit+2*gap;
    var item=items[index];var local=item.Options[option].Value;
    if(item.Options.Length>1){choose.SetBounds(0,top,w,choose.Height);top+=choose.Height+gap;}
    note.SetBounds(0,by-bh-2*gap,w,bh);
    scroll.SetBounds(0,top,w,Math.Max(bh,note.Top-gap-top));
    int width=(w-Px(16))/2;
    Func<int,int> measure=n=>Math.Max(user.Measure(local,item.Official,n),updated.Measure(item.Official,local,n));
    int height=measure(width);
    if(height>scroll.Height){width-=SystemInformation.VerticalScrollBarWidth/2+1;height=measure(width);}
    height=Math.Max(height,Math.Min(scroll.Height,height+Px(12)));
    scroll.AutoScrollPosition=Point.Empty;
    user.SetBounds(0,0,width,height);updated.SetBounds(width+Px(16),0,width,height);
    scroll.AutoScrollMinSize=new Size(0,height);
    prev.SetBounds(0,by,bh,bh);menu.SetBounds(bh+gap,by,bh,bh);nextButton.SetBounds(2*(bh+gap),by,bh,bh);
    apply.SetBounds(w-Px(120),by,Px(120),bh);
    int lw=Math.Max(Px(152),later.GetPreferredSize(Size.Empty).Width);
    later.SetBounds(apply.Left-gap-lw,by,lw,bh);
   }finally{layout=false;}
  };
  Action describe=()=>{
   var item=items[index];var row=item.Options[option].Value;
   var changed=Enumerable.Range(1,7).Where(i=>row[i]!=item.Official[i]).Select(i=>i==4?Assets.T("ReviewUI546"):TaskBook.Header[i]).ToArray();
   reason.Text=changed.Length==1&&row[4]!=item.Official[4]?Assets.T("ReviewUI562"):
    changed.Length==0?Assets.T("ReviewUI563"):Assets.T("ReviewUI564")+String.Join(", ",changed);
   user.Checked=item.Decision==Resolution.User;updated.Checked=item.Decision==Resolution.Official;
   enable();arrange();
  };
  choose.SelectedIndexChanged+=delegate{
   if(loading||choose.SelectedIndex<0)return;
   option=choose.SelectedIndex;describe();
   if(option!=items[index].Selected)user.Checked=updated.Checked=false;
  };
  showCard=()=>{
   showingList=false;var item=items[index];
   list.Visible=close.Visible=false;
   foreach(var ctl in cards)ctl.Visible=true;
   prev.Visible=menu.Visible=nextButton.Visible=later.Visible=apply.Visible=true;
   titleRow.Text=Assets.T("ReviewUI565");
   counter.Text=(index+1)+" / "+items.Count+Assets.T("ReviewUI566")+items.Count(c=>!c.Touched&&c.Decision==Resolution.Later)+Assets.T("Guide323");
   prev.Enabled=index>0;nextButton.Enabled=index+1<items.Count;
   loading=true;choose.Items.Clear();
   foreach(var pair in item.Options)choose.Items.Add(pair.Value[3]+"  ·  "+pair.Value[4]+(pair.Value[0]=="1"?Assets.T("ReviewUI567"):""));
   choose.Visible=item.Options.Length>1;option=choose.SelectedIndex=item.Selected;
   loading=false;describe();
  };
  showList=()=>{
   showingList=true;
   foreach(var ctl in cards)ctl.Visible=false;
   prev.Visible=menu.Visible=nextButton.Visible=later.Visible=apply.Visible=choose.Visible=false;
   list.Visible=close.Visible=true;titleRow.Text=Assets.T("ReviewUI568");
   counter.Text=Assets.T("ReviewUI569")+items.Count(c=>c.Decision==Resolution.Later)+" / "+items.Count;
   list.Rows.Clear();
   foreach(var item in items.OrderBy(c=>c.Decision!=Resolution.Later)){
    var state=item.Decision==Resolution.Later?Assets.T("Choices059"):item.Decision==Resolution.User?user.Text:updated.Text;
    int row=list.Rows.Add(item.Official[3],state,String.IsNullOrEmpty(item.Date)?"—":item.Date);
    list.Rows[row].Tag=item;
   }
   list.ClearSelection();arrange();
  };
  Action<int> visit=i=>{
   if(i<0)return;
   index=items.IndexOf((Candidate)list.Rows[i].Tag);fromList=true;showCard();
  };
  list.CellClick+=(s,e)=>visit(e.RowIndex);
  list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&list.CurrentRow!=null){e.SuppressKeyPress=true;visit(list.CurrentRow.Index);}};
  body.Resize+=delegate{arrange();};
  form.Shown+=delegate{arrange();};
  index=items.FindIndex(c=>c.Decision==Resolution.Later);
  if(index<0)showList();else showCard();
  return form;
 }
}
