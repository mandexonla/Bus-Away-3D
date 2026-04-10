using UnityEngine;

namespace BusAway
{

public sealed class BusAwayWorldBillboard : MonoBehaviour
{
    private void LateUpdate()
    {
        var mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        transform.rotation = mainCamera.transform.rotation;
    }
}
}