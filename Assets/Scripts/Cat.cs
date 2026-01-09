using System.Collections.Generic;
using UnityEngine;

public class Cat : MonoBehaviour
{
    [Header("Movement Settings")]
    [Tooltip("Speed at which the cat moves between grid cells")]
    public float moveSpeed = 3f;

    [Tooltip("Jump range in grid cells")]
    public int jumpRange = 3;

    [Tooltip("Height of the jump arc")]
    public float jumpArcHeight = 2f;

    [Tooltip("Max jump duration")]
    public float maxJumpDuration = 0.3f;

    [Header("Debug")]
    public bool showDebugPath = true;
    public Color pathColor = Color.cyan;

    public float jumpChanceWeight = 2f;
    public float pauseChanceWeight = 0.5f;
    public float walkChanceWeight = 3f;

    [Tooltip("Factor to reduce weight of last movement type (lower = more penalty)")]
    public float repetitionPenaltyFactor = 0.1f;

    public float minPauseDuration = 2f;
    public float maxPauseDuration = 3f;

    [Header("Falling Settings")]
    [Tooltip("Gravity acceleration when falling")]
    public float fallGravity = 20f;

    [Header("Sleep Settings")]
    [Tooltip("Probability (0-1) that cat will sleep when reaching a bed interaction cell")]
    [Range(0f, 1f)]
    public float sleepChance = 0.3f;

    [Tooltip("Minimum time in seconds that must pass between sleeps")]
    public float minTimeBetweenSleeps = 15f;

    public CatRenderer rend;

    private enum CellType
    {
        Floor,
        Pole
    }

    private enum MovementType
    {
        Idle,
        Pause,
        Walk,
        Jump,
        Interact,
        Falling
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
    private int lastFloorDirection = 0; // -1 for left, 1 for right, 0 for no horizontal movement
    private MovementType currentMovementType { get { return _currentMovementType;}
        set
        {
            _currentMovementType = value;
        } }
    private MovementType _currentMovementType = MovementType.Idle;
    private float jumpProgress = 0f;
    private float jumpDuration;
    private Vector3 jumpStartPosition;
    private WeightedRandom threeWeightedRandom;
    private WeightedRandom twoWeightedRandom;
    private float pauseDuration;
    private float pauseTimer;
    private int consecutiveHorizontalWalks = 0;
    private Dictionary<Vector2Int, float> visitHistory = new Dictionary<Vector2Int, float>();
    private int maxHorizontalWalks;
    private MovementType lastMovementType = MovementType.Idle;
    private float lastSleepTime = -999f; // Initialize to very negative so cat can sleep immediately
    private float fallVelocity = 0f;

    public void SetExpression(Expressions expressions)
    {
        rend.SetExpression(expressions);
    }
    
    private void Start()
    {
        InitializePosition();
        threeWeightedRandom = new WeightedRandom(jumpChanceWeight, walkChanceWeight, pauseChanceWeight);
        twoWeightedRandom = new WeightedRandom(jumpChanceWeight, pauseChanceWeight);
    }

    private void Update()
    {
        if (currentMovementType == MovementType.Pause)
        {
            UpdatePause();
        }
        else if (currentMovementType == MovementType.Falling)
        {
            UpdateFalling();
        }
        else if (currentMovementType != MovementType.Idle && currentMovementType != MovementType.Falling && targetNode.HasValue)
        {
            MoveTowardsTarget();
        }
        else if (currentMovementType == MovementType.Idle)
        {
            // Try to find next move
            FindNextMove();
        }
    }

