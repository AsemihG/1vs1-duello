using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace TacticalArena
{
    [Serializable]
    public class NetPacket
    {
        public string type;
        public string name;
        public float x, y, z, yaw, pitch;
        public bool crouch, wallbang, airborne;
        public int weapon, zone;
        public float inspect, damage;
        public float sx, sy, sz, ex, ey, ez;
        public float[] hPts;
        public float[] hNorms;
        // Gölge Düellosu
        public bool flashlight;     // "state": the sender's weapon light is on
        public bool night;          // "mode": the host's arena is in night mode
        public float vx, vy, vz;    // "utility": throw velocity
    }

    public class LanNetworkManager : MonoBehaviour
    {
        public const int DefaultPort = 7777;
        public bool IsConnected { get; private set; }
        public bool IsHost { get; private set; }
        public string PeerName { get; private set; } = "Rakip";

        public Action<string> OnPeerJoined;
        public Action OnPeerDisconnected;
        public Action<NetPacket> OnPacketReceived;

        private TcpListener listener;
        private TcpClient peerClient;
        private StreamWriter peerWriter;
        private readonly object writeLock = new object();
        private readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        private Thread netThread;
        private volatile bool running;

        public static List<string> GetLocalIPv4Addresses()
        {
            List<string> ips = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string s = ua.Address.ToString();
                            if (!s.StartsWith("169.254.")) ips.Add(s);
                        }
                    }
                }
            }
            catch { }
            return ips;
        }

        public bool StartHost(string myName, int port = DefaultPort)
        {
            StopNetwork();
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                IsHost = true;
                running = true;

                netThread = new Thread(() =>
                {
                    try
                    {
                        while (running)
                        {
                            if (!listener.Pending()) { Thread.Sleep(30); continue; }
                            TcpClient client = listener.AcceptTcpClient();
                            client.NoDelay = true;
                            AttachPeer(client, myName);
                        }
                    }
                    catch { }
                });
                netThread.IsBackground = true;
                netThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("LAN Host failed: " + ex.Message);
                StopNetwork();
                return false;
            }
        }

        public bool JoinHost(string ip, string myName, int port = DefaultPort)
        {
            StopNetwork();
            try
            {
                TcpClient client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(ip.Trim(), port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(3)))
                {
                    client.Close();
                    return false;
                }
                client.EndConnect(ar);
                client.NoDelay = true;
                IsHost = false;
                running = true;
                AttachPeer(client, myName);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("LAN Join failed: " + ex.Message);
                StopNetwork();
                return false;
            }
        }

        private void AttachPeer(TcpClient client, string myName)
        {
            peerClient = client;
            NetworkStream stream = client.GetStream();
            peerWriter = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
            IsConnected = true;

            Send(new NetPacket { type = "hello", name = myName });

            Thread readThread = new Thread(() =>
            {
                try
                {
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        while (running && client.Connected)
                        {
                            string line = reader.ReadLine();
                            if (line == null) break;
                            inbox.Enqueue(line);
                        }
                    }
                }
                catch { }
                finally
                {
                    inbox.Enqueue("{\"type\":\"_disconnect\"}");
                }
            });
            readThread.IsBackground = true;
            readThread.Start();
        }

        public void Send(NetPacket pkt)
        {
            if (!IsConnected || peerWriter == null) return;
            string json = JsonUtility.ToJson(pkt);
            lock (writeLock)
            {
                try { peerWriter.WriteLine(json); }
                catch { IsConnected = false; }
            }
        }

        private void Update()
        {
            while (inbox.TryDequeue(out string line))
            {
                NetPacket pkt;
                try { pkt = JsonUtility.FromJson<NetPacket>(line); }
                catch { continue; }
                if (pkt == null) continue;

                if (pkt.type == "_disconnect")
                {
                    IsConnected = false;
                    OnPeerDisconnected?.Invoke();
                }
                else if (pkt.type == "hello")
                {
                    PeerName = string.IsNullOrEmpty(pkt.name) ? "Rakip" : pkt.name;
                    OnPeerJoined?.Invoke(PeerName);
                }
                else
                {
                    OnPacketReceived?.Invoke(pkt);
                }
            }
        }

        public void StopNetwork()
        {
            running = false;
            IsConnected = false;
            try { peerWriter?.Close(); } catch { }
            try { peerClient?.Close(); } catch { }
            try { listener?.Stop(); } catch { }
            peerWriter = null;
            peerClient = null;
            listener = null;
        }

        private void OnDestroy() => StopNetwork();
    }
}
