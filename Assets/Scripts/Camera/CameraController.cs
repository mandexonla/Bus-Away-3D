using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace BusAway.CameraSystem
{

public class CameraController : MonoBehaviour
{
    [SerializeField] private List<CameraPropertiesWidth> widthPropertiesList;
    [SerializeField] private List<CameraPropertiesHeight> heightPropertiesList;
    [Header("Bus Away Camera")]
    [SerializeField] private float busAwayPitch = 58f;
    [SerializeField] private float busAwayDistance = 16f;
    [SerializeField] private float busAwayTopPadding = 1.3f;
    [SerializeField] private float busAwayBottomPadding = 2.8f;
    [SerializeField] private float busAwaySidePadding = 1.3f;
    [SerializeField] private float busAwayMinOrthoSize = 6.5f;
    public static CameraController Instance { get; private set; }
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
            Destroy(this);

        else
            Instance = this;

    }
    void Start()
    {
        //  var position = transform.position;
        //  position.x = GridManager.Instance.width / 2.0f - 0.5f;
        //  transform.position = position;
        //
        // IntegrateProperties();
    
    }

    public void IntegrateProperties()
    {
        var position = transform.position;
        position.x = GridManager.Instance.width / 2.0f - 0.5f;
        transform.position = position;
        
        if(GridManager.Instance.width < 1 || GridManager.Instance.height < 1) return;
        if(GridManager.Instance.width > widthPropertiesList.Count ||
           GridManager.Instance.height > heightPropertiesList.Count) return;
        
        var width = GridManager.Instance.width;
        var transformRotation = transform.eulerAngles;
        transformRotation.x = widthPropertiesList[width - 1].rotationX;
        transform.eulerAngles = transformRotation;
        
        var height = GridManager.Instance.height;
        position = transform.position;
        position.z = heightPropertiesList[height - 1].positionZ;
        transform.position = position;

        
        var camSize = Camera.main.orthographicSize;
        if (widthPropertiesList[width - 1].cameraSize >= heightPropertiesList[height - 1].cameraSize)
        {
            camSize = widthPropertiesList[width - 1].cameraSize;
            Camera.main.orthographicSize = camSize;
        }
        else
        {
            camSize = heightPropertiesList[height - 1].cameraSize;
            Camera.main.orthographicSize = camSize;
        }
           
    }

    public void ApplyBusAwayView(BusAwayBuiltLevel level)
    {
        var mainCamera = Camera.main;
        if (level == null || mainCamera == null)
        {
            IntegrateProperties();
            return;
        }

        var rotation = Quaternion.Euler(busAwayPitch, 0f, 0f);
        var points = CollectBusAwayPoints(level);
        if (points.Count == 0)
        {
            IntegrateProperties();
            return;
        }

        var inverseRotation = Quaternion.Inverse(rotation);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        foreach (var point in points)
        {
            var rotatedPoint = inverseRotation * point;
            min = Vector3.Min(min, rotatedPoint);
            max = Vector3.Max(max, rotatedPoint);
        }

        min.x -= busAwaySidePadding;
        max.x += busAwaySidePadding;
        min.y -= busAwayBottomPadding;
        max.y += busAwayTopPadding;

        var center = (min + max) * 0.5f;
        var centerWorld = rotation * center;

        transform.rotation = rotation;
        transform.position = centerWorld - rotation * Vector3.forward * busAwayDistance;

        var verticalSize = (max.y - min.y) * 0.5f;
        var horizontalSize = (max.x - min.x) * 0.5f / Mathf.Max(0.01f, mainCamera.aspect);
        mainCamera.orthographicSize = Mathf.Max(busAwayMinOrthoSize, verticalSize, horizontalSize);
    }

    private static List<Vector3> CollectBusAwayPoints(BusAwayBuiltLevel level)
    {
        var points = new List<Vector3>();
        if (level.sharedRoute?.points != null)
        {
            points.AddRange(level.sharedRoute.points);
        }

        if (level.docks != null)
        {
            foreach (var dock in level.docks)
            {
                points.Add(dock.dockPoint);
            }
        }

        points.Add(level.pickupPoint);
        points.Add(level.waitingAreaPoint + new Vector3(0f, 0f, -0.6f));
        points.Add(level.sourceQueuePoint + new Vector3(0f, 0f, -Mathf.Max(2f, level.sourceRowCount * 1.35f)));
        return points;
    }

}
}