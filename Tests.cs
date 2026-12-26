using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Cryptography;
partial class Desk {
 public static void TestTemporaryIp(){
  var row=IpInput("172.20.4.5","255.255.255.0",15);
  if(row.Label!="172.20.4.5/24"||row.Valid!=900||row.Preferred!=900||IpInput("10.0.1.5","/16",60).Valid!=3600)throw new Exception("IP lifetime");
  row.Stamp=123;row.Luid=84;
  var other=row;
  if(!row.SameLease(other))throw new Exception("Lease");
  other.Stamp++;if(row.SameLease(other))throw new Exception("Replacement");
  other=row;other.Valid=uint.MaxValue;if(row.SameLease(other))throw new Exception("Permanent IP");
  foreach(string s in new[]{"10.5.9.0 24 30","10.5.9.255 24 30","10.5.9.10 255.0.255.0 30","172.32.0.1 24 30","192.168.1.2 24 0","192.168.1.2 24 90","192.168.1.2 32 15"}){
   var parts=s.Split(' ');
   try{IpInput(parts[0],parts[1],int.Parse(parts[2]));}catch(ArgumentException){continue;}
   throw new Exception("Invalid IP "+s);
  }
  var loop=new LocalIp{Address=new Sock4("127.0.0.1"),Index=(uint)System.Net.NetworkInformation.NetworkInterface.LoopbackInterfaceIndex};
  if(GetUnicastIpAddressEntry(ref loop)!=0||loop.State!=4||loop.Prefix!=8||loop.Luid==0||loop.Stamp==0)throw new Exception("Windows IPv4 layout");
  Console.WriteLine("Temporary IPv4 validation, lifetimes, replacement guard and read-only Windows API OK");
 }
 public static void TestRouting(){
  var row=RouteInput("172.20.7.66","/24","192.168.9.1");
  if(row.Network!="172.20.7.0/24"||row.Valid!=1800||row.Preferred!=1800||!row.Matches(row))throw new Exception("Route normalization");
  if(RouteInput("10.5.9.7","32","192.168.9.1").Network!="10.5.9.7/32")throw new Exception("Host route");
  var other=row;other.Immortal=1;if(row.Matches(other))throw new Exception("Persistent route");
  foreach(string s in new[]{"172.20.7.66 0","172.20.7.66 11","172.20.7.66 33","192.168.9.22 24","8.8.8.8 32","10.0.0.256 32"}){
   try{RouteInput(s.Split(' ')[0],s.Split(' ')[1],"192.168.9.1");}catch(ArgumentException){continue;}
   throw new Exception("Invalid route "+s);
  }
  if(!Routes().Exists(r=>r.Network=="127.0.0.1/32")||!CurrentPath("127.0.0.1",row).Contains("127.0.0.1/32"))throw new Exception("Windows route layout");
 }
 public static void TestControlModes(){
  var vlan=new Nic{IP="172.17.17.42",Mask="/23",Gateway="172.17.16.1"};
  if(!ValidateIP(vlan).Contains("172.17.16.0/23")||vlan.Mask!="255.255.254.0")throw new Exception("VLAN prefix");
  vlan.Mask="24";
  try{ValidateIP(vlan);throw new Exception("Wrong gateway accepted");}catch(ArgumentException){}
  if(!RpcUnavailable(new System.Runtime.InteropServices.COMException("RPC",unchecked((int)0x800706BA)))||
    RpcUnavailable(new UnauthorizedAccessException())||RpcUnavailable(new Exception("Имя ПК не совпадает")))throw new Exception("RPC classification");
  Console.WriteLine("Subnet range, wrong gateway and RPC classification OK");
  var sample=new SessionInfo();
  sample.Add(1,"Console",4,"offline");sample.Add(2,"Console",0,"online");
  if(sample.Active.Count!=1||!sample.Active.ContainsKey(2))throw new Exception("Active session filter");
  if(ShadowControlArguments("pc.example.test",2)!="/v:pc.example.test /f /shadow:2 /control /noConsentPrompt"||
     RdpArguments("pc",null,false)!="/v:pc /f /prompt"||RdpArguments("pc",2,false)!="/v:pc /f /shadow:2")
   throw new Exception("RDP mode separation");
  foreach(int id in new[]{-1,0})try{ShadowControlArguments("pc",id);throw new Exception("Invalid session");}catch(ArgumentException){}
  if(SelectSession(1,()=>-1)!=0||SelectSession(2,()=>1)!=1||SelectSession(2,()=>-1)!=-1)throw new Exception("Session selection");
  try{SelectSession(0,()=>0);throw new Exception("No session");}catch(InvalidOperationException){}
  int old=zoomPercent;
  try{
   foreach(int zoom in zoomSteps){
    SetZoom(zoom);
    foreach(string caption in new[]{"Обычное управление","Теневое управление","Закрыть"}){
     using(var f=ControlModes("pc.example.test")){
      Control target=null;
      foreach(Control c in f.Controls){
       if(c.Text==caption||c.AccessibleName==caption)target=c;
       if(!f.ClientRectangle.Contains(c.Bounds))throw new Exception("Control menu bounds "+zoom);
       foreach(Control other in f.Controls)if(other!=c&&other.Bounds.IntersectsWith(c.Bounds))throw new Exception("Control menu overlap");
      }
      if(target==null||f.CancelButton==null)throw new Exception("Missing control action");
      typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(target,new object[]{EventArgs.Empty});
      if(f.DialogResult!=(caption=="Закрыть"?DialogResult.Cancel:caption=="Теневое управление"?DialogResult.OK:DialogResult.Yes))throw new Exception("Control choice");
     }
    }
   }
  }finally{SetZoom(old);}
  Console.WriteLine("RDP control modes, active sessions, cancellation and all zoom levels OK");
 }
 public static void TestUpdateNotice(){
  var currentVersion=new Version(BuildInfo.Version);
  var next=new Version(currentVersion.Major,currentVersion.Minor,currentVersion.Build+1);
  var sample=ParseRelease(System.Text.Encoding.UTF8.GetBytes("{\"tag_name\":\"v2.0.1\",\"body\":\"- Первый пункт\\r\\n- Второй пункт\\nSHA-256  abc\"}"));
  if(ChangeList(sample.Notes)!="•  Первый пункт\n\n•  Второй пункт"||String.IsNullOrEmpty(ChangeList(null)))throw new Exception("Release description");
  var release=new Release{Tag="v"+next,Number=next};
  string url="https://github.com/"+BuildInfo.Repository+"/releases/download/"+release.Tag+"/";
  var exe=new Package{Name=Installer,Size=100,Url=url+Installer};
  var sig=new Package{Name=Installer+".sig",Size=512,Url=url+Installer+".sig"};
  release.Files=new[]{exe};
  try{ReadyToAnnounce(release,currentVersion);throw new Exception("Incomplete release");}catch(InvalidDataException){}
  release.Files=new[]{exe,sig};
  if(!ReadyToAnnounce(release,currentVersion)||ReadyToAnnounce(release,next))throw new Exception("Notification version");
  int old=zoomPercent;
  try{
   foreach(int zoom in zoomSteps){
    SetZoom(zoom);
    using(var offer=Offer(next.ToString(),sample.Notes+new string('x',2000))){
     var notes=(RichTextBox)offer.Controls.Find("ReleaseNotes",true)[0];
     if(!notes.ReadOnly||notes.DetectUrls||notes.Text.Contains("SHA-256")||notes.Parent.Bottom>=((Button)offer.AcceptButton).Top||
      !notes.Parent.ClientRectangle.Contains(notes.Bounds)||!offer.ClientRectangle.Contains(((Button)offer.AcceptButton).Bounds))
      throw new Exception("Update details layout "+zoom);
    }
    int opened=0;
    var area=new System.Drawing.Rectangle(-1920,0,1920,1040);
    using(var note=UpdateCard(next,area,delegate{opened++;})){
     if(!area.Contains(note.Bounds)||note.Right!=area.Right-14||note.Bottom!=area.Bottom-14)throw new Exception("Notification position");
     Control link=null;
     foreach(Control child in note.Controls){
      if(!note.ClientRectangle.Contains(child.Bounds))throw new Exception("Notification edge");
      if(child.Text.Contains("Проверить"))link=child;
      foreach(Control other in note.Controls)
       if(child!=other&&child.Bounds.IntersectsWith(other.Bounds))throw new Exception("Notification overlap");
     }
     if(opened!=0||link==null)throw new Exception("Notification action");
     typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(link,new object[]{EventArgs.Empty});
     if(opened!=1||!note.IsDisposed)throw new Exception("Notification click");
    }
   }
  }finally{SetZoom(old);}
  Console.WriteLine("Notification version, missing signature, duplicate, layout and click OK");
 }
 class HoverTable:Table{
  public HoverTable():base(new[]{"Имя"},new[]{100}){
   Width=Px(1100);Height=Px(520);Devices=true;
   Icons=new[]{"\uE7B3","\uE7F4","\uE734"};
   for(int i=0;i<50;i++)Items.Add(new ListViewItem("PC"+i));
   Allowed=(r,c)=>c!=2;
   CreateControl();EndUpdate();
  }
  void MoveTo(int index){
   OnMouseMove(new MouseEventArgs(MouseButtons.None,0,Width-Px(110-index*33),Px(66),0));
  }
  int WhitePixels(int index){
   using(var frame=new System.Drawing.Bitmap(Width,Height)){
    DrawToBitmap(frame,ClientRectangle);
    int whites=0;
    for(int x=Width-120+index*33;x<Width-100+index*33;x++)
     for(int y=56;y<76;y++)if(frame.GetPixel(x,y).R>245)whites++;
    return whites;
   }
  }
  static void Finish(){
   System.Threading.Thread.Sleep(190);Application.DoEvents();
  }
  public void Check(){
   MoveTo(-1);int first=WhitePixels(0),second=WhitePixels(1),blocked=WhitePixels(2);
   MoveTo(0);Finish();
   if(WhitePixels(0)<first+100||WhitePixels(1)!=second)throw new Exception("Hover target");
   MoveTo(1);MoveTo(0);MoveTo(1);Finish();
   if(WhitePixels(0)!=first||WhitePixels(1)<second+100)throw new Exception("Hover reversal");
   MoveTo(2);Finish();
   if(WhitePixels(2)!=blocked||WhitePixels(1)!=second)throw new Exception("Disabled hover");
   MoveTo(0);Finish();EndUpdate();
   MoveTo(-1);if(WhitePixels(0)!=first)throw new Exception("Stale hover");
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr ScrollTestMessage(IntPtr hwnd,int message,IntPtr arg,IntPtr data);
 static void CheckScrollbar(Control view,bool bottom){
  using(var frame=new System.Drawing.Bitmap(view.Width,view.Height)){
   view.DrawToBitmap(frame,new System.Drawing.Rectangle(System.Drawing.Point.Empty,view.Size));
   int x=(view.Width+view.ClientSize.Width)/2,y=bottom?view.ClientSize.Height-13:13;
   if(view.Width<=view.ClientSize.Width||frame.GetPixel(x,y).ToArgb()!=ScrollThumb(false).ToArgb())
    throw new Exception("Scroll thumb "+view.GetType().Name+" "+scheme+" "+bottom+" "+view.Size+" "+view.ClientSize+" "+frame.GetPixel(Math.Min(view.Width-1,x),y)+" vs "+ScrollThumb(false));
   if(frame.GetPixel(x,view.ClientSize.Height/2).ToArgb()!=pale.ToArgb())throw new Exception("Scroll track "+view.GetType().Name);
  }
 }
 public static void TestScrollAppearance(){
  int before=scheme,zoom=zoomPercent;
  try{
   SetZoom(100);SetScheme(0);
   using(var host=new Form{ClientSize=new System.Drawing.Size(360,200),StartPosition=FormStartPosition.Manual,Left=-6000,Top=-6000,ShowInTaskbar=false,Opacity=0}){
    var panel=new Sheet("Test"){BackColor=paper,AutoScroll=true,AutoScrollMinSize=new System.Drawing.Size(0,1300)};
    host.Controls.Add(panel);host.Show();host.PerformLayout();
    for(int i=0;i<12;i++){
     var colors=Swatch();SetScheme(i);Recolor(host,colors,Swatch());
     CheckScrollbar(panel,false);
    }
    Action<Control> dragToEnd=view=>{
     var p=view.PointToScreen(new System.Drawing.Point(view.Width-8,12));
     ScrollTestMessage(view.Handle,0xA1,new IntPtr(7),new IntPtr((p.Y<<16)|(p.X&65535)));
     ScrollTestMessage(view.Handle,0x200,new IntPtr(1),new IntPtr(198<<16));
     ScrollTestMessage(view.Handle,0x202,IntPtr.Zero,new IntPtr(198<<16));
    };
    dragToEnd(panel);
    if(panel.AutoScrollPosition.Y!=-1100||panel.Capture)throw new Exception("Panel thumb drag");
    CheckScrollbar(panel,true);
    panel.Visible=false;
    var reader=Agreement.Reader(normal,ink,blue);reader.BackColor=tile;reader.Dock=DockStyle.Fill;
    new ScrollSkin(reader);host.Controls.Add(reader);reader.BringToFront();host.PerformLayout();
    CheckScrollbar(reader,false);
    dragToEnd(reader);CheckScrollbar(reader,true);reader.Visible=false;
    var sessions=new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false,Dock=DockStyle.Fill,BackColor=tile};
    for(int i=0;i<80;i++)sessions.Items.Add("Session "+i);
    new ScrollSkin(sessions);host.Controls.Add(sessions);sessions.BringToFront();host.PerformLayout();
    CheckScrollbar(sessions,false);dragToEnd(sessions);CheckScrollbar(sessions,true);
   }
   Console.WriteLine("Themed scrollbars, all colors, native panel drag and agreement OK");
  }finally{SetScheme(before);SetZoom(zoom);}
 }
 public static void TestHover(){
  int previous=zoomPercent;
  try{
   SetZoom(100);using(var table=new HoverTable())table.Check();
   foreach(int zoom in zoomSteps){
    SetZoom(zoom);
    using(var card=new LocalComputerCard()){
     LayoutScale(card);
     card.Display(new[]{"PC-TEST","192.0.2.12","Windows","Test CPU","16 ГБ"});
     using(var frame=new System.Drawing.Bitmap(card.Width,card.Height))card.DrawToBitmap(frame,card.ClientRectangle);
     foreach(Control c in card.Controls){
      if(!card.ClientRectangle.Contains(c.Bounds))throw new Exception("Local card bounds "+zoom);
      foreach(Control other in card.Controls)if(c!=other&&c is Label&&other is Label&&c.Bounds.IntersectsWith(other.Bounds))
       throw new Exception("Local card overlap "+zoom);
     }
    }
   }
   Console.WriteLine("Local computer card at all zoom levels OK");
  }
  finally{SetZoom(previous);}
  Console.WriteLine("Icon hover, rapid transitions, disabled actions and reset OK");
 }
 class ScrollFixture:Table{
  public ScrollFixture(int kind):base(new[]{"Имя"},new[]{100}){Devices=kind==0;DirectoryUsers=kind==1;Accounts=kind==2;Width=Px(940);Height=Px(500);}
  public void Check(){
   for(int i=0;i<100;i++)Items.Add(new ListViewItem("PC"+i));
   EndUpdate();
   OnKeyDown(new KeyEventArgs(Keys.End));
   if(End!=100||Selected!=99||Start!=100-VisibleRows)throw new Exception("Scroll end");
   OnKeyDown(new KeyEventArgs(Keys.Home));
   for(int i=0;i<VisibleRows;i++)OnKeyDown(new KeyEventArgs(Keys.Down));
   if(Start!=1||Selected!=VisibleRows)throw new Exception("Scroll by row");
   OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Width-Px(10),Px(59),0));
   OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,Width-Px(10),Height,0));
   OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,Width-Px(10),Height,0));
   if(End!=100)throw new Exception("Scroll thumb");
   int opened=-1;Open=(r,p)=>opened=r;
   OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,Px(40),Px(60),0));
   if(opened!=Start)throw new Exception("Open scrolled row");
   OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,120));
   if(SystemInformation.MouseWheelScrollLines!=0&&End==100)throw new Exception("Wheel");
   Items.RemoveRange(2,98);EndUpdate();
   if(Start!=0||End!=2)throw new Exception("Short filter");
  }
 }
 static int HighlightTop(Rail menu){
  using(var frame=new System.Drawing.Bitmap(menu.Width,menu.Height)){
   menu.DrawToBitmap(frame,menu.ClientRectangle);
   for(int y=Px(88);y<Px(500);y++)
    if(frame.GetPixel(menu.Width-Px(18),y).ToArgb()==brand.ToArgb())return y;
  }
  throw new Exception("Missing menu selection");
 }
 static void TestRail(Desk app){
  var original=app.tabs;
  try{
   using(var pages=new Deck())
   using(var menu=new Rail(app)){
    app.tabs=pages;
    foreach(int id in new[]{0,3,1,6})pages.Add(new Sheet("Раздел "+id){Tag=id});
    pages.SelectedIndexChanged+=delegate{menu.MoveSelection();};
    menu.Height=Px(780);menu.CreateControl();
    foreach(int width in new[]{220,70}){
     menu.Width=Px(width);
     int first=HighlightTop(menu);
     pages.SelectedIndex=3;
     System.Threading.Thread.Sleep(75);
     int middle=HighlightTop(menu);
     pages.SelectedIndex=1;pages.SelectedIndex=3;
     System.Threading.Thread.Sleep(220);Application.DoEvents();
     int last=HighlightTop(menu);
     if(Math.Abs(last-first-Px(153))>2||SystemInformation.IsMenuAnimationEnabled&&!(first<middle&&middle<last))
      throw new Exception("Menu movement "+width);
     pages.SelectedIndex=0;menu.Visible=false;menu.Visible=true;
     if(HighlightTop(menu)!=first)throw new Exception("Menu reset");
    }
   }
  }finally{app.tabs=original;}
  Console.WriteLine("Expanded and compact menu, intermediate frame, rapid selection and reset OK");
 }
 static void TestColumnSort(Desk app){
  var a=MachineRow("Alpha","z.test","516");
  var b=MachineRow("beta","a.test","515");
  app.machines.Add(a);app.machines.Add(b);
  app.stateCache[a[1]]=new MachineInfo{Address="192.0.2.105",Network="В сети",Session="Zoya"};
  app.stateCache[b[1]]=new MachineInfo{Address="192.0.2.9",Network="Нет ответа",Session="anna"};
  var first=new[]{a,b,b,a,b,b};
  foreach(int page in new[]{0,7}){
   var list=app.machineLists.Find(t=>(int)t.Parent.Tag==page);
   for(int j=0;j<6;j++){
    list.SortBy(j);
    if(list.Items.Count!=2||list.Items[0].Tag!=first[j])throw new Exception("Ascending "+page+" "+j);
    list.SortBy(j);
    if(list.Items[1].Tag!=first[j])throw new Exception("Descending "+page+" "+j);
   }
   list.SetNetwork("В сети");list.SortBy(2);
   if(list.Items.Count!=1||list.Items[0].Tag!=a)throw new Exception("Filtered sort");
   list.ResetOrder();list.SetNetwork("");
  }
  app.machines.Clear();app.stateCache.Clear();
  Console.WriteLine("All six columns, both directions, filters, management and commands OK");
 }
 static void TestRefresh(){
  using(var app=new Desk(true)){
   TestRail(app);
   TestColumnSort(app);
   int network=0,sessions=0;
   app.catalogReady=true;
   app.machines.Add(MachineRow("A","a.example.test","515"));
   app.machines.Add(MachineRow("B","b.example.test","515"));
   app.readNetwork=(host,dns,sleep)=>{
    network++;
    return Task.FromResult(new MachineInfo{Network="В сети",SessionTarget=host,Address="192.0.2.12"});
   };
   app.readSession=(target,server)=>{
    sessions++;
    var s=new SessionInfo();s.Add(1,"Console",0,"demo");return Task.FromResult(s);
   };
   app.tabs.SelectedTab=app.monitoring;
   app.ScanMachines(app.monitoring,true).GetAwaiter().GetResult();
   if(network!=2||sessions!=0||app.monitorClock.Interval!=30000)throw new Exception("Dashboard checks");
   app.tabs.SelectedTab=app.managementPage;
   app.managementFilters.Search.Text="a";app.homeTable.SortBy(2);app.RenderCurrent();
   app.ScanMachines(app.monitoring,true).GetAwaiter().GetResult();
   if(network!=2||sessions!=0||app.monitorClock.Enabled)throw new Exception("Unexpected automatic refresh");
   app.ScanMachines(app.managementPage,false).GetAwaiter().GetResult();
   if(network!=4||sessions!=2)throw new Exception("Manual refresh");
   app.tabs.SelectedTab=app.monitoring;
   app.ScanMachines(app.monitoring,true).GetAwaiter().GetResult();
   if(network!=6||sessions!=2||app.stateCache["a.example.test"].Logins!="demo")throw new Exception("Session cache");
   app.fav.Clear();app.fav.Add("a.example.test");
   app.tabs.SelectedTab=app.tabs.TabPages.Find(p=>(int)p.Tag==3);
   app.ScanMachines(app.tabs.SelectedTab,false).GetAwaiter().GetResult();
   if(network!=7||sessions!=3)throw new Exception("Favorites refresh");
   app.tabs.SelectedTab=app.managementPage;
   app.readNetwork=(host,dns,sleep)=>{network++;app.tabs.SelectedTab=app.directoryPage;return Task.FromResult(new MachineInfo{Network="В сети"});};
   app.ScanMachines(app.managementPage,false).GetAwaiter().GetResult();
   if(network!=8||sessions!=3||app.scanning)throw new Exception("Stopped refresh");
   Console.WriteLine("Dashboard only, manual WTS, cache, filters, favorites, navigation cancellation OK");
   network=sessions=0;
   app.stateCache.Clear();
   app.machines.Add(MachineRow("C","c.example.test","515"));
   app.machines.Add(MachineRow("A","A.example.test","515"));
   app.readNetwork=(host,dns,sleep)=>{
    network++;
    app.tabs.SelectedTab=app.managementPage;
    return Task.FromResult(new MachineInfo{Network=host.StartsWith("c")?"Нет ответа":"В сети",SessionTarget=host,Address="192.0.2.12"});
   };
   app.tabs.SelectedTab=app.tabs.TabPages.Find(p=>(int)p.Tag==3);
   app.ScanOnLogin().GetAwaiter().GetResult();
   app.tabs.SelectedTab=app.monitoring;
   app.ScanOnLogin().GetAwaiter().GetResult();
   if(network!=3||sessions!=2||app.loginNetwork||app.loginScanPending||app.stateCache["b.example.test"].Logins!="demo")
    throw new Exception("Login scope, repeated login scan or tab switch");
   app.tabs.SelectedTab=app.managementPage;
   app.ScanMachines(app.managementPage,false).GetAwaiter().GetResult();
   if(network!=6||sessions!=4)throw new Exception("Manual scan after login");
   Console.WriteLine("One login pass across tabs, host deduplication, offline handling and manual refresh OK");
  }
 }
 public static void TestAgreement(){
  var testRoot=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(testRoot);
  try{
   var old=Path.Combine(testRoot,"account.bin");
   if(InitialMode(old,Path.Combine(testRoot,"profile.bin"))!=AccessMode.Create)throw new Exception("First run");
   File.WriteAllText(old,"synthetic");
   File.WriteAllText(old+".signin","synthetic");
   if(!Locations.HasData(testRoot))throw new Exception("Existing profile");
   Locations.StartNew(testRoot);
   var empty=Locations.Current(testRoot);
   if(Locations.HasData(testRoot)||empty==testRoot||File.ReadAllText(old)!="synthetic"||
    InitialMode(Path.Combine(empty,"account.bin"),Path.Combine(empty,"profile.bin"))!=AccessMode.Create)throw new Exception("Fresh profile");
   Console.WriteLine("Clean administrator creation, isolated new profile and original data preserved OK");
  }finally{Directory.Delete(testRoot,true);}
  config=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".bin");
  Func<bool> unexpected=delegate{throw new Exception("Unexpected second agreement prompt");};
  try{
   Register("owner","test-owner");
   Unlock(File.ReadAllBytes(config),"owner","test-owner");
   if(AcceptCurrentTerms(()=>false)||current.AcceptedTerms!="")throw new Exception("Refusal");
   using(var dialog=AgreementDialog(true)){
    var box=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<Tick>(dialog.Controls));
    var accept=(Button)dialog.AcceptButton;
    if(accept.Enabled||box.Checked||dialog.CancelButton==null)throw new Exception("Default consent");
    box.Checked=true;
    if(!accept.Enabled)throw new Exception("Checkbox");
    box.Checked=false;
    if(accept.Enabled)throw new Exception("Unchecked");
   }
   if(!AcceptCurrentTerms(()=>true))throw new Exception("First acceptance");
   Unlock(File.ReadAllBytes(config),"owner","test-owner");
   AcceptCurrentTerms(unexpected);
   var profile=new Server{Title="Branch",Domain="example.test",Address="dc.example.test",Login="test",Password="test",Dns=""};
   Commit(new System.Collections.Generic.List<Server>{profile},0);
   using(var sample=new Desk(true)){
    var theme=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<ThemeSwitch>(sample.rail.Controls));
    var day=Swatch();
    sample.StartTheme(6,true);
    var dark=sample.fadeTo;
    sample.RenderThemeFrame(.5);
    if(paper==day[0]||paper==dark[0]||sample.BackColor!=paper||theme.BackColor!=side||
       sample.serverList.BackColor!=paper||sample.switchPosition!=.5)throw new Exception("Theme midpoint");
    var middle=Swatch();
    sample.StartTheme(0,true);
    if(!System.Linq.Enumerable.SequenceEqual(middle,Swatch()))throw new Exception("Theme jump on reversal");
    sample.RenderThemeFrame(.5);
    if(sample.switchPosition!=.25||paper.R<=middle[0].R)throw new Exception("Reverse theme");
    sample.FinishTheme();
    if(sample.themeTimer.Enabled||!System.Linq.Enumerable.SequenceEqual(day,Swatch()))throw new Exception("Theme end");
    sample.StartTheme(4,true);
    sample.RenderThemeFrame(.35);
    if(paper!=day[0]||brand==day[11]||brand==sample.fadeTo[11])throw new Exception("Palette interpolation");
    var interrupted=brand;
    sample.StartTheme(5,true);
    if(interrupted!=brand)throw new Exception("Palette restart");
    sample.FinishTheme();
    sample.StartTheme(0,false);
    sample.StartPosition=FormStartPosition.Manual;sample.Location=new System.Drawing.Point(-6000,-6000);
    sample.ShowInTaskbar=false;sample.Opacity=0;sample.Show();Application.DoEvents();
    sample.ChooseScheme(6);
    var timeout=System.Diagnostics.Stopwatch.StartNew();
    int frames=0;
    sample.BackColorChanged+=delegate{frames++;};
    while(sample.themeTimer.Enabled&&timeout.ElapsedMilliseconds<2500){
     System.Threading.Thread.Sleep(5);Application.DoEvents();
    }
    if(frames<2||sample.themeTimer.Enabled||sample.BackColor!=dark[0]||theme.BackColor!=side)throw new Exception("Theme animation timer "+frames+" "+timeout.ElapsedMilliseconds+" "+sample.BackColor+" "+dark[0]+" "+theme.BackColor+" "+side+" "+sample.themeTimer.Enabled);
    Console.WriteLine("Live theme timer: "+frames+" frames in "+timeout.ElapsedMilliseconds+" ms");
    sample.ChooseScheme(10);
    if(!sample.themeTimer.Enabled||brand!=dark[11])throw new Exception("Palette transition skipped");
    sample.RenderThemeFrame(.5);
    if(brand==dark[11]||brand==sample.fadeTo[11])throw new Exception("Palette midpoint");
    sample.FinishTheme();
    sample.ChooseScheme(4);
    if(!sample.themeTimer.Enabled||paper!=dark[0])throw new Exception("Light transition skipped");
    sample.FinishTheme();
    sample.Hide();sample.ChooseScheme(0);
    Console.WriteLine("Theme interpolation, synchronized switch, rapid reversal and accent retargeting OK");
    for(int i=1;i<=12;i++){
     sample.ChooseScheme(i%12);
     if(current.Appearance!=i%12||scheme!=i%12||sample.BackColor!=paper||sample.serverList.BackColor!=paper||theme.BackColor!=side)
      throw new Exception("Theme switch "+i);
     using(var dialog=new Popup("Test","",500,300)){
      if(dialog.BackColor!=paper||dialog.ForeColor!=ink)throw new Exception("Dialog theme");
     }
    }
    sample.ChooseScheme(10);
   }
   Unlock(File.ReadAllBytes(config),"owner","test-owner");
   if(current.Appearance!=10)throw new Exception("Theme not saved");
   SetScheme(0);
   TestRefresh();
   ChangeAccounts(null,NewOperator("reader","test-reader",Grant.Home));
   Unlock(File.ReadAllBytes(config),"reader","test-reader");
   if(current.Appearance!=0)throw new Exception("Shared appearance");
   current.Appearance=3;
   if(AcceptCurrentTerms(()=>false))throw new Exception("Consent shared between users");
   AcceptCurrentTerms(()=>true);
   RememberLogin("test-reader");
   if(!ResumeLogin()||servers.Count!=1||servers[0].Name!="Branch")throw new Exception("Resume");
   AcceptCurrentTerms(unexpected);
   current.AcceptedTerms=TermsId(Agreement.Text+" changed");Save(false);
   if(!ResumeLogin()||AcceptCurrentTerms(()=>false))throw new Exception("Changed terms");
   AcceptCurrentTerms(()=>true);
   string code=NewCode();ProtectRecovery(current,"test-reader",code);
   ResetPassword("reader",code,"test-renew");
   Unlock(File.ReadAllBytes(config),"reader","test-renew");AcceptCurrentTerms(unexpected);
   Unlock(File.ReadAllBytes(config),"owner","test-owner");AcceptCurrentTerms(unexpected);
   if(current.Appearance!=10||accounts[1].Appearance!=3)throw new Exception("Appearance lost on password reset");
   ChangeAccounts(accounts[1],NewOperator("reader","new-password",Grant.DirectoryTab));
   Unlock(File.ReadAllBytes(config),"reader","new-password");AcceptCurrentTerms(unexpected);
   if(current.Appearance!=3)throw new Exception("Appearance lost on account edit");
   Console.WriteLine("Twelve theme combinations, per-account persistence, password reset and dialogs OK");
   Unlock(File.ReadAllBytes(config),"owner","test-owner");
   ChangeAccounts(accounts[1],null);
   ChangeAccounts(null,NewOperator("reader","test-again",Grant.Home));
   Unlock(File.ReadAllBytes(config),"reader","test-again");
   if(current.Appearance!=0)throw new Exception("Deleted appearance reused");
   if(AcceptCurrentTerms(()=>false))throw new Exception("Deleted account consent reused");
   File.AppendAllText(config,"changed");
   try{AcceptCurrentTerms(()=>true);throw new Exception("Stale save succeeded");}catch(IOException){}
   if(current.AcceptedTerms!="")throw new Exception("Failed save recorded");
   Console.WriteLine("Per-user agreement, refusal, changed terms, auto-login, profile, reset, recreation and failed save OK");
  }finally{ForgetLogin();File.Delete(config);}
 }
 public static void Test(){
  for(int kind=0;kind<4;kind++)using(var list=new ScrollFixture(kind))list.Check();
  using(var strip=new InfoStrip()){
   strip.Set("Ошибка",true);if(!strip.Error)throw new Exception("Error ticker");
   strip.Text="OK";if(strip.Error)throw new Exception("Stale ticker");
  }
  Console.WriteLine("All tables: wheel, keyboard, thumb, double click, filters and error strip OK");
  using(var terms=AgreementDialog()){
   var reader=System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<DialogCard>(terms.Controls)).Controls[0] as RichTextBox;
   if(reader==null||!reader.ReadOnly||reader.Text!=Agreement.Text||terms.CancelButton==null)throw new Exception("About agreement");
  }
  config=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".bin");
  try{
   if(DisplayScale(1920,1080,1)!=1.25f||DisplayScale(2560,1440,1)!=1.5f||DisplayScale(1920,1080,1.5f)!=1.5f||DisplayScale(1366,768,1)!=1)throw new Exception("Display scaling");
   if((int)normal.Size!=Px(14)||mini.Size<Px(12))throw new Exception("Font scaling");
   Console.WriteLine("Full HD, QHD, small screen and Windows scale OK");
   string gateName=InstanceName()+".Test."+Guid.NewGuid().ToString("N");
   using(var primary=new System.Threading.Mutex(true,gateName)){
    try{
     bool second=System.Threading.Tasks.Task.Run(()=>{using(var gate=new System.Threading.Mutex(false,gateName)){if(!gate.WaitOne(0))return false;gate.ReleaseMutex();return true;}}).Result;
     if(second)throw new Exception("Second instance accepted");
    }finally{primary.ReleaseMutex();}
   }
   if(MagicPacket("00:11:22:33:44:55").Length!=102)throw new Exception("MAC");
   if(PowerFlags(0,false)!=8||PowerFlags(1,false)!=2||PowerFlags(0,true)!=12||PowerFlags(1,true)!=6)throw new Exception("Power command flags");
   if(!RetryAfterWake(1722)||RetryAfterWake(5)||RetryAfterWake(1326))throw new Exception("Wake retry policy");
   if(RdpArguments("pc",null,false)!="/v:pc /f /prompt"||RdpArguments("pc",3,false)!="/v:pc /f /shadow:3"||RdpArguments("pc",3,true)!="/v:pc /f /shadow:3 /noConsentPrompt")throw new Exception("Full screen");
   Console.WriteLine("Power flags, wake retry and full screen arguments OK");
   var testHost="test-"+Guid.NewGuid().ToString("N")+".invalid";
   try{
    if(NormalizeMac("FF:FF:FF:FF:FF:FF")!=""||NormalizeMac("00-00-00-00-00-00")!=""||NormalizeMac("invalid")!="")throw new Exception("Invalid MAC accepted");
    var local=System.Net.IPAddress.Parse("192.0.2.10");
    var mask4=System.Net.IPAddress.Parse("255.255.255.0");
    if(!SameLan(local,mask4,System.Net.IPAddress.Parse("192.0.2.40"))||SameLan(local,mask4,System.Net.IPAddress.Parse("192.0.2.255"))||SameLan(local,mask4,System.Net.IPAddress.Parse("192.0.3.40"))||SameLan(local,mask4,local))throw new Exception("Subnet validation");
    RememberAuto(testHost,"02:11:22:33:44:55");
    if(KnownMac(testHost.ToUpperInvariant())!="02-11-22-33-44-55")throw new Exception("Auto save");
    RememberAuto(testHost,"");
    if(KnownMac(testHost)!="02-11-22-33-44-55")throw new Exception("Offline MAC lost");
    Remember(testHost,"02:00:00:00:00:11");RememberAuto(testHost,"02:11:22:33:44:66");
    if(KnownMac(testHost)!="02-00-00-00-00-11")throw new Exception("Manual priority");
    Microsoft.Win32.Registry.SetValue(MacKey(testHost),"MAC","");
    if(KnownMac(testHost)!="02-11-22-33-44-66"||MagicPacket(KnownMac(testHost))[101]!=0x66)throw new Exception("Wake address");
    Console.WriteLine("MAC cache, manual override, offline reuse, subnet and packet validation OK");
   }finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(MacKey(testHost).Substring(@"HKEY_CURRENT_USER\".Length),false);}
   Func<int> unexpectedDialog=delegate{throw new Exception("Unexpected session dialog");};
   if(SelectSession(1,unexpectedDialog)!=0)throw new Exception("Single session");
   if(SelectSession(2,()=>1)!=1||SelectSession(3,()=>-1)!=-1)throw new Exception("Session picker");
   try{SelectSession(0,unexpectedDialog);throw new Exception("Missing session accepted");}catch(InvalidOperationException){}
   Console.WriteLine("Single session without prompt, multi-session selection, cancel, no sessions OK");
   bool badAddress=false;
   try{ValidateIP(new Nic{IP="192.0.2.42",Mask="255.255.255.0",Gateway="192.0.3.1"});}catch(Exception){badAddress=true;}
   if(!badAddress)throw new Exception("Wrong gateway accepted");
   ValidateIP(new Nic{IP="192.0.2.42",Mask="255.255.255.0",Gateway="192.0.2.1"});
   Register("operator","local-test");
   current.Rights=(Grant)8191;Save(false);
   var data=File.ReadAllBytes(config);
   try{Unlock(data,"wrong","local-test");throw new Exception();}catch(CryptographicException){}
   try{Unlock(data,"operator","wrong");throw new Exception();}catch(CryptographicException){}
   Unlock(data,"operator","local-test");
   if(!Can(Grant.Execute)||!ShowTab(Grant.Monitor))throw new Exception("Admin migration");
   using(var f=new Desk(true)){var handle=f.tabs.Handle;Console.WriteLine(f.tabs.SelectedIndex);
    if(f.tabs.TabCount!=9||(int)f.tabs.SelectedTab.Tag!=5||domain!=""||secret!="")throw new Exception();
    f.RefreshAD().GetAwaiter().GetResult();
   }
   workstationDns="192.0.2.2";controller="192.0.2.1";domain="corp.local";user=@"CORP\operator";secret="test-only";silent=true;
   Save(false);secret=null;Unlock(File.ReadAllBytes(config),"operator","local-test");
   if(workstationDns!="192.0.2.2"||controller!="192.0.2.1"||Locate(domain,controller)!=controller||secret!="test-only"||!silent||!Host(domain)||Host("bad /control"))throw new Exception();
   if(!Can(Grant.Execute)||!ShowTab(Grant.Monitor))throw new Exception("Admin migration");
   using(var f=new Desk(true)){var handle=f.tabs.Handle;Console.WriteLine(f.tabs.SelectedIndex);if(f.tabs.SelectedIndex!=0)throw new Exception();}
   using(var m=new MemoryStream()){
    using(var w=new BinaryWriter(m)){w.Write(domain);w.Write(user);w.Write(secret);w.Write(silent);}
    var blob=ProtectedData.Protect(m.ToArray(),Key("local-test",sessionSalt),DataProtectionScope.CurrentUser);
    byte[] old=new byte[16+blob.Length];sessionSalt.CopyTo(old,0);blob.CopyTo(old,16);
    Unlock(old,"newlogin","local-test",true);
    Save(false);Unlock(File.ReadAllBytes(config),"newlogin","local-test");
    if(secret!="test-only"||localName!="newlogin")throw new Exception();
   }
   if(!DescribeConnectionError(new System.ComponentModel.Win32Exception(1722),"pc").Contains("1722")||ResolveTarget("localhost","")!="localhost")throw new Exception();
   if(servers.Count!=1||active!=0)throw new Exception("Migration");
   var next=new System.Collections.Generic.List<Server>(servers);
   for(int i=1;i<5;i++)next.Add(new Server{Domain="corp.local",Title="Branch "+i,Address="dc"+i+".corp.local",Login="operator"+i,Password="dummy"+i,Dns="",Silent=false});
   Commit(next,3);
   Unlock(File.ReadAllBytes(config),"newlogin","local-test");
   if(servers[3].Name!="Branch 3"||active!=3||servers.Count!=5||controller!="dc3.corp.local"||secret!="dummy3")throw new Exception("Profile restore");
   var six=new System.Collections.Generic.List<Server>(servers);six.Add(Server.Current());
   bool rejected=false;try{Commit(six,5);}catch(Exception){rejected=true;}
   if(!rejected||servers.Count!=5)throw new Exception("Limit");
   Commit(servers,0);
   if(secret!="test-only"||controller!=""||domain!="corp.local")throw new Exception("Switch");
   int originalZoom=zoomPercent;
   Desk lastWindow=null;
   foreach(int percent in new[]{150,125,115,100,90,0}){
    SetZoom(percent);
    using(var sample=new Desk(true,lastWindow)){
     sample.StartPosition=System.Windows.Forms.FormStartPosition.Manual;sample.Location=new System.Drawing.Point(-6000,-6000);
     sample.Opacity=0;sample.ShowInTaskbar=false;
     sample.Shown+=delegate{
      sample.tabs.SelectedTab=sample.serverPage;
      var zoom=System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<ZoomCard>(sample.serverList.Controls));
      sample.serverList.Dock=DockStyle.None;
      sample.serverList.Size=new System.Drawing.Size(Px(1420),Px(1020));
      var last=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<ProfileListCard>(sample.serverList.Controls));
      if(last.Left<=zoom.Right||last.Top!=Px(410))throw new Exception("Two rows "+percent);
      if(percent==90&&Environment.GetEnvironmentVariable("DD_PREVIEW_SETTINGS")=="1"){
       using(var settingsPreview=new System.Drawing.Bitmap(Px(1390),Px(780))){
        using(var g=System.Drawing.Graphics.FromImage(settingsPreview))g.Clear(paper);
        foreach(Control part in sample.serverList.Controls)if(part.Visible)part.DrawToBitmap(settingsPreview,part.Bounds);
        settingsPreview.Save("preview-settings.png");
       }
      }
      sample.serverList.Width=Px(800);
      if(last.Left!=zoom.Left||last.Top!=Px(758))throw new Exception("Single column "+percent);
      var cards=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<NetworkCard>(sample.serverList.Controls));
      if(cards.Length!=2||cards[0].Bounds.IntersectsWith(cards[1].Bounds))throw new Exception("Network cards "+percent);
      foreach(var card in cards){
       if(zoom.Bounds.IntersectsWith(card.Bounds)||!card.ClientRectangle.Contains(card.Controls[0].Bounds))throw new Exception("Network card layout "+percent);
       var profiles=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<ProfileListCard>(sample.serverList.Controls));
       if(profiles.Bounds.IntersectsWith(card.Bounds)||card.Width!=profiles.Width||zoom.Width!=card.Width)throw new Exception("Settings column "+percent);
       foreach(Control child in profiles.Controls)if(!profiles.ClientRectangle.Contains(child.Bounds))throw new Exception("Server list bounds "+percent);
      }
      foreach(System.Windows.Forms.Control button in zoom.Controls)
       if(button.Left<0||button.Right>zoom.Width||button.Bottom>zoom.Height||!button.Visible)throw new Exception("Zoom controls "+percent);
      if(sample.Font.Size!=Px(14)||rowName.Size!=Px(13)||lastWindow!=null&&!sample.catalogReady)throw new Exception("Zoom session "+percent);
      sample.catalogReady=true;sample.zoomBounds=sample.Bounds;sample.Close();
     };
     System.Windows.Forms.Application.Run(sample);
     lastWindow=sample;
    }
   }
   SetZoom(originalZoom);
   Console.WriteLine("Zoom redraw, settings buttons, session and disabled AD rows OK");
   using(var f=new Desk(true)){
    var handle=f.tabs.Handle;
    f.ShowServerList();
    int rows=0;
    var group=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<ProfileListCard>(f.serverList.Controls));
    foreach(System.Windows.Forms.Control control in group.Controls)if(control is ServerLine)rows++;
    if(rows!=5||f.fullEditor!=null)throw new Exception("Compact profiles");
    f.OpenEditor(1);
    if(f.fullEditor==null||f.editIndex!=1)throw new Exception("Edit server");
    f.ShowServerList();
    if(f.fullEditor!=null||f.editIndex!=-1)throw new Exception("Close editor");
    string passwordBefore=servers[0].Password;
    f.RenameServer(0,"  Основной офис  ");
    f.RenameServer(1,"Архив");
    Unlock(File.ReadAllBytes(config),"newlogin","local-test");
    if(servers[0].Name!="Основной офис"||servers[1].Name!="Архив"||active!=0||servers[0].Password!=passwordBefore||!f.selector.Text.StartsWith("Основной офис"))throw new Exception("Server title persistence");
    try{f.RenameServer(0,"архив");throw new Exception("Duplicate title accepted");}catch(ArgumentException){}
    Console.WriteLine("Active and inactive server names, password preservation and selector OK");
    var latest=ParseRelease(System.Text.Encoding.UTF8.GetBytes("{\"tag_name\":\"v2.0.1\"}"));
    if(latest.Number!=new Version(2,0,1))throw new Exception("Release version");
    using(var rights=f.OperatorDialog(new Operator{Name="example",Rights=Grant.Home|Grant.View|Grant.Consent|Grant.CustomTabs})){
     int options=0,marked=0;
     foreach(System.Windows.Forms.Control card in rights.Controls)if(card is DialogCard)foreach(System.Windows.Forms.Control child in card.Controls)if(child is Tick){
      options++;if(((Tick)child).Checked)marked++;
      if(!card.ClientRectangle.Contains(child.Bounds))throw new Exception("Clipped checkbox");
     }
     if(options!=15||marked!=3||rights.CancelButton==null||rights.AcceptButton==null)throw new Exception("Operator dialog");
    }
    using(var network=f.NetworkDialog("demo",new System.Collections.Generic.List<Nic>{new Nic{Name="Test",Dhcp=true}})){
     foreach(System.Windows.Forms.Control c in network.Controls)if(c is EntryField&&((EntryField)c).Value.Enabled)throw new Exception("DHCP fields");
    }
    Console.WriteLine("Permission cards and DHCP fields OK");
    using(var offer=Offer("2.0.1"))if(offer.CancelButton==null||offer.AcceptButton==null)throw new Exception("Release prompt");
    f.Health(true);if(!f.indicator.Text.Contains("Сервер доступен"))throw new Exception("Green");
    f.Health(false);if(!f.indicator.Text.Contains("Сервер недоступен"))throw new Exception("Red");
    var row=MachineRow("WORK-01","work-01.example.test","515");
    f.machines.Add(row);f.stateCache[row[1]]=new MachineInfo{Address="192.0.2.15",Network="В сети",Session=new SessionInfo().Summary};
    f.renders[0]();
    var line=f.machineLists[0].Items[0];
    if(line.SubItems.Count!=6||line.SubItems[0].Text!="WORK-01"||line.SubItems[1].Text!=row[1]||line.SubItems[2].Text!="192.0.2.15"||line.SubItems[4].Text!="Вход не выполнен"||line.SubItems[5].Text!="Компьютер")throw new Exception("Computer columns");
    if(f.tabs.SelectedTab!=f.monitoring||f.tabs.TabPages[1].Text!="Избранное"||f.tabs.TabPages[2].Text!="Управление")throw new Exception("Menu order");
    if(f.rail.Cursor!=System.Windows.Forms.Cursors.Default)throw new Exception("Menu pointer");
    var person=new[]{"Анна","demo","","",Guid.NewGuid().ToString("N"),"512","demo@example.test","",""};
    if(DirectoryFlags(person,"support@example.test")!=512||ValidateDirectoryInput(true,"x","y")==""||ValidateDirectoryInput(false,"Анна","bad/name")==""||ValidateDirectoryInput(false,"Анна","demo")!="")throw new Exception("Directory validation");
    try{DirectoryFlags(person,@"EXAMPLE\demo");throw new Exception("Service account");}catch(InvalidOperationException){}
    var adRow=new string[directoryFields.Length];person.CopyTo(adRow,0);
    if(!MatchesUser(adRow,0)||MatchesUser(adRow,1))throw new Exception("Unknown lock state");
    foreach(int mode in new[]{1,2,3}){
     adRow[5]=mode==2?"514":"512";adRow[9]=mode==1?"8388608":"8388624";
     for(int filter=0;filter<4;filter++)if(MatchesUser(adRow,filter)!=(filter==0||filter==mode))throw new Exception("AD filter "+filter);
    }
    if(DirectoryFlags(adRow,"support@example.test")!=512)throw new Exception("Locked user snapshot");
    adRow[9]="0";
    if(MatchesUser(adRow,3)||!MatchesUser(adRow,1))throw new Exception("Unlock filter transition");
    person[7]="1";
    try{DirectoryFlags(person,"support@example.test");throw new Exception("Protected account");}catch(InvalidOperationException){}
    foreach(bool disabled in new[]{true,false})using(var adMenu=new ActionWindow("demo",false,disabled)){
     if(adMenu.Items.Length!=4||!adMenu.Items[2].Text.StartsWith(disabled?"Включить":"Отключить")||adMenu.Items[3].Enabled==disabled)throw new Exception("AD actions");
    }
    int writes=0,lockState=0x800010;
    Action clearLock=delegate{writes++;lockState=0x800000;};
    if(!UnlockDirectoryUser(512,()=>lockState,clearLock)||UnlockDirectoryUser(512,()=>lockState,clearLock)||writes!=1)throw new Exception("AD unlock");
    try{UnlockDirectoryUser(514,()=>16,clearLock);throw new Exception("Disabled user");}catch(InvalidOperationException){}
    try{UnlockDirectoryUser(512,()=>null,clearLock);throw new Exception("Missing lock flag");}catch(InvalidOperationException){}
    try{UnlockDirectoryUser(512,()=>16,delegate{});throw new Exception("Lock verification");}catch(InvalidOperationException){}
    if(writes!=1)throw new Exception("Unexpected AD write");
    Console.WriteLine("AD menu, unlock, input validation and protected users OK (offline)");
    var screenshotStats=new DailyStats();
    for(int sampleIndex=0;sampleIndex<940;sampleIndex++)screenshotStats.Sample(sampleIndex<168?"В сети":sampleIndex%2==0?"Не в сети":"Нет ответа");
    screenshotStats.Sample("Нет DNS");screenshotStats.Sample("Неизвестно");
    if(screenshotStats.Samples!=940||screenshotStats.Online!=168||screenshotStats.Average.Replace(',','.')!="17.9%")throw new Exception("Daily percentage");
    f.catalogReady=true;
    var ctrl=MachineRow("dc","dc.example.test","516");
    f.machines.Add(ctrl);
    f.stateCache[ctrl[1]]=new MachineInfo{Network="Нет ответа"};
    var day=f.Today();day.Sample("В сети");day.Sample("Нет ответа");day.Sample("Нет DNS");
    f.UpdateSummary();var cards=f.overview.Cards;
    if(cards.Length!=3||cards[1].Value!="2"||cards[1].Number(0)!="1"||cards[1].Number(1)!="1"||cards[0].Parts[2]!=servers.Count||cards[2].Parts[0]!=1||cards[2].Parts[1]!=1||String.Join(",",f.overview.Counts)!="1,1,0,0,0"||cards[2].Value!="50%")throw new Exception("Summary statistics");
    day.Stopped.Add(row[1]);day.Stopped.Add(row[1]);day.Stopped.Add(ctrl[1]);day.Stopped.Add("unrelated");
    f.UpdateSummary();if(f.overview.Cards[2].Value!="50%"||!f.overview.Cards[2].Note.EndsWith(": 1"))throw new Exception("Distinct PCs");
    day.Day=DateTime.Today.AddDays(-1);if(f.Today().Samples!=0)throw new Exception("Midnight");
    f.UpdateSummary();
    if(f.overview.Cards[2].Value!="—"||f.overview.Cards[2].Parts[0]!=0)throw new Exception("Empty daily chart");
    f.Today().Sample("В сети");f.UpdateSummary();
    if(f.overview.Cards[2].Value!="100%"||f.overview.Cards[2].Parts[1]!=0)throw new Exception("Full daily chart");
    Console.WriteLine("Dashboard segments, pending servers, shutdown count, empty and full daily charts OK");
    var pc2=MachineRow("Offline","offline.example.test","515");
    var noDns=MachineRow("DNS","dns.example.test","515");
    var unknownPc=MachineRow("Pending","pending.example.test","515");
    f.machines.Add(noDns);f.stateCache[noDns[1]]=new MachineInfo{Network="Нет DNS"};
    f.machines.Add(unknownPc);
    f.machines.Add(pc2);f.stateCache[pc2[1]]=new MachineInfo{Network="Не в сети"};
    f.StartPosition=System.Windows.Forms.FormStartPosition.Manual;f.Location=new System.Drawing.Point(-6000,-6000);
    f.ShowInTaskbar=false;f.Opacity=0;f.Show();System.Windows.Forms.Application.DoEvents();
    foreach(Sheet section in f.tabs.TabPages){
     if(section.Controls.Find("SectionFind",true).Length!=1)throw new Exception("Search missing "+section.Text);
    }
    f.tabs.SelectedTab=f.managementPage;
    var searchBox=f.managementFilters.Find;
    searchBox.ShowInput(true);searchBox.Input.Text="OFFLINE.EXAMPLE.TEST";
    if(f.homeTable.Items.Count!=1||!searchBox.Input.Visible||searchBox.Right>f.selector.Left)throw new Exception("Inline search");
    searchBox.ShowInput(false);
    if(f.homeTable.Items.Count!=f.machines.Count||searchBox.Input.Visible)throw new Exception("Clear search");
    if(!ServerMatches(servers[0],"основной")||ServerMatches(servers[1],"основной"))throw new Exception("Server search");
    Console.WriteLine("Section search, server matching, reset and picker spacing OK");
    f.tabs.SelectedTab=f.monitoring;
    if(f.overview.UserLinks[0].Enabled||f.overview.UserLinks[0].Text!="—")throw new Exception("Missing directory");
    foreach(string bits in new[]{"0","0","16","16",""}){
     var record=(string[])adRow.Clone();record[9]=bits;
     if(f.people.Count==2)record[5]="514";
     f.people.Add(record);
    }
    f.peopleReady=true;
    for(int mode=0;mode<4;mode++){
     f.tabs.SelectedTab=f.monitoring;f.RefreshUserMetrics();
     f.directoryFilters.Search.Text="stale";f.directoryTable.Start=200;
     int expected=new[]{5,2,1,1}[mode];
     var button=f.overview.UserLinks[mode];
     if(!button.Enabled||button.Text!=expected.ToString())throw new Exception("User count "+mode);
     button.PerformClick();
     if(f.tabs.SelectedTab!=f.directoryPage||f.directoryTable.Start!=0||f.directoryFilters.Mode!=mode||
      f.directoryFilters.Search.Text!=""||f.directoryTable.Items.Count!=expected)throw new Exception("AD navigation "+mode);
    }
    f.people.Clear();f.tabs.SelectedTab=f.monitoring;
    if(f.overview.UserLinks[0].Text!="0")throw new Exception("Empty directory");
    Console.WriteLine("All four AD dashboard counters, navigation, empty and unknown states OK");
    foreach(Metric metric in Enum.GetValues(typeof(Metric))){
     f.tabs.SelectedTab=f.monitoring;f.UpdateSummary();
     f.managementFilters.Search.Text="stale";f.homeTable.SortBy(2);f.homeTable.Start=100;
     f.homeTable.NetworkFilter="Нет DNS";f.managementFilters.Mode=2;
     f.overview.Links[(int)metric].PerformClick();
     var result=f.homeTable;
     if(f.tabs.SelectedTab!=f.managementPage||result.Start!=0||result.SortColumn!=-1||f.managementFilters.Search.Text!="")throw new Exception("Navigation "+metric);
     if(result.Items.Count!=(metric==Metric.PC?4:1))throw new Exception("Dashboard count "+metric);
     if(result.Items[0].Tag!=(new[]{row,ctrl,row,ctrl,pc2,noDns,unknownPc}[(int)metric]))throw new Exception("Dashboard row "+metric);
    }
    f.homeTable.SetNetwork("");f.managementFilters.Mode=0;
    f.machines.Remove(noDns);f.stateCache.Remove(noDns[1]);f.machines.Remove(unknownPc);
    f.machines.Remove(pc2);f.stateCache.Remove(pc2[1]);
    f.machines.Remove(ctrl);f.stateCache.Remove(ctrl[1]);
    Console.WriteLine("All seven dashboard clicks, clearing previous filters and first page OK");
    f.tabs.SelectedIndex=2;
    var tab=f.homeTable;
    var second=MachineRow("Second","second.example.test","515");
    var third=MachineRow("Third","third.example.test","515");
    var last=MachineRow("Last","last.example.test","515");
    f.machines.Add(second);f.machines.Add(third);f.machines.Add(last);
    f.stateCache[second[1]]=new MachineInfo{Address="192.0.2.2",Network="Нет ответа"};
    f.stateCache[third[1]]=new MachineInfo{Address="192.0.2.101",Network="В сети"};
    tab.SortBy(2);
    if(tab.Items[0].Tag!=second||tab.Items[1].Tag!=row||tab.Items[2].Tag!=third||tab.Items[3].Tag!=last)throw new Exception("Numeric IP order");
    tab.SetNetwork("Нет ответа");
    if(tab.Items.Count!=1||tab.Items[0].Tag!=second)throw new Exception("No reply");
    tab.SetNetwork("В сети");
    tab.SortBy(2);
    if(tab.Items.Count!=2||tab.Items[0].Tag!=third||tab.Items[1].Tag!=row)throw new Exception("Online descending");
    f.ApplyState(last[1],new MachineInfo{Address="192.0.2.200",Network="В сети"});
    f.renders[0]();
    if(tab.Items.Count!=3||tab.Items[0].Tag!=last)throw new Exception("Delayed state");
    tab.ResetOrder();tab.SetNetwork("");
    if(tab.Items.Count!=4||tab.Items[0].Tag!=row||tab.NeedsStates)throw new Exception("Clear filters");
    f.machines.RemoveRange(1,3);f.renders[0]();
    Console.WriteLine("IP order, network filters, late results and reset OK");
    var noReply=new MachineInfo();NoReply(noReply,null);
    if(noReply.Session!="Неизвестно"||noReply.Network!="Нет ответа")throw new Exception("False sleep");
    NoReply(noReply,DateTime.Now);
    if(noReply.Session!="Сон по журналу")throw new Exception("Sleep");
    var snapshot=new SessionInfo();
    snapshot.Add(5,"RDP-Tcp#0",4,"offline");
    if(snapshot.Summary!="Сеанс отключён")throw new Exception("Disconnected");
    snapshot.Add(7,"RDP-Tcp#1",0,"remote");
    if(snapshot.Summary!="remote")throw new Exception("Remote");
    snapshot.Add(8,"Console",0,"local-user");
    snapshot.Add(9,"Console",0,"");
    var sample=new MachineInfo{Network="В сети"};
    sample.SetSession(snapshot);f.stateCache[row[1]]=sample;f.renders[0]();
    if(f.machineLists[0].Items[0].SubItems[4].Text!="local-user  +1"||!f.MatchesStatus(row[1],"REMOTE")||f.MatchesStatus(row[1],"offline"))throw new Exception("Login rendering");
    if(SessionError(new System.ComponentModel.Win32Exception(5))!="Нет доступа"||SessionError(new System.ComponentModel.Win32Exception(1722))!="RPC недоступен")throw new Exception("Diagnostics");
    Console.WriteLine("Login display, console priority, search and errors OK");
    if(Environment.GetEnvironmentVariable("DESK_LAYOUT")=="1"){
     f.StartPosition=System.Windows.Forms.FormStartPosition.Manual;f.Location=new System.Drawing.Point(-6000,-6000);f.ShowInTaskbar=false;f.Opacity=0;f.Show();f.PerformLayout();
     foreach(int index in new[]{0,4,5}){
      f.Width=index==0?1000:1190;f.tabs.SelectedIndex=index;System.Windows.Forms.Application.DoEvents();f.tabs.SelectedTab.CreateControl();f.tabs.SelectedTab.PerformLayout();
      using(var bmp=new System.Drawing.Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,f.Width,f.Height));bmp.Save("layout"+index+".png");}
     }
    }
   }
   using(var oldProfile=new MemoryStream()){
    using(var w=new BinaryWriter(oldProfile)){
     w.Write(domain);w.Write(user);w.Write(secret);w.Write(silent);w.Write(localName);w.Write(controller);w.Write(workstationDns);WriteServers(w);
    }
    var salt=RandomBytes(16);var encrypted=ProtectedData.Protect(oldProfile.ToArray(),Key("local-test",salt),DataProtectionScope.CurrentUser);
    var previous=new byte[16+encrypted.Length];salt.CopyTo(previous,0);encrypted.CopyTo(previous,16);
    File.WriteAllBytes(config,previous);
    Unlock(previous,"newlogin","local-test");
    if(!Can(Grant.Admin)||servers.Count!=5||servers[3].Password!="dummy3")throw new Exception("0.5 upgrade");
   }
   ChangeAccounts(null,NewOperator("reader","read-test",Grant.View|Grant.Consent));
   ChangeAccounts(null,NewOperator("manager","manage-test",Grant.Control|Grant.Settings));
   var image=File.ReadAllBytes(config);
   try{Unlock(image,"reader","manage-test");throw new Exception("Wrong operator password");}catch(CryptographicException){}
   Unlock(image,"reader","read-test");
   if(Can(Grant.Admin)||Can(Grant.Settings)||Can(Grant.Control)||WithoutConsent||!WithConsent)throw new Exception("Reader access");
   try{ChangeAccounts(null,current);throw new Exception("User creation allowed");}catch(UnauthorizedAccessException){}
   try{Commit(new System.Collections.Generic.List<Server>(),-1);throw new Exception("Settings allowed");}catch(UnauthorizedAccessException){}
   using(var f=new Desk(true))using(var menu=f.ConnectionMenu("host")){
    if(f.tabs.TabCount!=4||menu.Items.Length!=2||!menu.Items[0].Enabled||menu.Items[1].Enabled)throw new Exception("Reader menu");
    try{f.Connect("host",false).GetAwaiter().GetResult();throw new Exception("Control allowed");}catch(UnauthorizedAccessException){}
   }
   var original=current.Rights;
   for(int mask=0;mask<512;mask++){
    current.Rights=Grant.CustomTabs|(Grant)((mask&63)<<6)|(Grant)((mask&448)<<7);
    using(var window=new Desk(true)){
     int i=0;
     foreach(int j in new[]{6,3,0,7,1,4,5,2,8})if((mask&(1<<j))!=0){
      if((int)window.tabs.TabPages[i].Tag!=j)throw new Exception("Index "+mask);
      window.tabs.SelectedIndex=i++;window.RenderCurrent();
     }
     if(mask==64){
      if(window.overview.UserLinks!=null)throw new Exception("Hidden directory counters");
      window.catalogReady=true;window.UpdateSummary();window.OpenMetric(Metric.PC);
      if(window.overview.Links[0].Enabled||window.tabs.SelectedTab!=window.monitoring)throw new Exception("Dashboard permissions");
     }
     if(window.tabs.TabCount!=i||EditSettings||Can(Grant.Admin))throw new Exception("Visibility "+mask);
    }
   }
   current.Rights=original;
   using(var dialog=new ActionWindow("example.test",true))if(dialog.Items.Length!=4||dialog.Items[0].Enabled)throw new Exception("Command rights");
   Console.WriteLine("All 512 tab combinations and computer states OK");
   Unlock(image,"manager","manage-test");
   using(var f=new Desk(true))using(var menu=f.ConnectionMenu("host")){
    if(f.tabs.TabCount!=5||f.tabs.TabPages[3].Text!="Настройки"||menu.Items[0].Enabled||!menu.Items[1].Enabled)throw new Exception("Manager menu");
    try{f.Connect("host",true).GetAwaiter().GetResult();throw new Exception("View allowed");}catch(UnauthorizedAccessException){}
   }
   Unlock(image,"newlogin","local-test");
   ChangeAccounts(accounts[1],NewOperator("reader","changed-test",Grant.View|Grant.Unattended|Grant.CustomTabs|Grant.Favorites));
   Unlock(File.ReadAllBytes(config),"reader","changed-test");
   if(!ShowTab(Grant.Favorites)||ShowTab(Grant.Home)||ShowTab(Grant.ConfigTab))throw new Exception("Saved tabs");
   if(!WithoutConsent||WithConsent)throw new Exception("Consent permissions");
   silent=false;if(ViewAvailable)throw new Exception("Server restriction");
   Unlock(File.ReadAllBytes(config),"newlogin","local-test");
   var originalCode=NewCode();
   var adminRecovery=RecoveryPath(current);
   string readerRecovery=RecoveryPath(accounts[1]);
   try{
    ProtectRecovery(current,"local-test",originalCode);
    RememberLogin("local-test");
    current=null;
    if(!ResumeLogin()||!current.Admin||servers.Count!=5)throw new Exception("Admin resume");
    ForgetLogin();
    if(ResumeLogin())throw new Exception("Logout did not clear ticket");
    var newCode=NewCode();
    ProtectRecovery(current,"local-test",newCode);
    try{ResetPassword("newlogin",originalCode,"invalid-reset");throw new Exception("Old code accepted");}catch(CryptographicException){}
    var before=File.ReadAllBytes(config);
    try{ResetPassword("reader",newCode,"invalid-reset");throw new Exception("Cross-account recovery");}catch(CryptographicException){}
    if(!System.Linq.Enumerable.SequenceEqual(before,File.ReadAllBytes(config)))throw new Exception("Changed after invalid code");
    RememberLogin("local-test");
    var stale=File.ReadAllBytes(TicketPath);
    ResetPassword("newlogin",newCode.ToLowerInvariant().Replace("-",""),"renewed-admin");
    if(ResumeLogin()||!current.Admin||servers.Count!=5)throw new Exception("Admin reset");
    File.WriteAllBytes(TicketPath,stale);
    if(ResumeLogin())throw new Exception("Stale login");
    try{ResetPassword("newlogin",newCode,"invalid-reset");throw new Exception("Reused code");}catch(CryptographicException){}
    try{Unlock(File.ReadAllBytes(config),"newlogin","local-test");throw new Exception("Old password");}catch(CryptographicException){}
    Unlock(File.ReadAllBytes(config),"reader","changed-test");
    var readerCode=NewCode();
    ProtectRecovery(current,"changed-test",readerCode);
    var flagsBefore=current.Rights;
    ResetPassword("reader",readerCode,"new-reader");
    if(current.Admin||current.Rights!=flagsBefore||servers.Count!=5)throw new Exception("Reader reset");
    RememberLogin("new-reader");
    if(!ResumeLogin()||current.Admin)throw new Exception("Operator resume");
    Unlock(File.ReadAllBytes(config),"newlogin","renewed-admin");
    ChangeAccounts(accounts[1],NewOperator("reader","newer-reader",flagsBefore));
    if(ResumeLogin())throw new Exception("Ticket after administrator reset");
    Unlock(File.ReadAllBytes(config),"newlogin","renewed-admin");
    Console.WriteLine("Login tickets, logout, code rotation, reset, stale token rejection and role preservation OK");
   }finally{File.Delete(adminRecovery);File.Delete(readerRecovery);ForgetLogin();}
   ChangeAccounts(accounts[1],null);
   try{Unlock(File.ReadAllBytes(config),"reader","newer-reader");throw new Exception("Removed user");}catch(CryptographicException){}
   Console.WriteLine("Operator login, passwords, roles, menus, settings, consent restrictions and removal OK");
   Commit(new System.Collections.Generic.List<Server>(),-1);
   Unlock(File.ReadAllBytes(config),"newlogin","renewed-admin");
   if(active!=-1||domain!=""||servers.Count!=0)throw new Exception("Removal");
   Console.WriteLine("Five profiles, limit, switching, deletion, indicator OK");
   Console.WriteLine("Registration, login rejection, offline settings, profile update, migration OK");
  }finally{File.Delete(config);}
 }
}
class Tests{[STAThread]static void Main(string[] args){
 try{
  Desk.TestTemporaryIp();
  Desk.TestRouting();
  Desk.TestControlModes();
  Desk.TestUpdateNotice();
  Desk.TestScrollAppearance();
  Desk.TestHover();
  Desk.TestAgreement();
  if(args.Length==0||args[0]!="--agreement")Desk.Test();
 }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
}}
