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

    // Track which floor grid cells are occupied
    private bool[,] occupiedFloorCells;
    
    // Track which pole grid cells are occupied
    private bool[,] occupiedPoleCells;

    // Track which cells are bottom rows of non-floor objects (for floor placement validation)
    private bool[,] bottomRowCells;

    // Track all placed objects
    private List<PlaceableObject> placedObjects = new List<PlaceableObject>();

    // Map grid positions to PlaceableObjects for pathfinding visit tracking
    private Dictionary<Vector2Int, PlaceableObject> floorObjectMap = new Dictionary<Vector2Int, PlaceableObject>();
    private Dictionary<Vector2Int, PlaceableObject> poleObjectMap = new Dictionary<Vector2Int, PlaceableObject>();
    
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
        occupiedFloorCells = new bool[gridWidth, gridHeight];
        occupiedPoleCells = new bool[gridWidth, gridHeight];
        bottomRowCells = new bool[gridWidth, gridHeight];
        PreoccupyFloor();
    }

    private void PreoccupyFloor()
    {
        // Bottom row of grid should automatically be floor occupied
        for (var i = 0; i < gridWidth; i++)
        {
            occupiedFloorCells[i, 0] = true;
        }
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
    /// Checks if top floor cells (if object has top floor) are within bounds
    /// </summary>
    /// <param name="gridPosition">Grid coordinates of object</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if top floor row would be within bounds</returns>
    private bool AreTopFloorCellsInBounds(Vector2Int gridPosition, Vector2Int size)
    {
        int topFloorY = gridPosition.y + size.y;

        // Check if top floor row is within height bounds
        if (topFloorY >= gridHeight)
            return false;

        // X bounds already checked by object itself
        return true;
    }

    /// <summary>
    /// Checks if all cells for an object are unoccupied in the appropriate grid(s)
    /// </summary>
    /// <param name="gridPosition">Bottom-left grid position</param>
    /// <param name="size">Size of the object</param>
    /// <param name="isFloor">Whether this is a floor object</param>
    /// <returns>True if all required cells are free</returns>
    public bool AreCellsAvailable(Vector2Int gridPosition, Vector2Int size, bool isFloor)
    {
        // First check bounds to avoid array access errors
        if (!IsWithinBounds(gridPosition, size))
            return false;

        if (isFloor)
        {
            // Floor objects: check that floor grid is free AND cells are valid placement locations
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    int cellX = gridPosition.x + x;
                    int cellY = gridPosition.y + y;

                    // Must not overlap with other floor objects
                    if (occupiedFloorCells[cellX, cellY])
                        return false;

                    // Floor objects can only overlap with non floor objects if they are at the bottom row of the object
                    if (occupiedCells[cellX, cellY] && !bottomRowCells[cellX, cellY])
                        return false;
                }
            }
        }
        else
        {
            // Non-floor objects: bottom row can overlap floors, other rows cannot
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    int cellX = gridPosition.x + x;
                    int cellY = gridPosition.y + y;

                    // Always check if non-floor grid is occupied
                    if (occupiedCells[cellX, cellY])
                        return false;

                    // For rows above the bottom row, also check floor grid
                    if (y > 0 && occupiedFloorCells[cellX, cellY])
                        return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the bottom row of an object has floor support
    /// </summary>
    /// <param name="gridPosition">Bottom-left grid position</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if all bottom row cells have floor underneath</returns>
    public bool HasFloorSupport(Vector2Int gridPosition, Vector2Int size)
    {
        // First check bounds
        if (!IsWithinBounds(gridPosition, size))
            return false;

        // Check that all cells in the bottom row (y = 0 of the object) have floor
        for (int x = 0; x < size.x; x++)
        {
            if (!occupiedFloorCells[gridPosition.x + x, gridPosition.y])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Validates that top floor cells (if hasTopFloor) can be placed
    /// </summary>
    /// <param name="gridPosition">Grid position of the object</param>
    /// <param name="size">Size of the object</param>
    /// <returns>True if top floor cells are valid for placement</returns>
    private bool AreTopFloorCellsAvailable(Vector2Int gridPosition, Vector2Int size)
    {
        int topFloorY = gridPosition.y + size.y;

        // Check each cell in the top floor row
        for (int x = 0; x < size.x; x++)
        {
            int cellX = gridPosition.x + x;

            // Top floor cells cannot overlap with other floor objects
            if (occupiedFloorCells[cellX, topFloorY])
                return false;

            // Top floor cells can only overlap with non-floor objects if they are bottom rows
            if (occupiedCells[cellX, topFloorY] && !bottomRowCells[cellX, topFloorY])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Combined validation check for placement
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <param name="placeableObject">The object to place (contains size, isFloor, needsFloor, hasTopFloor)</param>
    /// <returns>True if placement is valid</returns>
    public bool CanPlaceObject(Vector2Int gridPosition, PlaceableObject placeableObject)
    {
        if (placeableObject == null)
            return false;

        // Check bounds for the object itself
        if (!IsWithinBounds(gridPosition, placeableObject.size))
            return false;

        // Check if cells are available in the appropriate grid
        if (!AreCellsAvailable(gridPosition, placeableObject.size, placeableObject.isFloor))
            return false;

        // If object has top floor and cells are in bounds, validate those cells can be placed
        // (Out of bounds top floor cells are allowed - they just won't be added)
        if (placeableObject.hasTopFloor && AreTopFloorCellsInBounds(gridPosition, placeableObject.size))
        {
            if (!AreTopFloorCellsAvailable(gridPosition, placeableObject.size))
                return false;
        }

        // If object needs floor support, check that bottom row has floor
        if (placeableObject.needsFloor && !HasFloorSupport(gridPosition, placeableObject.size))
            return false;

        return true;
    }

    /// <summary>
    /// Legacy method for backward compatibility - assumes non-floor object
    /// </summary>
    public bool CanPlaceObject(Vector2Int gridPosition, Vector2Int size)
    {
        return IsWithinBounds(gridPosition, size) && AreCellsAvailable(gridPosition, size, false);
    }

    // ==================== PATHFINDING HELPERS ====================

    /// <summary>
    /// Checks if a specific grid cell is occupied by a floor object
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <returns>True if the cell is occupied by a floor</returns>
    public bool IsFloorOccupied(Vector2Int gridPosition)
    {
        if (!IsWithinBounds(gridPosition, Vector2Int.one))
            return false;

        return occupiedFloorCells[gridPosition.x, gridPosition.y];
    }

    /// <summary>
    /// Checks if a specific grid cell is occupied by a pole object
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <returns>True if the cell is occupied by a pole</returns>
    public bool IsPoleOccupied(Vector2Int gridPosition)
    {
        if (!IsWithinBounds(gridPosition, Vector2Int.one))
            return false;

        return occupiedPoleCells[gridPosition.x, gridPosition.y];
    }

    /// <summary>
    /// Gets the PlaceableObject at a floor grid position
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <returns>PlaceableObject if one exists at this floor position, null otherwise</returns>
    public PlaceableObject GetFloorObjectAt(Vector2Int gridPosition)
    {
        floorObjectMap.TryGetValue(gridPosition, out PlaceableObject obj);
        return obj;
    }

    /// <summary>
    /// Gets the PlaceableObject at a pole grid position
    /// </summary>
    /// <param name="gridPosition">Grid position to check</param>
    /// <returns>PlaceableObject if one exists at this pole position, null otherwise</returns>
    public PlaceableObject GetPoleObjectAt(Vector2Int gridPosition)
    {
        poleObjectMap.TryGetValue(gridPosition, out PlaceableObject obj);
        return obj;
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
        if (!CanPlaceObject(gridPosition, placeableObject))
        {
            Debug.LogWarning($"Cannot place {placeableObject.name} at {gridPosition}");
            return false;
        }

        if (placeableObject.isFloor)
        {
            // Mark floor grid cells as occupied
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                for (int y = 0; y < placeableObject.size.y; y++)
                {
                    Vector2Int cellPos = new Vector2Int(gridPosition.x + x, gridPosition.y + y);
                    occupiedFloorCells[cellPos.x, cellPos.y] = true;
                    floorObjectMap[cellPos] = placeableObject;
                }
            }
        }
        else
        {
            // Mark non-floor grid cells as occupied
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                for (int y = 0; y < placeableObject.size.y; y++)
                {
                    occupiedCells[gridPosition.x + x, gridPosition.y + y] = true;
                }
            }

            // Mark bottom row cells (enables floor objects to be placed here)
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                bottomRowCells[gridPosition.x + x, gridPosition.y] = true;
            }

            // If this is a pole object, also mark in pole grid
            if (placeableObject.isPole)
            {
                for (int x = 0; x < placeableObject.size.x; x++)
                {
                    for (int y = 0; y < placeableObject.size.y; y++)
                    {
                        Vector2Int cellPos = new Vector2Int(gridPosition.x + x, gridPosition.y + y);
                        occupiedPoleCells[cellPos.x, cellPos.y] = true;
                        poleObjectMap[cellPos] = placeableObject;
                    }
                }
            }
        }

        // If object has top floor, mark those cells in floor grid (only if in bounds)
        if (placeableObject.hasTopFloor)
        {
            int topFloorY = gridPosition.y + placeableObject.size.y;
            // Only add top floor cells if they're within bounds
            if (topFloorY < gridHeight)
            {
                for (int x = 0; x < placeableObject.size.x; x++)
                {
                    Vector2Int cellPos = new Vector2Int(gridPosition.x + x, topFloorY);
                    occupiedFloorCells[cellPos.x, cellPos.y] = true;
                    floorObjectMap[cellPos] = placeableObject;
                }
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

        if (placeableObject.isFloor)
        {
            // Free floor grid cells
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                for (int y = 0; y < placeableObject.size.y; y++)
                {
                    int cellX = gridPos.x + x;
                    int cellY = gridPos.y + y;

                    if (cellX >= 0 && cellX < gridWidth && cellY >= 0 && cellY < gridHeight)
                    {
                        occupiedFloorCells[cellX, cellY] = false;
                        floorObjectMap.Remove(new Vector2Int(cellX, cellY));
                    }
                }
            }
        }
        else
        {
            // Free non-floor grid cells
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                for (int y = 0; y < placeableObject.size.y; y++)
                {
                    int cellX = gridPos.x + x;
                    int cellY = gridPos.y + y;

                    if (cellX >= 0 && cellX < gridWidth && cellY >= 0 && cellY < gridHeight)
                    {
                        occupiedCells[cellX, cellY] = false;
                    }
                }
            }

            // If this was a pole object, clear pole grid cells
            if (placeableObject.isPole)
            {
                for (int x = 0; x < placeableObject.size.x; x++)
                {
                    for (int y = 0; y < placeableObject.size.y; y++)
                    {
                        int cellX = gridPos.x + x;
                        int cellY = gridPos.y + y;

                        if (cellX >= 0 && cellX < gridWidth && cellY >= 0 && cellY < gridHeight)
                        {
                            occupiedPoleCells[cellX, cellY] = false;
                            poleObjectMap.Remove(new Vector2Int(cellX, cellY));
                        }
                    }
                }
            }

            // Clear bottom row tracking
            for (int x = 0; x < placeableObject.size.x; x++)
            {
                int cellX = gridPos.x + x;
                int cellY = gridPos.y;

                if (cellX >= 0 && cellX < gridWidth && cellY >= 0 && cellY < gridHeight)
                {
                    // Only clear if no other object has a bottom row here
                    // Check if any other object occupies this cell as a bottom row
                    bool hasOtherBottomRow = false;
                    foreach (var obj in placedObjects)
                    {
                        if (obj != placeableObject && !obj.isFloor)
                        {
                            // Check if this object's bottom row includes this cell
                            if (obj.gridPosition.y == cellY &&
                                cellX >= obj.gridPosition.x &&
                                cellX < obj.gridPosition.x + obj.size.x)
                            {
                                hasOtherBottomRow = true;
                                break;
                            }
                        }
                    }

                    if (!hasOtherBottomRow)
                    {
                        bottomRowCells[cellX, cellY] = false;
                    }
                }
            }
        }

        // If object has top floor, clear those cells from floor grid (only if they were in bounds when placed)
        if (placeableObject.hasTopFloor)
        {
            int topFloorY = gridPos.y + placeableObject.size.y;
            // Only try to remove top floor cells if they're within bounds (they wouldn't have been added otherwise)
            if (topFloorY < gridHeight)
            {
                for (int x = 0; x < placeableObject.size.x; x++)
                {
                    int cellX = gridPos.x + x;

                    if (cellX >= 0 && cellX < gridWidth && topFloorY >= 0)
                    {
                        // Only clear if no other object has a top floor here
                        bool hasOtherTopFloor = false;
                        foreach (var obj in placedObjects)
                        {
                            if (obj != placeableObject && obj.hasTopFloor)
                            {
                                int objTopFloorY = obj.gridPosition.y + obj.size.y;
                                // Check if this object's top floor includes this cell
                                if (objTopFloorY == topFloorY &&
                                    cellX >= obj.gridPosition.x &&
                                    cellX < obj.gridPosition.x + obj.size.x)
                                {
                                    hasOtherTopFloor = true;
                                    break;
                                }
                            }
                        }

                        if (!hasOtherTopFloor)
                        {
                            occupiedFloorCells[cellX, topFloorY] = false;
                            floorObjectMap.Remove(new Vector2Int(cellX, topFloorY));
                        }
                    }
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

        // Reset all occupancy arrays
        occupiedCells = new bool[gridWidth, gridHeight];
        occupiedFloorCells = new bool[gridWidth, gridHeight];
        occupiedPoleCells = new bool[gridWidth, gridHeight];
        bottomRowCells = new bool[gridWidth, gridHeight];

        // Clear object maps
        floorObjectMap.Clear();
        poleObjectMap.Clear();

        // Re-initialize the default floor
        PreoccupyFloor();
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


