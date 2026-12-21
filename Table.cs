using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Desk{
 class Table:Control{
  public List<ListViewItem> Items=new List<ListViewItem>();
  public int Start,Selected=-1,VisibleRows=10;
  public int End{get{return Math.Min(Items.Count,Start+VisibleRows);}}
  public ListViewItem Pick{get{return Selected>=0&&Selected<Items.Count?Items[Selected]:null;}}
  public string[] Titles;public int[] Weights;
  public string[] Icons=new string[0],Hints=new string[0];
  public Func<int,int,bool> Allowed=(row,col)=>true;
  public Action<int,int> ActionClick;

  public Action<int,Point> Open;
  public Action HeaderChanged;
  public int SortColumn=-1,SortDirection;
  public string NetworkFilter="";
  public bool NeedsStates{get{return SortColumn>=2&&SortColumn<=4||NetworkFilter!="";}}
  public bool Collecting;
  const int FilterHit=6;
  int ColumnWidth(int room,int j){
   int width=room*Weights[j]/100;
   if(HeaderChanged==null||j!=3&&j!=4)return width;
   int extra=Math.Max(0,Math.Min(22,89-room*Weights[3]/100));
   return j==3?width+extra:width-extra;
  }
  int HeaderAt(int x){
   if(HeaderChanged==null)return -1;
   int left=41,room=ActionLeft-left;
   for(int j=0;j<Weights.Length;j++){
    int right=left+ColumnWidth(room,j);
    if(x>=left&&x<right)return j==3&&x>=right-21?FilterHit:j;
    left=right;
   }
   return -1;
  }
  public void SortBy(int column){
   SortDirection=SortColumn==column?-SortDirection:1;
   SortColumn=column;HeaderChanged();
  }
  public void ResetOrder(){SortColumn=-1;SortDirection=0;}
  static void Triangle(Graphics g,int x,int y,bool up,Color color){
   int d=up?3:-3;
   using(var brush=new SolidBrush(color))
    g.FillPolygon(brush,new[]{new Point(x-4,y+d),new Point(x+4,y+d),new Point(x,y-d)});
  }
  void SortHeader(Graphics g,int j,string label,int x,int col){
   bool active=SortColumn==j;
   int room=col-(j==3?21:0);
   var face=room<92?mini:strong;
   if(j==2&&room<90)label="IP";
   int width=Math.Min(room-21,Dip(TextRenderer.MeasureText(label,face,Size.Empty,TextFormatFlags.NoPadding).Width)+2);
   int arrow=x+width+9;
   var accent=Color.FromArgb(137,255,237);
   if(active)Box(g,Color.FromArgb(81,65,155),x-5,7,width+23,32,10);
   Txt(g,label,face,Color.White,x,0,width,Header);
   if(active)Triangle(g,arrow,23,SortDirection>0,accent);
   else{
    Triangle(g,arrow,18,true,pale);
    Triangle(g,arrow,28,false,pale);
   }
   if(j==3){
    int cx=x+col-12;
    if(NetworkFilter!="")Box(g,accent,cx-10,12,20,22,6);
    Txt(g,"\uE71C",rowIcon,NetworkFilter==""?Color.White:ink,cx-10,0,20,Header,true);
   }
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
  readonly IconHover fade;
  const int Header=46;
  int Footer{get{return 32;}}
  int LastStart{get{return Math.Max(0,Items.Count-VisibleRows);}}
  int TrackHeight{get{return Math.Max(1,Dip(Height)-Header-Footer-17);}}
  int ThumbHeight{get{return Math.Min(TrackHeight,Math.Max(32,(int)((long)TrackHeight*VisibleRows/Math.Max(1,Items.Count))));}}
  int ThumbTop{get{return Header+6+(int)Math.Round((TrackHeight-ThumbHeight)*(double)Start/Math.Max(1,LastStart));}}
  int drag=-1,wheel;
  bool OnTrack(int x,int y){return LastStart>0&&x>=Dip(Width)-21&&y>=Header&&y<Dip(Height)-Footer-5;}
  void ScrollRows(int offset){
   fade.Reset();
   Start=Math.Max(0,Math.Min(LastStart,offset));hover=-1;
   if(Selected<Start||Selected>=End)Selected=-1;
   Invalidate();
  }
  int RowHeight{get{return Math.Max(32,(Dip(Height)-Header-Footer-5)/VisibleRows);}}
  public Table(string[] titles,int[] weights){
   fade=new IconHover(this,delegate{
    int x=Px(ActionLeft)-2;
    Invalidate(new Rectangle(x,0,Width-x,Height));
   });
   Titles=titles;Weights=weights;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;Dock=DockStyle.Fill;TabStop=true;
  }

  public void BeginUpdate(){Selected=-1;hover=-1;fade.Reset();}
  public void EndUpdate(){ScrollRows(Start);}
  protected override void OnResize(EventArgs e){
   base.OnResize(e);int size=Math.Max(1,Math.Min(100,(Dip(Height)-Header-Footer-5)/40));
   if(size!=VisibleRows){VisibleRows=size;ScrollRows(Start);}
  }
  int Slot{get{return Dip(Width)<940?29:33;}}
  int ActionLeft{get{return Dip(Width)-Icons.Length*Slot-24;}}
  int At(int y){return y<Header||y>=Dip(Height)-Footer-5?-1:Start+(y-Header)/RowHeight;}
  int IconAt(int x){return x<ActionLeft?-1:(x-ActionLeft)/Slot;}
  protected override void OnMouseWheel(MouseEventArgs e){
   wheel+=e.Delta;
   int lines=SystemInformation.MouseWheelScrollLines;
   int delta=wheel/120;wheel%=120;
   if(delta!=0)ScrollRows(Start-delta*(lines<0?VisibleRows:lines));
  }
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=-1;base.OnMouseCaptureChanged(e);}
  protected override void OnMouseUp(MouseEventArgs e){drag=-1;Capture=false;base.OnMouseUp(e);}
  protected override void OnMouseMove(MouseEventArgs e){
   if(drag>=0&&Capture){
    double fraction=(Dip(e.Y)-Header-6-drag)/(double)Math.Max(1,TrackHeight-ThumbHeight);
    ScrollRows((int)Math.Round(Math.Min(1,Math.Max(0,fraction))*LastStart));return;
   }
   if(OnTrack(Dip(e.X),Dip(e.Y))){fade.To(-1);if(hover!=-1){hover=-1;Invalidate();}Cursor=Cursors.Default;return;}
   int r=At(Dip(e.Y));if(r>=End)r=-1;
   if(hover!=r){hover=r;Invalidate();}
   int col=IconAt(Dip(e.X));
   bool button=r>=0&&col>=0&&col<Icons.Length&&Allowed(r,col);
   fade.To(button?r*Icons.Length+col:-1);
   Cursor=button||(Dip(e.Y)<Header&&HeaderAt(Dip(e.X))>=0)?Cursors.Hand:Cursors.Default;
  }
  protected override void OnMouseLeave(EventArgs e){fade.To(-1);hover=-1;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   Focus();
   if(Dip(e.Y)<Header){
    int header=HeaderAt(Dip(e.X));
    if(header==FilterHit)NetworkMenu(Dip(e.X));
    else if(header>=0)SortBy(header);
    return;
   }
   if(OnTrack(Dip(e.X),Dip(e.Y))){
    int y=Dip(e.Y);
    if(y>=ThumbTop&&y<ThumbTop+ThumbHeight){drag=y-ThumbTop;Capture=true;}
    else ScrollRows(Start+(y<ThumbTop?-VisibleRows:VisibleRows));
    return;
   }
   int r=At(Dip(e.Y));if(r<0||r>=End)return;
   Selected=r;Invalidate();
   int col=IconAt(Dip(e.X));
   if(col>=0&&col<Icons.Length){
    if(e.Clicks==1&&Allowed(r,col)&&ActionClick!=null)ActionClick(r,col);
   }else if(e.Clicks==2&&Open!=null)Open(r,e.Location);
  }
  protected override bool IsInputKey(Keys key){return key==Keys.Home||key==Keys.End||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Down||key==Keys.Up||base.IsInputKey(key);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Enter&&Selected>=0&&Open!=null)Open(Selected,new Point(100,Header+(Selected-Start+1)*RowHeight));
   if(Items.Count>0){
    int target=Selected;
    switch(e.KeyCode){
     case Keys.Home:target=0;break;
     case Keys.End:target=Items.Count-1;break;
     case Keys.Up:target=Selected<0?Start:Selected-1;break;
     case Keys.Down:target=Selected<0?Start:Selected+1;break;
     case Keys.PageUp:target=(Selected<0?Start:Selected)-VisibleRows;break;
     case Keys.PageDown:target=(Selected<0?Start:Selected)+VisibleRows;break;
     default:return;
    }
    Selected=Math.Max(0,Math.Min(Items.Count-1,target));
    ScrollRows(Selected<Start?Selected:Selected>=End?Selected-VisibleRows+1:Start);
    e.Handled=true;return;
   }
  }
  static void DrawAction(Graphics g,string icon,int x,int y,int size,IconColors colors){
   ActionTile(g,x,y,size,size,colors.Fill,colors.Border);
   float cx=x+size/2f,cy=y+size/2f;
   if(EditGlyph(g,icon,cx,cy,size,colors.Ink))return;
   using(var pen=new Pen(colors.Ink,1.65f)){
    pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    if(icon=="\uE7B3"){
     g.DrawBezier(pen,cx-9,cy,cx-4,cy-8,cx+4,cy-8,cx+9,cy);
     g.DrawBezier(pen,cx-9,cy,cx-4,cy+8,cx+4,cy+8,cx+9,cy);
     using(var fill=new SolidBrush(colors.Ink))g.FillEllipse(fill,cx-2.6f,cy-2.6f,5.2f,5.2f);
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
     if(icon=="\uE735")using(var fill=new SolidBrush(colors.Ink))g.FillPolygon(fill,points);
     g.DrawPolygon(pen,points);
    }else Txt(g,icon,rowIcon,colors.Ink,x,y,size,size,true);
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
    int col=ColumnWidth(room,j);
    string label=Titles[j].ToUpperInvariant();
    if(HeaderChanged!=null)SortHeader(g,j,label,x,col);
    else Txt(g,label,strong,Color.White,x,0,col-3,Header);
    x+=col;
   }
   for(int r=Start;r<End;r++){
    int y=Header+(r-Start)*RowHeight;bool on=Selected==r;
    if(Px(y+RowHeight)+1<e.ClipRectangle.Top||Px(y)-1>e.ClipRectangle.Bottom)continue;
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
     int col=ColumnWidth(room,j);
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
     bool allowed=Allowed(r,j);
     var color=allowed?(j==0?Color.FromArgb(41,161,95):j==1&&Devices?Color.FromArgb(0,153,154):Color.FromArgb(229,82,83)):Color.FromArgb(207,202,230);

     string icon=Devices&&j==2&&Starred!=null&&!Starred(entry.SubItems[1].Text)?"\uE734":Icons[j];
     DrawAction(g,icon,cx,cy,size,new IconColors(color,allowed?fade[r*Icons.Length+j]:0));
    }
   }
   if(Items.Count==0)Txt(g,Collecting?"Проверяем состояние компьютеров…":"Нет записей",normal,ink,0,Header,w,h-Header-Footer,true);
   Box(g,pale,0,h-Footer,w,Footer,18);Box(g,pale,0,h-Footer,w,22,0);
   if(LastStart>0){
    Box(g,pale,w-13,Header+6,8,TrackHeight,4);
    Box(g,drag>=0?blue:lav,w-13,ThumbTop,8,ThumbHeight,4);
   }
   string range=Items.Count==0?"Всего   0":"Показано   "+(Start+1)+"–"+End+"   из   "+Items.Count;
   Txt(g,range,mini,ink,18,h-Footer,w-36,Footer);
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
  public string Title;public string[] Choices;
  readonly Timer slide=new Timer{Interval=15};
  readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
  int mode,fromLeft,fromRight;
  public int Mode{
   get{return mode;}
   set{
    if(value==mode)return;
    bool animate=Inline&&Visible&&IsHandleCreated&&SystemInformation.IsMenuAnimationEnabled;
    if(animate)Indicator(out fromLeft,out fromRight);
    mode=value;
    if(animate){clock.Restart();slide.Start();}else StopSlide();
    Invalidate();
   }
  }
  void Indicator(out int left,out int right){
   left=Edge(mode);right=Edge(mode+1);
   if(!clock.IsRunning)return;
   double remaining=1-SelectionProgress(clock);
   left+=(int)Math.Round((fromLeft-left)*remaining);
   right+=(int)Math.Round((fromRight-right)*remaining);
  }
  void StopSlide(){slide.Stop();clock.Reset();}
  protected override void OnVisibleChanged(EventArgs e){
   if(!Visible)StopSlide();
   base.OnVisibleChanged(e);
  }
  protected override void Dispose(bool disposing){
   if(disposing)slide.Dispose();
   base.Dispose(disposing);
  }
  public Action Changed;
  public List<Button> Actions=new List<Button>();
  public Button Picker;
  public FilterBar(string title,string[] choices){
   DoubleBuffered=true;Title=title.ToUpperInvariant();Choices=choices;BackColor=paper;Dock=DockStyle.Top;Height=Px(91);ResizeRedraw=true;
   Controls.Add(Find);Find.SizeChanged+=delegate{Fit();};
   slide.Tick+=delegate{
    if(clock.ElapsedMilliseconds>=SelectionDuration)StopSlide();
    Invalidate(new Rectangle(Px(start)-2,Height/2-Px(19),Px(seg)+4,Px(38)+2));
   };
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
   int previous=seg;
   seg=Choices.Length==0?0:Math.Min(Choices.Length==4?510:325,Math.Max(0,w-x-3));
   if(seg!=previous||start!=w-seg-2)StopSlide();
   start=w-seg-2;Invalidate();
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Choices!=null)Fit();}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int y=Height/2;
   Txt(g,Title,big,blue,0,0,Width,Height);
   if(Inline){
    Box(g,lav,start,y-17,seg,34,16);
    int left,right;Indicator(out left,out right);
    Box(g,Color.White,left+4,y-13,right-left-8,26,12);
    for(int i=0;i<Choices.Length;i++){
     int x=Edge(i),w=Edge(i+1)-x;
     string caption=w<91&&Choices[i]=="Контроллеры"?"КД":Choices[i];
     bool covered=left<=x&&right>=x+w;
     Txt(g,caption,mini,covered?blue:Color.White,x+3,y-16,w-6,32,true);
     if(!covered&&left<x+w&&right>x){
      var saved=g.Save();
      g.SetClip(new Rectangle(left+4,y-13,right-left-8,26),System.Drawing.Drawing2D.CombineMode.Intersect);
      Txt(g,caption,mini,blue,x+3,y-16,w-6,32,true,true);
      g.Restore(saved);
     }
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
    int target=0;while(target<Choices.Length-1&&Dip(e.X)>=Edge(target+1))target++;
    Mode=target;
    Invalidate();if(Changed!=null)Changed();
   }
  }
 }
}
