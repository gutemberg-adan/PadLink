using System;
class TesteEntradas{
 static int checks;
 static void Check(bool ok){if(!ok)throw new Exception("Falha "+checks);checks++;}
 static void Main(){
  int[] flags={1,8,2,4,4096,8192,16384,32768,256,512,32,16,64,128};
  for(int i=0;i<flags.Length;i++)Check(Devices.Frame.Xbox((ushort)flags[i],0,0,0,0,0,0).buttons==(1<<i));
  var x=Devices.Frame.Xbox(0,255,13,-32768,32767,32767,-32768);
  Check(x.lx==-1&&x.ly==-1&&x.rx==1&&x.ry==1&&x.lt==255&&x.rt==13);
  foreach(int size in new[]{10,64,78,547}){
   byte[] b=new byte[size];int d=size<78?1:3;
   b[0]=(byte)(d==1?1:17);b[d+1]=255;b[d+7]=80;b[d+8]=200;
   int[] hat={1,3,2,6,4,12,8,9,0};
   for(int k=0;k<9;k++){b[d+4]=(byte)k;Check(Devices.Frame.Sony(b).buttons==hat[k]);}
   for(int i=4;i<18;i++){
    int index=d+(i<8?4:i==14||i==15?6:5);
    int bit=i<8?i:i<10?i-8:i<14?i-6:i<16?i-14:i-14;
    b[index]|=(byte)(1<<bit);Check(Devices.Frame.Sony(b).buttons==(1<<i));b[index]=(byte)(index==d+4?8:0);
   }
   var p=Devices.Frame.Sony(b);Check(p.lx==-1&&p.ly==1&&p.lt==80&&p.rt==200);
  }
  Check(Devices.Frame.Sony(new byte[3])==null);
  var stream=new Devices.Stream();stream.Publish(new Devices.Frame{buttons=1});stream.Publish(new Devices.Frame{buttons=2});stream.Publish(new Devices.Frame());
  Check(stream.Drain()==3&&stream.Drain()==0);
  Console.WriteLine(checks+" OK");
 }
}
