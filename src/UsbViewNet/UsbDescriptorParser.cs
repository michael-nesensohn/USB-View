using System;
using System.Collections.Generic;

namespace UsbViewNet
{
    /// <summary>Parser fuer rohe USB-Descriptors. Reine Logik ohne Windows-Aufrufe (gut testbar).</summary>
    public static class UsbDescriptorParser
    {
        /// <summary>Parst einen kompletten Configuration-Descriptor (Config + Interfaces + Endpoints).</summary>
        public static UsbConfigInfo ParseConfiguration(byte[] data)
        {
            if (data == null || data.Length < 9 || data[1] != 2)
                throw new ArgumentException("Kein gueltiger Configuration-Descriptor.", "data");

            UsbConfigInfo cfg = new UsbConfigInfo();
            cfg.TotalLength = data[2] | (data[3] << 8);
            cfg.ConfigurationValue = data[5];
            cfg.SelfPowered = (data[7] & 0x40) != 0;
            cfg.RemoteWakeup = (data[7] & 0x20) != 0;
            cfg.MaxPowerRaw = data[8];

            List<UsbInterfaceInfo> interfaces = new List<UsbInterfaceInfo>();
            List<UsbEndpointInfo> endpoints = null;
            UsbInterfaceInfo current = null;

            int pos = data[0];
            while (pos + 2 <= data.Length)
            {
                int len = data[pos];
                int type = data[pos + 1];
                if (len < 2 || pos + len > data.Length) break;

                if (type == 4 && len >= 9)           // Interface
                {
                    Flush(current, endpoints);
                    current = new UsbInterfaceInfo
                    {
                        Number = data[pos + 2],
                        AlternateSetting = data[pos + 3],
                        InterfaceClass = data[pos + 5],
                        InterfaceSubClass = data[pos + 6],
                        InterfaceProtocol = data[pos + 7]
                    };
                    endpoints = new List<UsbEndpointInfo>();
                    interfaces.Add(current);
                }
                else if (type == 5 && len >= 7 && current != null)   // Endpoint
                {
                    endpoints.Add(new UsbEndpointInfo
                    {
                        Address = data[pos + 2],
                        Attributes = data[pos + 3],
                        MaxPacketSize = data[pos + 4] | (data[pos + 5] << 8),
                        Interval = data[pos + 6]
                    });
                }
                pos += len;
            }
            Flush(current, endpoints);
            cfg.Interfaces = interfaces.ToArray();
            return cfg;
        }

        private static void Flush(UsbInterfaceInfo itf, List<UsbEndpointInfo> eps)
        {
            if (itf != null && eps != null) itf.Endpoints = eps.ToArray();
        }

        /// <summary>Liest die Felder des 18-Byte Device-Descriptors in einen Knoten.</summary>
        /// <summary>
        /// Betriebsmodus aus den Schnittstellen: DFU-Schnittstelle = Klasse 0xFE, Unterklasse 1;
        /// Protokoll 2 = DFU-Modus (Bootloader), Protokoll 1 = Runtime (Normalbetrieb). Sonst leer.
        /// </summary>
        public static string DetectMode(UsbConfigInfo config)
        {
            if (config == null) return "";
            string mode = "";
            foreach (UsbInterfaceInfo i in config.Interfaces)
            {
                if (i.InterfaceClass != 0xFE || i.InterfaceSubClass != 1) continue;
                if (i.InterfaceProtocol == 2) return "DFU";
                if (i.InterfaceProtocol == 1) mode = "DFU-Runtime";
            }
            return mode;
        }

        public static void ApplyDeviceDescriptor(UsbNode node, byte[] d)
        {
            if (d == null || d.Length < 18) return;
            node.DeviceDescriptor = d;
            node.BcdUsb = (ushort)(d[2] | (d[3] << 8));
            node.DeviceClass = d[4];
            node.DeviceSubClass = d[5];
            node.DeviceProtocol = d[6];
            node.MaxPacketSize0 = d[7];
            node.VendorId = (ushort)(d[8] | (d[9] << 8));
            node.ProductId = (ushort)(d[10] | (d[11] << 8));
            node.BcdDevice = (ushort)(d[12] | (d[13] << 8));
        }
    }
}
