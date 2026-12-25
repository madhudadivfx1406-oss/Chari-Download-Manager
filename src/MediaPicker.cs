using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed class MediaPicker : Form {
 public MediaChoice Choice;
 public string VideoTitle;
 readonly CancellationTokenSource cancel=new CancellationTokenSource();
 public MediaPicker(string id){
  Text="Chari  |  Save YouTube file";Size=new Size(560,450);MinimumSize=Size;
  StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16)};
  panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  panel.RowStyles.Add(new RowStyle(SizeType.Absolute,72));
  panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  panel.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
  var header=new Label{Text="Checking available formats...",Dock=DockStyle.Fill,AutoEllipsis=true,UseMnemonic=false};
  var list=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
  var controls=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,Dock=DockStyle.Fill};
  var next=new Button{Text="Choose folder",Enabled=false,Width=138,Height=35};
  var stop=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=90,Height=35};
  next.Click+=(s,e)=>{Choice=list.SelectedItem as MediaChoice;if(Choice!=null)DialogResult=DialogResult.OK;};
  list.DoubleClick+=(s,e)=>next.PerformClick();
  controls.Controls.Add(next);controls.Controls.Add(stop);
  panel.Controls.Add(header,0,0);panel.Controls.Add(list,0,1);panel.Controls.Add(controls,0,2);Controls.Add(panel);
  AcceptButton=next;CancelButton=stop;FormClosed+=(s,e)=>cancel.Cancel();
  Shown+=async (s,e)=>{
   try{
    var menu=await Task.Run(()=>YouTube.Inspect(id,cancel.Token));
    if(cancel.IsCancellationRequested)return;
    header.Text=VideoTitle=menu.title;
    foreach(var item in menu.rows)list.Items.Add(item);
    list.SelectedIndex=0;next.Enabled=true;
   }catch(Exception ex){if(!cancel.IsCancellationRequested)header.Text=ex.Message;}
  };
 }
}
