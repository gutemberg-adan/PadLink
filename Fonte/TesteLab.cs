using System;
using System.Runtime.InteropServices;
class TesteLab{
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickAttachVirtual(int kind,int axes,int buttons,int hats);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr SDL_JoystickOpen(int id);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickSetVirtualAxis(IntPtr h,int a,short value);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickSetVirtualButton(IntPtr h,int i,byte b);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickSetVirtualHat(IntPtr h,int i,byte b);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickDetachVirtual(int id);
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern void SDL_JoystickClose(IntPtr h);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Pulse(IntPtr data,ushort lo,ushort hi);
 [StructLayout(LayoutKind.Sequential)] struct Desc{
  public ushort version,type,axes,buttons,hats,vid,pid,pad;
  public uint buttonMask,axisMask;
  public IntPtr name,user,update,player,motor,triggers,led,effect;
 }
 [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)]static extern int SDL_JoystickAttachVirtualEx(ref Desc d);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Light(IntPtr data,byte r,byte g,byte b);
 static void Main(){
  var warnings=new System.Collections.Generic.HashSet<string>();
  var low=new Pad{key="x",battery="10–19%"};
  if(!PadLink.LevelChange(warnings,low)||PadLink.LevelChange(warnings,low))throw new Exception("Aviso duplicado");
  low.battery="10–19% • Carga";if(PadLink.LevelChange(warnings,low))throw new Exception("Em carga");
  low.battery="Baixa";if(!PadLink.LevelChange(warnings,low))throw new Exception("XInput");
  Console.WriteLine("Avisos OK");
  var s=new PadLink.Sweep();
  for(int k=0;k<128;k++)s.Add(.95*Math.Cos(k*Math.PI/64),.95*Math.Sin(k*Math.PI/64));
  if(!s.Summary().StartsWith("erro 5"))throw new Exception(s.Summary());
  foreach(var pair in new[]{"054C:09CC,4","054C:0CE6,5","057E:2009,10","3537:1004,12","2563:0523,13","2DC8:6003,11","045E:0B13,9","045E:028E,7"}){
   var parts=pair.Split(new[]{','});var p=new Pad{id=parts[0],name="HID",detail=""};
   if(Bridge.Model(p)!=int.Parse(parts[1]))throw new Exception(pair);
  }
  Console.WriteLine("IDs OK "+Bridge.Names.Count);
  Bridge.Init();
  foreach(int kind in new[]{0,1}){
   int idx=SDL_JoystickAttachVirtual(kind,6,16,1);
   var h=SDL_JoystickOpen(idx);Bridge.Open(idx);
   SDL_JoystickSetVirtualAxis(h,0,16384);SDL_JoystickSetVirtualAxis(h,1,-32768);SDL_JoystickSetVirtualButton(h,0,1);SDL_JoystickSetVirtualHat(h,0,9);
   if(Bridge.ActiveLight())throw new Exception("RGB sem suporte");
   var f=Bridge.Poll();
   Console.WriteLine(Bridge.input+" "+f.lx+" "+f.ly+" "+f.buttons);
   if(f.lx<0.49||f.ly!=-1||(f.buttons&16)==0||kind==0&&f.buttons!=25)throw new Exception();
   Console.WriteLine("Pulso suportado? "+Bridge.Pulse());
   Bridge.Close();SDL_JoystickClose(h);SDL_JoystickDetachVirtual(idx);
  }
  int level=0;
  Pulse notify=(data,lo,hi)=>{level=lo+hi;return 0;};
  int rgb=-1;
  Light color=(data,r,g,b)=>{rgb=(r<<16)|(g<<8)|b;return 0;};
  var d=new Desc{led=Marshal.GetFunctionPointerForDelegate(color),version=1,type=1,axes=6,buttons=16,hats=1,motor=Marshal.GetFunctionPointerForDelegate(notify)};
  int motor=SDL_JoystickAttachVirtualEx(ref d);Bridge.Open(motor);
  if(!Bridge.ActiveLight()||rgb!=-1)throw new Exception("Sondagem RGB");
  foreach(var id in new[]{"045E:028E","045E:02D1","045E:0B13","057E:2009","054C:0268","0000:0000"})
   if(PadLink.DirectLight(new Pad{id=id,detail="PS4 compatível"})||id.StartsWith("045E")&&Bridge.AllowLight(new Pad{id=id}))throw new Exception(id);
  if(!Bridge.Led(-1,21,126,250)||rgb!=0x157efa)throw new Exception("LED");
  if(!Bridge.Led(motor,0,0,0)||rgb!=0)throw new Exception("LED desligado");
  Console.WriteLine("RGB OK");
  if(!Bridge.Pulse(System.Drawing.Color.FromArgb(21,126,250))||rgb!=0x157efa||level!=53000)throw new Exception("Pulso");
  for(int k=0;k<25;k++){System.Threading.Thread.Sleep(25);Bridge.Poll();}
  if(level!=0||rgb!=0x157efa)throw new Exception("Motor ativo");
  Console.WriteLine("Pulso e parada OK");
  Bridge.Close();SDL_JoystickDetachVirtual(motor);GC.KeepAlive(notify);
  Bridge.Quit();GC.KeepAlive(color);
 }
}
