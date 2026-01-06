using UnityEngine;

/// <summary>
/// Manages object placement preview and handles placement input
/// </summary>
public class BuildingController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Reference to the grid manager")]
    public GridManager gridManager;

    [Header("Preview Settings")]
    [Tooltip("Layer to place preview objects on")]
    public int previewLayer = 0;

    [Tooltip("Sorting layer for preview")]
    public string previewSortingLayer = "Default";

    [Tooltip("Sorting order for preview (higher = on top)")]
    public int previewSortingOrder = 100;

    // Current state
    private PlaceableObject currentPrefab;
    private PlaceableObject currentPreviewObject;
    private bool isPlacementMode = false;

    // Cached for performance
    private Camera mainCamera;
    private Vector3 lastMouseWorldPos;
    private Vector2Int lastGridPosition;
    private bool lastValidState;

    private void Awake()
    {
        mainCamera = Camera.main;

        if (gridManager == null)
        {
            gridManager = GridManager.Instance;
        }
    }

    private void Update()
    {
        if (!isPlacementMode || currentPreviewObject == null)
            return;

        UpdatePreviewPosition();
        HandlePlacementInput();
    }

    /// <summary>
    /// Called by BuildingUI when object button is selected
    /// </summary>
    public void StartPlacementMode(PlaceableObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogError("Cannot start placement mode with null prefab");
            return;
        }

        // Clean up any existing preview
        if (isPlacementMode)
        {
            CancelPlacementMode();
        }

        currentPrefab = prefab;
        isPlacementMode = true;

        CreatePreview();
    }

    /// <summary>
    /// Called by BuildingUI when selection is cancelled
    /// </summary>
    public void CancelPlacementMode()
    {
        if (currentPreviewObject != null)
        {
            DestroyPreview();
        }

        currentPrefab = null;
        isPlacementMode = false;
    }

    private void DestroyPreview()
    {
        Destroy(currentPreviewObject.gameObject);
        currentPreviewObject = null;
        lastGridPosition = Vector2Int.zero;
    }

    /// <summary>
    /// Creates the preview object
    /// </summary>
    private void CreatePreview()
    {
        if (currentPrefab == null)
            return;

        // Instantiate preview from prefab
        var previewObject = Instantiate(currentPrefab.gameObject);
        currentPreviewObject = previewObject.GetComponent<PlaceableObject>();

        // Mark as preview
        currentPreviewObject.isPreview = true;

        // Setup preview visuals
        currentPreviewObject.gameObject.layer = previewLayer;

        if (currentPreviewObject.spriteRenderer != null)
        {
            currentPreviewObject.spriteRenderer.sortingLayerName = previewSortingLayer;
            currentPreviewObject.spriteRenderer.sortingOrder = previewSortingOrder;
        }

        // Disable any colliders on preview
        Collider2D[] colliders = currentPreviewObject.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D col in colliders)
        {
            col.enabled = false;
        }

        // Initialize position at mouse
        lastGridPosition = Vector2Int.zero;
        UpdatePreviewPosition();
    }

    /// <summary>
    /// Updates preview position to follow mouse with grid snapping
    /// </summary>
    private void UpdatePreviewPosition()
    {
        // Get mouse position in world space
        Vector3 mouseScreenPos = Input.mousePosition;
        mouseScreenPos.z = 10f; // Distance from camera
        Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(mouseScreenPos);
        mouseWorldPos.z = 0f;

        // Convert to grid coordinates
        Vector2Int gridPos = gridManager.WorldToGrid(mouseWorldPos);

        // Check if position changed (optimization)
        if (gridPos == lastGridPosition && mouseWorldPos == lastMouseWorldPos)
            return;

        lastGridPosition = gridPos;
        lastMouseWorldPos = mouseWorldPos;

        // Get centered world position for this grid cell
        Vector3 snappedWorldPos = gridManager.GridToWorldCenter(gridPos, currentPreviewObject.size);

        // Update preview position
        currentPreviewObject.transform.position = snappedWorldPos;

        // Check placement validity
        bool isValidPlacement = gridManager.CanPlaceObject(gridPos, currentPreviewObject.size);

        // Update visual feedback only if state changed
        if (isValidPlacement != lastValidState)
        {
            currentPreviewObject.SetPreviewState(isValidPlacement);
            lastValidState = isValidPlacement;
        }
    }

    /// <summary>
    /// Handles mouse input for placing objects
    /// </summary>
    private void HandlePlacementInput()
    {
        // Left click to place
        if (Input.GetMouseButtonDown(0))
        {
            TryPlaceObject();
        }

        // Right click or Escape to cancel
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            CancelPlacementMode();
        }
    }

    /// <summary>
    /// Attempts to place the current object at preview position
    /// </summary>
    private void TryPlaceObject()
    {
        if (currentPreviewObject == null || gridManager == null)
            return;

        Vector2Int gridPos = lastGridPosition;

        // Validate placement
        if (!gridManager.CanPlaceObject(gridPos, currentPreviewObject.size))
        {
            Debug.Log("Cannot place object here - invalid position");
            // Could add audio feedback or shake animation here
            return;
        }

        // Create the actual placed object
        GameObject placedObject = Instantiate(currentPrefab.gameObject);
        PlaceableObject placedScript = placedObject.GetComponent<PlaceableObject>();

        // Position it at the grid location
        Vector3 worldPos = gridManager.GridToWorldCenter(gridPos, placedScript.size);
        placedObject.transform.position = worldPos;

        // Set to placed state
        placedScript.SetPlacedState();

        // Register with grid manager
        if (gridManager.PlaceObject(placedScript, gridPos))
        {
            Debug.Log($"Placed {currentPrefab.name} at grid position {gridPos}");

            // // Create a new preview to continue placing
            // Destroy(currentPreviewObject);
            // CreatePreview();
        }
        else
        {
            // Placement failed (shouldn't happen due to validation above)
            Debug.LogError("Placement failed despite validation passing");
            Destroy(placedObject);
        }
    }

    /// <summary>
    /// Public getter for placement mode state
    /// </summary>
    public bool IsInPlacementMode()
    {
        return isPlacementMode;
    }

    /// <summary>
    /// Gets the currently selected prefab
    /// </summary>
    public PlaceableObject GetCurrentPrefab()
    {
        return currentPrefab;
    }
}