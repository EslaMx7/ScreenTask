using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ScreenTask.Core.Network
{
    public record NetworkAdapterInfo(string InterfaceName, string IpAddress, NetworkInterfaceType Type, bool IsRecommended)
    {
        public bool IsAllAdapters => string.Equals(IpAddress, NetworkHelper.AllAdaptersIp, StringComparison.Ordinal);

        public string DisplayName => IsAllAdapters
            ? $"{InterfaceName} - {IpAddress}"
            : Type == NetworkInterfaceType.Loopback
                ? $"{InterfaceName} - {IpAddress} (Loopback)"
                : $"{InterfaceName} - {IpAddress}{(IsRecommended ? " (Recommended)" : "")}";
        public override string ToString() => DisplayName;
    }

    public static class NetworkHelper
    {
        public const string AllAdaptersIp = "0.0.0.0";
        public const string AllAdaptersName = "All adapters";
        private static readonly string[] DeprioritizedAdapterTokens =
        {
            "Virtual",
            "WSL",
            "Hyper-V",
            "vEthernet",
            "VMware",
            "VirtualBox",
            "Docker",
            "Tailscale",
            "WireGuard",
            "ZeroTier",
            "OpenVPN",
            "TAP-",
            "Wintun",
            "Loopback"
        };

        internal readonly record struct InterfaceCandidate(
            string? Name,
            string? Description,
            OperationalStatus Status,
            NetworkInterfaceType Type,
            string? IpAddress,
            AddressFamily AddressFamily);

        public static List<NetworkAdapterInfo> GetAvailableAdapters()
        {
            var candidates = new List<InterfaceCandidate>();

            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (!IsIncludedInterface(ni.OperationalStatus, ni.NetworkInterfaceType, ni.Description))
                    {
                        continue;
                    }

                    try
                    {
                        var props = ni.GetIPProperties();
                        foreach (var addr in props.UnicastAddresses)
                        {
                            candidates.Add(new InterfaceCandidate(
                                ni.Name,
                                ni.Description,
                                ni.OperationalStatus,
                                ni.NetworkInterfaceType,
                                addr.Address.ToString(),
                                addr.Address.AddressFamily));
                        }
                    }
                    catch (Exception)
                    {
                        // Skip individual interfaces whose IP properties fail while disconnecting
                    }
                }
            }
            catch (Exception)
            {
                // Fall back to loopback if OS adapter enumeration fails
            }

            return BuildAvailableAdapters(candidates);
        }

        internal static List<NetworkAdapterInfo> BuildAvailableAdapters(IEnumerable<InterfaceCandidate> candidates)
        {
            var ranked = new List<(NetworkAdapterInfo Adapter, int PriorityTier)>();

            foreach (var candidate in candidates)
            {
                if (candidate.AddressFamily != AddressFamily.InterNetwork ||
                    string.IsNullOrWhiteSpace(candidate.IpAddress) ||
                    candidate.IpAddress == "0.0.0.0" ||
                    !IsIncludedInterface(candidate.Status, candidate.Type, candidate.Description))
                {
                    continue;
                }

                string ipAddress = candidate.IpAddress.Trim();
                string interfaceName = NormalizeInterfaceName(candidate.Name, candidate.Description);
                bool isHotspot = candidate.Type != NetworkInterfaceType.Tunnel &&
                                 IsMobileHotspotAdapter(interfaceName, candidate.Description);
                bool isDeprioritized = !isHotspot && IsDeprioritizedAdapter(candidate.Type, interfaceName, candidate.Description);
                bool isPrivateLan = ipAddress.StartsWith("192.168.") ||
                                    ipAddress.StartsWith("10.") ||
                                    ipAddress.StartsWith("172.");
                bool isRecommended = isPrivateLan && !isDeprioritized;

                int tier = isRecommended
                    ? (isHotspot ? 1 : 0)
                    : (isDeprioritized ? 3 : 2);

                ranked.Add((new NetworkAdapterInfo(interfaceName, ipAddress, candidate.Type, isRecommended), tier));
            }

            // Deduplicate identical IPs after ranking so the highest-priority entry wins
            var ordered = ranked
                .OrderBy(item => item.PriorityTier)
                .ThenBy(item => item.Adapter.InterfaceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Adapter.IpAddress, StringComparer.Ordinal)
                .GroupBy(item => item.Adapter.IpAddress, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();

            // Always ensure loopback (localhost) is available for offline / local browser testing
            if (!ordered.Any(item => item.Adapter.IpAddress == "127.0.0.1"))
            {
                bool isFallbackRecommended = ordered.Count == 0;
                int loopbackTier = isFallbackRecommended ? 0 : 4;
                ordered.Add((new NetworkAdapterInfo("Localhost", "127.0.0.1", NetworkInterfaceType.Loopback, isFallbackRecommended), loopbackTier));
            }

            // Explicit opt-in option to listen on all interfaces (0.0.0.0)
            ordered.Add((new NetworkAdapterInfo(AllAdaptersName, AllAdaptersIp, NetworkInterfaceType.Unknown, false), 5));

            return ordered
                .OrderBy(item => item.PriorityTier)
                .ThenBy(item => item.Adapter.InterfaceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Adapter.IpAddress, StringComparer.Ordinal)
                .Select(item => item.Adapter)
                .ToList();
        }

        public static string ResolveDisplayHostIp(string? selectedIp, IEnumerable<NetworkAdapterInfo> adapters)
        {
            if (!string.IsNullOrWhiteSpace(selectedIp))
            {
                string trimmed = selectedIp.Trim();
                if (!string.Equals(trimmed, AllAdaptersIp, StringComparison.Ordinal))
                {
                    return trimmed;
                }
            }

            var adapterList = adapters as IList<NetworkAdapterInfo> ?? adapters.ToList();
            var recommendedLan = adapterList.FirstOrDefault(a =>
                !a.IsAllAdapters &&
                a.IsRecommended &&
                a.Type != NetworkInterfaceType.Loopback);
            if (recommendedLan != null)
            {
                return recommendedLan.IpAddress;
            }

            var anyLan = adapterList.FirstOrDefault(a =>
                !a.IsAllAdapters &&
                a.Type != NetworkInterfaceType.Loopback);
            return anyLan?.IpAddress ?? "127.0.0.1";
        }

        private static string NormalizeInterfaceName(string? name, string? description)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name.Trim();
            }

            if (!string.IsNullOrWhiteSpace(description))
            {
                return description.Trim();
            }

            return "Network Adapter";
        }

        internal static bool IsIncludedInterface(OperationalStatus status, NetworkInterfaceType type, string? description)
        {
            if (status != OperationalStatus.Up || type == NetworkInterfaceType.Loopback)
            {
                return false;
            }

            string desc = description ?? string.Empty;
            return !desc.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsMobileHotspotAdapter(string? name, string? description)
        {
            string safeName = name ?? string.Empty;
            string safeDesc = description ?? string.Empty;
            return safeDesc.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase) ||
                   safeName.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsDeprioritizedAdapter(NetworkInterfaceType type, string? name, string? description)
        {
            if (type == NetworkInterfaceType.Tunnel)
            {
                return true;
            }

            string safeName = name ?? string.Empty;
            string safeDesc = description ?? string.Empty;
            foreach (string token in DeprioritizedAdapterTokens)
            {
                if (safeDesc.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                    safeName.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
