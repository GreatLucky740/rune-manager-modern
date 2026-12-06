using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RuneManagerModernUpdater {
  static class Program {
    [STAThread]
    static string L(string fr,string en){return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="fr"?fr:en;}
    static void Main(string[] args) {
      try {
        string target=Arg(args,"--target")??DetectInstallRoot();
        int waitPid;int.TryParse(Arg(args,"--wait")??"0",out waitPid);
        if(string.IsNullOrEmpty(target)||!LooksLikeInstall(target)){
          MessageBox.Show(L("Rune Manager introuvable.\r\nLance l'appli une fois, puis relance cette mise à jour.","Rune Manager not found.\r\nStart the app once, then run this update again."),L("Mise à jour Rune Manager","Rune Manager update"),MessageBoxButtons.OK,MessageBoxIcon.Information);
          return;
        }
        if(waitPid>0){
          try{Process.GetProcessById(waitPid).WaitForExit(120000);}catch{}
        }
        StopApp(target);
        string data=Path.Combine(target,"Donnees");
        Directory.CreateDirectory(data);
        string core=Path.Combine(data,"Rune_Manager_Modern_Core.exe");
        string pending=Path.Combine(data,"Rune_Manager_Modern_Core.pending.exe");
        ExtractPayload(pending);
        ReplaceFile(pending,core);
        try{File.Delete(pending);}catch{}
        WriteData(data,"Payload.Season","season38.json");
        WriteData(data,"Payload.Meta","rta-meta-top300.json");
        WriteMonsterFile(data,"Payload.Catalog","catalog.json");
        ExtractIconPack(data,"Payload.Icons");
        WritePvpFile(data,"Payload.Teams","teams.json");
        WritePvpFile(data,"Payload.Cairos","cairos.json");
        string launcher=Path.Combine(target,"Rune_Manager_Modern.exe");
        string start=File.Exists(launcher)?launcher:core;
        Process.Start(new ProcessStartInfo(start){UseShellExecute=true,WorkingDirectory=File.Exists(launcher)?target:data});
      } catch(Exception ex) {
        MessageBox.Show(L("La mise à jour n'a pas pu être terminée :\r\n","The update could not be finished:\r\n")+ex.Message+L("\r\n\r\nFerme Rune Manager puis relance cet exe.","\r\n\r\nClose Rune Manager, then run this exe again."),L("Erreur de mise à jour","Update error"),MessageBoxButtons.OK,MessageBoxIcon.Error);
      }
    }
    static string Arg(string[] args,string name){
      for(int i=0;i<args.Length-1;i++)if(string.Equals(args[i],name,StringComparison.OrdinalIgnoreCase))return args[i+1];
      return null;
    }
    static string DetectInstallRoot(){
      foreach(string name in new[]{"Rune_Manager_Modern_Core","Rune_Manager_Modern"}){
        foreach(var p in Process.GetProcessesByName(name)){
          try{
            string path=p.MainModule.FileName;
            string dir=Path.GetDirectoryName(path);
            if(string.Equals(name,"Rune_Manager_Modern_Core",StringComparison.OrdinalIgnoreCase)){
              var parent=Directory.GetParent(dir);if(parent!=null)dir=parent.FullName;
            }
            if(LooksLikeInstall(dir))return dir;
          }catch{}
        }
      }
      string here=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
      if(LooksLikeInstall(here))return here;
      var up=Directory.GetParent(here);if(up!=null&&LooksLikeInstall(up.FullName))return up.FullName;
      return null;
    }
    static bool LooksLikeInstall(string root){
      if(string.IsNullOrEmpty(root)||!Directory.Exists(root))return false;
      return File.Exists(Path.Combine(root,"Rune_Manager_Modern.exe"))||File.Exists(Path.Combine(root,"Donnees","Rune_Manager_Modern_Core.exe"));
    }
    static void StopApp(string target){
      foreach(string name in new[]{"Rune_Manager_Modern","Rune_Manager_Modern_Core"}){
        foreach(var process in Process.GetProcessesByName(name)){
          try{
            string path=process.MainModule.FileName;
            if(path.StartsWith(target,StringComparison.OrdinalIgnoreCase)){
              process.CloseMainWindow();
              if(!process.WaitForExit(2500)){process.Kill();process.WaitForExit(2500);}
            }
          }catch{}
        }
      }
      Thread.Sleep(400);
    }
    static void WriteData(string dataRoot,string resource,string fileName){
      using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
        if(src==null)return;
        string dir=Path.Combine(dataRoot,"assets","rta");
        Directory.CreateDirectory(dir);
        string dest=Path.Combine(dir,fileName);
        string pending=dest+".pending";
        using(var dst=File.Create(pending)){
          var buf=new byte[64*1024];int n;
          while((n=src.Read(buf,0,buf.Length))>0)dst.Write(buf,0,n);
        }
        ReplaceFile(pending,dest);
        try{File.Delete(pending);}catch{}
      }
    }
    static void WriteMonsterFile(string dataRoot,string resource,string fileName){
      using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
        if(src==null)return;
        string dir=Path.Combine(dataRoot,"assets","monsters");
        Directory.CreateDirectory(dir);
        string dest=Path.Combine(dir,fileName);
        string pending=dest+".pending";
        using(var dst=File.Create(pending)){
          var buf=new byte[64*1024];int n;
          while((n=src.Read(buf,0,buf.Length))>0)dst.Write(buf,0,n);
        }
        ReplaceFile(pending,dest);
        try{File.Delete(pending);}catch{}
      }
    }
    static void WritePvpFile(string dataRoot,string resource,string fileName){
      using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
        if(src==null)return;
        string dir=Path.Combine(dataRoot,"assets","pvp");
        Directory.CreateDirectory(dir);
        string dest=Path.Combine(dir,fileName);
        string pending=dest+".pending";
        using(var dst=File.Create(pending)){
          var buf=new byte[64*1024];int n;
          while((n=src.Read(buf,0,buf.Length))>0)dst.Write(buf,0,n);
        }
        ReplaceFile(pending,dest);
        try{File.Delete(pending);}catch{}
      }
    }
    static void ExtractIconPack(string dataRoot,string resource){
      using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
        if(src==null)return;
        string dir=Path.Combine(dataRoot,"assets","monsters");
        Directory.CreateDirectory(dir);
        var br=new BinaryReader(src);
        byte[] magic=br.ReadBytes(4);
        if(magic.Length!=4||magic[0]!=(byte)'R'||magic[1]!=(byte)'M'||magic[2]!=(byte)'I'||magic[3]!=(byte)'C')return;
        int count=br.ReadInt32();
        for(int i=0;i<count;i++){
          int nameLen=br.ReadInt32();
          if(nameLen<=0||nameLen>200)throw new InvalidOperationException("Pack icônes illisible.");
          string name=Encoding.UTF8.GetString(br.ReadBytes(nameLen));
          if(name.IndexOf("..")>=0||name.IndexOf('/')>=0||name.IndexOf('\\')>=0)throw new InvalidOperationException("Pack icônes illisible.");
          int len=br.ReadInt32();
          if(len<0||len>20000000)throw new InvalidOperationException("Pack icônes illisible.");
          byte[] bytes=br.ReadBytes(len);
          if(bytes.Length!=len)throw new EndOfStreamException();
          string dest=Path.Combine(dir,name);
          string pending=dest+".pending";
          File.WriteAllBytes(pending,bytes);
          ReplaceFile(pending,dest);
          try{File.Delete(pending);}catch{}
        }
      }
    }
    static void ExtractPayload(string dest){
      using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.Core")){
        if(src==null)throw new InvalidOperationException("Le moteur de mise à jour est absent de l'exe.");
        using(var dst=File.Create(dest)){
          var buf=new byte[64*1024];int n;
          while((n=src.Read(buf,0,buf.Length))>0)dst.Write(buf,0,n);
        }
      }
    }
    static void ReplaceFile(string pending,string core){
      for(int i=0;i<40;i++){
        try{File.Copy(pending,core,true);if(new FileInfo(core).Length==new FileInfo(pending).Length)return;}catch{}
        Thread.Sleep(250);
      }
      throw new IOException("Impossible de remplacer Rune_Manager_Modern_Core.exe.");
    }
  }
}
