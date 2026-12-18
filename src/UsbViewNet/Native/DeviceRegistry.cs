using System;
using System.Collections.Generic;
using System.Text;

namespace UsbViewNet.Native
{
    /// <summary>Liest die Windows-Beschreibung (Geraete-Manager) aller USB-Geraete, geordnet nach Driver-Key.</summary>
    internal static class DeviceRegistry
    {
        public static Dictionary<string, string> BuildDriverKeyMap()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            IntPtr set = NativeMethods.SetupDiGetClassDevsEnum(IntPtr.Zero, "USB", IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_ALLCLASSES);
            if (set == NativeMethods.InvalidHandleValue) return map;   // Fallback ist optional
            try
            {
                for (int i = 0; ; i++)
                {
                    NativeMethods.SP_DEVINFO_DATA data = new NativeMethods.SP_DEVINFO_DATA();
                    data.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.SP_DEVINFO_DATA));
                    if (!NativeMethods.SetupDiEnumDeviceInfo(set, i, ref data)) break;
                    string driver = GetString(set, ref data, NativeMethods.SPDRP_DRIVER);
                    if (string.IsNullOrEmpty(driver)) continue;
                    string desc = GetString(set, ref data, NativeMethods.SPDRP_FRIENDLYNAME)
                               ?? GetString(set, ref data, NativeMethods.SPDRP_DEVICEDESC);
                    if (!string.IsNullOrEmpty(desc)) map[driver] = desc;
                }
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return map;
        }

        /// <summary>
        /// COM-Ports je USB-Geraet (Key = Driver-Key des USB-Geraets, Wert z.B. "COM5" oder "COM5, COM6").
        /// Ports von Verbundgeraeten haengen an Kind-Geraeten (MI_xx): ueber die Eltern-Geraete zugeordnet.
        /// </summary>
        public static Dictionary<string, string> BuildComPortMap()
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                // 1) alle USB-Geraete: DevInst -> Driver-Key
                Dictionary<int, string> usb = new Dictionary<int, string>();
                IntPtr uset = NativeMethods.SetupDiGetClassDevsEnum(IntPtr.Zero, "USB", IntPtr.Zero,
                    NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_ALLCLASSES);
                if (uset == NativeMethods.InvalidHandleValue) return result;
                try
                {
                    for (int i = 0; ; i++)
                    {
                        NativeMethods.SP_DEVINFO_DATA d = NewData();
                        if (!NativeMethods.SetupDiEnumDeviceInfo(uset, i, ref d)) break;
                        string driver = GetString(uset, ref d, NativeMethods.SPDRP_DRIVER);
                        if (!string.IsNullOrEmpty(driver)) usb[d.DevInst] = driver;
                    }
                }
                finally { NativeMethods.SetupDiDestroyDeviceInfoList(uset); }

                // 2) alle COM-Port-Geraete: PortName lesen, Eltern aufwaerts bis zum USB-Geraet suchen
                Guid ports = NativeMethods.GuidDevClassPorts;
                IntPtr pset = NativeMethods.SetupDiGetClassDevs(ref ports, IntPtr.Zero, IntPtr.Zero, NativeMethods.DIGCF_PRESENT);
                if (pset == NativeMethods.InvalidHandleValue) return result;
                try
                {
                    for (int i = 0; ; i++)
                    {
                        NativeMethods.SP_DEVINFO_DATA d = NewData();
                        if (!NativeMethods.SetupDiEnumDeviceInfo(pset, i, ref d)) break;
                        string portName = ReadPortName(pset, ref d);
                        if (string.IsNullOrEmpty(portName)) continue;

                        int inst = d.DevInst;
                        for (int level = 0; level < 5; level++)
                        {
                            string driver;
                            if (usb.TryGetValue(inst, out driver))
                            {
                                string old;
                                result[driver] = result.TryGetValue(driver, out old) ? old + ", " + portName : portName;
                                break;
                            }
                            int parent;
                            if (NativeMethods.CM_Get_Parent(out parent, inst, 0) != 0) break;
                            inst = parent;
                        }
                    }
                }
                finally { NativeMethods.SetupDiDestroyDeviceInfoList(pset); }
            }
            catch (Exception)
            {
                // COM-Port ist optional: bei Fehlern leere Zuordnung liefern
            }
            return result;
        }

        /// <summary>
        /// Problemcode laut Geraete-Manager je USB-Geraet (Key = Driver-Key; 0 = in Ordnung).
        /// Hat ein Kind-Geraet (z.B. MI_00 eines Verbundgeraets) ein Problem, wird es dem Elterngeraet zugerechnet.
        /// </summary>
        public static Dictionary<string, int> BuildProblemMap()
        {
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Dictionary<int, string> usb = new Dictionary<int, string>();
                List<KeyValuePair<int, int>> problems = new List<KeyValuePair<int, int>>();   // devInst, Problemcode
                IntPtr set = NativeMethods.SetupDiGetClassDevsEnum(IntPtr.Zero, "USB", IntPtr.Zero,
                    NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_ALLCLASSES);
                if (set == NativeMethods.InvalidHandleValue) return result;
                try
                {
                    for (int i = 0; ; i++)
                    {
                        NativeMethods.SP_DEVINFO_DATA d = NewData();
                        if (!NativeMethods.SetupDiEnumDeviceInfo(set, i, ref d)) break;
                        int status, problem;
                        if (NativeMethods.CM_Get_DevNode_Status(out status, out problem, d.DevInst, 0) != 0) continue;
                        string driver = GetString(set, ref d, NativeMethods.SPDRP_DRIVER);
                        if (!string.IsNullOrEmpty(driver))
                        {
                            usb[d.DevInst] = driver;
                            result[driver] = problem;
                        }
                        if (problem != 0) problems.Add(new KeyValuePair<int, int>(d.DevInst, problem));
                    }
                }
                finally { NativeMethods.SetupDiDestroyDeviceInfoList(set); }

                foreach (KeyValuePair<int, int> p in problems)
                {
                    int inst = p.Key;
                    for (int level = 0; level < 4; level++)
                    {
                        string driver;
                        int cur;
                        if (usb.TryGetValue(inst, out driver) && result.TryGetValue(driver, out cur) && cur == 0)
                            result[driver] = p.Value;
                        int parent;
                        if (NativeMethods.CM_Get_Parent(out parent, inst, 0) != 0) break;
                        inst = parent;
                    }
                }
            }
            catch (Exception)
            {
                // optional
            }
            return result;
        }

        /// <summary>Kurztext zu einem Problemcode des Geraete-Managers (Auswahl der haeufigen Codes).</summary>
        public static string ProblemText(int code)
        {
            switch (code)
            {
                case 0: return "";
                case 1: return "Geraet ist nicht richtig konfiguriert";
                case 3: return "Treiber beschaedigt oder zu wenig Speicher";
                case 10: return "Geraet kann nicht gestartet werden";
                case 12: return "Ressourcenkonflikt";
                case 14: return "Neustart erforderlich";
                case 18: return "Treiber neu installieren";
                case 19: return "Registrierung unvollstaendig oder beschaedigt";
                case 21: return "Windows entfernt das Geraet";
                case 22: return "Geraet ist deaktiviert";
                case 24: return "Geraet nicht vorhanden oder nicht funktionsfaehig";
                case 28: return "Treiber nicht installiert";
                case 29: return "Geraet von der Firmware deaktiviert";
                case 31: return "Geraet arbeitet nicht richtig (Treiber konnte nicht geladen werden)";
                case 32: return "Treiber deaktiviert";
                case 33: return "Geraet benoetigt Ressource nicht verfuegbar";
                case 37: return "Treiber konnte nicht initialisiert werden";
                case 38: return "Treiber konnte nicht geladen werden";
                case 39: return "Treiber beschaedigt oder fehlt";
                case 40: return "Registrierung des Dienstes fehlt";
                case 41: return "Treiber geladen, Geraet nicht gefunden";
                case 43: return "Geraet hat ein Problem gemeldet (von Windows angehalten)";
                case 45: return "Geraet derzeit nicht angeschlossen";
                case 48: return "Treiber von Windows blockiert";
                case 52: return "Treibersignatur kann nicht geprueft werden";
                default: return "Problemcode " + code;
            }
        }

        private static NativeMethods.SP_DEVINFO_DATA NewData()
        {
            NativeMethods.SP_DEVINFO_DATA d = new NativeMethods.SP_DEVINFO_DATA();
            d.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.SP_DEVINFO_DATA));
            return d;
        }

        private static string ReadPortName(IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data)
        {
            IntPtr h = NativeMethods.SetupDiOpenDevRegKey(set, ref data, NativeMethods.DICS_FLAG_GLOBAL, 0,
                NativeMethods.DIREG_DEV, NativeMethods.KEY_QUERY_VALUE);
            if (h == IntPtr.Zero || h == NativeMethods.InvalidHandleValue) return null;
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.RegistryKey.FromHandle(
                new Microsoft.Win32.SafeHandles.SafeRegistryHandle(h, true)))
            {
                return key.GetValue("PortName") as string;
            }
        }

        private static string GetString(IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data, int property)
        {
            byte[] buf = new byte[1024];
            int type, need;
            if (!NativeMethods.SetupDiGetDeviceRegistryProperty(set, ref data, property, out type, buf, buf.Length, out need)
                || need < 2) return null;
            return Encoding.Unicode.GetString(buf, 0, Math.Min(need, buf.Length) & ~1).TrimEnd('\0');
        }
    }
}
