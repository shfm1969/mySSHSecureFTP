using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MySshSecureFtp;
public partial class MainWindow
{
 void ApplyFileListSort(DataGrid grid,string path)
 {
  var remote=grid==RemoteFiles;
  var sort=remote?settings.RemoteSort:settings.LocalSort;
  sort??=new();
  if(!grid.Columns.Any(c=>c.SortMemberPath==sort.Member))sort=new();
  ApplySortDescriptions(grid,sort);
 }
 static void ApplySortDescriptions(DataGrid grid,ListSortPreference sort)
 {
  var direction=sort.Descending?ListSortDirection.Descending:ListSortDirection.Ascending;
  var view=(ListCollectionView)CollectionViewSource.GetDefaultView(grid.ItemsSource);
  view.CustomSort=new FileEntryComparer(sort);
  foreach(var column in grid.Columns)column.SortDirection=column.SortMemberPath==sort.Member?direction:null;
 }
 void FileListSorting(object s,DataGridSortingEventArgs e)
 {
  e.Handled=true;
  if(busy||s is not DataGrid grid||grid.ItemsSource==null)return;
  var sort=new ListSortPreference{Member=e.Column.SortMemberPath,Descending=e.Column.SortDirection==ListSortDirection.Ascending};
  ApplySortDescriptions(grid,sort);
  if(grid==LocalFiles)settings.LocalSort=sort;else settings.RemoteSort=sort;
  try{Save();}catch(Exception ex){Error(ex);}
 }
}

