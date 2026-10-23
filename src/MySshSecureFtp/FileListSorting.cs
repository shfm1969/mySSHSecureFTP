using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MySshSecureFtp;
public partial class MainWindow
{
 readonly Dictionary<DataGrid,(string Path,ListSortPreference Sort)> listSortState=[];
 void ApplyFileListSort(DataGrid grid,string path)
 {
  var remote=grid==RemoteFiles;
  var sort=remote?settings.RemoteSort:settings.LocalSort;
  if(listSortState.TryGetValue(grid,out var previous))
   sort=string.Equals(previous.Path,path,remote?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase)?previous.Sort:new ListSortPreference();
  sort??=new();
  if(!grid.Columns.Any(c=>c.SortMemberPath==sort.Member))sort=new();
  listSortState[grid]=(path,sort);
  ApplySortDescriptions(grid,sort);
 }
 static void ApplySortDescriptions(DataGrid grid,ListSortPreference sort)
 {
  var direction=sort.Descending?ListSortDirection.Descending:ListSortDirection.Ascending;
  var view=CollectionViewSource.GetDefaultView(grid.ItemsSource);
  using(view.DeferRefresh())
  {
   view.SortDescriptions.Clear();
   view.SortDescriptions.Add(new(nameof(Entry.IsDirectory),ListSortDirection.Descending));
   view.SortDescriptions.Add(new(sort.Member,direction));
   if(sort.Member!=nameof(Entry.Name))view.SortDescriptions.Add(new(nameof(Entry.Name),ListSortDirection.Ascending));
  }
  foreach(var column in grid.Columns)column.SortDirection=column.SortMemberPath==sort.Member?direction:null;
 }
 void FileListSorting(object s,DataGridSortingEventArgs e)
 {
  e.Handled=true;
  if(busy||s is not DataGrid grid||grid.ItemsSource==null)return;
  var sort=new ListSortPreference{Member=e.Column.SortMemberPath,Descending=e.Column.SortDirection==ListSortDirection.Ascending};
  var path=grid==LocalFiles?LocalPath.Text:RemotePath.Text;
  listSortState[grid]=(path,sort);
  ApplySortDescriptions(grid,sort);
  if(grid==LocalFiles)settings.LocalSort=sort;else settings.RemoteSort=sort;
  try{Save();}catch(Exception ex){Error(ex);}
 }
}
