using System;
using UnityEngine;
using Random = UnityEngine.Random;

public class Spawner : MonoBehaviour
{
    public GridManager gridManager;
    public Cat catPrefab;
    
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.S))
        {
            SpawnCat();
        }
    }

    private void SpawnCat()
    {
        var xPos = Random.Range(0, gridManager.gridWidth);
        var cat = Instantiate(catPrefab, gridManager.GridToWorldCenter(new Vector2Int(xPos, 0), Vector2Int.one), Quaternion.identity);
    }
}