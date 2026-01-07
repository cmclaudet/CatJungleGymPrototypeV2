using System.Collections.Generic;
using UnityEngine;

public class Cat : MonoBehaviour
{
    [Header("Movement Settings")]
    [Tooltip("Speed at which the cat moves between grid cells")]
    public float moveSpeed = 3f;

    [Header("Debug")]
    public bool showDebugPath = true;
    public Color pathColor = Color.cyan;

    private enum CellType
    {
        Floor,
        Pole
    }

    private struct PathNode
    {
        public Vector2Int gridPosition;
        public CellType cellType;
        public Vector3 worldPosition;

        public PathNode(Vector2Int gridPos, CellType type, Vector3 worldPos)
        {
            gridPosition = gridPos;
            cellType = type;
            worldPosition = worldPos;
        }
    }

    private List<PathNode> path = new List<PathNode>();
    private PathNode currentNode;
    private PathNode? targetNode;
    private bool isMoving = false;
    private int lastFloorDirection = 0; // -1 for left, 1 for right, 0 for no horizontal movement

    private void Start()
    {
        InitializePosition();
    }

    private void Update()
    {
        if (isMoving && targetNode.HasValue)
        {
            MoveTowardsTarget();
        }
        else if (!isMoving)
        {
            // Try to find next move
            FindNextMove();
        }
    }

