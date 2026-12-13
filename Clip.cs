using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Threading;
class Clip:Form{
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 static string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"share.txt");
 static UTF8Encoding utf=new UTF8Encoding(false,true);
 NotifyIcon icon=new NotifyIcon(); bool paused;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 static string FileOf(string name){return Path.Combine(dir,name);}
 static void Check(){
  if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException();
 }
 static void Put(string name,string value){
  Check();byte[] data=utf.GetBytes(value);
  if(data.Length==0 || data.Length>262144 || value.IndexOf('\0')>=0)throw new Exception("仅发送非空纯文本，最多 256 KiB");
  string tmp=FileOf(Guid.NewGuid().ToString("N")+".part"),dest=FileOf(name);
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){f.Write(data,0,data.Length);}
  try{File.Delete(dest);File.Move(tmp,dest);}finally{File.Delete(tmp);}
 }
 static bool Read(string name,Action<string> receive){
  Check();var f=new FileInfo(FileOf(name));if(!f.Exists)return false;
  if((f.Attributes&FileAttributes.ReparsePoint)!=0)return false;
  double age=(DateTime.UtcNow-f.LastWriteTimeUtc).TotalSeconds;
  if(age>30 || age< -10 || f.Length>262144 || f.Length==0){f.Delete();return false;}
  if(receive==null)return false;
  string text=utf.GetString(File.ReadAllBytes(f.FullName));
  if(text.IndexOf('\0')>=0)throw new IOException();
  receive(text);f.Delete();return true;
 }
 void Note(string msg){icon.ShowBalloonTip(2000,"MW Relay",msg,ToolTipIcon.Info);}
 void Send(){
  if(paused){Note("已暂停");return;}
  try{Put("toMac.txt",Clipboard.GetText(TextDataFormat.UnicodeText));Note("已投递，等待 Mac 接收，30 秒有效");}
  catch(Exception err){Note("无法发送，请复制纯文字并检查共享目录。"+err.Message);}
 }
 protected override void WndProc(ref Message m){if(m.Msg==0x312)Send();base.WndProc(ref m);}
 void Tick(){
  try{
   Read("toMac.txt",null);
   if(!paused && Read("toWin.txt",s=>Clipboard.SetText(s,TextDataFormat.UnicodeText)))Note("已收到 Mac 文字，按 Ctrl+V 粘贴");
   icon.Text=paused?"MW Relay · 已暂停":"MW Relay · Ctrl+Alt+S";
  }catch{icon.Text="文字传送暂不可用，请检查共享或剪贴板";}
 }
 void Start(){
  Text="MW Relay";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.FixedDialog;
  MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(360,190);BackColor=Color.White;
  Font=new Font("Microsoft YaHei UI",10);
  Controls.Add(new Label{Text="MW Relay",Left=22,Top=19,Width=300,Height=38,Font=new Font("Segoe UI",19,FontStyle.Bold),ForeColor=Color.FromArgb(15,51,68)});
  Controls.Add(new Label{Text="复制文字，按 Ctrl + Alt + S 发送到 Mac",Left=25,Top=69,Width=326,Height=32});
  var send=new Button{Text="发送到 Mac",Left=24,Top=116,Width=151,Height=46,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(10,110,101),ForeColor=Color.White};
  send.Click+=(o,e)=>Send();Controls.Add(send);
  var hide=new Button{Text="收起到托盘",Left=188,Top=116,Width=144,Height=46};
  hide.Click+=(o,e)=>Hide();Controls.Add(hide);
  FormClosing+=(o,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  var h=Handle;icon.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);icon.Visible=true;
  var menu=new ContextMenuStrip();
  menu.ShowImageMargin=false;
  menu.Font=new Font("Microsoft YaHei UI",10);
  menu.Items.Add("MW Relay    /    双端剪贴桥").Enabled=false;
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("发送到 Mac   Ctrl+Alt+S",null,(o,e)=>Send());
  var pause=menu.Items.Add("暂停");
  pause.Click+=(o,e)=>{paused=!paused;pause.Text=paused?"继续":"暂停";};
  menu.Items.Add("退出",null,(o,e)=>Application.Exit());
  icon.ContextMenuStrip=menu;icon.DoubleClick+=(o,e)=>{Show();Activate();};
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"--login")<0)Show();
  bool ok=RegisterHotKey(h,1,0x4003,0x53);
  timer.Interval=850;timer.Tick+=(o,e)=>Tick();timer.Start();
  if(!ok || Visible)Note(ok?"已启动，复制文字后按 Ctrl+Alt+S":"快捷键被占用，请用托盘菜单发送");
  Application.Run();UnregisterHotKey(h,1);icon.Dispose();
 }
 [STAThread]static void Main(string[] args){
  string config=dir;
  if(!File.Exists(config)){MessageBox.Show("请先运行 Install.ps1 配置共享文件夹。","MW Relay");return;}
  dir=Path.Combine(File.ReadAllText(config).Trim(),".clipbridge");
  if(args.Length==1&&args[0]=="--test"){
   dir=Path.Combine(dir,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
   string val="中文测试 😀\nline 2";Put("t",val);
   if(!Read("t",s=>{if(s!=val)throw new Exception();})||File.Exists(FileOf("t")))throw new Exception();
   Put("t",val);File.SetLastWriteTimeUtc(FileOf("t"),DateTime.UtcNow.AddMinutes(-2));
   if(Read("t",s=>{throw new Exception();})||File.Exists(FileOf("t")))throw new Exception();
   Directory.Delete(dir);return;
  }
  bool first;using(var m=new Mutex(true,"Local\\ExchangeClipboard3060",out first)){
   if(first)new Clip().Start();else MessageBox.Show("剪贴桥已运行。双击托盘图标打开面板。若仍是旧版，请先在托盘退出旧版，再打开 MW Relay。");
  }
 }
}
