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
                // Enumerate real network interfaces directly without a synthetic localhost fallback to keep adapter selection accurate.
                // Keep Tunnel interfaces enabled to support VPN and tunnel endpoints.
                var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                                 ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                                 !ni.Description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase));

                foreach (var ni in interfaces)
                {
                    var props = ni.GetIPProperties();
                    foreach (var addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            var ip = addr.Address.ToString();
                            bool isRecommended = ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172.");
                            list.Add(new NetworkAdapterInfo(ni.Name, ip, ni.NetworkInterfaceType, isRecommended));
                        }
                    }
                }
            }
            catch { }

            // Order so recommended IPs come first, then interfaces, then loopback
            return list
                .OrderByDescending(a => a.IsRecommended)
                .ThenBy(a => a.Type == NetworkInterfaceType.Loopback ? 1 : 0)
                .ThenBy(a => a.InterfaceName)
                .ToList();
        }
    }
}
