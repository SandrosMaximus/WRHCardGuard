using System;
using System.Collections.Generic;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;

namespace WRHCardGuard
{
    internal static class CardProtection
    {
        private const string AssetId = "extref://footlong.base/SecCard_WRH";

        internal static bool IsCard(Component body)
        {
            if (!body) return false;
            if (body.TryGetComponent<SecCard>(out var card) &&
                card.id.type == SecID.Type.Special && string.Equals(card.id.specialID, "WRH", StringComparison.Ordinal))
                return true;

            return body.TryGetComponent<SerializableObjectRoot>(out var root) &&
                string.Equals(root.ItemDef.RefId, AssetId, StringComparison.Ordinal);
        }

        // Sensor snapshots belong to the VendO and can have other subscribers.
        internal static List<VirtualRigidbody[]> WithoutCards(List<VirtualRigidbody[]> bodies,
                                                              Predicate<VirtualRigidbody> isCard)
        {
            if (bodies == null) return null;

            List<VirtualRigidbody[]> filtered = null;
            for (int i = 0; i < bodies.Count; i++)
            {
                var group = bodies[i];
                int first = Array.FindIndex(group, isCard);
                if (first < 0)
                {
                    filtered?.Add(group);
                    continue;
                }

                if (filtered == null)
                {
                    filtered = new List<VirtualRigidbody[]>(bodies.Count);
                    for (int previous = 0; previous < i; previous++)
                        filtered.Add(bodies[previous]);
                }

                var survivors = new List<VirtualRigidbody>(group.Length - 1);
                for (int j = 0; j < group.Length; j++)
                    if (j < first || (j > first && !isCard(group[j]))) survivors.Add(group[j]);
                if (survivors.Count != 0) filtered.Add(survivors.ToArray());
            }

            return filtered ?? bodies;
        }

        // Traverse storage separately from the physics scan so a card in an
        // inactive or nested compartment is still found before destruction.
        internal static List<Storable> PackedCards(IEnumerable<VirtualRigidbody> scheduled)
        {
            var pending = new Stack<GameObject>();
            var visited = new HashSet<GameObject>();
            var storages = new HashSet<IStorage>();
            var cards = new HashSet<Storable>();
            foreach (var body in scheduled)
                if (body) pending.Push(body.gameObject);

            while (pending.Count != 0)
            {
                var root = pending.Pop();
                if (!root || !visited.Add(root)) continue;

                foreach (var storage in root.GetComponentsInChildren<IStorage>(true))
                {
                    if (!storages.Add(storage)) continue;
                    foreach (var item in storage.GetStored())
                    {
                        if (!item) continue;
                        if (IsCard(item) || IsCard(item.virtualRigidbody))
                            cards.Add(item);
                        else
                            pending.Push(item.interactable ? item.interactable.gameObject : item.gameObject);
                    }
                }
            }

            return new List<Storable>(cards);
        }

        internal static bool SharesDestructionRoot(VirtualRigidbody card, IEnumerable<VirtualRigidbody> scheduled)
        {
            foreach (var body in scheduled)
                if (body && (card.transform.IsChildOf(body.transform) ||
                             (card.parent && card.parent == body.parent)))
                    return true;

            return false;
        }
    }
}
