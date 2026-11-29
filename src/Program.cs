using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using ChromecastRemoteIR.Bluetooth;
using ChromecastRemoteIR.UI;

namespace ChromecastRemoteIR
{
    public static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                if (string.Equals(args[0], "--probe", StringComparison.OrdinalIgnoreCase))
                {
                    AttachConsole(-1);
                    return RunProbeAsync().GetAwaiter().GetResult();
                }

                if (string.Equals(args[0], "--smoke-test", StringComparison.OrdinalIgnoreCase))
                {
                    AttachConsole(-1);
                    return RunGuiSmokeTest();
                }
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow win = new MainWindow();
            return app.Run(win);
        }

        private static int RunGuiSmokeTest()
        {
            MainWindow win = new MainWindow();
            win.Measure(new Size(1120, 760));
            win.Arrange(new Rect(0, 0, 1120, 760));
            win.UpdateLayout();
            win.Close();
            Console.WriteLine("GUI smoke test passed.");
            return 0;
        }

        private static async Task<int> RunProbeAsync()
        {
            using (ChromecastRemoteBle ble = new ChromecastRemoteBle())
            {
                ble.OnLog = delegate(string msg) { Console.WriteLine(msg); };
                List<BleRemoteInfo> remotes = await ble.DiscoverPairedRemotesAsync();
                Console.WriteLine("=== Paired BLE Remotes (" + remotes.Count + ") ===");
                BleRemoteInfo target = null;
                for (int i = 0; i < remotes.Count; i++)
                {
                    BleRemoteInfo r = remotes[i];
                    Console.WriteLine("  - " + r.DisplayText + " | Id=" + r.DeviceId);
                    if (target == null && r.HasIrService)
                    {
                        target = r;
                    }
                }

                if (target == null)
                {
                    Console.WriteLine("No paired remote advertising Google IR service (D343BFC0) was found.");
                    return 2;
                }

                Console.WriteLine();
                Console.WriteLine("=== Read-Only Hardware Probe: " + target.Name + " ===");
                RemoteConnectionDetails details = await ble.ConnectAsync(target.DeviceId);
                Console.WriteLine("Name: " + details.Name);
                Console.WriteLine("MAC: " + details.MacAddress);
                Console.WriteLine("Manufacturer: " + (details.Manufacturer ?? "N/A"));
                Console.WriteLine("Model: " + (details.ModelNumber ?? "N/A"));
                Console.WriteLine("Firmware: " + (details.FirmwareRevision ?? "N/A"));
                Console.WriteLine("Hardware: " + (details.HardwareRevision ?? "N/A"));
                Console.WriteLine("Battery: " + (details.BatteryPercent.HasValue ? details.BatteryPercent.Value + "%" : "N/A"));
                Console.WriteLine("MaxPduSize: " + details.MaxPduSize);
                Console.WriteLine("WriteMode: " + details.WriteMode);
                Console.WriteLine("SupportsKeyEventNotify: " + details.SupportsKeyEventNotify);
                return 0;
            }
        }
    }
}
