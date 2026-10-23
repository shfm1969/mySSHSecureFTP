using Renci.SshNet;
namespace MySshSecureFtp;

/// <summary>同時支援一般密碼與舊主機常見的 PAM 鍵盤互動式密碼驗證。</summary>
public static class SftpConnection
{
 public static TimeSpan Interval(int minutes)
 {
  if(minutes<0||minutes>1440)throw new ArgumentOutOfRangeException(nameof(minutes),"Keepalive 間隔請輸入 0 到 1440 分鐘；0 表示停用。");
  return minutes==0?Timeout.InfiniteTimeSpan:TimeSpan.FromMinutes(minutes);
 }
 public static SftpClient Create(string host,int port,string user,string password,int keepAliveMinutes=10)
 {
  var interactive=new KeyboardInteractiveAuthenticationMethod(user);
  interactive.AuthenticationPrompt+=(_,e)=>
  {
   foreach(var prompt in e.Prompts)
   {
    if(!prompt.IsEchoed&&(prompt.Request.Contains("password",StringComparison.OrdinalIgnoreCase)||prompt.Request.Contains("密碼")||prompt.Request.Contains("口令")))
     prompt.Response=password;
    else
     throw new NotSupportedException("主機要求額外的互動驗證，無法以目前的帳號密碼完成登入。");
   }
  };
  var info=new ConnectionInfo(host,port,user,new PasswordAuthenticationMethod(user,password),interactive)
  { Timeout=TimeSpan.FromSeconds(30) };
  return new SftpClient(info)
  {
   OperationTimeout=TimeSpan.FromSeconds(30),
   KeepAliveInterval=Interval(keepAliveMinutes)
  };
 }
}