    private void InitializePosition()
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null)
        {
            Debug.LogError("GridManager not found!");
            return;
        }

        // Determine starting grid position
        Vector2Int startGridPos = gridManager.WorldToGrid(transform.position);

        // Verify we're starting on a floor
        if (!IsFloorOccupied(startGridPos))
        {
            Debug.LogWarning($"Cat at {transform.position} is not starting on a floor cell at grid {startGridPos}!");
            return;
        }

        // Set starting position
        Vector3 startWorldPos = gridManager.GridToWorldCenter(startGridPos, Vector2Int.one);
        currentNode = new PathNode(startGridPos, CellType.Floor, startWorldPos);
        path.Add(currentNode);

        // Move cat to center of starting cell
        transform.position = startWorldPos;
    }

    private void FindNextMove()
    {
        List<PathNode> validMoves = GetValidMoves(currentNode.gridPosition, currentNode.cellType, lastFloorDirection);

        if (validMoves.Count == 0)
        {
            // No more valid moves, cat stops
            Debug.Log("Cat has no more valid moves");
            return;
        }

        // Choose random valid move
        int randomIndex = Random.Range(0, validMoves.Count);
        PathNode nextNode = validMoves[randomIndex];
        
        var xDiff = nextNode.gridPosition.x - currentNode.gridPosition.x;
        var scaleX = nextNode.cellType == CellType.Pole ? 1 : (xDiff >= 0 ? 1 : -1);
        transform.localScale = new Vector3(scaleX, 1, 1);

        // Set as target and start moving
        targetNode = nextNode;
        path.Add(nextNode);
        isMoving = true;
    }

    private List<PathNode> GetValidMoves(Vector2Int currentGridPos, CellType currentCellType, int previousFloorDirection)
    {
        GridManager gridManager = GridManager.Instance;
        List<PathNode> validMoves = new List<PathNode>();

        if (currentCellType == CellType.Floor)
        {
            // From floor: can move left/right to adjacent floors OR transition to pole on same cell
            // Cannot move backwards (opposite of previous horizontal direction)

            // If we are moving left or not at all horizontally, check left floor
            if (previousFloorDirection != 1)
            {
                Vector2Int leftPos = new Vector2Int(currentGridPos.x - 1, currentGridPos.y);
                if (IsFloorOccupied(leftPos))
                {
                    Vector3 worldPos = gridManager.GridToWorldCenter(leftPos, Vector2Int.one);
                    validMoves.Add(new PathNode(leftPos, CellType.Floor, worldPos));
                }
            }

            // If we are moving right, or not at all horizontally, check right floor
            if (previousFloorDirection != -1)
            {
                Vector2Int rightPos = new Vector2Int(currentGridPos.x + 1, currentGridPos.y);
                if (IsFloorOccupied(rightPos))
                {
                    Vector3 worldPos = gridManager.GridToWorldCenter(rightPos, Vector2Int.one);
                    validMoves.Add(new PathNode(rightPos, CellType.Floor, worldPos));
                }
            }

            // Check pole on same cell
            if (IsPoleOccupied(currentGridPos))
            {
                Vector3 worldPos = gridManager.GridToWorldCenter(currentGridPos, Vector2Int.one);
                validMoves.Add(new PathNode(currentGridPos, CellType.Pole, worldPos));
            }
        }
        else if (currentCellType == CellType.Pole)
        {
            // From pole: can move to pole/floor above

            Vector2Int abovePos = new Vector2Int(currentGridPos.x, currentGridPos.y + 1);

            // Check pole above
            if (IsPoleOccupied(abovePos))
            {
                Vector3 worldPos = gridManager.GridToWorldCenter(abovePos, Vector2Int.one);
                validMoves.Add(new PathNode(abovePos, CellType.Pole, worldPos));
            }

            // Check floor above
            if (IsFloorOccupied(abovePos))
            {
                Vector3 worldPos = gridManager.GridToWorldCenter(abovePos, Vector2Int.one);
                validMoves.Add(new PathNode(abovePos, CellType.Floor, worldPos));
            }
        }

        return validMoves;
    }

    private bool IsFloorOccupied(Vector2Int gridPos)
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return false;

        // Check bounds
        if (gridPos.x < 0 || gridPos.x >= gridManager.gridWidth ||
            gridPos.y < 0 || gridPos.y >= gridManager.gridHeight)
        {
            return false;
        }

        // Access occupiedFloorCells - need to add public accessor to GridManager
        return gridManager.IsFloorOccupied(gridPos);
    }

    private bool IsPoleOccupied(Vector2Int gridPos)
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return false;

        // Check bounds
        if (gridPos.x < 0 || gridPos.x >= gridManager.gridWidth ||
            gridPos.y < 0 || gridPos.y >= gridManager.gridHeight)
        {
            return false;
        }

        // Access occupiedPoleCells - need to add public accessor to GridManager
        return gridManager.IsPoleOccupied(gridPos);
    }

    private void MoveTowardsTarget()
    {
        if (!targetNode.HasValue)
        {
            isMoving = false;
            return;
        }

        Vector3 targetPosition = targetNode.Value.worldPosition;

        // Move towards target
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);

        // Check if we've reached the target
        if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
        {
            transform.position = targetPosition;
            transform.rotation = Quaternion.Euler(0, 0, targetNode.Value.cellType == CellType.Floor ? 0 : 90);

            // Calculate direction if moving between floors horizontally
            if (currentNode.cellType == CellType.Floor && targetNode.Value.cellType == CellType.Floor)
            {
                int deltaX = targetNode.Value.gridPosition.x - currentNode.gridPosition.x;
                if (deltaX < 0)
                    lastFloorDirection = -1; // Moved left
                else if (deltaX > 0)
                    lastFloorDirection = 1; // Moved right
            }
            else if (targetNode.Value.cellType == CellType.Pole || currentNode.cellType == CellType.Pole)
            {
                // Reset direction when transitioning to/from pole
                lastFloorDirection = 0;
            }
            
            // Update current node to the target we just reached
            currentNode = targetNode.Value;
            targetNode = null;
            isMoving = false;

            // Next update will look for a new move
        }
    }

    private void OnDrawGizmos()
    {
        if (!showDebugPath || path == null || path.Count == 0) return;

        Gizmos.color = pathColor;

        for (int i = 0; i < path.Count - 1; i++)
        {
            Gizmos.DrawLine(path[i].worldPosition, path[i + 1].worldPosition);
            Gizmos.DrawWireSphere(path[i].worldPosition, 0.1f);
        }

        if (path.Count > 0)
        {
            Gizmos.DrawWireSphere(path[path.Count - 1].worldPosition, 0.1f);
        }
    }
}
