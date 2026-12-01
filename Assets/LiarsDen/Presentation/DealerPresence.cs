using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>One cosmetic world-space pose shared by the Devil's hand and its shadow.</summary>
    public struct DealerPresence
    {
        public bool Active;
        public Vector3 Position;
        public Vector3 Hand;
        public float Weight;
        public int Variation;
        public int Side;
    }
}
