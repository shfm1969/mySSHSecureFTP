using System.Windows;
namespace MySshSecureFtp;
public partial class App : Application
{
 protected override void OnStartup(StartupEventArgs e)
 {
  try{Store.CleanupLogs();}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
  base.OnStartup(e);
 }
}
