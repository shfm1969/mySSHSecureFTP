"""僅供測試：本機 SFTP 伺服器，限定 loopback 與測試根目錄。"""
import os, sys, socket, threading, json, stat
sys.path.insert(0, os.path.abspath('.tools/pythonlibs'))
import paramiko
ROOT=os.path.abspath('.tools/sftp-root')
MODES={}
def attributes(path):
 a=paramiko.SFTPAttributes.from_stat(os.lstat(path))
 if path in MODES: a.st_mode=(a.st_mode & ~0o7777) | MODES[path]
 return a
class Auth(paramiko.ServerInterface):
 def check_auth_password(self,u,p): return paramiko.AUTH_SUCCESSFUL if u=='test' and p=='test-only' else paramiko.AUTH_FAILED
 def get_allowed_auths(self,u): return 'password'
 def check_channel_request(self,k,i): return paramiko.OPEN_SUCCEEDED if k=='session' else paramiko.OPEN_FAILED_ADMINISTRATIVELY_PROHIBITED
class Sftp(paramiko.SFTPServerInterface):
 def local(self,p):
  result=os.path.abspath(os.path.join(ROOT,p.lstrip('/').replace('/',os.sep)))
  if os.path.commonpath([ROOT,result])!=ROOT: raise PermissionError()
  return result
 def list_folder(self,p):
  try:
   result=[]
   for n in os.listdir(self.local(p)):
    a=attributes(os.path.join(self.local(p),n));a.filename=n;result.append(a)
   return result
  except OSError as e: return paramiko.SFTPServer.convert_errno(e.errno)
 def stat(self,p):
  try:return attributes(self.local(p))
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 lstat=stat
 def open(self,p,flags,attr):
  try:
   fd=os.open(self.local(p),flags|getattr(os,'O_BINARY',0),0o666);f=os.fdopen(fd,'r+b' if flags&os.O_RDWR else 'wb' if flags&os.O_WRONLY else 'rb')
   h=paramiko.SFTPHandle(flags);h.readfile=f;h.writefile=f;return h
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def chattr(self,p,a):
  try:
   path=self.local(p)
   if a.st_mode is not None: MODES[path]=a.st_mode & 0o7777; a.st_mode=None
   paramiko.SFTPServer.set_file_attr(path,a);return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def remove(self,p):
  try:os.remove(self.local(p));return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def rename(self,a,b):
  try:os.rename(self.local(a),self.local(b));MODES[self.local(b)]=MODES.pop(self.local(a),0o666);return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def posix_rename(self,a,b):
  try:os.replace(self.local(a),self.local(b));MODES[self.local(b)]=MODES.pop(self.local(a),0o666);return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def mkdir(self,p,a):
  try:os.mkdir(self.local(p));return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def rmdir(self,p):
  try:os.rmdir(self.local(p));return paramiko.SFTP_OK
  except OSError as e:return paramiko.SFTPServer.convert_errno(e.errno)
 def canonicalize(self,p):return '/'+os.path.relpath(self.local(p),ROOT).replace('\\','/')
class ExtendedSFTP(paramiko.SFTPServer):
 def _send_server_version(self):
  from paramiko.sftp import CMD_INIT, CMD_VERSION
  from paramiko.message import Message
  packet_type,data=self._read_packet()
  if packet_type!=CMD_INIT: raise Exception('invalid init')
  msg=Message();msg.add_int(3)
  if '--no-posix' not in sys.argv: msg.add_string('posix-rename@openssh.com');msg.add_string('1')
  self._send_packet(CMD_VERSION,msg)
  return 3
key=paramiko.RSAKey.generate(2048)
sock=socket.socket();sock.bind(('127.0.0.1',0));sock.listen(5)
with open('.tools/sftp-port.json','w') as f:json.dump({'port':sock.getsockname()[1]},f)
def serve(conn):
 t=paramiko.Transport(conn);t.add_server_key(key);t.set_subsystem_handler('sftp',ExtendedSFTP,Sftp)
 try:
  t.start_server(server=Auth())
  while t.is_active(): threading.Event().wait(.1)
 finally:t.close()
print('測試伺服器已就緒',flush=True)
while True:
 conn,_=sock.accept();threading.Thread(target=serve,args=(conn,),daemon=True).start()




