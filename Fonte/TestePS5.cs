using System;
class TestePS5{
 static void Main(){
  foreach(int n in new[]{64,78}){
   int o=n==64?1:2;
   byte[] data=new byte[n];data[0]=(byte)(n==64?1:49);
   data[o]=255;data[o+4]=171;data[o+5]=77;
   data[o+7]=0x21;data[o+8]=0x91;data[o+9]=3;
   var f=Devices.Frame.DualSense(data);
   if(f==null||f.lx!=1||f.ly!=-1||f.lt!=171||f.rt!=77||f.buttons!=0xe523)throw new Exception();
  }
  byte[] b=new byte[78];b[0]=1;b[5]=0x88;b[9]=255;
  if(Devices.Frame.DualSense(b).buttons!=128||Devices.Frame.DualSense(b).rt!=255)throw new Exception();
  if(Devices.Frame.DualSense(new byte[4])!=null||Devices.Frame.DualSense(new byte[64])!=null)throw new Exception();
  Console.WriteLine("PS5 OK");
 }
}
