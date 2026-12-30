using System;
using System.Drawing;
class TesteRGB{
 static void Main(){
  Color c=Color.FromArgb(21,126,250);
  var a=Devices.Bar(true,c);var b=Devices.Bar(false,c);
  if(a.Length!=78||a[0]!=17||a[1]!=196||a[3]!=3||a[8]!=21||a[9]!=126||a[10]!=250||BitConverter.ToUInt32(a,74)!=0xad0cd7ea)throw new Exception("Bluetooth");
  if(b.Length!=32||b[0]!=5||b[1]!=7||b[6]!=21||b[7]!=126||b[8]!=250)throw new Exception("USB");
  if(Devices.Bar(true,Color.Black)[8]!=0)throw new Exception();
  var pulse=Devices.Bar(true,c,true);
  if(pulse[6]!=117||pulse[7]!=90||pulse[8]!=21||pulse[9]!=126||pulse[10]!=250||BitConverter.ToUInt32(pulse,74)!=0x10c4c974)throw new Exception("Pulso com cor");
  var noLed=Devices.Bar(true,Color.Empty,true);
  if(noLed[3]!=1||BitConverter.ToUInt32(noLed,74)!=0x343697a9)throw new Exception("Apenas motor");
  var usb=Devices.Bar(false,c,true);if(usb[4]!=117||usb[5]!=90||usb[6]!=21||usb[8]!=250)throw new Exception("USB motor");
  bool stopped=false;
  try{PadLink.RunPulse(on=>stopped=!on,()=>{throw new OperationCanceledException();});}catch(OperationCanceledException){}
  if(!stopped)throw new Exception("Parada");
  var pa=new PadLink.Palette("fixture-a"){active=c,original=Color.Red};
  if(pa.Choice!=c)throw new Exception("Cor ativa");pa.active=Color.Empty;
  if(pa.Choice!=Color.Red||PadLink.Palette.Slot("A")==PadLink.Palette.Slot("B"))throw new Exception("Restaurar");
  string via="Bluetooth";
  for(int k=0;k<4;k++)if(Devices.WantsFull(via,547,1,k,false)!=(k<3))throw new Exception();
  if(!Devices.WantsFull(via,547,1,3,true)||Devices.WantsFull("USB / receptor",64,1,0,true))throw new Exception();
  var packet=new byte[547];packet[0]=1;
  if(!Devices.WantsFull(via,packet.Length,packet[0],0,false))throw new Exception();
  packet[0]=17;packet[32]=7;
  if(Devices.Decode(packet,ref via)!="70–79%"||Devices.WantsFull(via,547,17,0,false))throw new Exception();
  Console.WriteLine("RC3 USB, Bluetooth, RGB, CRC e bateria OK");
 }
}
