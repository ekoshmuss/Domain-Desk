using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
partial class Desk{
 class ServerTile:Control{
  public Server Source;
  public Reading Data=new Reading();
  public bool Busy;
  int slots;
  public ServerTile(Server s){Source=s;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;Margin=new Padding(0,0,0,Px(12));Height=138;}
  public void Display(Reading value){Data=value;Adapt(Width);Invalidate();}
  public void Adapt(int w){
   slots=Dip(w)>=1010?3:2;
   int rows=Math.Max(1,(Data.Disks.Count+slots-1)/slots);
   Size=new Size(w,Px(128+(rows-1)*97+(Data.Error!=""||Data.Warning!=""?32:0)));
  }
  static Color Usage(double? n,Color baseColor){return n>=90?coral:n>=75?Color.FromArgb(245,161,62):baseColor;}
  static void Gauge(Graphics g,int x,int y,int w,string caption,double? number,string sub,Color color){
   Box(g,Color.White,x,y,w,98,13);
   int left=x+w/2-24;
   using(var pen=new Pen(pale,5))g.DrawEllipse(pen,left,y+10,48,48);
   if(number.HasValue&&number>0)using(var pen=new Pen(Usage(number,color),5)){
    pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,left,y+10,48,48,-90,(float)(number.Value*3.6));
   }
   Txt(g,number.HasValue?number.Value.ToString("0")+"%":"—",strong,ink,x,y+11,w,47,true);
   Txt(g,caption,strong,ink,x+2,y+61,w-4,18,true);Txt(g,sub,mini,blue,x+2,y+78,w-4,18,true);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int w=Width-4;
   if(w<480||slots==0)return;
   Shadow(g,0,0,w,Height-4,18);
   Box(g,pale,0,0,w,Height-4,18);
   int label=Math.Min(279,(int)(w*.252)),meter=Math.Min(158,(int)(w*.155)),x=14;
   var live=Data.Available;Color hue=live==true?aqua:live==false?coral:lav;
   Box(g,live==true?Color.FromArgb(191,242,237):live==false?Color.FromArgb(255,218,214):Color.FromArgb(218,211,252),x,13,label,98,13);
   Txt(g,Source.Name,strong,ink,x+10,20,label-20,21,true);
   Txt(g,String.IsNullOrEmpty(Data.Target)?(Source.Address==""?Source.Domain:Source.Address):Data.Target,mini,ink,x+7,42,label-14,19,true);
   Box(g,hue,x+label/2-55,65,110,22,11);
   Txt(g,live==true?"Доступен":live==false?"Недоступен":"Проверка…",strong,Color.White,x+label/2-55,65,110,22,true);
   Txt(g,Busy?"Обновление…":Data.Time==default(DateTime)?"LDAP":"LDAP   •   "+Data.Time.ToString("HH:mm:ss"),mini,ink,x,89,label,19,true);
   x+=label+10;
   Gauge(g,x,13,meter,"Процессор",Data.Cpu,"Загрузка",aqua);x+=meter+10;
   Gauge(g,x,13,meter,"Память",Data.Memory,Data.Memory.HasValue?Storage(Data.Total-Data.Free)+" / "+Storage(Data.Total):"ОЗУ",lav);x+=meter+10;
   int remain=w-x-14,cols=Math.Min(slots,Math.Max(1,Data.Disks.Count));
   if(Data.Disks.Count==0){
    Box(g,Color.White,x,13,remain,98,13);
    Txt(g,"\uEDA2",symbol,lav,x,25,remain,30,true);
    Txt(g,Busy?"Чтение метрик…":"Нет данных о дисках",normal,ink,x,55,remain,32,true);
   }
   for(int i=0;i<Data.Disks.Count;i++){
    var disk=Data.Disks[i];int width=(remain+8)/cols-8,left=x+(i%cols)*(width+8),top=13+i/cols*97;
    Box(g,Color.White,left,top,width,94,12);
    Txt(g,"Диск "+disk.Name,strong,ink,left+8,top+5,width-58,22);
    Txt(g,disk.Used.ToString("0")+"%",strong,blue,left+width-49,top+5,45,22,true);
    Box(g,pale,left+9,top+31,width-18,7,4);Box(g,Usage(disk.Used,mint),left+9,top+31,(int)((width-18)*disk.Used/100),7,4);
    Txt(g,Storage(disk.Size-disk.Free)+" / "+Storage(disk.Size),mini,ink,left+8,top+42,width-12,21);
    Txt(g,"Активность  "+(disk.Busy.HasValue?disk.Busy.Value.ToString("0")+"%":"—"),mini,blue,left+8,top+65,width-12,19);
   }
   if(Data.Error!=""||Data.Warning!="")Txt(g,Data.Error!=""?Data.Error:Data.Warning,normal,ink,20,Height-37,w-40,25);
  }
 }
}
