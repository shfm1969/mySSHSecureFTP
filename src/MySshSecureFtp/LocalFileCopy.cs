using System.IO;
namespace MySshSecureFtp;
public static class LocalFileCopy
{
 public static void Copy(string source,string destination,bool overwrite)
 {
  if(string.Equals(Path.GetFullPath(source),Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))return;
  var temporary=Path.Combine(Path.GetDirectoryName(destination)!,".myssh-"+Guid.NewGuid().ToString("N")+".part");
  try
  {
   // 先完成暫存副本，再換入正式檔名，避免複製失敗破壞原目的檔。
   using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
   {
    using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
    File.SetLastWriteTimeUtc(temporary,File.GetLastWriteTimeUtc(source));
   }
   if(overwrite&&File.Exists(destination))File.Replace(temporary,destination,null);
   else File.Move(temporary,destination);
  }
  finally{if(File.Exists(temporary))File.Delete(temporary);}
 }
}
