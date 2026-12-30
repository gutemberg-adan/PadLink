using System;
class TesteVia{
 static void Test(string expected,params string[] chain){
  if(Devices.Classify(chain)!=expected)throw new Exception(expected);
 }
 static void Main(){
  Test("Bluetooth",@"HID\{00001124-0000-1000-8000-00805f9b34fb}",@"USB\VID_9999");
  Test("Bluetooth",@"BTHENUM\DEV_0000",@"USB\VID_0011");
  Test("USB / receptor",@"HID\VID_054C",@"USB\VID_054C");
  Test("Virtual (ViGEm)",@"USB\VID_045E",@"ROOT\SYSTEM\0001","ViGEmBus");
  Test("Virtual (ScpVBus)","ScpVBus");
  Test("Via não identificada","Controller (XBOX 360 For Windows)");
  Console.WriteLine("6 OK");
 }
}
