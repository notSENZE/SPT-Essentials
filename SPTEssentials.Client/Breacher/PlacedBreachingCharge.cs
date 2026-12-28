using EFT;
using EFT.Interactive;
using UnityEngine;

namespace SPTEssentials.Client.Breacher;

public sealed class PlacedBreachingCharge : MonoBehaviour
{
    public PlacedBreachingCharge(System.IntPtr pointer) : base(pointer) { }

    internal Door Door;
    internal Player PlacedBy;
    internal float DetonationTime;
    internal float NextBeepTime;
    internal AudioSource AudioSource;
}
