using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ScreenTask.Core.Network;
using Xunit;

namespace ScreenTask.Tests.Core
{
    public class NetworkHelperTests
    {
        [Fact]
        public void GetAvailableAdapters_ReturnsAtLeastOneValidAdapter()
        {
            var adapters = NetworkHelper.GetAvailableAdapters();

            Assert.NotNull(adapters);
            Assert.NotEmpty(adapters);

            // Each adapter must have a non-empty name and IPv4 address
            foreach (var a in adapters)
            {
                Assert.False(string.IsNullOrWhiteSpace(a.InterfaceName));
                Assert.False(string.IsNullOrWhiteSpace(a.IpAddress));
                Assert.Contains(".", a.IpAddress); // IPv4
            }
        }

        [Fact]
        public void GetAvailableAdapters_PrioritizesRecommendedLanAddresses()
        {
            var adapters = NetworkHelper.GetAvailableAdapters();

            var firstRecommended = adapters.FirstOrDefault(a => a.IsRecommended);
            if (firstRecommended != null)
            {
                // First recommended adapter should be near the top
                Assert.True(adapters[0].IsRecommended);
            }
        }

        [Fact]
        public void GetAvailableAdapters_AlwaysIncludesLoopback()
        {
            var adapters = NetworkHelper.GetAvailableAdapters();

            var loopback = adapters.FirstOrDefault(a => a.IpAddress == "127.0.0.1");
            Assert.NotNull(loopback);
            Assert.Contains("Loopback", loopback.DisplayName);
        }

        [Fact]
        public void BuildAvailableAdapters_IncludesVirtualHyperVAndTunnelWithoutPromotingOverPhysicalLan()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    "vEthernet (WSL)",
                    "Hyper-V Virtual Ethernet Adapter #2",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "172.24.16.1",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Tailscale",
                    "Tailscale Tunnel",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Tunnel,
                    "100.64.10.5",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "OpenVPN",
                    "TAP-Windows Adapter V9",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "10.8.0.2",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Wi-Fi",
                    "Intel(R) Wi-Fi 6E AX211",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Wireless80211,
                    "192.168.1.42",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Bluetooth Network Connection",
                    "Bluetooth Device (Personal Area Network)",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.50.2",
                    AddressFamily.InterNetwork)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            // Physical Wi-Fi is first and recommended
            Assert.Equal("Wi-Fi", adapters[0].InterfaceName);
            Assert.True(adapters[0].IsRecommended);

            // Virtual/Hyper-V/Tunnel adapters are visible and selectable, not recommended
            var wsl = Assert.Single(adapters, a => a.InterfaceName == "vEthernet (WSL)");
            var tailscale = Assert.Single(adapters, a => a.InterfaceName == "Tailscale");
            var openVpn = Assert.Single(adapters, a => a.InterfaceName == "OpenVPN");
            Assert.False(wsl.IsRecommended);
            Assert.False(tailscale.IsRecommended);
            Assert.False(openVpn.IsRecommended);

            // Bluetooth PAN remains hidden
            Assert.DoesNotContain(adapters, a => a.InterfaceName == "Bluetooth Network Connection");

