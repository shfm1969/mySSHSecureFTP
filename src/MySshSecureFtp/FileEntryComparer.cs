using System.Collections;
namespace MySshSecureFtp;

/// <summary>檔名以不分大小寫的字元順序比較，避免語系定序改變標點的相對位置。</summary>
public sealed class FileEntryComparer(ListSortPreference sort) : IComparer
{
 public int Compare(object? x,object? y)
 {
  if(ReferenceEquals(x,y))return 0;
  if(x is not Entry a)return -1;
  if(y is not Entry b)return 1;
  if(a.IsDirectory!=b.IsDirectory)return a.IsDirectory?-1:1;
  int result=sort.Member switch
  {
   nameof(Entry.Size)=>a.Size.CompareTo(b.Size),
   nameof(Entry.Modified)=>a.Modified.CompareTo(b.Modified),
   nameof(Entry.Kind)=>StringComparer.OrdinalIgnoreCase.Compare(a.Kind,b.Kind),
   nameof(Entry.Attributes)=>StringComparer.OrdinalIgnoreCase.Compare(a.Attributes,b.Attributes),
   _=>CompareNames(a.Name,b.Name)
  };
  if(result!=0)return sort.Descending?-result:result;
  return CompareNames(a.Name,b.Name);
 }
 static int CompareNames(string a,string b)
 {
  var result=StringComparer.OrdinalIgnoreCase.Compare(a,b);
  return result!=0?result:StringComparer.Ordinal.Compare(a,b);
 }
}
