using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace MySshSecureFtp;
public partial class MainWindow
{
 void FileSelectionChanged(object sender,SelectionChangedEventArgs e)
 {
  if(sender is not DataGrid grid)return;
  var count=grid.SelectedItems.OfType<Entry>().Count(f=>!f.IsDirectory);
  if(grid==LocalFiles)LocalSelectionCount.Text=$"本機已選取：{count} 個檔案";
  else if(grid==RemoteFiles)RemoteSelectionCount.Text=$"遠端已選取：{count} 個檔案";
 }
 readonly Dictionary<DataGrid,(string Prefix,DateTime Last)> nameSearch=[];
 void BeginLocalRename(Entry item)
 {
  if(busy)return;
  foreach(var other in LocalFiles.Items.Cast<Entry>())other.IsRenaming=false;
  LocalFiles.SelectedItem=item;LocalFiles.CurrentItem=item;LocalFiles.ScrollIntoView(item);
  item.DraftName=item.Name;item.IsRenaming=true;
 }
 void RenameEditorVisible(object s,DependencyPropertyChangedEventArgs e)
 {
  if(s is TextBox box&&box.IsVisible)
   Dispatcher.BeginInvoke(()=>{if(box.IsVisible){box.Focus();var dot=box.Text.LastIndexOf('.');box.Select(0,box.DataContext is Entry {IsDirectory:false}&&dot>0?dot:box.Text.Length);}});
 }
 async Task CommitLocalRename(TextBox box)
 {
  if(box.DataContext is not Entry {IsRenaming:true} item)return;
  var name=box.Text;item.IsRenaming=false;
  await RenameLocalEntry(item,name);
  await Dispatcher.InvokeAsync(()=>LocalFiles.Focus());
 }
 async void RenameEditorKeyDown(object s,KeyEventArgs e)
 {
  if(s is not TextBox box)return;
  if(e.Key==Key.Escape&&box.DataContext is Entry item){e.Handled=true;item.IsRenaming=false;LocalFiles.Focus();}
  else if(e.Key==Key.Enter){e.Handled=true;await CommitLocalRename(box);}
 }
 async void RenameEditorLostFocus(object s,KeyboardFocusChangedEventArgs e){if(s is TextBox box)await CommitLocalRename(box);}
 static DataGridCell? FirstCell(DependencyObject parent)
 {
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
  {
   var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
   if(child is DataGridCell cell)return cell;
   if(FirstCell(child) is DataGridCell nested)return nested;
  }
  return null;
 }
 static void FocusFirstItem(DataGrid grid)
 {
  if(grid.Items.Count==0||grid.Items[0] is not Entry first){grid.Focus();Keyboard.Focus(grid);return;}
  grid.SelectedItems.Clear();
  grid.SelectedItem=first;
  grid.CurrentItem=first;
  if(grid.Columns.Count>0)grid.CurrentCell=new DataGridCellInfo(first,grid.Columns[0]);
  grid.ScrollIntoView(first);
  grid.UpdateLayout();
  if(grid.ItemContainerGenerator.ContainerFromIndex(0) is DataGridRow row)
  {
   IInputElement target=FirstCell(row)??(IInputElement)row;
   target.Focus();Keyboard.Focus(target);return;
  }
  grid.Focus();Keyboard.Focus(grid);
 }
 async Task EnterDirectory(DataGrid grid,Entry folder)
 {
  if(grid==RemoteFiles&&client is not {IsConnected:true})return;
  nameSearch.Remove(grid);
  var pathBox=grid==LocalFiles?LocalPath:RemotePath;
  var previous=pathBox.Text;
  var entered=false;
  await Run(async()=>
  {
   try
   {
    pathBox.Text=folder.FullPath;
    if(grid==LocalFiles)LoadLocal();else await LoadRemote();
    entered=true;
   }
   catch{pathBox.Text=previous;throw;}
  });
  await Dispatcher.InvokeAsync(()=>{if(entered)FocusFirstItem(grid);else{grid.Focus();Keyboard.Focus(grid);}},System.Windows.Threading.DispatcherPriority.Input);
 }
 async void FileListKeyDown(object s,KeyEventArgs e)
 {
  if(s is not DataGrid grid||Keyboard.FocusedElement is TextBox||busy)return;
  if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None&&grid.IsKeyboardFocusWithin)
  {
   e.Handled=true;
   if(grid.SelectedItems.Count==1&&grid.SelectedItem is Entry {IsDirectory:true,IsRenaming:false} folder)
    await EnterDirectory(grid,folder);
   return;
  }
  if(grid==LocalFiles&&e.Key==Key.Delete&&Keyboard.Modifiers==ModifierKeys.None&&grid.IsKeyboardFocusWithin)
  {
   e.Handled=true;DeleteLocal(grid,e);return;
  }
  if(e.Key==Key.F5&&Keyboard.Modifiers==ModifierKeys.None&&grid.IsKeyboardFocusWithin)
  {
   e.Handled=true;
   if(grid==RemoteFiles&&client is not {IsConnected:true})return;
   await Run(async()=>{if(grid==LocalFiles)LoadLocal();else await LoadRemote();});
   await Dispatcher.InvokeAsync(()=>grid.Focus());return;
  }
  if(grid==LocalFiles&&e.Key==Key.F2&&(grid.CurrentItem??grid.SelectedItem) is Entry item){e.Handled=true;BeginLocalRename(item);return;}
  if(e.Key==Key.Escape){nameSearch.Remove(grid);return;}
  if(e.Key==Key.Back&&nameSearch.TryGetValue(grid,out var state)&&state.Prefix.Length>0){e.Handled=true;var prefix=state.Prefix[..^1];nameSearch[grid]=(prefix,DateTime.UtcNow);if(prefix.Length>0)SelectName(grid,prefix,false);}
 }
 void FileListTextInput(object s,TextCompositionEventArgs e)
 {
  if(s is not DataGrid grid||Keyboard.FocusedElement is TextBox||busy||string.IsNullOrEmpty(e.Text)||(Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Alt))!=0||e.Text.Any(char.IsControl))return;
  var now=DateTime.UtcNow;nameSearch.TryGetValue(grid,out var previous);
  var prefix=(now-previous.Last).TotalMilliseconds<=1200?previous.Prefix??"":"";
  bool cycle=prefix.Length==1&&string.Equals(prefix,e.Text,StringComparison.OrdinalIgnoreCase);
  prefix=cycle?e.Text:prefix+e.Text;
  nameSearch[grid]=(prefix,now);SelectName(grid,prefix,cycle);e.Handled=true;
 }
 static void SelectName(DataGrid grid,string prefix,bool cycle)
 {
  var items=grid.Items.OfType<Entry>().ToArray();if(items.Length==0)return;
  var current=Array.IndexOf(items,grid.CurrentItem as Entry);var start=cycle?(current+1)%items.Length:0;
  for(var offset=0;offset<items.Length;offset++)
  {
   var item=items[(start+offset)%items.Length];
   if(!item.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
   grid.SelectedItem=item;grid.CurrentItem=item;grid.ScrollIntoView(item);return;
  }
 }
}


