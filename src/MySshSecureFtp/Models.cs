using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
namespace MySshSecureFtp;
public class HostProfile
{
 public string Name {get;set;}="新主機";
 public string Host {get;set;}="";
 public int Port {get;set;}=22;
 public string User {get;set;}="";
 public override string ToString()=>Name;
}
public class Bookmark {public string Name {get;set;}=""; public string Path {get;set;}=""; public bool IsDefault {get;set;} public override string ToString()=>$"{(IsDefault?"★ 預設　":"")}{(string.IsNullOrWhiteSpace(Name)||Name==Path?Path:Name+" — "+Path)}";}
public class ListSortPreference {public string Member {get;set;}="Name";public bool Descending {get;set;}}
public class Settings
{
 public ListSortPreference LocalSort {get;set;}=new();
 public ListSortPreference RemoteSort {get;set;}=new();
 public int KeepAliveMinutes {get;set;}=10;
 public List<HostProfile> Hosts {get;set;}=[];
 public List<Bookmark> LocalBookmarks {get;set;}=[];
 public List<Bookmark> RemoteBookmarks {get;set;}=[];
 public void SetDefault(bool remote,Bookmark? selected)
 {
  foreach(var item in remote?RemoteBookmarks:LocalBookmarks)item.IsDefault=ReferenceEquals(item,selected);
 }
 public string? DefaultPath(bool remote)=>(remote?RemoteBookmarks:LocalBookmarks).FirstOrDefault(b=>b.IsDefault)?.Path;
}
public record Entry(string Name,string FullPath,bool IsDirectory,bool IsLink,long Size,DateTime Modified) : INotifyPropertyChanged
{
 public override int GetHashCode()=>StringComparer.Ordinal.GetHashCode(FullPath);
 bool renaming;
 public bool IsRenaming {get=>renaming;set{renaming=value;PropertyChanged?.Invoke(this,new(nameof(IsRenaming)));}}
 public string DraftName {get;set;}=Name;
 public event PropertyChangedEventHandler? PropertyChanged;
 public System.Windows.Media.ImageSource? Icon=>ShellIcons.Get(Name,IsDirectory);
 public string Attributes {get;init;}="";
 public string Kind=>IsLink?"連結":IsDirectory?"資料夾":string.IsNullOrEmpty(Path.GetExtension(Name))?"檔案":Path.GetExtension(Name);
 public string SizeText=>IsDirectory?"":Size.ToString("N0");
 public string TimeText=>Modified.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss");
}
public class TransferRow : INotifyPropertyChanged
{
 public string Direction {get;set;}=""; public string Name {get;set;}=""; public string Source {get;set;}=""; public string Destination {get;set;}="";
 string status="等待中"; public string Status {get=>status;set{status=value;Changed();}}
 int progress; public int Progress {get=>progress;set{progress=value;Changed();}}
 public event PropertyChangedEventHandler? PropertyChanged;
 void Changed([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new(name));
}
public static class Store
{
 public static string Root=>AppContext.BaseDirectory;
 public static void CleanupLogs()=>CleanupLogs(Path.Combine(Root,"logs"),DateTime.Today);
 public static void CleanupLogs(string directory,DateTime today)
 {
  if(!Directory.Exists(directory))return;
  var cutoff=today.Date.AddDays(-9);
  foreach(var path in Directory.EnumerateFiles(directory,"*.jsonl",SearchOption.TopDirectoryOnly))
  {
   if(!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var date)||date>=cutoff)continue;
   try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
 public static T Read<T>(string name) where T:new()=>File.Exists(Path.Combine(Root,name))?JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Root,name)))??new():new();
 public static void Save<T>(string name,T value){var path=Path.Combine(Root,name);File.WriteAllText(path+".tmp",JsonSerializer.Serialize(value,Options));File.Move(path+".tmp",path,true);}
 public static void Log(object value){Directory.CreateDirectory(Path.Combine(Root,"logs"));File.AppendAllText(Path.Combine(Root,"logs",DateTime.Now.ToString("yyyy-MM-dd")+".jsonl"),JsonSerializer.Serialize(new { Time=DateTimeOffset.Now,Detail=value})+Environment.NewLine);}
 public static DateTime Seconds(DateTime time)=>new(time.ToUniversalTime().Ticks/TimeSpan.TicksPerSecond*TimeSpan.TicksPerSecond,DateTimeKind.Utc);
 public static bool Supported(string name)=>!name.Any(c=>c>127);
}