    private void UpdatePause()
    {
        if (pauseTimer >= pauseDuration)
        {
            currentMovementType = MovementType.Idle;
            pauseTimer = 0f;
        }
        else
        {
            pauseTimer += Time.deltaTime;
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
        List<PathNode> validPathMoves = GetValidMoves(currentNode.gridPosition, currentNode.cellType, lastFloorDirection);
        List<PathNode> validJumps = GetValidJumps(currentNode.gridPosition);

        List<PathNode> chosenMoves = new List<PathNode>();

        // Determine which type of movement to use
        if (validPathMoves.Count > 0 && validJumps.Count > 0)
        {
            // Both available, roll all chance
            // If cat is at the bottom make jump chance higher
            float jumpWeight = jumpChanceWeight;
            float walkWeight = walkChanceWeight;
            float pauseWeight = pauseChanceWeight;

            if (currentNode.gridPosition.y == 0)
            {
                jumpWeight *= 2;
            }

            // Reduce weight of last movement type to avoid repetition
            if (lastMovementType == MovementType.Jump)
            {
                jumpWeight *= repetitionPenaltyFactor;
            }
            else if (lastMovementType == MovementType.Walk)
            {
                walkWeight *= repetitionPenaltyFactor;
            }
            else if (lastMovementType == MovementType.Pause)
            {
                pauseWeight *= repetitionPenaltyFactor;
            }

            threeWeightedRandom.UpdateWeights(new List<float>{jumpWeight, walkWeight, pauseWeight});
            var index = threeWeightedRandom.GetRandomIndex();
            if (index == 0)
            {
                chosenMoves = validJumps;
                currentMovementType = MovementType.Jump;
                lastMovementType = MovementType.Jump;
                consecutiveHorizontalWalks = 0;
            }
            else if (index == 1)
            {
                chosenMoves = validPathMoves;
                currentMovementType = MovementType.Walk;
                lastMovementType = MovementType.Walk;
            }
            else if (index == 2)
            {
                currentMovementType = MovementType.Pause;
                lastMovementType = MovementType.Pause;
                consecutiveHorizontalWalks = 0;
                SetPauseDuration();
                return;
            }
        }
        else if (validPathMoves.Count > 0)
        {
            float walkWeight = walkChanceWeight;
            float pauseWeight = pauseChanceWeight;

            // Reduce weight of last movement type to avoid repetition
            if (lastMovementType == MovementType.Walk)
            {
                walkWeight *= repetitionPenaltyFactor;
            }
            else if (lastMovementType == MovementType.Pause)
            {
                pauseWeight *= repetitionPenaltyFactor;
            }

            twoWeightedRandom.UpdateWeights(new List<float>{walkWeight, pauseWeight});
            var index = twoWeightedRandom.GetRandomIndex();
            if (index == 0)
            {
                chosenMoves = validPathMoves;
                currentMovementType = MovementType.Walk;
                lastMovementType = MovementType.Walk;
            } else if (index == 1)
            {
                currentMovementType = MovementType.Pause;
                lastMovementType = MovementType.Pause;
                consecutiveHorizontalWalks = 0;
                SetPauseDuration();
                return;
            }
        }
        else if (validJumps.Count > 0)
        {
            float jumpWeight = jumpChanceWeight;
            float pauseWeight = pauseChanceWeight;

            // Reduce weight of last movement type to avoid repetition
            if (lastMovementType == MovementType.Jump)
            {
                jumpWeight *= repetitionPenaltyFactor;
            }
            else if (lastMovementType == MovementType.Pause)
            {
                pauseWeight *= repetitionPenaltyFactor;
            }

            twoWeightedRandom.UpdateWeights(new List<float>{jumpWeight, pauseWeight});
            var index = twoWeightedRandom.GetRandomIndex();
            if (index == 0)
            {
                chosenMoves = validJumps;
                currentMovementType = MovementType.Jump;
                lastMovementType = MovementType.Jump;
                consecutiveHorizontalWalks = 0;
            }
            else if (index == 1)
            {
                currentMovementType = MovementType.Pause;
                lastMovementType = MovementType.Pause;
                consecutiveHorizontalWalks = 0;
                SetPauseDuration();
                return;
            }
        }
        else
        {
            // No valid moves at all
            Debug.Log("Cat has no more valid moves, setting to pause");
            currentMovementType = MovementType.Pause;
            lastMovementType = MovementType.Pause;
            consecutiveHorizontalWalks = 0;
            SetPauseDuration();
            return;
        }

        // Only prioritize moves by least recently visited when jumping
        bool shouldPrioritizeMove = (currentMovementType == MovementType.Jump);
        ChooseRandomMove(chosenMoves, shouldPrioritizeMove);

        if (currentMovementType == MovementType.Jump)
        {
            jumpStartPosition = transform.position;
            jumpProgress = 0f;
            float jumpDistance = Vector3.Distance(transform.position, targetNode.Value.worldPosition);
            var maxJumpDistance = GridManager.Instance.cellSize * jumpRange;
            jumpDuration = maxJumpDuration * (jumpDistance / maxJumpDistance);
        } 
        else if (currentMovementType == MovementType.Walk)
        {
            maxHorizontalWalks = Random.Range(2, 4);
        }
    }

    private void SetPauseDuration()
    {
        pauseDuration = Random.Range(minPauseDuration, maxPauseDuration);
    }

    private void ChooseRandomMove(List<PathNode> chosenMoves, bool biasTowardsStart = false)
    {
        // Choose random move from chosen category
        int randomIndex;

        if (biasTowardsStart && chosenMoves.Count > 1)
        {
            // Bias towards the first half of the list (least recently visited)
            int biasedRange = Mathf.Max(1, chosenMoves.Count / 2);
            randomIndex = Random.Range(0, biasedRange);
        }
        else
        {
            randomIndex = Random.Range(0, chosenMoves.Count);
        }

        PathNode nextNode = chosenMoves[randomIndex];

        var xDiff = nextNode.gridPosition.x - currentNode.gridPosition.x;
        var scaleX = nextNode.cellType == CellType.Pole ? 1 : (xDiff >= 0 ? 1 : -1);
        transform.localScale = new Vector3(scaleX, 1, 1);
        if (currentMovementType == MovementType.Jump)
        {
            transform.rotation = Quaternion.identity;
        }

        // Set as target and start moving
        targetNode = nextNode;
        path.Add(nextNode);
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

    private List<PathNode> GetValidJumps(Vector2Int currentGridPos)
    {
        GridManager gridManager = GridManager.Instance;
        List<PathNode> validJumps = new List<PathNode>();

        if (gridManager == null) return validJumps;

        // Check all positions within Manhattan distance of jumpRange
        for (int dx = -jumpRange; dx <= jumpRange; dx++)
        {
            for (int dy = -jumpRange; dy <= jumpRange; dy++)
            {
                // Skip the current position
                if (dx == 0 && dy == 0) continue;

                // Calculate Manhattan distance
                int manhattanDistance = Mathf.Abs(dx) + Mathf.Abs(dy);

                // Only consider positions within the jump range
                if (manhattanDistance > jumpRange) continue;

                Vector2Int targetPos = currentGridPos + new Vector2Int(dx, dy);

                // Check if floor exists at target
                if (IsFloorOccupied(targetPos))
                {
                    // Only allow floor-to-floor jumps if not connected
                    if (currentNode.cellType != CellType.Floor || !AreFloorsConnected(currentGridPos, targetPos))
                    {
                        Vector3 worldPos = gridManager.GridToWorldCenter(targetPos, Vector2Int.one);
                        validJumps.Add(new PathNode(targetPos, CellType.Floor, worldPos));
                    }
                }

                // Check if pole exists at target
                if (IsPoleOccupied(targetPos))
                {
                    // Only allow pole-to-pole jumps if downwards or not connected
                    if (currentNode.cellType != CellType.Pole || 
                        (currentGridPos.y > targetPos.y ||
                         !ArePolesConnected(currentGridPos, targetPos)))
                    {
                        Vector3 worldPos = gridManager.GridToWorldCenter(targetPos, Vector2Int.one);
                        validJumps.Add(new PathNode(targetPos, CellType.Pole, worldPos));
                    }
                }
            }
        }

        // Sort by least recently visited by this cat (prioritize older visit times)
        validJumps.Sort((a, b) =>
        {
            float aVisitTime = GetLastVisitTime(a);
            float bVisitTime = GetLastVisitTime(b);
            return aVisitTime.CompareTo(bVisitTime);
        });

        return validJumps;
    }

    private List<PathNode> GetValidDownwardJumps(Vector2Int currentGridPos)
    {
        GridManager gridManager = GridManager.Instance;
        List<PathNode> validJumps = new List<PathNode>();

        if (gridManager == null) return validJumps;

        // Check all positions within Manhattan distance of jumpRange
        for (int dx = -jumpRange; dx <= jumpRange; dx++)
        {
            for (int dy = -jumpRange; dy <= jumpRange; dy++)
            {
                // Skip the current position and any position that isn't lower
                if (dy >= 0) continue;

                // Calculate Manhattan distance
                int manhattanDistance = Mathf.Abs(dx) + Mathf.Abs(dy);

                // Only consider positions within the jump range
                if (manhattanDistance > jumpRange) continue;

                Vector2Int targetPos = currentGridPos + new Vector2Int(dx, dy);

                // Check if floor exists at target
                if (IsFloorOccupied(targetPos))
                {
                    Vector3 worldPos = gridManager.GridToWorldCenter(targetPos, Vector2Int.one);
                    validJumps.Add(new PathNode(targetPos, CellType.Floor, worldPos));
                }

                // Check if pole exists at target
                if (IsPoleOccupied(targetPos))
                {
                    // Only allow pole-to-pole jumps if downwards or not connected
                    if (currentNode.cellType != CellType.Pole || 
                        (currentGridPos.y > targetPos.y ||
                         !ArePolesConnected(currentGridPos, targetPos)))
                    {
                        Vector3 worldPos = gridManager.GridToWorldCenter(targetPos, Vector2Int.one);
                        validJumps.Add(new PathNode(targetPos, CellType.Pole, worldPos));
                    }
                }
            }
        }

        return validJumps;
    }

    private float GetLastVisitTime(PathNode node)
    {
        // Check this cat's own visit history
        if (visitHistory.TryGetValue(node.gridPosition, out float visitTime))
        {
            return visitTime;
        }

        // Never visited by this cat
        return float.NegativeInfinity;
    }

    private bool AreFloorsConnected(Vector2Int from, Vector2Int to)
    {
        // Floors are connected if they're on the same Y axis and
        // there's a continuous horizontal path of floors between them
        if (from.y != to.y) return false;

        // Determine direction and range
        int startX = Mathf.Min(from.x, to.x);
        int endX = Mathf.Max(from.x, to.x);

        // Check if all floor cells between start and end exist
        for (int x = startX; x <= endX; x++)
        {
            if (!IsFloorOccupied(new Vector2Int(x, from.y)))
            {
                return false;
            }
        }

        return true;
    }

    private bool ArePolesConnected(Vector2Int from, Vector2Int to)
    {
        // Poles are connected if they're on the same X axis and
        // there's a continuous vertical path of poles between them
        if (from.x != to.x) return false;

        // Determine direction and range
        int startY = Mathf.Min(from.y, to.y);
        int endY = Mathf.Max(from.y, to.y);

        // Check if all pole cells between start and end exist
        for (int y = startY; y <= endY; y++)
        {
            if (!IsPoleOccupied(new Vector2Int(from.x, y)))
            {
                return false;
            }
        }

        return true;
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
            currentMovementType = MovementType.Idle;
            return;
        }

        if (currentMovementType == MovementType.Jump)
        {
            MoveWithJumpArc();
        }
        else
        {
            MoveLinear();
        }
    }

    private void MoveLinear()
    {
        if (!targetNode.HasValue) return;

        var positionOffset = targetNode.Value.cellType == CellType.Pole ? new Vector3(-0.3f, 0, 0) : Vector3.zero;
        Vector3 targetPosition = targetNode.Value.worldPosition + positionOffset;

        // Move towards target
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);

        // Check if we've reached the target
        if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
        {
            OnReachTarget(targetPosition);
        }
    }

