using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 readonly List<Label> helpTitles=new List<Label>();

 Control HelpPage(){
  var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White};
  var table=new TableLayoutPanel{
   Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
   ColumnCount=2,RowCount=0,Padding=new Padding(24,5,24,5)
  };
  table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  // Accept LF, CRLF and mixed line endings in the embedded guide.
  var sections=("프로그램 버전\n"+Edition.VersionInfo+"\n\n"+Resource("Help.txt")).Replace("\r\n","\n").Replace('\r','\n')
       .Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries);
  foreach(var section in sections){
   var lines=section.Trim().Split('\n');
   if(lines.Length<2)continue;
   if(table.RowCount>0){
    var rule=new Panel{Dock=DockStyle.Top,BackColor=Color.FromArgb(218,229,235),Height=1,Margin=Padding.Empty};
    table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    table.Controls.Add(rule,0,table.RowCount++);
    table.SetColumnSpan(rule,2);
   }
   var headingLabel=new Label{
    AutoSize=true,UseMnemonic=false,ForeColor=Teal,Margin=new Padding(0,14,34,14),
    Text=(helpTitles.Count+1).ToString("00")+"   "+lines[0]
   };
   helpTitles.Add(headingLabel);
   var body=new Label{
    AutoSize=true,Dock=DockStyle.Fill,UseMnemonic=false,ForeColor=Navy,Margin=new Padding(0,14,0,14),
    Text=String.Join(Environment.NewLine,lines,1,lines.Length-1)
   };
   table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   int row=table.RowCount++;
   table.Controls.Add(headingLabel,0,row);
   table.Controls.Add(body,1,row);
  }
  scroll.Controls.Add(table);
  return scroll;
 }
}
