using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "DropTable", menuName = "Game/Drop Table")]
public class DropTable : ScriptableObject
{
    public enum DropKind
    {
        Nothing,
        Weapon,
        PowerUps
    }

    [Serializable]
    public class Entry
    {
        [Tooltip("Just a label for the Inspector.")]
        public string label;
        public DropKind kind = DropKind.PowerUps;
        [Tooltip("Only used when kind is Prefab.")]
        public GameObject PowerUps;
        [Min(0f)] public float weight = 1f;
    }

    [SerializeField] private List<Entry> _entries = new List<Entry>();

    public Entry Roll()
    {
        float total = 0f;
        foreach (Entry e in _entries)
            total += e.weight;

        if (total <= 0f) return null; 

        float roll = UnityEngine.Random.value * total;
        foreach (Entry e in _entries)
        {
            if (e.weight > 0f && roll < e.weight) return e;
            roll -= e.weight;
        }

        return null;
    }
}