    private void MoveWithJumpArc()
    {
        if (!targetNode.HasValue) return;

        var positionOffset = targetNode.Value.cellType == CellType.Pole ? new Vector3(-0.3f, 0, 0) : Vector3.zero;
        Vector3 targetPosition = targetNode.Value.worldPosition + positionOffset;

        jumpProgress += Time.deltaTime / jumpDuration;
        jumpProgress = Mathf.Clamp01(jumpProgress);

        Vector3 newPosition = CalculateJumpPosition(jumpStartPosition, targetPosition, jumpProgress);
        transform.position = newPosition;

        // Check if jump is complete
        if (jumpProgress >= 1f)
        {
            OnReachTarget(targetPosition);
        }
    }
    
    /// <summary>
    /// Calculate position along a parabolic jump arc
    /// </summary>
    private Vector3 CalculateJumpPosition(Vector3 start, Vector3 end, float t)
    {
        // Linear interpolation for horizontal movement
        Vector3 linearPos = Vector3.Lerp(start, end, t);
        
        // Parabolic arc for vertical movement
        // Arc goes up then down, reaching peak at t=0.5
        float maxJumpHeight = GridManager.Instance.cellSize * jumpRange;
        float heightRatio = Mathf.Min(end.y - start.y, 0f) / maxJumpHeight;
        var activeJumpArcHeight = Mathf.Max(0.2f, heightRatio * jumpArcHeight); // Minimum 0.2 units of arc height
        
        float heightOffset = activeJumpArcHeight * 4f * t * (1f - t); // Parabola formula
        
        linearPos.y += heightOffset;
        return linearPos;
    }

