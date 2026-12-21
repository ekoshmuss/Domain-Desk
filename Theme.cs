using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
partial class Desk {
 static readonly Color paper=Color.FromArgb(245,243,254),ink=Color.FromArgb(51,45,101),lav=Color.FromArgb(154,137,230),aqua=Color.FromArgb(17,193,189),mint=Color.FromArgb(103,205,123),coral=Color.FromArgb(247,107,100),pale=Color.FromArgb(233,229,251);
 static readonly int[] zoomSteps={90,100,110,115,120,125,130,135,140,150,160,175,200};
 static string profileKey{get{return @"HKEY_CURRENT_USER\Software\DomainDesk"+(folder==Locations.Root?"":@"\Profiles\"+System.IO.Path.GetFileName(folder));}}
 static int ValidZoom(int value,Size area){
  return zoomSteps.Contains(value)&&956*value<=area.Width*100&&600*value<=area.Height*100?value:0;
 }
 static int ReadZoom(){
#if !PREVIEW
  try{
   int value;
   if(Int32.TryParse(Convert.ToString(Microsoft.Win32.Registry.GetValue(profileKey,"InterfacePercent",0)),out value))
    return ValidZoom(value,Screen.FromPoint(Cursor.Position).WorkingArea.Size);
  }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
#endif
  return 0;
 }
 static readonly float autoDensity=ScreenDensity();
 static int zoomPercent=ReadZoom();
 static float density=zoomPercent==0?autoDensity:zoomPercent/100f;
 static readonly Dictionary<float,Font[]> zoomFonts=new Dictionary<float,Font[]>();
 static Font mini,normal,strong,big,symbol,smallIcon,rowText,rowName,badge,rowIcon;
 static Desk(){SetZoom(zoomPercent);}
 static void SetZoom(int percent){
  zoomPercent=percent;density=percent==0?autoDensity:percent/100f;
  Font[] fonts;
  if(!zoomFonts.TryGetValue(density,out fonts)){
   fonts=new[]{UiFont("Segoe UI",12.5f),UiFont("Segoe UI",14),UiFont("Segoe UI Semibold",14),
    UiFont("Segoe UI",21,FontStyle.Bold),UiFont("Segoe MDL2 Assets",20),UiFont("Segoe MDL2 Assets",16),
    UiFont("Segoe UI",13),UiFont("Segoe UI Semibold",13),UiFont("Segoe UI",11.75f),UiFont("Segoe MDL2 Assets",14)};
   zoomFonts.Add(density,fonts);
  }
  mini=fonts[0];normal=fonts[1];strong=fonts[2];big=fonts[3];symbol=fonts[4];smallIcon=fonts[5];
  rowText=fonts[6];rowName=fonts[7];badge=fonts[8];rowIcon=fonts[9];
 }
 static Font UiFont(string face,float pixels,FontStyle style=FontStyle.Regular){
  return new Font(face,(float)Math.Round(pixels*density),style,GraphicsUnit.Pixel);
 }
 static float DisplayScale(int width,int height,float windows){
  float areaScale=width>=3600&&height>=1900?2f:width>=2350&&height>=1250?1.5f:width>=1800&&height>=1000?1.25f:width>=1550&&height>=870?1.125f:1f;
  return Math.Max(windows,areaScale);
 }
 static float ScreenDensity(){
#if PREVIEW
  if(Environment.GetEnvironmentVariable("DESK_SCALE")=="150")return 1.5f;
  if(Environment.GetEnvironmentVariable("DESK_SCALE")=="125")return 1.25f;
  return 1f;
#else
  var bounds=Screen.FromPoint(Cursor.Position).Bounds;
  using(var g=Graphics.FromHwnd(IntPtr.Zero))return DisplayScale(bounds.Width,bounds.Height,g.DpiX/96f);
#endif
 }
 static int Px(int units){return (int)Math.Round(units*density);}
 static int Dip(int pixels){return (int)Math.Round(pixels/density);}
 static void LayoutScale(Control control){
  if(density!=1)control.Scale(new SizeF(density,density));
 }
 static Graphics Canvas(Graphics g){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.PixelOffsetMode=PixelOffsetMode.Half;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  if(density!=1)g.ScaleTransform(density,density);
  return g;
 }
 static void Shadow(Graphics g,int x,int y,int width,int height,int radius){
  for(int i=4;i>=1;i--){
   int pad=i/2;
   Box(g,Color.FromArgb(5+(4-i)*3,56,38,126),x-pad,y+i-pad,width+2*pad,height+pad,radius+pad);
  }
 }
 static void Box(Graphics g,Color c,int x,int y,int w,int h,int r){
  if(w<=0||h<=0)return;
  using(var brush=new SolidBrush(c)){
   int d=Math.Min(2*r,Math.Min(w,h));
   if(d<2){g.FillRectangle(brush,x,y,w,h);return;}
   using(var path=new GraphicsPath()){
    path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
    g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(brush,path);
   }
  }
 }
 static void Txt(Graphics g,string text,Font font,Color color,int x,int y,int width,int height,bool center=false,bool clip=false){
  if(width<1||height<1||String.IsNullOrEmpty(text))return;
  // GDI uses physical pixels and ignores the world transform for vector shapes.
  var bounds=Rectangle.FromLTRB(Px(x),Px(y),Px(x+width),Px(y+height));
  var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
  if(center)flags|=TextFormatFlags.HorizontalCenter;
  if(clip)flags|=TextFormatFlags.PreserveGraphicsClipping;
  if(font.Unit==GraphicsUnit.Pixel)TextRenderer.DrawText(g,text,font,bounds,color,flags);
  else using(var face=UiFont(font.Name,font.SizeInPoints*96f/72f,font.Style))TextRenderer.DrawText(g,text,face,bounds,color,flags);
 }
 class InfoStrip:Control{
  public bool ClockBadge,HealthBadge;
  public bool Error{get;private set;}
  readonly Timer timer=new Timer{Interval=25};
  readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
  public InfoStrip(){
   DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;Font=mini;
   timer.Tick+=delegate{Invalidate();};
  }
  protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
  public override string Text{get{return base.Text;}set{Set(value,false);}}
  public void Set(string value,bool error){
   if(IsDisposed)return;
   Error=error;
   base.Text=(value??"").Replace("\r"," ").Replace("\n"," ");
   elapsed.Reset();timer.Stop();
   if(error){elapsed.Start();timer.Start();}
   Invalidate();
  }
  protected override void OnMouseEnter(EventArgs e){if(Error){elapsed.Stop();timer.Stop();}base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){if(Error){elapsed.Start();timer.Start();}base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);g.Clear(paper);
   int w=Dip(Width)-(ClockBadge||HealthBadge?4:10),h=Dip(Height),y=(h-34)/2;
   if(w<40||Text=="")return;
   Color tint=Error?Color.FromArgb(169,44,64):ClockBadge||HealthBadge?ForeColor:blue;
   Box(g,Color.White,0,y,w,34,12);
   Box(g,ClockBadge?pale:Color.FromArgb(Error?32:HealthBadge?23:13,tint),0,y,w,34,12);
   if(HealthBadge){
    Box(g,Color.FromArgb(32,tint),12,y+8,18,18,9);
    Box(g,tint,17,y+13,8,8,4);
    Txt(g,Text,strong,tint,38,y,w-40,34);
    return;
   }
   Txt(g,ClockBadge?"\uE823":Error?"\uE7BA":"\uE946",smallIcon,tint,8,y,26,34,true);
   if(!Error){
    Txt(g,Text,ClockBadge?strong:mini,ClockBadge?blue:ink,39,y,w-47,34);return;
   }
   var saved=g.Save();g.ResetTransform();
   var area=new Rectangle(Px(39),Px(y),Px(w-50),Px(34));
   g.SetClip(area,CombineMode.Intersect);
   var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsClipping;
   int length=TextRenderer.MeasureText(Text,strong,Size.Empty,flags).Width;
   int span=Math.Max(area.Width,length+Px(65));
   int offset=(int)(Math.Max(0,elapsed.Elapsed.TotalSeconds-1.5)*Px(47)%span);
   for(int i=0;i<2;i++)TextRenderer.DrawText(g,Text,strong,new Rectangle(area.Left-offset+i*span,area.Top,length+2,area.Height),tint,flags);
   g.Restore(saved);
  }
 }
 static void ActionTile(Graphics g,float x,float y,float width,float height,Color fill,Color outline){
  float pad=1.5f,d=Math.Min(width,height)*.54f;
  float l=x+pad,t=y+pad,r=x+width-pad-d,b=y+height-pad-d;
  using(var shape=new GraphicsPath()){
   shape.AddArc(l,t,d,d,180,90);shape.AddArc(r,t,d,d,270,90);
   shape.AddArc(r,b,d,d,0,90);shape.AddArc(l,b,d,d,90,90);shape.CloseFigure();
   using(var brush=new SolidBrush(fill))g.FillPath(brush,shape);
   if(!outline.IsEmpty)using(var pen=new Pen(outline,1.5f))g.DrawPath(pen,shape);
  }
 }
 static bool EditGlyph(Graphics g,string icon,float cx,float cy,float size,Color color){
  if(icon!="\uE70F"&&icon!="\uE74D")return false;
  var state=g.Save();
  g.TranslateTransform(cx,cy);
  float scale=Math.Min(1.08f,size/29f);g.ScaleTransform(scale,scale);
  using(var p=new Pen(color,1.65f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
   if(icon=="\uE70F"){
    g.DrawPolygon(p,new[]{new Point(-8,8),new Point(-7,3),new Point(4,-8),new Point(8,-4),new Point(-3,7)});
    g.DrawLine(p,1,-5,5,-1);
   }else{
    g.DrawLine(p,-8,-5,8,-5);
    g.DrawLines(p,new[]{new Point(-3,-5),new Point(-2,-8),new Point(2,-8),new Point(3,-5)});
    g.DrawLines(p,new[]{new Point(-6,-5),new Point(-5,8),new Point(5,8),new Point(6,-5)});
    g.DrawLine(p,-2,-1,-2,4);g.DrawLine(p,2,-1,2,4);
   }
  }
  g.Restore(state);return true;
 }
 sealed class IconHover {
  readonly Timer timer=new Timer{Interval=15};
  readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
  readonly Dictionary<int,double> levels=new Dictionary<int,double>();
  readonly Action repaint;
  int target=-1;
  public IconHover(Control owner,Action redraw){
   repaint=redraw;
   owner.Disposed+=delegate{timer.Dispose();};
   owner.VisibleChanged+=delegate{if(!owner.Visible)Reset();};
   owner.EnabledChanged+=delegate{if(!owner.Enabled)Reset();};
   timer.Tick+=delegate{
    double step=clock.Elapsed.TotalMilliseconds/155;
    clock.Restart();
    foreach(int key in levels.Keys.ToArray()){
     double next=levels[key]+(key==target?step:-step);
     if(next<=0&&key!=target)levels.Remove(key);
     else levels[key]=Math.Min(1,next);
    }
    if(levels.Count==0||levels.Count==1&&target>=0&&levels[target]>=1){
     timer.Stop();clock.Reset();
    }
    repaint();
   };
  }
  public void Reset(){target=-1;levels.Clear();timer.Stop();clock.Reset();}
  public void To(int id){
   if(id==target)return;
   target=id;
   if(!SystemInformation.IsMenuAnimationEnabled){
    levels.Clear();if(id>=0)levels[id]=1;repaint();return;
   }
   if(id>=0&&!levels.ContainsKey(id))levels[id]=0;
   if(!timer.Enabled){clock.Restart();timer.Start();}
  }
  public double this[int id]{get{
   double t;return levels.TryGetValue(id,out t)?t*t*(3-2*t):0;
  }}
 }
 struct IconColors {
  public Color Fill,Ink,Border;
  public static Color Blend(Color a,Color b,double t){
   return Color.FromArgb((int)Math.Round(a.R+(b.R-a.R)*t),(int)Math.Round(a.G+(b.G-a.G)*t),(int)Math.Round(a.B+(b.B-a.B)*t));
  }
  public IconColors(Color color,double t){
   Fill=Blend(color,Color.White,t);
   Ink=t==0?Color.White:Blend(Color.White,ControlPaint.Dark(color,.15f),t);
   Border=t==0?Color.Empty:Color.FromArgb((int)(255*t),color);
  }
 }
 class SoftButton:Button {
  public bool Circle;public string Glyph;public Color Surface=Color.Empty;
  bool hover;
  public SoftButton(){DoubleBuffered=true;}
  IconHover fade;
  protected override void OnMouseEnter(EventArgs e){
   if(Circle||Glyph!=null){
    if(fade==null)fade=new IconHover(this,Invalidate);
    if(Enabled)fade.To(0);
   }
   hover=true;Invalidate();base.OnMouseEnter(e);
  }
  protected override void OnMouseLeave(EventArgs e){if(fade!=null)fade.To(-1);hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);g.Clear(!Surface.IsEmpty?Surface:Parent==null?paper:Parent.BackColor);
   Color c=!Enabled?pale:hover?ControlPaint.Dark(BackColor,0.08f):BackColor;
   var colors=new IconColors(Enabled?BackColor:pale,Enabled&&fade!=null?fade[0]:0);
   if(Circle){
    float cx=this.Width/(2*density),cy=this.Height/(2*density),radius=Math.Min(cx,cy)-1.5f;
    g.PixelOffsetMode=PixelOffsetMode.Default;
    using(var fill=new SolidBrush(colors.Fill))g.FillEllipse(fill,cx-radius,cy-radius,2*radius,2*radius);
    if(!colors.Border.IsEmpty)using(var ring=new Pen(colors.Border,1.5f))g.DrawEllipse(ring,cx-radius,cy-radius,2*radius,2*radius);
    using(var pen=new Pen(Enabled?colors.Ink:lav,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
     if(Glyph=="\uE721"){
      g.DrawEllipse(pen,cx-8,cy-8,12,12);
      g.DrawLine(pen,cx+2.5f,cy+2.5f,cx+8,cy+8);
     }else if(Glyph=="\uE72C"){
      g.DrawArc(pen,cx-7.5f,cy-7.5f,15,15,-38,300);
      g.DrawLines(pen,new[]{new PointF(cx-5,cy-10),new PointF(cx,cy-7.5f),new PointF(cx-3,cy-3)});
     }else{
      g.DrawLine(pen,cx-7,cy,cx+7,cy);
      if(Glyph=="\uE710")g.DrawLine(pen,cx,cy-7,cx,cy+7);
     }
    }
    if(Focused&&ShowFocusCues)using(var focus=new Pen(Color.White,1){DashStyle=DashStyle.Dot})g.DrawEllipse(focus,cx-radius+3,cy-radius+3,radius*2-6,radius*2-6);
    return;
   }
   if(Glyph=="\uE70F"||Glyph=="\uE74D"||Glyph=="\uE711"){
    float w=this.Width/density,h=this.Height/density;
    ActionTile(g,0,0,w,h,colors.Fill,colors.Border);
    var inkColor=Enabled?colors.Ink:lav;
    if(!EditGlyph(g,Glyph,w/2,h/2,Math.Min(w,h),inkColor)){
     using(var pen=new Pen(inkColor,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round}){
      g.DrawLine(pen,w/2-5,h/2-5,w/2+5,h/2+5);
      g.DrawLine(pen,w/2+5,h/2-5,w/2-5,h/2+5);
     }
    }
   }else{
    Box(g,c,0,0,Width,Height,10);
    Txt(g,Glyph??Text,Glyph==null?strong:symbol,Enabled?ForeColor:Color.FromArgb(145,134,182),4,0,Width-8,Height,true);
   }
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(Px(6),Px(6),Px(Width-12),Px(Height-12)));
  }
 }
 class Sheet:Panel {
  public Sheet(string title){Text=title;Dock=DockStyle.Fill;DoubleBuffered=true;}
 }
 class Deck:Panel{
  public List<Sheet> TabPages=new List<Sheet>();
  public event EventHandler SelectedIndexChanged;
  public int TabCount{get{return TabPages.Count;}}
  int selected=-1;
  public int SelectedIndex{get{return selected;}set{
   if(value==selected||value<0||value>=TabCount)return;
   if(selected>=0)TabPages[selected].Visible=false;
   selected=value;SelectedTab.Visible=true;SelectedTab.BringToFront();
   if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
  }}
  public Sheet SelectedTab{get{return selected<0?null:TabPages[selected];}set{SelectedIndex=TabPages.IndexOf(value);}}
  public void Add(Sheet page){page.Visible=false;TabPages.Add(page);Controls.Add(page);if(TabCount==1)SelectedIndex=0;}
 }
 const int SelectionDuration=190;
 static double SelectionProgress(System.Diagnostics.Stopwatch clock){
  double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/SelectionDuration);
  return t*t*(3-2*t);
 }
 class Rail:Control{
  readonly Bitmap logo=Brand.Image(Px(32));
  readonly IconHover exitFade;
  readonly Timer selection=new Timer{Interval=15};
  readonly System.Diagnostics.Stopwatch movement=new System.Diagnostics.Stopwatch();
  double position=-1,origin;
  Desk app;int hover=-1;
  string[] icons={"\uE7F4","\uE716","\uE81C","\uE735","\uE77B","\uE713","\uE80F","\uE756","\uE946"};

  public Rail(Desk owner){
   exitFade=new IconHover(this,Invalidate);
   app=owner;Width=208;Dock=DockStyle.Left;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;
   Cursor=Cursors.Default;AccessibleName="Навигация";TabStop=true;
   selection.Tick+=delegate{
    if(movement.ElapsedMilliseconds>=SelectionDuration)FinishSelection();
    Invalidate(new Rectangle(0,Px(Y(0))-2,Width,Px(app.tabs.TabCount*Step)+4));
   };
   VisibleChanged+=delegate{if(!Visible)FinishSelection();};
   Disposed+=delegate{selection.Dispose();logo.Dispose();};
  }
  void FinishSelection(){
   selection.Stop();movement.Reset();position=app.tabs.SelectedIndex;
  }
  public void MoveSelection(){
   if(position<0||!Visible||!IsHandleCreated||!SystemInformation.IsMenuAnimationEnabled)FinishSelection();
   else{
    // Continue from the last painted position even if several clicks arrive in one frame.
    origin=position;movement.Restart();selection.Start();
   }
   Invalidate();
  }
  void DrawEntry(Graphics g,int index,int y,int width,bool full,Color color,bool clipped){
   var tab=app.tabs.TabPages[index];
   Txt(g,icons[(int)tab.Tag],symbol,color,full?17:10,y,full?31:width-20,Step-7,true,clipped);
   if(full)Txt(g,tab.Text,strong,color,53,y,width-63,Step-7,false,clipped);
  }

  int MenuTop{get{return 92+Math.Max(0,Math.Min(27,(Dip(Width)-70)*27/115));}}
  int Step{get{return Math.Min(51,Math.Max(30,(Dip(Height)-MenuTop-(Dip(Height)>660?190:109))/Math.Max(1,app.tabs.TabCount)));}}
  int Y(int i){return MenuTop+i*Step;}
  static void Lettering(Graphics g,string text,Font face,Color color,int x,int y,int room,float spacing){
   using(var format=StringFormat.GenericTypographic)
   using(var brush=new SolidBrush(color)){
    format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
    float width=g.MeasureString(text,face,PointF.Empty,format).Width;
    float gap=Math.Min(spacing,(room-width)/(text.Length-1));
    float left=x;
    foreach(char c in text){
     string glyph=c.ToString();
     g.DrawString(glyph,face,brush,left,y,format);
     left+=g.MeasureString(glyph,face,PointF.Empty,format).Width+gap;
    }
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);bool full=Width>=185;int w=Width-5;
   Shadow(g,-22,0,w+23,Height-2,22);
   Box(g,blue,-22,0,w+22,Height,22);
   if(full){
    var accent=Color.FromArgb(134,255,241);
    g.DrawImage(logo,17,14,34,34);
    using(var title=new Font("Segoe UI",w<218?14:16,FontStyle.Bold,GraphicsUnit.Pixel))
     Lettering(g,"DOMAINDESK",title,Color.White,62,19,w-107,1.05f);
    Box(g,accent,19,57,3,34,1);
    using(var tagline=new Font("Segoe UI Semibold",11,GraphicsUnit.Pixel)){
     Lettering(g,"ВАШ ПОМОЩНИК",tagline,Color.White,33,53,w-45,1.6f);
     Lettering(g,"В СЛОЖНОМ",tagline,accent,33,72,w-45,1.6f);
    }
   }
   Txt(g,"\uE700",symbol,Color.White,full?w-42:5,full?14:18,full?32:w-10,full?32:45,true);
   Box(g,Color.FromArgb(149,136,207),15,MenuTop-15,w-30,1,0);
   int selected=app.tabs.SelectedIndex;
   position=movement.IsRunning?origin+(selected-origin)*SelectionProgress(movement):selected;
   int top=Y(0)+(int)Math.Round(position*Step),height=Step-7;
   if(hover>=0&&hover<app.tabs.TabCount&&hover!=selected)
    Box(g,Color.FromArgb(130,115,197),10,Y(hover),w-20,height,10);
   if(selected>=0)Box(g,Color.White,10,top,w-20,height,10);
   for(int i=0;i<app.tabs.TabCount;i++){
    int y=Y(i);
    DrawEntry(g,i,y,w,full,y==top?blue:Color.White,false);
    if(y!=top&&y<top+height&&y+height>top){
     var saved=g.Save();
     g.SetClip(new Rectangle(10,top,w-20,height),CombineMode.Intersect);
     DrawEntry(g,i,y,w,full,blue,true);
     g.Restore(saved);
    }
   }
   if(full&&Height>660){
    Txt(g,"КОНТРОЛЛЕР",mini,pale,20,Height-164,w-35,19);
    Txt(g,active<0?"Не выбран":servers[active].Name,strong,Color.White,20,Height-141,w-36,21);
    Box(g,Color.FromArgb(145,131,211),20,Height-106,w-40,5,3);
    Box(g,app.online==false?coral:app.online==true?mint:pale,20,Height-106,app.online==true?w-40:24,5,3);
   }
   Box(g,Color.FromArgb(149,136,207),15,Height-78,w-30,1,0);
   if(full){
    Box(g,Color.FromArgb(249,209,163),15,Height-56,36,36,18);
    Txt(g,(localName??" ").Substring(0,1).ToUpper(),strong,ink,15,Height-56,36,36,true);
    int available=ExitBounds().Left-66;
    Txt(g,localName,strong,Color.White,60,Height-60,available,22);
    Txt(g,Role,mini,pale,60,Height-39,available,20);
   }
   var exit=ExitBounds();
   float cx=exit.X+18,cy=exit.Y+18;
   using(var p=new Pen(IconColors.Blend(Color.White,Color.FromArgb(134,255,241),exitFade[0]),2.5f)){
    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
    g.DrawArc(p,cx-10.5f,cy-10.5f,21,21,228,312);
    g.DrawLine(p,cx-10.5f,cy,cx+5,cy);
    g.DrawLines(p,new[]{new PointF(cx+.5f,cy-4.5f),new PointF(cx+5,cy),new PointF(cx+.5f,cy+4.5f)});
   }
  }
  string Role{get{return Can(Grant.Admin)?"Администратор":"Пользователь";}}
  Rectangle ExitBounds(){
   int w=Dip(Width)-5;
   int left=(w-36)/2;
   if(Dip(Width)>=185){
    var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
    int label=Math.Max(TextRenderer.MeasureText(localName??"",strong,Size.Empty,flags).Width,TextRenderer.MeasureText(Role,mini,Size.Empty,flags).Width);
    left=Math.Min(w-40,60+Dip(label)+17);
   }
   return new Rectangle(left,Dip(Height)-56,36,36);
  }
  int Hit(int x,int y){
   if(y<MenuTop-16)return -2;if(ExitBounds().Contains(x,y))return -3;
   for(int i=0;i<app.tabs.TabCount;i++)if(y>=Y(i)&&y<Y(i)+Step-7)return i;return -1;
  }
  protected override void OnMouseMove(MouseEventArgs e){
   int i=Hit(Dip(e.X),Dip(e.Y));if(hover==i)return;hover=i;Cursor=Cursors.Default;
   exitFade.To(i==-3?0:-1);
   Invalidate();
  }
  protected override void OnMouseLeave(EventArgs e){exitFade.To(-1);hover=-1;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   if(!app.tabs.Enabled||e.Button!=MouseButtons.Left)return;
   int i=Hit(Dip(e.X),Dip(e.Y));
   if(i==-2){app.ToggleRail();}
   else if(i==-3){ForgetLogin();Record("Выход",localName);app.signOut=true;app.Close();}
   else if(i>=0)app.tabs.SelectedIndex=i;
  }
 }
 Rail rail;bool compact,expanded;
 readonly Timer slide=new Timer{Interval=15};
 int RailWidth(){return compact||(!expanded&&Dip(ClientSize.Width)<1080)?Px(70):Math.Min(Px(248),Math.Max(Px(211),ClientSize.Width*16/100));}
 void SizeRail(){slide.Stop();rail.Width=RailWidth();}
 void ToggleRail(){
  compact=RailWidth()>Px(100);expanded=!compact;
  slide.Stop();
  int from=rail.Width,to=RailWidth();
  var watch=System.Diagnostics.Stopwatch.StartNew();
  if(frame!=null)slide.Tick-=frame;
  frame=delegate{
   double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/185);
   int width=from+(int)Math.Round((to-from)*t*t*(3-2*t));if(width!=rail.Width)rail.Width=width;
   if(t>=1){slide.Stop();rail.Invalidate();}
  };
  slide.Tick+=frame;slide.Start();
 }
 EventHandler frame;
 void Shell(){
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  if(Width>area.Width||Height>area.Height)Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
  BackColor=paper;ForeColor=ink;Padding=Padding.Empty;DoubleBuffered=true;
  rail=new Rail(this);Disposed+=delegate{slide.Dispose();};
  var work=new Panel{Dock=DockStyle.Fill,BackColor=paper,Padding=new Padding(Px(22),Px(10),Px(26),Px(5))};
  var footer=new Panel{Dock=DockStyle.Bottom,Height=Px(47)};
  status.Dock=DockStyle.Fill;status.Font=mini;status.ForeColor=ink;indicator.Font=strong;indicator.Width=Px(221);
  footer.Controls.Add(status);footer.Controls.Add(indicator);
  heading=new Label{Dock=DockStyle.Top,Height=26,Font=mini,ForeColor=blue,TextAlign=ContentAlignment.MiddleRight};
  work.Controls.Add(tabs);work.Controls.Add(footer);Controls.Add(work);Controls.Add(rail);
  tabs.SelectedIndexChanged+=delegate{rail.MoveSelection();};
  SizeChanged+=delegate{SizeRail();};SizeRail();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keys){
  if(keys==(Keys.Control|Keys.F)&&tabs.Enabled&&tabs.SelectedTab!=null){
   var box=tabs.SelectedTab.Controls.Find("SectionFind",true).OfType<FindBox>().FirstOrDefault(b=>b.Visible);
   if(box!=null){box.ShowInput(true);return true;}
  }
  if((keys==(Keys.Control|Keys.Tab)||keys==(Keys.Control|Keys.Shift|Keys.Tab))&&tabs.Enabled&&tabs.TabCount>0){
   tabs.SelectedIndex=(tabs.SelectedIndex+(keys.HasFlag(Keys.Shift)?-1:1)+tabs.TabCount)%tabs.TabCount;return true;
  }
  return base.ProcessCmdKey(ref msg,keys);
 }
}
