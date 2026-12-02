using System.Collections.ObjectModel;
using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Renci.SshNet;
namespace MySshSecureFtp;
public partial class MainWindow : Window
{
 Settings settings;
 Dictionary<string,string> fingerprints;
 SftpClient? client;
 HostProfile? activeHost;
 string? remoteLogicalPath;
 bool busy;
 CancellationTokenSource? cancellation;
 Point dragPoint;
 readonly ObservableCollection<TransferRow> rows=[];
 public MainWindow()
 {
  InitializeComponent();
  var version=typeof(MainWindow).Assembly.GetName().Version;
  Title=$"mySSHSecureFTP v{version?.ToString(3)??"未知版本"} — 安全檔案傳輸";
  try{settings=Store.Read<Settings>("settings.json");fingerprints=Store.Read<Dictionary<string,string>>("known_hosts.json");}
  catch(Exception ex){MessageBox.Show("設定無法讀取，請先修復設定檔："+ex.Message);Application.Current.Shutdown();settings=new();fingerprints=[];return;}
  if(settings.KeepAliveMinutes<0||settings.KeepAliveMinutes>1440)settings.KeepAliveMinutes=10;
  KeepAliveMinutes.Text=settings.KeepAliveMinutes.ToString();
  Hosts.ItemsSource=settings.Hosts;Hosts.SelectedIndex=0;Transfers.ItemsSource=rows;
  LocalPath.Text=settings.DefaultPath(false) is string startupPath&&Directory.Exists(startupPath)?startupPath:Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);RemotePath.Text="/";UpdateBookmarks();LoadLocal();
 }
 void Save()=>Store.Save("settings.json",settings);
 void UpdateBookmarks(){var l=LocalPath.Text;var r=RemotePath.Text;LocalPath.ItemsSource=null;RemotePath.ItemsSource=null;LocalPath.ItemsSource=settings.LocalBookmarks;RemotePath.ItemsSource=settings.RemoteBookmarks;LocalPath.Text=l;RemotePath.Text=r;}
 void Error(Exception ex){Status.Text=ex.Message;MessageBox.Show(this,ex.Message,"操作未完成",MessageBoxButton.OK,MessageBoxImage.Warning);}
 async Task Run(Func<Task> action)
 {
  if(busy)return;
  busy=true;
  var previousCursor=Mouse.OverrideCursor;
  var localEnabled=LocalPath.IsEnabled;
  var remoteEnabled=RemotePath.IsEnabled;
  Exception? failure=null;
  LocalPath.IsEnabled=false;
  RemotePath.IsEnabled=false;
  Mouse.OverrideCursor=Cursors.Wait;
  try
  {
   // 先讓畫面套用停用狀態與等待游標，再開始讀取目錄。
   await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
   await action();
  }
  catch(Exception ex)
  {
   failure=ex;
   try{Store.Log(new{Operation="操作失敗",Host=activeHost?.Host,Result=ex.Message});}catch{}
  }
  finally
  {
   LocalPath.IsEnabled=localEnabled;
   RemotePath.IsEnabled=remoteEnabled;
   Mouse.OverrideCursor=previousCursor;
   busy=false;
  }
  if(failure!=null)Error(failure);
 }
 void LoadLocal()
 {
  var dir=new DirectoryInfo(LocalPath.Text);var list=dir.EnumerateFileSystemInfos().Select(f=>new Entry(f.Name,f.FullName,(f.Attributes&FileAttributes.Directory)!=0,(f.Attributes&FileAttributes.ReparsePoint)!=0,f is FileInfo fi?fi.Length:0,f.LastWriteTimeUtc)).OrderByDescending(f=>f.IsDirectory).ThenBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToList();LocalFiles.ItemsSource=list;LocalPath.Text=dir.FullName;ApplyFileListSort(LocalFiles,dir.FullName);
 }
 async Task LoadRemote()
 {
  var c=RequireClient();var path=RemotePaths.Resolve(RemotePath.Text,remoteLogicalPath??c.WorkingDirectory);
  var result=await Task.Run(()=>{c.ChangeDirectory(path);return(c.WorkingDirectory,c.ListDirectory(".").Where(f=>f.Name!="."&&f.Name!="..").Select(f=>new Entry(f.Name,JoinRemote(path,f.Name),f.IsDirectory||(f.IsSymbolicLink&&c.GetAttributes(f.FullName).IsDirectory),f.IsSymbolicLink,f.Length,f.LastWriteTimeUtc){Attributes=LinuxAttributes.From(f.Attributes)}).OrderByDescending(f=>f.IsDirectory).ThenBy(f=>f.Name,StringComparer.Ordinal).ToList());});
  remoteLogicalPath=path;RemotePath.Text=path;RemoteFiles.ItemsSource=result.Item2;ApplyFileListSort(RemoteFiles,path);
 }
 SftpClient RequireClient()=>client is {IsConnected:true}?client:throw new InvalidOperationException("請先連線主機。");
 async void Connect(object s,RoutedEventArgs e){if(Hosts.SelectedItem is HostProfile p)await Run(()=>ConnectHost(p));else MessageBox.Show(this,"請先新增主機，或使用快速連線。");}
 async void QuickConnect(object s,RoutedEventArgs e){if(busy)return;var p=Dialogs.Profile(this);if(p!=null)await Run(()=>ConnectHost(p));}
 async Task ConnectHost(HostProfile p)
 {
  var password=Dialogs.Password(this,p);if(password==null)return;
  client?.Dispose();client=null;remoteLogicalPath=null;RemoteFiles.ItemsSource=null;activeHost=null;
  var candidate=SftpConnection.Create(p.Host,p.Port,p.User,password,settings.KeepAliveMinutes);password="";
  string? accepted=null;var key=$"{p.Host}:{p.Port}";
  candidate.HostKeyReceived+=(_,args)=>{var fp="SHA256:"+Convert.ToBase64String(SHA256.HashData(args.HostKey)).TrimEnd('=');args.CanTrust=Dispatcher.Invoke(()=>{if(fingerprints.TryGetValue(key,out var old)&&old==fp)return true;var text=fingerprints.ContainsKey(key)?$"警告：主機指紋已變更！\n原指紋：{fingerprints[key]}\n新指紋：{fp}\n請核對後才繼續。":$"首次連線 {key}\n主機指紋：{fp}\n是否信任此主機？";if(MessageBox.Show(this,text,"主機身分確認",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return false;accepted=fp;return true;});};
  Status.Text="連線中…";
  try{await Task.Run(candidate.Connect);if(accepted!=null){fingerprints[key]=accepted;Store.Save("known_hosts.json",fingerprints);}client=candidate;activeHost=p;RemotePath.Text=settings.DefaultPath(true)??candidate.WorkingDirectory;var defaultLocal=settings.DefaultPath(false);if(defaultLocal!=null&&Directory.Exists(defaultLocal)){LocalPath.Text=defaultLocal;LoadLocal();}await LoadRemote();Status.Text=$"已連線：{p.Name} ({p.Host})";Store.Log(new{Operation="連線",Host=p.Host,Result="成功"});}
  catch{candidate.Dispose();client=null;Status.Text="連線失敗";throw;}
 }
 void Disconnect(object s,RoutedEventArgs e){if(busy)return;client?.Dispose();client=null;remoteLogicalPath=null;activeHost=null;RemoteFiles.ItemsSource=null;Status.Text="已中斷連線";}
 void ManageHosts(object s,RoutedEventArgs e)
 {
  if(busy)return;var w=new Window{Owner=this,Title="主機管理",Width=580,Height=400,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new DockPanel{Margin=new Thickness(10)};var buttons=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(buttons,Dock.Bottom);p.Children.Add(buttons);var list=new ListBox{ItemsSource=settings.Hosts};p.Children.Add(list);
  void Refresh(){list.ItemsSource=null;list.ItemsSource=settings.Hosts;Hosts.ItemsSource=null;Hosts.ItemsSource=settings.Hosts;Save();}
  void Button(string text,Action action){var b=new Button{Content=text};b.Click+=(_,_)=>action();buttons.Children.Add(b);}
  Button("新增",()=>{var profile=Dialogs.Profile(w);if(profile!=null){settings.Hosts.Add(profile);Refresh();}});
  Button("修改",()=>{if(list.SelectedItem is HostProfile old){var profile=Dialogs.Profile(w,old);if(profile!=null){settings.Hosts[settings.Hosts.IndexOf(old)]=profile;Refresh();}}});
  Button("刪除",()=>{if(list.SelectedItem is HostProfile old&&MessageBox.Show(w,$"刪除設定 {old.Name}？","確認",MessageBoxButton.YesNo)==MessageBoxResult.Yes){settings.Hosts.Remove(old);Refresh();}});w.Content=p;w.ShowDialog();
 }
 void ManageBookmarks(bool remote)
 {
  if(busy)return;var data=remote?settings.RemoteBookmarks:settings.LocalBookmarks;var w=new Window{Owner=this,Title=remote?"共用遠端常用路徑":"共用本機常用路徑",Width=680,Height=400,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new DockPanel{Margin=new Thickness(10)};var buttons=new WrapPanel();DockPanel.SetDock(buttons,Dock.Bottom);p.Children.Add(buttons);var list=new ListBox{ItemsSource=data};p.Children.Add(list);
  void Refresh(){list.ItemsSource=null;list.ItemsSource=data;Save();UpdateBookmarks();}
  void AddButton(string text,Action action){var b=new Button{Content=text};b.Click+=(_,_)=>action();buttons.Children.Add(b);}
  Bookmark? Edit(Bookmark value){var name=Dialogs.Input(w,"路徑名稱",value.Name);if(name==null)return null;var path=Dialogs.Input(w,"路徑",value.Path);if(string.IsNullOrWhiteSpace(path))return null;if(remote&&!Store.Supported(path)){MessageBox.Show(w,"遠端路徑僅支援 ASCII 名稱。");return null;}return new(){Name=name,Path=path,IsDefault=value.IsDefault};}
  AddButton("新增目前路徑",()=>{var currentPath=remote?RemotePath.Text:LocalPath.Text;if(string.IsNullOrWhiteSpace(currentPath))return;var existing=data.FirstOrDefault(b=>string.Equals(b.Path,currentPath,remote?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase));if(existing!=null){list.SelectedItem=existing;list.ScrollIntoView(existing);return;}var item=new Bookmark{Name=currentPath,Path=currentPath};data.Add(item);Refresh();list.SelectedItem=item;list.ScrollIntoView(item);});
  AddButton("修改",()=>{if(list.SelectedItem is Bookmark old){var item=Edit(old);if(item!=null){data[data.IndexOf(old)]=item;Refresh();}}});
  AddButton("刪除",()=>{if(list.SelectedItem is Bookmark old){data.Remove(old);Refresh();}});
  void Move(int step){if(list.SelectedItem is Bookmark item){var i=data.IndexOf(item);var n=i+step;if(n>=0&&n<data.Count){data.RemoveAt(i);data.Insert(n,item);Refresh();list.SelectedItem=item;}}}
  AddButton("設為預設",()=>{if(list.SelectedItem is Bookmark selected){settings.SetDefault(remote,selected);Refresh();list.SelectedItem=selected;}});
  AddButton("取消預設",()=>{settings.SetDefault(remote,null);Refresh();});
  AddButton("上移",()=>Move(-1));AddButton("下移",()=>Move(1));w.Content=p;w.ShowDialog();
 }
 void LocalBookmarks(object s,RoutedEventArgs e)=>ManageBookmarks(false);
 void RemoteBookmarks(object s,RoutedEventArgs e)=>ManageBookmarks(true);
 async void BookmarkSelected(object s,SelectionChangedEventArgs e){if(!IsLoaded||busy||s is not ComboBox box||box.SelectedItem is not Bookmark b)return;box.Text=b.Path;await Run(async()=>{if(box==LocalPath)LoadLocal();else await LoadRemote();});}
 async void PathKeyDown(object s,KeyEventArgs e){if(e.Key!=Key.Enter)return;await Run(async()=>{if(s==LocalPath)LoadLocal();else await LoadRemote();});}
 async void RefreshLocal(object s,RoutedEventArgs e)=>await Run(()=>{LoadLocal();return Task.CompletedTask;});
 async void RefreshRemote(object s,RoutedEventArgs e)=>await Run(LoadRemote);
 async void LocalUp(object s,RoutedEventArgs e)=>await Run(()=>{LocalPath.Text=Directory.GetParent(LocalPath.Text)?.FullName??LocalPath.Text;LoadLocal();return Task.CompletedTask;});
 async void RemoteUp(object s,RoutedEventArgs e)=>await Run(async()=>{RemotePath.Text=ParentRemote(RemotePath.Text);await LoadRemote();});
 static string ParentRemote(string path){var index=path.TrimEnd('/').LastIndexOf('/');return index<=0?"/":path[..index];}
 async Task OpenLocalEntry(Entry item)
 {
  await Run(()=>
  {
   if(item.IsDirectory){LocalPath.Text=item.FullPath;LoadLocal();}
   else
   {
    if(!File.Exists(item.FullPath))throw new FileNotFoundException("檔案已不存在，請重新整理清單。",item.FullPath);
    Process.Start(new ProcessStartInfo(item.FullPath){UseShellExecute=true,Verb="open",WorkingDirectory=Path.GetDirectoryName(item.FullPath)??""});
    Store.Log(new{Operation="本機開啟",Path=item.FullPath,Result="已交由 Windows 預設程式開啟"});
   }
   return Task.CompletedTask;
  });
 }
 async void OpenLocal(object s,RoutedEventArgs e){if((LocalFiles.CurrentItem??LocalFiles.SelectedItem) is Entry item)await OpenLocalEntry(item);}
 async void LocalDoubleClick(object s,MouseButtonEventArgs e)
 {
  if(e.ChangedButton!=MouseButton.Left||e.OriginalSource is not DependencyObject source)return;
  if(ItemsControl.ContainerFromElement(LocalFiles,source) is DataGridRow {Item:Entry item}&&!item.IsRenaming){e.Handled=true;await OpenLocalEntry(item);}
 }
 void LocalRightClick(object s,MouseButtonEventArgs e)
 {
  if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(LocalFiles,source) is DataGridRow row)
  {
   if(!row.IsSelected)LocalFiles.SelectedItem=row.Item;
   LocalFiles.CurrentItem=row.Item;
  }
 }
 async void RemoteDoubleClick(object s,MouseButtonEventArgs e){if(RemoteFiles.SelectedItem is Entry {IsDirectory:true} f)await Run(async()=>{RemotePath.Text=f.FullPath;await LoadRemote();});}
 static string JoinRemote(string path,string name)=>path.TrimEnd('/')+"/"+name;
 bool ValidLocalName(string name,bool allowUnicode=false)
 {
  if(string.IsNullOrWhiteSpace(name)||name is "." or ".."||(!allowUnicode&&!Store.Supported(name))||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith('.')||name.EndsWith(' '))return false;
  var stem=name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
  return stem is not ("CON" or "PRN" or "AUX" or "NUL")&&!(stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&stem[3]>='1'&&stem[3]<='9');
 }
 void RenameLocal(object s,RoutedEventArgs e)
 {
  if(busy||(LocalFiles.CurrentItem??LocalFiles.SelectedItem) is not Entry item)return;
  BeginLocalRename(item);
 }
 async Task RenameLocalEntry(Entry item,string name)
 {
  if(name==item.Name)return;
  await Run(async()=>
  {
   if(!ValidLocalName(name))throw new IOException("請輸入有效的 Windows ASCII 檔案或資料夾名稱。");
   var destination=Path.Combine(Path.GetDirectoryName(item.FullPath)!,name);
   try
   {
    await Task.Run(()=>{if(item.IsDirectory)Directory.Move(item.FullPath,destination);else File.Move(item.FullPath,destination);});
    Store.Log(new{Operation="本機重新命名",Source=item.FullPath,Destination=destination,Result="完成"});
   }
   finally{LoadLocal();}
  });
 }
 async void DeleteLocal(object s,RoutedEventArgs e)
 {
  if(busy)return;
  var items=LocalFiles.SelectedItems.Cast<Entry>().ToArray();if(items.Length==0)return;
  await Run(async()=>
  {
   try
   {
    foreach(var item in items)
    {
     await Task.Run(()=>
     {
      // 交由 Windows Shell 處理回收；必要的系統提示仍會顯示。
      if(item.IsDirectory)Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(item.FullPath,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
      else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(item.FullPath,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
     });
     Store.Log(new{Operation="本機刪除",Path=item.FullPath,Result="已交由 Windows 資源回收筒處理"});
    }
   }
   finally{LoadLocal();}
  });
 }
 bool ValidName(string? name)=>!string.IsNullOrWhiteSpace(name)&&name!="."&&name!=".."&&name.IndexOfAny(['/', '\\','\0'])<0&&Store.Supported(name);
 async void CreateLocalDirectory(object s,RoutedEventArgs e)
 {
  if(busy)return;
  var name=Dialogs.Input(this,"新增本機資料夾");if(name==null)return;
  await Run(async()=>
  {
   if(!ValidLocalName(name,true))throw new IOException("請輸入有效的 Windows 資料夾名稱，可使用中文。");
   var parent=Path.GetFullPath(LocalPath.Text);
   if(!Directory.Exists(parent))throw new DirectoryNotFoundException("目前本機路徑已不存在，請先切換到有效路徑。");
   var path=Path.Combine(parent,name);
   if(Directory.Exists(path)||File.Exists(path))throw new IOException("已存在同名檔案或資料夾。");
   await Task.Run(()=>Directory.CreateDirectory(path));
   Store.Log(new{Operation="本機建立資料夾",Path=path,Result="完成"});
   LoadLocal();
   var created=LocalFiles.Items.OfType<Entry>().FirstOrDefault(f=>string.Equals(f.FullPath,path,StringComparison.OrdinalIgnoreCase));
   if(created!=null){LocalFiles.SelectedItem=created;LocalFiles.CurrentItem=created;LocalFiles.ScrollIntoView(created);}
  });
 }
 async void RenameRemote(object s,RoutedEventArgs e){if(busy||RemoteFiles.SelectedItem is not Entry item)return;var name=Dialogs.Input(this,"重新命名",item.Name);if(name==null)return;await Run(async()=>{if(!ValidName(name))throw new Exception("請輸入有效的 ASCII 名稱。");var c=RequireClient();var path=JoinRemote(RemotePath.Text,name);await Task.Run(()=>c.RenameFile(item.FullPath,path));Store.Log(new{Operation="重新命名",Host=activeHost?.Host,Source=item.FullPath,Destination=path});await LoadRemote();});}
 async void DeleteRemote(object s,RoutedEventArgs e){if(busy)return;var items=RemoteFiles.SelectedItems.Cast<Entry>().Where(f=>!f.IsDirectory).ToArray();if(items.Length==0)return;if(MessageBox.Show(this,"永久刪除下列遠端檔案？\n"+string.Join("\n",items.Select(f=>f.Name)),"刪除確認",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;await Run(async()=>{var c=RequireClient();foreach(var item in items){await Task.Run(()=>c.DeleteFile(item.FullPath));Store.Log(new{Operation="刪除",Host=activeHost?.Host,Path=item.FullPath});}await LoadRemote();});}
 void OpenLogs(object s,RoutedEventArgs e){var path=Path.Combine(Store.Root,"logs");Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
 void CancelTransfer(object s,RoutedEventArgs e)=>cancellation?.Cancel();
 void WindowClosing(object? s,CancelEventArgs e){if(busy){e.Cancel=true;MessageBox.Show(this,"請先取消傳輸並等待目前操作結束。");return;}client?.Dispose();}
 void LocalDrag(object s,MouseEventArgs e)=>StartDrag(LocalFiles,false,e);
 void RemoteDrag(object s,MouseEventArgs e)=>StartDrag(RemoteFiles,true,e);
 async void LocalDrop(object s,DragEventArgs e)
 {
  e.Handled=true;if(busy)return;
  if(e.Data.GetData("RemoteEntries") is Entry[] items)await Run(()=>Transfer(items,false));
  else if(e.Data.GetData("LocalEntries") is Entry[] local&&LocalDropFolder(e) is Entry folder)
   await Run(()=>CopyLocalFiles(local,folder.FullPath));
 }
 async void RemoteDrop(object s,DragEventArgs e){e.Handled=true;if(e.Data.GetData("LocalEntries") is Entry[] items)await Run(()=>Transfer(items,true));else if(e.Data.GetData(DataFormats.FileDrop) is string[] paths)await Run(()=>{var files=paths.Where(File.Exists).Select(p=>{var f=new FileInfo(p);return new Entry(f.Name,f.FullName,false,(f.Attributes&FileAttributes.ReparsePoint)!=0,f.Length,f.LastWriteTimeUtc);}).ToArray();return Transfer(files,true);});}
 async void Upload(object s,RoutedEventArgs e){var items=LocalFiles.SelectedItems.Cast<Entry>().ToArray();await Run(()=>Transfer(items,true));}
 async void Download(object s,RoutedEventArgs e){var items=RemoteFiles.SelectedItems.Cast<Entry>().ToArray();await Run(()=>Transfer(items,false));}
}