    private void OnReachTarget(Vector3 targetPosition)
    {
        if (!targetNode.HasValue) return;

        transform.position = targetPosition;
        transform.rotation = Quaternion.Euler(0, 0, targetNode.Value.cellType == CellType.Floor ? 0 : 90);

        // Update this cat's visit history for this location
        visitHistory[targetNode.Value.gridPosition] = Time.time;

        // Calculate direction if moving between floors horizontally
        if (currentNode.cellType == CellType.Floor && targetNode.Value.cellType == CellType.Floor)
        {
            int deltaX = targetNode.Value.gridPosition.x - currentNode.gridPosition.x;
            if (deltaX < 0)
                lastFloorDirection = -1; // Moved left
            else if (deltaX > 0)
                lastFloorDirection = 1; // Moved right

            // Increment consecutive horizontal walks if we're walking
            if (currentMovementType == MovementType.Walk && deltaX != 0)
            {
                consecutiveHorizontalWalks++;
            }
        }
        else if (targetNode.Value.cellType == CellType.Pole || currentNode.cellType == CellType.Pole)
        {
            // Reset direction and counter when transitioning to/from pole
            lastFloorDirection = 0;
            consecutiveHorizontalWalks = 0;
        }

        // Save previous position before updating
        PathNode previousNode = currentNode;

        // Update current node to the target we just reached
        currentNode = targetNode.Value;

        if (currentNode.cellType == CellType.Floor)
        {
            // Check if cat is on a bed interaction cell
            bool interactionTriggered = false;
            BedObject[] beds = FindObjectsByType<BedObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (BedObject bed in beds)
            {
                if (bed.isPreview || !bed.CanInteract())
                    continue;

                // Check each interaction cell of this bed
                foreach (Vector2Int interactionCell in bed.interactionCells)
                {
                    // Calculate world grid position of this interaction cell
                    Vector2Int worldInteractionCell = bed.gridPosition + interactionCell;

                    if (currentNode.gridPosition == worldInteractionCell)
                    {
                        // Check if enough time has passed since last sleep
                        float timeSinceLastSleep = Time.time - lastSleepTime;
                        if (timeSinceLastSleep >= minTimeBetweenSleeps)
                        {
                            // Roll for sleep chance
                            if (Random.value <= sleepChance)
                            {
                                // Cat is on an interaction cell and conditions are met, trigger interaction
                                bed.Interact(this);
                                currentMovementType = MovementType.Interact;
                                targetNode = null;
                                lastSleepTime = Time.time;
                                interactionTriggered = true;
                                break;
                            }
                        }
                    }
                }

                if (interactionTriggered)
                    break;
            }
        }
        
        if (currentMovementType == MovementType.Walk)
        {
            // Check if we've walked 3 consecutive horizontal cells
            if (consecutiveHorizontalWalks >= maxHorizontalWalks)
            {
                SetIdle();
            }
            else
            {
                // Try find next node in path
                List<PathNode> validPathMoves = GetValidMoves(currentNode.gridPosition, currentNode.cellType, lastFloorDirection);
                if (validPathMoves.Count > 0)
                {
                    ChooseRandomMove(validPathMoves);
                }
                else
                {
                    targetNode = null;
                    currentMovementType = MovementType.Idle;
                    lastFloorDirection = 0;
                }
            }
        } else if (currentMovementType == MovementType.Jump)
        {
            // If we jumped down to a pole, try to continue jumping down
            if (currentNode.cellType == CellType.Pole && currentNode.gridPosition.y < previousNode.gridPosition.y)
            {
                List<PathNode> downwardJumps = GetValidDownwardJumps(currentNode.gridPosition);
                if (downwardJumps.Count > 0)
                {
                    // Continue jumping down
                    ChooseRandomMove(downwardJumps);
                    jumpStartPosition = transform.position;
                    jumpProgress = 0f;
                    float jumpDistance = Vector3.Distance(transform.position, targetNode.Value.worldPosition);
                    var maxJumpDistance = GridManager.Instance.cellSize * jumpRange;
                    jumpDuration = maxJumpDuration * (jumpDistance / maxJumpDistance);
                    return;
                }
            }

            targetNode = null;
            currentMovementType = MovementType.Idle;
        }
    }

