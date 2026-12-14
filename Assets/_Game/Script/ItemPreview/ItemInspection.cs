using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class ItemInspection : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private RawImage preview;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private Button closeButton;
    [SerializeField] private MissionHudController missionHud;
    [SerializeField] private float rotationSpeed = 30f;
    [SerializeField, Min(0), Tooltip("Duração em segundos. Use 0 para fechar apenas pelo botão.")]
    private float displayDuration;

    private static readonly Vector3 StageOrigin = new(0f, -10000f, 0f);
    private readonly HashSet<Mesh> previewMeshes = new();
#if UNITY_WEBGL
    private readonly Dictionary<Material, Material> previewMaterials = new();
#endif
    private PlayerMovement player;
    private GameObject stage;
    private Transform pivot;
    private Camera previewCamera;
    private RenderTexture target;
    private InputAction cancelAction;
    private float timeLeft;
    private int openedFrame;
    private (CursorLockMode LockMode, bool Visible)? previousCursor;

    public bool IsShowing => stage != null;

    private void Awake()
    {
        cancelAction = InputSystem.actions?.FindAction("UI/Cancel");
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
        if (panel != null)
            panel.SetActive(false);
    }

    public void ShowItem(ItemPreview item)
    {
        TryShow(item, FindFirstObjectByType<PlayerMovement>(), displayDuration);
    }

    public bool TryShow(ItemPreview item, PlayerMovement targetPlayer, float duration = 0f)
    {
        if (GameMenuController.BlocksGameplay || !isActiveAndEnabled || IsShowing || item == null || item.Model == null
            || targetPlayer == null || targetPlayer.IsInspectingItem
            || (missionHud != null && missionHud.BlocksWorldInteraction))
            return false;

        if (panel == null || preview == null || itemName == null || closeButton == null)
        {
            Debug.LogError("Configure o painel, a imagem, o nome e o botão Fechar no Item Inspection.", this);
            return false;
        }

        int layer = LayerMask.NameToLayer("ItemPreview");
        if (layer < 0)
        {
            Debug.LogError("A camada ItemPreview é necessária para renderizar o item.", this);
            return false;
        }

        stage = new GameObject("Item Inspection Stage");
        pivot = CreateChild("Item Pivot", stage.transform, layer).transform;
        GameObject prefab = item.Model;
        var outlines = new List<(Outline source, GameObject destination)>();
        Transform model = CopyVisuals(prefab.transform, pivot, layer, outlines);
        model.localPosition = Vector3.zero;
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Close();
            Debug.LogWarning($"O item {prefab.name} precisa de uma malha ou de um sprite visível para ser inspecionado.", prefab);
            return false;
        }

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);

        // Normalize the turning radius, including models whose origin lies outside the mesh.
        float scale = 1f / Mathf.Max(bounds.extents.magnitude, 0.0001f);
        model.localScale *= scale;
        model.localPosition = -bounds.center * scale;
        stage.transform.position = StageOrigin;

        var descriptor = new RenderTextureDescriptor(768, 768, RenderTextureFormat.ARGB32, 24);
        GraphicsFormat depthStencil = GraphicsFormatUtility.GetDepthStencilFormat(24, 8);
        if (depthStencil != GraphicsFormat.None)
            descriptor.depthStencilFormat = depthStencil;
        target = new RenderTexture(descriptor) { name = "Item Inspection Preview" };
        if (!target.Create())
        {
            Close();
            return false;
        }

        if (outlines.Count > 0)
        {
            stage.SetActive(false);
            foreach (var (source, destination) in outlines)
                source.CopyToPreview(destination, previewMeshes);
            stage.SetActive(true);
        }

        SetUpCamera(layer);
        AddLight(new Vector3(-2f, 3f, -3f), 12f, layer);
        AddLight(new Vector3(3f, 1f, 2f), 7f, layer);

        player = targetPlayer;
        timeLeft = duration;
        openedFrame = Time.frameCount;
        player.SetItemInspectionBlocked(true);
        preview.texture = target;
        itemName.text = item.DisplayName;
        previousCursor = (Cursor.lockState, Cursor.visible);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        panel.SetActive(true);
        GameSfx.Play(Sfx.ItemCollected);
        closeButton.Select();
        return true;
    }

    private void Update()
    {
        if (!IsShowing || GameMenuController.BlocksGameplay)
            return;

        if (player == null || !panel.activeInHierarchy)
        {
            Close();
            return;
        }

        float deltaTime = Time.unscaledDeltaTime;
        pivot.Rotate(Vector3.up, rotationSpeed * deltaTime, Space.Self);
        if (Time.frameCount != openedFrame && cancelAction?.WasPressedThisFrame() == true)
        {
            Close();
            return;
        }

        if (timeLeft > 0f)
        {
            timeLeft -= deltaTime;
            if (timeLeft <= 0f)
                Close();
        }
    }

    public void Close()
    {
        if (player != null)
            player.SetItemInspectionBlocked(false);
        player = null;
        if (panel != null)
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(panel.transform))
                events.SetSelectedGameObject(null);
            panel.SetActive(false);
        }
        if (preview != null)
            preview.texture = null;
        if (itemName != null)
            itemName.text = "";

        if (previewCamera != null)
        {
            previewCamera.enabled = false;
            previewCamera.targetTexture = null;
        }
        previewCamera = null;
        if (target != null)
        {
            target.Release();
            Destroy(target);
            target = null;
        }
        if (stage != null)
        {
            stage.SetActive(false);
            Destroy(stage);
            stage = null;
        }
        foreach (Mesh mesh in previewMeshes)
            Destroy(mesh);
        previewMeshes.Clear();
