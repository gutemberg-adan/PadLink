using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.1.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.0.1")]
[assembly:System.Reflection.AssemblyCompany("Glifo Works")]
[assembly:System.Reflection.AssemblyProduct("PadLink")]
[assembly:System.Reflection.AssemblyTitle("PadLink")]
class Pad {
 public string id="",stable="";public int instance=-1,index=-1;
 public string key,name,route,detail,battery="Indisponível";

 public DateTime since=DateTime.Now;
 public uint packet;
}
class Devices {
 [StructLayout(LayoutKind.Sequential)] struct Entry { public IntPtr h; public uint type; }
 [StructLayout(LayoutKind.Sequential,Size=32)] struct Info { public uint size,type,vid,pid,version; public ushort page,usage; }
 [StructLayout(LayoutKind.Sequential,Size=16)] struct State {public uint packet; public ushort keys; public byte lt,rt; public short lx,ly,rx,ry;}
 [StructLayout(LayoutKind.Sequential)] struct Battery {public byte type,level;}
 [DllImport("user32.dll",SetLastError=true)] static extern uint GetRawInputDeviceList(IntPtr list,ref uint count,uint size);
 [DllImport("user32.dll",SetLastError=true,EntryPoint="GetRawInputDeviceInfoW",ExactSpelling=true)] static extern uint Data(IntPtr h,uint cmd,ref Info info,ref uint size);
 [DllImport("user32.dll",SetLastError=true,EntryPoint="GetRawInputDeviceInfoW",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern uint PathOf(IntPtr h,uint cmd,StringBuilder name,ref uint size);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sec,uint mode,uint flags,IntPtr template);
 [DllImport("hid.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetProductString(SafeFileHandle h,StringBuilder name,int bytes);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
 [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent,uint node,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int CM_Get_Device_IDW(uint node,StringBuilder id,int len,uint flags);
 [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot,out State state);
 [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint slot,byte dev,out Battery battery);
 internal class Frame {
  public double lx,ly,rx,ry;
  public int lt,rt,buttons;
  public bool ps;
  public static double Axis(int v){return v<0?v/32768.0:v/32767.0;}
  static double Stick(byte b){return (b-127.5)/127.5;}
  public static Frame Sony(byte[] b){
   if(b.Length<10)return null;
   int i=b[0]==1?1:b[0]==17&&b.Length>=78?3:0;
   if(i==0)return null;
   int face=b[i+4],hat=face&15,mid=b[i+5],last=b[i+6];
   int dirs=new int[]{1,3,2,6,4,12,8,9,0,0,0,0,0,0,0,0}[hat];
   return new Frame{ps=true,lx=Stick(b[i]),ly=Stick(b[i+1]),rx=Stick(b[i+2]),ry=Stick(b[i+3]),
    lt=b[i+7],rt=b[i+8],buttons=dirs|(face&240)|((mid&3)<<8)|((mid&240)<<6)|((last&3)<<14)|((mid&12)<<14)};
  }
  public static Frame DualSense(byte[] b){
   if(b==null||b.Length<10)return null;
   if(b[0]==1&&(b.Length==10||b.Length>=78))return Sony(b);
   int o=b[0]==1&&b.Length==64?1:b[0]==49&&b.Length>=78?2:0;
   if(o==0)return null;
   return Sony(new byte[]{1,b[o],b[o+1],b[o+2],b[o+3],b[o+7],b[o+8],b[o+9],b[o+4],b[o+5]});
  }
  public static Frame Xbox(ushort mask,byte left,byte right,short x,short y,short u,short v){
   int dirs=(mask&1)|((mask&8)>>2)|((mask&2)<<1)|((mask&4)<<1);
   return new Frame{lx=Axis(x),ly=-Axis(y),rx=Axis(u),ry=-Axis(v),lt=left,rt=right,
    buttons=dirs|((mask&0xf000)>>8)|(mask&0x300)|((mask&0x20)<<5)|((mask&0x10)<<7)|((mask&0xc0)<<6)};
  }
 }
 internal class Stream {
  public volatile bool stop;
  public volatile Frame latest;
  public volatile int stamp=Environment.TickCount;
  public volatile string problem;
  int hits;
  public int Drain(){return System.Threading.Interlocked.Exchange(ref hits,0);}
  public void Publish(Frame data){
   if(data==null)throw new Exception("Formato HID incompatível. Use F4 para testar pelo Windows.");
   stamp=Environment.TickCount;latest=data;
   // Single producer. Keep even short presses until the next UI refresh.
   int old;
   do{old=hits;}while(System.Threading.Interlocked.CompareExchange(ref hits,old|data.buttons,old)!=old);
  }
  public void Start(string key,bool five){
   var t=new System.Threading.Thread(()=>Run(key,five)){IsBackground=true};t.Start();
  }
  void Run(string key,bool five){
   try{
    if(key.StartsWith("X")){
     uint slot=uint.Parse(key.Substring(1));
     while(!stop){
      State s;if(XInputGetState(slot,out s)!=0)throw new Exception("Controle desconectado. Volte e selecione novamente.");
      Publish(Frame.Xbox(s.keys,s.lt,s.rt,s.lx,s.ly,s.rx,s.ry));System.Threading.Thread.Sleep(5);
     }
     return;
    }
    using(var f=CreateFile(key,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
     if(f.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
     IntPtr pp;var caps=new ushort[32];
     if(!HidD_GetPreparsedData(f,out pp))throw new Exception("Sem acesso ao descritor HID.");
     try{if(HidP_GetCaps(pp,caps)!=0x110000||caps[2]<10||caps[2]>4096)throw new Exception("Formato HID incompatível.");}
     finally{HidD_FreePreparsedData(pp);}
     while(!stop){
      try{var bytes=Packet(f,caps[2]);Publish(five?Frame.DualSense(bytes):Frame.Sony(bytes));}
      catch(System.ComponentModel.Win32Exception ex){if(ex.NativeErrorCode!=995)throw;}
     }
    }
   }catch(Exception ex){problem=ex.Message;}
  }
 }
 class Sample {
  public int attempts;
  public string route,battery="Indisponível",diag="Aguardando leitura";
 }
 [DllImport("hid.dll",ExactSpelling=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle f,out IntPtr ptr);
 [DllImport("hid.dll",ExactSpelling=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr ptr);
 [DllImport("hid.dll",ExactSpelling=true)]static extern int HidP_GetCaps(IntPtr ptr,[Out] ushort[] caps);
 [DllImport("hid.dll",ExactSpelling=true,SetLastError=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetFeature(SafeFileHandle f,[In,Out] byte[] data,int length);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool ReadFile(SafeFileHandle f,IntPtr data,int len,out int read,IntPtr ov);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetOverlappedResult(SafeFileHandle f,IntPtr ov,out int n,bool wait);
 [DllImport("kernel32.dll")]static extern bool CancelIoEx(SafeFileHandle f,IntPtr ov);
 static byte[] Packet(SafeFileHandle f,int length){
  using(var signal=new System.Threading.ManualResetEvent(false)){
   int size=IntPtr.Size*3+8;
   IntPtr ov=Marshal.AllocHGlobal(size+length);
   try{
    Marshal.Copy(new byte[size],0,ov,size);
    Marshal.WriteIntPtr(ov,size-IntPtr.Size,signal.SafeWaitHandle.DangerousGetHandle());
    IntPtr buf=IntPtr.Add(ov,size);int n;
    if(!ReadFile(f,buf,length,out n,ov)){
     int err=Marshal.GetLastWin32Error();
     if(err!=997)throw new System.ComponentModel.Win32Exception(err);
     if(!signal.WaitOne(350))CancelIoEx(f,ov);
     if(!GetOverlappedResult(f,ov,out n,true))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    byte[] bytes=new byte[n];Marshal.Copy(buf,bytes,0,n);return bytes;
   }finally{Marshal.FreeHGlobal(ov);}
  }
 }
 internal static string Decode(byte[] data,ref string route){
  int offset;
  if(data.Length>=78 && data[0]==17){offset=32;if(route=="Via não identificada")route="Bluetooth (provável)";}
  else if(data.Length==64 && data[0]==1 && route!="Bluetooth" && route!="Bluetooth (provável)"){
   offset=30;if(route=="Via não identificada")route="USB (provável)";
  }else return "Indisponível";
  int level=data[offset]&15;bool plugged=(data[offset]&16)!=0;
  if(plugged&&level==11)return "100% • Cheia";
  if(level>10)return "Indisponível";
  string range=level==10?"100%":(level*10)+"–"+(level*10+9)+"%";
  return range+(plugged?" • Carga":"");
 }
 [DllImport("hid.dll",ExactSpelling=true,SetLastError=true)]
 [return:MarshalAs(UnmanagedType.U1)]static extern bool HidD_SetOutputReport(SafeFileHandle h,[In] byte[] bytes,int len);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool WriteFile(SafeFileHandle h,byte[] bytes,int len,out int sent,IntPtr ov);
 internal static byte[] Bar(bool bt,Color color,bool vibrating=false){
  byte[] b=new byte[bt?78:32];int pos=bt?8:6;
  b[0]=(byte)(bt?17:5);
  if(bt){b[1]=0xc4;b[3]=3;}else b[1]=7;
  if(color.IsEmpty)b[bt?3:1]=1;
  if(vibrating){b[pos-2]=117;b[pos-1]=90;}
  b[pos]=color.R;b[pos+1]=color.G;b[pos+2]=color.B;
  if(bt){
   uint crc=0xffffffff;
   for(int i=-1;i<74;i++){
    crc^=i<0?0xa2u:b[i];
    for(int bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1)==1?0xedb88320u:0u);
   }
   Array.Copy(BitConverter.GetBytes(~crc),0,b,74,4);
  }
  return b;
 }
 public static volatile string rgbStatus="";
 internal static string SetBar(string path,Color color,bool vibrating=false){
  using(var f=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero)){
   if(f.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   IntPtr pp;var caps=new ushort[32];
   if(!HidD_GetPreparsedData(f,out pp))throw new Exception("Descritor indisponível");
   try{if(HidP_GetCaps(pp,caps)!=0x110000)throw new Exception("Descritor inválido");}
   finally{HidD_FreePreparsedData(pp);}
   bool bt=caps[2]==547||caps[2]==78;
   if(!bt&&caps[2]!=64)throw new Exception("Perfil HID desconhecido");
   var b=Bar(bt,color,vibrating);int sent;
   if(bt&&HidD_SetOutputReport(f,b,b.Length))return "Bluetooth HID";
   if(WriteFile(f,b,b.Length,out sent,IntPtr.Zero)&&sent==b.Length)return bt?"Bluetooth • WriteFile":"USB HID";
   if(!bt&&HidD_SetOutputReport(f,b,b.Length))return "USB • HID";
   throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  }
 }
 internal static bool WantsFull(string via,int length,byte id,int attempts,bool force){
  return length!=64&&!via.StartsWith("USB")&&(force||(id==1&&attempts<3&&(length==547||length==78||via.StartsWith("Bluetooth"))));
 }
 static Sample Query(string path,string route,bool enhanced,int attempts){
  var s=new Sample{route=route,attempts=attempts};
  try{
   using(var f=CreateFile(path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
    if(f.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    IntPtr pp;var caps=new ushort[32];
    if(!HidD_GetPreparsedData(f,out pp))throw new Exception("Descritor HID indisponível");
    try{if(HidP_GetCaps(pp,caps)!=0x110000)throw new Exception("Formato HID desconhecido");}
    finally{HidD_FreePreparsedData(pp);}
    int length=caps[2];if(length<1||length>4096)throw new Exception("Tamanho de pacote inválido");
    if(route=="Via não identificada"&&(length==547||length==78))s.route="Bluetooth (provável)";
    string status="";
    byte[] data=null;
    if(!enhanced){
     try{data=Packet(f,length);}
     catch(System.ComponentModel.Win32Exception ex){if(ex.NativeErrorCode!=995)throw;}
    }
    byte id=data==null||data.Length==0?(byte)1:data[0];
    if(WantsFull(s.route,length,id,attempts,enhanced)){
     s.attempts++;
     var request=new byte[Math.Max(37,(int)caps[4])];request[0]=2;
     status=HidD_GetFeature(f,request,request.Length)?"Consulta 02 aceita. ":"Consulta 02 recusada. ";
     for(int retry=0;retry<16;retry++){
      data=Packet(f,length);
      if(data.Length>0&&data[0]==17)break;
     }
    }
    if(data==null)data=Packet(f,length);
    if(data.Length==0)throw new Exception("Sem dados");
    if(data[0]==17)s.attempts=0;
    s.battery=Decode(data,ref s.route);
    s.diag=status+"ID 0x"+data[0].ToString("X2")+" • "+data.Length+" bytes • "+s.route+" • "+s.battery;
    if(data[0]==1&&data.Length!=64)s.diag+="\nPacote básico sem bateria. Tentativas automáticas: "+s.attempts+" / 3.";
   }
  }catch(Exception ex){s.diag="Leitura HID: "+ex.Message;}
  return s;
 }
 class Reader {
  public System.Threading.Tasks.Task<Sample> task;
  public DateTime next;
  public Sample last;
 }
 static Dictionary<string,Reader> readers=new Dictionary<string,Reader>();
 static Pad Refresh(Pad p){
  Reader r;
  if(!readers.TryGetValue(p.key,out r))readers[p.key]=r=new Reader();
  if(r.task!=null&&r.task.IsCompleted){r.last=r.task.Result;r.task=null;if(r.last.attempts>0&&r.last.attempts<3)r.next=DateTime.UtcNow;}
  if(r.task==null&&DateTime.UtcNow>=r.next){
   r.next=DateTime.UtcNow.AddSeconds(8);
   r.task=System.Threading.Tasks.Task.Run(()=>Query(p.key,p.route,false,r.last==null?0:r.last.attempts));
  }
  Note("PS4 • "+(r.task!=null?"Consultando…":r.last.diag));
  return new Pad{key=p.key,name=p.name,detail="PS4 compatível   •   "+p.detail.Replace("PS4 compatível   •   ",""),route=r.last==null?p.route:r.last.route,battery=r.last==null?"Consultando…":r.last.battery};
 }
 internal static string Classify(IEnumerable<string> chain){
  bool usb=false,bt=false;
  foreach(string raw in chain){
   string id=raw.ToUpperInvariant();
   if(id=="VIGEMBUS"||id.Contains(@"\VIGEMBUS\")||id.StartsWith(@"ROOT\VIGEMBUS\"))return "Virtual (ViGEm)";
   if(id=="SCPVBUS"||id.Contains(@"\SCPVBUS\"))return "Virtual (ScpVBus)";
   if(id.StartsWith("BTH")||id.Contains("00001124-")||id.Contains("00001812-")||id.Contains("BTHENUM")||id.Contains("BTHLEDEVICE"))bt=true;
   if(id.StartsWith(@"USB\"))usb=true;
  }
  return bt?"Bluetooth":usb?"USB / receptor":"Via não identificada";
 }
 static string Transport(string path){
  var chain=new List<string>{path};
  string[] parts=path.Split(new char[]{'#'});
  if(parts.Length>=4){
   uint node;
   if(CM_Locate_DevNodeW(out node,"HID\\"+parts[1]+"\\"+parts[2],0)==0)
    for(int i=0;i<12;i++){
     var b=new StringBuilder(512);
     if(CM_Get_Device_IDW(node,b,512,0)!=0)break;
     string id=b.ToString();
     chain.Add(id);
     try{
      object svc=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\"+id,"Service",null);
      if(svc is string)chain.Add((string)svc);
     }catch(Exception){ }
     uint next;if(CM_Get_Parent(out next,node,0)!=0)break;node=next;
    }
  }
  return Classify(chain);
 }
 static string Product(string path){
  using(var f=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
   var s=new StringBuilder(256);
   if(!f.IsInvalid && HidD_GetProductString(f,s,512)&&s.Length>0)return s.ToString().Trim();
  }
  return "Controle HID";
 }
 [DllImport("winmm.dll",ExactSpelling=true)] static extern uint joyGetNumDevs();
 [DllImport("winmm.dll",ExactSpelling=true)] static extern uint joyGetPosEx(uint id,ref Joy pos);
 [DllImport("winmm.dll",ExactSpelling=true)] static extern uint joyGetDevCapsW(UIntPtr id,IntPtr data,uint bytes);
 [StructLayout(LayoutKind.Sequential,Size=52)] struct Joy {public uint size,flags;}
 public static volatile string report="Aguardando a primeira leitura.";
 static StringBuilder notes;
 static void Note(string msg){if(notes.Length<1600)notes.AppendLine(msg);}
 static string TryName(Func<string> fn,string fallback){
  try{return fn();}catch(Exception ex){Note(fallback+" • "+ex.GetType().Name+" "+ex.Message);return fallback;}
 }
 static string JoyName(uint id){
  IntPtr mem=Marshal.AllocHGlobal(728);
  try{
   if(joyGetDevCapsW((UIntPtr)id,mem,728)!=0)return "Controle "+(id+1);
   string name=Marshal.PtrToStringUni(IntPtr.Add(mem,4),32).TrimEnd(new char[]{'\0'});
   string driver=Marshal.PtrToStringUni(IntPtr.Add(mem,144),32).TrimEnd(new char[]{'\0'});
   try{
    string root=@"\System\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\";
    foreach(string hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"}){
     string oem=Microsoft.Win32.Registry.GetValue(hive+root+driver+@"\CurrentJoystickSettings","Joystick"+(id+1)+"OEMName",null) as string;
     if(String.IsNullOrEmpty(oem))continue;
     string title=Microsoft.Win32.Registry.GetValue("HKEY_LOCAL_MACHINE"+root+@"OEM\"+oem,"OEMName",null) as string;
     if(!String.IsNullOrWhiteSpace(title))return title;
    }
   }catch(Exception){ }
   return String.IsNullOrWhiteSpace(name)?"Controle "+(id+1):name;
  }finally{Marshal.FreeHGlobal(mem);}
 }
 static List<Pad> Legacy(){
  var list=new List<Pad>();uint n=Math.Min(16u,joyGetNumDevs());
  for(uint i=0;i<n;i++){
   Joy joy=new Joy{size=52,flags=255};
   uint rc=joyGetPosEx(i,ref joy);
   if(rc!=0){if(rc!=165&&rc!=167&&rc!=6)Note("WinMM "+i+" • código "+rc);continue;}
   list.Add(new Pad{key="J"+i,name=TryName(()=>JoyName(i),"Controle "+(i+1)),detail="WinMM   •   Controle "+(i+1),route="Via não identificada"});
  }
  return list;
 }
 static void Raw(List<Pad> old,List<Pad> result,List<Pad> ig){
  uint n=0,size=(uint)Marshal.SizeOf(typeof(Entry));
  if(GetRawInputDeviceList(IntPtr.Zero,ref n,size)==uint.MaxValue)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  n+=4;IntPtr buffer=Marshal.AllocHGlobal(checked((int)(n*size)));
  try{
  uint count=GetRawInputDeviceList(buffer,ref n,size);
  if(count==uint.MaxValue)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  for(int k=0;k<count;k++){
   var e=(Entry)Marshal.PtrToStructure(IntPtr.Add(buffer,k*(int)size),typeof(Entry));
   if(e.type!=2)continue;
   uint len=32;var info=new Info{size=len};
   if(Data(e.h,0x2000000b,ref info,ref len)==uint.MaxValue){Note("HID • erro "+Marshal.GetLastWin32Error());continue;}
   if(info.page!=1||(info.usage!=4&&info.usage!=5&&info.usage!=8))continue;
   len=2048;var b=new StringBuilder((int)len);
   if(PathOf(e.h,0x20000007,b,ref len)==uint.MaxValue){Note("HID • erro "+Marshal.GetLastWin32Error());continue;}
   string path=b.ToString();
   var p=old.Find(x=>x.key==path);
   if(p==null)p=new Pad{key=path,name=TryName(()=>Product(path),"Controle HID"),route=TryName(()=>Transport(path),"Via não identificada"),detail="HID   •   "+info.vid.ToString("X4")+" / "+info.pid.ToString("X4")};
   
   if(info.vid==0x054c&&(info.pid==0x09cc||info.pid==0x05c4))p=Refresh(p);
   if(info.vid==0x054c&&(info.pid==0x0ce6||info.pid==0x0df2)){
    p.detail=(info.pid==0x0ce6?"PS5 • DualSense":"PS5 • DualSense Edge")+" • HID 054C / "+info.pid.ToString("X4");
    Note(p.detail+" • "+p.route);
   }
   p.id=info.vid.ToString("X4")+":"+info.pid.ToString("X4");
   if(path.IndexOf("IG_",StringComparison.OrdinalIgnoreCase)>=0)ig.Add(p);else result.Add(p);
  }
  }finally{Marshal.FreeHGlobal(buffer);}
 }
 public static List<Pad> Read(List<Pad> old){
  notes=new StringBuilder();
  var result=new List<Pad>();var ig=new List<Pad>();var xs=new List<Pad>();var legacy=new List<Pad>();
  bool rawOK=false,joyOK=false;
  try{Raw(old,result,ig);rawOK=true;}catch(Exception ex){Note("Raw Input • "+ex.GetType().Name+" "+ex.Message);}
  try{legacy=Legacy();joyOK=true;}catch(Exception ex){Note("WinMM • "+ex.GetType().Name);}
  try{
  for(uint i=0;i<4;i++){
   State s;if(XInputGetState(i,out s)!=0)continue;
   var p=new Pad{key="X"+i,name="Controle XInput "+(i+1),route="Via não identificada",detail="XInput   •   Jogador "+(i+1),packet=s.packet};
   xs.Add(p);try{Battery bat;
   if(XInputGetBatteryInformation(i,0,out bat)==0){
    if(bat.type==1)p.battery="Alimentação externa";
    if((bat.type==2||bat.type==3)&&bat.level<=3)p.battery=new[]{"Vazia","Baixa","Média","Cheia"}[bat.level];
   }
   }catch(Exception ex){Note("Bateria • "+ex.GetType().Name);}
  }
  }catch(Exception ex){Note("XInput • "+ex.GetType().Name);}
  foreach(var d in ig)Note("Interface XInput • "+d.route);
  Note("HID: "+result.Count+"   IG: "+ig.Count+"   XInput: "+xs.Count+"   WinMM: "+legacy.Count);
  if(xs.Count==1&&ig.Count==1){xs[0].id=ig[0].id;xs[0].name=ig[0].name;xs[0].route=ig[0].route;
   if(xs[0].route.StartsWith("Virtual"))xs[0].battery="Não se aplica";
   if(xs[0].name=="Controller (XBOX 360 For Windows)")xs[0].name="Xbox 360 para Windows";}
  if(xs.Count==0)result.AddRange(ig);
  result.AddRange(xs);
  if(legacy.Count>result.Count){
   Note("Usando lista WinMM.");
   result=legacy;
  }
  if(rawOK)foreach(var k in readers.Keys.ToArray())if(!result.Any(p=>p.key==k))readers.Remove(k);
  foreach(var d in result)Note(d.id+" • "+Bridge.Guess(d));
  report=notes.ToString()+rgbStatus;
  return result.Count==0&&!rawOK&&!joyOK?null:result;
 }
}

class PadLink:Form {
 static readonly Image logo=Image.FromStream(typeof(PadLink).Assembly.GetManifestResourceStream("Glifo.png"));
 Rectangle lightButton=new Rectangle(243,686,145,37);
 Form popup;
 Timer hideAlert=new Timer{Interval=5000};
 HashSet<string> warned=new HashSet<string>();
 internal static bool Low(string battery){
  return battery=="Baixa"||battery=="Vazia"||battery=="0–9%"||battery=="10–19%";
 }
 internal static bool LevelChange(HashSet<string> flags,Pad p){
  if(Low(p.battery))return flags.Add(p.key);
  if(p.battery!="Indisponível"&&p.battery!="Consultando…")flags.Remove(p.key);
  return false;
 }
 class Intro:Form{
  Timer delay=new Timer{Interval=1650};
  public Intro(){
   AutoScaleMode=AutoScaleMode.None;BackColor=C(0x0d101a);DoubleBuffered=true;ShowInTaskbar=false;
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
   using(var g=CreateGraphics()){
    float z=Math.Min(g.DpiX/96f,Math.Min(Screen.PrimaryScreen.WorkingArea.Width/600f,Screen.PrimaryScreen.WorkingArea.Height/380f));
    ClientSize=new Size((int)(560*z),(int)(336*z));
   }
   Click+=(s,e)=>Close();KeyDown+=(s,e)=>Close();
   delay.Tick+=(s,e)=>Close();Shown+=(s,e)=>delay.Start();FormClosed+=(s,e)=>delay.Dispose();
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.ScaleTransform(ClientSize.Width/560f,ClientSize.Height/336f);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var brush=new LinearGradientBrush(new Rectangle(0,0,560,336),C(0x192331),C(0x0d101a),62f))g.FillRectangle(brush,0,0,560,336);
   using(var pen=new Pen(C(0x394254)))g.DrawRectangle(pen,0,0,559,335);
   for(int i=0;i<6;i++)for(int k=0;k<7;k++)using(var b=new SolidBrush(Color.FromArgb(25+i*6,C(0x60f0d2)))){
    g.FillEllipse(b,35+13*i,80+13*k,2,2);g.FillEllipse(b,523-13*i,80+13*k,2,2);
   }
   var state=g.Save();g.TranslateTransform(229,48);g.ScaleTransform(3,3);Gamepad(g,0,0,C(0x60f0d2));g.Restore(state);
   using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
   using(var f=new Font("Segoe UI",49,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("PadLink",f,Brushes.White,new Rectangle(0,133,560,69),fmt);
   using(var p=new Pen(C(0x394254)))g.DrawLine(p,172,224,388,224);
   g.DrawImage(logo,188,244,52,52);TextAt(g,"Glifo Works",249,253,177,19,C(0xe9eaf6),true);
  }
 }
 class Banner:Form{
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}}
  public Banner(string body){
   BackColor=C(0x191d2a);ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
   FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
   float z;using(var g=CreateGraphics())z=g.DpiX/96f;
   int w=(int)(410*z),h=(int)((70+24*body.Split(new[]{'\n'}).Length)*z);
   ClientSize=new Size(w,h);
   var area=Screen.FromPoint(Cursor.Position).WorkingArea;Location=new Point(area.Right-w-18,area.Bottom-h-18);
   Paint+=(sender,e)=>{
    var g=e.Graphics;g.ScaleTransform(z,z);g.DrawImage(logo,14,12,48,48);
    TextAt(g,"PadLink",72,9,270,18,C(0x60f0d2),true);
    TextAt(g,"×",375,8,30,20,C(0xffffff));
    int yy=43;foreach(var text in body.Split(new[]{'\n'})){TextAt(g,text,72,yy,329,14,C(0xf5f6fb));yy+=24;}
    LineStatic(g);
   };
   Click+=(s,e)=>Hide();
  }
  static void LineStatic(Graphics g){using(var pen=new Pen(C(0x60f0d2),6))g.DrawLine(pen,0,0,0,240);}
 }
 void Dismiss(){hideAlert.Stop();if(popup!=null){popup.Dispose();popup=null;}}
 void Notify(string msg){
  Dismiss();
  try{popup=new Banner(msg);popup.Show();hideAlert.Start();}
  catch{try{tray.ShowBalloonTip(5000,"PadLink",msg,ToolTipIcon.Info);}catch{}}
 }
 void SaveAlerts(){try{Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\Glifo\PadLink","Alerts",alerts?1:0);}catch{}}
 internal class Palette {
  public Color active=Color.Empty,original=Color.Empty;
  public Color Choice {get{return !active.IsEmpty?active:original;}}
  public static string Identity(Pad p){return (p.stable!=""?p.stable:p.key)+"|"+p.id;}
  public static string Slot(string identity){using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-","");}
  const string setting=@"HKEY_CURRENT_USER\Software\Glifo\PadLink\OriginalRGB";
  public bool useSDL;
  public string target="";
  const string last=@"HKEY_CURRENT_USER\Software\Glifo\PadLink\ActiveRGB";
  public bool Remember(string id,Color c,string output){
   if(useSDL&&output==""&&target.Length==64){
    try{using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Glifo\PadLink\ActiveRGB",true))if(k!=null)k.DeleteValue(target,false);}catch{}
   }
   active=c;target=output;useSDL=output!="";
   try{
    Microsoft.Win32.Registry.SetValue(last,Slot(id),c.ToArgb().ToString("X8")+"|"+output);
    return true;
   }catch{return false;}
  }
  public static bool HasSDL(){
   try{return Microsoft.Win32.Registry.GetValue(last,"UseSDL",null)!=null;}catch{return false;}
  }
  public static void MarkSDL(){try{Microsoft.Win32.Registry.SetValue(last,"UseSDL",1);}catch{}}
  public static void EraseTest(string id){
   foreach(string name in new[]{"ActiveRGB","OriginalRGB"})
    using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Glifo\PadLink\"+name,true))if(key!=null)key.DeleteValue(Slot(id),false);
  }
  void Load(string id){
   try{
    string value=Microsoft.Win32.Registry.GetValue(last,Slot(id),null) as string;
    if(value==null||value.Length<9||value[8]!='|')return;
    active=Color.FromArgb(Convert.ToInt32(value.Substring(0,8),16));
    target=value.Substring(9);useSDL=target.Length>0;
   }catch{}
  }
  public Palette(string id){
   Load(id);
   try{object v=Microsoft.Win32.Registry.GetValue(setting,Slot(id),null);if(v is int)original=Color.FromArgb((int)v);}catch{}
  }
  public bool Save(string id,Color c){
   original=c;
   try{Microsoft.Win32.Registry.SetValue(setting,Slot(id),c.ToArgb());return true;}catch{return false;}
  }
 }
 readonly Dictionary<string,Palette> colors=new Dictionary<string,Palette>();
 Palette Colors(Pad p){
  var id=Palette.Identity(p);Palette entry;
  if(!colors.TryGetValue(id,out entry))colors[id]=entry=new Palette(id);
  return entry;
 }
 Color[] presets={C(0xff5162),C(0xffb447),C(0x60f0d2),C(0x247dff),C(0xad76ff),C(0xffffff)};
 Rectangle Swatch(int i){return new Rectangle(50+31*i,686,29,37);}
 Rectangle resetLight=new Rectangle(397,686,149,37),saveLight=new Rectangle(554,686,151,37);
 bool restoring,hasSDL=Palette.HasSDL();
 readonly Dictionary<string,int> tries=new Dictionary<string,int>();
 readonly HashSet<int> appliedSDL=new HashSet<int>();
 async void Recall(){
  if(sending||restoring||cut.Enabled||IsDisposed)return;
  restoring=true;
  try{
   tries.Keys.Where(id=>!pads.Any(p=>Palette.Identity(p)==id)).ToList().ForEach(id=>tries.Remove(id));
   foreach(var d in pads.ToArray()){
    if(!DirectLight(d))continue;
    var entry=Colors(d);if(entry.active.IsEmpty||entry.useSDL)continue;
    string id=Palette.Identity(d);int n;tries.TryGetValue(id,out n);
    if(n>=3||d.battery=="Consultando…")continue;
    var col=entry.active;
    tries[id]=n+1;
    try{
     string route=await System.Threading.Tasks.Task.Run(()=>Devices.SetBar(d.key,col));
     tries[id]=3;
     Devices.rgbStatus="Cor recuperada • "+route+" • "+ColorTranslator.ToHtml(col);
    }catch(Exception ex){Devices.rgbStatus="Cor salva • "+ex.Message;}
    if(IsDisposed||sending)return;
   }
   if(hasSDL){
    Bridge.Init();
    var all=Bridge.Connected();
    appliedSDL.RemoveWhere(id=>!all.Any(v=>v.instance==id));
    foreach(var item in all){
     if(appliedSDL.Contains(item.instance))continue;
     var entry=Colors(item);if(entry.active.IsEmpty||!entry.useSDL||entry.target!=Palette.Slot(Palette.Identity(item)))continue;
     if(all.Count(v=>Palette.Identity(v)==Palette.Identity(item))!=1)continue;
     var c=entry.active;
     if(Bridge.Led(item.index,c.R,c.G,c.B)){
      appliedSDL.Add(item.instance);
      Devices.rgbStatus="Cor recuperada • SDL • "+ColorTranslator.ToHtml(c);
     }
    }
   }
  }catch(Exception ex){Devices.rgbStatus="Restaurar RGB • "+ex.Message;}
  finally{restoring=false;}
 }
 int lightInstance=-1;
 bool activeLight;
 internal static bool DirectLight(Pad p){
  return Bridge.AllowLight(p)&&(p.id=="054C:09CC"||p.id=="054C:05C4")&&(p.detail??"").StartsWith("PS4 compatível");
 }
 bool ShowLight(){
  var p=Current();
  return p!=null && (external?activeLight:DirectLight(p)||(lightInstance>=0&&p.id==lightId&&Bridge.AllowLight(p)));
 }
 string lightId="";
 bool sending;
 async void Lighting(int mode=0,Color? preset=null){
  if(restoring||sending||cut.Enabled){notice="Aguarde o fim do comando.";return;}
  var p=Current();if(p==null)return;
  if(!ShowLight())return;
  var palette=Colors(p);var currentFeed=feed;
  bool alternative=(ModifierKeys&Keys.Shift)!=0;
  bool define=mode==2||(mode==1&&palette.original.IsEmpty);
  Color col=mode==1?palette.original:preset??Color.Empty;
  if(define&&MessageBox.Show(this,"Este controle não informa a cor inicial ao PadLink. Escolha a cor original para salvar neste PC e aplicar agora. Depois, use Restaurar cor para voltar a ela.","Definir cor original",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
  if(col.IsEmpty||define){
   Color initial=define?palette.original:palette.Choice;
   using(var dlg=new ColorDialog{AllowFullOpen=true,FullOpen=true,Color=initial.IsEmpty?Color.Blue:initial,CustomColors=new[]{0xD2F060,0xFFA1B6,0x4060FF,0xff8030,0xffffff,0x000000}}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    col=dlg.Color;
   }
  }
  if(feed!=currentFeed||Current()==null||p.key!=selected)return;
  string prefix=define?(palette.Save(Palette.Identity(p),col)?"Original salva • ":"Salva nesta sessão • "):mode==1?"Cor restaurada • ":"";
  bool direct=!external&&p.detail.StartsWith("PS4 compatível")&&!alternative;
  if(direct){
   sending=true;notice="Enviando cor por HID…";Invalidate();
   try{
    string channel=await System.Threading.Tasks.Task.Run(()=>Devices.SetBar(p.key,col));
    if(palette.useSDL)foreach(var entry in colors)if(Palette.Slot(entry.Key)==palette.target)entry.Value.active=Color.Empty;
    bool saved=palette.Remember(Palette.Identity(p),col,"");
    tries[Palette.Identity(p)]=3;
    if(!saved)prefix="Só nesta sessão • ";
    Devices.rgbStatus="Luz • "+channel+" • "+ColorTranslator.ToHtml(col);
    if(feed==currentFeed&&!IsDisposed){notice=prefix+Devices.rgbStatus;Invalidate();}
    return;
   }catch(Exception ex){Devices.rgbStatus="Luz HID • "+ex.Message+" • Tentando SDL";}finally{sending=false;}
   if(IsDisposed||feed!=currentFeed)return;
  }
  Action<int> set=i=>{
   if(feed!=currentFeed||p.key!=selected)return;
   try{
    bool ok=Bridge.Led(i,col.R,col.G,col.B);
    if(ok){
     var output=Bridge.Output(i);string sid=Palette.Identity(output);
     var hash=Palette.Slot(sid);hasSDL=true;Palette.MarkSDL();appliedSDL.Add(output.instance);
     bool saved=Colors(output).Remember(sid,col,hash);
     if(!palette.Remember(Palette.Identity(p),col,hash)||!saved)prefix="Só nesta sessão • ";
    }
    notice=ok?prefix+"Cor enviada via SDL   "+ColorTranslator.ToHtml(col):"RGB indisponível neste modo ou controle.";Devices.rgbStatus=(direct?Devices.rgbStatus+" • ":"")+notice;
   }catch(Exception ex){notice=ex.Message;}
   Invalidate();
  };
  if(external)set(-1);
  else if(!DirectLight(p)){
   try{
    Bridge.Init();
    var match=Bridge.Connected().FirstOrDefault(v=>v.instance==lightInstance&&v.id==p.id);
    if(match!=null)set(match.index);else{lightInstance=-1;Invalidate();}
   }catch{lightInstance=-1;Invalidate();}
  }
  else try{Bridge.Choose(p,this,set,false);}catch(Exception ex){notice=ex.Message;}
 }
 Devices.Stream feed;
 string selected;Pad separate;
 Timer refresh=new Timer{Interval=25};
 Devices.Frame frame;
 int seen;
 static readonly string[] sony={"↑","→","↓","←","□","×","○","△","L1","R1","Share","Options","L3","R3","PS","Touch","L2","R2"};
 static readonly string[] xbox={"↑","→","↓","←","A","B","X","Y","LB","RB","Back","Start","LS","RS"};
 string result="";
 System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
 double[] peak=new double[2],sum=new double[2];
 int samples;
 static readonly string[] models={"Genérico","PS1 • DualShock","PS2 • DualShock 2","PS3 • DualShock 3","PS4 • DualShock 4","PS5 • DualSense","Xbox clássico","Xbox 360","Xbox One","Xbox Series","Nintendo Switch Pro","8BitDo • clássico","GameSir • assimétrico","Redragon • simétrico"};
 readonly Dictionary<string,int> manual=new Dictionary<string,int>();
 static readonly string[] nintendo={"↑","→","↓","←","B","A","Y","X","L","R","−","+","L3","R3"};
 Rectangle sourceBoxHome=new Rectangle(750,723,178,32);
 Rectangle modelBox=new Rectangle(532,20,194,38),sourceBox=new Rectangle(32,738,155,32),pulseBox=new Rectangle(720,686,187,37);
 int mode,zone=10;
 bool gallery;
 string notice="";
 int Motor=-1;
 Timer cut=new Timer{Interval=460};
 internal class Sweep {
  public double[] radius=new double[32];
  public void Add(double x,double y){
   double r=Math.Sqrt(x*x+y*y);if(r<.4)return;
   int k=(int)Math.Floor((Math.Atan2(y,x)+Math.PI)*16/Math.PI)%32;
   radius[k]=Math.Max(r,radius[k]);
  }
  public string Summary(){
   int count=radius.Count(r=>r>0);
   return count==32?"erro "+(radius.Average(r=>Math.Abs(r-1))*100).ToString("0.0")+"%":count+" / 32 setores";
  }
 }
 Sweep[] circles={new Sweep(),new Sweep()};
 void ResetTests(){seen=0;if(feed!=null)feed.Drain();watch.Reset();result=notice="";circles=new[]{new Sweep(),new Sweep()};}
 int Style(Pad p){
  if(p==null)return 0;
  int value;return manual.TryGetValue(p.key+"|"+p.id,out value)?value:Bridge.Model(p);
 }
 Pad Current(){return separate??pads.Find(v=>v.key==selected);}
 readonly System.Threading.ManualResetEventSlim cancelPulse=new System.Threading.ManualResetEventSlim(false);
 void StopPulse(){
  cancelPulse.Set();
  cut.Stop();
  if(Motor>=0){uint speed=0;Bridge.XInputSetState((uint)Motor,ref speed);Motor=-1;}
  if(Bridge.Active&&!external)Bridge.Close();
 }
 bool external;
 internal static void RunPulse(Action<bool> send,Action pause){
  try{send(true);pause();}finally{
   try{send(false);}catch{System.Threading.Thread.Sleep(35);send(false);}
  }
 }
 async void Vibrate(){
  if(restoring||sending||cut.Enabled){notice="Aguarde o fim do comando.";return;}
  var pad=Current();if(pad==null)return;
  Color chosen=Colors(pad).Choice;
  if(!external&&pad.detail.StartsWith("PS4 compatível")&&(ModifierKeys&Keys.Shift)==0&&!watch.IsRunning){
   var owner=feed;sending=true;notice="Vibrando • 450 ms";
   try{
    cancelPulse.Reset();
    var done=new System.Threading.Tasks.TaskCompletionSource<bool>();
    var worker=new System.Threading.Thread(()=>{
     try{RunPulse(on=>Devices.SetBar(pad.key,chosen,on),()=>cancelPulse.Wait(450));done.SetResult(true);}
     catch(Exception ex){done.SetException(ex);}
    }){IsBackground=false};
    worker.Start();
    await done.Task;
    if(!IsDisposed&&feed==owner)notice=chosen.IsEmpty?"Pulso enviado sem alterar o LED.":"Pulso concluído • "+ColorTranslator.ToHtml(chosen);
    return;
   }catch(Exception ex){
    Devices.rgbStatus="Vibração HID • "+ex.Message;
    if(IsDisposed||owner!=feed)return;
   }finally{sending=false;}
  }

  if(watch.IsRunning){notice="Aguarde o fim do teste de drift.";return;}
  StopPulse();notice="Vibração indisponível neste modo.";
  try{
   if(!external&&selected.StartsWith("X")){
    uint speed=0x68005400;int slot=int.Parse(selected.Substring(1));
    if(Bridge.XInputSetState((uint)slot,ref speed)==0){Motor=slot;notice="Pulso enviado • 450 ms";cut.Start();}
   }else if(external){
    if(Bridge.Pulse(chosen)){notice="Pulso enviado • 450 ms";cut.Start();}
   }else{
    string key=selected;
    Bridge.Choose(Current(),this,i=>{
     if(feed==null||selected!=key||external)return;
     try{Bridge.Open(i);if(Bridge.Pulse(chosen))notice="Pulso enviado • 450 ms";cut.Start();}
     catch(Exception ex){notice=ex.Message;Bridge.Close();}
    },false);
   }
  }catch(Exception ex){notice=ex.Message;}
 }
 void Extra(){
  try{Bridge.Choose(new Pad(),this,i=>{
   try{
    ExitLab();separate=Bridge.Description(i);selected=separate.key;
    feed=new Devices.Stream();refresh.Start();Bridge.Open(i);external=true;activeLight=Bridge.ActiveLight();
   }catch(Exception ex){ExitLab();MessageBox.Show(this,ex.Message);}
  },true);}catch(Exception ex){MessageBox.Show(this,ex.Message);}
 }
 void ConnectSDL(Pad p,bool force){
  if(p==null)return;
  try{Bridge.Choose(p,this,i=>{
   if(feed==null||selected!=p.key)return;
   try{
    ExitLab();selected=p.key;feed=new Devices.Stream();refresh.Start();
    if(force){separate=Bridge.Description(i);selected=separate.key;}
    Bridge.Open(i);external=true;activeLight=Bridge.ActiveLight();
   }catch(Exception ex){Bridge.Close();feed.problem=ex.Message;}
  },force);}catch(Exception ex){feed.problem=ex.Message;}
 }
 Rectangle Tile(int i){return new Rectangle(32+i%5*181,143+i/5*169,172,156);}
 void Gallery(Graphics g){
  var p=Current();
  TextAt(g,"Biblioteca de controles",32,80,490,23,fg,true);
  TextAt(g,"Escolha o desenho. A entrada continua a mesma.",32,110,590,14,dim);
  for(int i=0;i<=models.Length;i++){
   var r=Tile(i);int m=i==0?Bridge.Model(p):i-1;
   bool active=p!=null&&(manual.ContainsKey(p.key+"|"+p.id)?i==Style(p)+1:i==0);
   PanelAt(g,r,active?mint:r.Contains(hot)?blue:edge);
   Render(g,r.X+86,r.Y+55,.61f,m,null);
   LabelBox(g,new Rectangle(r.X+4,r.Y+114,164,32),i==0?"Automático":models[m],active?mint:panel,active?BackColor:fg,12);
  }
  TextAt(g,"Perfil sugerido   •   "+Bridge.Guess(p)+"     "+(p==null?"":p.id),34,656,890,15,blue,true);
 }
 void Render(Graphics g,int x,int y,float scale,int m,Devices.Frame live){
  bool ps=m>=1&&m<=5;
  var f=live;
  if(live!=null&&live.ps!=ps){
   int b=live.buttons;
   int face=ps?((b&64)>>2)|((b&48)<<1):((b&16)<<2)|((b&96)>>1);
   f=new Devices.Frame{lx=live.lx,ly=live.ly,rx=live.rx,ry=live.ry,lt=live.lt,rt=live.rt,buttons=(b&~112)|face,ps=ps};
  }
  Controller(g,x,y,scale,ps,ps?mint:blue,f,m==5,m);
 }
 Rectangle TabAt(int i){return new Rectangle(49+163*i,575,156,33);}
 Rectangle minus=new Rectangle(731,620,48,38),plus=new Rectangle(855,620,48,38);
 void ToolsPanel(Graphics g){
  PanelAt(g,new Rectangle(32,562,896,173),edge);
  string[] tabs={"Drift","Circularidade","Zona morta"};
  for(int i=0;i<3;i++)ActionBox(g,TabAt(i),tabs[i],i==mode?mint:dim,i==mode);
  TextAt(g,mode==0?"Repouso   /   5 s":mode==1?"Gire até o limite.":"Simulação local",737,575,177,13,dim);
  if(mode==0){
   string s=watch.IsRunning?(watch.ElapsedMilliseconds<1000?"Solte os analógicos…":"Medindo…  "+Math.Max(0,6-watch.Elapsed.TotalSeconds).ToString("0.0")+" s"):result;
   TextAt(g,s==""?"Solte os analógicos e inicie a medição de 5 segundos.":s,52,621,651,15,s==""?dim:mint);
   if(watch.IsRunning)Box(g,new Rectangle(56,654,Math.Max(6,(int)(600*Math.Min(1,watch.Elapsed.TotalSeconds/6))),6),mint,6);
   ActionBox(g,drift,watch.IsRunning?"Recomeçar":"Medir drift",mint,true);
  }else if(mode==1){

   TextAt(g,"Esquerdo   •   "+circles[0].Summary(),51,621,416,16,mint,true);
   TextAt(g,"Direito   •   "+circles[1].Summary(),478,621,433,16,blue,true);
  }else{
   ActionBox(g,minus,"−",fg);ActionBox(g,plus,"+",fg);
   TextAt(g,zone+"%",795,624,62,15,mint,true);
   TextAt(g,"Simulação local   •   mova devagar a partir do centro",51,620,645,15,fg);
  }
  Line(g,edge,51,674,908,674);
  var pal=ShowLight()?Colors(Current()):null;
  if(pal!=null){
  for(int i=0;i<presets.Length;i++){
   var box=Swatch(i);Dot(g,presets[i],box.X+13,704,9);
   if(box.Contains(hot)||pal!=null&&pal.active.ToArgb()==presets[i].ToArgb())Ring(g,fg,box.X+13,704,12,1.5f);
  }
  ActionBox(g,lightButton,"Luz RGB",fg);
  if(pal!=null&&!pal.active.IsEmpty){Dot(g,pal.active,262,704,6);Ring(g,dim,262,704,6);}
  ActionBox(g,resetLight,"Restaurar cor",mint);
  ActionBox(g,saveLight,"Definir original",fg);
  }else TextAt(g,"Vibração   •   pulso de 0,45 s",51,695,630,16,dim);
  ActionBox(g,sourceBox,"Entrada SDL  ›",blue);ActionBox(g,pulseBox,sending||cut.Enabled?"Aguarde…":"Testar vibração",blue);
  string caption=pal!=null&&!pal.active.IsEmpty?"Cor salva neste PC   •   "+ColorTranslator.ToHtml(pal.active):"Esc   Voltar ao painel";
  TextAt(g,notice!=""?notice:external?Bridge.input:caption,208,741,721,13,dim);
 }
 static bool Supported(Pad p){return true;}
 void WindowsTest(){
  try{System.Diagnostics.Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"control.exe"),"joy.cpl");}
  catch{MessageBox.Show("Abra o menu Executar com Win + R e digite joy.cpl.");}
 }
 void ExitLab(){
  lightInstance=-1;activeLight=false;lightId="";
  separate=null;StopPulse();Bridge.Close();external=false;gallery=false;mode=0;ResetTests();
  if(feed!=null)feed.stop=true;
  refresh.Stop();feed=null;frame=null;seen=0;watch.Reset();result="";Invalidate();
 }
 void EnterLab(Pad p){
  ExitLab();
  if(p==null||!Supported(p)){WindowsTest();return;}
  selected=p.key;feed=new Devices.Stream();refresh.Start();
  if(!DirectLight(p)&&(p.key.StartsWith("X")||p.detail.StartsWith("PS5"))){
   lightId=p.id;lightInstance=Bridge.LightInstance(p);
  }
  if(p.key.StartsWith("X")||p.detail.StartsWith("PS4")||p.detail.StartsWith("PS5"))feed.Start(selected,p.detail.StartsWith("PS5"));
  else ConnectSDL(p,false);
 }
 void NextPad(){
  if(separate!=null){Extra();return;}
  var choices=pads.Where(Supported).ToList();
  if(choices.Count>0)EnterLab(choices[(choices.FindIndex(p=>p.key==selected)+1)%choices.Count]);
  else ExitLab();
 }
 void Drift(){
  if(frame==null||feed.problem!=null)return;
  if(restoring||sending||cut.Enabled){result="Aguarde o fim da vibração.";return;}
  if(external&&Bridge.RawLabels!=null&&Bridge.axes<4){result="São necessários dois pares de eixos para este teste.";return;}
  peak=new double[2];sum=new double[2];samples=0;result="";watch.Restart();
 }
 void Measure(double x,double y,int n){
  double value=Math.Sqrt(x*x+y*y)*100;
  peak[n]=Math.Max(peak[n],value);sum[n]+=value;
 }
 void UpdateLab(){
  if(feed==null)return;
  if(external&&feed.problem==null)try{feed.Publish(Bridge.Poll());}catch(Exception ex){feed.problem=ex.Message;}
  frame=feed.latest;seen|=feed.Drain();
  if(unchecked((uint)(Environment.TickCount-feed.stamp))>1000){
   feed.stop=true;if(feed.problem==null)feed.problem="Leitura interrompida. Reconecte ou troque de controle.";
  }
  if(feed.problem!=null){frame=null;watch.Reset();result="";}
  if(!gallery&&mode==1&&frame!=null){
   circles[0].Add(frame.lx,frame.ly);circles[1].Add(frame.rx,frame.ry);
  }
  if(watch.IsRunning&&frame!=null){
   long ms=watch.ElapsedMilliseconds;
   if(ms>=1000){Measure(frame.lx,frame.ly,0);Measure(frame.rx,frame.ry,1);samples++;}
   if(ms>=6000){
    watch.Stop();
    result=samples<30?"Poucas leituras. Repita o teste.":String.Format("Média / pico     E   {0:0.0}% / {1:0.0}%     D   {2:0.0}% / {3:0.0}%",sum[0]/samples,peak[0],sum[1]/samples,peak[1]);
   }
  }
  Invalidate();
 }
 void LabelBox(Graphics g,Rectangle r,string label,Color bg,Color ink,int size=14){
  Box(g,r,bg,14);
  using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(ink))
  using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
   g.DrawString(label,f,b,r,fmt);
 }
 Color edge=C(0x303649),soft=C(0x22283a),pink=C(0xff8ca9);
 Point hot=new Point(-1,-1);
 Rectangle back=new Rectangle(32,20,108,38),change=new Rectangle(738,20,190,38),drift=new Rectangle(726,598,178,44),clear=new Rectangle(774,377,130,32);
 Rectangle prev=new Rectangle(838,86,40,34),next=new Rectangle(888,86,40,34),bell=new Rectangle(770,20,158,38);
 Rectangle Card(int j){return new Rectangle(32+456*j,135,440,316);}
 void Line(Graphics g,Color c,float x,float y,float a,float b,float w=1){using(var p=new Pen(c,w))g.DrawLine(p,x,y,a,b);}
 void Dot(Graphics g,Color c,float x,float y,float r){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 void Ring(Graphics g,Color c,float x,float y,float r,float w=1){using(var p=new Pen(c,w))g.DrawEllipse(p,x-r,y-r,r*2,r*2);}
 void PanelAt(Graphics g,Rectangle r,Color stroke){
  Box(g,r,panel,32);using(var p=new Pen(stroke))using(var path=Round(r,32))g.DrawPath(p,path);
 }
 void ActionBox(Graphics g,Rectangle r,string s,Color ink,bool primary=false){
  LabelBox(g,r,s,r.Contains(hot)?(primary?fg:C(0x343d56)):(primary?ink:soft),primary?BackColor:ink);
 }
 void Glow(Graphics g,int x,int y,Color c){
  using(var path=new GraphicsPath()){
   path.AddEllipse(x-207,y-86,414,172);
   using(var b=new PathGradientBrush(path)){b.CenterColor=Color.FromArgb(88,c);b.SurroundColors=new[]{Color.FromArgb(0,c)};g.FillPath(b,path);}
  }
 }
 void Controller(Graphics g,int x,int y,float scale,bool ps,Color ink,Devices.Frame f=null,bool five=false,int m=4){
  var save=g.Save();g.TranslateTransform(x,y+6);g.ScaleTransform(scale*.69f,scale*.69f);
  Color paper=C(0xf6f8fc),black=C(0x131724);
  int mask=f==null?0:f.buttons;
  Func<int,Color> key=i=>(mask&(1<<i))!=0?ink:paper;
  using(var pen=new Pen(black,2.4f)){
   pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
   Action<int,int,int,int,int,Color> rect=(a,b,w,h,d,col)=>{
    var r=new Rectangle(a,b,w,h);Box(g,r,col,d);
    using(var path=Round(r,d))g.DrawPath(pen,path);
   };
   Action<float,float,float,Color> circle=(a,b,r,col)=>{Dot(g,col,a,b,r);Ring(g,black,a,b,r,2.3f);};
   for(int i=0;i<2;i++){
    int xx=i==0?-100:100;
    rect(xx-23,-100,46,22,20,f!=null&&(i==0?f.lt:f.rt)>0?ink:paper);
    rect(xx-29,-92,58,19,17,key(8+i));
   }
   if(m>=1&&m<=3||m==11||m==13){
    rect(-124,-72,248,109,60,paper);
    for(int side=-1;side<=1;side+=2){
     var saved=g.Save();g.ScaleTransform(side,1);
     using(var wing=new GraphicsPath()){
      wing.AddBezier(55,26,72,56,90,106,127,95);
      wing.AddBezier(127,95,171,86,147,29,142,-37);
      wing.AddBezier(142,-37,133,-83,70,-79,55,26);
      using(var b=new SolidBrush(paper))g.FillPath(b,wing);g.DrawPath(pen,wing);
     }
     if(m!=11)g.DrawBezier(pen,80,66,100,88,139,83,151,60);
     g.Restore(saved);
    }
    rect(-37,-79,74,39,6,paper);
    using(var font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var brush=new SolidBrush(black))
    using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     g.DrawString(new[]{"","PS1","PS2","PS3"}[m<=3?m:0]+(m==11?"8BitDo":m==13?"RD":""),font,brush,0,-60,fmt);
    rect(-38,-29,16,9,3,key(10));rect(21,-29,16,9,3,key(11));
    if(m==1)rect(-9,-13,18,9,5,paper);else circle(0,-9,m==3?12:9,key(14));
    if(m==2||m==13)Dot(g,Color.Crimson,0,7,3);
    if(m==3)for(int k=-2;k<=2;k++)Dot(g,black,6*k,-31,2);
   }else
   using(var path=new GraphicsPath()){
    if(ps&&!five){
     path.AddBezier(-127,-85,-102,-96,-80,-92,-70,-86);
     path.AddLine(-70,-86,70,-86);path.AddBezier(70,-86,80,-92,102,-96,127,-85);
     path.AddBezier(127,-85,155,-19,182,72,146,95);
     path.AddBezier(146,95,112,119,91,76,74,33);
     path.AddLine(74,33,-74,33);
     path.AddBezier(-74,33,-91,76,-112,119,-146,95);
     path.AddBezier(-146,95,-182,72,-155,-19,-127,-85);
    }else{
     path.AddBezier(-122,-83,-97,-100,-55,-84,0,-84);
     path.AddBezier(0,-84,55,-84,97,-100,122,-83);
     path.AddBezier(122,-83,151,-60,177,65,151,92);
     path.AddBezier(151,92,124,117,96,64,74,39);
     path.AddBezier(74,39,37,26,-37,26,-74,39);
     path.AddBezier(-74,39,-96,64,-124,117,-151,92);
     path.AddBezier(-151,92,-177,65,-151,-60,-122,-83);
    }
    path.CloseFigure();using(var fill=new SolidBrush(paper))g.FillPath(fill,path);g.DrawPath(pen,path);
   }
   if(!(m>=1&&m<=3||m==11||m==13)){
   if(ps&&!five){
    g.DrawBezier(pen,-162,51,-142,80,-107,79,-88,69);
    g.DrawBezier(pen,162,51,142,80,107,79,88,69);
   }
   if(ps){
    if(five){
     using(var body=new GraphicsPath()){
      body.AddBezier(-78,35,-107,1,-65,-11,-64,-83);
      body.AddLine(-64,-83,64,-83);body.AddBezier(64,-83,65,-11,107,1,78,35);
      body.AddBezier(78,35,42,23,-42,23,-78,35);
      using(var fill=new SolidBrush(C(0xdde2ee)))g.FillPath(fill,body);g.DrawPath(pen,body);
     }
     using(var touch=new GraphicsPath()){
      touch.AddBezier(-61,-82,-60,-22,-46,-21,-34,-21);
      touch.AddLine(-34,-21,34,-21);
      touch.AddBezier(34,-21,46,-21,60,-22,61,-82);touch.CloseFigure();
      using(var fill=new SolidBrush(key(15)))g.FillPath(fill,touch);g.DrawPath(pen,touch);
     }rect(-11,22,22,6,6,paper);
    }else rect(-54,-91,108,65,12,key(15));
    for(int i=0;i<2;i++)rect((i==0?-1:1)*(five?70:62)-5,-78,10,18,10,key(i+10));
    for(int row=0;row<3;row++)for(int i=0;i<4-row;i++)Dot(g,black,(2*i-3+row)*4,-18+5*row,2);
    circle(0,13,12,key(14));using(var font=new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel))using(var brush=new SolidBrush(black))using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString("PS",font,brush,0,13,fmt);
   }else{
    if(m==10){rect(-27,-67,20,26,10,paper);rect(7,-67,20,26,10,paper);Dot(g,black,-17,-59,3);Dot(g,black,17,-51,3);}
    else if(m==0||m==12){rect(-21,-68,42,19,9,paper);if(m==12)for(int k=-1;k<=1;k++)Line(g,black,k*8-3,-53,k*8+3,-64,3);}
    else{
     int cy=m==7?-41:-57;
     circle(0,cy,m==6?24:17,paper);Line(g,black,-9,cy-10,9,cy+10,4);Line(g,black,9,cy-10,-9,cy+10,4);
     if(m==9)rect(-10,-20,20,9,8,paper);
     if(m==7)Ring(g,black,0,cy,21);
     if(m==6){Dot(g,black,55,-73,6);Ring(g,black,75,-73,6,2);}
    }
    for(int i=0;i<2;i++){
     int cx=i==0?-33:33;circle(cx,-38,9,key(10+i));
     for(int k=-1;k<=1;k++)Line(g,black,cx-5,-38+k*4,cx+5,-38+k*4,1.5f);
    }
   }
   }
   for(int j=0;j<2;j++)if((mask&(256<<j))!=0)rect((j==0?-100:100)-22,-90,44,9,8,ink);
   bool symmetric=ps||m==11||m==13;int dx=symmetric?-101:-48,dy=symmetric?-40:2;
   circle(dx,dy,ps?37:31,paper);
   if(m==9){
    for(int sign=-1;sign<=1;sign+=2){
     Line(g,black,dx+sign*11,dy-28,dx+sign*11,dy+28,2);
     Line(g,black,dx-28,dy+sign*11,dx+28,dy+sign*11,2);
    }
    for(int i=0;i<4;i++)if((mask&(1<<i))!=0)Dot(g,ink,dx+(i==1?20:i==3?-20:0),dy+(i==0?-20:i==2?20:0),7);
   }else for(int i=0;i<4;i++){
    var t=g.Save();g.TranslateTransform(dx,dy);g.RotateTransform(i*90);if(!ps)g.ScaleTransform(.82f,.82f);
    using(var arm=new GraphicsPath()){
     arm.AddBezier(-10,-27,-9,-32,9,-32,10,-27);arm.AddLine(10,-27,9,-14);arm.AddLine(9,-14,0,-5);arm.AddLine(0,-5,-9,-14);arm.CloseFigure();
     using(var fill=new SolidBrush(key(i)))g.FillPath(fill,arm);g.DrawPath(pen,arm);
    }
    g.Restore(t);
   }
   for(int i=0;i<2;i++){
    float cx=i==0?(symmetric?-50:-102):50,cy=i==0&&!symmetric?-40:6;
    circle(cx,cy,31,paper);
    if(f!=null){cx+=(float)(i==0?f.lx:f.rx)*10;cy+=(float)(i==0?f.ly:f.ry)*10;}
    circle(cx,cy,20,key(12+i));Ring(g,black,cx,cy,13,2);
   }
   if(ps)circle(101,-40,37,paper);
   for(int i=0;i<4;i++){
    int a=101+(i==0?-22:i==2?22:0),b=-40+(i==1?22:i==3?-22:0);
    int bit=ps?i:new[]{2,0,1,3}[i];
    circle(a,b,ps?11:13,key(bit+4));
    if(!ps){
     using(var font=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel))
     using(var brush=new SolidBrush(black))
     using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString((m==10||m==11?nintendo:xbox)[bit+4],font,brush,a,b,fmt);
    }else if(i==0)g.DrawRectangle(pen,a-6,b-6,12,12);
    else if(i==1){g.DrawLine(pen,a-6,b-6,a+6,b+6);g.DrawLine(pen,a+6,b-6,a-6,b+6);}
    else if(i==2)Ring(g,black,a,b,7,2);
    else g.DrawPolygon(pen,new[]{new Point(a,b-8),new Point(a+7,b+5),new Point(a-7,b+5)});
   }
  }
  g.Restore(save);
 }
 void Header(Graphics g){
  Line(g,edge,32,75,928,75);
  if(feed!=null){
   var p=Current();
   ActionBox(g,back,"‹   Voltar",fg);
   TextAt(g,p==null?"Desconectado":p.name,162,9,358,22,fg,true);
   TextAt(g,p==null?"":p.detail,163,39,358,13,dim);
   ActionBox(g,modelBox,gallery?"Fechar biblioteca":models[Style(p)]+"  ▾",mint);
   ActionBox(g,change,pads.Count(Supported)>1?"Trocar controle   ›":"Reconectar",blue);return;
  }
  Gamepad(g,35,24,mint);TextAt(g,"PadLink",82,15,142,27,fg,true);
  g.DrawImage(logo,211,16,44,44);TextAt(g,"Glifo Works",260,24,112,14,dim,true);
  Dot(g,error?pink:mint,591,39,4);TextAt(g,error?"Reconectando":"Monitor ativo",602,25,162,14,dim);
  Box(g,bell,bell.Contains(hot)?soft:panel,22);TextAt(g,"Avisos",789,25,78,14,fg,true);
  Box(g,new Rectangle(865,28,43,22),alerts?mint:dim,22);Dot(g,BackColor,alerts?897:876,39,8);
 }
 void DrawCard(Graphics g,Pad p,int j){
  var r=Card(j);int x=r.X;bool ps=p.detail.StartsWith("PS");
  Color ink=ps?mint:blue;
  PanelAt(g,r,r.Contains(hot)?ink:edge);
  Dot(g,error?pink:ink,x+25,166,4);
  TextAt(g,p.name,x+36,149,274,19,fg,true);
  Color savedColor=Bridge.AllowLight(p)?Colors(p).active:Color.Empty;
  if(!savedColor.IsEmpty){Dot(g,savedColor,x+309,166,7);Ring(g,dim,x+309,166,7);}
  TextAt(g,(p.id==""?p.detail:p.id+"   •   Perfil: "+Bridge.Guess(p)),x+20,179,390,13,dim);
  LabelBox(g,new Rectangle(x+328,151,94,28),p.since.ToString("HH:mm:ss"),soft,ink,13);
  Glow(g,x+220,284,ink);
  for(int a=-11;a<=11;a++)for(int b=-3;b<=3;b++)if(Math.Abs(a)>7)Dot(g,Color.FromArgb(53,ink),x+220+a*16,282+b*16,1);
  Render(g,x+220,276,1.07f,Style(p),null);
  Line(g,edge,x+20,366,x+420,366);
  TextAt(g,p.route,x+19,376,236,15,fg,true);
  int level;
  bool numeric=p.battery.Contains("%")&&Char.IsDigit(p.battery[0]);
  if(numeric&&Int32.TryParse(p.battery.Split(new char[]{'–','%'})[0],out level)){
   Box(g,new Rectangle(x+22,409,27,13),ink,6);Box(g,new Rectangle(x+24,411,23,9),panel,4);
   Box(g,new Rectangle(x+50,413,3,5),ink,2);
   if(level>0)Box(g,new Rectangle(x+25,412,Math.Max(2,21*level/100),7),ink,2);
   TextAt(g,p.battery,x+59,402,189,14,ink,true);
  }else TextAt(g,p.battery,x+19,402,225,14,ink,true);
  LabelBox(g,new Rectangle(x+251,388,168,40),Supported(p)?"Testar controle   ›":"Teste do Windows",r.Contains(hot)?fg:ink,BackColor);
 }
 void Home(Graphics g){
  TextAt(g,"Meus controles",30,84,230,23,fg,true);
  LabelBox(g,new Rectangle(245,89,39,27),pads.Count.ToString(),soft,mint);
  if(pads.Count>2){
   ActionBox(g,prev,"‹",fg);ActionBox(g,next,"›",fg);TextAt(g,(page+1)+" / "+((pads.Count+1)/2),761,89,72,14,dim);
  }
  if(pads.Count==0){
   PanelAt(g,new Rectangle(32,135,896,316),edge);Glow(g,480,248,mint);Controller(g,480,236,1,true,mint);
   TextAt(g,error?"Falha de leitura. Pressione F2.":"Conecte seu primeiro controle",317,331,480,19,fg,true);
   TextAt(g,"Use Bluetooth, cabo ou receptor USB.",332,369,420,15,dim);
  }else{
   for(int j=0;j<2&&page*2+j<pads.Count;j++)DrawCard(g,pads[page*2+j],j);
   if(page*2+1==pads.Count){
    var r=Card(1);PanelAt(g,r,edge);Ring(g,edge,708,244,30,2);
    Line(g,dim,697,244,719,244,2);Line(g,dim,708,233,708,255,2);
    TextAt(g,"Aguardando outro controle",583,291,332,17,fg,true);
    TextAt(g,"A detecção é automática.",608,324,311,14,dim);
   }
  }
  PanelAt(g,new Rectangle(32,469,896,237),edge);
  TextAt(g,"Atividade da sessão",52,482,410,19,fg,true);
  TextAt(g,"Últimos eventos",775,485,151,13,dim);
  if(log.Count==0)TextAt(g,"As conexões e desconexões aparecerão aqui.",52,543,720,15,dim);
  for(int i=0;i<log.Count;i++){
   string s=log[i];int y=528+43*i;bool off=s[8]=='-';
   Dot(g,off?pink:mint,65,y+14,4);
   TextAt(g,off?"Desconectado":"Conectado",81,y,159,14,off?pink:mint,true);
   int k=s.IndexOf('•');TextAt(g,s.Substring(k+1).Trim(),242,y,536,14,fg);
   TextAt(g,s.Substring(0,8),814,y,90,14,dim);
   if(i<log.Count-1)Line(g,soft,54,y+35,907,y+35);
  }
  
  TextAt(g,"PadLink 1.0.1     •     Glifo Works",31,726,650,14,dim);
  ActionBox(g,sourceBoxHome,"F5   Mais controles",blue);
 }
 void Plot(Graphics g,int x,double a,double b,Color ink,bool left){
  int y=216;
  TextAt(g,external&&Bridge.RawLabels!=null?(left?"Eixos 1 e 2":"Eixos 3 e 4"):left?"Analógico esquerdo":"Analógico direito",x-119,104,177,15,fg,true);
  TextAt(g,Math.Round(Math.Sqrt(a*a+b*b)*100,1).ToString("0.0")+"%",x+60,104,80,13,ink,true);
  if(external&&Bridge.RawLabels!=null&&Bridge.axes<(left?2:4)){TextAt(g,"Par indisponível",x-72,y-10,175,14,dim);return;}
  Dot(g,BackColor,x,y,74);
  for(int i=0;i<32;i++){
   double rad=i*Math.PI/16;float u=(float)Math.Cos(rad),v=(float)Math.Sin(rad);
   Line(g,i%4==0?ink:edge,x+75*u,y+75*v,x+80*u,y+80*v);
  }
  for(int i=1;i<=3;i++)Ring(g,edge,x,y,24*i);
  Line(g,edge,x-72,y,x+72,y);Line(g,edge,x,y-72,x,y+72);
  if(mode==1){
   var values=circles[left?0:1].radius;
   for(int i=0;i<32;i++)if(values[i]>0){
    double ang=(i+.5)*Math.PI/16-Math.PI;
    Dot(g,ink,x+(float)(Math.Cos(ang)*values[i]*72),y+(float)(Math.Sin(ang)*values[i]*72),3);
   }
  }else if(mode==2){
   if(zone>0){Dot(g,Color.FromArgb(66,ink),x,y,zone*.72f);Ring(g,ink,x,y,zone*.72f);}
   TextAt(g,Math.Sqrt(a*a+b*b)*100<=zone?"Dentro":"Fora",x+82,273,65,12,ink,true);
  }
  float px=x+(float)a*72,py=y+(float)b*72;
  Line(g,ink,x,y,px,py,2);
  Dot(g,Color.FromArgb(45,ink),px,py,14);Dot(g,ink,px,py,7);Dot(g,fg,px,py,3);
  TextAt(g,String.Format("X  {0:+0.000;-0.000;0.000}      Y  {1:+0.000;-0.000;0.000}",a,b),x-95,302,218,13,dim);
 }
 void Lab(Graphics g){
  if(gallery){Gallery(g);return;}
  if(frame==null||feed.problem!=null){
   TextAt(g,feed.problem??"Aguardando o controle…",55,276,860,20,fg,true);
   TextAt(g,"Esc   Voltar      F4   Teste do Windows",55,329,680,15,dim);ActionBox(g,sourceBox,"Entrada SDL  ›",blue);return;
  }
  PanelAt(g,new Rectangle(32,94,896,253),edge);
  Plot(g,174,frame.lx,frame.ly,mint,true);Plot(g,786,frame.rx,frame.ry,blue,false);
  bool five=pads.Any(p=>p.key==selected&&p.detail.StartsWith("PS5"));
  int style=Style(Current());
  Glow(g,480,205,blue);Render(g,480,194,1.05f,style,frame);
  for(int j=0;j<2;j++){
   int x=327+j*164,v=j==0?frame.lt:frame.rt;Color ink=j==0?mint:blue;
   TextAt(g,external&&Bridge.RawLabels!=null?"E"+(j+5):frame.ps?(j==0?"L2":"R2"):(j==0?"LT":"RT"),x,275,52,13,ink,true);
   TextAt(g,external&&Bridge.RawLabels!=null&&Bridge.axes<5+j?"—":Math.Round(v*100/255.0)+"%",x+85,275,66,13,fg,true);
   Box(g,new Rectangle(x,307,136,8),soft,8);
   if(v>0)Box(g,new Rectangle(x,307,Math.Max(6,v*136/255),8),ink,6);
  }
  PanelAt(g,new Rectangle(32,364,896,181),edge);
  var names=(external?Bridge.RawLabels:null)??(frame.ps?sony:(style==10||style==11?nintendo:xbox));int total=0;
  for(int i=0;i<names.Length;i++){
   int cols=(names.Length+1)/2,w=856/cols;
   bool active=(frame.buttons&(1<<i))!=0,done=(seen&(1<<i))!=0;
   if(done)total++;
   LabelBox(g,new Rectangle(56+(i%cols)*w,421+i/cols*54,w-8,45),five&&frame.ps&&i==10?"Create":names[i],active?mint:done?C(0x1d4446):soft,active?BackColor:done?mint:dim,i<4?21:15);
  }
  TextAt(g,"Botões",54,377,113,18,fg,true);
  LabelBox(g,new Rectangle(143,380,75,26),total+" / "+names.Length,soft,mint,13);
  Dot(g,mint,323,393,4);TextAt(g,"Pressionado",335,380,139,13,dim);
  Dot(g,C(0x458783),480,393,4);TextAt(g,"Já testado",492,380,149,13,dim);
  ActionBox(g,clear,"Zerar testes",blue);
  ToolsPanel(g);
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  if(Environment.OSVersion.Platform==PlatformID.Win32NT)try{
   int dark=1,round=2,caption=0x1a100d;
   DwmSetWindowAttribute(Handle,20,ref dark,4);DwmSetWindowAttribute(Handle,33,ref round,4);
   DwmSetWindowAttribute(Handle,35,ref caption,4);
  }catch(DllNotFoundException){}
 }
 float ScaleUI {get{return Math.Max(.1f,Math.Min(ClientSize.Width/960f,ClientSize.Height/780f));}}
 Point Logical(Point pos){
  float z=ScaleUI;return new Point((int)((pos.X-ClientSize.Width/2f)/z+480),(int)((pos.Y-ClientSize.Height/2f)/z+390));
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;float z=ScaleUI;
  g.TranslateTransform((ClientSize.Width-960*z)/2,(ClientSize.Height-780*z)/2);g.ScaleTransform(z,z);g.SmoothingMode=SmoothingMode.AntiAlias;
  Header(g);if(feed==null)Home(g);else Lab(g);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);hot=Logical(e.Location);
  bool hit=feed!=null?(new[]{back,change,clear,drift,modelBox,pulseBox,sourceBox,plus,minus}.Any(r=>r.Contains(hot))||(!gallery&&frame!=null&&ShowLight()&&(resetLight.Contains(hot)||saveLight.Contains(hot)||lightButton.Contains(hot)||Enumerable.Range(0,6).Any(i=>Swatch(i).Contains(hot))))||Enumerable.Range(0,gallery?15:3).Any(i=>(gallery?Tile(i):TabAt(i)).Contains(hot))):sourceBoxHome.Contains(hot)||bell.Contains(hot)||(pads.Count>2&&(prev.Contains(hot)||next.Contains(hot)))||Enumerable.Range(0,2).Any(j=>page*2+j<pads.Count&&Card(j).Contains(hot));
  if(hit||Cursor==Cursors.Hand)Invalidate();Cursor=hit?Cursors.Hand:Cursors.Default;
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=new Point(-1,-1);Invalidate();}
 static Color C(int n){return Color.FromArgb(n>>16,(n>>8)&255,n&255);}
 Color mint=C(0x60f0d2),fg=C(0xf1f4fc),dim=C(0xa2adc4),panel=C(0x171c2a),blue=C(0xb6a1ff);
 List<Pad> pads=new List<Pad>();
 List<string> log=new List<string>();
 Timer timer=new Timer{Interval=1500};
 NotifyIcon tray;
 bool alerts=true,error=false;
 int page;
 static GraphicsPath Round(Rectangle r,int d){
  var p=new GraphicsPath();p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 static void Box(Graphics g,Rectangle r,Color c,int d=18){using(var b=new SolidBrush(c))using(var p=Round(r,d))g.FillPath(b,p);}
 static void TextAt(Graphics g,string t,int x,int y,int w,int size,Color col,bool bold=false){
  using(var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(col))using(var f=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center})g.DrawString(t,font,b,new RectangleF(x,y,w,size+12),f);
 }
 static void Gamepad(Graphics g,int x,int y,Color c){
  using(var pen=new Pen(c,2.6f)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   var s=g.Save();g.TranslateTransform(x,y);
   g.DrawBezier(pen,0,20,3,0,4,0,12,2);g.DrawLine(pen,12,2,22,2);
   g.DrawBezier(pen,22,2,30,0,31,0,34,20);
   g.DrawBezier(pen,34,20,34,27,29,27,23,19);g.DrawLine(pen,23,19,11,19);
   g.DrawBezier(pen,11,19,5,27,0,27,0,20);
   g.DrawLine(pen,7,10,13,10);g.DrawLine(pen,10,7,10,13);
   g.DrawLine(pen,22,12,22.5f,12);g.DrawLine(pen,26,8,26.5f,8);g.Restore(s);
  }
 }
 internal static string Summary(List<Pad> list){
  int v=list.Count(p=>p.route.StartsWith("Virtual"));
  if(v==0)return list.Count==1?"1 controle detectado":list.Count+" controles detectados";
  return list.Count+(list.Count==1?" entrada":" entradas")+"  •  "+v+(v==1?" virtual":" virtuais");
 }
 void Apply(List<Pad> current){
  if(current==null){error=true;Invalidate();return;}
  error=false;var changes=new List<string>();
  foreach(var p in pads.Where(a=>!current.Any(b=>a.key==b.key)))Record(p,false,changes);
  foreach(var p in current){
   var found=pads.Find(a=>a.key==p.key);
   if(found==null)Record(p,true,changes);else p.since=found.since;
  }
  if(feed!=null&&separate==null&&!current.Any(p=>p.key==selected)){StopPulse();feed.stop=true;feed.problem="Reconecte o controle e tente novamente.";}
  pads=current;page=Math.Min(page,Math.Max(0,(pads.Count-1)/2));
  warned.RemoveWhere(k=>!pads.Any(p=>p.key==k));
  foreach(var d in current)if(LevelChange(warned,d))changes.Insert(0,"Bateria baixa • "+d.name+" • "+d.battery);
  if(tray!=null){
   Recall();
   tray.Text="PadLink • Detectados: "+pads.Count;
   if(alerts&&changes.Count>0)Notify(String.Join("\n",changes.Take(4)));
  }
  Invalidate();
 }
 void Record(Pad p,bool added,List<string> changes){
  string text=(added?"Detectado   •   ":"Desconectado   •   ")+p.name;
  log.Insert(0,DateTime.Now.ToString("HH:mm:ss")+(added?"+":"-")+text);
  if(log.Count>4)log.RemoveAt(4);changes.Add(text);
 }
 bool busy;
 async void Scan(){
  if(busy)return;
  busy=true;
  try{
   var snapshot=pads;
   var current=await System.Threading.Tasks.Task.Run(()=>Devices.Read(snapshot));
   if(!IsDisposed)Apply(current);
  }catch(Exception ex){Devices.report=ex.GetType().Name+" "+ex.Message;if(!IsDisposed)Apply(null);}
  finally{busy=false;}
 }
 void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
 protected override void OnResize(EventArgs e){
  base.OnResize(e);if(WindowState==FormWindowState.Minimized&&tray!=null){ExitLab();Hide();}
 }
 protected override void OnMouseClick(MouseEventArgs e){
  base.OnMouseClick(e);var p=Logical(e.Location);
  if(feed!=null){
   if(modelBox.Contains(p)){gallery=!gallery;watch.Reset();Invalidate();return;}
   if(gallery){
    if(change.Contains(p)){NextPad();return;}
    gallery=false;var pad=Current();
    for(int i=0;i<=models.Length;i++)if(Tile(i).Contains(p)&&pad!=null){
     string key=pad.key+"|"+pad.id;if(i==0)manual.Remove(key);else manual[key]=i-1;
    }
    Invalidate();return;
   }
   if(sourceBox.Contains(p)){ConnectSDL(Current(),true);return;}
   if(frame!=null){
    for(int i=0;i<3;i++)if(TabAt(i).Contains(p)){watch.Reset();mode=i;notice="";return;}
    if(ShowLight()){
    for(int i=0;i<presets.Length;i++)if(Swatch(i).Contains(p)){Lighting(0,presets[i]);return;}
    if(resetLight.Contains(p)){Lighting(1);return;}
    if(saveLight.Contains(p)){Lighting(2);return;}
    if(lightButton.Contains(p)){Lighting();return;}
    }
    if(pulseBox.Contains(p)){Vibrate();return;}
    if(mode==2){if(minus.Contains(p))zone=Math.Max(0,zone-1);if(plus.Contains(p))zone=Math.Min(50,zone+1);}
   }
   if(back.Contains(p))ExitLab();
   else if(change.Contains(p))NextPad();
   else if(mode==0&&drift.Contains(p))Drift();
   else if(clear.Contains(p))ResetTests();
   Invalidate();return;
  }
  if(sourceBoxHome.Contains(p)){Extra();return;}
  for(int j=0;j<2&&page*2+j<pads.Count;j++)if(Card(j).Contains(p)){EnterLab(pads[page*2+j]);return;}
  if(prev.Contains(p)&&page>0)page--;
  if(next.Contains(p)&&(page+1)*2<pads.Count)page++;
  if(bell.Contains(p)){alerts=!alerts;SaveAlerts();if(!alerts)Dismiss();Invalidate();}
  Invalidate();
 }
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 PadLink(bool demo){
  cut.Tick+=(s,e)=>StopPulse();refresh.Tick+=(s,e)=>UpdateLab();FormClosing+=(s,e)=>{ExitLab();Bridge.Quit();};
  KeyPreview=true;KeyDown+=(s,e)=>{
   if(e.KeyCode==Keys.F5){Extra();return;}
   if(e.KeyCode==Keys.F4&&!e.Alt){WindowsTest();return;}
   if(feed!=null){
    if(e.KeyCode==Keys.Escape){if(gallery)gallery=false;else ExitLab();Invalidate();}
    if(e.KeyCode==Keys.Tab)NextPad();
    return;
   }
  if(e.KeyCode==Keys.F2)MessageBox.Show(this,Devices.report,"PadLink 1.0.1 • Diagnóstico");};
  Text="PadLink 1.0.1  •  Monitor de controles";BackColor=C(0x0d101a);DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;ResizeRedraw=true;MinimumSize=new Size(740,628);
  AutoScaleMode=AutoScaleMode.None;
  using(var g=CreateGraphics()){
   float scale=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Height-75)/780f,(Screen.PrimaryScreen.WorkingArea.Width-25)/960f));
   ClientSize=new Size((int)(960*scale),(int)(780*scale));
  }
  if(demo)return;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  try{alerts=(int)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Glifo\PadLink","Alerts",1)!=0;}catch{}
  hideAlert.Tick+=(s,e)=>Dismiss();
  var menu=new ContextMenuStrip();menu.Items.Add("Abrir PadLink",null,(s,e)=>Restore());menu.Items.Add("Sair",null,(s,e)=>Close());
  tray=new NotifyIcon{Icon=Icon,Text="PadLink",ContextMenuStrip=menu,Visible=true};
  tray.DoubleClick+=(s,e)=>Restore();
  timer.Tick+=(s,e)=>{Bridge.CheckLights();Scan();};Shown+=(s,e)=>{Scan();timer.Start();};
  FormClosed+=(s,e)=>{timer.Stop();Dismiss();tray.Visible=false;tray.Dispose();};
 }
 [STAThread]static void Main(string[] args){
  bool demo=false;
#if PADLINK_PREVIEW
  demo=args.Contains("--teste");
#endif
  if(!demo)SetProcessDPIAware();
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var app=new PadLink(demo)){
   if(!demo){
    bool created;using(var singleton=new System.Threading.Mutex(true,@"Local\Glifo.PadLink",out created)){
     if(!created){MessageBox.Show("O PadLink já está aberto. Clique duas vezes no ícone de controle ao lado do relógio.");return;}
     if(args.Contains("--tray"))app.Shown+=(s,e)=>app.BeginInvoke(new Action(()=>app.WindowState=FormWindowState.Minimized));
     if(!args.Contains("--tray"))using(var opening=new Intro())opening.ShowDialog();
     Application.Run(app);
    }return;
   }
#if PADLINK_PREVIEW
   using(var splash=new Intro()){
    splash.Show();using(var img=new Bitmap(splash.Width,splash.Height)){splash.DrawToBitmap(img,splash.ClientRectangle);img.Save("Abertura.png");}splash.Close();}
   app.Show();app.Notify("Conectado   •   Wireless Controller");Application.DoEvents();
   if(app.popup==null||!app.popup.Visible)throw new Exception("Aviso");
   using(var screenshot=new Bitmap(app.popup.Width,app.popup.Height)){app.popup.DrawToBitmap(screenshot,app.popup.ClientRectangle);screenshot.Save("Aviso.png");}app.Dismiss();
   app.Apply(new List<Pad>());
   var a=new Pad{key="X0",name="Xbox 360 para Windows",route="USB / receptor",detail="XInput   •   Jogador 1",battery="Não se aplica"};
   var b=new Pad{key="b",name="Wireless Controller",route="Bluetooth",detail="PS4 compatível   •   HID   •   054C / 09CC",battery="70–79% • Carga"};
   app.Apply(new List<Pad>{a,b});app.Apply(new List<Pad>{a,b});app.Apply(null);
   if(app.log.Count!=2||app.pads.Count!=2||!app.error)throw new Exception();
   app.Apply(new List<Pad>{a});app.Apply(new List<Pad>{a,b});
   if(app.log.Count!=4||app.log[1][8]!='-'||app.error)throw new Exception();
   using(var img=new Bitmap(app.ClientSize.Width,app.ClientSize.Height)){
    app.pads=new List<Pad>();app.log.Clear();app.DrawToBitmap(img,app.ClientRectangle);img.Save("vazio.png");
    app.Apply(new List<Pad>{b});app.DrawToBitmap(img,app.ClientRectangle);img.Save("unico.png");
    a.since=DateTime.Today.Add(new TimeSpan(9,42,18));b.since=DateTime.Today.Add(new TimeSpan(9,40,34));a.battery="Alimentação externa";app.Apply(new List<Pad>{b,a});app.log[0]="09:42:18"+app.log[0].Substring(8);app.log[1]="09:40:34"+app.log[1].Substring(8);
    app.Colors(b).active=app.presets[2];app.DrawToBitmap(img,app.ClientRectangle);img.Save("Painel.png");
    app.selected=b.key;app.feed=new Devices.Stream();b.id="054C:09CC";a.id="045E:0B13";a.name="Xbox Series";
    app.feed.Publish(new Devices.Frame{ps=true,lx=-0.48,ly=0.39,rx=0.65,ry=-0.43,lt=122,rt=210,buttons=0x30121});
    app.Colors(b).active=app.presets[2];app.UpdateLab();app.seen|=0x6190;app.result="Média / pico     E   1,4% / 2,9%     D   0,6% / 1,2%";
    if(!app.ShowLight())throw new Exception("PS4 RGB");
    app.DrawToBitmap(img,app.ClientRectangle);img.Save("Teste_PS4.png");
    app.gallery=true;app.DrawToBitmap(img,app.ClientRectangle);img.Save("Biblioteca.png");app.gallery=false;
    app.selected=a.key;app.frame=new Devices.Frame{lt=98,rt=104,buttons=0x1011};app.seen=0x1011;
    if(app.ShowLight())throw new Exception("Xbox RGB");
    app.DrawToBitmap(img,app.ClientRectangle);img.Save("Teste_XInput.png");
    app.mode=1;for(int k=0;k<64;k++){double t=k*Math.PI/32;app.circles[0].Add(Math.Cos(t)*.96,Math.Sin(t)*.96);app.circles[1].Add(Math.Cos(t),Math.Sin(t)*.95);}
    app.DrawToBitmap(img,app.ClientRectangle);img.Save("Circularidade.png");app.mode=2;app.frame.lx=.05;app.frame.ry=.48;app.DrawToBitmap(img,app.ClientRectangle);img.Save("Zona_morta.png");app.mode=0;
    b.id="054C:0CE6";b.detail="PS5 • DualSense • HID 054C / 0CE6";b.name="DualSense";app.selected=b.key;app.frame=new Devices.Frame{ps=true,buttons=0x4028};app.seen=0x4028;
    app.DrawToBitmap(img,app.ClientRectangle);img.Save("Teste_PS5.png");
    var prior=app.ClientSize;
    foreach(var size in new[]{new Size(1280,720),new Size(800,850)}){
     app.ClientSize=size;float zoom=app.ScaleUI;
     var probe=app.Logical(new Point((int)(size.Width/2f-8*zoom),(int)(size.Height/2f+314*zoom)));
     var checkButton=app.resetLight;if(!checkButton.Contains(probe))throw new Exception("Escala");
    }
    app.ClientSize=prior;
    app.Drift();
    for(int n=0;n<65;n++){
     app.feed.Publish(new Devices.Frame{lx=0.03,ly=0.04});app.UpdateLab();
     System.Threading.Thread.Sleep(100);
    }
    if(app.watch.IsRunning||app.samples<30||Math.Abs(app.peak[0]-5)>0.001||app.peak[1]!=0)throw new Exception("Drift");
    app.Drift();app.feed.stamp=unchecked(Environment.TickCount-1500);app.UpdateLab();
    if(app.frame!=null||app.watch.IsRunning)throw new Exception("Sinal");
    app.ExitLab();
    if(app.seen!=0||app.frame!=null||app.feed!=null)throw new Exception();
   }
#endif
  }
 }
}
