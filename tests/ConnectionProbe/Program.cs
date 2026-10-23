using System.Text.Json;
using System.Security.Cryptography;
using MySshSecureFtp;
Console.WriteLine("請由標準輸入提供測試連線資料；不儲存帳密。");
var input=JsonDocument.Parse(Console.ReadLine()!);
using var client=SftpConnection.Create(input.RootElement.GetProperty("host").GetString()!,22,input.RootElement.GetProperty("user").GetString()!,input.RootElement.GetProperty("password").GetString()!);
var expected=input.RootElement.GetProperty("fingerprint").GetString();
client.HostKeyReceived+=(_,e)=>{var actual="SHA256:"+Convert.ToBase64String(SHA256.HashData(e.HostKey)).TrimEnd('=');Console.WriteLine("收到主機指紋："+actual);e.CanTrust=actual==expected;Console.WriteLine(e.CanTrust?"主機指紋符合提供的畫面":"主機指紋不符，已拒絕連線");};
try{client.Connect();Console.WriteLine("SFTP 登入成功");Console.WriteLine("登入目錄："+client.WorkingDirectory);var entries=client.ListDirectory(client.WorkingDirectory).ToArray();Console.WriteLine("目錄讀取成功，項目數："+entries.Length);if(input.RootElement.TryGetProperty("path",out var requested))
{
 var path=requested.GetString()!;var split=path.LastIndexOf('/');var parent=split==0?"/":path[..split];var name=path[(split+1)..];
 var item=client.ListDirectory(parent).FirstOrDefault(f=>f.Name==name);
 Console.WriteLine("指定路徑為符號連結："+item?.IsSymbolicLink);
 client.ChangeDirectory(path);Console.WriteLine("主機回傳的實際目錄："+client.WorkingDirectory);
}
Console.WriteLine("已採唯讀測試，未變更遠端檔案。");return 0;}catch(Exception ex){Console.WriteLine(ex.GetType().Name+"："+ex.Message);return 1;}


