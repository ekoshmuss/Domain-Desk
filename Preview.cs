using System;
using System.Windows.Forms;
using System.Drawing;
partial class Desk{
 [STAThread]public static void Preview(){
  Application.EnableVisualStyles();
  int palettePreview;if(int.TryParse(Environment.GetEnvironmentVariable("DD_SCHEME"),out palettePreview))SetScheme(palettePreview);
  localName="Алексей";domain="corp.local";controller="dc01.corp.local";user=@"CORP\support";workstationDns="";silent=false;
  active=0;servers.Add(Server.Current());servers[0].Title="Центральный офис";
  foreach(string name in new[]{"Северный филиал","Склад","Резервный сервер","Южный филиал"})servers.Add(new Server{Title=name,Domain=domain,Address="dc0"+(servers.Count+1)+".corp.local",Login=user});
  current=new Operator{Name=localName,Rights=Grant.All};accounts.Add(current);
  foreach(string s in new[]{"Мария","Дмитрий","Ирина","Андрей","Алина","Александр","Антон"})accounts.Add(new Operator{Name=s,Rights=Grant.View|Grant.Consent|(accounts.Count%2==0?Grant.Control:0)});
  foreach(AccessMode mode in Enum.GetValues(typeof(AccessMode))){
   using(var dialog=new AccessWindow(mode)){
    if(mode==AccessMode.Code)dialog.Build(mode,"admin","ABCD-1234-ABCD-1234-ABCD-1234-ABCD-1234");
    dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-6000,-6000);dialog.Opacity=0;dialog.ShowInTaskbar=false;dialog.Show();dialog.PerformLayout();
    using(var bmp=new Bitmap(dialog.Width,dialog.Height)){dialog.DrawToBitmap(bmp,new Rectangle(0,0,dialog.Width,dialog.Height));bmp.Save("preview-login-"+mode+".png");}
   }
  }
  using(var f=new Desk(true)){
   f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-6000,-6000);f.ShowInTaskbar=false;f.Opacity=0;f.Show();
   f.Health(true);f.catalogReady=true;for(int n=0;n<400;n++)f.Today().Sample(n<370?"В сети":"Нет ответа");
   foreach(bool network in new[]{true,false})using(var menu=new DeskMenu()){
    foreach(string option in network?new[]{"Все","В сети","Нет ответа","Не в сети","Нет DNS","Неизвестно"}:new[]{"Центральный офис","Северный филиал","Резервный контроллер офиса"}){
     menu.Items.Add(new ToolStripMenuItem(option){Checked=menu.Items.Count==0});
    }
    if(!network){menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Настройки контроллеров");}
    menu.Opacity=0;menu.Show(f,new Point(0,0));menu.Items[1].Select();
    using(var bmp=new Bitmap(menu.Width,menu.Height)){menu.DrawToBitmap(bmp,menu.ClientRectangle);bmp.Save(network?"preview-filter.png":"preview-servers.png");}
    menu.Close();
   }
   foreach(Form modal in new Form[]{f.OperatorDialog(accounts[1]),f.OperatorDialog(null),Offer("1.6.0"),AgreementDialog(),f.WakeDialog("demo","00-11-22-33-44-55",true),f.NetworkDialog("demo",new System.Collections.Generic.List<Nic>{new Nic{Name="Ethernet",IP="192.0.2.10",Mask="255.255.255.0",Gateway="192.0.2.1",Mac="00-11-22-33-44-55"}})})using(modal){
    modal.StartPosition=FormStartPosition.Manual;modal.Location=f.Location;modal.Opacity=0;modal.Show();modal.PerformLayout();
    using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,modal.ClientRectangle);bmp.Save("preview-"+modal.Text+".png");}
   }
   foreach(var kind in new[]{NoticeKind.Confirm,NoticeKind.Success,NoticeKind.Force})using(var modal=new CommandNotice(kind,kind==NoticeKind.Success?"Команда успешно выполнена":kind==NoticeKind.Force?"Завершить сеансы пользователей?":"Перезагрузить компьютер?",kind==NoticeKind.Success?"Перезагрузить компьютер • work-02.corp.local\r\nWindows приняла команду.":"work-02.corp.local   /   192.0.2.6\r\nАктивные пользователи могут потерять несохранённые изменения.","Перезагрузить")){
    modal.StartPosition=FormStartPosition.Manual;modal.Location=f.Location;modal.Opacity=0;modal.Show();modal.PerformLayout();
    using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,modal.ClientRectangle);bmp.Save("preview-"+kind+".png");}
   }
   foreach(Form modal in new Form[]{new ActionWindow("demo   ·   corp.local",false,false),new DirectoryInput(new[]{"Анна","demo"},false),new DirectoryInput(new[]{"Анна","demo"},true)})using(modal){
    modal.StartPosition=FormStartPosition.Manual;modal.Location=f.Location;modal.Opacity=0;modal.Show();modal.PerformLayout();
    using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,modal.ClientRectangle);bmp.Save("preview-"+modal.Text+".png");}
   }
   foreach(bool cmd in new[]{true,false})using(var modal=new ActionWindow("work-02.corp.local",cmd)){
    modal.StartPosition=FormStartPosition.Manual;modal.Location=f.Location;modal.Opacity=0;modal.Show();modal.PerformLayout();
    using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,modal.ClientRectangle);bmp.Save("preview-"+(cmd?"actions":"connect")+".png");}
   }
   for(int i=0;i<48;i++){
    string name=(i==0?"DC":i%3==0?"OFFICE":"WORK")+"-"+(i+1).ToString("00");
    string dns=name.ToLower()+".corp.local";
    f.machines.Add(MachineRow(name,dns,i<4?"516":"515"));
    f.stateCache[dns]=new MachineInfo{Address="192.0.2."+(i+4),Network=i<39?"В сети":i<43?"Нет ответа":i<45?"Не в сети":i<47?"Нет DNS":"Неизвестно",Session=new[]{"","Вход не выполнен","","Неизвестно","Сеанс отключён",""}[i%6]};
   }
   foreach(var pair in f.stateCache)if(pair.Value.Session==""){var sample=new SessionInfo();sample.Add(8,"Console",0,"user"+pair.Key.Split('.')[0].Split('-')[1]);pair.Value.SetSession(sample);}
   for(int n=0;n<48;n++)f.people.Add(new[]{"Пользователь "+(n+1),"user"+n,"Офис","user"+n+"@example.test","",n%3==1?"514":"512","","","",n%3==2?"16":"0"});
   f.peopleReady=true;
   f.status.Text="Компьютеров    48      Пользователей    48      •      Просмотр с согласием";
   foreach(int i in new[]{0,1,4,5,6,7,8,9,10,11,12,13,14,15,16,17}){
    f.ClientSize=i==15?new Size(Px(1580),Px(922)):i==12?new Size(1920,1010):i==13?new Size(2540,1340):i==6||i==9||i==14?new Size(Px(964),Px(600)):new Size(Px(1350),Px(785));
    int tag=i==15?6:i==14?5:i>=12?0:i==10?8:i==11?5:i==6?0:i==4?4:i==5?5:i==7||i==9?6:i==8?7:i;f.tabs.SelectedTab=f.tabs.TabPages.Find(t=>(int)t.Tag==tag);f.RenderCurrent();
    if(i==17){f.managementFilters.Find.ShowInput(true);f.managementFilters.Search.Text="pc";}
    if(i==16){f.Health(false);f.status.Set("Сервер недоступен   •   Центральный офис   •   Проверьте подключение к сети и доступность контроллера домена.",true);}
    if(i==11||i==14)f.OpenEditor(0);
    if(i==7||i==9||i==15){
     int k=0;
     foreach(var server in servers){
      var data=new Reading{Target=server.Address,Time=DateTime.Today.AddHours(14).AddMinutes(32),Available=k!=3};
      if(k==3)data.Error="Соединение с контроллером по TCP 389 недоступно.";
      else if(k==4)data.Warning="WMI • Нет доступа. Проверьте учётную запись и права чтения.";
      else{
       data.Cpu=new[]{28,58,92}[k];data.Memory=new[]{46,73,84}[k];data.Total=32d*1073741824;data.Free=data.Total*(100-data.Memory.Value)/100;
       data.Disks.Add(new Volume{Name="C:",Size=120d*1073741824,Free=(74d-18*k)*1073741824,Busy=24+13*k});
       data.Disks.Add(new Volume{Name="D:",Size=500d*1073741824,Free=(204d-90*k)*1073741824,Busy=7+14*k});
      }
      f.tiles[server].Display(data);k++;
     }
     f.Summary();
    }f.PerformLayout();Application.DoEvents();System.Threading.Thread.Sleep(205);Application.DoEvents();
    using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
     using(var all=new Bitmap(f.Width,f.Height)){
      f.DrawToBitmap(all,new Rectangle(0,0,f.Width,f.Height));
      var origin=f.PointToScreen(Point.Empty);
      using(var g=Graphics.FromImage(bmp))g.DrawImageUnscaled(all,f.Left-origin.X,f.Top-origin.Y);
     }
     bmp.Save("preview-"+i+".png");
    }
   }
  }
 }
}
class PreviewApp{[STAThread] static void Main(){Desk.Preview();}}
