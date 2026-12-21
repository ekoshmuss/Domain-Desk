using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 [DataContract] class Release {
  [DataMember(Name="tag_name")] public string Tag {get;set;}
  [DataMember(Name="body")] public string Notes {get;set;}
  [DataMember(Name="assets")] public Package[] Files {get;set;}
  [DataMember(Name="prerelease")] public bool Preview {get;set;}
  [DataMember(Name="draft")] public bool Draft {get;set;}
  public Version Number;
 }
 [DataContract] class Package {
  [DataMember(Name="name")] public string Name {get;set;}
  [DataMember(Name="browser_download_url")] public string Url {get;set;}
  [DataMember(Name="size")] public long Size {get;set;}
 }
 const string Installer="DomainDesk-Setup.exe";
 static byte[] ReadGithub(string url,int limit){
  // Older .NET Framework hosts may default to SSL 3.0 and TLS 1.0.
  if(ServicePointManager.SecurityProtocol!=SecurityProtocolType.SystemDefault)
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var req=(HttpWebRequest)WebRequest.Create(url);
  req.UserAgent="DomainDesk/"+BuildInfo.Version;
  req.Timeout=30000;req.ReadWriteTimeout=30000;
  req.Headers[HttpRequestHeader.CacheControl]="no-cache";
  using(var res=(HttpWebResponse)req.GetResponse()){
   var uri=res.ResponseUri;
   if(uri.Scheme!="https"||!(uri.Host=="api.github.com"||uri.Host=="github.com"||uri.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Недопустимый адрес загрузки.");
   using(var input=res.GetResponseStream())
   using(var output=new MemoryStream()){
    byte[] buffer=new byte[16384];int n;
    while((n=input.Read(buffer,0,buffer.Length))>0){
     if(output.Length+n>limit)throw new InvalidDataException("Слишком большой файл.");
     output.Write(buffer,0,n);
    }
    return output.ToArray();
   }
  }
 }
 static Release ParseRelease(byte[] json){
  using(var stream=new MemoryStream(json)){
   var r=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
   if(r==null||r.Draft||r.Preview||r.Tag==null||!r.Tag.StartsWith("v")||!Version.TryParse(r.Tag.Substring(1),out r.Number)||r.Number.Build<0||r.Number.Revision>=0||r.Tag!="v"+r.Number)
    throw new InvalidDataException("Не удалось определить версию выпуска.");
   return r;
  }
 }
 static Release Latest(){
  return ParseRelease(ReadGithub("https://api.github.com/repos/"+BuildInfo.Repository+"/releases/latest",1048576));
 }
 static Package ReleaseFile(Release r,string name,int limit){
  string url="https://github.com/"+BuildInfo.Repository+"/releases/download/"+r.Tag+"/"+name;
  var item=(r.Files??new Package[0]).SingleOrDefault(a=>a.Name==name&&a.Url==url);
  if(item==null||item.Size<=0||item.Size>limit)throw new InvalidDataException("В выпуске отсутствует корректный файл "+name);
  return item;
 }
 static byte[] Asset(Release r,string name,int limit){
  var item=ReleaseFile(r,name,limit);
  var data=ReadGithub(item.Url,limit);
  if(data.Length!=item.Size)throw new InvalidDataException("Файл получен не полностью.");
  return data;
 }
 static bool VerifyPackage(Release r,byte[] data,byte[] sig){
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
   rsa.FromXmlString(BuildInfo.PublicKey);
   var payload=Encoding.ASCII.GetBytes(r.Tag+"\n").Concat(data).ToArray();
   return rsa.VerifyData(payload,CryptoConfig.MapNameToOID("SHA256"),sig);
  }
 }
 static byte[] GetUpdate(Release r){
  var sig=Asset(r,Installer+".sig",1024);
  var data=Asset(r,Installer,16777216);
  if(!VerifyPackage(r,data,sig))throw new InvalidDataException("Подпись обновления недействительна. Установка отменена.");
  return data;
 }
 static readonly string installDir=Locations.Installed(Microsoft.Win32.Registry.LocalMachine,@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DomainDesk"));
 static readonly string updateDir=Path.Combine(folder,"Updates");
 static void ClearOldInstallers(){
  ClearPackages(updateDir);
  ClearPackages(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk"));
 }
 static void ClearPackages(string directory){
  try{
   if(!Directory.Exists(directory))return;
   foreach(string file in Directory.GetFiles(directory,"DomainDesk-update-*.exe")){
    Guid id;
    if(File.GetLastWriteTimeUtc(file)<DateTime.UtcNow.AddMinutes(-5)&&Guid.TryParseExact(Path.GetFileNameWithoutExtension(file).Substring("DomainDesk-update-".Length),"N",out id))
     try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static void BeginUpgrade(Release r,byte[] bytes){
  if(r.Number<=new Version(BuildInfo.Version))throw new InvalidDataException("Устаревший выпуск.");
  Directory.CreateDirectory(updateDir);
  string file=Path.Combine(updateDir,"DomainDesk-update-"+Guid.NewGuid().ToString("N")+".exe");
  using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   output.Write(bytes,0,bytes.Length);output.Flush(true);
  }
  // Keep the verified file locked against replacement until Windows loads it.
  using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(!File.ReadAllBytes(file).SequenceEqual(bytes))throw new InvalidDataException("Файл обновления изменился.");
   if(new Version(FileVersionInfo.GetVersionInfo(file).FileVersion).ToString(3)!=r.Number.ToString())
    throw new InvalidDataException("Версия установщика не совпадает с выпуском.");
   using(var self=Process.GetCurrentProcess())
   using(var setup=Process.Start(new ProcessStartInfo(file,"--update "+self.Id){UseShellExecute=false,WorkingDirectory=updateDir})){
    if(setup==null)throw new IOException("Не удалось запустить обновление.");
   }
  }
 }
 static string ChangeList(string notes){
  var items=new System.Collections.Generic.List<string>();
  foreach(string raw in (notes??"").Split('\n')){
   string line=raw.Trim().TrimStart('#',' ','\t');
   if(line.StartsWith("- ")||line.StartsWith("* ")||line.StartsWith("• "))line=line.Substring(2).Trim();
   if(line.Length==0||line.StartsWith("SHA-256",StringComparison.OrdinalIgnoreCase)||
      line.StartsWith("SHA256",StringComparison.OrdinalIgnoreCase)||line.TrimEnd(':').Equals("Что нового",StringComparison.OrdinalIgnoreCase))continue;
   items.Add("•  "+line);
  }
  return items.Count==0?"Для этой версии описание изменений пока не опубликовано.":String.Join("\n\n",items);
 }
 static Form Offer(string version,string notes=null){
  int height=Math.Max(396,Math.Min(530,Dip(Screen.FromPoint(Cursor.Position).WorkingArea.Height)-30));
  var f=new Popup("Обновление DomainDesk","\uE72C",486,height);
  f.Caption("Доступна новая версия",24,68,440,38,big,ink);
  var card=new DialogCard{Left=24,Top=118,Width=438,Height=75};
  f.Controls.Add(card);
  for(int i=0;i<2;i++){
   card.Controls.Add(new Label{Left=22+i*234,Top=11,Width=180,Height=23,Font=mini,Text=i==0?"Текущая версия":"Новая версия",ForeColor=blue});
   card.Controls.Add(new Label{Left=22+i*234,Top=32,Width=170,Height=34,Font=big,Text=i==0?BuildInfo.Version:version,ForeColor=i==0?ink:Color.Teal});
  }
  card.Controls.Add(new Label{Text="\uE72A",Font=symbol,AutoSize=true,Left=203,Top=25,ForeColor=lav});
  f.Caption("Что нового",25,199,438,32,strong,blue);
  var changes=new DialogCard{Left=24,Top=234,Width=438,Height=height-350};
  changes.Controls.Add(new RichTextBox{Name="ReleaseNotes",AccessibleName="Что нового",Left=14,Top=10,
   Width=410,Height=changes.Height-20,Font=normal,ForeColor=ink,BackColor=Color.White,BorderStyle=BorderStyle.None,
   DetectUrls=false,ReadOnly=true,WordWrap=true,ScrollBars=RichTextBoxScrollBars.Vertical,Text=ChangeList(notes)});
  f.Controls.Add(changes);
  f.Caption("Подтвердите запрос администратора Windows. После установки DomainDesk запустится снова.",25,height-111,439,42,mini,ink);
  var ok=Btn("Обновить",176,delegate{f.DialogResult=DialogResult.OK;});
  ok.BackColor=aqua;f.Actions(ok);f.Finish();return f;
 }
 static string TermsId(string text){
  using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));
 }
 static bool AcceptCurrentTerms(Func<bool> ask){
  string id=TermsId(Agreement.Text);
  if(current.AcceptedTerms==id)return true;
  if(!ask())return false;
  var previous=current.AcceptedTerms;
  current.AcceptedTerms=id;
  try{Save(false);}
  catch{current.AcceptedTerms=previous;throw;}
  return true;
 }
 static bool ConfirmTerms(){
  try{
   if(AcceptCurrentTerms(delegate{
    using(var dialog=AgreementDialog(true))return dialog.ShowDialog()==DialogResult.OK;
   }))return true;
   ForgetLogin();
  }catch(Exception ex){
   ShowCommandNotice(null,NoticeKind.Error,"Вход не выполнен","Не удалось подтвердить соглашение. "+ex.Message);
  }
  return false;
 }
 static Form AgreementDialog(bool signIn=false){
  var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
  int w=Math.Min(710,Dip(screen.Width)-32),h=Math.Min(620,Dip(screen.Height)-40);
  var f=new Popup(Agreement.Title,"\uE8A5",w,h);
  if(signIn){
   f.StartPosition=FormStartPosition.CenterScreen;f.ShowInTaskbar=true;
   var name=f.Caption("Учётная запись DomainDesk    ·    "+localName,24,59,w-48,35,strong,ink);
   name.AutoEllipsis=true;
  }
  var body=new DialogCard{Left=22,Top=signIn?98:74,Width=w-44,Height=h-(signIn?212:150),Padding=new Padding(17,14,9,14)};
  var reader=Agreement.Reader(normal,ink,blue);reader.Dock=DockStyle.Fill;
  body.Controls.Add(reader);f.Controls.Add(body);
  if(signIn){
   var agree=new Tick{Text="Я принимаю условия пользовательского соглашения",BackColor=paper,TabIndex=1};
   agree.SetBounds(24,h-109,w-48,40);
   var accept=Btn("Принять и войти",195,delegate{if(agree.Checked)f.DialogResult=DialogResult.OK;});
   accept.SetBounds(w-217,h-59,195,39);accept.BackColor=aqua;accept.Enabled=false;accept.TabIndex=2;
   var exit=Btn("Выйти",128,delegate{f.DialogResult=DialogResult.Cancel;});
   exit.SetBounds(22,h-59,128,39);exit.BackColor=lav;exit.TabIndex=3;
   agree.CheckedChanged+=delegate{accept.Enabled=agree.Checked;};
   f.Controls.AddRange(new Control[]{agree,accept,exit});f.AcceptButton=accept;f.CancelButton=exit;
  }else{
   var close=Btn("Закрыть",148,delegate{f.DialogResult=DialogResult.OK;});
   close.SetBounds(w-170,h-59,148,39);f.Controls.Add(close);
  }
  f.Shown+=delegate{reader.Focus();reader.Select(0,0);reader.ScrollToCaret();};
  f.Finish();return f;
 }
 static string[] LocalComputerInfo(){
  var data=new[]{"—","—","—","—","—"};
  try{data[0]=Environment.MachineName;}catch(System.Security.SecurityException){}
  try{
   var adapters=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
    .Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up&&n.NetworkInterfaceType!=System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
    .Select(n=>n.GetIPProperties()).OrderByDescending(p=>p.GatewayAddresses.Any(g=>g.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork));
   var addresses=adapters.SelectMany(p=>p.UnicastAddresses).Select(a=>a.Address)
    .Where(ip=>ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!IPAddress.IsLoopback(ip))
    .Select(ip=>ip.ToString()).Distinct().ToArray();
   data[1]=addresses.Length==0?"Нет подключения":String.Join("   ·   ",addresses);
  }catch(System.Net.NetworkInformation.NetworkInformationException){}
  var scope=new System.Management.ManagementScope(@"\\.\root\cimv2");
  Action[] queries={
   ()=>ReadWmi(scope,"SELECT Caption FROM Win32_OperatingSystem",r=>data[2]=r["Caption"].ToString().Trim()),
   ()=>ReadWmi(scope,"SELECT Name FROM Win32_Processor",r=>data[3]=r["Name"].ToString().Trim()),
   ()=>ReadWmi(scope,"SELECT TotalPhysicalMemory FROM Win32_ComputerSystem",r=>data[4]=(Convert.ToDouble(r["TotalPhysicalMemory"])/1073741824d).ToString("0.#")+" ГБ")
  };
  foreach(var query in queries)try{query();}catch(Exception){/* Local WMI providers can be restricted independently. */}
  return data;
 }
 class LocalComputerCard:DialogCard{
  readonly Label[] fields=new Label[5];
  public LocalComputerCard(){
   Name="LocalComputer";AccessibleName="Этот компьютер";
   SetBounds(4,394,680,242);
   Controls.Add(new Label{Text="\uE7F4",Font=symbol,ForeColor=blue,Left=25,Top=15,Width=32,Height=32,TextAlign=ContentAlignment.MiddleCenter});
   Controls.Add(new Label{Text=AccessibleName,Font=big,ForeColor=blue,Left=66,Top=15,AutoSize=true});
   string[] labels={"Имя компьютера","IPv4-адрес","Система","Процессор","Оперативная память"};
   for(int i=0;i<labels.Length;i++){
    int y=57+i*34;
    Controls.Add(new Label{Text=labels[i],Top=y,Left=30,Width=185,Height=32,Font=normal,ForeColor=blue,TextAlign=ContentAlignment.MiddleLeft});
    fields[i]=new Label{Text="…",AccessibleName=labels[i],Top=y,Left=218,Width=435,Height=32,Font=strong,ForeColor=ink,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
    Controls.Add(fields[i]);
    if(i>0)Controls.Add(new Panel{BackColor=pale,Top=y-1,Left=30,Width=620,Height=1});
   }
  }
  public void Display(string[] values){
   for(int i=0;i<fields.Length;i++)fields[i].Text=values[i];
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool ShowWindow(IntPtr handle,int command);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool IsWindowEnabled(IntPtr handle);
 Version announcedVersion=new Version(BuildInfo.Version);
 Notice updateNotice;
 const int PollInterval=15*60*1000;
 static bool ReadyToAnnounce(Release release,Version announced){
  if(release.Number<=announced)return false;
  ReleaseFile(release,Installer,16777216);
  ReleaseFile(release,Installer+".sig",1024);
  return true;
 }
 static Notice UpdateCard(Version version,Rectangle area,Action open){
  var note=new Notice{Text="DomainDesk",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
   TopMost=true,ShowInTaskbar=false,BackColor=ink,Font=normal,Cursor=Cursors.Hand};
  int width=Math.Min(Px(410),area.Width-Px(24)),height=Px(122);
  note.Bounds=new Rectangle(area.Right-width-14,area.Bottom-height-14,width,height);
  note.Controls.Add(new Panel{Dock=DockStyle.Left,Width=Px(6),BackColor=aqua});
  var logo=Brand.Image(Px(32));
  note.Disposed+=delegate{logo.Dispose();};
  note.Controls.Add(new PictureBox{Image=logo,Bounds=new Rectangle(Px(16),Px(12),Px(32),Px(32))});
  note.Controls.Add(new Label{Text="Доступно новое обновление",Font=strong,ForeColor=Color.White,
   Bounds=new Rectangle(Px(56),Px(12),width-Px(106),Px(32)),TextAlign=ContentAlignment.MiddleLeft});
  note.Controls.Add(new Label{Text="DomainDesk   "+BuildInfo.Version+"   →   "+version,Font=normal,ForeColor=pale,
   Bounds=new Rectangle(Px(22),Px(48),width-Px(40),Px(26))});
  note.Controls.Add(new Label{Text="Проверить обновление   →",Font=strong,ForeColor=Color.FromArgb(110,235,225),
   Bounds=new Rectangle(Px(22),Px(82),width-Px(40),Px(27))});
  EventHandler click=delegate{if(!note.IsDisposed){note.Close();open();}};
  note.Click+=click;
  foreach(Control child in note.Controls)child.Click+=click;
  var close=(SoftButton)Btn("",32,delegate{note.Close();});
  close.SetBounds(width-Px(42),Px(9),Px(32),Px(32));close.Glyph="\uE711";
  close.AccessibleName="Закрыть";close.BackColor=ink;note.Controls.Add(close);
  RoundWindow(note);return note;
 }
 void WatchUpdates(Sheet page,Button check,FindBox find){
  var poll=new Timer{Interval=PollInterval};
  Version pending=null;
  bool requested=false,busy=false,stopped=false;
  int manual=0;
  Action dismiss=delegate{
   if(updateNotice!=null&&!updateNotice.IsDisposed)updateNotice.Close();
   updateNotice=null;
  };
  EventHandler process=null;
  process=async delegate{
   if(stopped||busy||!check.Enabled||!ShowTab(Grant.About))return;
   if(pending==null&&!requested){
    busy=true;
    int before=manual;
    try{
     var release=await Task.Run(()=>Latest());
     if(stopped||before!=manual||!ReadyToAnnounce(release,announcedVersion))return;
     pending=release.Number;
    }catch(Exception){return;} // Offline or incomplete release. Retry silently on the next poll.
    finally{busy=false;}
   }
   if(!Visible||!tabs.Enabled||!IsWindowEnabled(Handle)||(!requested&&toast!=null&&!toast.IsDisposed)){
    poll.Interval=1500;return;
   }
   poll.Interval=PollInterval;
   if(requested){
    requested=false;
    if(IsIconic(Handle))ShowWindow(Handle,9);
    Activate();SetForegroundWindow(Handle);
    tabs.SelectedTab=page;find.Input.Clear();page.AutoScrollPosition=Point.Empty;
    check.PerformClick();return;
   }
   dismiss();
   var note=UpdateCard(pending,Screen.FromControl(this).WorkingArea,delegate{
    requested=true;process(null,EventArgs.Empty);
   });
   var timeout=new Timer{Interval=20000};
   timeout.Tick+=delegate{note.Close();};
   note.FormClosed+=delegate{timeout.Dispose();};
   updateNotice=note;note.Show();timeout.Start();
   announcedVersion=pending;pending=null;
  };
  check.Click+=delegate{manual++;pending=null;requested=false;poll.Interval=PollInterval;dismiss();};
  poll.Tick+=process;
  Shown+=delegate{poll.Start();process(null,EventArgs.Empty);};
  FormClosed+=delegate{stopped=true;poll.Dispose();dismiss();};
  Disposed+=delegate{if(!stopped){stopped=true;poll.Dispose();dismiss();}};
 }
 void AboutPage(bool preview){
  var page=new Sheet("О приложении"){Tag=8,BackColor=paper,AutoScroll=true};
  tabs.Add(page);
  page.Controls.Add(new Label{Text="О ПРИЛОЖЕНИИ",Font=big,AutoSize=true,Left=0,Top=26,ForeColor=blue});
  var card=new DialogCard{Left=4,Top=92,Width=680,Height=286};
  page.Controls.Add(card);
  var computer=new LocalComputerCard();
  page.Controls.Add(computer);
  var logo=Brand.Image(Px(40));
  card.Disposed+=delegate{logo.Dispose();};
  card.Controls.Add(new PictureBox{Image=logo,Left=28,Top=19,Width=40,Height=40,SizeMode=PictureBoxSizeMode.Zoom});
  card.Controls.Add(new Label{Text="DomainDesk   "+BuildInfo.Version,Font=big,Left=80,Top=24,ForeColor=blue,AutoSize=true});
  card.Controls.Add(new Label{Text="Управление компьютерами Active Directory, подключение по RDP,\nмониторинг контроллеров домена и журнал действий.",Font=normal,Left=30,Top=80,ForeColor=ink,AutoSize=true});
  var msg=new Label{Text="",Font=normal,Left=30,Top=210,ForeColor=ink,Width=626,Height=70};
  var check=Btn("Проверить обновление",240,delegate{});
  check.Location=new Point(30,147);check.BackColor=aqua;
  var terms=Btn(Agreement.Title,319,delegate{using(var dialog=AgreementDialog())dialog.ShowDialog(this);});
  terms.Location=new Point(286,147);
  card.Controls.AddRange(new Control[]{check,terms,msg});
  foreach(Control child in page.Controls)LayoutScale(child);
  var find=new FindBox{Left=Px(245),Top=Px(24)};
  page.Controls.Add(find);
  var empty=new Label{Text="Совпадений нет",Font=normal,ForeColor=blue,AutoSize=true,Left=Px(4),Top=Px(102),Visible=false};
  page.Controls.Add(empty);
  Action filter=delegate{
   var query=find.Input.Text.Trim();
   page.AutoScrollPosition=Point.Empty;
   int top=Px(92);
   foreach(var tile in new DialogCard[]{card,computer}){
    bool found=query.Length==0;
    foreach(Control child in tile.Controls){
     bool hit=query.Length>0&&child.Text.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
     if(child is Label)child.BackColor=hit?pale:Color.White;
     found|=hit;
    }
    tile.Visible=found;
    if(found){tile.Top=top;top+=tile.Height+Px(16);}
   }
   empty.Visible=top==Px(92);
  };
  bool loadingComputer=false;
  page.VisibleChanged+=async delegate{
   if(!page.Visible||loadingComputer||page.Disposing)return;
   loadingComputer=true;
   try{
    var values=await Task.Run(()=>LocalComputerInfo());
    if(page.IsDisposed||page.Disposing)return;
    computer.Display(values);
    if(find.Input.Text.Length>0)filter();
   }catch(Exception){if(!computer.IsDisposed)computer.Display(Enumerable.Repeat("Нет данных",5).ToArray());}
   finally{loadingComputer=false;}
  };
  find.Input.TextChanged+=delegate{filter();};msg.TextChanged+=delegate{filter();};
  if(!preview)WatchUpdates(page,check,find);
  check.Click+=async delegate{
   check.Enabled=false;
   try{
    msg.Text="Проверяем последнюю версию…";
    var r=await Task.Run(()=>Latest());
    if(page.IsDisposed)return;
    if(r.Number<=new Version(BuildInfo.Version)){msg.Text="Установлена актуальная версия "+BuildInfo.Version+".";return;}
    if(r.Number>announcedVersion)announcedVersion=r.Number;
    msg.Text="Доступна версия "+r.Number+".";
    using(var dialog=Offer(r.Number.ToString(),r.Notes))if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    if(!String.Equals(Application.ExecutablePath,Path.Combine(installDir,"DomainDesk.exe"),StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(installDir,"Uninstall.exe")))
     throw new IOException("Автообновление доступно в установленной версии. Откройте DomainDesk через меню «Пуск».");
    Enabled=false;UseWaitCursor=true;
    msg.Text="Загружаем установщик и проверяем подпись…";
    var bytes=await Task.Run(()=>GetUpdate(r));
    if(page.IsDisposed)return;
    msg.Text="Обновляем DomainDesk…";
    BeginUpgrade(r,bytes);
    Close();
   }catch(WebException ex){
    if(!page.IsDisposed)msg.Text=(ex.Status==WebExceptionStatus.SecureChannelFailure||ex.Status==WebExceptionStatus.TrustFailure)
     ?"Не удалось установить защищённое соединение с GitHub. Проверьте дату, сертификаты Windows и настройки прокси."
     :"Ошибка подключения к GitHub. "+ex.Message;
   }catch(Exception ex){if(!page.IsDisposed)msg.Text="Ошибка обновления. "+ex.Message;}
   finally{if(!IsDisposed){Enabled=true;UseWaitCursor=false;}if(!check.IsDisposed)check.Enabled=true;}
  };
 }
}