    public void SetIdle()
    {
        currentMovementType = MovementType.Idle;
        lastFloorDirection = 0;
        consecutiveHorizontalWalks = 0;
        targetNode = null;
    }

    /// <summary>
    /// Called to make the cat start falling (e.g., when floor/pole is deleted)
    /// </summary>
    public void StartFalling()
    {
        // Reset rotation to upright
        transform.rotation = Quaternion.identity;

        // Unparent from any bed
        transform.parent = null;

        // Reset expression
        SetExpression(Expressions.Default);

        currentMovementType = MovementType.Falling;
        fallVelocity = 0f;
        targetNode = null;
        lastFloorDirection = 0;
        consecutiveHorizontalWalks = 0;
    }

    private void UpdateFalling()
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return;

        // If we're falling from a jump (targetNode still set), continue the arc
        if (targetNode.HasValue)
        {
            UpdateFallingFromJump();
            return;
        }

        // Apply gravity
        fallVelocity += fallGravity * Time.deltaTime;

        // Move downward
        Vector3 newPosition = transform.position;
        newPosition.y -= fallVelocity * Time.deltaTime;

        // Calculate ground Y position (Y=0 grid cell center)
        float groundY = gridManager.GridToWorldCenter(Vector2Int.zero, Vector2Int.one).y;

