using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MySshSecureFtp;

/// <summary>依 Windows 目前的副檔名關聯取得小圖示；不讀取或執行檔案內容。</summary>
public static class ShellIcons
{
 static readonly Dictionary<string,ImageSource?> Cache=new(StringComparer.OrdinalIgnoreCase);
 public static ImageSource? Get(string name,bool directory)
 {
  var extension=directory?"":Path.GetExtension(name);
  var key=directory?"<folder>":extension;
  if(Cache.TryGetValue(key,out var cached))return cached;
  var info=new ShellFileInfo();
  var result=SHGetFileInfo(directory?"folder":"file"+extension,directory?0x10u:0x80u,ref info,(uint)Marshal.SizeOf<ShellFileInfo>(),0x100u|0x1u|0x10u);
  ImageSource? icon=null;
  if(result!=IntPtr.Zero&&info.Icon!=IntPtr.Zero)
  {
   try{var bitmap=Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(16,16));bitmap.Freeze();icon=bitmap;}
   finally{DestroyIcon(info.Icon);}
  }
  Cache[key]=icon;return icon;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct ShellFileInfo
 {
  public IntPtr Icon;public int IconIndex;public uint Attributes;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string DisplayName;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string TypeName;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="SHGetFileInfoW")]
 static extern IntPtr SHGetFileInfo(string path,uint attributes,ref ShellFileInfo info,uint size,uint flags);
 [DllImport("user32.dll")][return:MarshalAs(UnmanagedType.Bool)]
 static extern bool DestroyIcon(IntPtr icon);
}
