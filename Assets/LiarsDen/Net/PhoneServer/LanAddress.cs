using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LiarsDen.Net
{
    /// <summary>Finds this PC's address on the local network, to show phones where to connect.</summary>
    public static class LanAddress
    {
        /// <summary>
        /// Likely LAN IPv4 addresses, best first. The first comes from asking the OS which local address it
        /// would route outbound traffic from (a UDP "connect" sends no packets); the rest from the network adapters.
        /// </summary>
        public static List<string> Candidates()
        {
            var list = new List<string>();
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("10.255.255.255", 1); // any non-local address works; nothing is sent
                    if (s.LocalEndPoint is IPEndPoint ep && !IPAddress.IsLoopback(ep.Address) && !ep.Address.Equals(IPAddress.Any))
                        list.Add(ep.Address.ToString());
                }
            }
            catch { }
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        var a = ua.Address;
                        if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                        var text = a.ToString();
                        if (text.StartsWith("169.254.")) continue; // link-local: no DHCP, phones can't reach it
                        if (!list.Contains(text)) list.Add(text);
                    }
                }
            }
            catch { }
            return list;
        }

        /// <summary>The best guess, or "localhost" if nothing better was found.</summary>
        public static string Best()
        {
            var c = Candidates();
            return c.Count > 0 ? c[0] : "localhost";
        }
    }
}
