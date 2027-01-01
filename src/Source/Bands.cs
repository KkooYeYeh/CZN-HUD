using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Guide {
 abstract class AdaptivePanel:Panel{
  protected Guide owner;
  protected int P(int n){return owner.Px(n);}
  protected readonly List<Rectangle> lines=new List<Rectangle>();
  protected AdaptivePanel(Guide form){
   owner=form;Margin=Padding.Empty;Dock=DockStyle.Fill;DoubleBuffered=true;BackColor=Color.White;
   AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
  }
  protected abstract int Arrange(int width,bool draw);
  protected int RowHeight(int height){
   foreach(Control c in Controls)if(c is OptionBox)height=Math.Max(height,((OptionBox)c).MinimumRowHeight);
   return height;
  }
  protected int Natural(Control c){
   var b=c as StyledButton;if(b!=null)return b.ContentWidth+P(10);
   if(c is Label)return String.IsNullOrEmpty(c.Text)?0:TextRenderer.MeasureText(c.Text,c.Font).Width+P(4);
   if(c is SearchBox)return P(205);
   if(c is CheckBox)return c.GetPreferredSize(Size.Empty).Width;
   var combo=c as ComboBox;
   if(combo!=null&&c.Parent is OptionsPanel)
    return Math.Max(P(74),combo.Items.Cast<object>().Select(o=>TextRenderer.MeasureText(combo.GetItemText(o),c.Font).Width).DefaultIfEmpty(0).Max()+P(38));
   return c.Width;
  }
  protected void Put(Control c,int x,int y,int w,int h){
   int height=c is ComboBox||c is TextBox||c is NumericUpDown?c.Height:h;
   c.SetBounds(x,y+(h-height)/2,Math.Max(0,w),height);
  }
  public override Size GetPreferredSize(Size proposed){
   int w=proposed.Width;
   if(w<200||w>30000)w=Parent==null?Width:Parent.ClientSize.Width;
   return new Size(w,Arrange(w,false));
  }
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(Width<200||owner==null)return;
   lines.Clear();Arrange(Width,true);Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);using(var pen=new Pen(Enabled?Palette.B13.C("edge"):InactiveEdge,Math.Max(1,P(1))))
    foreach(var line in lines)e.Graphics.DrawLine(pen,line.Left,line.Top,line.Right,line.Bottom);
  }
 }
 sealed class OptionsPanel:AdaptivePanel{
  readonly Control[][][] cells;
  readonly Label[] labels;
  public OptionsPanel(Guide form,string[] names,Control[][] items):base(form){
   SuspendLayout();labels=names.Select(Caption).ToArray();
   cells=items.Select(row=>row.Select(c=>c is FlowLayoutPanel?c.Controls.Cast<Control>().ToArray():new[]{c}).ToArray()).ToArray();
   foreach(var c in labels.Cast<Control>().Concat(cells.SelectMany(row=>row).SelectMany(group=>group))){
    c.Dock=DockStyle.None;c.Margin=Padding.Empty;c.AutoSize=false;
    Controls.Add(c);
   }
   foreach(var bar in items.SelectMany(row=>row).OfType<FlowLayoutPanel>())bar.Dispose();
   ResumeLayout();
  }
  protected override int Arrange(int width,bool draw){
   if(cells==null||labels==null)return 0;
   bool nav=cells.Length==2;
   int n=cells[0].Length,gap=P(9),inset=P(nav?13:7),y=1;
   int caption=Math.Max(P(124),labels.Max(c=>Natural(c))+P(24)),space=Math.Max(1,width-caption-2);
   Func<Control[],int> measure=a=>a.Sum(c=>Natural(c))+(a.Length-1)*gap;
   int[] widths=Enumerable.Range(0,n).Select(j=>Math.Max(measure(cells[0][j]),measure(cells[1][j]))+2*inset).ToArray();
   if(!nav&&widths.Sum()>space){
    int trim=Math.Min(P(4),(widths.Sum()-space+2*n-1)/(2*n));
    inset-=trim;
    for(int i=0;i<n;i++)widths[i]-=trim*2;
   }
   if(widths.Sum()<=space){
    int spare=space-widths.Sum();
    if(nav){
     int first=Math.Min(spare,Math.Max(0,(int)(space*.36)-widths[0]));
     widths[0]+=first;spare-=first;
     widths[1]+=spare/2;widths[2]+=spare-spare/2;
    }else{
     for(int i=0;i<n;i++)widths[i]+=spare/n;
     widths[n-1]+=space-widths.Sum();
    }
   }
   int rowHeight=RowHeight(Math.Max(P(Palette.B13.I(nav?"routeHeight":"taskHeight")),Font.Height+P(nav?24:17)));
   for(int i=0;i<cells.Length;i++){
    int start=y,x=caption+1;
    for(int j=0;j<cells[i].Length;j++){
     var group=cells[i][j];int allocated=cells[i].Length==1?space:widths[j];
     if(x>caption+1&&x+allocated>width-1){y+=rowHeight;x=caption+1;}
     if(nav&&draw&&x>caption+1)lines.Add(new Rectangle(x,y,0,rowHeight));
     int content=x+inset;
     for(int k=0;k<group.Length;k++){
      var c=group[k];int w=Natural(c);
      if(nav&&i==0&&k==1)w=Math.Max(w,x+allocated-inset-content);
      if(i>=2&&k==0&&widths.Sum()<=space)w=Math.Max(w,widths[0]-gap);
      if(content+w>width-1&&k>0){y+=rowHeight;content=caption+1+inset;}
      if(draw)Put(c,content,y,w,rowHeight-1);
      content+=w+gap;
     }
     x+=allocated;
    }
    y+=rowHeight;
    if(draw){
     labels[i].SetBounds(1,start,caption-1,y-start-1);
     lines.Add(new Rectangle(0,y-1,width-1,0));
    }
   }
   if(draw){
    lines.Add(new Rectangle(0,0,width-1,0));lines.Add(new Rectangle(0,0,0,y-1));
    lines.Add(new Rectangle(width-1,0,0,y-1));
    if(nav)lines.Add(new Rectangle(caption,0,0,y-1));
   }
   return y;
  }
 }
 Control Band(string kind,params Control[] children){return new ActionBand(this,kind,children);}
 sealed class ActionBand:AdaptivePanel{
  readonly string role;
  readonly Control[] items;
  public ActionBand(Guide form,string kind,Control[] children):base(form){
   SuspendLayout();items=children;role=kind;
   foreach(var c in items){
    c.Dock=DockStyle.None;c.Margin=Padding.Empty;c.AutoSize=false;
    Controls.Add(c);
    if(c is Label||c is Button)c.TextChanged+=delegate{PerformLayout();if(Parent!=null)Parent.PerformLayout();};
   }
   ResumeLayout();
  }
  protected override int Arrange(int width,bool draw){
   if(items==null)return 0;
   bool map=role=="map",events=role=="events",manage=role=="manage";
   int gap=P(manage?4:events?14:7),h=RowHeight(Math.Max(P(37),Font.Height+P(13))),x=0,y=P(map?32:events?18:5);
   if(map&&draw)lines.Add(new Rectangle(0,y-P(10),width,0));
   int[] sizes=items.Select(c=>Natural(c)).ToArray();
   if(events)sizes[0]=P(205);
   if(map)sizes[3]=((ComboBox)items[3]).DropDownWidth;
   int used=sizes.Sum()+gap*(sizes.Count(v=>v>0)-1);
   if(map&&used>width){
    int trim=Math.Min(used-width,P(4));
    sizes[3]-=trim;used-=trim;
    gap=P(4);
    used=sizes.Sum()+gap*(sizes.Length-1);
    if(used>width)for(int i=0;i<items.Length;i++)if(items[i] is Button){sizes[i]-=P(4);used-=P(4);}
   }
   int free=Math.Max(0,width-used);
   if(!events){
    int buttons=items.Count(c=>c is Button);
    int extra=Math.Min(P(22),free/(buttons+2));
    for(int i=0;i<sizes.Length;i++)if(items[i] is Button){sizes[i]+=extra;free-=extra;}
   }else{
    int extra=Math.Min(P(23),free/4);
    for(int i=1;i<sizes.Length;i++){sizes[i]+=extra;free-=extra;}
   }
   for(int i=0;i<items.Length;i++){
    var c=items[i];int w=sizes[i];
    if(w==0){if(draw)c.Width=0;continue;}
    bool split=(map&&i==4)||(manage&&i==3)||(role=="edits"&&i==2);
    int separation=split?Math.Min(free,P(22)):0;free-=separation;
    if(x>0&&x+w+separation>width){x=0;y+=h+P(5);separation=0;}
    if(split&&draw&&x>0&&separation>=P(6))lines.Add(new Rectangle(x-gap/2+separation/2,y+P(3),0,h-P(6)));
    x+=separation;
    if(i==items.Length-1&&(events||map||manage))x=Math.Max(x,width-w);
    if(draw)Put(c,x,y,w,h);
    x+=w+gap;
   }
   return y+h+P(manage?5:10);
  }
 }
}
