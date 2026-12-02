using System.Windows;
using System.Windows.Controls;
namespace MySshSecureFtp;
public static class Dialogs
{
 public static string? Input(Window owner,string title,string initial="")
 {
  var w=new Window{Owner=owner,Title=title,Width=550,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
  var p=new StackPanel{Margin=new Thickness(15)};var t=new TextBox{Text=initial};p.Children.Add(t);var b=new Button{Content="確定",IsDefault=true};b.Click+=(_,_)=>w.DialogResult=true;p.Children.Add(b);w.Content=p;t.SelectAll();t.Loaded+=(_,_)=>t.Focus();return w.ShowDialog()==true?t.Text:null;
 }
 public static string PasswordPrompt(HostProfile profile)
 {
  var endpoint=profile.Port==22?profile.Host:$"{profile.Host}:{profile.Port}";
  var host=string.IsNullOrWhiteSpace(profile.Name)||string.Equals(profile.Name.Trim(),profile.Host.Trim(),StringComparison.OrdinalIgnoreCase)||string.Equals(profile.Name.Trim(),endpoint,StringComparison.OrdinalIgnoreCase)?endpoint:$"{profile.Name} ({endpoint})";
  return $"主機：{host}\n帳號：{profile.User}";
 }
 public static (Window Window,PasswordBox Input) CreatePasswordDialog(Window? owner,HostProfile profile)
 {
  var w=new Window{Owner=owner,Title="輸入密碼（不儲存）",Width=420,SizeToContent=SizeToContent.Height,WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
  var p=new StackPanel{Margin=new Thickness(15)};
  p.Children.Add(new TextBlock{Text=PasswordPrompt(profile),Margin=new Thickness(3,0,3,8),TextWrapping=TextWrapping.Wrap});
  p.Children.Add(new TextBlock{Text="密碼：",Margin=new Thickness(3,0,3,2)});
  var t=new PasswordBox{Margin=new Thickness(3,0,3,8),Padding=new Thickness(3,2,3,2)};p.Children.Add(t);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var b=new Button{Content="連線",IsDefault=true,MinWidth=70};b.Click+=(_,_)=>w.DialogResult=true;buttons.Children.Add(b);
  var cancel=new Button{Content="取消",IsCancel=true,MinWidth=70};buttons.Children.Add(cancel);
  p.Children.Add(buttons);w.Content=p;t.Loaded+=(_,_)=>t.Focus();
  return(w,t);
 }
 public static string? Password(Window owner,HostProfile profile)
 {
  var (w,t)=CreatePasswordDialog(owner,profile);
  var result=w.ShowDialog()==true?t.Password:null;t.Clear();return result;
 }
 public static HostProfile? Profile(Window owner,HostProfile? original=null)
 {
  original??=new();var w=new Window{Owner=owner,Title="主機設定",Width=580,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new StackPanel{Margin=new Thickness(15)};
  TextBox Field(string label,string value){p.Children.Add(new TextBlock{Text=label});var t=new TextBox{Text=value};p.Children.Add(t);return t;}
  var name=Field("名稱",original.Name);var host=Field("主機位址",original.Host);var port=Field("連接埠",original.Port.ToString());var user=Field("帳號",original.User);var b=new Button{Content="確定",IsDefault=true};b.Click+=(_,_)=>{if(string.IsNullOrWhiteSpace(host.Text)||string.IsNullOrWhiteSpace(user.Text)||!int.TryParse(port.Text,out var n)||n<1||n>65535){MessageBox.Show(w,"請填寫主機、帳號與有效連接埠。");return;}w.DialogResult=true;};p.Children.Add(b);w.Content=p;
  return w.ShowDialog()==true?new(){Name=name.Text,Host=host.Text.Trim(),Port=int.Parse(port.Text),User=user.Text}:null;
 }
 public static (string Action,bool All) Conflict(Window owner,Entry source,Entry target)
 {
  var result="取消";var w=new Window{Owner=owner,Title="同名檔案確認",Width=620,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new StackPanel{Margin=new Thickness(15)};p.Children.Add(new TextBlock{Text=$"{source.Name}\n來源：{source.Size:N0} 位元組　{source.TimeText}\n目的：{target.Size:N0} 位元組　{target.TimeText}",Margin=new Thickness(5)});var all=new CheckBox{Content="套用至本次其餘同名檔案",Margin=new Thickness(5)};p.Children.Add(all);var buttons=new StackPanel{Orientation=Orientation.Horizontal};foreach(var action in new[]{"覆蓋","略過","取消"}){var b=new Button{Content=action};b.Click+=(_,_)=>{result=action;w.DialogResult=true;};buttons.Children.Add(b);}p.Children.Add(buttons);w.Content=p;w.ShowDialog();return(result,all.IsChecked==true);
 }
}

