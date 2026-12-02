using System.IO;
using Renci.SshNet;
using Renci.SshNet.Sftp;
namespace MySshSecureFtp;
public partial class MainWindow
{
 static async Task CopyFile(Stream source,Stream destination,Action<ulong> progress,CancellationToken token)
 {
  var buffer=new byte[65536];ulong count=0;int length;
  while((length=await source.ReadAsync(buffer,token))>0){await destination.WriteAsync(buffer.AsMemory(0,length),token);count+=(ulong)length;progress(count);}
  await destination.FlushAsync(token);
 }
 static SftpFileAttributes? RemoteMetadata(SftpClient c,string path)
 {
  var name=path[(path.LastIndexOf('/')+1)..];
  return c.ListDirectory(ParentRemote(path)).FirstOrDefault(f=>f.Name==name)?.Attributes;
 }
 static short PermissionMode(SftpFileAttributes a)=>(short)((a.OwnerCanRead?256:0)|(a.OwnerCanWrite?128:0)|(a.OwnerCanExecute?64:0)|(a.GroupCanRead?32:0)|(a.GroupCanWrite?16:0)|(a.GroupCanExecute?8:0)|(a.OthersCanRead?4:0)|(a.OthersCanWrite?2:0)|(a.OthersCanExecute?1:0)|(a.IsUIDBitSet?2048:0)|(a.IsGroupIDBitSet?1024:0)|(a.IsStickyBitSet?512:0));
 async Task Transfer(Entry[] selection,bool upload)
 {
  var files=selection.Where(f=>!f.IsDirectory).ToArray();if(files.Length==0)return;
  var c=RequireClient();var localDir=LocalPath.Text;var remoteDir=RemotePath.Text;
  cancellation=new();var token=cancellation.Token;string? commonAction=null;
  try
  {
   foreach(var selected in files)
   {
    if(token.IsCancellationRequested)break;
    var item=selected;
    // 清單可能在外部編輯前載入；以開始本次上傳時的來源資訊作為快照。
    if(upload&&!selected.IsLink&&File.Exists(selected.FullPath))
    {
     var current=new FileInfo(selected.FullPath);
     item=selected with{Size=current.Length,Modified=current.LastWriteTimeUtc,IsLink=(current.Attributes&FileAttributes.ReparsePoint)!=0};
    }
    var destination=upload?JoinRemote(remoteDir,item.Name):Path.Combine(localDir,item.Name);
    var row=new TransferRow{Direction=upload?"上傳":"下載",Name=item.Name,Source=item.FullPath,Destination=destination};rows.Add(row);Transfers.ScrollIntoView(row);
    string? temp=null;bool committed=false;string? commitWarning=null;
    try
    {
     if(item.IsLink){row.Status="略過：符號連結";continue;}
     if(!Store.Supported(item.Name)||!Store.Supported(upload?destination:item.FullPath)){row.Status="略過：檔名與遠端路徑僅支援 ASCII";continue;}
     if(!upload&&item.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0){row.Status="略過：Windows 不支援此名稱";continue;}
     SftpFileAttributes? remoteTarget=null;FileInfo? localTarget=null;Entry? target=null;
     if(upload)
     {
      remoteTarget=await Task.Run(()=>RemoteMetadata(c,destination));
      if(remoteTarget!=null){if(remoteTarget.IsDirectory||remoteTarget.IsSymbolicLink)throw new IOException("目的項目是資料夾或連結，無法覆蓋。");target=new(item.Name,destination,false,false,remoteTarget.Size,remoteTarget.LastWriteTimeUtc);}
     }
     else
     {
      if(Directory.Exists(destination))throw new IOException("目的項目是資料夾，無法覆蓋。");
      if(File.Exists(destination)){localTarget=new(destination);if((localTarget.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("目的項目是連結，無法覆蓋。");target=new(item.Name,destination,false,false,localTarget.Length,localTarget.LastWriteTimeUtc);}
     }
     if(target!=null)
     {
      var decision=commonAction==null?Dialogs.Conflict(this,item,target):(commonAction,false);
      if(decision.Item2)commonAction=decision.Item1;
      if(decision.Item1=="取消"){row.Status="已取消";cancellation.Cancel();break;}
      if(decision.Item1=="略過"){row.Status="已略過";continue;}
     }
     token.ThrowIfCancellationRequested();row.Status="傳輸中";
     temp=upload?JoinRemote(remoteDir,".myssh-"+Guid.NewGuid().ToString("N")+".part"):Path.Combine(localDir,".myssh-"+Guid.NewGuid().ToString("N")+".part");
     var tempPath=temp;
     await Task.Run(async ()=>
     {
      void Progress(ulong count){var percent=item.Size==0?100:(int)Math.Min(100,count*100d/item.Size);Dispatcher.Invoke(()=>row.Progress=percent);}
      var expectedTime=Store.Seconds(item.Modified);
      if(upload)
      {
       using(var input=new FileStream(item.FullPath,FileMode.Open,FileAccess.Read,FileShare.Read))
       {
        if(input.Length!=item.Size||Store.Seconds(File.GetLastWriteTimeUtc(item.FullPath))!=expectedTime)throw new IOException("來源已變更，請重新整理後再傳輸。");
        using(var output=c.Open(tempPath,FileMode.CreateNew,FileAccess.Write))await CopyFile(input,output,Progress,token);
       }
       token.ThrowIfCancellationRequested();
       if(Store.Seconds(File.GetLastWriteTimeUtc(item.FullPath))!=expectedTime)throw new IOException("傳輸期間來源已變更。");
       rowStatus("設定修改時間");
       c.SetLastWriteTimeUtc(tempPath,expectedTime);
       var expectedMode=remoteTarget==null?Convert.ToInt32("771",8):PermissionMode(remoteTarget);
       c.ChangePermissions(tempPath,short.Parse(Convert.ToString(expectedMode,8)));
       var check=c.GetAttributes(tempPath);
       if(check.Size!=item.Size||Store.Seconds(check.LastWriteTimeUtc)!=expectedTime||PermissionMode(check)!=expectedMode)throw new IOException("暫存檔大小、修改時間或權限核對失敗。");
       token.ThrowIfCancellationRequested();
       var now=RemoteMetadata(c,destination);
       if(target==null&&now!=null||target!=null&&(now==null||now.IsSymbolicLink||now.IsDirectory||now.Size!=target.Size||now.LastWriteTimeUtc!=target.Modified))throw new IOException("目的檔案已變更，未取代原檔。");
       commitWarning=RemoteCommit.Commit(c,tempPath,destination,target!=null,()=>
       {
        var final=c.GetAttributes(destination);
        if(final.Size!=item.Size||Store.Seconds(final.LastWriteTimeUtc)!=expectedTime||PermissionMode(final)!=expectedMode)throw new IOException("正式檔案大小、修改時間或權限核對失敗。");
       });
       committed=true;
      }
      else
      {
       var before=RemoteMetadata(c,item.FullPath)??throw new IOException("來源檔案已不存在。");
       if(before.IsSymbolicLink||before.IsDirectory||before.Size!=item.Size||Store.Seconds(before.LastWriteTimeUtc)!=expectedTime)throw new IOException("來源已變更，請重新整理後再傳輸。");
       using(var input=c.OpenRead(item.FullPath))using(var output=new FileStream(tempPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))await CopyFile(input,output,Progress,token);
       token.ThrowIfCancellationRequested();var after=RemoteMetadata(c,item.FullPath)??throw new IOException("來源檔案已不存在。");
       if(after.Size!=before.Size||after.LastWriteTimeUtc!=before.LastWriteTimeUtc)throw new IOException("傳輸期間來源已變更。");
       rowStatus("設定修改時間");File.SetLastWriteTimeUtc(tempPath,expectedTime);
       var check=new FileInfo(tempPath);
       if(check.Length!=item.Size||Store.Seconds(check.LastWriteTimeUtc)!=expectedTime)throw new IOException("暫存檔大小或修改時間核對失敗。");
       token.ThrowIfCancellationRequested();
       var now=new FileInfo(destination);
       if(target==null&&(now.Exists||Directory.Exists(destination))||target!=null&&(!now.Exists||(now.Attributes&FileAttributes.ReparsePoint)!=0||now.Length!=target.Size||now.LastWriteTimeUtc!=target.Modified))throw new IOException("目的檔案已變更，未取代原檔。");
       if(target!=null)File.Replace(tempPath,destination,null);else File.Move(tempPath,destination);committed=true;
       check=new(destination);
       if(check.Length!=item.Size||Store.Seconds(check.LastWriteTimeUtc)!=expectedTime)throw new IOException("正式檔案大小或修改時間核對失敗。");
      }
      void rowStatus(string status)=>Dispatcher.Invoke(()=>row.Status=status);
     },token);
     row.Progress=100;row.Status=commitWarning==null?"完成":"完成；"+commitWarning;
    }
    catch(OperationCanceledException){row.Status="已取消";}
    catch(Exception ex){row.Status=(committed?"已取代，但驗證失敗：":"未完成：")+ex.Message;}
    finally
    {
     if(temp!=null&&!committed)
     {
      try{await Task.Run(()=>{if(upload){if(c.IsConnected&&c.Exists(temp))c.DeleteFile(temp);}else if(File.Exists(temp))File.Delete(temp);});}
      catch(Exception ex){row.Status+="；暫存檔未清除："+temp+"；"+ex.Message;}
     }
     Store.Log(new{Operation=row.Direction,Host=activeHost?.Host,Source=row.Source,Destination=row.Destination,Result=row.Status});
    }
   }
  }
  finally
  {
   cancellation.Dispose();cancellation=null;Status.Text="本次傳輸結束";
   try{LoadLocal();if(c.IsConnected)await LoadRemote();}
   finally
   {
    await Dispatcher.InvokeAsync(()=>
    {
     var source=upload?LocalFiles:RemoteFiles;
     source.UnselectAll();source.CurrentCell=new System.Windows.Controls.DataGridCellInfo();
     source.Focus();System.Windows.Input.Keyboard.Focus(source);
     source.UnselectAll();source.UnselectAllCells();
    },System.Windows.Threading.DispatcherPriority.Input);
   }
  }
 }
}










