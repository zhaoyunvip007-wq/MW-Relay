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
class Bridge:NSObject {
 var paused=false
 func status(_ s:String){item.button?.title=s}
 func available()->Bool {
  var d:ObjCBool=false
  return fm.fileExists(atPath:root.path,isDirectory:&d) && d.boolValue
 }
 @objc func send(){
  if paused{return}
  guard available() else {status("未连接");return}
  guard let s=NSPasteboard.general.string(forType:.string),!s.isEmpty,!s.contains("\0"),s.utf8.count<=262144 else {status("请复制短文本");return}
  do{
   try Data(s.utf8).write(to:root.appendingPathComponent("toWin.txt"),options:.atomic)
   status("已投递")
  }catch{status("发送失败")}
 }
 @objc func tick(){
  guard available() else{status("未连接");return}
  if item.button?.title=="未连接"{status("MW Relay")}
  for name in ["toWin.txt","toMac.txt"]{
   let url=root.appendingPathComponent(name)
   guard let v=try? url.resourceValues(forKeys:[.contentModificationDateKey,.fileSizeKey,.isRegularFileKey,.isSymbolicLinkKey]),v.isRegularFile==true,v.isSymbolicLink != true,let stamp=v.contentModificationDate,let size=v.fileSize else{continue}
   if stamp.timeIntervalSinceNow < -30 || stamp.timeIntervalSinceNow > 10 || size>262144 {try? fm.removeItem(at:url);continue}
   if name=="toWin.txt" || paused {continue}
   if let s=try? String(contentsOf:url,encoding:.utf8),!s.isEmpty,!s.contains("\0"){
    let pb=NSPasteboard.general
    pb.clearContents()
    if pb.setString(s,forType:.string){try? fm.removeItem(at:url);status("已收到")}
   }
  }
 }
 @objc func toggle(_ sender:NSMenuItem){paused.toggle();sender.title=paused ? "继续":"暂停";status(paused ? "暂停":"MW Relay")}
 @objc func mount(){NSWorkspace.shared.open(server)}
 @objc func quit(){app.terminate(nil)}
}
let bridge=Bridge()
let menu=NSMenu()
func action(_ s:String,_ sel:Selector){
 let entry=NSMenuItem(title:s,action:sel,keyEquivalent:"")
 entry.target=bridge
 menu.addItem(entry)
}
let title=NSMenuItem(title:"MW Relay  ·  双端剪贴桥",action:nil,keyEquivalent:"")
menu.addItem(title)
menu.addItem(NSMenuItem.separator())
action("发送到 Windows    ⌃⌥S",#selector(Bridge.send))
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