        // Check if we've reached the ground
        if (newPosition.y <= groundY)
        {
            newPosition.y = groundY;
            transform.position = newPosition;
            OnLandFromFall();
        }
        else
        {
            transform.position = newPosition;
        }
    }

    private void UpdateFallingFromJump()
    {
        if (!targetNode.HasValue) return;

        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return;

        var positionOffset = targetNode.Value.cellType == CellType.Pole ? new Vector3(-0.3f, 0, 0) : Vector3.zero;
        Vector3 targetPosition = targetNode.Value.worldPosition + positionOffset;

        // Continue the jump arc
        jumpProgress += Time.deltaTime / jumpDuration;
        jumpProgress = Mathf.Clamp01(jumpProgress);

        Vector3 newPosition = CalculateJumpPosition(jumpStartPosition, targetPosition, jumpProgress);

        // Calculate ground Y position
        float groundY = gridManager.GridToWorldCenter(Vector2Int.zero, Vector2Int.one).y;

        // Check if we've hit the ground during the arc
        if (newPosition.y <= groundY)
        {
            newPosition.y = groundY;
            transform.position = newPosition;
            targetNode = null;
            OnLandFromFall();
            return;
        }

        transform.position = newPosition;

        // If jump arc is complete, start normal falling
        if (jumpProgress >= 1f)
        {
            targetNode = null;
            fallVelocity = 0f;
            // Continue falling from current position
        }
    }

    private void OnLandFromFall()
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return;

        // Check if landing position is within grid bounds
        Vector2Int landingGridPos = gridManager.WorldToGrid(transform.position);

        // If out of bounds on X axis, reset to 0,0
        if (landingGridPos.x < 0 || landingGridPos.x >= gridManager.gridWidth)
        {
            landingGridPos = Vector2Int.zero;
        }

        // Set Y to 0 (ground level)
        landingGridPos.y = 0;

        // Snap to grid center
        Vector3 landingWorldPos = gridManager.GridToWorldCenter(landingGridPos, Vector2Int.one);
        transform.position = landingWorldPos;

        // Update current node to landing position
        currentNode = new PathNode(landingGridPos, CellType.Floor, landingWorldPos);

