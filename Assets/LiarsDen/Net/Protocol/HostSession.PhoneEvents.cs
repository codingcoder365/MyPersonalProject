using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace LiarsDen.Net
{
    public sealed partial class HostSession
    {
        readonly HashSet<Peer> pendingReconnectPeers = new HashSet<Peer>();
        readonly Dictionary<Peer,List<long>> pendingReconnectReceipts = new Dictionary<Peer,List<long>>();

        /// <summary>
        /// Drain a bounded batch on the game thread. Timely reconnects already received by the server
        /// are reserved before any message can expire seats, including hellos beyond this batch's budget.
        /// Call before Tick; all rules/actions still use current host time.
        /// </summary>
        public int ProcessPhoneEvents(PhoneServer server, long now, int maxEvents = 256)
            => ProcessPhoneEvents(server,now,maxEvents,Stopwatch.GetTimestamp());

        internal int ProcessPhoneEvents(PhoneServer server, long now, int maxEvents, long observedTimestamp)
        {
            pendingReconnectPeers.Clear(); pendingReconnectReceipts.Clear();
            if (server == null) return 0;
            int budget=Math.Max(1,Math.Min(256,maxEvents)), processed=0;
            ReservePendingHellos(server,now,observedTimestamp);
            try
            {
                while(processed < budget && server.TryDequeue(out var e))
                {
                    processed++;
                    long receivedAt=ReceivedAt(e,now,observedTimestamp);
                    if(e.Kind == PhoneServer.EventKind.Message) OnMessage(e.Connection,e.Text,now,receivedAt);
                    else if(e.Kind == PhoneServer.EventKind.Disconnected) OnDisconnected(e.Connection,receivedAt);
                }
            }
            finally
            {
                // Tick runs next. Protect only hellos still queued, never an already handled or dropped one.
                pendingReconnectPeers.Clear(); pendingReconnectReceipts.Clear();
                ReservePendingHellos(server,now,observedTimestamp);
            }
            return processed;
        }

        void ReservePendingHellos(PhoneServer server,long now,long observedTimestamp)
        {
            foreach(var pending in server.PendingHellos())
            {
                var e=pending.Value;
                if(e.HelloId == null || e.HelloCode != Code
                    || byConnection.ContainsKey(e.Connection)) continue;
                var peer=peers.Find(p=>p.ClientId == e.HelloId);
                if(peer == null) continue;
                long receivedAt=ReceivedAt(e,now,observedTimestamp);
                if(!pendingReconnectReceipts.TryGetValue(peer,out var receipts))
                    pendingReconnectReceipts[peer]=receipts=new List<long>();
                receipts.Add(receivedAt);
                if(!peer.Connected && receivedAt >= peer.AwaySince && receivedAt-peer.AwaySince < ReconnectGraceMs)
                    pendingReconnectPeers.Add(peer);
            }
        }

        void RefreshReconnectReservation(Peer peer)
        {
            pendingReconnectPeers.Remove(peer);
            if(!pendingReconnectReceipts.TryGetValue(peer,out var receipts)) return;
            foreach(long receivedAt in receipts)
                if(receivedAt >= peer.AwaySince && receivedAt-peer.AwaySince < ReconnectGraceMs)
                { pendingReconnectPeers.Add(peer); return; }
        }
        static long ReceivedAt(PhoneServer.Event e,long now,long observedTimestamp)
        {
            if(e.ReceivedTimestamp <= 0) return now; // older/direct synthetic events
            long age=(long)(Math.Max(0d,(double)observedTimestamp-e.ReceivedTimestamp)*1000d/Stopwatch.Frequency);
            return Math.Max(0,now-age);
        }
    }
}
