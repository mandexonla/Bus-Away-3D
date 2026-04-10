using UnityEngine;

namespace BusAway
{

public sealed class BusAwayDockView : MonoBehaviour
{
    [SerializeField] private Vector3 foundationLocalPosition = new(0f, 0.18f, 0f);
    [SerializeField] private Vector3 foundationLocalScale = new(3.58f, 0.34f, 1.86f);
    [SerializeField] private Vector3 laneLocalPosition = new(0.18f, 0.48f, 0f);
    [SerializeField] private Vector3 laneLocalScale = new(2.98f, 0.14f, 1.24f);
    [SerializeField] private Vector3 topLaneLocalPosition = new(0.18f, 0.79f, 0f);
    [SerializeField] private Vector3 topLaneLocalScale = new(3.18f, 0.16f, 1.34f);
    [SerializeField] private Vector3 backWallLocalPosition = new(0.18f, 0.74f, -0.7f);
    [SerializeField] private Vector3 backWallLocalScale = new(3.28f, 1.08f, 0.18f);
    [SerializeField] private Vector3 sidePostLocalPosition = new(-1.38f, 0.86f, 0f);
    [SerializeField] private Vector3 sidePostLocalScale = new(0.22f, 0.98f, 0.24f);
    [SerializeField] private Vector3 hookLocalPosition = new(-0.82f, 1.24f, 0f);
    [SerializeField] private Vector3 hookLocalScale = new(1.28f, 0.14f, 0.16f);
    [SerializeField] private Vector3 signLocalPosition = new(-0.22f, 1.02f, 0.48f);
    [SerializeField] private Vector3 signLocalScale = new(0.54f, 0.42f, 1f);
    [SerializeField] private Vector3 countAnchorLocalPosition = new(-1.22f, 1.08f, 0f);
    [SerializeField] private Vector3 activePreviewAnchorLocalPosition = new(0.32f, 1.34f, 0f);
    [SerializeField] private Vector3 nextPreviewAnchorLocalPosition = new(0.32f, 0.78f, 0f);

    private Renderer _foundationRenderer;
    private Renderer _laneRenderer;
    private Renderer _topLaneRenderer;
    private Renderer _backWallRenderer;
    private Renderer _sidePostRenderer;
    private Renderer _hookRenderer;
    private Renderer _signRenderer;
    private Transform _countLabelAnchor;
    private Transform _activePreviewAnchor;
    private Transform _nextPreviewAnchor;

    public Transform CountLabelAnchor => _countLabelAnchor;
    public Transform ActivePreviewAnchor => _activePreviewAnchor;
    public Transform NextPreviewAnchor => _nextPreviewAnchor;

    public void EnsureBuilt()
    {
        _foundationRenderer = EnsureBlock("Foundation", PrimitiveType.Cube, foundationLocalPosition, foundationLocalScale, Quaternion.identity);
        _laneRenderer = EnsureBlock("Lane", PrimitiveType.Cube, laneLocalPosition, laneLocalScale, Quaternion.identity);
        _topLaneRenderer = EnsureBlock("TopLane", PrimitiveType.Cube, topLaneLocalPosition, topLaneLocalScale, Quaternion.identity);
        _backWallRenderer = EnsureBlock("BackWall", PrimitiveType.Cube, backWallLocalPosition, backWallLocalScale, Quaternion.identity);
        _sidePostRenderer = EnsureBlock("SidePost", PrimitiveType.Cube, sidePostLocalPosition, sidePostLocalScale, Quaternion.identity);
        _hookRenderer = EnsureBlock("Hook", PrimitiveType.Cube, hookLocalPosition, hookLocalScale, Quaternion.identity);
        _signRenderer = EnsureBlock("ColorSign", PrimitiveType.Quad, signLocalPosition, signLocalScale, Quaternion.Euler(0f, 90f, 0f));

        _countLabelAnchor = EnsureAnchor("CountAnchor", countAnchorLocalPosition);
        _activePreviewAnchor = EnsureAnchor("ActivePreviewAnchor", activePreviewAnchorLocalPosition);
        _nextPreviewAnchor = EnsureAnchor("NextPreviewAnchor", nextPreviewAnchorLocalPosition);
    }

    public void ApplyMaterials(Material neutralMaterial, Material laneMaterial, Material darkMaterial, Material accentMaterial)
    {
        ApplyMaterial(_foundationRenderer, neutralMaterial);
        ApplyMaterial(_backWallRenderer, neutralMaterial);
        ApplyMaterial(_sidePostRenderer, darkMaterial);
        ApplyMaterial(_hookRenderer, darkMaterial);
        ApplyMaterial(_laneRenderer, laneMaterial);
        ApplyMaterial(_topLaneRenderer, laneMaterial);
        ApplyMaterial(_signRenderer, accentMaterial);
    }

    private Renderer EnsureBlock(string name, PrimitiveType primitiveType, Vector3 localPosition, Vector3 localScale, Quaternion localRotation)
    {
        var block = transform.Find(name);
        if (block == null)
        {
            block = GameObject.CreatePrimitive(primitiveType).transform;
            block.name = name;
            block.SetParent(transform, false);
        }

        block.localPosition = localPosition;
        block.localRotation = localRotation;
        block.localScale = localScale;

        var collider = block.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        var renderer = block.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return renderer;
    }

    private Transform EnsureAnchor(string name, Vector3 localPosition)
    {
        var anchor = transform.Find(name);
        if (anchor == null)
        {
            anchor = new GameObject(name).transform;
            anchor.SetParent(transform, false);
        }

        anchor.localPosition = localPosition;
        anchor.localRotation = Quaternion.identity;
        anchor.localScale = Vector3.one;
        return anchor;
    }

    private static void ApplyMaterial(Renderer renderer, Material material)
    {
        if (renderer == null)
        {
            return;
        }

        renderer.sharedMaterial = material;
    }
}
}