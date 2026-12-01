using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Steam
{
    /// <summary>Selection uses public room metadata; bots are never advertised as human players.</summary>
    public static class QuickMatchPolicy
    {
        public static List<LobbySummary> Candidates(IEnumerable<LobbySummary> rooms, GameMode mode, string punishment)
        {
            var result = new List<LobbySummary>();
            var seen = new HashSet<ulong>();
            if (rooms != null) foreach (var room in rooms)
            {
                if (room == null || room.Id == 0 || room.Mode != mode || room.Members < 1 || room.Members >= 4 ||
                    room.Punishment != punishment || !seen.Add(room.Id)) continue;
                result.Add(room);
            }
            // Fill a real table first. Stable IDs make equal-sized choices independent of response order.
            result.Sort((a,b) => a.Members != b.Members ? b.Members.CompareTo(a.Members) : a.Id.CompareTo(b.Id));
            return result;
        }
    }

    /// <summary>Host-owned waiting window. A late arrival always gets time to see the lobby before starting.</summary>
    public sealed class QuickMatchCountdown
    {
        public const double SearchSeconds = 20, ArrivalSettleSeconds = 2, HandshakeGraceSeconds = 8;
        public bool Active { get; private set; }
        double deadline, settledAt, pendingUntil;
        int humans, membershipVersion = -1;
        public void Begin(double now)
        { Active = true; deadline = now + SearchSeconds; settledAt = now + ArrivalSettleSeconds; pendingUntil = 0; humans = 1; membershipVersion = -1; }
        public void Cancel() { Active = false; }
        public int Remaining(double now) => !Active ? 0 : (int)Math.Ceiling(Math.Max(0, Math.Max(Math.Max(humans >= 4 ? now : deadline, settledAt), pendingUntil) - now));
        public bool Update(int connectedHumans, double now)
            => Update(connectedHumans, connectedHumans, 0, now);
        /// <summary>Steam membership may precede a relay hello. Give it a bounded grace, never an endless wait.</summary>
        public bool Update(int connectedHumans, int steamMembers, int revision, double now)
        {
            if (!Active || double.IsNaN(now) || double.IsInfinity(now)) return false;
            int count = Math.Max(0, Math.Min(4, connectedHumans));
            int members = Math.Max(count, Math.Min(4, steamMembers));
            double hardDeadline = deadline + HandshakeGraceSeconds;
            if (membershipVersion != revision)
            {
                membershipVersion = revision;
                if (members > count) pendingUntil = Math.Min(now + HandshakeGraceSeconds, hardDeadline);
            }
            if (members <= count) pendingUntil = 0;
            if (humans != count) { humans = count; settledAt = Math.Min(now + ArrivalSettleSeconds, hardDeadline); }
            if (count < 1 || now < settledAt || now < pendingUntil || (count < 4 && now < deadline)) return false;
            Active = false;
            return true;
        }
    }
}
