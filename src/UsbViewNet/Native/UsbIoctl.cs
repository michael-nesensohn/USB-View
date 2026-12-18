using System;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace UsbViewNet.Native
{
    /// <summary>
    /// IOCTLs aus usbioctl.h, wie sie USBView verwendet. Die Puffer werden bewusst als rohe
    /// byte[] mit festen Offsets gelesen (die Windows-Strukturen sind packed) - dadurch
    /// ist der Code unabhaengig von der Bitness.
    /// </summary>
    internal static class UsbIoctl
    {
        // CTL_CODE(FILE_DEVICE_USB=0x22, function, METHOD_BUFFERED, FILE_ANY_ACCESS) = 0x220000 | (function << 2)
        public const uint GetRootHubName = 0x220408;                    // function 258 (HCD)
        public const uint GetNodeInformation = 0x220408;                // function 258
        public const uint GetNodeConnectionInformation = 0x22040C;      // function 259
        public const uint GetDescriptorFromNodeConnection = 0x220410;   // function 260
        public const uint GetNodeConnectionName = 0x220414;             // function 261
        public const uint GetNodeConnectionDriverKeyName = 0x220420;    // function 264
        public const uint GetNodeConnectionInformationEx = 0x220448;    // function 274
        public const uint GetNodeConnectionInformationExV2 = 0x22045C;  // function 279

        public const byte DescriptorTypeDevice = 1;
        public const byte DescriptorTypeConfiguration = 2;
        public const byte DescriptorTypeString = 3;

        /// <summary>Oeffnet einen Hub/Hostcontroller. Gibt null zurueck, wenn das nicht moeglich ist.</summary>
        public static SafeFileHandle Open(string path)
        {
            SafeFileHandle h = NativeMethods.CreateFile(path, NativeMethods.GENERIC_WRITE,
                NativeMethods.FILE_SHARE_WRITE, IntPtr.Zero, NativeMethods.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            return h;
        }

        /// <summary>Name aus dem Root-Hub-Namen bzw. Connection-Namen in einen oeffenbaren Pfad umwandeln.</summary>
        public static string ToDevicePath(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith(@"\\?\") || name.StartsWith(@"\\.\")) return name;
            if (name.StartsWith(@"\??\")) return @"\\.\" + name.Substring(4);
            return @"\\.\" + name;
        }

        public static bool Control(SafeFileHandle h, uint code, byte[] inBuf, byte[] outBuf, out int returned)
        {
            return NativeMethods.DeviceIoControl(h, code, inBuf, inBuf == null ? 0 : inBuf.Length,
                outBuf, outBuf.Length, out returned, IntPtr.Zero);
        }

        /// <summary>
        /// Liest einen Namen (Root-Hub-Name, Connection-Name, Driver-Key-Name).
        /// connectionIndex &lt; 0: Root-Hub-Name (Header 4 Byte), sonst Header 8 Byte.
        /// </summary>
        public static string GetName(SafeFileHandle h, uint code, int connectionIndex)
        {
            int header = connectionIndex < 0 ? 4 : 8;
            int actualOffset = connectionIndex < 0 ? 0 : 4;
            int size = 1024;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                byte[] buf = new byte[size];
                if (connectionIndex >= 0) WriteInt32(buf, 0, connectionIndex);
                int returned;
                if (!Control(h, code, connectionIndex >= 0 ? buf : null, buf, out returned)) return null;
                int actual = BitConverter.ToInt32(buf, actualOffset);
                if (actual > size) { size = actual; continue; }
                int len = Math.Min(actual, returned) - header;
                if (len <= 0) return null;
                return Encoding.Unicode.GetString(buf, header, len & ~1).TrimEnd('\0');
            }
            return null;
        }

        /// <summary>Ein Descriptor ueber den Hub anfordern (GET_DESCRIPTOR). Gibt die Nutzdaten zurueck oder null.</summary>
        public static byte[] GetDescriptor(SafeFileHandle h, int port, byte type, byte index, ushort langId, int length)
        {
            byte[] buf = new byte[12 + length];
            WriteInt32(buf, 0, port);
            buf[4] = 0x80;                     // bmRequestType: device-to-host, standard, device
            buf[5] = 0x06;                     // GET_DESCRIPTOR
            buf[6] = index;                    // wValue low
            buf[7] = type;                     // wValue high
            buf[8] = (byte)(langId & 0xFF);    // wIndex
            buf[9] = (byte)(langId >> 8);
            buf[10] = (byte)(length & 0xFF);   // wLength
            buf[11] = (byte)(length >> 8);
            int returned;
            if (!Control(h, GetDescriptorFromNodeConnection, buf, buf, out returned) || returned <= 12) return null;
            byte[] data = new byte[returned - 12];
            Buffer.BlockCopy(buf, 12, data, 0, data.Length);
            return data;
        }

        public static byte[] GetConfigurationDescriptor(SafeFileHandle h, int port, byte index)
        {
            byte[] head = GetDescriptor(h, port, DescriptorTypeConfiguration, index, 0, 9);
            if (head == null || head.Length < 9) return null;
            int total = head[2] | (head[3] << 8);
            if (total < 9) return head;
            byte[] full = GetDescriptor(h, port, DescriptorTypeConfiguration, index, 0, total);
            return full ?? head;
        }

        public static string GetString(SafeFileHandle h, int port, byte index, ushort langId)
        {
            if (index == 0) return null;
            byte[] d = GetDescriptor(h, port, DescriptorTypeString, index, langId, 255);
            if (d == null || d.Length < 2 || d[1] != DescriptorTypeString) return null;
            int len = Math.Min(d[0], d.Length) - 2;
            if (len <= 0) return string.Empty;
            return Encoding.Unicode.GetString(d, 2, len & ~1);
        }

        public static void WriteInt32(byte[] buf, int offset, int value)
        {
            buf[offset] = (byte)value;
            buf[offset + 1] = (byte)(value >> 8);
            buf[offset + 2] = (byte)(value >> 16);
            buf[offset + 3] = (byte)(value >> 24);
        }
    }
}
