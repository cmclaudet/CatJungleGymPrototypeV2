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


