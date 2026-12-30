using System;
using System.Drawing;
class TesteMemoria{
 static void Main(string[] args){
  string id="PadLink-synthetic-RC3-45207";
  var p=new PadLink.Palette(id);
  if(args.Length==0||args[0]=="save"){
   if(!p.Save(id,Color.Blue)||!p.Remember(id,Color.FromArgb(21,126,250),""))throw new Exception("Erro de gravação");
   if(args.Length>0)return;
  }
  try{
   var reloaded=new PadLink.Palette(id);
   if(reloaded.original.ToArgb()!=Color.Blue.ToArgb()||reloaded.active.ToArgb()!=Color.FromArgb(21,126,250).ToArgb())throw new Exception("Cor perdida");
   reloaded.Remember(id,reloaded.original,"");
   if(new PadLink.Palette(id).active.ToArgb()!=Color.Blue.ToArgb())throw new Exception("Cor original");
   reloaded.Remember(id,Color.Black,"test");
   var dark=new PadLink.Palette(id);
   if(!dark.useSDL||dark.active.ToArgb()!=Color.Black.ToArgb()||dark.active.IsEmpty)throw new Exception("LED apagado");
   Console.WriteLine("Cores original, ativa e desligada OK");
  }finally{PadLink.Palette.EraseTest(id);}
 }
}
