using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BusAway
{

public sealed class BusAwayDockController
{
    private readonly Queue<BusAwayDispatchDefinition> _pendingDispatches;
    private readonly Transform _root;
    private readonly BusAwayDockView _view;
    private readonly Material _neutralMaterial;
    private readonly Material _laneMaterial;
    private readonly Material _darkMaterial;
    private readonly TextMeshPro _countLabel;
    private readonly TextMeshPro _activeLoadLabel;
    private readonly TextMeshPro _nextLoadLabel;
    private readonly MiniBusPreview _activePreview;
    private readonly MiniBusPreview _nextPreview;
    private readonly GameColors _fallbackColor;
    private BusAwayDispatchDefinition _activeDispatch;

    public BusAwayDockController(Transform parent, BusAwayRouteDefinition route, BusAwayDockDefinition definition)
    {
        _fallbackColor = definition != null && definition.color != GameColors.DEFAULT
            ? definition.color
            : GameColors.BLUE;
        DockPoint = definition != null ? definition.dockPoint : Vector3.zero;
        EntryPoint = definition != null && definition.entryPoint != Vector3.zero
            ? definition.entryPoint
            : DockPoint + Vector3.forward;
        LoopAttachIndex = BusAwayRouteGenerator.FindNearestRoutePointIndex(route.points, EntryPoint);
        _pendingDispatches = new Queue<BusAwayDispatchDefinition>();

        if (definition?.dispatchQueue != null && definition.dispatchQueue.Count > 0)
        {
            for (var i = 0; i < definition.dispatchQueue.Count; i++)
            {
                var dispatch = definition.dispatchQueue[i];
                if (dispatch == null || dispatch.targetLoad <= 0)
                {
                    continue;
                }

                _pendingDispatches.Enqueue(new BusAwayDispatchDefinition
                {
                    color = dispatch.color,
                    targetLoad = dispatch.targetLoad
                });
            }
        }

        if (_pendingDispatches.Count == 0 && definition?.busLoadQueue != null)
        {
            for (var i = 0; i < definition.busLoadQueue.Count; i++)
            {
                var targetLoad = definition.busLoadQueue[i];
                if (targetLoad <= 0)
                {
                    continue;
                }

                _pendingDispatches.Enqueue(new BusAwayDispatchDefinition
                {
                    color = _fallbackColor,
                    targetLoad = targetLoad
                });
            }
        }

        _view = CreateView(parent);
        _root = _view.transform;
        _root.name = "Dock";
        _root.position = DockPoint;
        _root.rotation = ResolveDockRotation(DockPoint, EntryPoint);

        _neutralMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.34f, 0.37f, 0.45f), 0.18f)
            : null;
        _laneMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.9f, 0.92f, 0.96f), 0.08f)
            : null;
        _darkMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.17f, 0.2f, 0.24f), 0.18f)
            : null;

        _view.EnsureBuilt();

        _activePreview = CreateMiniBus(_view.ActivePreviewAnchor, 1.08f);
        _nextPreview = CreateMiniBus(_view.NextPreviewAnchor, 0.9f);
        _countLabel = BusAwayWorldTextFactory.CreateText("DockCount", _view.CountLabelAnchor, Vector3.zero, 34f, UnityEngine.Color.white);
        _activeLoadLabel = BusAwayWorldTextFactory.CreateText("ActiveLoad", _activePreview.Root, new Vector3(0f, 0.5f, 0f), 32f, UnityEngine.Color.white);
        _nextLoadLabel = BusAwayWorldTextFactory.CreateText("NextLoad", _nextPreview.Root, new Vector3(0f, 0.44f, 0f), 28f, UnityEngine.Color.white);

        RefreshView();
    }

    public Vector3 DockPoint { get; }
    public Vector3 EntryPoint { get; }
    public int LoopAttachIndex { get; }
    public bool HasActiveBus { get; private set; }
    public int RemainingBusCount => _pendingDispatches.Count;
    public bool IsCompleted => !HasActiveBus && _pendingDispatches.Count == 0;

    public bool TryDispatch(out BusAwayDispatchDefinition dispatch)
    {
        if (HasActiveBus || _pendingDispatches.Count == 0)
        {
            dispatch = null;
            return false;
        }

        HasActiveBus = true;
        _activeDispatch = _pendingDispatches.Dequeue();
        dispatch = new BusAwayDispatchDefinition
        {
            color = _activeDispatch.color,
            targetLoad = _activeDispatch.targetLoad
        };
        RefreshView();
        return true;
    }

    public void NotifyBusCompleted()
    {
        HasActiveBus = false;
        _activeDispatch = null;
        RefreshView();
    }

    public void Clear()
    {
        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }
    }

    private void RefreshView()
    {
        if (_countLabel != null)
        {
            _countLabel.text = RemainingBusCount.ToString();
        }

        var signColor = _pendingDispatches.Count > 0
            ? _pendingDispatches.Peek().color
            : _activeDispatch != null
                ? _activeDispatch.color
                : _fallbackColor;
        var signMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(ResolveColor(signColor), 0.16f)
            : null;
        _view.ApplyMaterials(_neutralMaterial, _laneMaterial, _darkMaterial, signMaterial);

        if (_activePreview != null)
        {
            if (HasActiveBus && _activeDispatch != null)
            {
                _activePreview.SetColor(ResolveColor(_activeDispatch.color));
                _activePreview.SetVisible(true);
            }
            else
            {
                _activePreview.SetVisible(false);
            }
        }

        if (_activeLoadLabel != null)
        {
            _activeLoadLabel.text = HasActiveBus && _activeDispatch != null ? _activeDispatch.targetLoad.ToString() : string.Empty;
        }

        if (_nextPreview != null)
        {
            if (_pendingDispatches.Count > 0)
            {
                var nextDispatch = _pendingDispatches.Peek();
                _nextPreview.SetColor(ResolveColor(nextDispatch.color));
                _nextPreview.SetVisible(true);
            }
            else
            {
                _nextPreview.SetVisible(false);
            }
        }

        if (_nextLoadLabel != null)
        {
            _nextLoadLabel.text = _pendingDispatches.Count > 0 ? _pendingDispatches.Peek().targetLoad.ToString() : string.Empty;
        }
    }

    private static BusAwayDockView CreateView(Transform parent)
    {
        var prefab = Resources.Load<BusAwayDockView>("BusAway/BusAwayDock");
        if (prefab != null)
        {
            return Object.Instantiate(prefab, parent);
        }

        var fallbackRoot = new GameObject("BusAwayDockView");
        fallbackRoot.transform.SetParent(parent, false);
        return fallbackRoot.AddComponent<BusAwayDockView>();
    }

    private static Quaternion ResolveDockRotation(Vector3 dockPoint, Vector3 entryPoint)
    {
        var direction = entryPoint - dockPoint;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            direction = Vector3.forward;
        }

        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private MiniBusPreview CreateMiniBus(Transform parent, float scale)
    {
        var root = new GameObject("PreviewBus").transform;
        root.SetParent(parent, false);
        root.localScale = Vector3.one * scale;

        var tintRenderers = new List<MeshRenderer>(2);
        CreateMiniBusPart(root, "Body", new Vector3(0f, 0.1f, 0f), new Vector3(0.86f, 0.22f, 0.44f), tintRenderers, true);
        CreateMiniBusPart(root, "Roof", new Vector3(0.04f, 0.28f, 0f), new Vector3(0.54f, 0.14f, 0.4f), tintRenderers, true);
        CreateMiniBusPart(root, "Window", new Vector3(0.04f, 0.29f, 0f), new Vector3(0.34f, 0.09f, 0.36f), tintRenderers, false, new Color(0.78f, 0.9f, 1f));
        CreateMiniBusPart(root, "WheelFront", new Vector3(-0.24f, -0.02f, 0.19f), new Vector3(0.16f, 0.16f, 0.08f), tintRenderers, false, new Color(0.12f, 0.12f, 0.12f));
        CreateMiniBusPart(root, "WheelRear", new Vector3(0.22f, -0.02f, 0.19f), new Vector3(0.16f, 0.16f, 0.08f), tintRenderers, false, new Color(0.12f, 0.12f, 0.12f));
        CreateMiniBusPart(root, "WheelFrontBack", new Vector3(-0.24f, -0.02f, -0.19f), new Vector3(0.16f, 0.16f, 0.08f), tintRenderers, false, new Color(0.12f, 0.12f, 0.12f));
        CreateMiniBusPart(root, "WheelRearBack", new Vector3(0.22f, -0.02f, -0.19f), new Vector3(0.16f, 0.16f, 0.08f), tintRenderers, false, new Color(0.12f, 0.12f, 0.12f));

        return new MiniBusPreview(root, tintRenderers);
    }

    private void CreateMiniBusPart(Transform parent, string name, Vector3 localPosition, Vector3 localScale,
        ICollection<MeshRenderer> tintRenderers, bool tintDriven, Color? fixedColor = null)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;

        var renderer = part.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            var color = fixedColor ?? Color.white;
            renderer.sharedMaterial = VehicleManager.Instance != null
                ? VehicleManager.Instance.CreateBusAwayTintMaterial(color, 0.16f)
                : null;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (tintDriven)
            {
                tintRenderers.Add(renderer);
            }
        }

        var collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            Object.Destroy(collider);
        }
    }

    private Color ResolveColor(GameColors color)
    {
        return VehicleManager.Instance != null
            ? VehicleManager.Instance.ResolveBusTint(color)
            : BusAwayColorPalette.Resolve(color);
    }

    private sealed class MiniBusPreview
    {
        private readonly List<MeshRenderer> _tintRenderers;

        public MiniBusPreview(Transform root, List<MeshRenderer> tintRenderers)
        {
            Root = root;
            _tintRenderers = tintRenderers ?? new List<MeshRenderer>();
        }

        public Transform Root { get; }

        public void SetColor(Color color)
        {
            for (var i = 0; i < _tintRenderers.Count; i++)
            {
                if (_tintRenderers[i] == null)
                {
                    continue;
                }

                _tintRenderers[i].sharedMaterial = VehicleManager.Instance != null
                    ? VehicleManager.Instance.CreateBusAwayTintMaterial(color, 0.16f)
                    : null;
            }
        }

        public void SetVisible(bool visible)
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(visible);
            }
        }
    }
}
}