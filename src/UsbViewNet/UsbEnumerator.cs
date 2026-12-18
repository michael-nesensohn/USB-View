using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using UsbViewNet.Native;

namespace UsbViewNet
{
    /// <summary>
    /// Liest den USB-Geraetebaum wie der "USB Device Tree Viewer" (USBView):
    /// Hostcontroller -> Root-Hub -> Ports -> (Hub -> Ports ...).
    /// Jeder Aufruf liest den aktuellen Zustand neu ein (Snapshot).
    /// </summary>
    public sealed class UsbEnumerator
    {
        private const ushort LangEnglishUs = 0x0409;
        private const int MaxDepth = 16;

        /// <summary>Gesamter Baum als flaches Array (Eltern stehen vor ihren Kindern).</summary>
        public UsbNode[] GetTree()
        {
            Builder b = new Builder();
            b.Build();
            return b.Nodes.ToArray();
        }

        /// <summary>Nur echte, angeschlossene Geraete (inkl. externer Hubs).</summary>
        public UsbNode[] GetDevices()
        {
            List<UsbNode> list = new List<UsbNode>();
            foreach (UsbNode n in GetTree())
                if (n.Kind == "Device" || (n.Kind == "Hub" && n.Connected)) list.Add(n);
            return list.ToArray();
        }

        /// <summary>Alle angeschlossenen Geraete mit VID/PID.</summary>
        public UsbNode[] FindDevices(int vendorId, int productId)
        {
            List<UsbNode> list = new List<UsbNode>();
            foreach (UsbNode n in GetDevices())
                if (n.VendorId == vendorId && n.ProductId == productId) list.Add(n);
            return list.ToArray();
        }

        /// <summary>
        /// Spaltenueberschriften der Tabellen (Reihenfolge wie in den Zeilen von
        /// GetTreeTable/GetDevicesTable/FindDevicesTable).
        /// </summary>
        public string[] GetTableColumns()
        {
            return (string[])TableColumns.Clone();
        }

        /// <summary>Gesamter Baum als Tabelle (Zeile 0 = Ueberschriften). Fuer LabVIEW: 2D-String-Array.</summary>
        public string[,] GetTreeTable()
        {
            return ToTable(GetTree());
        }

        /// <summary>Angeschlossene Geraete als Tabelle (Zeile 0 = Ueberschriften).</summary>
        public string[,] GetDevicesTable()
        {
            return ToTable(GetDevices());
        }

        /// <summary>Geraete mit VID/PID als Tabelle (Zeile 0 = Ueberschriften). VID/PID dezimal uebergeben.</summary>
        public string[,] FindDevicesTable(int vendorId, int productId)
        {
            return ToTable(FindDevices(vendorId, productId));
        }

        private static readonly string[] TableColumns =
        {
            "Id", "ParentId", "Depth", "Kind", "Name", "Port", "IsHub", "Connected", "ConnectionStatus",
            "VID", "PID", "bcdUSB", "ClassName", "Speed", "Manufacturer", "Product", "Serial",
            "MaxPowerMa", "DriverKey", "Error", "DeviceDescription", "ComPort", "Mode",
            "PowerSource", "ProblemCode", "Problem", "Warning"
        };

        internal static string[,] ToTable(UsbNode[] nodes)
        {
            string[,] t = new string[nodes.Length + 1, TableColumns.Length];
            for (int c = 0; c < TableColumns.Length; c++) t[0, c] = TableColumns[c];
            for (int i = 0; i < nodes.Length; i++)
            {
                UsbNode n = nodes[i];
                string[] row =
                {
                    n.Id.ToString(), n.ParentId.ToString(), n.Depth.ToString(), n.Kind, n.Name, n.Port.ToString(),
                    n.IsHub ? "1" : "0", n.Connected ? "1" : "0", n.ConnectionStatus,
                    n.VendorId.ToString("X4"), n.ProductId.ToString("X4"), n.BcdUsb.ToString("X4"),
                    n.ClassName, n.Speed, n.Manufacturer, n.Product, n.Serial,
                    n.MaxPowerMa.ToString(), n.DriverKey, n.Error, n.DeviceDescription, n.ComPort, n.Mode,
                    n.PowerSource, n.ProblemCode >= 0 ? n.ProblemCode.ToString() : "", n.Problem, n.Warning
                };
                for (int c = 0; c < row.Length; c++) t[i + 1, c] = row[c] ?? string.Empty;
            }
            return t;
        }