        // Reset falling state and go idle
        fallVelocity = 0f;
        currentMovementType = MovementType.Idle;
    }

    /// <summary>
    /// Called when a PlaceableObject is being deleted to check if this cat needs to fall
    /// </summary>
    public void OnPlaceableObjectDeleted(PlaceableObject deletedObject)
    {
        GridManager gridManager = GridManager.Instance;
        if (gridManager == null) return;

        // Check if cat is currently sleeping in a bed that's being deleted
        if (currentMovementType == MovementType.Interact)
        {
            if (deletedObject is BedObject bedObject)
            {
                if (bedObject.IsCatInteracting(this))
                {
                    // Cat is sleeping and a bed is deleted - start falling
                    StartFalling();
                    return;
                }
            }
        }

        // Check if cat is on a floor/pole cell that belongs to the deleted object
        if (currentMovementType == MovementType.Idle ||
            currentMovementType == MovementType.Pause ||
            currentMovementType == MovementType.Walk)
        {
            // Check if current node's floor/pole is being deleted
            if (IsCatOnDeletedObject(deletedObject))
            {
                StartFalling();
                return;
            }
        }

        // Check if cat is mid-jump and the target node is being deleted
        if (currentMovementType == MovementType.Jump && targetNode.HasValue)
        {
            if (IsTargetOnDeletedObject(deletedObject))
            {
                // Continue jump arc but fall after reaching end of arc
                // Convert to falling but maintain horizontal momentum
                StartFallingFromJump();
                return;
            }
        }
    }

    private bool IsCatOnDeletedObject(PlaceableObject deletedObject)
    {
        Vector2Int gridPos = deletedObject.gridPosition;
        Vector2Int size = deletedObject.size;

        // Check if cat's current position is on this object's floor cells
        if (currentNode.cellType == CellType.Floor)
        {
            // Check if object is a floor
            if (deletedObject.isFloor)
            {
                for (int x = 0; x < size.x; x++)
                {
                    for (int y = 0; y < size.y; y++)
                    {
                        if (currentNode.gridPosition == new Vector2Int(gridPos.x + x, gridPos.y + y))
                            return true;
                    }
                }
            }

            // Check if object has a top floor
            if (deletedObject.hasTopFloor)
            {
                int topFloorY = gridPos.y + size.y;
                for (int x = 0; x < size.x; x++)
                {
                    if (currentNode.gridPosition == new Vector2Int(gridPos.x + x, topFloorY))
                        return true;
                }
            }
        }
        else if (currentNode.cellType == CellType.Pole)
        {
            // Check if object is a pole
            if (deletedObject.isPole)
            {
                for (int x = 0; x < size.x; x++)
                {
                    for (int y = 0; y < size.y; y++)
                    {
                        if (currentNode.gridPosition == new Vector2Int(gridPos.x + x, gridPos.y + y))
                            return true;
                    }
                }
            }
        }

        return false;
    }

    private bool IsTargetOnDeletedObject(PlaceableObject deletedObject)
    {
        if (!targetNode.HasValue) return false;

        Vector2Int gridPos = deletedObject.gridPosition;
        Vector2Int size = deletedObject.size;
        Vector2Int targetGridPos = targetNode.Value.gridPosition;

        // Check if target position is on this object's floor cells
        if (targetNode.Value.cellType == CellType.Floor)
        {
            if (deletedObject.isFloor)
            {
                for (int x = 0; x < size.x; x++)
                {
                    for (int y = 0; y < size.y; y++)
                    {
                        if (targetGridPos == new Vector2Int(gridPos.x + x, gridPos.y + y))
                            return true;
                    }
                }
            }

            if (deletedObject.hasTopFloor)
            {
                int topFloorY = gridPos.y + size.y;
                for (int x = 0; x < size.x; x++)
                {
                    if (targetGridPos == new Vector2Int(gridPos.x + x, topFloorY))
                        return true;
                }
            }
        }
        else if (targetNode.Value.cellType == CellType.Pole)
        {
            if (deletedObject.isPole)
            {
                for (int x = 0; x < size.x; x++)
                {
                    for (int y = 0; y < size.y; y++)
                    {
                        if (targetGridPos == new Vector2Int(gridPos.x + x, gridPos.y + y))
                            return true;
                    }
                }
            }
        }

        return false;
    }

    private void StartFallingFromJump()
    {
        // Keep the current jump continuing but mark that we need to fall after
        // The jump will complete its arc and then the cat will fall
        currentMovementType = MovementType.Falling;
        // Keep targetNode so the jump arc completes, but we won't land on it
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
