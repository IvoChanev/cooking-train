using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>An item lying on a counter, the floor, or the ground outside. Ground items are left behind as the train moves.</summary>
    public class WorldItem : Interactable
    {
        public static new readonly List<WorldItem> All = new();
        public readonly NetworkVariable<ItemStack> Stack = new();
        readonly NetworkVariable<Vector3> rest = new();
        readonly NetworkVariable<float> droppedAt = new(-1f); // track distance when dropped on the ground, or -1 when aboard

        GameObject model; ItemId shown;

        public static WorldItem ServerSpawn(ItemStack stack, Vector3 pos)
        {
            var go = Instantiate(GameAssets.I.worldItemPrefab, pos, Quaternion.identity);
            var w = go.GetComponent<WorldItem>();
            w.Stack.Value = stack; w.rest.Value = pos;
            w.droppedAt.Value = TrainLayout.OnTrain(pos) ? -1f : GameManager.I.Distance.Value;
            w.NetworkObject.Spawn(true);
            return w;
        }

        /// <summary>Finds the surface under a drop point.</summary>
        public static Vector3 RestingPoint(Vector3 from)
        {
            Vector3 best = from; float d = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from + Vector3.up * .15f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= d || h.collider.GetComponentInParent<PlayerCharacter>() || h.collider.GetComponentInParent<Enemy>() || h.collider.GetComponentInParent<WorldItem>()) continue;
                d = h.distance; best = h.point;
            }
            return best;
        }

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); Place(); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); All.Remove(this); }

        void Update() { if (IsSpawned) Place(); }

        void Place()
        {
            var p = rest.Value;
            if (droppedAt.Value >= 0) p.z -= GameManager.I.ViewDistance - droppedAt.Value;
            transform.position = p;
            if (shown != Stack.Value.Id)
            {
                if (model) Destroy(model);
                shown = Stack.Value.Id;
                if (shown != ItemId.None) { model = GameAssets.I.MakeItem(shown, transform); model.transform.localRotation = Quaternion.Euler(0, NetworkObjectId * 57f % 360f, 0); }
            }
            if (IsServer && p.z < -90f) NetworkObject.Despawn();
        }

        public override InteractInfo Query(PlayerCharacter p) => p.RoomFor(Stack.Value.Id) > 0 ? InteractInfo.Do($"Pick up {Stack.Value.ToString().ToLower()}") : InteractInfo.Say($"{Stack.Value}. Hands full");
        public override void ServerUse(PlayerCharacter p)
        {
            var s = Stack.Value; int n = p.ServerGive(s.Id, s.Count);
            if (n >= s.Count) NetworkObject.Despawn(); else Stack.Value = s.Minus(n);
        }
    }
}
