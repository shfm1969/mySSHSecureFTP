using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MySshSecureFtp;
using Renci.SshNet;
class Program
{
 [STAThread] static int Main()
 {
  var app=new App();app.InitializeComponent();var window=new MainWindow();int exit=0;
  window.Loaded+=async(_,_)=>{try{await Test(window);}catch(Exception ex){Console.WriteLine(ex);exit=1;}finally{window.Close();app.Shutdown();}};app.Run(window);return exit;
 }
 static async Task Test(MainWindow w)
 {
  int count=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("通過："+text);count++;}
  var port=JsonDocument.Parse(File.ReadAllText(".tools/sftp-port.json")).RootElement.GetProperty("port").GetInt32();
  var c=new SftpClient("127.0.0.1",port,"test","test-only");c.HostKeyReceived+=(_,e)=>e.CanTrust=true;await Task.Run(c.Connect);
  const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
  typeof(MainWindow).GetField("client",flags)!.SetValue(w,c);
  var folder=Path.Combine(AppContext.BaseDirectory,"integration-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  var name="roundtrip-"+Guid.NewGuid().ToString("N")+".4gl";var source=Path.Combine(folder,name);File.WriteAllText(source,"測試內容\r\nline two\n");var time=new DateTime(2025,3,4,5,6,7,DateTimeKind.Utc);File.SetLastWriteTimeUtc(source,time);
  var local=(ComboBox)w.FindName("LocalPath");var remote=(ComboBox)w.FindName("RemotePath");local.Text=folder;remote.Text="/";
  var grid=(DataGrid)w.FindName("Transfers");TransferRow Last()=>grid.Items.Cast<TransferRow>().Last();
  Task Transfer(Entry[] items,bool upload)=>(Task)typeof(MainWindow).GetMethod("Transfer",flags)!.Invoke(w,[items,upload])!;
  Entry Source()=>new(name,source,false,false,new FileInfo(source).Length,File.GetLastWriteTimeUtc(source));
  var remoteName="/"+name;
  typeof(MainWindow).GetMethod("LoadLocal",flags)!.Invoke(w,null);
  var selectedSource=(DataGrid)w.FindName("LocalFiles");selectedSource.SelectedItem=selectedSource.Items.OfType<Entry>().First(f=>f.FullPath==source);
  try
  {
   await Transfer([Source() with{Size=0,Modified=time.AddDays(-2)}],true);Check(Last().Status=="完成","本機清單資訊過期時仍以最新來源資訊上傳");
   var localList=(DataGrid)w.FindName("LocalFiles");Check(localList.SelectedItems.Count==0&&localList.IsKeyboardFocusWithin,"上傳結束後清除選取並將焦點留在本機來源清單");
   Check(c.ReadAllBytes(remoteName).SequenceEqual(File.ReadAllBytes(source))&&c.GetLastWriteTimeUtc(remoteName)==time,"上傳保留內容與秒級時間");
   Check(LinuxAttributes.From(c.GetAttributes(remoteName))=="-rwxrwx--x","新增上傳檔案權限為 771");
   c.ChangePermissions(remoteName,640);
   var download=Path.Combine(folder,"下載測試資料夾");Directory.CreateDirectory(download);local.Text=download;
   var selectedRemote=(DataGrid)w.FindName("RemoteFiles");selectedRemote.SelectedItem=selectedRemote.Items.OfType<Entry>().First(f=>f.Name==name);
   await Transfer([new(name,remoteName,false,false,Source().Size,time)],false);
   Check(Last().Status=="完成"&&File.ReadAllBytes(Path.Combine(download,name)).SequenceEqual(File.ReadAllBytes(source))&&File.GetLastWriteTimeUtc(Path.Combine(download,name))==time,"下載保留內容與秒級時間");
   var remoteList=(DataGrid)w.FindName("RemoteFiles");Check(remoteList.SelectedItems.Count==0&&remoteList.IsKeyboardFocusWithin,"下載結束後清除選取並將焦點留在遠端來源清單");
   DispatcherTimer ConflictTimer(){var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};timer.Tick+=(_,_)=>{foreach(Window dialog in Application.Current.Windows){if(dialog.Title!="同名檔案確認")continue;var panel=(StackPanel)dialog.Content;var buttons=panel.Children.OfType<StackPanel>().Last();buttons.Children.OfType<Button>().First(b=>(string)b.Content=="覆蓋").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));break;}};timer.Start();return timer;}
   File.WriteAllText(source,"replacement\n");File.SetLastWriteTimeUtc(source,time.AddSeconds(10));local.Text=folder;
   var timer=ConflictTimer();try{await Transfer([Source()],true);}finally{timer.Stop();}
   Check(Last().Status=="完成"&&c.ReadAllText(remoteName)=="replacement\n"&&c.GetLastWriteTimeUtc(remoteName)==time.AddSeconds(10),"遠端同名覆蓋與時間保留");
   Check(LinuxAttributes.From(c.GetAttributes(remoteName))=="-rw-r-----","覆蓋檔案保留原目的權限 640");
   local.Text=download;timer=ConflictTimer();try{await Transfer([new(name,remoteName,false,false,Source().Size,time.AddSeconds(10))],false);}finally{timer.Stop();}
   Check(Last().Status=="完成"&&File.ReadAllText(Path.Combine(download,name))=="replacement\n"&&File.GetLastWriteTimeUtc(Path.Combine(download,name))==time.AddSeconds(10),"本機同名覆蓋與時間保留");
   var before=grid.Items.Count;await Transfer([new("folder","/folder",true,false,0,time)],true);Check(grid.Items.Count==before,"資料夾靜默略過");
   var remoteSub="/enter-"+Guid.NewGuid().ToString("N");var remoteNested=remoteSub+"/a-first.4gl";var remoteSecond=remoteSub+"/b-second.4gl";
   c.CreateDirectory(remoteSub);c.WriteAllText(remoteNested,"nested");c.WriteAllText(remoteSecond,"second");
   try
   {
    remote.Text="/";await (Task)typeof(MainWindow).GetMethod("LoadRemote",flags)!.Invoke(w,null)!;
    var subEntry=remoteList.Items.OfType<Entry>().First(f=>f.FullPath==remoteSub);
    remoteList.SelectedItem=subEntry;remoteList.Focus();System.Windows.Input.Keyboard.Focus(remoteList);
    var remoteEnter=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(w),Environment.TickCount,System.Windows.Input.Key.Enter){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
    remoteList.RaiseEvent(remoteEnter);
    var busyField=typeof(MainWindow).GetField("busy",flags)!;
    while((bool)busyField.GetValue(w)!)await Task.Delay(10);
    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    Check(remoteEnter.Handled&&remote.Text==remoteSub&&remoteList.SelectedIndex==0&&remoteList.SelectedItem is Entry {Name:"a-first.4gl"}&&System.Windows.Input.Keyboard.FocusedElement is DataGridCell {DataContext:Entry {Name:"a-first.4gl"}},"選取遠端資料夾按 Enter 進入該資料夾並將焦點定在第一個項目");
    remote.Text="/";await (Task)typeof(MainWindow).GetMethod("LoadRemote",flags)!.Invoke(w,null)!;
   }
   finally
   {
    if(c.Exists(remoteNested))c.DeleteFile(remoteNested);
    if(c.Exists(remoteSecond))c.DeleteFile(remoteSecond);
    if(c.Exists(remoteSub))c.DeleteDirectory(remoteSub);
   }
   await Transfer([new("link","/link",false,true,0,time)],true);Check(Last().Status.Contains("符號連結"),"符號連結不傳送");
   await Transfer([new("中文.4gl","/中文.4gl",false,false,0,time)],true);Check(Last().Status.Contains("ASCII"),"中文檔名略過");
   local.Text=folder;var large=Path.Combine(folder,"cancel.bin");using(var stream=File.Create(large))stream.SetLength(32*1024*1024);
   var cancelTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(5)};cancelTimer.Tick+=(_,_)=>{if(Last().Status=="傳輸中"){(typeof(MainWindow).GetField("cancellation",flags)!.GetValue(w) as CancellationTokenSource)?.Cancel();}};cancelTimer.Start();
   try{await Transfer([new("cancel.bin",large,false,false,new FileInfo(large).Length,File.GetLastWriteTimeUtc(large))],true);}finally{cancelTimer.Stop();}
   Check(Last().Status=="已取消"&&!c.Exists("/cancel.bin")&&!c.ListDirectory("/").Any(f=>f.Name.EndsWith(".part")),"取消上傳不留下正式檔或暫存檔");
   Console.WriteLine($"共 {count} 項 SFTP 整合檢查通過。");
  }
  finally{if(c.IsConnected&&c.Exists(remoteName))c.DeleteFile(remoteName);c.Dispose();typeof(MainWindow).GetField("client",flags)!.SetValue(w,null);foreach(var file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))File.Delete(file);foreach(var dir in Directory.GetDirectories(folder))Directory.Delete(dir);Directory.Delete(folder);}
 }
}





