import Cocoa
import Carbon
let app=NSApplication.shared
app.setActivationPolicy(.accessory)
if NSRunningApplication.runningApplications(withBundleIdentifier:"local.mwrelay.desktop").count > 1 {exit(0)}
let fm=FileManager.default
let share = UserDefaults.standard.string(forKey:"share") ?? "smb://localhost/Exchange"
let server: URL = {
 guard let server=URL(string:share),server.scheme=="smb",!server.lastPathComponent.isEmpty else{exit(1)}
 return server
}()
let root=URL(fileURLWithPath:"/Volumes",isDirectory:true).appendingPathComponent(server.lastPathComponent).appendingPathComponent(".clipbridge")
let item=NSStatusBar.system.statusItem(withLength:NSStatusItem.variableLength)
var key:EventHotKeyRef?
let maxPNG=16*1024*1024
func fits(_ w:Int,_ h:Int)->Bool{
 return w>0 && h>0 && w<=8192 && h<=8192 && w*h<=32000000
}
func validPNG(_ data:Data)->Bool{
 guard data.count>=33,data.count<=maxPNG else{return false}
 let b=Array(data.prefix(24))
 guard Array(b.prefix(16))==[137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82] else{return false}
 func n(_ i:Int)->Int { return b[i..<(i+4)].reduce(0){$0*256+Int($1)} }
 return fits(n(16),n(20))
}
class Bridge:NSObject {
 let link=FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/MWRelayLink")
 var lastVideo=""
 var copying=false
 var receipt:NSPanel?
 var receiptFile:URL?
 var receiptData:Data?
 var hideTask:DispatchWorkItem?
 func inbox(_ side:String,_ kind:String="视频")throws->URL{
  var folder=root.deletingLastPathComponent()
  for segment in ["Exchange","06 MW Relay",side+" 收件箱",kind]{
   folder=folder.appendingPathComponent(segment,isDirectory:true)
   if !fm.fileExists(atPath:folder.path){try fm.createDirectory(at:folder,withIntermediateDirectories:false)}
   let flags=try folder.resourceValues(forKeys:[.isDirectoryKey,.isSymbolicLinkKey])
   guard flags.isDirectory==true,flags.isSymbolicLink != true else{throw CocoaError(.fileReadNoPermission)}
  }
  return folder
 }
 func saveImage(_ data:Data)throws->URL{
  let fmt=DateFormatter();fmt.locale=Locale(identifier:"en_US_POSIX");fmt.dateFormat="yyyyMMdd-HHmmssSSS"
  let dest=try inbox("Mac","截图").appendingPathComponent("Windows-"+fmt.string(from:Date())+"-"+UUID().uuidString+".png")
  try data.write(to:dest,options:.atomic)
  return dest
 }
 @objc func dismissReceipt(){
  hideTask?.cancel();receipt?.orderOut(nil);receipt=nil;receiptFile=nil;receiptData=nil
 }
 @objc func useReceipt(_ button:NSButton){
  if let file=receiptFile{NSWorkspace.shared.activateFileViewerSelecting([file]);dismissReceipt();return}
  guard let data=receiptData else{return}
  do{receiptFile=try saveImage(data);button.title="查看文件";status("已保存")}catch{status("保存失败")}
 }
 func received(_ image:Data?,_ file:URL?){
  dismissReceipt()
  receiptFile=file;receiptData=image
  if let data=image,UserDefaults.standard.bool(forKey:"saveReceived"){
   do{receiptFile=try saveImage(data)}catch{status("保存失败")}
  }
  guard let area=NSScreen.main?.visibleFrame else{return}
  let panel=NSPanel(contentRect:NSRect(x:area.maxX-424,y:area.maxY-100,width:406,height:66),styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
  panel.level = .floating;panel.isFloatingPanel=true;panel.hidesOnDeactivate=false
  panel.backgroundColor = .clear;panel.hasShadow=true
  let view=NSView(frame:NSRect(x:0,y:0,width:406,height:66));view.wantsLayer=true
  view.layer?.backgroundColor=NSColor(calibratedRed:0.09,green:0.19,blue:0.22,alpha:0.98).cgColor;view.layer?.cornerRadius=13
  let label=NSTextField(labelWithString:image==nil ? "收到 Windows 录屏" : "Windows 截图已复制 · ⌘V")
  label.textColor = .white;label.frame=NSRect(x:16,y:21,width:223,height:23)
  let action=NSButton(title:receiptFile==nil ? "保存截图":"查看文件",target:self,action:#selector(Bridge.useReceipt(_:)))
  action.frame=NSRect(x:234,y:15,width:120,height:34)
  let close=NSButton(title:"×",target:self,action:#selector(Bridge.dismissReceipt))
  close.frame=NSRect(x:353,y:15,width:44,height:34)
  view.addSubview(label);view.addSubview(action);view.addSubview(close)
  panel.contentView=view;receipt=panel;panel.orderFrontRegardless()
  let task=DispatchWorkItem{[weak self,weak panel] in if self?.receipt === panel{self?.dismissReceipt()}}
  hideTask=task;DispatchQueue.main.asyncAfter(deadline:.now()+10,execute:task)
 }
 @objc func saveToggle(_ sender:NSMenuItem){
  let on=sender.state != .on
  UserDefaults.standard.set(on,forKey:"saveReceived");sender.state=on ? .on:.off
 }
 @objc func openImages(){
  do{guard available() else{status("未连接");return};NSWorkspace.shared.open(try inbox("Mac","截图"))}catch{status("无法打开")}
 }
 @objc func openInbox(){
  do{guard available() else{status("未连接");return};NSWorkspace.shared.open(try inbox("Mac"))}catch{status("无法打开")}
 }
 @objc func changeAuto(_ sender:NSMenuItem){
  let flag=link.appendingPathComponent("auto")
  do{
   try fm.createDirectory(at:link,withIntermediateDirectories:true)
   if sender.state == .on{try fm.removeItem(at:flag);sender.state = .off}
   else{try Data([1]).write(to:flag,options:.atomic);sender.state = .on}
  }catch{status("设置失败")}
 }
 func recent(_ url:URL)throws->Bool{
  let v=try url.resourceValues(forKeys:[.isRegularFileKey,.isSymbolicLinkKey,.contentModificationDateKey])
  return v.isRegularFile==true && v.isSymbolicLink != true && abs(v.contentModificationDate?.timeIntervalSinceNow ?? 60)<30
 }
 func accept()throws{
  let live=link.appendingPathComponent("live")
  guard !paused && available() else{try? fm.removeItem(at:live);return}
  try fm.createDirectory(at:link,withIntermediateDirectories:true)
  try Data([1]).write(to:live,options:.atomic)
  let folder=try inbox("Mac")
  if let name=try fm.contentsOfDirectory(atPath:folder.path).filter({$0.hasSuffix(".mp4")}).sorted().last,name != lastVideo{
   let video=folder.appendingPathComponent(name)
   if lastVideo != "" || (try? recent(video)) == true {status("收到录屏");received(nil,video)}
   lastVideo=name
  }
  for req in try fm.contentsOfDirectory(at:link,includingPropertiesForKeys:nil) where req.pathExtension=="send"{
   guard try recent(req),(try req.resourceValues(forKeys:[.fileSizeKey]).fileSize ?? 513)<=512 else{try? fm.removeItem(at:req);continue}
   let name=try String(contentsOf:req,encoding:.utf8)
   let movie=name.hasSuffix(".mp4")
   if movie && copying {continue}
   try fm.removeItem(at:req)
   guard name.hasPrefix("HoldShot "),!name.contains("/"),!name.contains("\0"),movie || name.hasSuffix(".png") else{continue}
   let home=fm.urls(for:movie ? .moviesDirectory:.picturesDirectory,in:.userDomainMask)[0].appendingPathComponent("HoldShot")
   let file=home.appendingPathComponent(name)
   guard try home.resourceValues(forKeys:[.isSymbolicLinkKey]).isSymbolicLink != true,try recent(file) else{status("文件已过期");continue}
   if movie{
    let fmt=DateFormatter();fmt.locale=Locale(identifier:"en_US_POSIX");fmt.timeZone=TimeZone(secondsFromGMT:0);fmt.dateFormat="yyyyMMdd-HHmmssSSS"
    let dst=try inbox("Windows").appendingPathComponent(fmt.string(from:Date())+"-"+UUID().uuidString+".mp4")
    let tmp=dst.appendingPathExtension("part")
    copying=true;status("发送中")
    DispatchQueue.global(qos:.utility).async{
     do{
      try FileManager.default.copyItem(at:file,to:tmp)
      try FileManager.default.moveItem(at:tmp,to:dst)
      DispatchQueue.main.async{self.copying=false;self.status("录屏已投递")}
     }catch{
      try? FileManager.default.removeItem(at:tmp)
      DispatchQueue.main.async{self.copying=false;self.status("发送失败")}
     }
    }
   }else{
    guard (try file.resourceValues(forKeys:[.fileSizeKey]).fileSize ?? Int.max)<=maxPNG else{status("截图过大");continue}
    let bytes=try Data(contentsOf:file)
    guard validPNG(bytes) else{status("图片不支持");continue}
    try? fm.removeItem(at:root.appendingPathComponent("toWin.txt"))
    try bytes.write(to:root.appendingPathComponent("toWin.png"),options:.atomic)
    status("截图已投递")
   }
  }
 }

 var paused=false
 func status(_ s:String){item.button?.title=s}
 func available()->Bool {
  var d:ObjCBool=false
  return fm.fileExists(atPath:root.path,isDirectory:&d) && d.boolValue
 }
 @objc func send(){
  if paused{return}
  guard available() else {status("未连接");return}
  let pb=NSPasteboard.general
  var payload:Data
  var kind="txt"
  if let raw=pb.data(forType:.png) ?? pb.data(forType:.tiff){
   if validPNG(raw){payload=raw}
   else{
    guard let rep=NSBitmapImageRep(data:raw),fits(rep.pixelsWide,rep.pixelsHigh),
          let bytes=rep.representation(using:.png,properties:[:]),validPNG(bytes)
    else{status("图片过大或格式不支持");return}
    payload=bytes
   }
   kind="png"
  }else{
   guard let s=pb.string(forType:.string),!s.isEmpty,!s.contains("\0"),s.utf8.count<=262144 else{status("请复制文字或截图");return}
   payload=Data(s.utf8)
  }
  do{
   let other=root.appendingPathComponent(kind=="png" ? "toWin.txt":"toWin.png")
   if fm.fileExists(atPath:other.path){try fm.removeItem(at:other)}
   try payload.write(to:root.appendingPathComponent("toWin."+kind),options:.atomic)
   status(kind=="png" ? "截图已投递":"文字已投递")
  }catch{status("发送失败")}
 }
 @objc func tick(){
  do{try accept()}catch{status("检查目录权限")}
  guard available() else{status("未连接");return}
  if item.button?.title=="未连接"{status("MW Relay")}
  for name in ["toWin.txt","toMac.txt","toWin.png","toMac.png"]{
   let url=root.appendingPathComponent(name)
   guard let v=try? url.resourceValues(forKeys:[.contentModificationDateKey,.fileSizeKey,.isRegularFileKey,.isSymbolicLinkKey]),v.isRegularFile==true,v.isSymbolicLink != true,let stamp=v.contentModificationDate,let size=v.fileSize else{continue}
   if stamp.timeIntervalSinceNow < -30 || stamp.timeIntervalSinceNow > 10 || size>(name.hasSuffix(".png") ? maxPNG:262144) {try? fm.removeItem(at:url);continue}
   if name.hasPrefix("toWin.") || paused {continue}
   if name=="toMac.png"{
    guard let data=try? Data(contentsOf:url),validPNG(data),let rep=NSBitmapImageRep(data:data),
          fits(rep.pixelsWide,rep.pixelsHigh) else{try? fm.removeItem(at:url);status("无效截图");continue}
    let clip=NSPasteboardItem()
    guard clip.setData(data,forType:.png) else{continue}
    if let tiff=rep.tiffRepresentation{clip.setData(tiff,forType:.tiff)}
    NSPasteboard.general.clearContents()
    if NSPasteboard.general.writeObjects([clip]){try? fm.removeItem(at:url);status("已收到截图");received(data,nil)}
    continue
   }
   if let s=try? String(contentsOf:url,encoding:.utf8),!s.isEmpty,!s.contains("\0"){
    let pb=NSPasteboard.general
    pb.clearContents()
    if pb.setString(s,forType:.string){try? fm.removeItem(at:url);status("已收到")}
   }
  }
 }
 @objc func toggle(_ sender:NSMenuItem){paused.toggle();sender.title=paused ? "继续":"暂停";status(paused ? "暂停":"MW Relay")}
 @objc func mount(){NSWorkspace.shared.open(server)}
 @objc func quit(){try? fm.removeItem(at:link.appendingPathComponent("live"));app.terminate(nil)}
}
let bridge=Bridge()
let menu=NSMenu()
func action(_ s:String,_ sel:Selector){
 let entry=NSMenuItem(title:s,action:sel,keyEquivalent:"")
 entry.target=bridge
 menu.addItem(entry)
}
let title=NSMenuItem(title:"MW Relay 0.5  ·  HoldShot",action:nil,keyEquivalent:"")
menu.addItem(title)
menu.addItem(NSMenuItem.separator())
action("发送到 Windows    ⌃⌥S",#selector(Bridge.send))
let automatic=NSMenuItem(title:"自动发送 HoldShot 截图",action:#selector(Bridge.changeAuto(_:)),keyEquivalent:"")
automatic.target=bridge
automatic.state=fm.fileExists(atPath:bridge.link.appendingPathComponent("auto").path) ? .on : .off
menu.addItem(automatic)
let storeImages=NSMenuItem(title:"自动保存收到的截图",action:#selector(Bridge.saveToggle(_:)),keyEquivalent:"")
storeImages.target=bridge
storeImages.state=UserDefaults.standard.bool(forKey:"saveReceived") ? .on:.off
menu.addItem(storeImages)
action("打开截图收件夹",#selector(Bridge.openImages))
action("打开录屏收件夹",#selector(Bridge.openInbox))
action("连接共享",#selector(Bridge.mount))
action("暂停",#selector(Bridge.toggle(_:)))
action("退出",#selector(Bridge.quit))
item.menu=menu
var spec=EventTypeSpec(eventClass:OSType(kEventClassKeyboard),eventKind:UInt32(kEventHotKeyPressed))
let h=InstallEventHandler(GetApplicationEventTarget(),{ _,_,_ in
 DispatchQueue.main.async{bridge.send()}
 return noErr
},1,&spec,nil,nil)
let ok=RegisterEventHotKey(UInt32(kVK_ANSI_S),UInt32(controlKey | optionKey),EventHotKeyID(signature:0x434c4950,id:1),GetApplicationEventTarget(),0,&key)
bridge.status(ok==noErr && h==noErr ? "MW Relay":"用菜单发送")
let poll=Timer.scheduledTimer(timeInterval:0.85,target:bridge,selector:#selector(Bridge.tick),userInfo:nil,repeats:true)
app.run()