#if UNITY_WEBGL
        foreach (Material material in previewMaterials.Values)
            Destroy(material);
        previewMaterials.Clear();
#endif

        if (previousCursor is { } cursor && !GameMenuController.IsPaused)
        {
            Cursor.lockState = cursor.LockMode;
            Cursor.visible = cursor.Visible;
        }
        previousCursor = null;
    }

    private void OnDisable() => Close();

    private void SetUpCamera(int layer)
    {
        GameObject cameraObject = CreateChild("Item Camera", stage.transform, layer);
        cameraObject.transform.localPosition = new Vector3(0f, 1.4f, -5f);
        cameraObject.transform.LookAt(pivot);
        previewCamera = cameraObject.AddComponent<Camera>();
        previewCamera.orthographic = true;
        previewCamera.orthographicSize = 1.16f;
        previewCamera.nearClipPlane = 0.1f;
        previewCamera.farClipPlane = 12f;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = Color.clear;
        previewCamera.allowHDR = false;
        previewCamera.cullingMask = 1 << layer;
        previewCamera.targetTexture = target;
        // The Canvas composites this camera by alpha, independently of the game camera.
        previewCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
    }

    private void AddLight(Vector3 position, float intensity, int layer)
    {
        GameObject lightObject = CreateChild("Item Light", stage.transform, layer);
        lightObject.transform.localPosition = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 9f;
        light.intensity = intensity;
        light.cullingMask = 1 << layer;
    }

#if UNITY_WEBGL
    // The 3D-as-2D shader's outline pass can obscure the texture in URP Forward.
    private Material WebPreviewMaterial(Material source)
    {
        if (!source || source.shader.name != "Toon/Toon 3D as 2D (URP)")
            return source;
        if (previewMaterials.TryGetValue(source, out var copy))
            return copy;

        copy = new Material(Resources.Load<Shader>("WebItemPreview"));
        copy.SetTexture("_MainTex", source.GetTexture("_MainTex"));
        copy.SetTextureScale("_MainTex", source.GetTextureScale("_MainTex"));
        copy.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));
        previewMaterials.Add(source, copy);
        return copy;
    }
#endif

    private Transform CopyVisuals(Transform source, Transform parent, int layer,
        List<(Outline source, GameObject destination)> outlines)
    {
        GameObject copy = CreateChild(source.name, parent, layer);
        Transform transform = copy.transform;
        transform.localPosition = source.localPosition;
        transform.localRotation = source.localRotation;
        transform.localScale = source.localScale;
        if (source.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null
            && source.TryGetComponent(out MeshRenderer renderer) && renderer.enabled)
        {
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer visibleMesh = copy.AddComponent<MeshRenderer>();
            Material[] materials = renderer.sharedMaterials;
#if UNITY_WEBGL
            for (int i = 0; i < materials.Length; i++)
                materials[i] = WebPreviewMaterial(materials[i]);
#endif
            visibleMesh.sharedMaterials = materials;
            visibleMesh.shadowCastingMode = ShadowCastingMode.Off;
            visibleMesh.receiveShadows = false;
        }

        if (source.TryGetComponent(out SpriteRenderer sprite) && sprite.enabled && sprite.sprite != null)
        {
            SpriteRenderer visibleSprite = copy.AddComponent<SpriteRenderer>();
            visibleSprite.sprite = sprite.sprite;
            visibleSprite.sharedMaterial = sprite.sharedMaterial;
            visibleSprite.color = sprite.color;
            visibleSprite.flipX = sprite.flipX;
            visibleSprite.flipY = sprite.flipY;
            visibleSprite.drawMode = sprite.drawMode;
            if (sprite.drawMode != SpriteDrawMode.Simple)
                visibleSprite.size = sprite.size;
            visibleSprite.tileMode = sprite.tileMode;
            visibleSprite.adaptiveModeThreshold = sprite.adaptiveModeThreshold;
            visibleSprite.sortingLayerID = sprite.sortingLayerID;
            visibleSprite.sortingOrder = sprite.sortingOrder;
            visibleSprite.spriteSortPoint = sprite.spriteSortPoint;
        }

        foreach (Transform child in source)
        {
            if (child.gameObject.activeSelf)
                CopyVisuals(child, transform, layer, outlines);
        }
        if (source.TryGetComponent(out Outline outline) && outline.enabled)
            outlines.Add((outline, copy));
        return transform;
    }

    private static GameObject CreateChild(string name, Transform parent, int layer)
    {
        var child = new GameObject(name) { layer = layer };
        child.transform.SetParent(parent, false);
        return child;
    }
}