        /// <summary>Den Baum als eingerueckten Text (USBView-aehnlich) ausgeben.</summary>
        public string GetTreeText()
        {
            StringBuilder sb = new StringBuilder();
            foreach (UsbNode n in GetTree())
            {
                sb.Append(' ', n.Depth * 2).AppendLine(n.ToString());
                if (n.Error != null) sb.Append(' ', n.Depth * 2 + 4).AppendLine("! " + n.Error);
            }
            return sb.ToString();
        }

        /// <summary>Rohen Configuration-Descriptor parsen (z.B. wenn die Bytes in LabVIEW vorliegen).</summary>
        public UsbConfigInfo ParseConfigDescriptor(byte[] data)
        {
            return UsbDescriptorParser.ParseConfiguration(data);
        }

        // ------------------------------------------------------------------------------------

        private sealed class Builder
        {
            public readonly List<UsbNode> Nodes = new List<UsbNode>();
            private Dictionary<string, string> descriptions;
            private Dictionary<string, string> comPorts;
            private Dictionary<string, int> problems;

            private UsbNode Add(string kind, int parentId, int depth)
            {
                UsbNode n = new UsbNode { Id = Nodes.Count, ParentId = parentId, Depth = depth, Kind = kind };
                Nodes.Add(n);
                return n;
            }

            public void Build()
            {
                descriptions = DeviceRegistry.BuildDriverKeyMap();
                comPorts = DeviceRegistry.BuildComPortMap();
                problems = DeviceRegistry.BuildProblemMap();
                try { BuildHostControllers(); }
                finally { ComputeWarnings(); }
            }

