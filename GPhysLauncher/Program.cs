using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GPhys.Launcher
{
    public class Program
    {
        public static void Main(string[] args)
        {
            Console.WriteLine("GPhys is launching...");
            Process.Start(new ProcessStartInfo
            {
                FileName = "steam://rungameid/1533390",
                UseShellExecute = true
            });
            Environment.Exit(0);
        }
    }
}
