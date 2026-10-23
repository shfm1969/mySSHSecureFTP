namespace MySshSecureFtp;
public static class RemotePaths
{
 public static string Resolve(string input,string current)
 {
  if(string.IsNullOrWhiteSpace(input))throw new ArgumentException("請輸入遠端路徑。");
  var absolute=input.StartsWith('/')?input:current.TrimEnd('/')+"/"+input;
  var segments=new List<string>();
  foreach(var segment in absolute.Split('/',StringSplitOptions.RemoveEmptyEntries))
  {
   if(segment==".")continue;
   if(segment==".."){if(segments.Count>0)segments.RemoveAt(segments.Count-1);}
   else segments.Add(segment);
  }
  return "/"+string.Join('/',segments);
 }
}
