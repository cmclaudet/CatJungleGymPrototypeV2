using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages the grid system, placement validation, and tracking of all placed objects.
/// </summary>
public class GridManager : MonoBehaviour
{
    [Header("Grid Settings")]
    [Tooltip("Size of each grid cell in world units")]
    public float cellSize = 1f;
    
    [Tooltip("Width of the grid in tiles")]
    public int gridWidth = 20;
    
    [Tooltip("Height of the grid in tiles")]
    public int gridHeight = 30;
    
    [Tooltip("World position of the grid's bottom-left corner")]
    public Vector2 gridOrigin = new Vector2(-10f, 0f);
    
    [Header("Visual Debug")]
    public bool showGrid = true;
    public Color gridColor = new Color(1f, 1f, 1f, 0.2f);
    
    // Track which grid cells are occupied
    private bool[,] occupiedCells;
    
    // Track all placed objects
    private List<PlaceableObject> placedObjects = new List<PlaceableObject>();
    
    private static GridManager instance;
    public static GridManager Instance => instance;
    
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        
        // Initialize the grid
        occupiedCells = new bool[gridWidth, gridHeight];
    }
    
    // ==================== COORDINATE CONVERSION ====================

    /// <summary>
    /// Converts a world position to grid coordinates
    /// </summary>
    /// <param name="worldPosition">World position to convert</param>
    /// <returns>Grid coordinates (can be negative or outside bounds)</returns>
    public Vector2Int WorldToGrid(Vector3 worldPosition)
    {
        Vector2 relativePos = new Vector2(worldPosition.x, worldPosition.y) - gridOrigin;
        int gridX = Mathf.FloorToInt(relativePos.x / cellSize);
        int gridY = Mathf.FloorToInt(relativePos.y / cellSize);
        return new Vector2Int(gridX, gridY);
    }

    /// <summary>
    /// Converts grid coordinates to world position (bottom-left corner of cell)
    /// </summary>
    /// <param name="gridPosition">Grid coordinates</param>
    /// <returns>World position of cell's bottom-left corner</returns>
    public Vector3 GridToWorld(Vector2Int gridPosition)
    {
        float worldX = gridOrigin.x + (gridPosition.x * cellSize);
        float worldY = gridOrigin.y + (gridPosition.y * cellSize);
        return new Vector3(worldX, worldY, 0f);
    }

    /// <summary>
    /// Gets the center world position of a grid cell or multi-cell area
    /// </summary>
    /// <param name="gridPosition">Bottom-left grid coordinate</param>
    /// <param name="size">Size of the object in grid cells</param>
    /// <returns>World position of the center</returns>
    public Vector3 GridToWorldCenter(Vector2Int gridPosition, Vector2Int size)
    {
        Vector3 bottomLeft = GridToWorld(gridPosition);
        float offsetX = (size.x * cellSize) / 2f;
        float offsetY = (size.y * cellSize) / 2f;
        return new Vector3(bottomLeft.x + offsetX, bottomLeft.y + offsetY, 0f);
    }

    // ==================== VALIDATION ====================

    /// <summary>
    /// Checks if a grid position is within the grid bounds
    /// </summary>
    /// <param name="gridPosition">Grid coordinates to check</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if entire object fits within bounds</returns>
    public bool IsWithinBounds(Vector2Int gridPosition, Vector2Int size)
    {
        // Check if bottom-left corner is in bounds
        if (gridPosition.x < 0 || gridPosition.y < 0)
            return false;

        // Check if top-right corner is in bounds
        if (gridPosition.x + size.x > gridWidth || gridPosition.y + size.y > gridHeight)
            return false;

        return true;
    }

    /// <summary>
    /// Checks if all cells for an object are unoccupied
    /// </summary>
    /// <param name="gridPosition">Bottom-left grid position</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if all required cells are free</returns>
    public bool AreCellsAvailable(Vector2Int gridPosition, Vector2Int size)
    {
        // First check bounds to avoid array access errors
        if (!IsWithinBounds(gridPosition, size))
            return false;

        // Check each cell the object would occupy
        for (int x = 0; x < size.x; x++)
        {
            for (int y = 0; y < size.y; y++)
            {
                if (occupiedCells[gridPosition.x + x, gridPosition.y + y])
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Combined validation check for placement
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if placement is valid</returns>
    public bool CanPlaceObject(Vector2Int gridPosition, Vector2Int size)
    {
        return IsWithinBounds(gridPosition, size) && AreCellsAvailable(gridPosition, size);
    }

    // ==================== PLACEMENT TRACKING ====================

    /// <summary>
    /// Marks cells as occupied and tracks the placed object
    /// </summary>
    /// <param name="placeableObject">The object being placed</param>
    /// <param name="gridPosition">Grid position where object is placed</param>
    /// <returns>True if placement succeeded</returns>
    public bool PlaceObject(PlaceableObject placeableObject, Vector2Int gridPosition)
    {
        if (!CanPlaceObject(gridPosition, placeableObject.size))
        {
            Debug.LogWarning($"Cannot place {placeableObject.name} at {gridPosition}");
            return false;
        }

        // Mark cells as occupied
        for (int x = 0; x < placeableObject.size.x; x++)
        {
            for (int y = 0; y < placeableObject.size.y; y++)
            {
                occupiedCells[gridPosition.x + x, gridPosition.y + y] = true;
            }
        }

        // Track the object
        placedObjects.Add(placeableObject);

        // Store grid position in the PlaceableObject for future reference
        placeableObject.gridPosition = gridPosition;

        return true;
    }

    /// <summary>
    /// Removes an object from the grid and frees its cells
    /// </summary>
    /// <param name="placeableObject">The object to remove</param>
    public void RemoveObject(PlaceableObject placeableObject)
    {
        if (!placedObjects.Contains(placeableObject))
        {
            Debug.LogWarning($"Object {placeableObject.name} not found in placed objects");
            return;
        }

        Vector2Int gridPos = placeableObject.gridPosition;

        // Free cells
        for (int x = 0; x < placeableObject.size.x; x++)
        {
            for (int y = 0; y < placeableObject.size.y; y++)
            {
                int cellX = gridPos.x + x;
                int cellY = gridPos.y + y;

                // Bounds check in case of data corruption
                if (cellX >= 0 && cellX < gridWidth && cellY >= 0 && cellY < gridHeight)
                {
                    occupiedCells[cellX, cellY] = false;
                }
            }
        }

        placedObjects.Remove(placeableObject);
    }

    /// <summary>
    /// Clears all placed objects and resets the grid
    /// </summary>
    public void ClearGrid()
    {
        // Destroy all placed objects
        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            if (placedObjects[i] != null)
            {
                Destroy(placedObjects[i].gameObject);
            }
        }

        placedObjects.Clear();

        // Reset occupancy array
        occupiedCells = new bool[gridWidth, gridHeight];
    }

    // ==================== DEBUG VISUALIZATION ====================

    /// <summary>
    /// Draw the grid in the scene view for debugging
    /// </summary>
    private void OnDrawGizmos()
    {
        if (!showGrid) return;

        Gizmos.color = gridColor;

        // Draw vertical lines
        for (int x = 0; x <= gridWidth; x++)
        {
            Vector3 start = new Vector3(gridOrigin.x + x * cellSize, gridOrigin.y, 0f);
            Vector3 end = new Vector3(gridOrigin.x + x * cellSize, gridOrigin.y + gridHeight * cellSize, 0f);
            Gizmos.DrawLine(start, end);
        }

        // Draw horizontal lines
        for (int y = 0; y <= gridHeight; y++)
        {
            Vector3 start = new Vector3(gridOrigin.x, gridOrigin.y + y * cellSize, 0f);
            Vector3 end = new Vector3(gridOrigin.x + gridWidth * cellSize, gridOrigin.y + y * cellSize, 0f);
            Gizmos.DrawLine(start, end);
        }
    }
}


