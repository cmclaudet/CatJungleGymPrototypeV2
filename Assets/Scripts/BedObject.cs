using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BedObject : PlaceableObject
{
    [Tooltip("Cells relative to the bottom left corner of the object the cat must walk into to trigger interaction")]
    public Vector2Int[] interactionCells;
    
    [Tooltip("GameObjects representing each interaction slot. Cats must be made a child of them to position them correctly on interacting")]
    public GameObject[] sleepPositions;

    public float MinSleepTime = 5f;
    public float MaxSleepTime = 10f;

    private readonly Dictionary<string, Cat> currentCats = new();

    public override bool CanInteract()
    {
        return currentCats.Count < sleepPositions.Length;
    }

    public bool IsCatInteracting(Cat cat)
    {
        return currentCats.ContainsValue(cat);
    }

    public override void Interact(Cat cat)
    {
        foreach (var pos in sleepPositions)
        {
            if (!currentCats.ContainsKey(pos.name))
            {
                StartCoroutine(SleepCoroutine(cat, pos));
                break;
            }
        }
    }

    private IEnumerator SleepCoroutine(Cat cat, GameObject sleepPosition)
    {
        var previousPosition = cat.transform.position;
        var previousScale = cat.transform.localScale;
        
        cat.transform.parent = sleepPositions[currentCats.Count].transform;
        cat.transform.localPosition = Vector3.zero;
        cat.transform.localScale = Vector3.one;
        cat.SetExpression(Expressions.Sleep);

        currentCats.Add(sleepPosition.name, cat);
        var seconds = Random.Range(MinSleepTime, MaxSleepTime);
        float secondsPassed = 0;
        while (secondsPassed < seconds)
        {
            secondsPassed += Time.deltaTime;
            yield return null;
        }
        currentCats.Remove(sleepPosition.name);
        
        cat.SetExpression(Expressions.Default);
        cat.SetIdle();
        cat.transform.parent = null;
        cat.transform.localPosition = previousPosition;
        cat.transform.localScale = previousScale;
    }
}