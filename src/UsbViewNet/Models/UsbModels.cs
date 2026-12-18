using System;

namespace UsbViewNet
{
    /// <summary>Ein Endpoint-Descriptor.</summary>
    public sealed class UsbEndpointInfo
    {
        public byte Address { get; set; }
        public int Number { get { return Address & 0x0F; } }
        /// <summary>"IN" oder "OUT".</summary>
        public string Direction { get { return (Address & 0x80) != 0 ? "IN" : "OUT"; } }
        /// <summary>Control, Isochronous, Bulk oder Interrupt.</summary>
        public string TransferType
        {
            get
            {
                switch (Attributes & 0x03)
                {
                    case 0: return "Control";
                    case 1: return "Isochronous";
                    case 2: return "Bulk";
                    default: return "Interrupt";
                }
            }
        }
        public byte Attributes { get; set; }
        public int MaxPacketSize { get; set; }
        public byte Interval { get; set; }
    }

    /// <summary>Ein Interface-Descriptor samt zugehoeriger Endpoints.</summary>
    public sealed class UsbInterfaceInfo
    {
        public byte Number { get; set; }
        public byte AlternateSetting { get; set; }
        public byte InterfaceClass { get; set; }
        public byte InterfaceSubClass { get; set; }
        public byte InterfaceProtocol { get; set; }
        public string ClassName { get { return UsbClassNames.Get(InterfaceClass); } }
        public UsbEndpointInfo[] Endpoints { get; set; }
        public UsbInterfaceInfo() { Endpoints = new UsbEndpointInfo[0]; }
    }

    /// <summary>Geparster Configuration-Descriptor.</summary>
    public sealed class UsbConfigInfo
    {
        public byte ConfigurationValue { get; set; }
        public int TotalLength { get; set; }
        public bool SelfPowered { get; set; }
        public bool RemoteWakeup { get; set; }
        /// <summary>bMaxPower in Rohform (Einheit: 2 mA, bei SuperSpeed 8 mA).</summary>
        public byte MaxPowerRaw { get; set; }
        public UsbInterfaceInfo[] Interfaces { get; set; }
        public UsbConfigInfo() { Interfaces = new UsbInterfaceInfo[0]; }
    }

    /// <summary>
    /// Ein Knoten im USB-Baum. Der Baum wird flach geliefert: Id/ParentId statt Rekursion,
    /// das ist in LabVIEW einfacher zu verarbeiten.
    /// </summary>
    public sealed class UsbNode
    {
        public int Id { get; set; }
        /// <summary>-1 beim Hostcontroller.</summary>
        public int ParentId { get; set; }
        public int Depth { get; set; }
        /// <summary>HostController, RootHub, Hub, Device oder Port (Port ohne Geraet).</summary>
        public string Kind { get; set; }
        public string Name { get; set; }
        /// <summary>Portnummer am Hub (1-basiert), 0 bei Hostcontroller/Root-Hub.</summary>
        public int Port { get; set; }
        public bool IsHub { get; set; }
        public bool Connected { get; set; }
        public string ConnectionStatus { get; set; }
        public int NumberOfPorts { get; set; }
        public bool HubIsBusPowered { get; set; }

        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        /// <summary>USB-Version als BCD, z.B. 0x0200.</summary>
        public ushort BcdUsb { get; set; }
        public ushort BcdDevice { get; set; }
        public byte DeviceClass { get; set; }
        public byte DeviceSubClass { get; set; }
        public byte DeviceProtocol { get; set; }
        public string ClassName { get { return UsbClassNames.Get(DeviceClass); } }
        public byte MaxPacketSize0 { get; set; }
        public int DeviceAddress { get; set; }
        /// <summary>Low-Speed, Full-Speed, High-Speed oder SuperSpeed.</summary>
        public string Speed { get; set; }

