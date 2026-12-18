using UsbViewNet;
using Xunit;

public class DescriptorParserTests
{
    // Typische HID-Tastatur: 1 Config, 1 Interface (HID, Boot/Keyboard), 1 Interrupt-IN-Endpoint
    private static readonly byte[] KeyboardConfig =
    {
        0x09, 0x02, 0x22, 0x00, 0x01, 0x01, 0x00, 0xA0, 0x32,                    // Configuration, 100 mA, remote wakeup
        0x09, 0x04, 0x00, 0x00, 0x01, 0x03, 0x01, 0x01, 0x00,                    // Interface 0, HID
        0x09, 0x21, 0x11, 0x01, 0x00, 0x01, 0x22, 0x3F, 0x00,                    // HID-Descriptor (wird uebersprungen)
        0x07, 0x05, 0x81, 0x03, 0x08, 0x00, 0x0A                                 // Endpoint 1 IN, Interrupt, 8 Byte, 10 ms
    };

    [Fact]
    public void ParsesConfiguration()
    {
        UsbConfigInfo c = UsbDescriptorParser.ParseConfiguration(KeyboardConfig);
        Assert.Equal(1, c.ConfigurationValue);
        Assert.Equal(0x22, c.TotalLength);
        Assert.False(c.SelfPowered);
        Assert.True(c.RemoteWakeup);
        Assert.Equal(0x32, c.MaxPowerRaw);
        Assert.Single(c.Interfaces);
    }

    [Fact]
    public void ParsesInterfaceAndEndpoint()
    {
        UsbInterfaceInfo i = UsbDescriptorParser.ParseConfiguration(KeyboardConfig).Interfaces[0];
        Assert.Equal(3, i.InterfaceClass);
        Assert.Equal("HID", i.ClassName);
        Assert.Single(i.Endpoints);
        UsbEndpointInfo e = i.Endpoints[0];
        Assert.Equal(1, e.Number);
        Assert.Equal("IN", e.Direction);
        Assert.Equal("Interrupt", e.TransferType);
        Assert.Equal(8, e.MaxPacketSize);
        Assert.Equal(10, e.Interval);
    }

    [Fact]
    public void AppliesDeviceDescriptor()
    {
        byte[] dd = { 18, 1, 0x00, 0x02, 0, 0, 0, 64, 0x34, 0x12, 0x78, 0x56, 0x01, 0x00, 1, 2, 3, 1 };
        UsbNode n = new UsbNode();
        UsbDescriptorParser.ApplyDeviceDescriptor(n, dd);
        Assert.Equal(0x1234, n.VendorId);
        Assert.Equal(0x5678, n.ProductId);
        Assert.Equal(0x0200, n.BcdUsb);
        Assert.Equal(64, n.MaxPacketSize0);
    }

    [Fact]
    public void RejectsGarbage()
    {
        Assert.Throws<System.ArgumentException>(() => UsbDescriptorParser.ParseConfiguration(new byte[] { 1, 2, 3 }));
    }

    [Fact]
    public void ToleratesTruncatedDescriptor()
    {
        byte[] cut = new byte[KeyboardConfig.Length - 3];
        System.Array.Copy(KeyboardConfig, cut, cut.Length);
        UsbConfigInfo c = UsbDescriptorParser.ParseConfiguration(cut);
        Assert.Single(c.Interfaces);
    }
}

public class TableTests
{
    [Fact]
    public void TableHasHeaderAndRows()
    {
        UsbNode n = new UsbNode { Id = 3, ParentId = 1, Kind = "Device", Name = "Test", Port = 2, Connected = true, VendorId = 0x046D, ProductId = 0xC35D };
        string[,] t = UsbEnumerator.ToTable(new[] { n });
        Assert.Equal(2, t.GetLength(0));
        Assert.Equal(new UsbEnumerator().GetTableColumns().Length, t.GetLength(1));
        Assert.Equal("VID", t[0, 9]);
        Assert.Equal("046D", t[1, 9]);
        Assert.Equal("C35D", t[1, 10]);
        Assert.Equal("Test", t[1, 4]);
        Assert.Equal(string.Empty, t[1, 19]);   // Error null -> leer, nie null
    }

    [Fact]
    public void EmptyListGivesHeaderOnly()
    {
        Assert.Equal(1, UsbEnumerator.ToTable(new UsbNode[0]).GetLength(0));
    }
}
