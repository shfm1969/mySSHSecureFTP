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
  Check(new Entry("demo.4gl","/demo.4gl",false,false,0,DateTime.UtcNow).Kind==".4gl"&&new Entry("README","/README",false,false,0,DateTime.UtcNow).Kind=="檔案"&&new Entry("folder.txt","/folder.txt",true,false,0,DateTime.UtcNow).Kind=="資料夾","類型顯示副檔名，無副檔名及資料夾保留文字標示");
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
  var retentionRoot=Path.Combine(AppContext.BaseDirectory,"retention-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(retentionRoot);
  string[] retentionNames=["2026-10-19.jsonl","2026-10-20.jsonl","2026-10-29.jsonl","2026-10-30.jsonl","notes.jsonl","2026-10-01.txt"];
  try
  {
   foreach(var name in retentionNames)File.WriteAllText(Path.Combine(retentionRoot,name),"test");
   Store.CleanupLogs(retentionRoot,new DateTime(2026,10,29));
   Check(!File.Exists(Path.Combine(retentionRoot,"2026-10-19.jsonl"))&&File.Exists(Path.Combine(retentionRoot,"2026-10-20.jsonl"))&&File.Exists(Path.Combine(retentionRoot,"2026-10-29.jsonl")),"操作紀錄保留今天及前九天，刪除更早紀錄");
   Check(File.Exists(Path.Combine(retentionRoot,"2026-10-30.jsonl"))&&File.Exists(Path.Combine(retentionRoot,"notes.jsonl"))&&File.Exists(Path.Combine(retentionRoot,"2026-10-01.txt")),"紀錄清理不刪除未來日期及其他格式檔案");
  }
  finally{foreach(var name in retentionNames)File.Delete(Path.Combine(retentionRoot,name));Directory.Delete(retentionRoot);}
  var source=new DateTime(2026,10,23,1,2,3,DateTimeKind.Utc).AddTicks(7654321);
  Check(Store.Seconds(source)==new DateTime(2026,10,23,1,2,3,DateTimeKind.Utc),"UTC 修改時間截斷到秒");
  Check(Store.Seconds(source.ToLocalTime())==Store.Seconds(source),"本機時區轉換保留同一時間點");
  Check(Store.Supported("/u1/toptest/czz/4gl/p_zx.4gl")&&!Store.Supported("/u1/中文/a.4gl"),"ASCII 路徑限制");
  var folder=Path.Combine(AppContext.BaseDirectory,"myssh-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  var dest=Path.Combine(folder,"dest.txt");var temp=Path.Combine(folder,"temp.part");
  try{File.WriteAllText(dest,"original");File.WriteAllText(temp,"updated");File.SetLastWriteTimeUtc(temp,Store.Seconds(source));File.Replace(temp,dest,null);Check(File.ReadAllText(dest)=="updated"&&Store.Seconds(File.GetLastWriteTimeUtc(dest))==Store.Seconds(source),"Windows 覆蓋後保留來源修改時間");}finally{foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}
  var copyRoot=Path.Combine(AppContext.BaseDirectory,"copy-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(copyRoot);
  var copySource=Path.Combine(copyRoot,"source.txt");var copyTarget=Path.Combine(copyRoot,"目的資料夾");Directory.CreateDirectory(copyTarget);var copied=Path.Combine(copyTarget,"source.txt");
  try
  {
   File.WriteAllText(copySource,"original");File.SetLastWriteTimeUtc(copySource,Store.Seconds(source));
   LocalFileCopy.Copy(copySource,copied,false);
   Check(File.ReadAllText(copySource)=="original"&&File.ReadAllText(copied)=="original"&&File.GetLastWriteTimeUtc(copied)==File.GetLastWriteTimeUtc(copySource),"本機複製保留來源與修改時間，支援中文目的資料夾");
   File.WriteAllText(copySource,"updated");bool rejected=false;try{LocalFileCopy.Copy(copySource,copied,false);}catch(IOException){rejected=true;}
   Check(rejected&&File.ReadAllText(copied)=="original"&&Directory.GetFiles(copyTarget).Length==1,"未允許覆蓋時保護同名檔並清除暫存");
   LocalFileCopy.Copy(copySource,copied,true);LocalFileCopy.Copy(copySource,copySource,true);
   Check(File.ReadAllText(copied)=="updated"&&File.ReadAllText(copySource)=="updated"&&Directory.GetFiles(copyTarget).Length==1,"允許覆蓋可換入新內容，複製到自身不破壞來源");
  }
  finally{File.Delete(copied);File.Delete(copySource);Directory.Delete(copyTarget);Directory.Delete(copyRoot);}
  var testSettings=Path.Combine(AppContext.BaseDirectory,"settings.json");if(File.Exists(testSettings))File.Delete(testSettings);
  var app=new App();app.InitializeComponent();var window=new MainWindow();window.Show();window.UpdateLayout();
  Check(window.FindName("LocalFiles") is DataGrid {Items.Count:>0},"本機檔案清單載入");
  Check(window.FindName("RemoteFiles") is DataGrid&&window.FindName("Transfers") is DataGrid,"遠端與傳輸清單建立");
  Check(((DataGrid)window.FindName("LocalFiles")).GridLinesVisibility==DataGridGridLinesVisibility.None&&((DataGrid)window.FindName("RemoteFiles")).GridLinesVisibility==DataGridGridLinesVisibility.None,"兩側檔案清單移除格線");
  Check(ShellIcons.Get("sample.txt",false)!=null&&ShellIcons.Get("folder",true)!=null&&ShellIcons.Get("sample.unknown-extension-test",false)!=null,"Windows 關聯圖示與資料夾及未知副檔名圖示可讀取");
  Check(window.ActualWidth>=980&&window.ActualHeight>=600,"視窗配置完成");
  var sampleHost=new HostProfile{Name="測試主機",Host="10.0.0.8",Port=22,User="tiptop"};
  var sameHost=new HostProfile{Name="10.0.0.8",Host="10.0.0.8",Port=2222,User="oper"};
  Check(Dialogs.PasswordPrompt(sampleHost)=="主機：測試主機 (10.0.0.8)\n帳號：tiptop"&&Dialogs.PasswordPrompt(sameHost)=="主機：10.0.0.8:2222\n帳號：oper","密碼提示文字顯示主機名稱、位址、非預設連接埠及帳號");
  var (pwdWindow,pwdBox)=Dialogs.CreatePasswordDialog(window,sampleHost);
  var pwdPanel=(StackPanel)pwdWindow.Content;
  Check(pwdPanel.Children.OfType<TextBlock>().Any(t=>t.Text.Contains("測試主機 (10.0.0.8)")&&t.Text.Contains("tiptop"))&&ReferenceEquals(pwdPanel.Children.OfType<PasswordBox>().Single(),pwdBox),"密碼輸入視窗顯示主機與帳號並包含密碼欄位");
  pwdWindow.Close();
  window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);window.UpdateLayout();
  var bookmarkFolder=Path.Combine(AppContext.BaseDirectory,"path-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(bookmarkFolder);var child=Path.Combine(bookmarkFolder,"child");Directory.CreateDirectory(child);var emptyChild=Path.Combine(child,"00-empty");Directory.CreateDirectory(emptyChild);var childFile=Path.Combine(child,"inside.txt");File.WriteAllText(childFile,"inside");File.WriteAllText(Path.Combine(bookmarkFolder,"marker.txt"),"test");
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
   File.Move(Path.Combine(bookmarkFolder,"renamed.txt"),Path.Combine(bookmarkFolder,"marker.txt"));   var refreshFile=Path.Combine(bookmarkFolder,"F5-test.txt");File.WriteAllText(refreshFile,"refresh");
   System.Windows.Input.KeyEventArgs F5()=>new(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),Environment.TickCount,System.Windows.Input.Key.F5){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
   path.Focus();var outsideF5=F5();path.RaiseEvent(outsideF5);Settle();
   Check(!outsideF5.Handled&&!localGrid.Items.OfType<Entry>().Any(f=>f.Name=="F5-test.txt"),"焦點在路徑輸入欄時 F5 不觸發清單更新");
   localGrid.Focus();var insideF5=F5();localGrid.RaiseEvent(insideF5);Settle();
   Check(insideF5.Handled&&localGrid.Items.OfType<Entry>().Any(f=>f.Name=="F5-test.txt"),"焦點在本機清單時 F5 重新載入檔案");
   System.Windows.Input.KeyEventArgs EnterKey()=>new(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),Environment.TickCount,System.Windows.Input.Key.Enter){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
   var fileEntry=localGrid.Items.OfType<Entry>().First(f=>f.Name=="marker.txt");localGrid.SelectedItem=fileEntry;localGrid.Focus();
   var fileEnter=EnterKey();localGrid.RaiseEvent(fileEnter);Settle();
   Check(fileEnter.Handled&&path.Text==bookmarkFolder&&ReferenceEquals(localGrid.SelectedItem,fileEntry),"選取檔案按 Enter 不切換目錄且不移動選取列");
   var folderEntry=localGrid.Items.OfType<Entry>().First(f=>f.Name=="child");localGrid.SelectedItem=folderEntry;localGrid.Focus();
   var folderEnter=EnterKey();localGrid.RaiseEvent(folderEnter);Settle();
   Check(folderEnter.Handled&&path.Text==child&&localGrid.SelectedIndex==0&&localGrid.SelectedItem is Entry {Name:"00-empty"}&&System.Windows.Input.Keyboard.FocusedElement is DataGridCell {DataContext:Entry {Name:"00-empty"}},"選取本機資料夾按 Enter 進入該資料夾並將焦點定在第一個項目");
   var emptyEnter=EnterKey();localGrid.RaiseEvent(emptyEnter);Settle();
   Check(emptyEnter.Handled&&path.Text==emptyChild&&localGrid.Items.Count==0&&localGrid.SelectedItem==null&&localGrid.IsKeyboardFocusWithin,"第一個項目為子資料夾時可直接再按 Enter 進入空資料夾並保留焦點");
   typeof(MainWindow).GetMethod("LocalUp",flags)!.Invoke(window,[window,new RoutedEventArgs()]);Settle();
   typeof(MainWindow).GetMethod("LocalUp",flags)!.Invoke(window,[window,new RoutedEventArgs()]);Settle();
   var dragEntries=localGrid.Items.OfType<Entry>().ToArray();var dragFiles=dragEntries.Where(f=>!f.IsDirectory).ToArray();
   var localData=MainWindow.BuildFileDragData(dragEntries,false);
   Check((localData.GetData("LocalEntries") as Entry[])?.Length==2&&localData.GetFileDropList().Count==2&&localData.GetFileDropList().Contains(refreshFile),"本機多檔拖曳同時提供內部傳輸及 Windows 標準檔案路徑");
   var remoteData=MainWindow.BuildFileDragData(dragEntries,true);
   Check((remoteData.GetData("RemoteEntries") as Entry[])?.Length==2&&!remoteData.GetDataPresent(DataFormats.FileDrop),"遠端多檔拖曳保留全部檔案且不冒充本機路徑");
   localGrid.SelectedItems.Clear();foreach(var file in dragFiles)localGrid.SelectedItems.Add(file);localGrid.ScrollIntoView(dragFiles[0]);Settle();
   var selectedRow=(DataGridRow)localGrid.ItemContainerGenerator.ContainerFromItem(dragFiles[0]);
   var mouseDown=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent};mouseDown.Source=selectedRow;typeof(MainWindow).GetMethod("DragStart",flags)!.Invoke(window,[localGrid,mouseDown]);
   Check(mouseDown.Handled&&localGrid.SelectedItems.Count==2&&((Entry[])typeof(MainWindow).GetField("dragSelection",flags)!.GetValue(window)!).Length==2,"按住已多選的檔案時保留完整拖曳選取");
   typeof(MainWindow).GetMethod("DragEnd",flags)!.Invoke(window,[localGrid,new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left)]);
   File.Delete(refreshFile);
   foreach(var list in new[]{localGrid,(DataGrid)window.FindName("RemoteFiles")})
   {
    if(list!=localGrid)list.ItemsSource=new[]{new Entry("alpha.4gl","/alpha.4gl",false,false,1,DateTime.UtcNow),new Entry("alpine.4gl","/alpine.4gl",false,false,1,DateTime.UtcNow)};
    var prefix=list==localGrid?"ch":"al";
    typeof(MainWindow).GetMethod("SelectName",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,[list,prefix,false]);
    Check(list.SelectedItem is Entry found&&found.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase),list==localGrid?"本機清單依檔名字首定位":"遠端清單依檔名字首定位");
    if(list!=localGrid){typeof(MainWindow).GetMethod("SelectName",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,[list,"al",true]);Check(((Entry)list.SelectedItem).Name=="alpine.4gl","重複字首可循環定位下一個符合項目");}
   }
  }
  finally{if(File.Exists(Path.Combine(bookmarkFolder,"F5-test.txt")))File.Delete(Path.Combine(bookmarkFolder,"F5-test.txt"));if(File.Exists(Path.Combine(bookmarkFolder,"marker.txt")))File.Delete(Path.Combine(bookmarkFolder,"marker.txt"));if(File.Exists(childFile))File.Delete(childFile);if(Directory.Exists(emptyChild))Directory.Delete(emptyChild);if(Directory.Exists(child))Directory.Delete(child);if(Directory.Exists(bookmarkFolder))Directory.Delete(bookmarkFolder);}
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
   Check(((Entry)sortingGrid.Items[0]).Size==100&&sizeColumn.SortDirection==System.ComponentModel.ListSortDirection.Descending,"切換不同路徑保留大小降冪排序");   var filenames=new[]{"saxmt600_sub.4gl","saxmt600_multicary.4gl","saxmt600.4gl"};
   sortingGrid.ItemsSource=filenames.Select(n=>new Entry(n,"/"+n,false,false,1,DateTime.UtcNow)).Prepend(new Entry("zzz-folder","/zzz-folder",true,false,0,DateTime.UtcNow)).ToArray();
   apply.Invoke(window,[sortingGrid,"/punctuation"]);
   ((ComboBox)window.FindName(sortingGrid.Name=="LocalFiles"?"LocalPath":"RemotePath")).Text="/punctuation";
   click.Invoke(window,[sortingGrid,new DataGridSortingEventArgs(sortingGrid.Columns.First(c=>c.SortMemberPath=="Name"))]);
   Check(sortingGrid.Items.OfType<Entry>().Select(f=>f.Name).SequenceEqual(new[]{"zzz-folder","saxmt600.4gl","saxmt600_multicary.4gl","saxmt600_sub.4gl"}),"名稱升冪：原檔排在底線版本前，資料夾仍置頂");
   click.Invoke(window,[sortingGrid,new DataGridSortingEventArgs(sortingGrid.Columns.First(c=>c.SortMemberPath=="Name"))]);
   Check(sortingGrid.Items.OfType<Entry>().Select(f=>f.Name).SequenceEqual(new[]{"zzz-folder","saxmt600_sub.4gl","saxmt600_multicary.4gl","saxmt600.4gl"}),"名稱降冪反轉檔案順序，資料夾仍置頂");
  }
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(window);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var output=File.Create(Path.Combine(AppContext.BaseDirectory,"preview.png")))encoder.Save(output);
  window.Close();app.Shutdown();Console.WriteLine($"共 {checks} 項通過。");return 0;
 }
}