        public string Manufacturer { get; set; }
        public string Product { get; set; }
        public string Serial { get; set; }
        public string DriverKey { get; set; }
        /// <summary>Gerätebeschreibung laut Windows (Geraete-Manager), auch wenn das Geraet keine Strings liefert.</summary>
        public string DeviceDescription { get; set; }
        /// <summary>COM-Port(s) des Geraets (z.B. "COM5" oder "COM5, COM6"); leer, wenn das Geraet keinen COM-Port hat.</summary>
        public string ComPort { get; set; }
        /// <summary>Betriebsmodus: "DFU" (Bootloader, Schnittstelle 0xFE/1/2), "DFU-Runtime" (Normalbetrieb mit DFU-Schnittstelle, 0xFE/1/1); sonst leer.</summary>
        public string Mode { get; set; }
        /// <summary>Stromquelle laut Configuration-Descriptor: "Bus" (aus dem USB-Port) oder "Self" (eigene Versorgung); leer, wenn unbekannt.</summary>
        public string PowerSource { get; set; }
        /// <summary>Problemcode des Geraete-Managers (0 = in Ordnung, -1 = unbekannt).</summary>
        public int ProblemCode { get; set; }
        /// <summary>Text zum Problemcode (leer wenn kein Problem).</summary>
        public string Problem { get; set; }
        /// <summary>Warnungen (durch "; " getrennt): Port-Fehler, Windows-Problem, zu hoher Strombedarf. Leer = nichts auffaellig.</summary>
        public string Warning { get; set; }
        /// <summary>Geraetepfad (nur Hostcontroller/Hubs: oeffenbarer Pfad).</summary>
        public string DevicePath { get; set; }
        /// <summary>Fehlertext, falls Teile nicht gelesen werden konnten (z.B. Zugriff verweigert).</summary>
        public string Error { get; set; }

        public byte[] DeviceDescriptor { get; set; }
        public byte[] ConfigDescriptor { get; set; }
        public UsbConfigInfo Config { get; set; }

        /// <summary>Max. Stromaufnahme in mA laut Configuration-Descriptor (0 wenn unbekannt).</summary>
        public int MaxPowerMa
        {
            get
            {
                if (Config == null) return 0;
                return Config.MaxPowerRaw * (BcdUsb >= 0x0300 ? 8 : 2);
            }
        }

        public UsbNode()
        {
            ParentId = -1;
            ProblemCode = -1;
            DeviceDescriptor = new byte[0];
            ConfigDescriptor = new byte[0];
        }

        public override string ToString()
        {
            if (Kind == "Device" || (Kind == "Hub" && Port > 0))
                return string.Format("Port[{0}] {1}{2:X4}:{3:X4} {4}{5}", Port, Kind == "Hub" ? "[Hub] " : "", VendorId, ProductId, Name,
                    string.IsNullOrEmpty(ComPort) ? "" : "  [" + ComPort + "]");
            if (Kind == "Port")
                return string.Format("Port[{0}] {1}", Port, ConnectionStatus);
            return Kind + " " + Name;
        }
    }

    internal static class UsbClassNames
    {
        public static string Get(byte c)
        {
            switch (c)
            {
                case 0x00: return "Per Interface";
                case 0x01: return "Audio";
                case 0x02: return "Communications (CDC)";
                case 0x03: return "HID";
                case 0x05: return "Physical";
                case 0x06: return "Image";
                case 0x07: return "Printer";
                case 0x08: return "Mass Storage";
                case 0x09: return "Hub";
                case 0x0A: return "CDC Data";
                case 0x0B: return "Smart Card";
                case 0x0D: return "Content Security";
                case 0x0E: return "Video";
                case 0x0F: return "Personal Healthcare";
                case 0x10: return "Audio/Video";
                case 0xDC: return "Diagnostic";
                case 0xE0: return "Wireless Controller";
                case 0xEF: return "Miscellaneous";
                case 0xFE: return "Application Specific";
                case 0xFF: return "Vendor Specific";
                default: return "Unknown (0x" + c.ToString("X2") + ")";
            }
        }
    }
}
