using UnityEngine;

public class PlaceableObject : MonoBehaviour
{
    [Tooltip("Size of the object in grid tiles")]
    public Vector2Int size = new Vector2Int(1, 1);

    public SpriteRenderer spriteRenderer;

    [Header("Visual Feedback")]
    [Tooltip("Color when placement is valid")]
    public Color validColor = new Color(0.5f, 1f, 0.5f, 0.7f);

    [Tooltip("Color when placement is invalid")]
    public Color invalidColor = new Color(1f, 0.3f, 0.3f, 0.7f);

    [Tooltip("Normal color after placement")]
    public Color normalColor = Color.white;

    [Tooltip("If object is pole it becomes part of the pathfinding system")]
    public bool isPole = false;
    
    [Tooltip("If object is floor it occupies only floor grid and becomes part of the pathfinding system")]
    public bool isFloor = false;

    [Tooltip("If object needs floor its bottom row on X axis must be aligned with a occupied floor grid cells")]
    public bool needsFloor = false;

    [Tooltip("If true, creates floor cells in the row immediately above the object's top row which is also part of the pathfinding system")]
    public bool hasTopFloor = false;

    // Runtime data - set by GridManager when placed
    [HideInInspector]
    public Vector2Int gridPosition;

    public bool isPreview = false;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

    /// <summary>
    /// Sets the visual state of the object (preview mode)
    /// </summary>
    public void SetPreviewState(bool isValid)
    {
        if (spriteRenderer != null && isPreview)
        {
            spriteRenderer.color = isValid ? validColor : invalidColor;
        }
    }

    /// <summary>
    /// Sets the object to normal placed state
    /// </summary>
    public void SetPlacedState()
    {
        isPreview = false;
        spriteRenderer.gameObject.layer = LayerMask.NameToLayer("Placeable");
        if (spriteRenderer != null)
        {
            spriteRenderer.color = normalColor;
        }
    }

    public virtual bool CanInteract()
    {
        return false;
    }

    public virtual void Interact(Cat cat)
    {
        
    }
}