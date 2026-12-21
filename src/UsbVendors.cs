using System;
using System.Collections.Generic;

namespace DingDetective
{
    /// <summary>
    /// Small built-in table of well-known USB / PCI vendor IDs, so a bare "VID_046D" reads as "Logitech".
    /// Hand-written from public vendor-ID assignments (no third-party list is bundled).
    /// </summary>
    internal static class UsbVendors
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["03F0"] = "HP", ["0403"] = "FTDI", ["040A"] = "Kodak", ["0411"] = "Buffalo", ["0424"] = "Microchip (SMSC)",
            ["0451"] = "Texas Instruments", ["045E"] = "Microsoft", ["046A"] = "Cherry", ["046D"] = "Logitech",
            ["047F"] = "Plantronics (Poly)", ["0483"] = "STMicroelectronics", ["0499"] = "Yamaha", ["04A9"] = "Canon",
            ["04B4"] = "Cypress", ["04B8"] = "Epson", ["04CA"] = "Lite-On", ["04D9"] = "Holtek", ["04E8"] = "Samsung",
            ["04F2"] = "Chicony", ["04F9"] = "Brother", ["0502"] = "Acer", ["050D"] = "Belkin", ["054C"] = "Sony",
            ["056A"] = "Wacom", ["057E"] = "Nintendo", ["0582"] = "Roland", ["058F"] = "Alcor Micro", ["05AC"] = "Apple",
            ["05C6"] = "Qualcomm", ["05DC"] = "Lexar", ["05E3"] = "Genesys Logic", ["0609"] = "SMK", ["067B"] = "Prolific",
            ["06CB"] = "Synaptics", ["0738"] = "Mad Catz", ["0781"] = "SanDisk", ["07CA"] = "AVerMedia", ["0846"] = "NETGEAR",
            ["08BB"] = "Texas Instruments (audio)", ["090C"] = "Silicon Motion", ["0930"] = "Toshiba", ["093A"] = "Pixart",
            ["0951"] = "Kingston / HyperX", ["0955"] = "NVIDIA", ["0A12"] = "Cambridge Silicon Radio", ["0A5C"] = "Broadcom",
            ["0B05"] = "ASUS", ["0B0E"] = "Jabra (GN)", ["0B95"] = "ASIX", ["0BB4"] = "HTC", ["0BC2"] = "Seagate",
            ["0BDA"] = "Realtek", ["0C45"] = "Microdia (Sonix)", ["0C76"] = "JMTek", ["0CF3"] = "Qualcomm Atheros",
            ["0D8C"] = "C-Media", ["0E0F"] = "VMware", ["0E6F"] = "PDP", ["0E8D"] = "MediaTek", ["0F0D"] = "HORI",
            ["0FCE"] = "Sony Mobile", ["0FD9"] = "Elgato", ["1004"] = "LG", ["1022"] = "AMD", ["1002"] = "AMD",
            ["1038"] = "SteelSeries", ["1044"] = "Chu Yuen", ["1058"] = "Western Digital", ["10C4"] = "Silicon Labs",
            ["10DE"] = "NVIDIA", ["10EC"] = "Realtek", ["1209"] = "Generic (pid.codes)", ["1235"] = "Focusrite",
            ["1286"] = "Marvell", ["12D1"] = "Huawei", ["13D3"] = "AzureWave", ["13FE"] = "Phison", ["1395"] = "Sennheiser / EPOS",
            ["1397"] = "Behringer", ["14C3"] = "MediaTek", ["152D"] = "JMicron", ["1532"] = "Razer", ["1678"] = "Interlink",
            ["174C"] = "ASMedia", ["17EF"] = "Lenovo", ["18D1"] = "Google", ["1915"] = "Nordic Semiconductor",
            ["1A2C"] = "China Resource Semico", ["1A40"] = "Terminus Technology", ["1A86"] = "QinHeng (CH340)",
            ["1B1C"] = "Corsair", ["1B21"] = "ASMedia", ["1BCF"] = "Sunplus Innovation", ["1D6B"] = "Linux Foundation",
            ["1E71"] = "NZXT", ["1E7D"] = "ROCCAT", ["1F75"] = "Innostor", ["2109"] = "VIA Labs", ["22B8"] = "Motorola",
            ["2357"] = "TP-Link", ["2341"] = "Arduino", ["2516"] = "Cooler Master", ["2717"] = "Xiaomi", ["2833"] = "Meta (Oculus)",
            ["28DE"] = "Valve", ["2DC8"] = "8BitDo", ["32AC"] = "Framework", ["3434"] = "Keychron",
            ["413C"] = "Dell", ["8086"] = "Intel", ["8087"] = "Intel", ["8564"] = "Transcend", ["80EE"] = "VirtualBox",
            ["1A34"] = "ACRUX", ["258A"] = "SINO WEALTH", ["1EA7"] = "SHARKOON",
        };

        public static string Lookup(string vid)
        {
            if (string.IsNullOrEmpty(vid)) return null;
            return map.TryGetValue(vid, out var v) ? v : null;
        }
    }
}
