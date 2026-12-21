using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
class PreviewWizard{
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  var t=typeof(Setup).GetNestedType("Wizard",BindingFlags.NonPublic);
  using(var f=(Form)Activator.CreateInstance(t,new object[]{true})){
   f.Opacity=0;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-5000,-5000);f.ShowInTaskbar=false;f.Show();
   for(int i=0;i<5;i++){
    t.GetMethod("ShowStep",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{i});
    Application.DoEvents();
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save("preview-wizard"+i+".png");}
   }
  }
 }
}
