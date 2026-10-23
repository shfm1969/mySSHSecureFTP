using System.IO;
using Renci.SshNet;
using Renci.SshNet.Common;
namespace MySshSecureFtp;

/// <summary>優先原子覆蓋；舊 SFTP 主機改採可回復的暫存換檔。</summary>
public static class RemoteCommit
{
 public static string? Commit(SftpClient client,string temporary,string destination,bool overwrite,Action verify)
  =>Commit(client.RenameFile,client.DeleteFile,client.Exists,temporary,destination,overwrite,verify);

 public static string? Commit(Action<string,string,bool> rename,Action<string> delete,Func<string,bool> exists,string temporary,string destination,bool overwrite,Action verify)
 {
  if(!overwrite){rename(temporary,destination,false);verify();return null;}
  try{rename(temporary,destination,true);}
  catch(Exception ex) when((ex is SshException||ex is NotSupportedException)&&ex.Message.Contains("not supported",StringComparison.OrdinalIgnoreCase))
  {
   var parent=destination[..(destination.LastIndexOf('/')+1)];
   var original=parent+".myssh-"+Guid.NewGuid().ToString("N")+".rollback";
   try{rename(destination,original,false);}
   catch(Exception moveError){throw new IOException($"移開原檔失敗；若連線中斷，請檢查原位置與復原位置 {original}。原因：{moveError.Message}",moveError);}
   bool promoted=false;
   try{rename(temporary,destination,false);promoted=true;verify();}
   catch(Exception replacementError)
   {
    try
    {
     if(promoted)rename(destination,temporary,false);
     // 不刪除可能由其他程式建立的同名檔；若無法還原，保留原檔供復原。
     if(exists(destination))throw new IOException("目的位置已有其他檔案。");
     rename(original,destination,false);
    }
    catch(Exception recoveryError)
    {
     throw new IOException($"覆蓋失敗且無法自動還原；原檔保留於 {original}。原因：{recoveryError.Message}",new AggregateException(replacementError,recoveryError));
    }
    throw new IOException("覆蓋失敗，已還原原檔。原因："+replacementError.Message,replacementError);
   }
   try{delete(original);}
   catch(Exception cleanupError){return $"新檔已完成，但暫存原檔未清除：{original}；{cleanupError.Message}";}
   return null;
  }
  verify();return null;
 }
}
