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
 public static string? Password(Window owner)
 {
  var w=new Window{Owner=owner,Title="輸入密碼（不儲存）",Width=380,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};var p=new StackPanel{Margin=new Thickness(15)};var t=new PasswordBox{Margin=new Thickness(3)};p.Children.Add(t);var b=new Button{Content="連線",IsDefault=true};b.Click+=(_,_)=>w.DialogResult=true;p.Children.Add(b);w.Content=p;t.Loaded+=(_,_)=>t.Focus();var result=w.ShowDialog()==true?t.Password:null;t.Clear();return result;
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