            private void BuildHostControllers()
            {
                Guid guid = NativeMethods.GuidUsbHostController;
                IntPtr set = NativeMethods.SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero,
                    NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);
                if (set == NativeMethods.InvalidHandleValue)
                    throw new InvalidOperationException("SetupDiGetClassDevs fehlgeschlagen (Win32 " + Marshal.GetLastWin32Error() + ").");
                try
                {
                    for (int i = 0; ; i++)
                    {
                        NativeMethods.SP_DEVICE_INTERFACE_DATA ifData = new NativeMethods.SP_DEVICE_INTERFACE_DATA();
                        ifData.cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVICE_INTERFACE_DATA));
                        if (!NativeMethods.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref ifData))
                        {
                            if (Marshal.GetLastWin32Error() == NativeMethods.ERROR_NO_MORE_ITEMS) break;
                            throw new InvalidOperationException("SetupDiEnumDeviceInterfaces fehlgeschlagen (Win32 " + Marshal.GetLastWin32Error() + ").");
                        }
                        string description;
                        string path = GetInterfacePath(set, ref ifData, out description);
                        if (path == null) continue;
                        AddHostController(path, description);
                    }
                }
                finally
                {
                    NativeMethods.SetupDiDestroyDeviceInfoList(set);
                }
            }

            private static string GetInterfacePath(IntPtr set, ref NativeMethods.SP_DEVICE_INTERFACE_DATA ifData, out string description)
            {
                description = null;
                NativeMethods.SP_DEVINFO_DATA devInfo = new NativeMethods.SP_DEVINFO_DATA();
                devInfo.cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVINFO_DATA));
                int required;
                NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out required, ref devInfo);
                if (required <= 0) return null;

                IntPtr detail = Marshal.AllocHGlobal(required);
                try
                {
                    // cbSize der DETAIL_DATA_W-Struktur: 8 auf x64, 6 auf x86
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref ifData, detail, required, out required, ref devInfo))
                        return null;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));

                    byte[] buf = new byte[512];
                    int type, need;
                    if (NativeMethods.SetupDiGetDeviceRegistryProperty(set, ref devInfo, NativeMethods.SPDRP_DEVICEDESC,
                            out type, buf, buf.Length, out need) && need >= 2)
                        description = Encoding.Unicode.GetString(buf, 0, Math.Min(need, buf.Length) & ~1).TrimEnd('\0');
                    return path;
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }

            private void AddHostController(string path, string description)
            {
                UsbNode hc = Add("HostController", -1, 0);
                hc.Name = description ?? "USB Host Controller";
                hc.DevicePath = path;
                hc.Connected = true;

                using (SafeFileHandle h = UsbIoctl.Open(path))
                {
                    if (h == null) { hc.Error = "Hostcontroller kann nicht geoeffnet werden (Win32 " + Marshal.GetLastWin32Error() + ")."; return; }
                    string rootName = UsbIoctl.GetName(h, UsbIoctl.GetRootHubName, -1);
                    string hubPath = UsbIoctl.ToDevicePath(rootName);
                    if (hubPath == null) { hc.Error = "Root-Hub-Name nicht lesbar."; return; }

                    UsbNode root = Add("RootHub", hc.Id, 1);
                    root.Name = "Root Hub";
                    root.IsHub = true;
                    root.Connected = true;
                    root.DevicePath = hubPath;
                    EnumerateHubPorts(root);
                }
            }

            /// <summary>Liest die Hub-Informationen und haengt alle Ports als Kinder von hubNode ein.</summary>
            private void EnumerateHubPorts(UsbNode hubNode)
            {
                using (SafeFileHandle h = UsbIoctl.Open(hubNode.DevicePath))
                {
                    if (h == null) { hubNode.Error = "Hub kann nicht geoeffnet werden (Win32 " + Marshal.GetLastWin32Error() + ")."; return; }

                    byte[] info = new byte[76];                 // USB_NODE_INFORMATION
                    int ret;
                    if (!UsbIoctl.Control(h, UsbIoctl.GetNodeInformation, info, info, out ret) || BitConverter.ToInt32(info, 0) != 0)
                    { hubNode.Error = "Hub-Informationen nicht lesbar."; return; }
                    int ports = info[6];                        // USB_HUB_DESCRIPTOR.bNumberOfPorts
                    hubNode.NumberOfPorts = ports;
                    hubNode.HubIsBusPowered = info[75] != 0;

                    if (hubNode.Depth >= MaxDepth) { hubNode.Error = "Maximale Tiefe erreicht."; return; }
                    for (int port = 1; port <= ports; port++)
                        AddPort(h, hubNode, port);
                }
            }

            private void AddPort(SafeFileHandle hub, UsbNode parent, int port)
            {
                // USB_NODE_CONNECTION_INFORMATION_EX (packed): Index 0, DevDesc 4..21, CfgValue 22, Speed 23,
                // IsHub 24, Address 25..26, OpenPipes 27..30, Status 31..34
                byte[] ci = new byte[512];
                UsbIoctl.WriteInt32(ci, 0, port);
                int ret;
                bool ex = UsbIoctl.Control(hub, UsbIoctl.GetNodeConnectionInformationEx, ci, ci, out ret);
                if (!ex)
                {
                    ci = new byte[512];
                    UsbIoctl.WriteInt32(ci, 0, port);
                    if (!UsbIoctl.Control(hub, UsbIoctl.GetNodeConnectionInformation, ci, ci, out ret))
                    {
                        UsbNode failed = Add("Port", parent.Id, parent.Depth + 1);
                        failed.Port = port;
                        failed.ConnectionStatus = "Unknown";
                        failed.Error = "Verbindungsinformation nicht lesbar (Win32 " + Marshal.GetLastWin32Error() + ").";
                        return;
                    }
                }

                int status = BitConverter.ToInt32(ci, 31);
                bool connected = status == 1;                   // DeviceConnected
                UsbNode node = Add(connected ? "Device" : "Port", parent.Id, parent.Depth + 1);
                node.Port = port;
                node.ConnectionStatus = StatusName(status);
                node.Connected = connected;
                if (!connected) return;

                byte[] dd = new byte[18];
                Buffer.BlockCopy(ci, 4, dd, 0, 18);
                UsbDescriptorParser.ApplyDeviceDescriptor(node, dd);
                node.DeviceAddress = BitConverter.ToUInt16(ci, 25);
                node.IsHub = ci[24] != 0;
                node.Speed = ex ? SpeedName(ci[23]) : SpeedName(ci[23] != 0 ? (byte)0 : (byte)1);   // alt: LowSpeed-Flag

                // Strings
                byte iMan = dd[14], iProd = dd[15], iSer = dd[16];
                node.Manufacturer = UsbIoctl.GetString(hub, port, iMan, LangEnglishUs);
                node.Product = UsbIoctl.GetString(hub, port, iProd, LangEnglishUs);
                node.Serial = UsbIoctl.GetString(hub, port, iSer, LangEnglishUs);
                node.DriverKey = UsbIoctl.GetName(hub, UsbIoctl.GetNodeConnectionDriverKeyName, port);
                string desc;
                if (node.DriverKey != null && descriptions.TryGetValue(node.DriverKey, out desc))
                    node.DeviceDescription = desc;
                string com;
                if (node.DriverKey != null && comPorts.TryGetValue(node.DriverKey, out com))
                    node.ComPort = com;
                int problem;
                if (node.DriverKey != null && problems.TryGetValue(node.DriverKey, out problem))
                {
                    node.ProblemCode = problem;
                    node.Problem = DeviceRegistry.ProblemText(problem);
                }
                node.Name = !string.IsNullOrEmpty(node.Product) ? node.Product
                          : !string.IsNullOrEmpty(node.DeviceDescription) ? node.DeviceDescription
                          : node.IsHub ? "USB Hub" : "USB Device";

                // USB 3: Betriebsgeschwindigkeit ueber CONNECTION_INFORMATION_EX_V2 (SuperSpeed / SuperSpeedPlus)
                byte[] v2 = new byte[16];
                UsbIoctl.WriteInt32(v2, 0, port);
                UsbIoctl.WriteInt32(v2, 4, 16);   // Length
                UsbIoctl.WriteInt32(v2, 8, 4);    // SupportedUsbProtocols: Usb300 anfragen
                if (UsbIoctl.Control(hub, UsbIoctl.GetNodeConnectionInformationExV2, v2, v2, out ret))
                {
                    int flags = BitConverter.ToInt32(v2, 12);
                    if ((flags & 0x4) != 0) node.Speed = "SuperSpeedPlus";
                    else if ((flags & 0x1) != 0) node.Speed = "SuperSpeed";
                }

                // Configuration
                byte[] cfg = UsbIoctl.GetConfigurationDescriptor(hub, port, 0);
                if (cfg != null)
                {
                    node.ConfigDescriptor = cfg;
                    try
                    {
                        node.Config = UsbDescriptorParser.ParseConfiguration(cfg);
                        node.Mode = UsbDescriptorParser.DetectMode(node.Config);
                        node.PowerSource = node.Config.SelfPowered ? "Self" : "Bus";
                    }
                    catch (ArgumentException) { node.Error = "Configuration-Descriptor nicht parsbar."; }
                }
                else if (node.Error == null)
                {
                    node.Error = "Configuration-Descriptor nicht lesbar.";
                }

                // Externer Hub: rekursiv absteigen
                if (node.IsHub)
                {
                    node.Kind = "Hub";
                    string name = UsbIoctl.GetName(hub, UsbIoctl.GetNodeConnectionName, port);
                    node.DevicePath = UsbIoctl.ToDevicePath(name);
                    if (node.DevicePath != null) EnumerateHubPorts(node);
                    else node.Error = "Hub-Name nicht lesbar.";
                }
            }

            /// <summary>Wertet Port-Status, Windows-Problemcode und angeforderten Strom aus und schreibt Node.Warning.</summary>
            private void ComputeWarnings()
            {
                foreach (UsbNode n in Nodes)
                {
                    List<string> w = new List<string>();

                    // Port-Fehler (auch wenn kein Geraet "verbunden" ist, z.B. zu wenig Strom, Ueberstrom)
                    if (n.Kind == "Port" && n.ConnectionStatus != null && n.ConnectionStatus != "NoDeviceConnected"
                        && n.ConnectionStatus != "DeviceEnumerating" && n.ConnectionStatus != "DeviceReset" && n.ConnectionStatus != "Unknown")
                        w.Add("Port: " + PortStatusText(n.ConnectionStatus));
                    else if (n.Kind == "Device" || n.Kind == "Hub")
                    {
                        if (n.ConnectionStatus != null && n.ConnectionStatus != "DeviceConnected"
                            && n.ConnectionStatus != "DeviceEnumerating" && n.ConnectionStatus != "DeviceReset")
                            w.Add("Port: " + PortStatusText(n.ConnectionStatus));
                    }

                    // Windows-Problemcode
                    if (n.ProblemCode > 0)
                        w.Add("Windows-Problem " + n.ProblemCode + ": " + n.Problem);

                    // Strombedarf
                    if (n.Connected && n.Kind != "HostController" && n.Kind != "RootHub" && n.ParentId >= 0)
                    {
                        UsbNode parent = Nodes[n.ParentId];
                        int ma = n.MaxPowerMa;
                        if (ma > 0 && parent.Kind == "Hub" && parent.HubIsBusPowered && ma > 100)
                            w.Add("fordert " + ma + " mA an, Hub ohne eigenes Netzteil liefert max. 100 mA je Port");
                        else if (ma > 500 && n.BcdUsb < 0x0300 && n.Speed != "SuperSpeed" && n.Speed != "SuperSpeedPlus")
                            w.Add("fordert " + ma + " mA an, USB 2 erlaubt max. 500 mA");
                        else if (ma > 900)
                            w.Add("fordert " + ma + " mA an, USB 3 erlaubt max. 900 mA");
                    }

                    n.Warning = string.Join("; ", w.ToArray());
                }
            }

            private static string PortStatusText(string s)
            {
                switch (s)
                {
                    case "DeviceFailedEnumeration": return "Enumeration fehlgeschlagen";
                    case "DeviceGeneralFailure": return "allgemeiner Fehler";
                    case "DeviceCausedOvercurrent": return "Ueberstrom";
                    case "DeviceNotEnoughPower": return "zu wenig Strom am Port";
                    case "DeviceNotEnoughBandwidth": return "zu wenig Bandbreite";
                    case "DeviceHubNestedTooDeeply": return "Hubs zu tief verschachtelt";
                    case "DeviceInLegacyHub": return "Geraet an einem alten Hub (nicht unterstuetzt)";
                    default: return s;
                }
            }

            private static string StatusName(int s)
            {
                switch (s)
                {
                    case 0: return "NoDeviceConnected";
                    case 1: return "DeviceConnected";
                    case 2: return "DeviceFailedEnumeration";
                    case 3: return "DeviceGeneralFailure";
                    case 4: return "DeviceCausedOvercurrent";
                    case 5: return "DeviceNotEnoughPower";
                    case 6: return "DeviceNotEnoughBandwidth";
                    case 7: return "DeviceHubNestedTooDeeply";
                    case 8: return "DeviceInLegacyHub";
                    case 9: return "DeviceEnumerating";
                    case 10: return "DeviceReset";
                    default: return "Status" + s;
                }
            }

            private static string SpeedName(byte s)
            {
                switch (s)
                {
                    case 0: return "Low-Speed";
                    case 1: return "Full-Speed";
                    case 2: return "High-Speed";
                    case 3: return "SuperSpeed";
                    default: return "Unknown";
                }
            }
        }
    }
}
