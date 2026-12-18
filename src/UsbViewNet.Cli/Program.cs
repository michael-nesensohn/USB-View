using System;
using UsbViewNet;

internal static class Program
{
    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("UsbViewNet CLI ({0}-bit process)", Environment.Is64BitProcess ? 64 : 32);
        UsbEnumerator e = new UsbEnumerator();
        Console.Write(e.GetTreeText());
        Console.WriteLine();
        foreach (UsbNode d in e.GetDevices())
        {
            Console.WriteLine("{0:X4}:{1:X4}  {2} | {3} | SN={4} | {5} | {6} mA",
                d.VendorId, d.ProductId, d.Manufacturer, d.Product, d.Serial, d.Speed, d.MaxPowerMa);
        }
        return 0;
    }
}
