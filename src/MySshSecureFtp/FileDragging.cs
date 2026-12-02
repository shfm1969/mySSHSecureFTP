using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace MySshSecureFtp;
public partial class MainWindow
{
 DataGrid? dragSourceGrid;
 Entry[]? dragSelection;
 Entry? deferredClick;
 bool dragInProgress;
 Entry? LocalDropFolder(DragEventArgs e)
 {
  var hit=LocalFiles.InputHitTest(e.GetPosition(LocalFiles)) as DependencyObject;
  return hit!=null&&ItemsControl.ContainerFromElement(LocalFiles,hit) is DataGridRow {Item:Entry {IsDirectory:true} folder}?folder:null;
 }
 void LocalDragOver(object s,DragEventArgs e)
 {
  e.Handled=true;e.Effects=DragDropEffects.None;
  if(busy)return;
  if(e.Data.GetDataPresent("RemoteEntries"))e.Effects=DragDropEffects.Copy;
  else if(e.Data.GetData("LocalEntries") is Entry[] files&&LocalDropFolder(e) is Entry folder&&
   files.Any(f=>!f.IsDirectory&&!f.IsLink&&!string.Equals(Path.GetFullPath(f.FullPath),Path.Combine(folder.FullPath,f.Name),StringComparison.OrdinalIgnoreCase)))
   e.Effects=DragDropEffects.Copy;
 }
 async Task CopyLocalFiles(Entry[] files,string folder)
 {
  try
  {
   foreach(var file in files.Where(f=>!f.IsDirectory&&!f.IsLink))
   {
    var destination=Path.Combine(folder,file.Name);
    if(string.Equals(Path.GetFullPath(file.FullPath),Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))continue;
    var overwrite=File.Exists(destination);
    if(overwrite)
    {
     var answer=MessageBox.Show(this,$"目的檔案已存在，是否覆蓋？\n{destination}\n\n是：覆蓋；否：略過；取消：停止本次複製。","本機複製確認",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
     if(answer==MessageBoxResult.Cancel)break;
     if(answer!=MessageBoxResult.Yes)continue;
    }
    try
    {
     await Task.Run(()=>LocalFileCopy.Copy(file.FullPath,destination,overwrite));
     Store.Log(new{Operation="本機複製",Source=file.FullPath,Destination=destination,Result="完成"});
    }
    catch(Exception ex)
    {
     Store.Log(new{Operation="本機複製",Source=file.FullPath,Destination=destination,Result="失敗",Error=ex.Message});throw;
    }
   }
  }
  finally
  {
   LoadLocal();
   await Dispatcher.InvokeAsync(()=>{LocalFiles.UnselectAll();LocalFiles.Focus();Keyboard.Focus(LocalFiles);LocalFiles.UnselectAll();});
  }
 }
 void DragStart(object s,MouseButtonEventArgs e)
 {
  ClearDrag();
  if(busy||e.ClickCount>1||s is not DataGrid grid||e.OriginalSource is not DependencyObject source)return;
  if(ItemsControl.ContainerFromElement(grid,source) is not DataGridRow {Item:Entry item} row)return;
  if(item.IsRenaming)return;
  dragSourceGrid=grid;dragPoint=e.GetPosition(this);
  if(row.IsSelected&&grid.SelectedItems.Count>1&&Keyboard.Modifiers==ModifierKeys.None)
  {
   dragSelection=grid.SelectedItems.Cast<Entry>().ToArray();deferredClick=item;
   // 避免 DataGrid 在拖曳開始前，先把多選縮成滑鼠按到的一筆。
   e.Handled=true;grid.Focus();
  }
 }
 void DragEnd(object s,MouseButtonEventArgs e)
 {
  if(!dragInProgress&&s is DataGrid grid&&grid==dragSourceGrid&&deferredClick!=null)
  {grid.SelectedItem=deferredClick;grid.CurrentItem=deferredClick;}
  if(!dragInProgress)ClearDrag();
 }
 void ClearDrag(){dragSourceGrid=null;dragSelection=null;deferredClick=null;}
 public static DataObject BuildFileDragData(IEnumerable<Entry> selected,bool remote)
 {
  var items=selected.Where(f=>!f.IsDirectory).ToArray();var data=new DataObject();
  data.SetData(remote?"RemoteEntries":"LocalEntries",items);
  if(!remote)
  {
   var paths=items.Where(f=>!f.IsLink&&File.Exists(f.FullPath)).Select(f=>f.FullPath).ToArray();
   if(paths.Length>0){var drop=new StringCollection();drop.AddRange(paths);data.SetFileDropList(drop);}
  }
  return data;
 }
 void StartDrag(DataGrid grid,bool remote,MouseEventArgs e)
 {
  if(busy||dragInProgress||dragSourceGrid!=grid||e.LeftButton!=MouseButtonState.Pressed||grid.Items.OfType<Entry>().Any(f=>f.IsRenaming))return;
  var pos=e.GetPosition(this);
  if(Math.Abs(pos.X-dragPoint.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(pos.Y-dragPoint.Y)<SystemParameters.MinimumVerticalDragDistance)return;
  var selected=dragSelection??grid.SelectedItems.Cast<Entry>().ToArray();
  if(!selected.Any(f=>!f.IsDirectory)){ClearDrag();return;}
  var data=BuildFileDragData(selected,remote);
  dragInProgress=true;
  try{DragDrop.DoDragDrop(grid,data,DragDropEffects.Copy);}
  finally{dragInProgress=false;ClearDrag();}
 }
}

