using System;
using System.IO;
using System.Reflection;
using System.Linq;

internal static class DesktopProbe
{
    [STAThread]
    private static int Main()
    {
        try{return Run();}
        catch(Exception error){Console.WriteLine(error.GetType().FullName+": "+error.Message);return 1;}
    }
    private static int Run()
    {
        int checkedFiles=0,found=0;
        foreach(var folder in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory})
        {
            string root=Environment.GetFolderPath(folder);if(!Directory.Exists(root)) continue;
            foreach(string file in Directory.EnumerateFiles(root).Take(2))
            {
                checkedFiles++;
                var position=DesktopTarget.Locate(file);
                if(position!=null){found++;Console.WriteLine("Desktop icon located: "+position);break;}
            }
            if(found>0) break;
        }
        Console.WriteLine("Read-only desktop probe: "+checkedFiles+" candidates, "+found+" located. No files modified.");
        Console.WriteLine(DesktopTarget.Diagnostic);
        return found>0?0:2;
    }
}
