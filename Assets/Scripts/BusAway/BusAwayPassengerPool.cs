using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using BusAway.Catalogs;

namespace BusAway
{

public sealed class BusAwayPassengerPool
{
    private readonly BookerContainer _bookerContainer;
    private readonly Transform _poolRoot;
    private readonly Dictionary<GameColors, Queue<Booker>> _pool = new();

    public BusAwayPassengerPool(BookerContainer bookerContainer, Transform poolRoot)
    {
        _bookerContainer = bookerContainer;
        _poolRoot = poolRoot;
    }

    public Booker Get(GameColors color)
    {
        if (_pool.TryGetValue(color, out var queue) && queue.Count > 0)
        {
            var pooledPassenger = queue.Dequeue();
            pooledPassenger.gameObject.SetActive(true);
            return pooledPassenger;
        }

        var prefab = ResolvePrefab(color);
        return Object.Instantiate(prefab, _poolRoot);
    }

    public void Return(Booker passenger)
    {
        if (passenger == null)
        {
            return;
        }

        passenger.transform.DOKill();
        passenger.SetInteractionEnabled(false);
        passenger.SetReservationVisual(false);
        passenger.gameObject.SetActive(false);
        passenger.transform.SetParent(_poolRoot);

        var color = passenger.Attributes.bookerColor;
        if (!_pool.TryGetValue(color, out var queue))
        {
            queue = new Queue<Booker>();
            _pool.Add(color, queue);
        }

        queue.Enqueue(passenger);
    }

    public void Clear()
    {
        foreach (var queue in _pool.Values)
        {
            while (queue.Count > 0)
            {
                var passenger = queue.Dequeue();
                if (passenger != null)
                {
                    Object.Destroy(passenger.gameObject);
                }
            }
        }

        _pool.Clear();
    }

    private Booker ResolvePrefab(GameColors color)
    {
        if (_bookerContainer.bookerCatalog.TryGetValue(color, out var prefab))
        {
            return prefab;
        }

        foreach (var fallbackPrefab in _bookerContainer.bookerCatalog.Values)
        {
            return fallbackPrefab;
        }

        throw new System.InvalidOperationException($"No passenger prefab found for color {color}.");
    }
}
}