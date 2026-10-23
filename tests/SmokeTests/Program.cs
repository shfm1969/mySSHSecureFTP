using System.IO;
using System.Windows;
using System.Windows.Controls;
using MySshSecureFtp;
class Program
{
 [STAThread] static int Main()
 {
  int checks=0;void Check(bool condition,string message){if(!condition)throw new Exception(message);checks++;Console.WriteLine("通過："+message);}
  Check(LinuxAttributes.Format('d',Convert.ToInt32("775",8))=="drwxrwxr-x","Linux 資料夾權限顯示");
  Check(LinuxAttributes.Format('-',Convert.ToInt32("640",8))=="-rw-r-----","Linux 檔案權限顯示");
  Check(LinuxAttributes.Format('l',Convert.ToInt32("777",8))=="lrwxrwxrwx","Linux 符號連結權限顯示");
  Check(LinuxAttributes.Format('-',Convert.ToInt32("6755",8))=="-rwsr-sr-x"&&LinuxAttributes.Format('-',Convert.ToInt32("6600",8))=="-rwS--S---","setuid 與 setgid 特殊權限顯示");
  Check(LinuxAttributes.Format('d',Convert.ToInt32("1777",8))=="drwxrwxrwt"&&LinuxAttributes.Format('d',Convert.ToInt32("1700",8))=="drwx-----T","sticky bit 特殊權限顯示");
  var shared=new Settings();var a=new Bookmark{Name="A",Path="C:\\A"};var b=new Bookmark{Name="B",Path="C:\\B"};var r=new Bookmark{Name="R",Path="/u1/test"};shared.LocalBookmarks.AddRange([a,b]);shared.RemoteBookmarks.Add(r);
  shared.SetDefault(false,a);shared.SetDefault(true,r);shared.SetDefault(false,b);
  Check(!a.IsDefault&&b.IsDefault&&r.IsDefault&&shared.DefaultPath(false)==b.Path&&shared.DefaultPath(true)==r.Path,"本機與遠端各保留一個共用預設路徑");
  var serialized=System.Text.Json.JsonSerializer.Serialize(shared);var restored=System.Text.Json.JsonSerializer.Deserialize<Settings>(serialized)!;
  Check(restored.DefaultPath(false)==b.Path&&restored.DefaultPath(true)==r.Path&&b.ToString().StartsWith("★ 預設"),"共用預設路徑可儲存還原並顯示預設標記");
  shared.SetDefault(false,null);shared.RemoteBookmarks.Remove(r);
  Check(shared.DefaultPath(false)==null&&shared.DefaultPath(true)==null&&!System.Text.Json.JsonSerializer.Serialize(new HostProfile()).Contains("LocalPath"),"取消或刪除預設生效且主機設定不再含路徑");
  void CommitScenario(bool rejectNew,bool rejectRecovery,bool rejectCleanup)
  {
   var remote=new Dictionary<string,string>{{"/dest","original"},{"/temp","updated"}};string? recovery=null;
   void Rename(string from,string to,bool posix)
   {
    if(posix)throw new Renci.SshNet.Common.SshException("Extension method posix-rename@openssh.com currently not supported by the server.");
    if(to.EndsWith(".rollback"))recovery=to;
    if(rejectNew&&from=="/temp")throw new IOException("模擬換檔失敗");
    if(rejectRecovery&&from.EndsWith(".rollback"))throw new IOException("模擬還原失敗");
    if(remote.ContainsKey(to))throw new IOException("同名檔案已存在");
    remote[to]=remote[from];remote.Remove(from);
   }
   try
   {
    var warning=RemoteCommit.Commit(Rename,p=>{if(rejectCleanup)throw new IOException("模擬清理失敗");remote.Remove(p);},remote.ContainsKey,"/temp","/dest",true,()=>{if(remote["/dest"]!="updated")throw new IOException("內容驗證失敗");});
    Check(!rejectNew&&remote["/dest"]=="updated"&&(rejectCleanup?warning!=null&&remote[recovery!]=="original":warning==null&&!remote.ContainsKey(recovery!)),rejectCleanup?"覆蓋成功但清理失敗時保留原檔並回報位置":"不支援原子覆蓋時可完成換檔並清理暫存原檔");
   }
   catch(IOException ex) when(rejectNew)
   {
    Check(rejectRecovery?remote[recovery!]=="original"&&ex.Message.Contains(recovery!):remote["/dest"]=="original"&&!remote.ContainsKey(recovery!),rejectRecovery?"還原失敗時保留原檔並回報復原位置":"換檔失敗時自動恢復原目的檔");
   }
  }
  CommitScenario(false,false,false);CommitScenario(true,false,false);CommitScenario(true,true,false);CommitScenario(false,false,true);
  Check(RemotePaths.Resolve("/u1/out","/repout")=="/u1/out","遠端絕對路徑保留使用者的連結名稱");
  Check(RemotePaths.Resolve("sub/../reports","/u1/out")=="/u1/out/reports"&&RemotePaths.Resolve("..","/u1/out")=="/u1","遠端相對路徑與上一層沿用邏輯路徑");
  var source=new DateTime(2026,10,23,1,2,3,DateTimeKind.Utc).AddTicks(7654321);
  Check(Store.Seconds(source)==new DateTime(2026,10,23,1,2,3,DateTimeKind.Utc),"UTC 修改時間截斷到秒");
  Check(Store.Seconds(source.ToLocalTime())==Store.Seconds(source),"本機時區轉換保留同一時間點");
  Check(Store.Supported("/u1/toptest/czz/4gl/p_zx.4gl")&&!Store.Supported("/u1/中文/a.4gl"),"ASCII 路徑限制");
  var folder=Path.Combine(AppContext.BaseDirectory,"myssh-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  var dest=Path.Combine(folder,"dest.txt");var temp=Path.Combine(folder,"temp.part");
  try{File.WriteAllText(dest,"original");File.WriteAllText(temp,"updated");File.SetLastWriteTimeUtc(temp,Store.Seconds(source));File.Replace(temp,dest,null);Check(File.ReadAllText(dest)=="updated"&&Store.Seconds(File.GetLastWriteTimeUtc(dest))==Store.Seconds(source),"Windows 覆蓋後保留來源修改時間");}finally{foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}
  var testSettings=Path.Combine(AppContext.BaseDirectory,"settings.json");if(File.Exists(testSettings))File.Delete(testSettings);
  var app=new App();app.InitializeComponent();var window=new MainWindow();window.Show();window.UpdateLayout();
  Check(window.FindName("LocalFiles") is DataGrid {Items.Count:>0},"本機檔案清單載入");
  Check(window.FindName("RemoteFiles") is DataGrid&&window.FindName("Transfers") is DataGrid,"遠端與傳輸清單建立");
  Check(((DataGrid)window.FindName("LocalFiles")).GridLinesVisibility==DataGridGridLinesVisibility.None&&((DataGrid)window.FindName("RemoteFiles")).GridLinesVisibility==DataGridGridLinesVisibility.None,"兩側檔案清單移除格線");
  Check(ShellIcons.Get("sample.txt",false)!=null&&ShellIcons.Get("folder",true)!=null&&ShellIcons.Get("sample.unknown-extension-test",false)!=null,"Windows 關聯圖示與資料夾及未知副檔名圖示可讀取");
  Check(window.ActualWidth>=980&&window.ActualHeight>=600,"視窗配置完成");
  window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);window.UpdateLayout();
  var bookmarkFolder=Path.Combine(AppContext.BaseDirectory,"path-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(bookmarkFolder);var child=Path.Combine(bookmarkFolder,"child");Directory.CreateDirectory(child);File.WriteAllText(Path.Combine(bookmarkFolder,"marker.txt"),"test");
  try
  {
   const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   var settings=(Settings)typeof(MainWindow).GetField("settings",flags)!.GetValue(window)!;
   settings.LocalBookmarks.Add(new Bookmark{Name="測試常用路徑",Path=bookmarkFolder});
   typeof(MainWindow).GetMethod("UpdateBookmarks",flags)!.Invoke(window,null);
   var path=(ComboBox)window.FindName("LocalPath");path.SelectedIndex=0;
   void Settle(){window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);window.UpdateLayout();}
   Settle();
   Check(path.Text==bookmarkFolder,"選取常用路徑後，路徑欄保留實際路徑");
   Check(((DataGrid)window.FindName("LocalFiles")).Items.Cast<Entry>().Any(f=>f.Name=="marker.txt"),"常用路徑與檔案清單一致");
   path.Text=child;typeof(MainWindow).GetMethod("LoadLocal",flags)!.Invoke(window,null);Settle();
   Check(path.Text==child,"從常用路徑切換至子目錄後，路徑欄保持正確");
   typeof(MainWindow).GetMethod("LocalUp",flags)!.Invoke(window,[window,new RoutedEventArgs()]);Settle();
   Check(path.Text==bookmarkFolder,"上一層後，路徑欄保持正確");
   typeof(MainWindow).GetMethod("UpdateBookmarks",flags)!.Invoke(window,null);Settle();
   Check(path.Text==bookmarkFolder,"更新常用路徑清單後不清空目前路徑");
   var localGrid=(DataGrid)window.FindName("LocalFiles");var entry=localGrid.Items.Cast<Entry>().First(f=>f.Name=="marker.txt");
   typeof(MainWindow).GetMethod("BeginLocalRename",flags)!.Invoke(window,[entry]);Settle();
   IEnumerable<DependencyObject> Descendants(DependencyObject parent){for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++){var childNode=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);yield return childNode;foreach(var node in Descendants(childNode))yield return node;}}
   var editor=Descendants(localGrid).OfType<TextBox>().First(b=>b.IsVisible&&ReferenceEquals(b.DataContext,entry));
   Check(editor.IsKeyboardFocused&&entry.IsRenaming,"本機清單內啟用重新命名並取得輸入焦點");
   editor.Text="renamed.txt";
   var renameTask=(Task)typeof(MainWindow).GetMethod("CommitLocalRename",flags)!.Invoke(window,[editor])!;
   var renameFrame=new System.Windows.Threading.DispatcherFrame();renameTask.ContinueWith(_=>window.Dispatcher.BeginInvoke(()=>renameFrame.Continue=false));System.Windows.Threading.Dispatcher.PushFrame(renameFrame);renameTask.GetAwaiter().GetResult();
   Check(File.Exists(Path.Combine(bookmarkFolder,"renamed.txt"))&&!File.Exists(Path.Combine(bookmarkFolder,"marker.txt"))&&File.ReadAllText(Path.Combine(bookmarkFolder,"renamed.txt"))=="test","清單內改名實際更新檔名並保留內容");
   File.Move(Path.Combine(bookmarkFolder,"renamed.txt"),Path.Combine(bookmarkFolder,"marker.txt"));
   foreach(var list in new[]{localGrid,(DataGrid)window.FindName("RemoteFiles")})
   {
    if(list!=localGrid)list.ItemsSource=new[]{new Entry("alpha.4gl","/alpha.4gl",false,false,1,DateTime.UtcNow),new Entry("alpine.4gl","/alpine.4gl",false,false,1,DateTime.UtcNow)};
    var prefix=list==localGrid?"ch":"al";
    typeof(MainWindow).GetMethod("SelectName",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,[list,prefix,false]);
    Check(list.SelectedItem is Entry found&&found.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase),list==localGrid?"本機清單依檔名字首定位":"遠端清單依檔名字首定位");
    if(list!=localGrid){typeof(MainWindow).GetMethod("SelectName",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,[list,"al",true]);Check(((Entry)list.SelectedItem).Name=="alpine.4gl","重複字首可循環定位下一個符合項目");}
   }
  }
  finally{File.Delete(Path.Combine(bookmarkFolder,"marker.txt"));Directory.Delete(child);Directory.Delete(bookmarkFolder);}
  const System.Reflection.BindingFlags runFlags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  var completion=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
  var originalCursor=System.Windows.Input.Mouse.OverrideCursor;
  var operation=(Task)typeof(MainWindow).GetMethod("Run",runFlags)!.Invoke(window,[new Func<Task>(()=>completion.Task)])!;
  Check(!((ComboBox)window.FindName("LocalPath")).IsEnabled&&!((ComboBox)window.FindName("RemotePath")).IsEnabled,"清單更新期間禁止修改兩側路徑");
  Check(System.Windows.Input.Mouse.OverrideCursor==System.Windows.Input.Cursors.Wait,"清單更新期間顯示等待游標");
  completion.SetResult();
  var frame=new System.Windows.Threading.DispatcherFrame();
  operation.ContinueWith(_=>window.Dispatcher.BeginInvoke(()=>frame.Continue=false));
  System.Windows.Threading.Dispatcher.PushFrame(frame);operation.GetAwaiter().GetResult();
  Check(((ComboBox)window.FindName("LocalPath")).IsEnabled&&((ComboBox)window.FindName("RemotePath")).IsEnabled,"清單更新完成後恢復路徑輸入");
  Check(System.Windows.Input.Mouse.OverrideCursor==originalCursor,"清單更新完成後恢復原游標");
  foreach(var sortingGrid in new[]{(DataGrid)window.FindName("LocalFiles"),(DataGrid)window.FindName("RemoteFiles")})
  {
   var samples=new[]{new Entry("alpha.txt","/alpha.txt",false,false,100,DateTime.UtcNow),new Entry("zeta.txt","/zeta.txt",false,false,2,DateTime.UtcNow)};
   sortingGrid.ItemsSource=samples;
   var apply=typeof(MainWindow).GetMethod("ApplyFileListSort",runFlags)!;apply.Invoke(window,[sortingGrid,"/sort-a"]);
   ((ComboBox)window.FindName(sortingGrid.Name=="LocalFiles"?"LocalPath":"RemotePath")).Text="/sort-a";
   var sizeColumn=sortingGrid.Columns.First(c=>c.SortMemberPath=="Size");
   var click=typeof(MainWindow).GetMethod("FileListSorting",runFlags)!;
   click.Invoke(window,[sortingGrid,new DataGridSortingEventArgs(sizeColumn)]);
   Check(((Entry)sortingGrid.Items[0]).Size==2,"檔案大小依數值而非文字排序");
   click.Invoke(window,[sortingGrid,new DataGridSortingEventArgs(sizeColumn)]);
   sortingGrid.ItemsSource=samples.ToArray();apply.Invoke(window,[sortingGrid,"/sort-a"]);
   Check(((Entry)sortingGrid.Items[0]).Size==100&&sizeColumn.SortDirection==System.ComponentModel.ListSortDirection.Descending,"同一路徑更新清單保留使用者排序方向");
   apply.Invoke(window,[sortingGrid,"/sort-b"]);
   Check(((Entry)sortingGrid.Items[0]).Name=="alpha.txt"&&sortingGrid.Columns.First(c=>c.SortMemberPath=="Name").SortDirection==System.ComponentModel.ListSortDirection.Ascending,"切換不同路徑自動以名稱升冪排序");
  }
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(window);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var output=File.Create(Path.Combine(AppContext.BaseDirectory,"preview.png")))encoder.Save(output);
  window.Close();app.Shutdown();Console.WriteLine($"共 {checks} 項通過。");return 0;
 }
}



















