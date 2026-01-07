using System;
using System.Collections.Generic;
using UnityEngine;

public class WeightedRandom
{
    private List<float> weights;
    private float totalWeight;

    public WeightedRandom(List<float> weights)
    {
        if (weights == null || weights.Count == 0)
        {
            throw new ArgumentException("Weights list cannot be null or empty");
        }

        this.weights = new List<float>(weights);
        CalculateTotalWeight();
    }

    public WeightedRandom(params float[] weights)
    {
        if (weights == null || weights.Length == 0)
        {
            throw new ArgumentException("Weights array cannot be null or empty");
        }

        this.weights = new List<float>(weights);
        CalculateTotalWeight();
    }

    private void CalculateTotalWeight()
    {
        totalWeight = 0f;
        foreach (float weight in weights)
        {
            if (weight < 0)
            {
                throw new ArgumentException("Weights cannot be negative");
            }
            totalWeight += weight;
        }

        if (totalWeight <= 0)
        {
            throw new ArgumentException("Total weight must be greater than zero");
        }
    }

    public int GetRandomIndex()
    {
        float randomValue = UnityEngine.Random.Range(0f, totalWeight);
        float cumulativeWeight = 0f;

        for (int i = 0; i < weights.Count; i++)
        {
            cumulativeWeight += weights[i];
            if (randomValue < cumulativeWeight)
            {
                return i;
            }
        }

        return weights.Count - 1;
    }

    public void UpdateWeights(List<float> newWeights)
    {
        if (newWeights == null || newWeights.Count != weights.Count)
        {
            throw new ArgumentException("New weights must have the same count as original weights");
        }

        weights = new List<float>(newWeights);
        CalculateTotalWeight();
    }

    public void UpdateWeight(int index, float newWeight)
    {
        if (index < 0 || index >= weights.Count)
        {
            throw new ArgumentOutOfRangeException("index");
        }

        if (newWeight < 0)
        {
            throw new ArgumentException("Weight cannot be negative");
        }

        weights[index] = newWeight;
        CalculateTotalWeight();
    }

    public float GetWeight(int index)
    {
        if (index < 0 || index >= weights.Count)
        {
            throw new ArgumentOutOfRangeException("index");
        }

        return weights[index];
    }

    public int Count => weights.Count;

    public float TotalWeight => totalWeight;
}
