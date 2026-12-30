using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Bridge {
 const CallingConvention CC=CallingConvention.Cdecl;
 static bool ready;
 static IntPtr joy,gc;
 public static bool Active {get{return joy!=IntPtr.Zero;}}
 public static string[] RawLabels;
 public static int axes;
 public static string input="";
 static readonly string db=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"gamecontrollerdb.txt");
 public static Dictionary<string,string> Names=Load();
 static Dictionary<string,string> Load(){
  var names=new Dictionary<string,string>();
  try{
   foreach(var line in File.ReadLines(db)){
    var parts=line.Split(new[]{','});string id=parts[0];if(id.Length!=32||parts.Length<2)continue;
    string k=(id.Substring(10,2)+id.Substring(8,2)+":"+id.Substring(18,2)+id.Substring(16,2)).ToUpperInvariant();
    if(k!="0000:0000"&&!names.ContainsKey(k))names[k]=parts[1];
   }
  }catch{}
  names["2563:0523"]="Redragon Saturn (possível)";names["054C:0268"]="DualShock 3";
  names["054C:05C4"]="DualShock 4";names["054C:09CC"]="DualShock 4 v2";names["054C:0CE6"]="DualSense";names["054C:0DF2"]="DualSense Edge";
  names["057E:2009"]="Switch Pro";names["057E:2006"]="Joy-Con L";names["057E:2007"]="Joy-Con R";
  names["045E:0B12"]="Xbox Series";names["045E:0B13"]="Xbox Series";names["045E:0B22"]="Xbox Series";
  return names;
 }
 public static string Guess(Pad p){
  if(p==null)return "";
  string n;if(Names.TryGetValue(p.id??"",out n))return n;
  return p.name;
 }
 public static int Model(Pad p){
  if(p==null)return 0;
  string n=Guess(p).ToLowerInvariant();
  if(p.detail.StartsWith("PS5")||n.Contains("dualsense"))return 5;
  if(p.detail.StartsWith("PS4")||n.Contains("dualshock 4"))return 4;
  if(n.Contains("dualshock 3")||n.Contains("playstation 3"))return 3;
  if(n.Contains("8bitdo")||p.id.StartsWith("2DC8:"))return 11;
  if(n.Contains("gamesir")||p.id.StartsWith("3537:"))return 12;
  if(n.Contains("redragon"))return 13;
  if(n.Contains("switch")||p.id.StartsWith("057E:"))return 10;
  if(n.Contains("xbox series"))return 9;
  if(n.Contains("xbox one"))return 8;
  if(n.Contains("xbox 360"))return 7;
  return 0;
 }
 public static void Init(){
  if(!ready){
   SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");
   SDL_SetHint("SDL_JOYSTICK_DIRECTINPUT","1");
   SDL_SetHint("SDL_GAMECONTROLLER_USE_BUTTON_LABELS","0");
   if(SDL_InitSubSystem(0x2200)!=0)throw new Exception("Não foi possível iniciar a SDL2.");
   ready=true;
   foreach(var l in File.ReadLines(db))SDL_GameControllerAddMapping(l);
  }
  Pump();
 }
 static void Pump(){SDL_PumpEvents();SDL_JoystickUpdate();SDL_FlushEvents(0x600,0x6ff);}
 static string Id(int i){return SDL_JoystickGetDeviceVendor(i).ToString("X4")+":"+SDL_JoystickGetDeviceProduct(i).ToString("X4");}
 static string Name(int i){return Marshal.PtrToStringAnsi(SDL_JoystickNameForIndex(i))??"Controle";}
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)]static extern IntPtr SDL_JoystickPathForIndex(int index);
 public static Pad Description(int i){
  string path=Marshal.PtrToStringAnsi(SDL_JoystickPathForIndex(i));
  int id=SDL_JoystickGetDeviceInstanceID(i);
  return new Pad{key="SDL"+id,stable="SDL|"+(String.IsNullOrWhiteSpace(path)?Name(i):path),index=i,instance=id,id=Id(i),detail="SDL   •   "+Id(i),name=Name(i),route="SDL"};
 }
 public static Pad[] Connected(){return Enumerable.Range(0,Math.Max(0,SDL_NumJoysticks())).Select(Description).ToArray();}
 public static Pad Output(int index){
  if(index>=0)return Description(index);
  int id=SDL_JoystickInstanceID(joy);return Connected().First(p=>p.instance==id);
 }
 public static void Open(int i){
  Close();input=Name(i)+"  •  "+Id(i);
  gc=SDL_GameControllerOpen(i);
  joy=gc!=IntPtr.Zero?SDL_GameControllerGetJoystick(gc):SDL_JoystickOpen(i);
  if(!Active)throw new Exception("O dispositivo não respondeu. Feche outros testadores e tente de novo.");
  axes=SDL_JoystickNumAxes(joy);
  if(gc==IntPtr.Zero){
   var l=new List<string>{"↑","→","↓","←"};
   for(int k=1;k<=Math.Min(28,SDL_JoystickNumButtons(joy));k++)l.Add("B"+k);
   RawLabels=l.ToArray();input+="  •  Eixos brutos";
  }else input+="  •  SDL";
 }
 public static void Choose(Pad p,Control owner,Action<int> open,bool force){
  Init();int n=SDL_NumJoysticks();if(n<1)throw new Exception("Sem entradas SDL disponíveis. F4 abre o teste do Windows.");
  var ids=Enumerable.Range(0,n).Where(i=>Id(i)==p.id).ToArray();
  if(!force&&ids.Length==1){open(ids[0]);return;}
  var menu=new ContextMenuStrip();
  menu.Items.Add("Escolha a entrada do controle").Enabled=false;
  for(int j=0;j<n;j++){
   int idx=j,instance=SDL_JoystickGetDeviceInstanceID(idx);
   menu.Items.Add((idx+1)+"   "+Name(idx)+"   "+Id(idx),null,(s,e)=>{
    Pump();if(SDL_JoystickGetDeviceInstanceID(idx)==instance)open(idx);else MessageBox.Show("A lista mudou. Selecione novamente.");
   });
  }
  menu.Closed+=(s,e)=>{if(!owner.IsDisposed)owner.BeginInvoke(new Action(menu.Dispose));};menu.Show(owner,owner.ClientSize.Width/3,95);
 }
 public static void Close(){
  if(Active)SDL_JoystickRumble(joy,0,0,0);
  if(gc!=IntPtr.Zero)SDL_GameControllerClose(gc);else if(Active)SDL_JoystickClose(joy);
  joy=gc=IntPtr.Zero;RawLabels=null;input="";
 }
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickHasLED(IntPtr j);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickSetLED(IntPtr j,byte r,byte g,byte b);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickInstanceID(IntPtr j);
 static readonly Dictionary<int,IntPtr> lit=new Dictionary<int,IntPtr>();
 public static void CheckLights(){
  if(!ready||lit.Count==0)return;
  Pump();
  foreach(int id in lit.Keys.ToArray())if(SDL_JoystickGetAttached(lit[id])==0){SDL_JoystickClose(lit[id]);lit.Remove(id);}
 }
 // Probe only the selected input. Never send a test color.
 public static bool AllowLight(Pad p){
  return p!=null && !(p.id??"").StartsWith("045E:",StringComparison.OrdinalIgnoreCase)
   && !(p.route??"").StartsWith("Virtual");
 }
 public static bool ActiveLight(){
  try{return Active&&SDL_JoystickGetAttached(joy)!=0&&SDL_JoystickHasLED(joy)!=0&&AllowLight(Output(-1));}
  catch{return false;}
 }
 public static int LightInstance(Pad p){
  if(!AllowLight(p)||String.IsNullOrEmpty(p.id)||p.id=="0000:0000")return -1;
  try{
   Init();
   var matches=Connected().Where(v=>v.id==p.id).ToArray();
   if(matches.Length!=1)return -1;
   var v0=matches[0];
   var h=SDL_JoystickOpen(v0.index);
   if(h==IntPtr.Zero)return -1;
   try{return SDL_JoystickInstanceID(h)==v0.instance&&SDL_JoystickHasLED(h)!=0?v0.instance:-1;}
   finally{SDL_JoystickClose(h);}
  }catch{return -1;}
 }
 public static bool Led(int index,byte r,byte g,byte b){
  int id=index<0?(Active?SDL_JoystickInstanceID(joy):-1):SDL_JoystickGetDeviceInstanceID(index);
  if(id<0)return false;
  if(index<0)for(int i=0;i<SDL_NumJoysticks();i++)if(SDL_JoystickGetDeviceInstanceID(i)==id){index=i;break;}
  if(index<0||!AllowLight(Description(index)))return false;
  IntPtr ptr;bool known=lit.TryGetValue(id,out ptr);
  if(!known)ptr=SDL_JoystickOpen(index);
  if(ptr==IntPtr.Zero)return false;
  if(SDL_JoystickInstanceID(ptr)==id&&SDL_JoystickHasLED(ptr)!=0&&SDL_JoystickSetLED(ptr,r,g,b)==0){lit[id]=ptr;return true;}
  if(!known)SDL_JoystickClose(ptr);return false;
 }
 public static void Quit(){foreach(var h in lit.Values)SDL_JoystickClose(h);lit.Clear();Close();if(ready)SDL_QuitSubSystem(0x2200);ready=false;}
 public static bool Pulse(System.Drawing.Color col){
  if(!col.IsEmpty&&ActiveLight())SDL_JoystickSetLED(joy,col.R,col.G,col.B);
  return Pulse();
 }
 public static bool Pulse(){return Active&&SDL_JoystickRumble(joy,23000,30000,450)==0;}
 public static Devices.Frame Poll(){
  Pump();if(!Active||SDL_JoystickGetAttached(joy)==0)throw new Exception("Entrada desconectada. Selecione novamente.");
  var f=new Devices.Frame();
  if(gc!=IntPtr.Zero){
   int[] map={11,14,12,13,0,1,2,3,9,10,4,6,7,8};
   for(int k=0;k<map.Length;k++)if(SDL_GameControllerGetButton(gc,map[k])!=0)f.buttons|=1<<k;
   f.lx=Devices.Frame.Axis(SDL_GameControllerGetAxis(gc,0));f.ly=Devices.Frame.Axis(SDL_GameControllerGetAxis(gc,1));
   f.rx=Devices.Frame.Axis(SDL_GameControllerGetAxis(gc,2));f.ry=Devices.Frame.Axis(SDL_GameControllerGetAxis(gc,3));
   f.lt=Math.Max(0,SDL_GameControllerGetAxis(gc,4)*255/32767);f.rt=Math.Max(0,SDL_GameControllerGetAxis(gc,5)*255/32767);
  }else{
   if(SDL_JoystickNumHats(joy)>0)f.buttons=SDL_JoystickGetHat(joy,0);
   for(int k=4;k<RawLabels.Length;k++)if(SDL_JoystickGetButton(joy,k-4)!=0)f.buttons|=1<<k;
   Func<int,double> a=i=>axes>i?Devices.Frame.Axis(SDL_JoystickGetAxis(joy,i)):0;
   f.lx=a(0);f.ly=a(1);f.rx=a(2);f.ry=a(3);
   f.lt=axes>4?(int)((1+a(4))*127.5):0;f.rt=axes>5?(int)((1+a(5))*127.5):0;
  }
  return f;
 }
 [DllImport("xinput1_4.dll")] public static extern uint XInputSetState(uint slot,ref uint speeds);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_InitSubSystem(uint flags);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_QuitSubSystem(uint flags);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_SetHint(string k,string v);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_GameControllerAddMapping(string s);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_PumpEvents();
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_FlushEvents(uint a,uint b);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_JoystickUpdate();
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_NumJoysticks();
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern ushort SDL_JoystickGetDeviceVendor(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern ushort SDL_JoystickGetDeviceProduct(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern IntPtr SDL_JoystickNameForIndex(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickGetDeviceInstanceID(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern IntPtr SDL_GameControllerOpen(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern IntPtr SDL_GameControllerGetJoystick(IntPtr c);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern IntPtr SDL_JoystickOpen(int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickNumButtons(IntPtr j);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickNumHats(IntPtr j);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickNumAxes(IntPtr j);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern byte SDL_JoystickGetButton(IntPtr j,int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern byte SDL_JoystickGetHat(IntPtr j,int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern short SDL_JoystickGetAxis(IntPtr j,int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern short SDL_GameControllerGetAxis(IntPtr j,int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern byte SDL_GameControllerGetButton(IntPtr j,int i);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickRumble(IntPtr j,ushort lo,ushort hi,uint t);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_GameControllerClose(IntPtr c);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern void SDL_JoystickClose(IntPtr j);
 [DllImport("SDL2.dll",CallingConvention=CC,ExactSpelling=true)] static extern int SDL_JoystickGetAttached(IntPtr j);
}
