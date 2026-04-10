using AYellowpaper.SerializedCollections;
using UnityEngine;

namespace BusAway.Catalogs
{

[CreateAssetMenu(fileName = "Train Catalog", menuName = "ScriptableObjects/Catalogs/Train")]
public class TrainContainer : ScriptableObject
{
    [SerializedDictionary("Color", "Asset")]
    public SerializedDictionary<GameColors, Vehicle> trainCatalog;
}
}