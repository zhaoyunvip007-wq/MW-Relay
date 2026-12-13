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
  WriteBytes(name,data);
 }
 static void WriteBytes(string name,byte[] data){
  Check();
  string tmp=FileOf(Guid.NewGuid().ToString("N")+".part"),dest=FileOf(name);
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){f.Write(data,0,data.Length);}
  try{if(name=="toMac.png")File.Delete(FileOf("toMac.txt"));if(name=="toMac.txt")File.Delete(FileOf("toMac.png"));File.Delete(dest);File.Move(tmp,dest);}finally{File.Delete(tmp);}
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
 const int PngLimit=16*1024*1024;
 static bool Dimensions(int w,int h){return w>0&&h>0&&w<=8192&&h<=8192&&(long)w*h<=32000000;}
 static int Number(byte[] b,int i){return b[i]<<24|b[i+1]<<16|b[i+2]<<8|b[i+3];}
 static bool Valid(byte[] b){
  return b.Length>=33&&b.Length<=PngLimit&&BitConverter.ToString(b,0,8)=="89-50-4E-47-0D-0A-1A-0A"&&Number(b,8)==13&&Number(b,12)==0x49484452&&Dimensions(Number(b,16),Number(b,20));
 }
 static byte[] Encode(Image image){
  if(image==null||!Dimensions(image.Width,image.Height))throw new Exception("图片尺寸过大");
  using(var ms=new MemoryStream()){
   image.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
   byte[] b=ms.ToArray();if(!Valid(b))throw new Exception("PNG 超过 16 MiB");return b;
  }
 }
 static bool Picture(string name,Action<Bitmap,byte[]> receive){
  Check();var f=new FileInfo(FileOf(name));if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0)return false;
  double age=(DateTime.UtcNow-f.LastWriteTimeUtc).TotalSeconds;
  if(age>30||age< -10||f.Length>PngLimit||f.Length<33){f.Delete();return false;}
  if(receive==null)return false;
  byte[] b=File.ReadAllBytes(f.FullName);
  if(!Valid(b)){f.Delete();return false;}
  using(var stream=new MemoryStream(b))
  using(var bmp=new Bitmap(stream))receive(bmp,b);
  f.Delete();return true;
 }
 static void Paste(Bitmap bmp,byte[] png){
  using(var stream=new MemoryStream(png))
  using(var flat=new Bitmap(bmp.Width,bmp.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
   using(var g=Graphics.FromImage(flat)){g.Clear(Color.White);g.DrawImageUnscaled(bmp,0,0);}
   var data=new DataObject();data.SetImage(flat);data.SetData("PNG",false,stream);
   Clipboard.SetDataObject(data,true,5,80);
  }
 }
 void Note(string msg){icon.ShowBalloonTip(2000,"MW Relay",msg,ToolTipIcon.Info);}
 void Send(){
  if(paused){Note("已暂停");return;}
  try{
   if(Clipboard.ContainsImage()){
    using(var image=Clipboard.GetImage())WriteBytes("toMac.png",Encode(image));
    Note("截图已投递，30 秒有效");return;
   }
   Put("toMac.txt",Clipboard.GetText(TextDataFormat.UnicodeText));Note("已投递，等待 Mac 接收，30 秒有效");}
  catch(Exception err){Note("无法发送，请复制截图或文字并检查共享目录。"+err.Message);}
 }
 protected override void WndProc(ref Message m){if(m.Msg==0x312)Send();base.WndProc(ref m);}
 static string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MWRelayLink");
 static string live=Path.Combine(local,"live"),auto=Path.Combine(local,"auto");
 static bool Plain(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;}
 static string SaveFlag=Path.Combine(local,"save-received");
 static string Inbox(string side,string kind="视频"){
  Check();string folder=Directory.GetParent(dir).FullName;
  foreach(var segment in new[]{"Exchange","06 MW Relay",side+" 收件箱",kind}){
   folder=Path.Combine(folder,segment);Directory.CreateDirectory(folder);
   if(!Plain(folder))throw new IOException();
  }
  return folder;
 }
 static string StoreImage(byte[] bytes){
  if(!Valid(bytes))throw new IOException();
  string file=Path.Combine(Inbox("Windows","截图"),"Mac-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".png");
  var tmp=file+".part";
  try{File.WriteAllBytes(tmp,bytes);File.Move(tmp,file);}finally{if(File.Exists(tmp))File.Delete(tmp);}
  return file;
 }
 Banner receipt;
 void Received(byte[] image,string path){
  if(receipt!=null&&!receipt.IsDisposed)receipt.Close();
  var box=new Banner{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,ClientSize=new Size(410,72),TopMost=true,ShowInTaskbar=false,BackColor=Color.FromArgb(23,48,56),Font=Font};
  receipt=box;var a=Screen.FromPoint(Cursor.Position).WorkingArea;
  box.Location=new Point(a.Right-box.Width-20,a.Bottom-box.Height-92);
  var label=new Label{Text=image==null?"Mac 录屏已收到":"Mac 截图已复制 · Ctrl+V",ForeColor=Color.White,Left=14,Top=25,Width=216,Height=35};
  var action=new Button{Text=path==null?"保存截图":"查看文件",Left=230,Top=14,Width=120,Height=44,FlatStyle=FlatStyle.Flat,BackColor=Color.Teal,ForeColor=Color.White};
  var close=new Button{Text="×",Left=360,Top=14,Width=40,Height=44,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
  close.FlatAppearance.BorderSize=0;
  box.Controls.AddRange(new Control[]{label,action,close});
  action.Click+=(o,e)=>{try{
   if(path==null){path=StoreImage(image);action.Text="查看文件";label.Text="已保存到 Windows 收件箱";return;}
   System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");box.Close();
  }catch{label.Text="请检查收件箱权限";}};
  close.Click+=(o,e)=>box.Close();
  var expire=new System.Windows.Forms.Timer{Interval=10000};expire.Tick+=(o,e)=>box.Close();
  box.FormClosed+=(o,e)=>{expire.Dispose();if(receipt==box)receipt=null;};box.Show();expire.Start();
 }
 void AcceptImage(Bitmap bmp,byte[] image){
  Paste(bmp,image);string file=null;
  try{if(File.Exists(SaveFlag))file=StoreImage(image);}catch{Note("截图已复制，自动保存失败");}
  try{Received(image,file);}catch{Note("截图已复制，按 Ctrl+V 粘贴");}
 }
 static void Video(string src,string target){
  string tmp=target+".part";
  try{File.Copy(src,tmp,false);File.Move(tmp,target);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static bool Allowed(string name){
  return name.StartsWith("HoldShot ",StringComparison.Ordinal)&&name.Length<=120&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&
    (name.EndsWith(".png",StringComparison.Ordinal)||name.EndsWith(".mp4",StringComparison.Ordinal));
 }
 static bool Fresh(string f){return Math.Abs((DateTime.UtcNow-File.GetLastWriteTimeUtc(f)).TotalSeconds)<30;}
 bool copying;string lastMovie;
 void Requests(){
  Directory.CreateDirectory(local);if(!Plain(local))return;
  if(paused){File.Delete(live);return;}
  Check();
  if(!File.Exists(live))File.WriteAllText(live,"1");
  else File.SetLastWriteTimeUtc(live,DateTime.UtcNow);
  var incoming=Directory.GetFiles(Inbox("Windows"),"*.mp4");
  if(incoming.Length>0){
   Array.Sort(incoming,StringComparer.Ordinal);string newest=incoming[incoming.Length-1];
   if(newest!=lastMovie){bool notify=lastMovie!=null||Fresh(newest);lastMovie=newest;if(notify)Received(null,newest);}
  }
  foreach(string req in Directory.GetFiles(local,"*.send")){
   if(!Plain(req)||!Fresh(req)||new FileInfo(req).Length>512){File.Delete(req);continue;}
   string name=File.ReadAllText(req,utf);bool movie=name.EndsWith(".mp4");
   if(!Allowed(name)){File.Delete(req);continue;}
   if(movie&&copying)continue;
   File.Delete(req);
   string folder=Path.Combine(Environment.GetFolderPath(movie?Environment.SpecialFolder.MyVideos:Environment.SpecialFolder.MyPictures),"HoldShot");
   string file=Path.Combine(folder,name);
   try{
    if(!Plain(folder)||!File.Exists(file)||!Plain(file)||!Fresh(file))throw new IOException();
    if(!movie){
     if(new FileInfo(file).Length>PngLimit)throw new IOException();
     byte[] b=File.ReadAllBytes(file);if(!Valid(b))throw new IOException();
     WriteBytes("toMac.png",b);Note("截图已投递到 Mac");continue;
    }
    var target=Path.Combine(Inbox("Mac"),DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".mp4");
    copying=true;Note("正在传输录屏");
    ThreadPool.QueueUserWorkItem(delegate{
      string result;
      try{Video(file,target);result="已放入 Mac 录屏收件夹";}catch{result="录屏传输失败，原件已保留";}
      if(!IsDisposed)try{BeginInvoke((Action)(()=>{copying=false;Note(result);}));}catch(InvalidOperationException){}
    });
   }catch{Note("发送失败，请检查文件大小、保存位置和共享连接");}
  }
 }

 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string caption);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr h,string key);
 static bool Legacy(){
  var h=FindWindow("HoldShot.Win11.Control",null);
  return h!=IntPtr.Zero && GetProp(h,"MWRelayNative")==IntPtr.Zero;
 }
 class Banner:Form{
  protected override bool ShowWithoutActivation{get{return true;}}
 }
 Banner banner;
 DateTime checkAfter=DateTime.MinValue;
 readonly System.Collections.Generic.Dictionary<string,DateTime> pending=new System.Collections.Generic.Dictionary<string,DateTime>();
 readonly System.Collections.Generic.Dictionary<string,FileSystemWatcher> watchers=new System.Collections.Generic.Dictionary<string,FileSystemWatcher>();
 void Watch(){
  if(DateTime.UtcNow>checkAfter){
   checkAfter=DateTime.UtcNow.AddSeconds(4);
   foreach(var kind in new[]{Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyVideos}){
    string path=Path.Combine(Environment.GetFolderPath(kind),"HoldShot");
    if(watchers.ContainsKey(path)||!Directory.Exists(path)||!Plain(path))continue;
    var w=new FileSystemWatcher(path,"HoldShot *");w.SynchronizingObject=this;
    FileSystemEventHandler add=(o,e)=>{if(!paused&&Allowed(e.Name)&&Legacy())pending[e.FullPath]=DateTime.UtcNow;};
    w.Created+=add;w.Renamed+=(o,e)=>add(o,e);w.EnableRaisingEvents=true;watchers[path]=w;
   }
  }
  if(paused||!Legacy()){pending.Clear();if(banner!=null&&!banner.IsDisposed)banner.Close();return;}
  foreach(var file in new System.Collections.Generic.List<string>(pending.Keys)){
   if(!File.Exists(file)||!Plain(file)){pending.Remove(file);continue;}
   if((DateTime.UtcNow-pending[file]).TotalMilliseconds<650)continue;
   try{
    using(var fs=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){if(fs.Length==0)continue;}
   }catch(IOException){continue;}
   pending.Remove(file);
   if(!Fresh(file))continue;
   string name=Path.GetFileName(file);
   if(File.Exists(auto)&&name.EndsWith(".png"))QueueName(name);else Offer(name);
  }
 }
 void QueueName(string name){
  if(paused||!Allowed(name))return;
  try{Directory.CreateDirectory(local);File.WriteAllText(Path.Combine(local,Guid.NewGuid().ToString("N")+".send"),name,utf);}
  catch{Note("提交失败，请检查本机权限");}
 }
 void Offer(string name){
  if(banner!=null&&!banner.IsDisposed)banner.Close();
  var box=new Banner{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,ClientSize=new Size(310,58),TopMost=true,ShowInTaskbar=false,BackColor=Color.FromArgb(23,48,56),Font=Font};
  banner=box;var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  box.Location=new Point(area.Right-box.Width-20,area.Bottom-box.Height-20);
  var label=new Label{Text=name.EndsWith(".png")?"HoldShot 截图":"HoldShot 录屏",ForeColor=Color.White,Left=12,Top=17,Width=117,Height=30};
  var send=new Button{Text="发送到 Mac",Left=132,Top=8,Width=132,Height=42,FlatStyle=FlatStyle.Flat,BackColor=Color.Teal,ForeColor=Color.White};
  var close=new Button{Text="×",Left=269,Top=9,Width=34,Height=40,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
  close.FlatAppearance.BorderSize=0;
  box.Controls.AddRange(new Control[]{label,send,close});
  send.Click+=(o,e)=>{QueueName(name);box.Close();};close.Click+=(o,e)=>box.Close();
  var expire=new System.Windows.Forms.Timer{Interval=8000};expire.Tick+=(o,e)=>box.Close();box.FormClosed+=(o,e)=>expire.Dispose();
  box.Show();expire.Start();
 }

 void Tick(){
  try{Watch();}catch{icon.Text="请检查 HoldShot 目录权限";}
  try{Requests();}catch{try{File.Delete(live);}catch{}}
  try{
   Picture("toMac.png",null);Read("toMac.txt",null);
   Picture("toWin.png",paused?null:(Action<Bitmap,byte[]>)AcceptImage);
   if(!paused && Read("toWin.txt",s=>Clipboard.SetText(s,TextDataFormat.UnicodeText)))Note("已收到 Mac 文字，按 Ctrl+V 粘贴");
   icon.Text=paused?"MW Relay · 已暂停":"MW Relay · Ctrl+Alt+S";
  }catch{icon.Text="文字传送暂不可用，请检查共享或剪贴板";}
 }
 void Start(){
  Text="MW Relay 0.5";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.FixedDialog;
  MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(360,190);BackColor=Color.White;
  Font=new Font("Microsoft YaHei UI",10);
  Controls.Add(new Label{Text="MW Relay",Left=22,Top=19,Width=300,Height=38,Font=new Font("Segoe UI",19,FontStyle.Bold),ForeColor=Color.FromArgb(15,51,68)});
  Controls.Add(new Label{Text="截图或复制文字，按 Ctrl + Alt + S 发送",Left=25,Top=69,Width=326,Height=32});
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
  var automatic=new ToolStripMenuItem("自动发送 HoldShot 截图"){Checked=File.Exists(auto)};
  automatic.Click+=(o,e)=>{try{Directory.CreateDirectory(local);if(automatic.Checked)File.Delete(auto);else File.WriteAllText(auto,"1");automatic.Checked=File.Exists(auto);}catch{Note("无法修改自动发送设置");}};
  menu.Items.Add(automatic);
  var store=new ToolStripMenuItem("自动保存收到的截图"){Checked=File.Exists(SaveFlag)};
  store.Click+=(o,e)=>{try{Directory.CreateDirectory(local);if(store.Checked)File.Delete(SaveFlag);else File.WriteAllText(SaveFlag,"1");store.Checked=File.Exists(SaveFlag);}catch{Note("无法修改保存设置");}};
  menu.Items.Add(store);
  menu.Items.Add("打开截图收件夹",null,(o,e)=>{try{System.Diagnostics.Process.Start(Inbox("Windows","截图"));}catch{Note("收件夹不可用");}});
  menu.Items.Add("打开录屏收件夹",null,(o,e)=>{try{System.Diagnostics.Process.Start(Inbox("Windows"));}catch{Note("收件夹不可用");}});
  var pause=menu.Items.Add("暂停");
  pause.Click+=(o,e)=>{paused=!paused;pause.Text=paused?"继续":"暂停";};
  menu.Items.Add("退出",null,(o,e)=>Application.Exit());
  icon.ContextMenuStrip=menu;icon.DoubleClick+=(o,e)=>{Show();Activate();};
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"--login")<0)Show();
  bool ok=RegisterHotKey(h,1,0x4003,0x53);
  timer.Interval=850;timer.Tick+=(o,e)=>Tick();timer.Start();
  if(!ok || Visible)Note(ok?"已启动，复制文字后按 Ctrl+Alt+S":"快捷键被占用，请用托盘菜单发送");
  Application.Run();try{File.Delete(live);}catch{}UnregisterHotKey(h,1);icon.Dispose();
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
   using(var im=new Bitmap(640,360)){
    im.SetPixel(17,29,Color.Orange);
    Put("toMac.txt","previous");WriteBytes("toMac.png",Encode(im));
    if(File.Exists(FileOf("toMac.txt"))||!Picture("toMac.png",(pic,b)=>{if(pic.GetPixel(17,29).ToArgb()!=Color.Orange.ToArgb()||pic.Width!=640)throw new Exception();}))throw new Exception();
    var bad=Encode(im);bad[16]=127;if(Valid(bad))throw new Exception();
    WriteBytes("toWin.png",bad);if(Picture("toWin.png",Paste))throw new Exception();
    WriteBytes("toMac.png",Encode(im));Put("toMac.txt","next");
    if(File.Exists(FileOf("toMac.png")))throw new Exception();
    File.Delete(FileOf("toMac.txt"));
   }
   if(Allowed("HoldShot ../test.png")||Allowed("HoldShot x.exe")||!Allowed("HoldShot 1.mp4"))throw new Exception();
   string source=FileOf("s"),target=FileOf("r.mp4");File.WriteAllText(source,val);Video(source,target);
   if(File.ReadAllText(target)!=val||File.Exists(target+".part"))throw new Exception();
   File.SetLastWriteTimeUtc(source,DateTime.UtcNow.AddMinutes(-5));if(Fresh(source))throw new Exception();
   File.Delete(source);File.Delete(target);
   Directory.Delete(dir);return;
  }
  bool first;using(var m=new Mutex(true,"Local\\ExchangeClipboard3060",out first)){
   if(first)new Clip().Start();else MessageBox.Show("剪贴桥已运行。双击托盘图标打开面板。若仍是旧版，请先在托盘退出旧版，再打开 MW Relay。");
  }
 }
}