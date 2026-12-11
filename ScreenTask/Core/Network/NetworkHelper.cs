using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ScreenTask.Core.Network
{
    public record NetworkAdapterInfo(string InterfaceName, string IpAddress, NetworkInterfaceType Type, bool IsRecommended)
    {
        public string DisplayName => Type == NetworkInterfaceType.Loopback
            ? $"{InterfaceName} - {IpAddress} (Loopback)"
            : $"{InterfaceName} - {IpAddress}{(IsRecommended ? " (Recommended)" : "")}";
        public override string ToString() => DisplayName;
    }

    public static class NetworkHelper
    {
        public static List<NetworkAdapterInfo> GetAvailableAdapters()
        {
            var list = new List<NetworkAdapterInfo>();

            try
            {
                var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                                 ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                                 ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                                 !ni.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) &&
                                 !ni.Description.Contains("WSL", StringComparison.OrdinalIgnoreCase) &&
                                 !ni.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) &&
                                 !ni.Description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase));

                foreach (var ni in interfaces)
                {
                    var props = ni.GetIPProperties();
                    foreach (var addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            // Limit recommended IPs to private RFC 1918 ranges (192.168.x.x, 10.x.x.x, and 172.16.0.0–172.31.255.255).
                            var ip = addr.Address.ToString();
                            byte[] octets = addr.Address.GetAddressBytes();

                            bool is192168 = octets[0] == 192 && octets[1] == 168;
                            bool is10 = octets[0] == 10;
                            bool is172Private = octets[0] == 172 && octets[1] >= 16 && octets[1] <= 31;

                            bool isRecommended = is192168 || is10 || is172Private;
                            list.Add(new NetworkAdapterInfo(ni.Name, ip, ni.NetworkInterfaceType, isRecommended));
                        }
                    }
                }
            }
            catch { }

            // Always ensure loopback (localhost) is available for offline / local browser testing
            if (!list.Any(a => a.IpAddress == "127.0.0.1"))
            {
                bool isFallbackRecommended = list.Count == 0;
                list.Add(new NetworkAdapterInfo("Localhost", "127.0.0.1", NetworkInterfaceType.Loopback, isFallbackRecommended));
            }

            // Order so recommended IPs come first, then interfaces, then loopback
            return list
                .OrderByDescending(a => a.IsRecommended)
                .ThenBy(a => a.Type == NetworkInterfaceType.Loopback ? 1 : 0)
                .ThenBy(a => a.InterfaceName)
                .ToList();
        }
    }
}
