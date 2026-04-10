using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace BusAway
{

[Serializable]
public class BusAttributes
{
    [FormerlySerializedAs("busColor")] public GameColors VehicleColor;
}
}