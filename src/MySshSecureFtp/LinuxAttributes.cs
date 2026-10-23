using Renci.SshNet.Sftp;
namespace MySshSecureFtp;

public static class LinuxAttributes
{
 public static string From(SftpFileAttributes a)
 {
  var type=a.IsSymbolicLink?'l':a.IsDirectory?'d':a.IsSocket?'s':a.IsNamedPipe?'p':a.IsBlockDevice?'b':a.IsCharacterDevice?'c':a.IsRegularFile?'-':'?';
  var mode=(a.OwnerCanRead?256:0)|(a.OwnerCanWrite?128:0)|(a.OwnerCanExecute?64:0)|(a.GroupCanRead?32:0)|(a.GroupCanWrite?16:0)|(a.GroupCanExecute?8:0)|(a.OthersCanRead?4:0)|(a.OthersCanWrite?2:0)|(a.OthersCanExecute?1:0)|(a.IsUIDBitSet?2048:0)|(a.IsGroupIDBitSet?1024:0)|(a.IsStickyBitSet?512:0);
  return Format(type,mode);
 }
 public static string Format(char type,int mode)
 {
  var result=new[]{type,'-','-','-','-','-','-','-','-','-'};
  const string symbols="rwxrwxrwx";
  for(var i=0;i<9;i++)if((mode&(1<<(8-i)))!=0)result[i+1]=symbols[i];
  if((mode&2048)!=0)result[3]=result[3]=='x'?'s':'S';
  if((mode&1024)!=0)result[6]=result[6]=='x'?'s':'S';
  if((mode&512)!=0)result[9]=result[9]=='x'?'t':'T';
  return new string(result);
 }
}
