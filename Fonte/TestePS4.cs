using System;
class TestePS4{
 static void Test(int len,byte id,byte status,string expected,string via="Bluetooth"){
  byte[] b=new byte[len]; b[0]=id;
  if(len>32)b[id==17?32:30]=status;
  var value=Devices.Decode(b,ref via);
  if(value!=expected)throw new Exception(value+" != "+expected);
 }
 static void Main(){
  Test(10,1,0,"Indisponível");Test(547,1,0,"Indisponível");Test(64,1,0,"Indisponível");
  Test(78,17,7,"70–79%");Test(78,17,0x17,"70–79% • Carga");Test(78,17,27,"100% • Cheia");
  Test(78,17,30,"Indisponível");Test(78,17,15,"Indisponível");Test(78,17,10,"100%");
  Test(547,17,5,"50–59%");Test(64,1,19,"30–39% • Carga","USB / receptor");
  Test(77,17,7,"Indisponível");Test(78,99,1,"Indisponível");
  Console.WriteLine("13 OK");
 }
}
