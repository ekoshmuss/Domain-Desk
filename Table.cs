using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Desk{
 class Table:Control{
  public List<ListViewItem> Items=new List<ListViewItem>();
  public int Start,Selected=-1,PageSize=10;
  public int End{get{return Math.Min(Items.Count,Start+PageSize);}}
  public ListViewItem Pick{get{return Selected>=0&&Selected<Items.Count?Items[Selected]:null;}}
  public string[] Titles;public int[] Weights;
  public string[] Icons=new string[0],Hints=new string[0];
  public Func<int,int,bool> Allowed=(row,col)=>true;
  public Action<int,int> ActionClick;

  public Action<int,Point> Open;
  public Action HeaderChanged;
  public int IpOrder;
  public string NetworkFilter="";
  public bool NeedsStates{get{return IpOrder!=0||NetworkFilter!="";}}
  public bool Collecting;
  int HeaderAt(int x){
   if(HeaderChanged==null)return -1;
   int left=41,room=ActionLeft-left;
   for(int j=0;j<Weights.Length;j++){
    int right=left+room*Weights[j]/100;
    if(x>=left&&x<right)return j==2||j==3?j:-1;
    left=right;
   }
   return -1;
  }
  public void CycleIP(){
   IpOrder=IpOrder==0?1:IpOrder==1?-1:0;HeaderChanged();
  }
  public void SetNetwork(string filter){NetworkFilter=filter;HeaderChanged();}
  void NetworkMenu(int x){
   var menu=new DeskMenu{Font=normal,ForeColor=ink};
   foreach(var name in new[]{"Все"}.Concat(networkNames)){
    string filter=name=="Все"?"":name;
    var option=new ToolStripMenuItem(name){Checked=filter==NetworkFilter};
    option.Click+=delegate{SetNetwork(filter);};menu.Items.Add(option);
   }
   menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
   menu.Show(this,new Point(Px(x),Px(Header)));
  }
  public bool Devices,Accounts,DirectoryUsers;
  public Func<string,bool> Starred;
  int hover=-1;
  const int Header=46;
  int Footer{get{return Devices?32:46;}}
  int LastStart{get{return Math.Max(0,Items.Count-PageSize);}}
  int TrackHeight{get{return Math.Max(1,Dip(Height)-Header-Footer-17);}}
  int ThumbHeight{get{return Math.Min(TrackHeight,Math.Max(32,(int)((long)TrackHeight*PageSize/Math.Max(1,Items.Count))));}}
  int ThumbTop{get{return Header+6+(int)Math.Round((TrackHeight-ThumbHeight)*(double)Start/Math.Max(1,LastStart));}}
  int drag=-1,wheel;
  bool OnTrack(int x,int y){return Devices&&LastStart>0&&x>=Dip(Width)-21&&y>=Header&&y<Dip(Height)-Footer-5;}
  void ScrollRows(int offset){
   Start=Math.Max(0,Math.Min(LastStart,offset));hover=-1;
   if(Selected<Start||Selected>=End)Selected=-1;
   Invalidate();
  }
  int RowHeight{get{return Math.Max(32,(Dip(Height)-Header-Footer-5)/PageSize);}}
  public Table(string[] titles,int[] weights){
   Titles=titles;Weights=weights;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;Dock=DockStyle.Fill;TabStop=true;
  }

  public void BeginUpdate(){Selected=-1;hover=-1;}
  public void EndUpdate(){if(Devices)Start=Math.Max(0,Math.Min(Start,LastStart));else if(Start>=Items.Count)Start=0;Invalidate();}
  protected override void OnResize(EventArgs e){
   base.OnResize(e);int size=Math.Max(1,Math.Min(Devices?100:30,(Dip(Height)-Header-Footer-5)/40));
   if(size!=PageSize){PageSize=size;if(Devices){ScrollRows(Start);return;}Start=Math.Max(0,Selected>=0?Selected/size*size:Start/size*size);}
  }
  int Slot{get{return Dip(Width)<940?29:33;}}
  int ActionLeft{get{return Dip(Width)-Icons.Length*Slot-(Devices?24:13);}}
  int At(int y){return y<Header||y>=Dip(Height)-Footer-5?-1:Start+(y-Header)/RowHeight;}
  int IconAt(int x){return x<ActionLeft?-1:(x-ActionLeft)/Slot;}
  void Step(int page){Start=Math.Max(0,Math.Min(Math.Max(0,Items.Count-1)/PageSize,page))*PageSize;Selected=-1;hover=-1;Invalidate();}
  protected override void OnMouseWheel(MouseEventArgs e){
   if(!Devices){Step(Start/PageSize-Math.Sign(e.Delta));return;}
   wheel+=e.Delta;
   int lines=SystemInformation.MouseWheelScrollLines;
   int delta=wheel/120;wheel%=120;
   if(delta!=0)ScrollRows(Start-delta*(lines<0?PageSize:lines));
  }
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=-1;base.OnMouseCaptureChanged(e);}
  protected override void OnMouseUp(MouseEventArgs e){drag=-1;Capture=false;base.OnMouseUp(e);}
  protected override void OnMouseMove(MouseEventArgs e){
   if(drag>=0&&Capture){
    double fraction=(Dip(e.Y)-Header-6-drag)/(double)Math.Max(1,TrackHeight-ThumbHeight);
    ScrollRows((int)Math.Round(Math.Min(1,Math.Max(0,fraction))*LastStart));return;
   }
   if(OnTrack(Dip(e.X),Dip(e.Y))){if(hover!=-1){hover=-1;Invalidate();}Cursor=Cursors.Default;return;}
   int r=At(Dip(e.Y));if(r>=End)r=-1;
   if(hover!=r){hover=r;Invalidate();}
   int col=IconAt(Dip(e.X));
   bool button=r>=0&&col>=0&&col<Icons.Length;
   Cursor=button||(Dip(e.Y)<Header&&HeaderAt(Dip(e.X))>=0)||(!Devices&&Dip(e.Y)>Dip(Height)-Footer)?Cursors.Hand:Cursors.Default;
  }
  protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   Focus();
   if(Dip(e.Y)<Header){
    if(e.Clicks==1){
     int header=HeaderAt(Dip(e.X));
     if(header==2)CycleIP();
     if(header==3)NetworkMenu(Dip(e.X));
    }
    return;
   }
   if(OnTrack(Dip(e.X),Dip(e.Y))){
    int y=Dip(e.Y);
    if(y>=ThumbTop&&y<ThumbTop+ThumbHeight){drag=y-ThumbTop;Capture=true;}
    else ScrollRows(Start+(y<ThumbTop?-PageSize:PageSize));
    return;
   }
   if(Dip(e.Y)>=Dip(Height)-Footer-5){
    if(Devices)return;
    if(Dip(e.X)>=14&&Dip(e.X)<14+Math.Min(7,Pages+2)*32){
     int key=(Dip(e.X)-14)/32;
     Step(key==0?Start/PageSize-1:key==Math.Min(6,Pages+1)?Start/PageSize+1:FirstPage+key-1);
    }return;
   }
   int r=At(Dip(e.Y));if(r<0||r>=End)return;
   Selected=r;Invalidate();
   int col=IconAt(Dip(e.X));
   if(col>=0&&col<Icons.Length){
    if(e.Clicks==1&&Allowed(r,col)&&ActionClick!=null)ActionClick(r,col);
   }else if(e.Clicks==2&&Open!=null)Open(r,e.Location);
  }
  protected override bool IsInputKey(Keys key){return (Devices&&(key==Keys.Home||key==Keys.End||key==Keys.PageUp||key==Keys.PageDown))||key==Keys.Down||key==Keys.Up||base.IsInputKey(key);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Enter&&Selected>=0&&Open!=null)Open(Selected,new Point(100,Header+(Selected-Start+1)*RowHeight));
   if(Devices&&Items.Count>0){
    int target=Selected;
    switch(e.KeyCode){
     case Keys.Home:target=0;break;
     case Keys.End:target=Items.Count-1;break;
     case Keys.Up:target=Selected<0?Start:Selected-1;break;
     case Keys.Down:target=Selected<0?Start:Selected+1;break;
     case Keys.PageUp:target=(Selected<0?Start:Selected)-PageSize;break;
     case Keys.PageDown:target=(Selected<0?Start:Selected)+PageSize;break;
     default:return;
    }
    Selected=Math.Max(0,Math.Min(Items.Count-1,target));
    ScrollRows(Selected<Start?Selected:Selected>=End?Selected-PageSize+1:Start);
    e.Handled=true;return;
   }
   if(e.KeyCode==Keys.PageDown||e.KeyCode==Keys.PageUp)Step(Start/PageSize+(e.KeyCode==Keys.PageUp?-1:1));
   if(Items.Count>0&&(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)){
    Selected=Selected<0?Start:Math.Max(0,Math.Min(Items.Count-1,Selected+(e.KeyCode==Keys.Down?1:-1)));
    Start=Selected/PageSize*PageSize;Invalidate();
   }
  }
  int Pages{get{return Math.Max(1,(Items.Count+PageSize-1)/PageSize);}}
  int FirstPage{get{return Math.Max(0,Math.Min(Pages-5,Start/PageSize-2));}}
  static void DrawAction(Graphics g,string icon,int x,int y,int size,Color color){
   Box(g,color,x,y,size,size,8);
   float cx=x+size/2f,cy=y+size/2f;
   using(var pen=new Pen(Color.White,1.65f)){
    pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    if(icon=="\uE7B3"){
     g.DrawBezier(pen,cx-9,cy,cx-4,cy-8,cx+4,cy-8,cx+9,cy);
     g.DrawBezier(pen,cx-9,cy,cx-4,cy+8,cx+4,cy+8,cx+9,cy);
     g.FillEllipse(Brushes.White,cx-2.6f,cy-2.6f,5.2f,5.2f);
    }else if(icon=="\uE7F4"){
     g.DrawRectangle(pen,cx-8,cy-7,16,11);
     g.DrawLine(pen,cx,cy+4,cx,cy+7);
     g.DrawLine(pen,cx-4,cy+7,cx+4,cy+7);
    }else if(icon=="\uE734"||icon=="\uE735"){
     var points=new PointF[10];
     for(int n=0;n<10;n++){
      double angle=n*Math.PI/5-Math.PI/2;float radius=n%2==0?9:4.4f;
      points[n]=new PointF(cx+radius*(float)Math.Cos(angle),cy+radius*(float)Math.Sin(angle));
     }
     if(icon=="\uE735")g.FillPolygon(Brushes.White,points);
     g.DrawPolygon(pen,points);
    }else Txt(g,icon,rowIcon,Color.White,x,y,size,size,true);
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int w=Width-4,h=Height-5;
   if(w<200||h<110)return;
   Shadow(g,0,0,w,h,18);
   Box(g,Color.White,0,0,w,h,18);
   Box(g,blue,0,0,w,Header,17);Box(g,blue,0,20,w,Header-20,0);
   int left=Devices?41:18,room=ActionLeft-left;
   int x=left;
   if(Devices)Txt(g,"\uE7F4",rowIcon,Color.White,12,0,23,Header,true);
   for(int j=0;j<Titles.Length;j++){
    int col=room*Weights[j]/100;
    string label=Titles[j].ToUpperInvariant();
    if(HeaderChanged!=null&&j==2)label=(col<95?"IP":label)+(IpOrder==1?" ↑":IpOrder==-1?" ↓":" ↕");
    if(HeaderChanged!=null&&j==3){
     if(NetworkFilter!=""){
      Box(g,lav,x-4,9,col-3,28,10);
      label=NetworkFilter;
     }
     Txt(g,label,col<102?mini:strong,Color.White,x,0,col-22,Header);
     Txt(g,"▾",strong,Color.White,x+col-22,0,16,Header,true);
    }else Txt(g,label,strong,Color.White,x,0,col-3,Header);
    x+=col;
   }
   for(int r=Start;r<End;r++){
    int y=Header+(r-Start)*RowHeight;bool on=Selected==r;
    var entry=Items[r];
    var state=DirectoryUsers?UserState(entry.Tag as string[]):DirectoryState.Active;
    bool disabled=state==DirectoryState.Disabled,locked=state==DirectoryState.Locked;
    if(locked&&!on)Box(g,r==hover?Color.FromArgb(255,229,174):Color.FromArgb(255,245,219),0,y,w,RowHeight,0);
    else if(disabled&&!on)Box(g,r==hover?Color.FromArgb(248,218,223):Color.FromArgb(255,237,239),0,y,w,RowHeight,0);
    else if(on||r==hover||r%2==1)Box(g,on?Color.FromArgb(108,92,181):r==hover?pale:Color.FromArgb(248,247,254),0,y,w,RowHeight,0);
    Color text=on?Color.White:locked?Color.FromArgb(117,67,6):disabled?Color.FromArgb(124,53,68):ink;
    x=left;
    if(disabled)Box(g,Color.FromArgb(196,63,80),0,y,4,RowHeight,0);
    if(locked)Box(g,Color.FromArgb(237,155,26),0,y,4,RowHeight,0);
    if(Devices)Txt(g,on?"\uE73D":"\uE739",rowIcon,on?Color.White:lav,12,y,23,RowHeight,true);
    for(int j=0;j<Titles.Length;j++){
     int col=room*Weights[j]/100;
     string value=entry.SubItems[j].Text;
     if(state!=DirectoryState.Active&&j==0){
      string label=locked?"Заблокирован":disabled?"Отключён":"Нет данных";
      int size=Dip(TextRenderer.MeasureText(label,badge,Size.Empty,TextFormatFlags.NoPadding).Width)+18;
      Box(g,locked?Color.FromArgb(157,83,4):disabled?Color.FromArgb(175,44,66):Color.FromArgb(99,90,142),x,y+(RowHeight-23)/2,size,23,11);
      Txt(g,label,badge,Color.White,x,y,size,RowHeight,true);
      Txt(g,value,rowName,text,x+size+8,y,col-size-14,RowHeight);
     }else if((Devices&&(j==3||j==4))||(Accounts&&j>=2)){
      Color chip=Devices&&j==4&&Object.Equals(entry.SubItems[j].Tag,true)?Color.FromArgb(26,126,76):
       value=="В сети"||value=="Да"?Color.FromArgb(0,121,121):
       value=="Не в сети"||value=="Нет DNS"?Color.FromArgb(192,53,61):
       value=="Неизвестно"||value=="…"||value=="—"?Color.FromArgb(99,90,142):
       value=="Вход не выполнен"?blue:Color.FromArgb(168,78,9);
      int cw=Math.Min(col-5,Math.Max(36,Dip(TextRenderer.MeasureText(value,badge,Size.Empty,TextFormatFlags.NoPadding).Width)+16));
      Box(g,chip,x,y+(RowHeight-23)/2,cw,23,11);Txt(g,value,badge,Color.White,x+4,y,cw-8,RowHeight,true);
     }else{
      Txt(g,Devices&&j==5&&col<133&&value=="Контроллер домена"?"Контроллер":value,j==0?rowName:rowText,text,x,y,col-7,RowHeight);
     }
     x+=col;
    }
    for(int j=0;j<Icons.Length;j++){
     int size=Slot==29?24:26,cx=ActionLeft+j*Slot,cy=y+(RowHeight-size)/2;
     var color=Allowed(r,j)?(j==0?Color.FromArgb(41,161,95):j==1&&Devices?Color.FromArgb(0,153,154):Color.FromArgb(229,82,83)):Color.FromArgb(207,202,230);

     string icon=Devices&&j==2&&Starred!=null&&!Starred(entry.SubItems[1].Text)?"\uE734":Icons[j];
     DrawAction(g,icon,cx,cy,size,color);
    }
   }
   if(Items.Count==0)Txt(g,Collecting?"Проверяем состояние компьютеров…":"Нет записей",normal,ink,0,Header,w,h-Header-Footer,true);
   Box(g,pale,0,h-Footer,w,Footer,18);Box(g,pale,0,h-Footer,w,22,0);
   if(Devices){
    if(LastStart>0){
     Box(g,pale,w-13,Header+6,8,TrackHeight,4);
     Box(g,drag>=0?blue:lav,w-13,ThumbTop,8,ThumbHeight,4);
    }
    Txt(g,Items.Count==0?"Нет устройств":"Показано   "+(Start+1)+"–"+End+"   из   "+Items.Count,mini,ink,18,h-Footer,w-36,Footer);
    return;
   }
   int last=Math.Min(6,Pages+1);
   for(int j=0;j<=last;j++){
    int p=FirstPage+j-1;
    if(j>0&&j<last&&p>=Pages)continue;
    bool selected=j>0&&j<last&&p==Start/PageSize;
    Box(g,selected?lav:Color.White,14+j*32,h-36,28,26,7);
    Txt(g,j==0?"‹":j==last?"›":(p+1).ToString(),strong,selected?Color.White:ink,14+j*32,h-36,28,26,true);
   }
   Txt(g,"Страница   "+(Start/PageSize+1)+"  из  "+Pages+"        •        Всего   "+Items.Count,normal,ink,w-275,h-Footer,263,Footer,true);
  }
 }
 class FindBox:Panel{
  public readonly TextBox Input=new TextBox{BorderStyle=BorderStyle.None,Font=normal,ForeColor=ink,AccessibleName="Поиск"};
  public bool Expanded{get;private set;}
  readonly SoftButton toggle;
  public FindBox(){
   Name="SectionFind";DoubleBuffered=true;BackColor=paper;ResizeRedraw=true;
   toggle=(SoftButton)Btn("",36,delegate{ShowInput(!Expanded);});
   toggle.Glyph="\uE721";toggle.Circle=true;toggle.BackColor=lav;toggle.AccessibleName="Поиск";
   Input.Visible=false;
   Input.KeyDown+=delegate(object sender,KeyEventArgs e){
    if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;ShowInput(false);toggle.Focus();}
   };
   Controls.AddRange(new Control[]{toggle,Input});Size=new Size(Px(36),Px(36));
   Click+=delegate{if(Expanded)Input.Focus();};
  }
  public void ShowInput(bool show){
   Expanded=show;toggle.BackColor=show?blue:lav;
   Width=Px(show?238:36);Input.Visible=show;
   if(show){Input.Focus();Input.SelectAll();}else Input.Clear();
   Invalidate();
  }
  protected override void OnResize(EventArgs e){
   base.OnResize(e);if(toggle==null)return;
   toggle.SetBounds(0,0,Px(36),Px(36));
   Input.SetBounds(Px(48),(Height-Input.PreferredHeight)/2,Math.Max(1,Width-Px(61)),Input.PreferredHeight);
  }
  protected override void OnPaint(PaintEventArgs e){
   if(!Expanded)return;
   var g=Canvas(e.Graphics);
   Box(g,lav,40,0,Dip(Width)-40,36,12);
   Box(g,Color.White,41,1,Dip(Width)-42,34,11);
  }
 }
 class FilterBar:Panel{
  public readonly FindBox Find=new FindBox();
  public TextBox Search{get{return Find.Input;}}
  public string Title;public string[] Choices;public int Mode;
  public Action Changed;
  public List<Button> Actions=new List<Button>();
  public Button Picker;
  public FilterBar(string title,string[] choices){
   DoubleBuffered=true;Title=title.ToUpperInvariant();Choices=choices;BackColor=paper;Dock=DockStyle.Top;Height=Px(91);ResizeRedraw=true;
   Controls.Add(Find);Find.SizeChanged+=delegate{Fit();};
  }
  public void Add(string glyph,string hint,Color color,EventHandler action){
   var b=(SoftButton)Btn("",36,action);b.Circle=true;b.Glyph=glyph;b.BackColor=color;b.AccessibleName=hint;
   Actions.Add(b);Controls.Add(b);
  }
  int start,seg;
  bool Inline{get{return seg>=(Choices.Length==4?430:165);}}
  int Edge(int i){
   int part=Choices.Length==4?(i==0?0:i==1?14:i==2?36:i==3?64:100):0;
   return start+(Choices.Length==4?seg*part/100:seg*i/Choices.Length);
  }
  public void Fit(){
   int w=Dip(Width),y=Dip(Height)/2;
   int x=Dip(TextRenderer.MeasureText(Title,big).Width)+17;
   foreach(var b in Actions){b.SetBounds(Px(x),Px(y-18),Px(36),Px(36));x+=43;}
   Find.Location=new Point(Px(x),Px(y-18));x+=Dip(Find.Width)+9;
   if(Picker!=null){int pw=Math.Min(182,Math.Max(110,w-x-200));Picker.SetBounds(Px(x),Px(y-17),Px(pw),Px(34));x+=pw+10;}
   seg=Choices.Length==0?0:Math.Min(Choices.Length==4?510:325,Math.Max(0,w-x-3));
   start=w-seg-2;Invalidate();
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Choices!=null)Fit();}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int y=Height/2;
   Txt(g,Title,big,blue,0,0,Width,Height);
   if(Inline){
    Box(g,lav,start,y-17,seg,34,16);
    for(int i=0;i<Choices.Length;i++){
     int x=Edge(i),w=Edge(i+1)-x;
     if(i==Mode)Box(g,Color.White,x+4,y-13,w-8,26,12);
     Txt(g,w<91&&Choices[i]=="Контроллеры"?"КД":Choices[i],mini,i==Mode?blue:Color.White,x+3,y-16,w-6,32,true);
    }
   }else if(Choices.Length>0){
    Box(g,Mode==0?lav:blue,Width-37,y-17,34,34,16);
    Txt(g,"\uE71C",smallIcon,Color.White,Width-37,y-17,34,34,true);
   }
  }
  protected override void OnMouseDown(MouseEventArgs e){
   int Width=Dip(this.Width),Height=Dip(this.Height);if(Math.Abs(Dip(e.Y)-Height/2)>18)return;
   if(!Inline&&Dip(e.X)>Width-38&&Choices.Length>0){
    var menu=new DeskMenu();
    for(int i=0;i<Choices.Length;i++){int k=i;var item=(ToolStripMenuItem)menu.Items.Add(Choices[i],null,delegate{Mode=k;Invalidate();if(Changed!=null)Changed();});item.Checked=i==Mode;}
    menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};menu.Show(this,e.Location);
   }else if(Inline&&Dip(e.X)>=start&&Dip(e.X)<start+seg){
    Mode=0;while(Mode<Choices.Length-1&&Dip(e.X)>=Edge(Mode+1))Mode++;
    Invalidate();if(Changed!=null)Changed();
   }
  }
 }
}
