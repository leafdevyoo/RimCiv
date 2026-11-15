using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>Real things in store, by def. A settlement's goods can be counted, carried and weighed.</summary>
public class Stockpile : IExposable
{
    public Dictionary<ThingDef, float> items = new Dictionary<ThingDef, float>();

    public float MarketValue => items.Sum(i => i.Key.BaseMarketValue * i.Value);

    public float TotalCount => items.Values.Sum();

    public float Count(ThingDef def) => items.TryGetValue(def, out float count) ? count : 0f;

    public void Add(ThingDef def, float count)
    {
        if (count > 0f)
        {
            items[def] = Count(def) + count;
        }
    }

    public float Take(ThingDef def, float wanted)
    {
        float taken = Mathf.Min(Count(def), wanted);
        if (taken > 0f)
        {
            items[def] -= taken;
            if (items[def] <= 0.001f)
            {
                items.Remove(def);
            }
        }
        return taken;
    }

    public void MoveShareTo(Stockpile other, float share)
    {
        foreach (ThingDef def in items.Keys.ToList())
        {
            other.Add(def, Take(def, Count(def) * share));
        }
    }

    public void MoveAllTo(Stockpile other)
    {
        MoveShareTo(other, 1f);
    }

    public void ExposeData()
    {
        Scribe_Collections.Look(ref items, "items", LookMode.Def, LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            items ??= new Dictionary<ThingDef, float>();
            items.RemoveAll(i => i.Key == null);
        }
    }
}

public enum SettlementFocus
{
    Balanced,
    Food,
    Materials,
    Development
}

/// <summary>The player's orders to a hamlet. AI communities keep the defaults.</summary>
public class HamletPolicy : IExposable
{
    public bool shipping;
    public int intervalDays = 15;
    public int reserveFoodDays = 20;
    public int porters = 2;
    public SettlementFocus focus = SettlementFocus.Balanced;
    public WallPlan walls = WallPlan.None;
    public List<ThingDef> keepHome = new List<ThingDef>();

    public void ExposeData()
    {
        Scribe_Values.Look(ref shipping, "shipping");
        Scribe_Values.Look(ref intervalDays, "intervalDays", 15);
        Scribe_Values.Look(ref reserveFoodDays, "reserveFoodDays", 20);
        Scribe_Values.Look(ref porters, "porters", 2);
        Scribe_Values.Look(ref focus, "focus");
        Scribe_Values.Look(ref walls, "walls");
        Scribe_Collections.Look(ref keepHome, "keepHome", LookMode.Def);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            keepHome ??= new List<ThingDef>();
            keepHome.RemoveAll(d => d == null);
        }
    }
}

/// <summary>A planted batch of a crop, from sowing to ripeness.</summary>
public class CropBatch : IExposable
{
    public float cells;
    public float progress;

    public bool Ripe => progress >= 1f;

    public void ExposeData()
    {
        Scribe_Values.Look(ref cells, "cells");
        Scribe_Values.Look(ref progress, "progress");
    }
}