            // Loopback fallback is preserved before All adapters
            Assert.Equal("127.0.0.1", adapters[^2].IpAddress);
            Assert.False(adapters[^2].IsRecommended);
            Assert.Equal(NetworkHelper.AllAdaptersIp, adapters[^1].IpAddress);
            Assert.Equal("All adapters", adapters[^1].InterfaceName);
            Assert.False(adapters[^1].IsRecommended);
        }

        [Fact]
        public void BuildAvailableAdapters_RecommendsMobileHotspotAfterPhysicalLan()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    "Local Area Connection* 10",
                    "Microsoft Wi-Fi Direct Virtual Adapter #2",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Wireless80211,
                    "192.168.137.1",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Wi-Fi",
                    "Intel(R) Wi-Fi 6E AX211",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Wireless80211,
                    "192.168.1.25",
                    AddressFamily.InterNetwork)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            Assert.Equal("Wi-Fi", adapters[0].InterfaceName);
            Assert.True(adapters[0].IsRecommended);

            Assert.Equal("Local Area Connection* 10", adapters[1].InterfaceName);
            Assert.True(adapters[1].IsRecommended);

            Assert.Equal("127.0.0.1", adapters[2].IpAddress);
        }

        [Fact]
        public void BuildAvailableAdapters_OfflineEmptyListFallsBackToRecommendedLoopback()
        {
            var adapters = NetworkHelper.BuildAvailableAdapters(System.Array.Empty<NetworkHelper.InterfaceCandidate>());

            Assert.Equal(2, adapters.Count);
            var loopback = adapters[0];
            Assert.Equal("Localhost", loopback.InterfaceName);
            Assert.Equal("127.0.0.1", loopback.IpAddress);
            Assert.Equal(NetworkInterfaceType.Loopback, loopback.Type);
            Assert.True(loopback.IsRecommended);

            Assert.Equal(NetworkHelper.AllAdaptersIp, adapters[1].IpAddress);
            Assert.Equal("All adapters", adapters[1].InterfaceName);
            Assert.False(adapters[1].IsRecommended);
        }

        [Fact]
        public void BuildAvailableAdapters_ExcludesDownAndNonIpv4Addresses()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    "Ethernet",
                    "Realtek PCIe GbE",
                    OperationalStatus.Down,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.99",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Wi-Fi",
                    "Intel(R) Wi-Fi 6E",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Wireless80211,
                    "fe80::1",
                    AddressFamily.InterNetworkV6)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            Assert.Equal(2, adapters.Count);
            Assert.Equal("127.0.0.1", adapters[0].IpAddress);
            Assert.True(adapters[0].IsRecommended);
            Assert.Equal(NetworkHelper.AllAdaptersIp, adapters[1].IpAddress);
        }

        [Fact]
        public void BuildAvailableAdapters_RanksPhysicalPublicIpAboveVirtualAndLoopback()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    "vEthernet (WSL)",
                    "Hyper-V Virtual Ethernet Adapter",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "172.24.0.1",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Ethernet",
                    "Realtek PCIe GbE Family Controller",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "203.0.113.10",
                    AddressFamily.InterNetwork)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            Assert.Equal("Ethernet", adapters[0].InterfaceName);
            Assert.False(adapters[0].IsRecommended);
            Assert.Equal("vEthernet (WSL)", adapters[1].InterfaceName);
            Assert.False(adapters[1].IsRecommended);
            Assert.Equal("127.0.0.1", adapters[2].IpAddress);
        }

        [Fact]
        public void BuildAvailableAdapters_SingleHyperVAdapterRanksAheadOfLoopback()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    "vEthernet (External)",
                    "Hyper-V Virtual Ethernet Adapter",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.80",
                    AddressFamily.InterNetwork)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            Assert.Equal(3, adapters.Count);
            Assert.Equal("vEthernet (External)", adapters[0].InterfaceName);
            Assert.False(adapters[0].IsRecommended);
            Assert.Equal("127.0.0.1", adapters[1].IpAddress);
            Assert.False(adapters[1].IsRecommended);
            Assert.Equal(NetworkHelper.AllAdaptersIp, adapters[2].IpAddress);
        }

        [Fact]
        public void BuildAvailableAdapters_NormalizesMissingNamesFiltersUnspecifiedIpAndDeduplicates()
        {
            var candidates = new[]
            {
                new NetworkHelper.InterfaceCandidate(
                    null,
                    null,
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.30",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Ethernet",
                    "Realtek PCIe GbE",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "0.0.0.0",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Ethernet",
                    "Realtek PCIe GbE",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.20",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "Ethernet",
                    "Realtek PCIe GbE",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.10",
                    AddressFamily.InterNetwork),
                new NetworkHelper.InterfaceCandidate(
                    "vEthernet (Duplicate)",
                    "Hyper-V Virtual Ethernet Adapter",
                    OperationalStatus.Up,
                    NetworkInterfaceType.Ethernet,
                    "192.168.1.10",
                    AddressFamily.InterNetwork)
            };

            var adapters = NetworkHelper.BuildAvailableAdapters(candidates);

            Assert.DoesNotContain(adapters, a => a.IpAddress == "0.0.0.0" && a.InterfaceName == "Ethernet");
            Assert.Equal("Ethernet", adapters[0].InterfaceName);
            Assert.Equal("192.168.1.10", adapters[0].IpAddress);
            Assert.Equal("Ethernet", adapters[1].InterfaceName);
            Assert.Equal("192.168.1.20", adapters[1].IpAddress);
            Assert.Equal("Network Adapter", adapters[2].InterfaceName);
            Assert.Equal("192.168.1.30", adapters[2].IpAddress);
            Assert.Single(adapters, a => a.IpAddress == "192.168.1.10");
            Assert.Single(adapters, a => a.IpAddress == NetworkHelper.AllAdaptersIp);
        }

        [Fact]
        public void ResolveDisplayHostIp_UsesBestLanAdapterWhenAllAdaptersSelected()
        {
            var adapters = new[]
            {
                new NetworkAdapterInfo("Wi-Fi", "192.168.1.42", NetworkInterfaceType.Wireless80211, true),
                new NetworkAdapterInfo("Localhost", "127.0.0.1", NetworkInterfaceType.Loopback, false),
                new NetworkAdapterInfo("All adapters", NetworkHelper.AllAdaptersIp, NetworkInterfaceType.Unknown, false)
            };

            Assert.Equal("192.168.1.42", NetworkHelper.ResolveDisplayHostIp(NetworkHelper.AllAdaptersIp, adapters));
            Assert.Equal("192.168.1.42", NetworkHelper.ResolveDisplayHostIp("192.168.1.42", adapters));
            Assert.Equal("127.0.0.1", NetworkHelper.ResolveDisplayHostIp("127.0.0.1", adapters));
            Assert.Equal("127.0.0.1", NetworkHelper.ResolveDisplayHostIp(NetworkHelper.AllAdaptersIp, System.Array.Empty<NetworkAdapterInfo>()));
        }
    }
}
