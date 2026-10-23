using System.Windows;
using System.Windows.Input;
namespace MySshSecureFtp;
public partial class MainWindow
{
 void ApplyKeepAlive()
 {
  if(!IsLoaded)return;
  if(!int.TryParse(KeepAliveMinutes.Text,out var minutes)||minutes<0||minutes>1440)
  {
   KeepAliveMinutes.Text=settings.KeepAliveMinutes.ToString();
   MessageBox.Show(this,"Keepalive 間隔請輸入 0 到 1440 分鐘的整數；0 表示停用。","Keepalive 設定");return;
  }
  if(minutes==settings.KeepAliveMinutes)return;
  var previous=settings.KeepAliveMinutes;
  try
  {
   if(client is {IsConnected:true})client.KeepAliveInterval=SftpConnection.Interval(minutes);
   settings.KeepAliveMinutes=minutes;Save();
   Store.Log(new{Operation="Keepalive 設定",Minutes=minutes,Result=minutes==0?"已停用":"已套用"});
  }
  catch(Exception ex)
  {
   settings.KeepAliveMinutes=previous;KeepAliveMinutes.Text=previous.ToString();
   if(client is {IsConnected:true})client.KeepAliveInterval=SftpConnection.Interval(previous);
   Error(ex);
  }
 }
 void KeepAliveKeyDown(object s,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;ApplyKeepAlive();}}
 void KeepAliveLostFocus(object s,KeyboardFocusChangedEventArgs e)=>ApplyKeepAlive();
}

